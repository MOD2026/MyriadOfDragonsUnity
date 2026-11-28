using System.Text.Json;
using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

public sealed class AccountDeletionJob
{
    private readonly string connectionString;

    public AccountDeletionJob(string connectionString)
    {
        this.connectionString = connectionString;
    }

    public async Task<int> ExecuteDueDeletionsAsync(DateTimeOffset nowUtc, ICloudSaveDeletionAdapter cloudSaveDeletion, CancellationToken cancellationToken = default)
    {
        var accountIds = await FindDueAccountsAsync(nowUtc, cancellationToken);
        var completed = 0;
        foreach (var accountId in accountIds)
        {
            if (await ExecuteOneAsync(accountId, nowUtc, cloudSaveDeletion, cancellationToken))
            {
                completed++;
            }
        }

        return completed;
    }

    public async Task<AccountDataExport> ExportAsync(string accountId, string requestId, DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        var payload = new Dictionary<string, object?>
        {
            ["accountId"] = accountId,
            ["requestId"] = requestId,
            ["serverUtcMs"] = nowUtc.ToUnixTimeMilliseconds(),
            ["profileSnapshot"] = null,
            ["profile"] = null,
            ["deck"] = null,
            ["walletLedger"] = await QueryRowsAsync(db, "SELECT account_id,entry_id,delta,reason,ref_id,created_utc FROM wallet_ledger WHERE account_id=$1 ORDER BY created_utc,entry_id", accountId, cancellationToken),
            ["purchases"] = await QueryRowsAsync(db, "SELECT receipt_id,product_id,order_id,state,purchased_utc,price_usd_cents FROM iap_receipt WHERE account_id=$1 ORDER BY purchased_utc,receipt_id", accountId, cancellationToken),
            ["iapGrants"] = await QueryRowsAsync(db, "SELECT grant_id,receipt_id,product_id,grant_json,state,applied_utc,reversed_utc FROM iap_grant WHERE account_id=$1 ORDER BY applied_utc,grant_id", accountId, cancellationToken),
            ["subscriptions"] = await QueryRowsAsync(db, "SELECT subscription_id,product_id,starts_utc,expires_utc,last_claim_day,state FROM iap_subscription WHERE account_id=$1 ORDER BY starts_utc,subscription_id", accountId, cancellationToken),
            ["mail"] = await QueryRowsAsync(db, "SELECT recipient_account_id,sender_account_id,message_id,category,subject_key,body_key,unread,created_utc,deleted_utc FROM mail_message WHERE recipient_account_id=$1 OR sender_account_id=$1 ORDER BY created_utc,message_id", accountId, cancellationToken),
            ["chatSent"] = new List<object>(),
            ["safetyReports"] = await QueryRowsAsync(db, "SELECT report_id,reported_account_ref,reason,message_ref,created_utc FROM safety_report WHERE reporter_account_id=$1 ORDER BY created_utc,report_id", accountId, cancellationToken),
            ["guildMembership"] = await QueryRowsAsync(db, "SELECT guild_id,rank,joined_utc,state_version FROM guild_member WHERE account_id=$1 ORDER BY guild_id", accountId, cancellationToken),
            ["dailyLogin"] = await QueryRowsAsync(db, "SELECT utc_day,state_version,receipt_id,request_id FROM daily_login_claim WHERE account_id=$1 ORDER BY utc_day", accountId, cancellationToken),
            ["quests"] = await QueryRowsAsync(db, "SELECT quest_id,utc_day,state_version,receipt_id,request_id FROM quest_claim WHERE account_id=$1 ORDER BY utc_day,quest_id", accountId, cancellationToken),
            ["worldMap"] = new Dictionary<string, object?>
            {
                ["base"] = await QueryRowsAsync(db, "SELECT account_id,location_id,cooldown_until_utc,state_version FROM realm_base WHERE account_id=$1", accountId, cancellationToken),
                ["frontierAction"] = await QueryRowsAsync(db, "SELECT account_id,current_action,last_accrual_utc,version FROM realm_frontier_action WHERE account_id=$1", accountId, cancellationToken),
                ["fog"] = await QueryRowsAsync(db, "SELECT account_id,location_id,revealed_utc FROM realm_fog WHERE account_id=$1 ORDER BY location_id", accountId, cancellationToken)
            },
            ["consent"] = null,
            ["ageBand"] = null
        };

        return new AccountDataExport("Ready", null, requestId, nowUtc.ToUnixTimeMilliseconds(), JsonSerializer.Serialize(payload));
    }

