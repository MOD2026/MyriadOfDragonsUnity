using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

public sealed class PostgresGuildAuthority
{
    private readonly string connectionString;

    public PostgresGuildAuthority(string connectionString)
    {
        this.connectionString = connectionString;
    }

    public Task<RealmMutationResult> CreateGuildAsync(string accountId, string name, string requestId, bool linked, CancellationToken cancellationToken = default)
    {
        return MutateAsync(accountId, requestId, $"create:{name}", async (db, tx) =>
        {
            if (!linked)
            {
                return RealmResultCode.Conflict;
            }

            var duplicateName = Convert.ToInt64(await ScalarAsync(db, tx, "SELECT count(*) FROM guild WHERE name_key=$1", cancellationToken, name));
            if (duplicateName != 0)
            {
                return RealmResultCode.Conflict;
            }

            var guildId = Guid.NewGuid().ToString("N");
            await ExecuteAsync(db, tx, "INSERT INTO guild(guild_id,name_key,emblem_key,leader_account_id) VALUES($1,$2,'default',$3)", guildId, name, accountId, cancellationToken);
            await ExecuteAsync(db, tx, "INSERT INTO guild_member(guild_id,account_id,rank,linked_account) VALUES($1,$2,'R5',true)", guildId, accountId, cancellationToken);
            return RealmResultCode.Success;
        }, cancellationToken);
    }

    public Task<RealmMutationResult> JoinGuildAsync(string accountId, string guildId, string requestId, CancellationToken cancellationToken = default)
    {
        return MutateAsync(accountId, requestId, $"join:{guildId}", async (db, tx) =>
        {
            var count = Convert.ToInt64(await ScalarAsync(db, tx, "SELECT count(*) FROM guild_member WHERE guild_id=$1", cancellationToken, guildId));
            var existing = Convert.ToInt64(await ScalarAsync(db, tx, "SELECT count(*) FROM guild_member WHERE account_id=$1", cancellationToken, accountId));
            if (count >= 50 || existing != 0)
            {
                return RealmResultCode.Conflict;
            }

            await ExecuteAsync(db, tx, "INSERT INTO guild_member(guild_id,account_id,rank) VALUES($1,$2,'R1')", guildId, accountId, cancellationToken);
            return RealmResultCode.Success;
        }, cancellationToken);
    }

    public Task<RealmMutationResult> LeaveGuildAsync(string accountId, string guildId, string requestId, CancellationToken cancellationToken = default)
    {
        return MutateAsync(accountId, requestId, $"leave:{guildId}", async (db, tx) =>
        {
            var rank = await ScalarAsync(db, tx, "SELECT rank FROM guild_member WHERE guild_id=$1 AND account_id=$2", cancellationToken, guildId, accountId);
            if (rank is null || (string)rank == "R5")
            {
                return RealmResultCode.Conflict;
            }

            await ExecuteAsync(db, tx, "DELETE FROM guild_member WHERE guild_id=$1 AND account_id=$2", guildId, accountId, cancellationToken);
            return RealmResultCode.Success;
        }, cancellationToken);
    }

    public Task<RealmMutationResult> KickMemberAsync(string actorId, string targetId, string guildId, string requestId, CancellationToken cancellationToken = default)
    {
        return MutateAsync(actorId, requestId, $"kick:{guildId}:{targetId}", async (db, tx) =>
        {
            var actorRank = await ScalarAsync(db, tx, "SELECT rank FROM guild_member WHERE guild_id=$1 AND account_id=$2", cancellationToken, guildId, actorId) as string;
            var targetRank = await ScalarAsync(db, tx, "SELECT rank FROM guild_member WHERE guild_id=$1 AND account_id=$2", cancellationToken, guildId, targetId) as string;
            if (!CanManage(actorRank, targetRank) || targetRank == "R5")
            {
                return RealmResultCode.Conflict;
            }

            await ExecuteAsync(db, tx, "DELETE FROM guild_member WHERE guild_id=$1 AND account_id=$2", guildId, targetId, cancellationToken);
            return RealmResultCode.Success;
        }, cancellationToken);
    }

    public Task<RealmMutationResult> SetRoleAsync(string actorId, string targetId, string guildId, string role, string requestId, CancellationToken cancellationToken = default)
    {
        return MutateAsync(actorId, requestId, $"role:{guildId}:{targetId}:{role}", async (db, tx) =>
        {
            var actorRank = await ScalarAsync(db, tx, "SELECT rank FROM guild_member WHERE guild_id=$1 AND account_id=$2", cancellationToken, guildId, actorId) as string;
            var targetRank = await ScalarAsync(db, tx, "SELECT rank FROM guild_member WHERE guild_id=$1 AND account_id=$2", cancellationToken, guildId, targetId) as string;
            if (!new[] { "R1", "R2", "R3", "R4" }.Contains(role) || !CanSetRole(actorRank, targetRank, role))
            {
                return RealmResultCode.Conflict;
            }

            await ExecuteAsync(db, tx, "UPDATE guild_member SET rank=$1,state_version=state_version+1 WHERE guild_id=$2 AND account_id=$3", role, guildId, targetId, cancellationToken);
            return RealmResultCode.Success;
        }, cancellationToken);
    }

