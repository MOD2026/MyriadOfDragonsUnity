using System.Text.Json;
using System.Globalization;
using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

public sealed record GrantReceipt(string Code, string ReceiptId, string Kind, string PayloadJson, bool Replayed = false);
public sealed record GuildDonationGrant(string Code, string? ReceiptId, long Contribution, long BankBalance, long GoldToDeduct, bool Replayed = false);
public sealed record UnackedGrant(string ReceiptId, string Kind, string PayloadJson);

public sealed class GrantAuthority
{
    private readonly string connectionString;

    public GrantAuthority(string connectionString)
    {
        this.connectionString = connectionString;
    }

    public async Task<GrantReceipt> ClaimHotspotAsync(string accountId, string cargoId, string requestId, DateTimeOffset serverUtc, CancellationToken cancellationToken = default)
    {
        return await ClaimHotspotAsync(accountId, cargoId, requestId, serverUtc, int.MaxValue, cancellationToken);
    }

    public async Task<GrantReceipt> ClaimHotspotAsync(string accountId, string cargoId, string requestId, DateTimeOffset serverUtc, int avatarLevel, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var transaction = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        var replay = await ReadGrantAsync(db, transaction, accountId, requestId, cancellationToken);
        if (replay is not null)
        {
            await transaction.CommitAsync(cancellationToken);
            return replay with { Replayed = true };
        }

        await using var march = new NpgsqlCommand("SELECT owner_account_id,state,location_id FROM realm_march_lock WHERE cargo_id=$1 FOR UPDATE", db, transaction);
        march.Parameters.AddWithValue(cargoId);
        await using var reader = await march.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            await reader.CloseAsync();
            await transaction.RollbackAsync(cancellationToken);
            return new GrantReceipt("NOT_FOUND", "", "hotspot", "{}");
        }

        var owner = reader.GetString(0);
        var state = reader.GetString(1);
        var locationId = reader.IsDBNull(2) ? null : reader.GetString(2);
        await reader.CloseAsync();
        if (!string.Equals(owner, accountId, StringComparison.Ordinal) || !string.Equals(state, "Delivered", StringComparison.Ordinal) || locationId is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new GrantReceipt("CONFLICT", "", "hotspot", "{}");
        }

        var zone = await ScalarAsync(db, transaction, "SELECT zone FROM realm_cell WHERE location_id=$1", cancellationToken, locationId) as string;
        var tier = NpcTier.RequiredForZone(zone ?? "Central");
        if (avatarLevel < NpcTier.MinimumLevel(tier))
        {
            await transaction.RollbackAsync(cancellationToken);
            return new GrantReceipt("NOT_ELIGIBLE", "", "hotspot", JsonSerializer.Serialize(new { requiredTier = tier }));
        }
        var reward = EconomyConfigProvider.HotspotForTier(tier);
        if (reward is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new GrantReceipt("UNAVAILABLE", "", "hotspot", "{}");
        }

        var eventMedals = 0L;
        if (Environment.GetEnvironmentVariable("REALM_EVENT_MEDAL_LEDGER_ENABLED") == "1" && tier >= 3)
        {
            var weekly = await ScalarAsync(db, transaction, "SELECT count(*) FROM realm_grant_receipt WHERE account_id=$1 AND kind='hotspot' AND created_utc >= $2 AND (payload->>'eventMedals')::bigint > 0", cancellationToken, accountId, serverUtc.UtcDateTime.Date.AddDays(-6));
            if (Convert.ToInt64(weekly) < 3)
            {
                eventMedals = 1;
            }
        }

