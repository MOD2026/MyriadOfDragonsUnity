using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[NonParallelizable]
public sealed class MailEndpointTests
{
    [SetUp]
    public async Task ResetMail()
    {
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("TRUNCATE safety_block,mail_receipt,mail_attachment,mail_message CASCADE", db);
        await command.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task ClaimReplayReturnsOriginalReceipt()
    {
        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", "mail-test-key");
        Environment.SetEnvironmentVariable("REALM_PG_CONN", TestDatabase.Connection);
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", "mail-test-key");
        client.DefaultRequestHeaders.Add("X-Account-Id", "mail-recipient");
        var attachment = "attachment-" + Guid.NewGuid().ToString("N");
        var send = await client.PostAsJsonAsync("/v1/mail/send", new { recipientAccountId = "mail-recipient", category = "System", subjectKey = "subject", bodyKey = "body", attachmentId = attachment });
        Assert.That(send.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var first = await client.PostAsJsonAsync("/v1/mail/claim", new { attachmentId = attachment, requestId = "claim-1" });
        var firstBody = await first.Content.ReadFromJsonAsync<RealmMutationResult>();
        var replay = await client.PostAsJsonAsync("/v1/mail/claim", new { attachmentId = attachment, requestId = "claim-1" });
        var replayBody = await replay.Content.ReadFromJsonAsync<RealmMutationResult>();
        Assert.That(firstBody!.Receipt, Is.Not.Null);
        Assert.That(replayBody!.Receipt!.ReceiptId, Is.EqualTo(firstBody.Receipt!.ReceiptId));
        Assert.That(replayBody.Receipt.Replayed, Is.True);
    }

    [Test]
    public async Task BlockedSenderGetsConflict()
    {
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var command = new NpgsqlCommand("INSERT INTO safety_block(account_id,blocked_account_ref) VALUES('mail-recipient','mail-sender')", db);
            await command.ExecuteNonQueryAsync();
        }

        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", "mail-test-key");
        Environment.SetEnvironmentVariable("REALM_PG_CONN", TestDatabase.Connection);
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", "mail-test-key");
        client.DefaultRequestHeaders.Add("X-Account-Id", "mail-sender");
        var response = await client.PostAsJsonAsync("/v1/mail/send", new { recipientAccountId = "mail-recipient", category = "Player", subjectKey = "subject", bodyKey = "body", attachmentId = (string?)null });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    [Test]
    public async Task MissingServiceKeyIsUnauthorized()
    {
        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", "mail-test-key");
        using var client = new WebApplicationFactory<Program>().CreateClient();
        client.DefaultRequestHeaders.Add("X-Account-Id", "mail-recipient");
        var response = await client.PostAsJsonAsync("/v1/mail/inbox", new { page = 0, pageSize = 1 });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task MissingAccountHeaderIsBadRequest()
    {
        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", "mail-test-key");
        using var client = new WebApplicationFactory<Program>().CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", "mail-test-key");
        var response = await client.PostAsJsonAsync("/v1/mail/inbox", new { page = 0, pageSize = 1 });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task SendRouteReturnsMessageId()
    {
        using var client = CreateClient("mail-sender");
        var response = await client.PostAsJsonAsync("/v1/mail/send", new { recipientAccountId = "mail-recipient", category = "System", subjectKey = "subject", bodyKey = "body", attachmentId = (string?)null });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.Not.Empty);
    }

    [Test]
    public async Task InboxPagedRouteReturnsRecipientMessages()
    {
        using var client = CreateClient("mail-recipient");
        await client.PostAsJsonAsync("/v1/mail/send", new { recipientAccountId = "mail-recipient", category = "System", subjectKey = "subject", bodyKey = "body", attachmentId = (string?)null });
        var response = await client.PostAsJsonAsync("/v1/mail/inbox", new { page = 0, pageSize = 1 });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("MessageIds"));
    }

    [Test]
    public async Task ReadRouteReturnsOk()
    {
        using var client = CreateClient("mail-recipient");
        var send = await client.PostAsJsonAsync("/v1/mail/send", new { recipientAccountId = "mail-recipient", category = "System", subjectKey = "subject", bodyKey = "body", attachmentId = (string?)null });
        var inbox = await client.PostAsJsonAsync("/v1/mail/inbox", new { page = 0, pageSize = 1 });
        using var document = System.Text.Json.JsonDocument.Parse(await inbox.Content.ReadAsStringAsync());
        var messageId = document.RootElement.GetProperty("MessageIds")[0].GetString()!;
        var response = await client.PostAsJsonAsync("/v1/mail/read", new { messageId });
        Assert.That(send.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task DeleteRouteReturnsOk()
    {
        using var client = CreateClient("mail-recipient");
        var response = await client.PostAsJsonAsync("/v1/mail/delete", new { messageId = "missing" });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task UnreadRouteReturnsCount()
    {
        using var client = CreateClient("mail-recipient");
        var response = await client.PostAsJsonAsync("/v1/mail/unread", new { });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("UnreadCount"));
    }

    private static HttpClient CreateClient(string account)
    {
        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", "mail-test-key");
        Environment.SetEnvironmentVariable("REALM_PG_CONN", TestDatabase.Connection);
        var client = new WebApplicationFactory<Program>().CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", "mail-test-key");
        client.DefaultRequestHeaders.Add("X-Account-Id", account);
        return client;
    }
}
