using Npgsql;
using NUnit.Framework;
using MyriadOfDragons.CloudCode.RealmService;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[TestFixture]
[NonParallelizable]
public sealed class IapAuthorityTests
{
    private readonly DateTimeOffset now = new(2026, 10, 19, 12, 0, 0, TimeSpan.Zero);

    [SetUp]
    public async Task SetUp()
    {
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("TRUNCATE iap_subscription,iap_grant,iap_receipt,wallet_ledger,wallet_paid CASCADE", db);
        await command.ExecuteNonQueryAsync();
        await using var drop = new NpgsqlCommand("ALTER TABLE wallet_ledger DROP CONSTRAINT IF EXISTS wallet_ledger_reason_check", db);
        await drop.ExecuteNonQueryAsync();
        await using var add = new NpgsqlCommand("ALTER TABLE wallet_ledger ADD CONSTRAINT wallet_ledger_reason_check CHECK(reason IN ('iap_grant','bundle_grant','ledger_claim','spend','refund_revoke') OR reason LIKE 'iap:%')", db);
        await add.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task ValidGemPurchaseCreditsPaidWalletAndReplays()
    {
        var verifier = new FakeVerifier(new VerifiedPurchase("token-150", "gems_150", 99, now));
        var authority = new IapAuthority(TestDatabase.Connection);
        var first = await authority.RedeemAsync("iap-owner", "raw", "gems_150", "iap-request", verifier, now);
        var replay = await authority.RedeemAsync("iap-owner", "raw", "gems_150", "iap-request", verifier, now);
        Assert.That(first.Code, Is.EqualTo("Success"));
        Assert.That(first.PaidBalance, Is.EqualTo(150));
        Assert.That(replay.Replayed, Is.True);
        Assert.That(replay.ReceiptId, Is.EqualTo(first.ReceiptId));
    }

    [Test]
    public async Task ConflictingPurchasePayloadIsNotAccepted()
    {
        var authority = new IapAuthority(TestDatabase.Connection);
        var first = await authority.RedeemAsync("iap-owner", "raw-a", "gems_150", "same-request", new FakeVerifier(new VerifiedPurchase("token-a", "gems_150", 99, now)), now);
        var conflict = await authority.RedeemAsync("iap-owner", "raw-b", "gems_750", "same-request", new FakeVerifier(new VerifiedPurchase("token-b", "gems_750", 499, now)), now);
        Assert.That(first.Code, Is.EqualTo("Success"));
        Assert.That(conflict.Code, Is.EqualTo("CONFLICT"));
        Assert.That(conflict.PaidBalance, Is.Null);
    }

    [Test]
    public async Task RollingThirtyDayCeilingRejectsOverLimit()
    {
        var authority = new IapAuthority(TestDatabase.Connection);
        var first = await authority.RedeemAsync("iap-owner", "raw-a", "gems_7500", "request-a", new FakeVerifier(new VerifiedPurchase("token-a", "gems_7500", 4999, now)), now);
        var second = await authority.RedeemAsync("iap-owner", "raw-b", "gems_150", "request-b", new FakeVerifier(new VerifiedPurchase("token-b", "gems_150", 99, now)), now);
        Assert.That(first.Code, Is.EqualTo("Success"));
        Assert.That(second.Code, Is.EqualTo("PURCHASE_LIMIT_REACHED"));
    }

    [Test]
    public async Task FirstMusterBundleIsOncePerAccount()
    {
        var authority = new IapAuthority(TestDatabase.Connection);
        var first = await authority.RedeemAsync("iap-owner", "raw-a", "first_muster_bundle", "request-a", new FakeVerifier(new VerifiedPurchase("token-a", "first_muster_bundle", 999, now)), now);
        var second = await authority.RedeemAsync("iap-owner", "raw-b", "first_muster_bundle", "request-b", new FakeVerifier(new VerifiedPurchase("token-b", "first_muster_bundle", 999, now.AddMinutes(1))), now.AddMinutes(1));
        Assert.That(first.Code, Is.EqualTo("Success"));
        Assert.That(second.Code, Is.EqualTo("ALREADY_CLAIMED"));
    }

    [Test]
    public async Task MonthlyLedgerClaimsFiftyOncePerServerDay()
    {
        var authority = new IapAuthority(TestDatabase.Connection);
        var purchase = await authority.RedeemAsync("iap-owner", "raw", "monthly_gem_ledger", "request-a", new FakeVerifier(new VerifiedPurchase("token-a", "monthly_gem_ledger", 999, now)), now);
        var claim = await authority.ClaimMonthlyAsync("iap-owner", "claim-a", now);
        var replayDay = await authority.ClaimMonthlyAsync("iap-owner", "claim-b", now.AddHours(1));
        var nextDay = await authority.ClaimMonthlyAsync("iap-owner", "claim-c", now.AddDays(1));
        Assert.That(purchase.Code, Is.EqualTo("Success"));
        Assert.That(claim.Code, Is.EqualTo("Success"));
        Assert.That(claim.PaidBalance, Is.EqualTo(50));
        Assert.That(replayDay.Code, Is.EqualTo("ALREADY_CLAIMED"));
        Assert.That(nextDay.PaidBalance, Is.EqualTo(100));
    }

    [Test]
    public async Task RefundRevokeCreatesDebtWhenPaidBalanceWasSpent()
    {
        var authority = new IapAuthority(TestDatabase.Connection);
        var purchase = await authority.RedeemAsync("iap-owner", "raw", "gems_150", "request-a", new FakeVerifier(new VerifiedPurchase("token-a", "gems_150", 99, now)), now);
        await new WalletAuthority(TestDatabase.Connection).SpendPaidAsync("iap-owner", 150, "spend", "spend-a");
        var refund = await authority.RevokeAsync("iap-owner", purchase.ReceiptId!, CancellationToken.None);
        var balance = await new WalletAuthority(TestDatabase.Connection).GetWalletBalanceAsync("iap-owner");
        Assert.That(refund.Code, Is.EqualTo("Success"));
        Assert.That(balance.Debt, Is.EqualTo(150));
    }

    [Test]
    public async Task FailedFinishIsQueuedAndRetryRemovesThePendingRow()
    {
        var authority = new IapAuthority(TestDatabase.Connection);
        var purchase = new VerifiedPurchase("token-retry", "gems_150", 99, now, false, "order-retry");
        var first = await authority.RedeemAsync("iap-retry", "raw", "gems_150", "retry-request", new FakeVerifier(purchase, false), now);
        Assert.That(first.Code, Is.EqualTo("Success"));
        Assert.That(first.Detail, Is.EqualTo("ACK_PENDING"));
        var retried = await authority.RetryPendingFinishesAsync(new FakeVerifier(purchase, true), now.AddMinutes(1));
        Assert.That(retried, Is.EqualTo(1));
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM iap_ack_retry WHERE receipt_id=$1", db);
        command.Parameters.AddWithValue(first.ReceiptId!);
        Assert.That(Convert.ToInt32(await command.ExecuteScalarAsync()), Is.EqualTo(0));
    }

    [Test]
    public async Task VoidedOrderReusesRefundPathExactlyOnce()
    {
        var authority = new IapAuthority(TestDatabase.Connection);
        var purchase = await authority.RedeemAsync("iap-void", "raw", "gems_150", "void-request", new FakeVerifier(new VerifiedPurchase("token-void", "gems_150", 99, now, false, "order-void")), now);
        var reversed = await authority.ProcessVoidedPurchasesAsync(new[] { new GoogleVoidedPurchase("order-void", "token-void", now.ToUnixTimeMilliseconds()) });
        var repeated = await authority.ProcessVoidedPurchasesAsync(new[] { new GoogleVoidedPurchase("order-void", "token-void", now.ToUnixTimeMilliseconds()) });
        Assert.That(reversed, Is.EqualTo(1));
        Assert.That(repeated, Is.EqualTo(0));
        Assert.That(purchase.Code, Is.EqualTo("Success"));
    }

    private sealed class FakeVerifier : IPurchaseVerifier
    {
        private readonly VerifiedPurchase purchase;
        private readonly bool finishResult;

        public FakeVerifier(VerifiedPurchase purchase, bool finishResult = true)
        {
            this.purchase = purchase;
            this.finishResult = finishResult;
        }

        public Task<VerifiedPurchase?> VerifyAsync(string receiptToken, string productId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<VerifiedPurchase?>(purchase);
        }

        public Task<bool> FinishAsync(VerifiedPurchase purchase, string productId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(finishResult);
        }
    }
}
