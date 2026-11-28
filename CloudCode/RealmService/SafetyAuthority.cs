using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

public sealed class SafetyAuthority
{
    private readonly string connectionString;

    public SafetyAuthority(string connectionString)
    {
        this.connectionString = connectionString;
    }

    public Task<RealmMutationResult> SubmitReportAsync(string reporter, string reported, string reason, string requestId, DateTime serverUtc, CancellationToken cancellationToken = default)
    {
        return SubmitReportAsync(reporter, reported, reason, null, requestId, serverUtc, cancellationToken);
    }

    public Task<RealmMutationResult> SubmitReportAsync(string reporter, string reported, string reason, string? chatExcerpt, string requestId, DateTime serverUtc, CancellationToken cancellationToken = default)
    {
        return TransactionRetry.RunAsync(() => SubmitReportCoreAsync(reporter, reported, reason, chatExcerpt, requestId, serverUtc, cancellationToken), cancellationToken);
    }

    private async Task<RealmMutationResult> SubmitReportCoreAsync(string reporter, string reported, string reason, string? chatExcerpt, string requestId, DateTime serverUtc, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        var existing = await ScalarAsync(db, tx, "SELECT receipt_id FROM safety_reports WHERE reporter=$1 AND request_id=$2 FOR UPDATE", cancellationToken, reporter, requestId) as string;
        if (existing is not null)
        {
            await tx.CommitAsync(cancellationToken);
            return new RealmMutationResult { Code = RealmResultCode.Success, Receipt = new RealmReceipt { ReceiptId = existing, Replayed = true } };
        }

        var count = Convert.ToInt64(await ScalarAsync(db, tx, "SELECT count(*) FROM safety_reports WHERE reporter=$1 AND created_utc >= $2::date AND created_utc < ($2::date + INTERVAL '1 day')", cancellationToken, reporter, serverUtc));
        if (count >= 10)
        {
            await tx.RollbackAsync(cancellationToken);
            return new RealmMutationResult { Code = RealmResultCode.Conflict };
        }

        var receipt = Guid.NewGuid().ToString("N");
        await ExecuteAsync(db, tx, "INSERT INTO safety_reports(report_id,reporter,reported,reason,note,status,created_utc,request_id,receipt_id) VALUES($1,$2,$3,$4,$5,'Queued',$6,$7,$1)", cancellationToken, receipt, reporter, reported, reason, (object?)chatExcerpt ?? DBNull.Value, serverUtc, requestId);
        await tx.CommitAsync(cancellationToken);
        return new RealmMutationResult { Code = RealmResultCode.Success, Receipt = new RealmReceipt { ReceiptId = receipt } };
    }

    public async Task<RealmMutationResult> SetBlockAsync(string accountId, string blocked, bool enabled, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(enabled ? "INSERT INTO safety_block(account_id,blocked_account_ref) VALUES($1,$2) ON CONFLICT DO NOTHING" : "DELETE FROM safety_block WHERE account_id=$1 AND blocked_account_ref=$2", db);
        command.Parameters.AddWithValue(accountId);
        command.Parameters.AddWithValue(blocked);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return new RealmMutationResult { Code = RealmResultCode.Success, Receipt = new RealmReceipt { ReceiptId = Guid.NewGuid().ToString("N") } };
    }

    public async Task<RealmMutationResult> SetMuteAsync(string accountId, string muted, bool enabled, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var schema = new NpgsqlCommand("CREATE TABLE IF NOT EXISTS safety_mute(account_id text NOT NULL,muted_account_ref text NOT NULL,created_utc timestamptz NOT NULL DEFAULT now(),PRIMARY KEY(account_id,muted_account_ref))", db);
        await schema.ExecuteNonQueryAsync(cancellationToken);
        await using var command = new NpgsqlCommand(enabled ? "INSERT INTO safety_mute(account_id,muted_account_ref) VALUES($1,$2) ON CONFLICT DO NOTHING" : "DELETE FROM safety_mute WHERE account_id=$1 AND muted_account_ref=$2", db);
        command.Parameters.AddWithValue(accountId);
        command.Parameters.AddWithValue(muted);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return new RealmMutationResult { Code = RealmResultCode.Success, Receipt = new RealmReceipt { ReceiptId = Guid.NewGuid().ToString("N") } };
    }

    public async Task<bool> IsChatSendAllowedAsync(string sender, string recipient, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var schema = new NpgsqlCommand("CREATE TABLE IF NOT EXISTS safety_mute(account_id text NOT NULL,muted_account_ref text NOT NULL,created_utc timestamptz NOT NULL DEFAULT now(),PRIMARY KEY(account_id,muted_account_ref))", db);
        await schema.ExecuteNonQueryAsync(cancellationToken);
        await using var command = new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM safety_block WHERE account_id=$1 AND blocked_account_ref=$2) OR EXISTS(SELECT 1 FROM safety_mute WHERE account_id=$1 AND muted_account_ref=$2)", db);
        command.Parameters.AddWithValue(recipient);
        command.Parameters.AddWithValue(sender);
        return !Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken));
    }

    public async Task<bool> IsAccountMutedAsync(string accountId, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var schema = new NpgsqlCommand("CREATE TABLE IF NOT EXISTS safety_mute(account_id text NOT NULL,muted_account_ref text NOT NULL,created_utc timestamptz NOT NULL DEFAULT now(),PRIMARY KEY(account_id,muted_account_ref))", db);
        await schema.ExecuteNonQueryAsync(cancellationToken);
        await using var command = new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM safety_mute WHERE muted_account_ref=$1)", db);
        command.Parameters.AddWithValue(accountId);
        return Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken));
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
}