    public Task<RealmMutationResult> TransferLeadershipAsync(string actorId, string targetId, string guildId, string requestId, CancellationToken cancellationToken = default)
    {
        return MutateAsync(actorId, requestId, $"transfer:{guildId}:{targetId}", async (db, tx) =>
        {
            var actorRank = await ScalarAsync(db, tx, "SELECT rank FROM guild_member WHERE guild_id=$1 AND account_id=$2", cancellationToken, guildId, actorId) as string;
            var targetRank = await ScalarAsync(db, tx, "SELECT rank FROM guild_member WHERE guild_id=$1 AND account_id=$2", cancellationToken, guildId, targetId) as string;
            if (actorRank != "R5" || targetRank is null || targetId == actorId)
            {
                return RealmResultCode.Conflict;
            }

            await ExecuteAsync(db, tx, "UPDATE guild_member SET rank='R4' WHERE guild_id=$1 AND account_id=$2", guildId, actorId, cancellationToken);
            await ExecuteAsync(db, tx, "UPDATE guild_member SET rank='R5' WHERE guild_id=$1 AND account_id=$2", guildId, targetId, cancellationToken);
            await ExecuteAsync(db, tx, "UPDATE guild SET leader_account_id=$1,state_version=state_version+1 WHERE guild_id=$2", targetId, guildId, cancellationToken);
            return RealmResultCode.Success;
        }, cancellationToken);
    }

    public Task<RealmMutationResult> SuccessionOnLeaderRemovalAsync(string guildId, CancellationToken cancellationToken = default)
    {
        return TransactionRetry.RunAsync(() => SuccessionOnLeaderRemovalCoreAsync(guildId, cancellationToken), cancellationToken);
    }