        var receiptId = Guid.NewGuid().ToString("N");
        var payload = JsonSerializer.Serialize(new { receiptId, accountId, kind = "hotspot", gold = reward.Gold, materials = reward.Materials, eventMedals, tier });
        await InsertGrantAsync(db, transaction, accountId, requestId, receiptId, "hotspot", payload, cancellationToken);
        await ExecuteAsync(db, transaction, "UPDATE realm_march_lock SET state='Claimed',claim_receipt_id=$2,version=version+1 WHERE cargo_id=$1", cancellationToken, cargoId, receiptId);
        await transaction.CommitAsync(cancellationToken);
        return new GrantReceipt("Success", receiptId, "hotspot", payload);
    }

    public async Task<GuildDonationGrant> DonateAsync(string accountId, string guildId, long amount, string requestId, DateTimeOffset serverUtc, CancellationToken cancellationToken = default)
    {
        var row = EconomyConfigProvider.DonationForGold(amount);
        if (row is null)
        {
            return new GuildDonationGrant("INVALID_AMOUNT", null, 0, 0, 0);
        }

        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var transaction = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        var existing = await ReadGrantAsync(db, transaction, accountId, requestId, cancellationToken);
        if (existing is not null)
        {
            using var json = JsonDocument.Parse(existing.PayloadJson);
            await transaction.CommitAsync(cancellationToken);
            return new GuildDonationGrant("Success", existing.ReceiptId, json.RootElement.GetProperty("contribution").GetInt64(), json.RootElement.GetProperty("bankBalance").GetInt64(), json.RootElement.GetProperty("goldToDeduct").GetInt64(), true);
        }

        var member = await ScalarAsync(db, transaction, "SELECT 1 FROM guild_member WHERE guild_id=$1 AND account_id=$2 FOR UPDATE", cancellationToken, guildId, accountId);
        if (member is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new GuildDonationGrant("FORBIDDEN", null, 0, 0, 0);
        }

        var day = serverUtc.UtcDateTime.Date;
        var duplicate = await ScalarAsync(db, transaction, "SELECT count(*) FROM guild_donation WHERE account_id=$1 AND guild_id=$2 AND utc_day=$3 AND amount=$4", cancellationToken, accountId, guildId, day, amount);
        if (Convert.ToInt64(duplicate) != 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new GuildDonationGrant("LIMIT_REACHED", null, 0, 0, 0);
        }

        await ExecuteAsync(db, transaction, "INSERT INTO guild_contribution(guild_id,account_id,balance) VALUES($1,$2,$3) ON CONFLICT(guild_id,account_id) DO UPDATE SET balance=guild_contribution.balance+$3,state_version=guild_contribution.state_version+1", cancellationToken, guildId, accountId, row.Contribution);
        await ExecuteAsync(db, transaction, "INSERT INTO guild_research_bank(guild_id,balance) VALUES($1,$2) ON CONFLICT(guild_id) DO UPDATE SET balance=guild_research_bank.balance+$2", cancellationToken, guildId, row.Contribution);
        var contribution = Convert.ToInt64(await ScalarAsync(db, transaction, "SELECT balance FROM guild_contribution WHERE guild_id=$1 AND account_id=$2", cancellationToken, guildId, accountId));
        var bank = Convert.ToInt64(await ScalarAsync(db, transaction, "SELECT balance FROM guild_research_bank WHERE guild_id=$1", cancellationToken, guildId));
        var receiptId = Guid.NewGuid().ToString("N");
        var payload = JsonSerializer.Serialize(new { receiptId, guildId, amount, contribution = row.Contribution, bankBalance = bank, goldToDeduct = amount });
        await InsertGrantAsync(db, transaction, accountId, requestId, receiptId, "guildDonation", payload, cancellationToken);
        await using var donationInsert = new NpgsqlCommand("INSERT INTO guild_donation(account_id,guild_id,utc_day,amount,request_id,receipt_id) VALUES($1,$2,$3,$4,$5,$6) ON CONFLICT DO NOTHING", db, transaction);
        donationInsert.Parameters.AddWithValue(accountId);
        donationInsert.Parameters.AddWithValue(guildId);
        donationInsert.Parameters.AddWithValue(day);
        donationInsert.Parameters.AddWithValue(amount);
        donationInsert.Parameters.AddWithValue(requestId);
        donationInsert.Parameters.AddWithValue(receiptId);
        if (await donationInsert.ExecuteNonQueryAsync(cancellationToken) != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new GuildDonationGrant("LIMIT_REACHED", null, 0, 0, 0);
        }
        await transaction.CommitAsync(cancellationToken);
        return new GuildDonationGrant("Success", receiptId, row.Contribution, bank, amount);
    }

    public async Task<GrantReceipt> PurchaseStoreAsync(string accountId, string guildId, string itemId, string requestId, DateTimeOffset serverUtc, CancellationToken cancellationToken = default)
    {
        var item = EconomyConfigProvider.Current.GuildStore.SingleOrDefault(row => row.ItemId == itemId);
        if (item is null)
        {
            return new GrantReceipt("INVALID_ITEM", "", "guildStore", "{}");
        }

        var period = item.Limit.EndsWith("week", StringComparison.Ordinal)
            ? $"week:{ISOWeek.GetYear(serverUtc.UtcDateTime)}-W{ISOWeek.GetWeekOfYear(serverUtc.UtcDateTime):D2}"
            : $"season:{serverUtc:yyyy-MM}";
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var transaction = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        var replay = await ReadGrantAsync(db, transaction, accountId, requestId, cancellationToken);
        if (replay is not null)
        {
            await transaction.CommitAsync(cancellationToken);
            return replay with { Replayed = true };
        }

        var member = await ScalarAsync(db, transaction, "SELECT 1 FROM guild_member WHERE guild_id=$1 AND account_id=$2 FOR SHARE", cancellationToken, guildId, accountId);
        var balance = member is null ? 0 : Convert.ToInt64(await ScalarAsync(db, transaction, "SELECT balance FROM guild_contribution WHERE guild_id=$1 AND account_id=$2 FOR UPDATE", cancellationToken, guildId, accountId) ?? 0);
        if (member is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new GrantReceipt("FORBIDDEN", "", "guildStore", "{}");
        }

        var used = Convert.ToInt64(await ScalarAsync(db, transaction, "SELECT count(*) FROM guild_store_purchase WHERE account_id=$1 AND guild_id=$2 AND item_id=$3 AND period_key=$4", cancellationToken, accountId, guildId, itemId, period));
        if (used > 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new GrantReceipt("LIMIT_REACHED", "", "guildStore", "{}");
        }

        if (balance < item.ContributionCost)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new GrantReceipt("INSUFFICIENT_CONTRIBUTION", "", "guildStore", "{}");
        }

        await ExecuteAsync(db, transaction, "UPDATE guild_contribution SET balance=balance-$3,state_version=state_version+1 WHERE guild_id=$1 AND account_id=$2", cancellationToken, guildId, accountId, item.ContributionCost);
        var receiptId = Guid.NewGuid().ToString("N");
        var payload = JsonSerializer.Serialize(new { receiptId, itemId, contributionCost = item.ContributionCost, period });
        await InsertGrantAsync(db, transaction, accountId, requestId, receiptId, "guildStore", payload, cancellationToken);
        await ExecuteAsync(db, transaction, "INSERT INTO guild_store_purchase(account_id,guild_id,item_id,period_key,request_id,receipt_id) VALUES($1,$2,$3,$4,$5,$6)", cancellationToken, accountId, guildId, itemId, period, requestId, receiptId);
        await transaction.CommitAsync(cancellationToken);
        return new GrantReceipt("Success", receiptId, "guildStore", payload);
    }

    public async Task<GrantReceipt> AcknowledgeAsync(string accountId, string receiptId, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("UPDATE realm_grant_receipt SET acknowledged=true WHERE account_id=$1 AND receipt_id=$2", db);
        command.Parameters.AddWithValue(accountId);
        command.Parameters.AddWithValue(receiptId);
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1 ? new GrantReceipt("Success", receiptId, "ack", "{}") : new GrantReceipt("NOT_FOUND", "", "ack", "{}");
    }

    public async Task<IReadOnlyList<UnackedGrant>> ListUnackedAsync(string accountId, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("SELECT receipt_id,kind,payload FROM realm_grant_receipt WHERE account_id=$1 AND acknowledged=false ORDER BY created_utc,receipt_id", db);
        command.Parameters.AddWithValue(accountId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var results = new List<UnackedGrant>();
        while (await reader.ReadAsync(cancellationToken)) results.Add(new UnackedGrant(reader.GetString(0), reader.GetString(1), reader.GetFieldValue<JsonDocument>(2).RootElement.GetRawText()));
        return results;
    }

    private static async Task<GrantReceipt?> ReadGrantAsync(NpgsqlConnection db, NpgsqlTransaction transaction, string accountId, string requestId, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT receipt_id,kind,payload FROM realm_grant_receipt WHERE account_id=$1 AND request_id=$2 FOR UPDATE", db, transaction);
        command.Parameters.AddWithValue(accountId);
        command.Parameters.AddWithValue(requestId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? new GrantReceipt("Success", reader.GetString(0), reader.GetString(1), reader.GetFieldValue<JsonDocument>(2).RootElement.GetRawText()) : null;
    }

    private static async Task InsertGrantAsync(NpgsqlConnection db, NpgsqlTransaction transaction, string accountId, string requestId, string receiptId, string kind, string payload, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("INSERT INTO realm_grant_receipt(receipt_id,account_id,request_id,kind,payload) VALUES($1,$2,$3,$4,$5::jsonb)", db, transaction);
        command.Parameters.AddWithValue(receiptId);
        command.Parameters.AddWithValue(accountId);
        command.Parameters.AddWithValue(requestId);
        command.Parameters.AddWithValue(kind);
        command.Parameters.AddWithValue(payload);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<object?> ScalarAsync(NpgsqlConnection db, NpgsqlTransaction transaction, string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = new NpgsqlCommand(sql, db, transaction);
        foreach (var value in values) command.Parameters.AddWithValue(value);
        return await command.ExecuteScalarAsync(cancellationToken);
    }

    private static async Task ExecuteAsync(NpgsqlConnection db, NpgsqlTransaction transaction, string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = new NpgsqlCommand(sql, db, transaction);
        foreach (var value in values) command.Parameters.AddWithValue(value);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
