using System;
using System.IO;
using MyriadOfDragons.Account;
using MyriadOfDragons.Purchasing;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>The Gems tab through PurchaseService with the fake store: success shows the receipt, a failed store charges nothing, a refund and an account in debt each show their own neutral state, Restore Purchases is there.
    /// Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class ShopGemsScreenTests
    {
        private FakeStoreProvider _store;
        private FakePurchaseServerGateway _server;
        private FakeWallet _wallet;
        private string _dir;
        private GameObject _host;
        private int _gemsGranted;

        [SetUp]
        public void SetUp()
        {
            _gemsGranted = 0;      // MT-87: one fixture instance serves every test, so the counter must be reset
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);      // MT-87: the Stamina ladder needs the review-build switch (a store build refuses it until connected)
            _dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsGemsTab_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            MyriadOfDragons.Save.SaveSystem.OverrideRootDirectoryForTests(_dir);
            MyriadOfDragons.Save.SaveSystem.ResetCurrentProfileForTests();
            MyriadOfDragons.Realm.RealmRequestIds.ClearForTests();
            _store = new FakeStoreProvider();
            _server = new FakePurchaseServerGateway(t => { _gemsGranted += PurchaseCatalog.Find(t.productId).GemGrant; });
            _wallet = new FakeWallet();
            WalletServices.ForTests(new GemsWallet(() => 0, v => { }, _wallet, _wallet, new MemoryWalletLocalStore()));
            var service = new PurchaseService(_store, _server, new PurchaseLedger(Path.Combine(_dir, "ledger.json")), () => PurchaseDecision.Allowed);
            PurchaseServices.SetForTests(service);
            service.InitializeAsync().GetAwaiter().GetResult();      // MT-109: this is where the service subscribes to the store's deferred-purchase event; production does it in PurchaseServices.Current
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            PurchaseServices.SetForTests(null);
            WalletServices.ForTests(null);
            MyriadOfDragons.Save.SaveSystem.ClearRootDirectoryOverride();
            MyriadOfDragons.Save.SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private ShopGemsPresenter Open()
        {
            _host = new GameObject("GemsHost");
            var p = _host.AddComponent<ShopGemsPresenter>();
            p.Initialize();
            return p;
        }

        [Test]
        public void ANewScreen_ShowsNoPurchaseState_UntilSomethingHappens()
        {
            Assert.AreEqual(ShopGemsKit.PurchaseState.Idle, Open().StateForTests);
        }

        [Test]
        public void ABuy_GoesThroughTheServiceAndTheServer_AndShowsSuccessWithTheReceiptId()
        {
            ShopGemsPresenter p = Open();
            p.BuyForTests("gems_150");
            Assert.AreEqual(ShopGemsKit.PurchaseState.Success, p.StateForTests);
            Assert.AreEqual(PurchaseCatalog.Find("gems_150").GemGrant, _gemsGranted, "the grant came from the server path, once");
            string text = string.Join("|", p.CanvasObjectForTests.GetComponentsInChildren<UnityEngine.UI.Text>().Length > 0 ? Array.ConvertAll(p.CanvasObjectForTests.GetComponentsInChildren<UnityEngine.UI.Text>(), t => t.text) : new string[0]);
            StringAssert.Contains("Receipt " + ShopGemsPresenter.ShortReceipt("fake-1"), text);
            StringAssert.DoesNotContain("fake", text.ToLowerInvariant());
            Assert.AreEqual(-1, text.ToLowerInvariant().IndexOf("complete", text.ToLowerInvariant().IndexOf("complete") + 1), "complete is said once");
        }

        [Test]
        public void AFailedStore_ShowsFailedAndChargesNothing()
        {
            _store.NextMode = FakeStoreMode.Fail;
            ShopGemsPresenter p = Open();
            p.BuyForTests("gems_150");
            Assert.AreEqual(ShopGemsKit.PurchaseState.Failed, p.StateForTests);
            Assert.AreEqual(0, _gemsGranted);
            StringAssert.Contains("Nothing was charged", ShopGemsKit.StateCopy(ShopGemsKit.PurchaseState.Failed));
        }

        [Test]
        public async System.Threading.Tasks.Task APendingPurchase_ShowsPending_AndGrantsOnlyWhenTheStoreConfirms()
        {
            _store.NextMode = FakeStoreMode.Pending;
            ShopGemsPresenter p = Open();
            p.BuyForTests("gems_150");
            Assert.AreEqual(ShopGemsKit.PurchaseState.Pending, p.StateForTests);
            Assert.AreEqual(0, _gemsGranted);
            _store.CompleteHeld();
            for (int i = 0; i < 100 && p.StateForTests == ShopGemsKit.PurchaseState.Pending; i++) await System.Threading.Tasks.Task.Delay(10);      // MT-87: the server check after the store confirms is asynchronous
            Assert.AreEqual(ShopGemsKit.PurchaseState.Success, p.StateForTests, "server saw " + _server.Seen.Count + " transaction(s), held=" + (_store.HeldTransaction != null) + ", granted=" + _gemsGranted);
            Assert.Greater(_gemsGranted, 0);
        }

        [Test]
        public void ARefund_ShowsTheRefundedStateWithNeutralText()
        {
            ShopGemsPresenter p = Open();
            _server.Rule = t => new PurchaseServerResult { State = PurchaseServerState.Refunded };
            p.BuyForTests("gems_150");
            Assert.AreEqual(ShopGemsKit.PurchaseState.Refunded, p.StateForTests);
            Assert.AreEqual(ShopGemsPresenter.RefundedCopy, ShopGemsKit.StateCopy(ShopGemsKit.PurchaseState.Refunded));
        }

        [Test]
        public void AnAccountInDebt_BlocksBuying_WithTheNeutralAttentionState_AndNoStoreCall()
        {
            _wallet.Debt = 40;
            WalletServices.Wallet.RefreshAsync().GetAwaiter().GetResult();
            ShopGemsPresenter p = Open();
            Assert.AreEqual(ShopGemsKit.PurchaseState.BalanceAttention, p.StateForTests, "shown when the tab opens");
            p.BuyForTests("gems_150");
            Assert.AreEqual(ShopGemsKit.PurchaseState.BalanceAttention, p.StateForTests);
            Assert.AreEqual(0, _server.Seen.Count, "nothing reached the store or the server");
            Assert.AreEqual(GemsCopy.NeedsAttention, ShopGemsKit.StateCopy(ShopGemsKit.PurchaseState.BalanceAttention));
        }

        [Test]
        public void TheScreenHasARestorePurchasesButton_AndAnOddsLink()
        {
            ShopGemsPresenter p = Open();
            Assert.IsNotNull(p.CanvasObjectForTests.transform.Find("Restore"));
            Assert.IsNotNull(p.CanvasObjectForTests.transform.Find("OddsToggle"));
            Assert.AreEqual("RESTORE PURCHASES", ShopGemsKit.RestorePurchasesCopy);
        }

        [Test]
        public void Restore_ReplaysARestorableTransaction_ThroughTheServer()
        {
            _store.RestorableTransactions.Add(_store.NewTransaction("gems_150"));
            ShopGemsPresenter p = Open();
            p.RestoreForTests();
            Assert.AreEqual(1, _server.Seen.Count);
        }
    }
}