    private async Task<List<string>> FindDueAccountsAsync(DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("SELECT account_id FROM deletion_request WHERE status='Pending' AND execute_after_utc<=$1 ORDER BY account_id", db);
        command.Parameters.AddWithValue(nowUtc.UtcDateTime);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var accounts = new List<string>();
        while (await reader.ReadAsync(cancellationToken))
        {
            accounts.Add(reader.GetString(0));
        }

        return accounts;
    }

    private async Task<bool> ExecuteOneAsync(string accountId, DateTimeOffset nowUtc, ICloudSaveDeletionAdapter cloudSaveDeletion, CancellationToken cancellationToken)
    {
        if (!await cloudSaveDeletion.DeletePlayerDataAsync(accountId, cancellationToken))
        {
            return false;
        }

        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var transaction = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        await using var gate = new NpgsqlCommand("SELECT status,execute_after_utc FROM deletion_request WHERE account_id=$1 FOR UPDATE", db, transaction);
        gate.Parameters.AddWithValue(accountId);
        await using var gateReader = await gate.ExecuteReaderAsync(cancellationToken);
        if (!await gateReader.ReadAsync(cancellationToken))
        {
            await gateReader.CloseAsync();
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        var status = gateReader.GetString(0);
        var executeAfter = gateReader.GetFieldValue<DateTime>(1);
        await gateReader.CloseAsync();
        if (!string.Equals(status, "Pending", StringComparison.Ordinal) || executeAfter > nowUtc.UtcDateTime)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        await PromoteOrDisbandGuildsAsync(db, transaction, accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "DELETE FROM guild_member WHERE account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "DELETE FROM guild_contribution WHERE account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "DELETE FROM guild_receipt WHERE account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "DELETE FROM guild_writ_receipt WHERE account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "DELETE FROM mail_attachment WHERE message_id IN (SELECT message_id FROM mail_message WHERE recipient_account_id=$1 OR sender_account_id=$1)", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "DELETE FROM mail_message WHERE recipient_account_id=$1 OR sender_account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "DELETE FROM mail_receipt WHERE account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "UPDATE safety_report SET reporter_account_id='deleted:'||report_id WHERE reporter_account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "UPDATE safety_reports SET reporter='deleted:'||report_id WHERE reporter=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "DELETE FROM safety_block WHERE account_id=$1 OR blocked_account_ref=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "DELETE FROM quest_claim WHERE account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "DELETE FROM daily_login_claim WHERE account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "DELETE FROM daily_login_progress WHERE account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "UPDATE iap_receipt SET account_id='deleted:'||receipt_id WHERE account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "UPDATE iap_grant SET account_id='deleted:'||grant_id WHERE account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "UPDATE iap_subscription SET account_id='deleted:'||subscription_id WHERE account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "INSERT INTO wallet_paid(account_id,balance,debt,version) SELECT 'deleted:'||md5($1),0,0,1 WHERE EXISTS (SELECT 1 FROM wallet_ledger WHERE account_id=$1) ON CONFLICT(account_id) DO NOTHING", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "UPDATE wallet_ledger SET account_id='deleted:'||md5($1) WHERE account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "DELETE FROM wallet_paid WHERE account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "DELETE FROM realm_march_lock WHERE owner_account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "DELETE FROM realm_frontier_action WHERE account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "DELETE FROM realm_fog WHERE account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "DELETE FROM realm_offer WHERE account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "DELETE FROM realm_hotspot_acceptance WHERE account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "DELETE FROM realm_receipt WHERE account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "UPDATE realm_cell SET owner_account_id=NULL,occupancy_version=occupancy_version+1 WHERE owner_account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "DELETE FROM realm_base WHERE account_id=$1", accountId, cancellationToken);
        await ExecuteAsync(db, transaction, "UPDATE deletion_request SET status='Completed',state_version=state_version+1 WHERE account_id=$1 AND status='Pending'", accountId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private static async Task PromoteOrDisbandGuildsAsync(NpgsqlConnection db, NpgsqlTransaction transaction, string accountId, CancellationToken cancellationToken)
    {
        await using var guilds = new NpgsqlCommand("SELECT guild_id FROM guild WHERE leader_account_id=$1 ORDER BY guild_id FOR UPDATE", db, transaction);
        guilds.Parameters.AddWithValue(accountId);
        await using var reader = await guilds.ExecuteReaderAsync(cancellationToken);
        var ids = new List<string>();
        while (await reader.ReadAsync(cancellationToken))
        {
            ids.Add(reader.GetString(0));
        }

        await reader.CloseAsync();
        foreach (var guildId in ids)
        {
            await ExecuteAsync(db, transaction, "UPDATE guild_member SET rank='R1',state_version=state_version+1 WHERE guild_id=$1 AND account_id=$2", guildId, cancellationToken, accountId);
            await using var candidate = new NpgsqlCommand("SELECT account_id FROM guild_member WHERE guild_id=$1 AND account_id<>$2 ORDER BY CASE rank WHEN 'R4' THEN 1 WHEN 'R3' THEN 2 WHEN 'R2' THEN 3 WHEN 'R1' THEN 4 ELSE 5 END,joined_utc,account_id LIMIT 1 FOR UPDATE", db, transaction);
            candidate.Parameters.AddWithValue(guildId);
            candidate.Parameters.AddWithValue(accountId);
            var next = await candidate.ExecuteScalarAsync(cancellationToken) as string;
            if (next is null)
            {
                await ExecuteAsync(db, transaction, "UPDATE guild SET leader_account_id=NULL,leaderless_since_utc=$2 WHERE guild_id=$1", guildId, cancellationToken, DateTimeOffset.UtcNow.UtcDateTime);
            }
            else
            {
                await using var promoteMember = new NpgsqlCommand("UPDATE guild_member SET rank='R5',state_version=state_version+1 WHERE guild_id=$1 AND account_id=$2", db, transaction);
                promoteMember.Parameters.AddWithValue(guildId);
                promoteMember.Parameters.AddWithValue(next);
                await promoteMember.ExecuteNonQueryAsync(cancellationToken);
                await using var promoteGuild = new NpgsqlCommand("UPDATE guild SET leader_account_id=$2,leaderless_since_utc=NULL,state_version=state_version+1 WHERE guild_id=$1", db, transaction);
                promoteGuild.Parameters.AddWithValue(guildId);
                promoteGuild.Parameters.AddWithValue(next);
                await promoteGuild.ExecuteNonQueryAsync(cancellationToken);
            }
        }
    }

    private static async Task ExecuteAsync(NpgsqlConnection db, NpgsqlTransaction transaction, string sql, string accountId, CancellationToken cancellationToken, DateTime? extra = null)
    {
        await using var command = new NpgsqlCommand(sql, db, transaction);
        command.Parameters.AddWithValue(accountId);
        if (extra.HasValue)
        {
            command.Parameters.AddWithValue(extra.Value);
        }

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task ExecuteAsync(NpgsqlConnection db, NpgsqlTransaction transaction, string sql, string first, CancellationToken cancellationToken, string second)
    {
        await using var command = new NpgsqlCommand(sql, db, transaction);
        command.Parameters.AddWithValue(first);
        command.Parameters.AddWithValue(second);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<List<Dictionary<string, object?>>> QueryRowsAsync(NpgsqlConnection db, string sql, string accountId, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, db);
        command.Parameters.AddWithValue(accountId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rows = new List<Dictionary<string, object?>>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var row = new Dictionary<string, object?>();
            for (var index = 0; index < reader.FieldCount; index++)
            {
                row[reader.GetName(index)] = reader.IsDBNull(index) ? null : reader.GetValue(index);
            }

            rows.Add(row);
        }

        return rows;
    }
}

public sealed record AccountDataExport(string State, string? ErrorCode, string RequestId, long ServerUtcMs, string Json);
