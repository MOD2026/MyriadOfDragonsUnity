using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using MyriadOfDragons.CloudCode.RealmService;
using Npgsql;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[NonParallelizable]
public sealed class LogHygieneTests
{
    [SetUp]
    public async Task ResetMail()
    {
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("TRUNCATE mail_receipt,mail_attachment,mail_message CASCADE", db);
        await command.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task PurchaseAndMessagePathsDoNotPrintSensitiveValues()
    {
        const string purchaseToken = "purchase-token-log-sentinel";
        const string receiptId = "receipt-log-sentinel";
        const string chatText = "full-chat-text-log-sentinel";
        using var output = new StringWriter();
        var previousOut = Console.Out;
        var previousError = Console.Error;
        Console.SetOut(output);
        Console.SetError(output);
        try
        {
            using var rsa = RSA.Create(2048);
            var serviceAccount = JsonSerializer.Serialize(new
            {
                client_email = "realm@example.iam.gserviceaccount.com",
                private_key = rsa.ExportRSAPrivateKeyPem()
            });
            using var client = new HttpClient(new NoSensitiveLoggingHandler());
            var verifier = new GooglePlayPurchaseVerifier(client, "com.myriadofdragons", serviceAccount);
            _ = await verifier.VerifyAsync(purchaseToken, "gems_150");
            await new MailAuthority(TestDatabase.Connection).SendMailAsync("log-recipient", "log-sender", "System", receiptId, chatText);
        }
        finally
        {
            Console.SetOut(previousOut);
            Console.SetError(previousError);
        }

        var logs = output.ToString();
        Assert.That(logs, Does.Not.Contain(purchaseToken));
        Assert.That(logs, Does.Not.Contain(receiptId));
        Assert.That(logs, Does.Not.Contain(chatText));
    }

    private sealed class NoSensitiveLoggingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }
    }
}
