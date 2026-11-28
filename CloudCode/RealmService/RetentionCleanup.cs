using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

public sealed record RealmRetentionPolicy(int ChatDays, int MailDays, int ReportDays)
{
    public static RealmRetentionPolicy From(IConfiguration configuration)
    {
        return new RealmRetentionPolicy(Read(configuration, "REALM_CHAT_RETENTION_DAYS", 90), Read(configuration, "REALM_MAIL_RETENTION_DAYS", 90), Read(configuration, "REALM_REPORT_RETENTION_DAYS", 180));
    }

    private static int Read(IConfiguration configuration, string key, int fallback)
    {
        var raw = configuration[key] ?? Environment.GetEnvironmentVariable(key);
        return int.TryParse(raw, out var value) && value >= 0 ? value : fallback;
    }
}

public sealed class RetentionCleanupJob
{
    private readonly string connectionString;
    private readonly RealmRetentionPolicy policy;

    public RetentionCleanupJob(string connectionString, RealmRetentionPolicy policy)
    {
        this.connectionString = connectionString;
        this.policy = policy;
    }

    public async Task<RetentionCleanupResult> ExecuteAsync(DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var transaction = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        var mailCutoff = nowUtc.UtcDateTime.AddDays(-policy.MailDays);
        var reportCutoff = nowUtc.UtcDateTime.AddDays(-policy.ReportDays);
        var mailFilter = "m.created_utc < $1 AND NOT EXISTS (SELECT 1 FROM mail_attachment a WHERE a.message_id=m.message_id AND a.state='Available' AND (m.expires_utc IS NULL OR m.expires_utc + ($2 * interval '1 day') >= $3))";
        var mailAttachments = await ExecuteAsync(db, transaction, "DELETE FROM mail_attachment WHERE message_id IN (SELECT m.message_id FROM mail_message m WHERE " + mailFilter + ")", cancellationToken, mailCutoff, policy.MailDays, nowUtc.UtcDateTime);
        var mail = await ExecuteAsync(db, transaction, "DELETE FROM mail_message m WHERE " + mailFilter, cancellationToken, mailCutoff, policy.MailDays, nowUtc.UtcDateTime);
        var reports = await ExecuteAsync(db, transaction, "DELETE FROM safety_report WHERE created_utc < $1", cancellationToken, reportCutoff);
        reports += await ExecuteAsync(db, transaction, "DELETE FROM safety_reports WHERE created_utc < $1", cancellationToken, reportCutoff);
        var chat = await DeleteChatIfPresentAsync(db, transaction, nowUtc, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new RetentionCleanupResult(mail, chat, reports);
    }

    private async Task<int> DeleteChatIfPresentAsync(NpgsqlConnection db, NpgsqlTransaction transaction, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        await using var exists = new NpgsqlCommand("SELECT to_regclass('public.chat_message')::text", db, transaction);
        var table = await exists.ExecuteScalarAsync(cancellationToken);
        if (table is null || table is DBNull) return 0;
        return await ExecuteAsync(db, transaction, "DELETE FROM chat_message WHERE created_utc < $1", cancellationToken, nowUtc.UtcDateTime.AddDays(-policy.ChatDays));
    }

    private static async Task<int> ExecuteAsync(NpgsqlConnection db, NpgsqlTransaction transaction, string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = new NpgsqlCommand(sql, db, transaction);
        for (var index = 0; index < values.Length; index++) command.Parameters.AddWithValue(values[index]);
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

public sealed record RetentionCleanupResult(int MailDeleted, int ChatDeleted, int ReportsDeleted);
