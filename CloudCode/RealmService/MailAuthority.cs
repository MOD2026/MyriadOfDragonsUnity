using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

public sealed class MailAuthority
{
    private readonly string connectionString;

    public MailAuthority(string connectionString)
    {
        this.connectionString = connectionString;
    }

    public async Task<string> SendMailAsync(string recipient, string? sender, string category, string subjectKey, string bodyKey, string? attachmentId = null, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        if (sender is not null && Convert.ToInt64(await ScalarAsync(db, tx, "SELECT count(*) FROM safety_block WHERE account_id=$1 AND blocked_account_ref=$2", cancellationToken, recipient, sender)) != 0)
        {
            await tx.RollbackAsync(cancellationToken);
            throw new InvalidOperationException("MAIL_BLOCKED");
        }
        var messageId = Guid.NewGuid().ToString("N");
        await ExecuteAsync(db, tx, "INSERT INTO mail_message(message_id,recipient_account_id,sender_account_id,category,subject_key,body_key) VALUES($1,$2,$3,$4,$5,$6)", cancellationToken, messageId, recipient, sender ?? (object)DBNull.Value, category, subjectKey, bodyKey);
        if (attachmentId is not null)
        {
            await ExecuteAsync(db, tx, "INSERT INTO mail_attachment(attachment_id,message_id) VALUES($1,$2)", cancellationToken, attachmentId, messageId);
        }

        await tx.CommitAsync(cancellationToken);
        return messageId;
    }

