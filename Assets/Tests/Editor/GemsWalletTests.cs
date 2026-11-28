using System;
using System.Threading.Tasks;
using MyriadOfDragons.Purchasing;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>Two-bucket Gems wallet: split, replay, insufficient, debt. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class GemsWalletTests
    {
        private FakeWallet _server;
        private MemoryWalletLocalStore _store;
        private int _free;
        private GemsWallet _wallet;

        [SetUp]
        public void SetUp()
        {
            _server = new FakeWallet { Paid = 500 };
            _store = new MemoryWalletLocalStore();
            _free = 100;
            _wallet = Make();
        }

        private GemsWallet Make(Action<int> setFree = null) => new GemsWallet(() => _free, setFree ?? (v => _free = v), _server, _server, _store);

        private static T Run<T>(Task<T> t) => t.GetAwaiter().GetResult();

        [Test]
        public void Displayed_IsFreePlusPaid_AfterARefresh()
        {
            Assert.AreEqual(100, _wallet.Displayed, "paid is not known until the server is read");
            Assert.IsTrue(Run(_wallet.RefreshAsync()));
            Assert.AreEqual(600, _wallet.Displayed);
        }

        [Test]
        public void Refresh_OfflineOrUnavailable_ChangesNothing()
        {
            Run(_wallet.RefreshAsync());
            _server.Reachable = WalletStatus.Offline; _server.Paid = 9999;
            Assert.IsFalse(Run(_wallet.RefreshAsync()));
            Assert.AreEqual(500, _wallet.Paid);
        }

        [Test]
        public void Split_TakesFreeFirst_ThenPaid()
        {
            GemsWallet.Split(70, 100, out int ff, out int fp); Assert.AreEqual(70, ff); Assert.AreEqual(0, fp);
            GemsWallet.Split(250, 100, out ff, out fp); Assert.AreEqual(100, ff); Assert.AreEqual(150, fp);
            GemsWallet.Split(30, 0, out ff, out fp); Assert.AreEqual(0, ff); Assert.AreEqual(30, fp);
        }

        [Test]
        public void SpendWithinFree_NeverCallsTheServer()
        {
            Assert.AreEqual(SpendOutcome.Success, Run(_wallet.SpendGemsAsync(60, "potion", "r1")));
            Assert.AreEqual(40, _free);
            Assert.AreEqual(0, _server.SpendCalls);
            Assert.AreEqual(500, _server.Paid);
        }

        [Test]
        public void SpendOverFree_DebitsFreeThenPaid_AndRefreshesTheCache()
        {
            Assert.AreEqual(SpendOutcome.Success, Run(_wallet.SpendGemsAsync(250, "pack", "r2")));
            Assert.AreEqual(0, _free);
            Assert.AreEqual(350, _server.Paid);
            Assert.AreEqual(350, _wallet.Paid);
            Assert.AreEqual(350, _wallet.Displayed);
        }

        [Test]
        public void InsufficientPaid_ChangesNothing_AndShowsNotEnough()
        {
            Assert.AreEqual(SpendOutcome.NotEnough, Run(_wallet.SpendGemsAsync(700, "pack", "r3")));
            Assert.AreEqual(100, _free, "the free part is not taken when the server refuses");
            Assert.AreEqual(500, _server.Paid);
            Assert.AreEqual(GemsCopy.NotEnough, GemsCopy.For(SpendOutcome.NotEnough));
        }

        [Test]
        public void SameRequestId_ReplaysWithoutADoubleDebit()
        {
            Run(_wallet.SpendGemsAsync(250, "pack", "r4"));
            Assert.AreEqual(SpendOutcome.Success, Run(_wallet.SpendGemsAsync(250, "pack", "r4")));
            Assert.AreEqual(350, _server.Paid, "the server debited once");
        }

        [Test]
        public void CrashAfterTheServerAccepted_ThenRetry_DeductsFreeOnce_AndPaidOnce()
        {
            int calls = 0;
            GemsWallet crashing = Make(v => { calls++; throw new InvalidOperationException("crash"); });
            Assert.Throws<InvalidOperationException>(() => Run(crashing.SpendGemsAsync(250, "pack", "r5")));
            Assert.AreEqual(350, _server.Paid, "the server part already happened");
            Assert.AreEqual(100, _free, "the free part had not been committed");
            GemsWallet restarted = Make();      // a new session with the same files
            Assert.AreEqual(SpendOutcome.Success, Run(restarted.SpendGemsAsync(250, "pack", "r5")));
            Assert.AreEqual(0, _free);
            Assert.AreEqual(350, _server.Paid, "no second debit");
            Assert.AreEqual(SpendOutcome.Success, Run(restarted.SpendGemsAsync(250, "pack", "r5")), "finishing again is harmless");
            Assert.AreEqual(0, _free);
        }

        [Test]
        public void Offline_ChangesNothing_AndTheRetryReusesTheSameSplit()
        {
            _server.Reachable = WalletStatus.Offline;
            Assert.AreEqual(SpendOutcome.Offline, Run(_wallet.SpendGemsAsync(250, "pack", "r6")));
            Assert.AreEqual(100, _free);
            _free = 130;      // free Gems were earned in between
            _server.Reachable = WalletStatus.Ok;
            Assert.AreEqual(SpendOutcome.Success, Run(_wallet.SpendGemsAsync(250, "pack", "r6")));
            Assert.AreEqual(350, _server.Paid, "the original paid part (150), not a new split");
            Assert.AreEqual(30, _free, "130 minus the original free part (100)");
        }

        [Test]
        public void DebtFromTheServer_BlocksPurchases_WithANeutralMessage()
        {
            _server.Debt = 40;
            Run(_wallet.RefreshAsync());
            Assert.IsTrue(_wallet.PurchasesBlocked);
            Assert.AreEqual(SpendOutcome.DebtOutstanding, Run(_wallet.SpendGemsAsync(10, "potion", "r7")), "even a spend free Gems could cover is blocked");
            Assert.AreEqual(100, _free);
            Assert.AreEqual(GemsCopy.NeedsAttention, GemsCopy.For(SpendOutcome.DebtOutstanding));
            Assert.AreEqual(0, _server.SpendCalls, "a known debt is refused before the network");
        }

        [Test]
        public void DebtTheClientDidNotKnowAbout_IsRefusedByTheServer_AndRemembered()
        {
            _server.Debt = 40;      // never refreshed: the cache says no debt
            Assert.AreEqual(SpendOutcome.DebtOutstanding, Run(_wallet.SpendGemsAsync(250, "pack", "r8")));
            Assert.AreEqual(100, _free);
            Assert.IsTrue(_wallet.PurchasesBlocked, "the answer updates the cache");
        }

        [Test]
        public void InvalidSpends_AreRefused()
        {
            Assert.AreEqual(SpendOutcome.Invalid, Run(_wallet.SpendGemsAsync(0, "x", "r9")));
            Assert.AreEqual(SpendOutcome.Invalid, Run(_wallet.SpendGemsAsync(5, "x", "")));
        }

        [Test]
        public void ServerCodeNames_MapToTheClientEnum_AndUnknownIsUnavailable()
        {
            Assert.AreEqual(WalletSpendCode.InsufficientPaid, UnityWalletGateway.ParseCode("InsufficientPaid"));
            Assert.AreEqual(WalletSpendCode.DebtOutstanding, UnityWalletGateway.ParseCode("DebtOutstanding"));
            Assert.AreEqual(WalletSpendCode.Success, UnityWalletGateway.ParseCode("Success"));
            Assert.AreEqual(WalletSpendCode.Unavailable, UnityWalletGateway.ParseCode("???"));
        }
    }
}
