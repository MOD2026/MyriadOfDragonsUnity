using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using MyriadOfDragons.Account;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Purchasing;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-85 step 2: the purchase edges the first suite left: the server call throwing mid-purchase (offline), a rejected token that is never sent again, a payment approved after a restart, the restore wording, and the Restore button in Settings > Account. Fakes only. Compile-checked only; NOT RUN (Unity freeze).</summary>
    public class PurchaseFlowEdgeTests
    {
        private sealed class ThrowingServer : IPurchaseServerGateway
        {
            public int Calls;
            public bool Throw = true;
            public readonly FakePurchaseServerGateway Inner = new FakePurchaseServerGateway();
            public Task<PurchaseServerResult> ValidateAndGrantAsync(string requestId, StoreTransaction t)
            {
                Calls++;
                if (Throw) throw new InvalidOperationException("network down");
                return Inner.ValidateAndGrantAsync(requestId, t);
            }
        }

        private string _path;
        private FakeStoreProvider _store;
        private DateTime _now;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Path.GetTempPath(), "mod_ledger_edge_" + Guid.NewGuid().ToString("N") + ".json");
            _store = new FakeStoreProvider(); _store.InitializeAsync().GetAwaiter().GetResult();
            _now = new DateTime(2026, 10, 21, 12, 0, 0, DateTimeKind.Utc);
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_path)) File.Delete(_path);
            PurchaseServices.SetForTests(null);
            ReviewBuild.SetOverrideForTests(null);
            ReleaseFlags.SetSnapshotForTests(null);
        }

        private PurchaseService Make(IPurchaseServerGateway server) => new PurchaseService(_store, server, new PurchaseLedger(_path), () => PurchaseDecision.Allowed, null, () => _now);

        private static T Run<T>(Task<T> t) => t.GetAwaiter().GetResult();

        [Test]
        public void TheServerThrowingMidPurchase_IsARetryNotAFailure_TheReceiptIsKept_AndItGrantsOnceAtTheNextLaunch()
        {
            var server = new ThrowingServer();
            PurchaseService first = Make(server);
            Assert.AreEqual(PurchaseOutcome.Pending, Run(first.BuyAsync("gems_750")), "paid, server unreachable: pending, with the money not lost");
            Assert.AreEqual(0, _store.Confirmed.Count, "not consumed before the server accepts");
            Assert.AreEqual(1, new PurchaseLedger(_path).Awaiting().Count);

            server.Throw = false;      // next launch, back online
            PurchaseService second = Make(server);
            second.InitializeAsync().GetAwaiter().GetResult();
            Assert.AreEqual(0, new PurchaseLedger(_path).Awaiting().Count);
            Assert.AreEqual(1, _store.Confirmed.Count);
            Assert.AreEqual(1, server.Inner.Seen.Count, "the server accepted it once");

            Make(server).InitializeAsync().GetAwaiter().GetResult();      // a third launch
            Assert.AreEqual(1, server.Inner.Seen.Count, "and never again");
            Assert.AreEqual(1, _store.Confirmed.Count);
        }

        [Test]
        public void ARejectedToken_IsNeverSentAgain_NotByRestoreAndNotAtTheNextLaunch()
        {
            var server = new FakePurchaseServerGateway { Rule = t => new PurchaseServerResult { State = PurchaseServerState.Invalid } };
            PurchaseService svc = Make(server);
            Assert.AreEqual(PurchaseOutcome.Failed, Run(svc.BuyAsync("gems_150")));
            LedgerEntry e = new PurchaseLedger(_path).All[0];
            _store.RestorableTransactions.Add(new StoreTransaction { productId = e.productId, transactionId = e.transactionId, receipt = e.receipt, store = e.store });
            int seen = server.Seen.Count;

            Run(svc.RestoreAsync());
            Make(server).InitializeAsync().GetAwaiter().GetResult();

            Assert.AreEqual(seen, server.Seen.Count, "no second try with a token the server refused");
            Assert.AreEqual(0, _store.Confirmed.Count);
        }

        [Test]
        public void APaymentApprovedAfterARestart_IsGrantedOnce()
        {
            var server = new FakePurchaseServerGateway();
            PurchaseService first = Make(server);
            _store.NextMode = FakeStoreMode.Pending;
            Assert.AreEqual(PurchaseOutcome.Pending, Run(first.BuyAsync("gems_1500")));

            PurchaseService afterRestart = Make(server);      // the app was closed; a parent approves later
            afterRestart.InitializeAsync().GetAwaiter().GetResult();
            _store.CompleteHeld();

            Assert.AreEqual(1, server.Seen.Count);
            Assert.AreEqual(1, _store.Confirmed.Count);
            Assert.AreEqual(LedgerState.Granted, new PurchaseLedger(_path).All[0].State);
        }

        [Test]
        public void TheSameApprovalDeliveredTwice_GrantsOnce()
        {
            var server = new FakePurchaseServerGateway();
            PurchaseService svc = Make(server);
            _store.NextMode = FakeStoreMode.Pending;
            Run(svc.BuyAsync("gems_150"));
            svc.InitializeAsync().GetAwaiter().GetResult();
            StoreTransaction held = _store.HeldTransaction;
            _store.CompleteHeld();
            _store.RestorableTransactions.Add(held);
            Run(svc.RestoreAsync());      // the store replays the same transaction

            Assert.AreEqual(1, server.Seen.Count);
            Assert.AreEqual(1, _store.Confirmed.Count);
        }

        [Test]
        public void TheRestoreLines_AreReadableAndNeverSayDemoOrUnavailable()
        {
            foreach (PurchaseOutcome o in new[] { PurchaseOutcome.Success, PurchaseOutcome.Pending, PurchaseOutcome.Refunded, PurchaseOutcome.Failed, PurchaseOutcome.Offline })
            {
                string line = PurchaseCopy.RestoreLine(o);
                Assert.IsNotEmpty(line, o.ToString());
                StringAssert.DoesNotContain("demo", line.ToLowerInvariant());
                StringAssert.DoesNotContain("unavailable", line.ToLowerInvariant());
            }
            StringAssert.Contains("try again", PurchaseCopy.RestoreLine(PurchaseOutcome.Failed));
            Assert.AreEqual(PurchaseCopy.RestoreLine(PurchaseOutcome.Failed), PurchaseCopy.RestoreLine(PurchaseOutcome.Offline));
        }

        [Test]
        public void ABuildWithNoStore_OffersNoRestore()
        {
            var disabled = new PurchaseService(new DisabledStoreProvider(), new FakePurchaseServerGateway(), new PurchaseLedger(_path), () => PurchaseDecision.Allowed);
            Assert.IsFalse(disabled.StoreAvailable);
            Assert.IsTrue(Make(new FakePurchaseServerGateway()).StoreAvailable);
        }

        [Test]
        public void RestorePurchases_InSettingsAccount_RunsTheRestore_AndShowsTheLine()
        {
            string dir = Path.Combine(Path.GetTempPath(), "MoDRestoreSettings_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveSystem.OverrideRootDirectoryForTests(dir);
            SaveSystem.ResetCurrentProfileForTests();
            ReviewBuild.SetOverrideForTests(true);
            ReleaseFlags.SetSnapshotForTests(ReleaseFlags.Defaults(true));
            var server = new FakePurchaseServerGateway();
            PurchaseServices.SetForTests(Make(server));
            _store.RestorableTransactions.Add(_store.NewTransaction("gems_750"));
            var go = new GameObject("RestoreSettingsHost");
            try
            {
                var settings = go.AddComponent<SettingsPresenter>();
                settings.Initialize(onBackToHome: null);
                settings.SelectSectionForTests(4);
                Button restore = settings.CanvasObjectForTests.transform.Find("SettingsBody/LogoutRow/Btn_RestorePurchases").GetComponent<Button>();

                restore.onClick.Invoke();

                Assert.AreEqual(1, server.Seen.Count, "the store's earlier transaction went through the server check");
                Assert.AreEqual(PurchaseCopy.RestoreLine(PurchaseOutcome.Success), settings.StatusTextForTests);
                Assert.IsFalse(settings.RestoreRunningForTests, "the button is free again");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>()) if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
                SaveSystem.ClearRootDirectoryOverride();
                SaveSystem.ResetCurrentProfileForTests();
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}
