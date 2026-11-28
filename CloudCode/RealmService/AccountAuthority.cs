using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

public sealed record AccountAuthorityResult(string State, string? ErrorCode = null, string? ReceiptId = null, string? ExportId = null, long? GraceEndsUtcMs = null);

public sealed class PostgresAccountAuthority
{
    private readonly string connectionString;

    public PostgresAccountAuthority(string connectionString) => this.connectionString = connectionString;

    public Task<int> ExecuteDueDeletionsAsync(DateTimeOffset nowUtc, ICloudSaveDeletionAdapter cloudSaveDeletion, CancellationToken cancellationToken = default)
    {
        return new AccountDeletionJob(connectionString).ExecuteDueDeletionsAsync(nowUtc, cloudSaveDeletion, cancellationToken);
    }

    public Task<AccountDataExport> AccountDataExportAsync(string accountId, string requestId, DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        return new AccountDeletionJob(connectionString).ExportAsync(accountId, requestId, nowUtc, cancellationToken);
    }

    public async Task<AccountAuthorityResult> RequestDeletionAsync(string accountId, string requestId, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("INSERT INTO deletion_request(account_id,requested_utc,execute_after_utc,request_id,receipt_id) VALUES($1,now(),now()+INTERVAL '30 days',$2,$3) ON CONFLICT(account_id) DO NOTHING RETURNING receipt_id", db);
        command.Parameters.AddWithValue(accountId);
        command.Parameters.AddWithValue(requestId);
        command.Parameters.AddWithValue(Guid.NewGuid().ToString("N"));
        var receipt = await command.ExecuteScalarAsync(cancellationToken) as string;
        if (receipt is null)
        {
            await using var existing = new NpgsqlCommand("SELECT receipt_id FROM deletion_request WHERE account_id=$1", db);
            existing.Parameters.AddWithValue(accountId);
            receipt = await existing.ExecuteScalarAsync(cancellationToken) as string;
        }

        await using var graceQuery = new NpgsqlCommand("SELECT extract(epoch from execute_after_utc)*1000 FROM deletion_request WHERE account_id=$1", db);
        graceQuery.Parameters.AddWithValue(accountId);
        var graceValue = await graceQuery.ExecuteScalarAsync(cancellationToken);
        return new AccountAuthorityResult("Pending", ReceiptId: receipt, GraceEndsUtcMs: graceValue is null ? null : Convert.ToInt64(graceValue));
    }