    private async Task<RealmMutationResult> SuccessionOnLeaderRemovalCoreAsync(string guildId, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        var candidate = await ScalarAsync(db, tx, "SELECT account_id FROM guild_member WHERE guild_id=$1 AND rank <> 'R5' ORDER BY CASE rank WHEN 'R4' THEN 1 WHEN 'R3' THEN 2 WHEN 'R2' THEN 3 ELSE 4 END,joined_utc,account_id LIMIT 1", cancellationToken, guildId) as string;
        if (candidate is null)
        {
            await tx.CommitAsync(cancellationToken);
            return new RealmMutationResult { Code = RealmResultCode.Conflict };
        }

        await ExecuteAsync(db, tx, "UPDATE guild_member SET rank='R5' WHERE guild_id=$1 AND account_id=$2", guildId, candidate, cancellationToken);
        await ExecuteAsync(db, tx, "UPDATE guild SET leader_account_id=$1,leaderless_since_utc=NULL,state_version=state_version+1 WHERE guild_id=$2", candidate, guildId, cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new RealmMutationResult { Code = RealmResultCode.Success, Receipt = new RealmReceipt { ReceiptId = Guid.NewGuid().ToString("N") } };
    }

    public Task<RealmMutationResult> PurchaseRelocationWritAsync(string accountId, string guildId, string requestId, CancellationToken cancellationToken = default)
    {
        return MutateAsync(accountId, requestId, $"writ:{guildId}", async (db, tx) =>
        {
            var previousReceipt = await ScalarAsync(db, tx, "SELECT receipt_id FROM guild_writ_receipt WHERE account_id=$1 AND request_id=$2 FOR UPDATE", cancellationToken, accountId, requestId) as string;
            if (previousReceipt is not null)
            {
                return RealmResultCode.Success;
            }

            var balance = Convert.ToInt64(await ScalarAsync(db, tx, "SELECT balance FROM guild_contribution WHERE guild_id=$1 AND account_id=$2 FOR UPDATE", cancellationToken, guildId, accountId));
            if (balance < 1500)
            {
                return RealmResultCode.Conflict;
            }

            var already = Convert.ToInt64(await ScalarAsync(db, tx, "SELECT count(*) FROM guild_writ_receipt WHERE guild_id=$1 AND account_id=$2 AND utc_day >= (CURRENT_DATE - INTERVAL '6 days')", cancellationToken, guildId, accountId));
            if (already != 0)
            {
                return RealmResultCode.Conflict;
            }

            await ExecuteAsync(db, tx, "UPDATE guild_contribution SET balance=balance-1500,state_version=state_version+1 WHERE guild_id=$1 AND account_id=$2", guildId, accountId, cancellationToken);
            await ExecuteAsync(db, tx, "INSERT INTO guild_writ_receipt(guild_id,account_id,utc_day,request_id,receipt_id,payload_hash) VALUES($1,$2,CURRENT_DATE,$3,$4,$5)", guildId, accountId, requestId, Guid.NewGuid().ToString("N"), $"writ:{guildId}", cancellationToken);
            return RealmResultCode.Success;
        }, cancellationToken);
    }

    public Task<RealmMutationResult> DonateAsync(string accountId, string guildId, long amount, string requestId, CancellationToken cancellationToken = default)
    {
        return MutateAsync(accountId, requestId, $"donation:{guildId}:{amount}", async (db, tx) =>
        {
            if (amount <= 0)
            {
                return RealmResultCode.Conflict;
            }

            var member = await ScalarAsync(db, tx, "SELECT 1 FROM guild_member WHERE guild_id=$1 AND account_id=$2 FOR SHARE", cancellationToken, guildId, accountId);
            if (member is null)
            {
                return RealmResultCode.Conflict;
            }

            await ExecuteAsync(db, tx, "INSERT INTO guild_contribution(guild_id,account_id,balance,state_version) VALUES($1,$2,$3,1) ON CONFLICT(guild_id,account_id) DO UPDATE SET balance=guild_contribution.balance+$3,state_version=guild_contribution.state_version+1", guildId, accountId, amount, cancellationToken);
            return RealmResultCode.Success;
        }, cancellationToken);
    }

    private Task<RealmMutationResult> MutateAsync(string accountId, string requestId, string payload, Func<NpgsqlConnection, NpgsqlTransaction, Task<RealmResultCode>> operation, CancellationToken cancellationToken)
    {
        return TransactionRetry.RunAsync(() => MutateCoreAsync(accountId, requestId, payload, operation, cancellationToken), cancellationToken);
    }

    private async Task<RealmMutationResult> MutateCoreAsync(string accountId, string requestId, string payload, Func<NpgsqlConnection, NpgsqlTransaction, Task<RealmResultCode>> operation, CancellationToken cancellationToken)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        var existing = await ReadReceiptAsync(db, tx, accountId, requestId, cancellationToken);
        if (existing is not null)
        {
            if (existing.Value.PayloadHash != payload)
            {
                return new RealmMutationResult { Code = RealmResultCode.Conflict };
            }

            await tx.CommitAsync(cancellationToken);
            return new RealmMutationResult { Code = RealmResultCode.Success, Receipt = new RealmReceipt { ReceiptId = existing.Value.ReceiptId, Replayed = true } };
        }

        var code = await operation(db, tx);
        if (code != RealmResultCode.Success)
        {
            await tx.RollbackAsync(cancellationToken);
            return new RealmMutationResult { Code = code };
        }

        var receiptId = Guid.NewGuid().ToString("N");
        await ExecuteAsync(db, tx, "INSERT INTO guild_receipt(account_id,request_id,payload_hash,receipt_id) VALUES($1,$2,$3,$4)", accountId, requestId, payload, receiptId, cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new RealmMutationResult { Code = RealmResultCode.Success, Receipt = new RealmReceipt { ReceiptId = receiptId } };
    }

    private static bool CanManage(string? actor, string? target)
    {
        return actor is "R4" or "R5" && target is not null && target != "R5" && Rank(actor) > Rank(target);
    }

    private static bool CanSetRole(string? actor, string? target, string role)
    {
        return actor == "R5" && target is not null && target != "R5" || actor == "R4" && target is not null && target != "R5" && Rank(role) <= 3;
    }

    private static int Rank(string? rank)
    {
        return rank switch { "R5" => 5, "R4" => 4, "R3" => 3, "R2" => 2, _ => 1 };
    }

    private static async Task<(string ReceiptId, string PayloadHash)?> ReadReceiptAsync(NpgsqlConnection db, NpgsqlTransaction tx, string accountId, string requestId, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT receipt_id,payload_hash FROM guild_receipt WHERE account_id=$1 AND request_id=$2 FOR UPDATE", db, tx);
        command.Parameters.AddWithValue(accountId);
        command.Parameters.AddWithValue(requestId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? (reader.GetString(0), reader.GetString(1)) : null;
    }

    private static async Task<object?> ScalarAsync(NpgsqlConnection db, NpgsqlTransaction tx, string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = new NpgsqlCommand(sql, db, tx);
        for (var i = 0; i < values.Length; i++) command.Parameters.AddWithValue(values[i]);
        return await command.ExecuteScalarAsync(cancellationToken);
    }

    private static async Task ExecuteAsync(NpgsqlConnection db, NpgsqlTransaction tx, string sql, params object[] values)
    {
        var cancellationToken = values.Length > 0 && values[^1] is CancellationToken token ? token : CancellationToken.None;
        if (values.Length > 0 && values[^1] is CancellationToken) values = values[..^1];
        await using var command = new NpgsqlCommand(sql, db, tx);
        for (var i = 0; i < values.Length; i++) command.Parameters.AddWithValue(values[i]);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
