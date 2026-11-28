using Npgsql;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[NonParallelizable]
public sealed class WalletAuthorityTests
{
    [SetUp]
    public async Task ResetWallet()
    {
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("TRUNCATE wallet_ledger,wallet_paid CASCADE", db);
        await command.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task TwentyConcurrentSpendsNeverOverdraw()
    {
        var authority = new WalletAuthority(TestDatabase.Connection);
        await authority.CreditPaidAsync("wallet-account", 100, "iap_grant", "test", "credit");
        var results = await Task.WhenAll(Enumerable.Range(1, 20).Select(i => authority.SpendPaidAsync("wallet-account", 10, "spend", $"spend-{i}")));
        Assert.That(results.Count(x => x.Code == "Success"), Is.EqualTo(10));
        Assert.That((await authority.GetWalletBalanceAsync("wallet-account")).PaidBalance, Is.EqualTo(0));
    }

    [Test]
    public async Task ReplayReturnsOriginalReceipt()
    {
        var authority = new WalletAuthority(TestDatabase.Connection);
        await authority.CreditPaidAsync("wallet-account", 50, "iap_grant", "test", "credit");
        var first = await authority.SpendPaidAsync("wallet-account", 10, "spend", "same-request");
        var replay = await authority.SpendPaidAsync("wallet-account", 10, "spend", "same-request");
        Assert.That(replay.Replayed, Is.True);
        Assert.That(replay.ReceiptId, Is.EqualTo(first.ReceiptId));
    }

    [Test]
    public async Task RefundWithInsufficientBalanceCreatesDebt()
    {
        var authority = new WalletAuthority(TestDatabase.Connection);
        await authority.CreditPaidAsync("wallet-account", 1, "iap_grant", "receipt", "credit");
        await authority.SpendPaidAsync("wallet-account", 1, "spend", "spend");
        var result = await authority.RevokeOnRefundAsync("wallet-account", "receipt");
        Assert.That(result.Code, Is.EqualTo("Success"));
        Assert.That(result.Balance.Debt, Is.GreaterThan(0));
    }
}
