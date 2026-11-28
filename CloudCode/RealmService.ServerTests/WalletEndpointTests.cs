using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[NonParallelizable]
public sealed class WalletEndpointTests
{
    [SetUp]
    public async Task Reset()
    {
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("TRUNCATE wallet_ledger,wallet_paid CASCADE", db);
        await command.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task ReceiptLookupReturnsFoundForOwnedSpend()
    {
        using var client = CreateClient("wallet-http-owner");
        await client.PostAsJsonAsync("/v1/wallet/spend", new { amount = 1, reason = "spend", requestId = "missing-funding" });
        var authority = new WalletAuthority(TestDatabase.Connection);
        await authority.CreditPaidAsync("wallet-http-owner", 10, "iap_grant", "test", "funding");
        await client.PostAsJsonAsync("/v1/wallet/spend", new { amount = 3, reason = "spend", requestId = "owned-spend" });
        var response = await client.PostAsJsonAsync("/v1/wallet/receipt", new { requestId = "owned-spend" });
        var body = await response.Content.ReadAsStringAsync();
        Assert.That(body, Does.Contain("\"found\":true"));
        Assert.That(body, Does.Contain("\"code\":\"Found\""));
        Assert.That(body, Does.Contain("\"receiptId\""));
    }

    [Test]
    public async Task ReceiptLookupReturnsFoundFalseForMissingOrOtherAccountRequest()
    {
        var authority = new WalletAuthority(TestDatabase.Connection);
        await authority.CreditPaidAsync("wallet-other", 10, "iap_grant", "test", "funding");
        await authority.SpendPaidAsync("wallet-other", 3, "spend", "other-request");
        using var client = CreateClient("wallet-http-owner");
        var missing = await client.PostAsJsonAsync("/v1/wallet/receipt", new { requestId = "not-present" });
        var other = await client.PostAsJsonAsync("/v1/wallet/receipt", new { requestId = "other-request" });
        Assert.That(await missing.Content.ReadAsStringAsync(), Is.EqualTo("{\"found\":false,\"code\":\"NotFound\",\"receiptId\":null,\"balance\":{\"paidBalance\":0,\"debt\":0}}"));
        Assert.That(await other.Content.ReadAsStringAsync(), Is.EqualTo("{\"found\":false,\"code\":\"NotFound\",\"receiptId\":null,\"balance\":{\"paidBalance\":0,\"debt\":0}}"));
    }

    [Test]
    public async Task ReplayedSpendReceiptLookupReturnsTheOriginalReceipt()
    {
        var authority = new WalletAuthority(TestDatabase.Connection);
        await authority.CreditPaidAsync("wallet-replay", 10, "iap_grant", "test", "funding");
        var first = await authority.SpendPaidAsync("wallet-replay", 3, "spend", "replay-request");
        var replay = await authority.SpendPaidAsync("wallet-replay", 3, "spend", "replay-request");
        Assert.That(replay.Replayed, Is.True);
        Assert.That(replay.ReceiptId, Is.EqualTo(first.ReceiptId));
        using var client = CreateClient("wallet-replay");
        var response = await client.PostAsJsonAsync("/v1/wallet/receipt", new { requestId = "replay-request" });
        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain(first.ReceiptId!));
    }

    private static HttpClient CreateClient(string accountId)
    {
        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", "wallet-test-key");
        Environment.SetEnvironmentVariable("REALM_PG_CONN", TestDatabase.Connection);
        var client = new WebApplicationFactory<Program>().CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", "wallet-test-key");
        client.DefaultRequestHeaders.Add("X-Account-Id", accountId);
        return client;
    }
}
