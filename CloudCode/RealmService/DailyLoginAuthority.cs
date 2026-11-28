using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

public sealed class DailyLoginAuthority
{
    private readonly string connectionString;

    public DailyLoginAuthority(string connectionString)
    {
        this.connectionString = connectionString;
    }

    public Task<RealmMutationResult> ClaimAsync(string accountId, string requestId, DateTime serverUtc, CancellationToken cancellationToken = default)
    {
        return TransactionRetry.RunAsync(() => ClaimCoreAsync(accountId, requestId, serverUtc, cancellationToken), cancellationToken);
    }

    private async Task<RealmMutationResult> ClaimCoreAsync(string accountId, string requestId, DateTime serverUtc, CancellationToken cancellationToken = default)
    {
        var day = serverUtc.Date;
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        var previous = await ScalarAsync(db, tx, "SELECT receipt_id FROM daily_login_claim WHERE account_id=$1 AND utc_day=$2 FOR UPDATE", cancellationToken, accountId, day) as string;
        if (previous is not null)
        {
            await tx.CommitAsync(cancellationToken);
            return new RealmMutationResult { Code = RealmResultCode.Conflict, Receipt = new RealmReceipt { ReceiptId = previous, Replayed = true } };
        }

        var priorDay = await ScalarAsync(db, tx, "SELECT last_claim_day FROM daily_login_progress WHERE account_id=$1 FOR UPDATE", cancellationToken, accountId);
        var cycle = priorDay is DateTime last && last.Date == day.AddDays(-1) ? Convert.ToInt32(await ScalarAsync(db, tx, "SELECT cycle_day FROM daily_login_progress WHERE account_id=$1", cancellationToken, accountId)) % 7 + 1 : 1;
        var receiptId = Guid.NewGuid().ToString("N");
        var inserted = await ExecuteCountAsync(db, tx, "INSERT INTO daily_login_claim(account_id,utc_day,state_version,receipt_id,request_id,payload_hash) VALUES($1,$2,1,$3,$4,$5) ON CONFLICT DO NOTHING", cancellationToken, accountId, day, receiptId, requestId, day.ToString("yyyy-MM-dd"));
        if (inserted != 1)
        {
            await tx.RollbackAsync(cancellationToken);
            return new RealmMutationResult { Code = RealmResultCode.Conflict };
        }
        await ExecuteAsync(db, tx, "INSERT INTO daily_login_progress(account_id,last_claim_day,cycle_day) VALUES($1,$2,$3) ON CONFLICT(account_id) DO UPDATE SET last_claim_day=$2,cycle_day=$3", cancellationToken, accountId, day, cycle);
        await tx.CommitAsync(cancellationToken);
        return new RealmMutationResult { Code = RealmResultCode.Success, Receipt = new RealmReceipt { ReceiptId = receiptId } };
    }

    public Task<RealmMutationResult> ClaimQuestAsync(string accountId, string questId, string requestId, DateTime serverUtc, CancellationToken cancellationToken = default)
    {
        return TransactionRetry.RunAsync(() => ClaimQuestCoreAsync(accountId, questId, requestId, serverUtc, cancellationToken), cancellationToken);
    }

    private async Task<RealmMutationResult> ClaimQuestCoreAsync(string accountId, string questId, string requestId, DateTime serverUtc, CancellationToken cancellationToken = default)
    {
        var day = serverUtc.Date;
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        var existing = await ScalarAsync(db, tx, "SELECT receipt_id FROM quest_claim WHERE account_id=$1 AND quest_id=$2 AND utc_day=$3 FOR UPDATE", cancellationToken, accountId, questId, day) as string;
        if (existing is not null)
        {
            await tx.CommitAsync(cancellationToken);
            return new RealmMutationResult { Code = RealmResultCode.Conflict, Receipt = new RealmReceipt { ReceiptId = existing, Replayed = true } };
        }

        var receiptId = Guid.NewGuid().ToString("N");
        var inserted = await ExecuteCountAsync(db, tx, "INSERT INTO quest_claim(account_id,quest_id,utc_day,state_version,receipt_id,request_id,payload_hash) VALUES($1,$2,$3,1,$4,$5,$6) ON CONFLICT DO NOTHING", cancellationToken, accountId, questId, day, receiptId, requestId, questId);
        if (inserted != 1)
        {
            await tx.RollbackAsync(cancellationToken);
            return new RealmMutationResult { Code = RealmResultCode.Conflict };
        }
        await tx.CommitAsync(cancellationToken);
        return new RealmMutationResult { Code = RealmResultCode.Success, Receipt = new RealmReceipt { ReceiptId = receiptId } };
    }

    private static async Task<object?> ScalarAsync(NpgsqlConnection db, NpgsqlTransaction tx, string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = new NpgsqlCommand(sql, db, tx);
        for (var i = 0; i < values.Length; i++) command.Parameters.AddWithValue(values[i]);
        return await command.ExecuteScalarAsync(cancellationToken);
    }

    private static async Task ExecuteAsync(NpgsqlConnection db, NpgsqlTransaction tx, string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = new NpgsqlCommand(sql, db, tx);
        for (var i = 0; i < values.Length; i++) command.Parameters.AddWithValue(values[i]);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<int> ExecuteCountAsync(NpgsqlConnection db, NpgsqlTransaction tx, string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = new NpgsqlCommand(sql, db, tx);
        for (var i = 0; i < values.Length; i++) command.Parameters.AddWithValue(values[i]);
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
