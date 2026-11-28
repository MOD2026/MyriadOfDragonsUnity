using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[NonParallelizable]
public sealed class RealmClientDatabaseRouteTests
{
    [SetUp]
    public async Task Reset()
    {
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("ALTER TABLE mail_attachment ADD COLUMN IF NOT EXISTS grant_kind text NULL; ALTER TABLE mail_attachment ADD COLUMN IF NOT EXISTS grant_amount bigint NULL; ALTER TABLE deletion_request ADD COLUMN IF NOT EXISTS cancel_request_id text NULL; ALTER TABLE deletion_request ADD COLUMN IF NOT EXISTS cancel_receipt_id text NULL; TRUNCATE mail_receipt,mail_attachment,mail_message,deletion_request CASCADE", db);
        await command.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task MailMarkReadIsOwnerScopedAndReplays()
    {
        var messageId = "mail-owner-" + Guid.NewGuid().ToString("N");
        await SeedMail(messageId, "mail-owner", null);
        using var owner = CreateClient("mail-owner");
        var first = await owner.PostAsJsonAsync("/v1/realm/MailMarkRead", new { mailId = messageId, requestId = "read-1" });
        var firstBody = await first.Content.ReadFromJsonAsync<RealmMutationResult>();
        var replay = await owner.PostAsJsonAsync("/v1/realm/MailMarkRead", new { mailId = messageId, requestId = "read-1" });
        var replayBody = await replay.Content.ReadFromJsonAsync<RealmMutationResult>();
        using var other = CreateClient("mail-other");
        var denied = await other.PostAsJsonAsync("/v1/realm/MailMarkRead", new { mailId = messageId, requestId = "read-other" });
        Assert.That(firstBody!.Code, Is.EqualTo(RealmResultCode.Success));
        Assert.That(replayBody!.Receipt!.ReceiptId, Is.EqualTo(firstBody.Receipt!.ReceiptId));
        Assert.That(replayBody.Receipt.Replayed, Is.True);
        Assert.That(denied.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await denied.Content.ReadFromJsonAsync<RealmMutationResult>())!.Code, Is.EqualTo(RealmResultCode.Conflict));
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var check = new NpgsqlCommand("SELECT unread FROM mail_message WHERE message_id=$1", db);
        check.Parameters.AddWithValue(messageId);
        Assert.That((bool)(await check.ExecuteScalarAsync())!, Is.False);
    }

    [Test]
    public async Task MailInboxReturnsAttachmentShape()
    {
        var messageId = "mail-shape-" + Guid.NewGuid().ToString("N");
        var attachmentId = "attachment-shape-" + Guid.NewGuid().ToString("N");
        await SeedMail(messageId, "mail-shape", attachmentId);
        using var client = CreateClient("mail-shape");
        var response = await client.PostAsJsonAsync("/v1/realm/MailInbox", new { page = 0, pageSize = 10 });
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var message = json.RootElement.GetProperty("messages")[0];
        var attachment = message.GetProperty("attachments")[0];
        Assert.That(message.GetProperty("category").GetString(), Is.EqualTo("System"));
        Assert.That(message.GetProperty("isRead").GetBoolean(), Is.False);
        Assert.That(attachment.GetProperty("attachmentId").GetString(), Is.EqualTo(attachmentId));
        Assert.That(attachment.GetProperty("kind").GetString(), Is.EqualTo("Materials"));
        Assert.That(attachment.GetProperty("amount").GetInt64(), Is.EqualTo(100));
    }

    [Test]
    public async Task AccountDeletionRequestStartsGraceAndReplaysExistingGrace()
    {
        using var client = CreateClient("delete-request");
        var first = await client.PostAsJsonAsync("/v1/realm/AccountDeletionRequest", new { requestId = "delete-1" });
        var firstBody = await first.Content.ReadFromJsonAsync<AccountAuthorityResult>();
        var second = await client.PostAsJsonAsync("/v1/realm/AccountDeletionRequest", new { requestId = "delete-2" });
        var secondBody = await second.Content.ReadFromJsonAsync<AccountAuthorityResult>();
        Assert.That(firstBody!.State, Is.EqualTo("Pending"));
        Assert.That(firstBody.GraceEndsUtcMs, Is.GreaterThan(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
        Assert.That(secondBody!.GraceEndsUtcMs, Is.EqualTo(firstBody.GraceEndsUtcMs));
        Assert.That(secondBody.ReceiptId, Is.EqualTo(firstBody.ReceiptId));
    }

    [Test]
    public async Task AccountDeletionCancelIsAllowedAndReplays()
    {
        using var client = CreateClient("delete-cancel");
        await client.PostAsJsonAsync("/v1/realm/AccountDeletionRequest", new { requestId = "delete-start" });
        var first = await client.PostAsJsonAsync("/v1/realm/AccountDeletionCancel", new { requestId = "cancel-1" });
        var firstBody = await first.Content.ReadFromJsonAsync<AccountAuthorityResult>();
        var replay = await client.PostAsJsonAsync("/v1/realm/AccountDeletionCancel", new { requestId = "cancel-1" });
        var replayBody = await replay.Content.ReadFromJsonAsync<AccountAuthorityResult>();
        Assert.That(firstBody!.State, Is.EqualTo("Cancelled"));
        Assert.That(replayBody!.ReceiptId, Is.EqualTo(firstBody.ReceiptId));
    }

    [Test]
    public async Task AccountDeletionCancelAfterGraceIsRejected()
    {
        using var client = CreateClient("delete-expired");
        await client.PostAsJsonAsync("/v1/realm/AccountDeletionRequest", new { requestId = "delete-start" });
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var command = new NpgsqlCommand("UPDATE deletion_request SET execute_after_utc=now()-INTERVAL '1 second' WHERE account_id='delete-expired'", db);
            await command.ExecuteNonQueryAsync();
        }
        var response = await client.PostAsJsonAsync("/v1/realm/AccountDeletionCancel", new { requestId = "cancel-expired" });
        var body = await response.Content.ReadFromJsonAsync<AccountAuthorityResult>();
        Assert.That(body!.State, Is.EqualTo("Rejected"));
        Assert.That(body.ErrorCode, Is.EqualTo("CONFLICT"));
    }

    private static HttpClient CreateClient(string account)
    {
        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", "route-db-key");
        Environment.SetEnvironmentVariable("REALM_PG_CONN", TestDatabase.Connection);
        var client = new WebApplicationFactory<Program>().CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", "route-db-key");
        client.DefaultRequestHeaders.Add("X-Account-Id", account);
        return client;
    }

    private static async Task SeedMail(string messageId, string recipient, string? attachmentId)
    {
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var message = new NpgsqlCommand("INSERT INTO mail_message(message_id,recipient_account_id,category,subject_key,body_key) VALUES($1,$2,'System','subject','body')", db);
        message.Parameters.AddWithValue(messageId);
        message.Parameters.AddWithValue(recipient);
        await message.ExecuteNonQueryAsync();
        if (attachmentId is not null)
        {
            await using var attachment = new NpgsqlCommand("INSERT INTO mail_attachment(attachment_id,message_id,grant_kind,grant_amount) VALUES($1,$2,'Materials',100)", db);
            attachment.Parameters.AddWithValue(attachmentId);
            attachment.Parameters.AddWithValue(messageId);
            await attachment.ExecuteNonQueryAsync();
        }
    }
}