    public async Task<IReadOnlyList<string>> ListInboxAsync(string accountId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("SELECT message_id FROM mail_message WHERE recipient_account_id=$1 AND deleted_utc IS NULL AND (expires_utc IS NULL OR expires_utc > now()) ORDER BY created_utc DESC LIMIT $2 OFFSET $3", db);
        command.Parameters.AddWithValue(accountId);
        command.Parameters.AddWithValue(Math.Clamp(pageSize, 1, 100));
        command.Parameters.AddWithValue(Math.Max(0, page) * Math.Clamp(pageSize, 1, 100));
        var result = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken)) result.Add(reader.GetString(0));
        return result;
    }

    public async Task<IReadOnlyList<MailInboxEntry>> ListInboxDetailsAsync(string accountId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        var size = Math.Clamp(pageSize, 1, 100);
        await using var command = new NpgsqlCommand("SELECT m.message_id,m.category,m.subject_key,coalesce(m.sender_account_id,''),extract(epoch from m.created_utc)*1000,m.unread,a.attachment_id,a.grant_kind,a.grant_amount,a.state FROM mail_message m LEFT JOIN mail_attachment a ON a.message_id=m.message_id WHERE m.recipient_account_id=$1 AND m.deleted_utc IS NULL AND (m.expires_utc IS NULL OR m.expires_utc > now()) ORDER BY m.created_utc DESC,a.attachment_id LIMIT $2 OFFSET $3", db);
        command.Parameters.AddWithValue(accountId);
        command.Parameters.AddWithValue(size);
        command.Parameters.AddWithValue(Math.Max(0, page) * size);
        var result = new List<MailInboxEntry>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var messageId = reader.GetString(0);
            var item = result.Find(x => x.MessageId == messageId);
            if (item is null)
            {
                item = new MailInboxEntry(messageId, reader.GetString(1), reader.GetString(2), reader.GetString(3), Convert.ToInt64(reader.GetDouble(4)), !reader.GetBoolean(5), new List<MailAttachmentSummary>());
                result.Add(item);
            }
            if (!reader.IsDBNull(6)) item.Attachments.Add(new MailAttachmentSummary(reader.GetString(6), reader.IsDBNull(7) ? null : reader.GetString(7), reader.IsDBNull(8) ? null : reader.GetInt64(8), reader.GetString(9)));
        }
        return result;
    }

    public Task MarkReadAsync(string accountId, string messageId, CancellationToken cancellationToken = default) => ExecuteMutationAsync("UPDATE mail_message SET unread=false WHERE message_id=$1 AND recipient_account_id=$2 AND deleted_utc IS NULL", cancellationToken, messageId, accountId);

    public async Task<int> GetUnreadCountAsync(string accountId, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("SELECT count(*) FROM mail_message WHERE recipient_account_id=$1 AND unread=true AND deleted_utc IS NULL AND (expires_utc IS NULL OR expires_utc > now())", db);
        command.Parameters.AddWithValue(accountId);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
    }

    public Task<RealmMutationResult> ClaimAttachmentAsync(string accountId, string attachmentId, string requestId, CancellationToken cancellationToken = default)
    {
        return TransactionRetry.RunAsync(() => ClaimAttachmentCoreAsync(accountId, attachmentId, requestId, cancellationToken), cancellationToken);
    }

    private async Task<RealmMutationResult> ClaimAttachmentCoreAsync(string accountId, string attachmentId, string requestId, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        var existing = await ScalarAsync(db, tx, "SELECT receipt_id FROM mail_receipt WHERE account_id=$1 AND request_id=$2 FOR UPDATE", cancellationToken, accountId, requestId) as string;
        if (existing is not null)
        {
            await tx.CommitAsync(cancellationToken);
            return new RealmMutationResult { Code = RealmResultCode.Success, Receipt = new RealmReceipt { ReceiptId = existing, Replayed = true } };
        }

        var attachment = await ReadAttachmentAsync(db, tx, attachmentId, cancellationToken);
        var messageOwner = attachment?.Owner;
        if (messageOwner != accountId)
        {
            await tx.RollbackAsync(cancellationToken);
            return new RealmMutationResult { Code = RealmResultCode.Conflict, AttachmentKind = attachment?.Kind, AttachmentAmount = attachment?.Amount };
        }

        var receiptId = Guid.NewGuid().ToString("N");
        var changed = await ExecuteCountAsync(db, tx, "UPDATE mail_attachment SET state='Claimed',claim_receipt_id=$1,claimed_utc=now() WHERE attachment_id=$2 AND state='Available'", cancellationToken, receiptId, attachmentId);
        if (changed != 1)
        {
            await tx.RollbackAsync(cancellationToken);
            return new RealmMutationResult { Code = RealmResultCode.Conflict, AttachmentKind = attachment?.Kind, AttachmentAmount = attachment?.Amount };
        }

        await ExecuteAsync(db, tx, "INSERT INTO mail_receipt(account_id,request_id,payload_hash,receipt_id,response_json) VALUES($1,$2,$3,$4,'{}')", cancellationToken, accountId, requestId, attachmentId, receiptId);
        await tx.CommitAsync(cancellationToken);
        return new RealmMutationResult { Code = RealmResultCode.Success, Receipt = new RealmReceipt { ReceiptId = receiptId }, AttachmentKind = attachment?.Kind, AttachmentAmount = attachment?.Amount };
    }

    private static async Task<(string Owner, string? Kind, long? Amount)?> ReadAttachmentAsync(NpgsqlConnection db, NpgsqlTransaction tx, string attachmentId, CancellationToken cancellationToken)
    {
        await using var columnCheck = new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM information_schema.columns WHERE table_name='mail_attachment' AND column_name='grant_kind')", db, tx);
        var hasGrantColumns = Convert.ToBoolean(await columnCheck.ExecuteScalarAsync(cancellationToken));
        var sql = hasGrantColumns
            ? "SELECT m.recipient_account_id,a.grant_kind,a.grant_amount FROM mail_attachment a JOIN mail_message m ON m.message_id=a.message_id WHERE a.attachment_id=$1 FOR UPDATE"
            : "SELECT m.recipient_account_id FROM mail_attachment a JOIN mail_message m ON m.message_id=a.message_id WHERE a.attachment_id=$1 FOR UPDATE";
        await using var command = new NpgsqlCommand(sql, db, tx);
        command.Parameters.AddWithValue(attachmentId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken)) return null;
        return hasGrantColumns
            ? (reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetInt64(2))
            : (reader.GetString(0), null, null);
    }

    public Task DeleteMailAsync(string accountId, string messageId, CancellationToken cancellationToken = default) => ExecuteMutationAsync("UPDATE mail_message SET deleted_utc=now() WHERE message_id=$1 AND recipient_account_id=$2", cancellationToken, messageId, accountId);

    public Task<RealmMutationResult> MarkReadAsync(string accountId, string messageId, string requestId, CancellationToken cancellationToken = default)
    {
        return TransactionRetry.RunAsync(async () =>
        {
            await using var db = new NpgsqlConnection(connectionString);
            await db.OpenAsync(cancellationToken);
            await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
            var existing = await ScalarAsync(db, tx, "SELECT receipt_id FROM mail_receipt WHERE account_id=$1 AND request_id=$2 FOR UPDATE", cancellationToken, accountId, requestId) as string;
            if (existing is not null)
            {
                await tx.CommitAsync(cancellationToken);
                return new RealmMutationResult { Code = RealmResultCode.Success, Receipt = new RealmReceipt { ReceiptId = existing, Replayed = true } };
            }

            var owner = await ScalarAsync(db, tx, "SELECT recipient_account_id FROM mail_message WHERE message_id=$1 AND deleted_utc IS NULL FOR SHARE", cancellationToken, messageId) as string;
            if (owner != accountId)
            {
                await tx.RollbackAsync(cancellationToken);
                return new RealmMutationResult { Code = RealmResultCode.Conflict };
            }

            await ExecuteAsync(db, tx, "UPDATE mail_message SET unread=false WHERE message_id=$1 AND recipient_account_id=$2", cancellationToken, messageId, accountId);
            var receipt = Guid.NewGuid().ToString("N");
            await ExecuteAsync(db, tx, "INSERT INTO mail_receipt(account_id,request_id,payload_hash,receipt_id,response_json) VALUES($1,$2,$3,$4,'{}')", cancellationToken, accountId, requestId, $"read:{messageId}", receipt);
            await tx.CommitAsync(cancellationToken);
            return new RealmMutationResult { Code = RealmResultCode.Success, Receipt = new RealmReceipt { ReceiptId = receipt } };
        }, cancellationToken);
    }

    private async Task ExecuteMutationAsync(string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, db);
        for (var i = 0; i < values.Length; i++) command.Parameters.AddWithValue(values[i]);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<object?> ScalarAsync(NpgsqlConnection db, NpgsqlTransaction tx, string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = new NpgsqlCommand(sql, db, tx);
        for (var i = 0; i < values.Length; i++) command.Parameters.AddWithValue(values[i]);
        return await command.ExecuteScalarAsync(cancellationToken);
    }

    private static async Task<int> ExecuteCountAsync(NpgsqlConnection db, NpgsqlTransaction tx, string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = new NpgsqlCommand(sql, db, tx);
        for (var i = 0; i < values.Length; i++) command.Parameters.AddWithValue(values[i]);
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task ExecuteAsync(NpgsqlConnection db, NpgsqlTransaction tx, string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = new NpgsqlCommand(sql, db, tx);
        for (var i = 0; i < values.Length; i++) command.Parameters.AddWithValue(values[i]);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

public sealed record MailInboxEntry(string MessageId, string Category, string Subject, string Sender, long SentUtcMs, bool IsRead, List<MailAttachmentSummary> Attachments);
public sealed record MailAttachmentSummary(string AttachmentId, string? Kind, long? Amount, string State);