    public async Task<AccountAuthorityResult> CancelDeletionAsync(string accountId, string requestId, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var existing = new NpgsqlCommand("SELECT status,cancel_request_id,cancel_receipt_id FROM deletion_request WHERE account_id=$1", db);
        existing.Parameters.AddWithValue(accountId);
        await using var reader = await existing.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken)) return new AccountAuthorityResult("Rejected", "CONFLICT");
        var status = reader.GetString(0);
        var priorRequest = reader.IsDBNull(1) ? null : reader.GetString(1);
        var priorReceipt = reader.IsDBNull(2) ? null : reader.GetString(2);
        await reader.CloseAsync();
        if (priorRequest == requestId && priorReceipt is not null) return new AccountAuthorityResult("Cancelled", ReceiptId: priorReceipt);
        await using var command = new NpgsqlCommand("UPDATE deletion_request SET status='Cancelled',state_version=state_version+1,cancel_request_id=$2,cancel_receipt_id=$3 WHERE account_id=$1 AND status='Pending' AND execute_after_utc>now() RETURNING cancel_receipt_id", db);
        command.Parameters.AddWithValue(accountId);
        command.Parameters.AddWithValue(requestId);
        command.Parameters.AddWithValue(Guid.NewGuid().ToString("N"));
        var receipt = await command.ExecuteScalarAsync(cancellationToken) as string;
        return receipt is null ? new AccountAuthorityResult("Rejected", "CONFLICT") : new AccountAuthorityResult("Cancelled", ReceiptId: receipt);
    }

    public async Task<AccountAuthorityResult> GetDeletionStatusAsync(string accountId, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("SELECT status,extract(epoch from execute_after_utc)*1000 FROM deletion_request WHERE account_id=$1", db);
        command.Parameters.AddWithValue(accountId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return new AccountAuthorityResult("None");
        }

        var state = reader.GetString(0);
        var grace = reader.IsDBNull(1) ? (long?)null : Convert.ToInt64(reader.GetDouble(1));
        return new AccountAuthorityResult(state, GraceEndsUtcMs: grace);
    }

    public async Task<AccountAuthorityResult> RequestDataExportAsync(string accountId, string requestId, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("INSERT INTO data_export_job(export_id,account_id,requested_utc,request_id,receipt_id) VALUES($1,$2,now(),$3,$4) ON CONFLICT(account_id,request_id) DO NOTHING", db);
        var exportId = Guid.NewGuid().ToString("N");
        command.Parameters.AddWithValue(exportId);
        command.Parameters.AddWithValue(accountId);
        command.Parameters.AddWithValue(requestId);
        command.Parameters.AddWithValue(Guid.NewGuid().ToString("N"));
        await command.ExecuteNonQueryAsync(cancellationToken);
        return new AccountAuthorityResult("Pending", ExportId: exportId);
    }

    public async Task<int> ProcessDueDeletionsAsync(CancellationToken cancellationToken = default)
    {
        return await ProcessDueDeletionsAsync(new UnavailableCloudSaveDeletionAdapter(), cancellationToken);
    }

    public async Task<int> ProcessDueDeletionsAsync(ICloudSaveDeletionAdapter cloudSaveDeletion, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var transaction = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        await using var select = new NpgsqlCommand("SELECT account_id FROM deletion_request WHERE status='Pending' AND execute_after_utc<=now() FOR UPDATE", db, transaction);
        await using var reader = await select.ExecuteReaderAsync(cancellationToken);
        var accounts = new List<string>();
        while (await reader.ReadAsync(cancellationToken)) accounts.Add(reader.GetString(0));
        await reader.CloseAsync();
        foreach (var accountId in accounts)
        {
            if (!await cloudSaveDeletion.DeletePlayerDataAsync(accountId, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return 0;
            }

            await using var commands = new NpgsqlCommand("UPDATE guild SET leader_account_id=NULL,leaderless_since_utc=now() WHERE leader_account_id=$1; DELETE FROM guild_member WHERE account_id=$1; DELETE FROM mail_attachment WHERE message_id IN (SELECT message_id FROM mail_message WHERE recipient_account_id=$1 OR sender_account_id=$1); DELETE FROM mail_message WHERE recipient_account_id=$1 OR sender_account_id=$1; DELETE FROM safety_block WHERE account_id=$1 OR blocked_account_ref=$1; DELETE FROM safety_reports WHERE reporter=$1 OR reported=$1; DELETE FROM safety_report WHERE reporter_account_id=$1 OR reported_account_ref=$1; DELETE FROM quest_claim WHERE account_id=$1; DELETE FROM daily_login_claim WHERE account_id=$1; DELETE FROM daily_login_progress WHERE account_id=$1; UPDATE iap_receipt SET account_id='deleted:'||receipt_id WHERE account_id=$1; UPDATE iap_grant SET account_id='deleted:'||grant_id WHERE account_id=$1; UPDATE iap_subscription SET account_id='deleted:'||subscription_id WHERE account_id=$1; UPDATE realm_cell SET owner_account_id=NULL,occupancy_version=occupancy_version+1 WHERE owner_account_id=$1; DELETE FROM realm_base WHERE account_id=$1; UPDATE deletion_request SET status='Completed',state_version=state_version+1 WHERE account_id=$1", db, transaction);
            commands.Parameters.AddWithValue(accountId);
            await commands.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return accounts.Count;
    }
}
