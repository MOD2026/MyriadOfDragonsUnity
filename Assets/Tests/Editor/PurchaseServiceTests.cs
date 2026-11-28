using System;
using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Account;
using MyriadOfDragons.Purchasing;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>The client purchase flow with fakes only: success, cancel, pending then success, server rejection, duplicate receipt, restore, ceiling, crash recovery, age, once per account.
    /// Relationships, not magnitudes. NOT RUN (owner order 2026-10-06): compile only.</summary>
    public class PurchaseServiceTests
    {
        private string _path;
        private FakeStoreProvider _store;
        private FakePurchaseServerGateway _server;
        private PurchaseService _svc;
        private List<PurchaseOutcome> _events;
        private PurchaseDecision _age;
        private DateTime _now;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Path.GetTempPath(), "mod_ledger_" + Guid.NewGuid().ToString("N") + ".json");
            _store = new FakeStoreProvider(); _store.InitializeAsync().GetAwaiter().GetResult();
            _server = new FakePurchaseServerGateway();
            _age = PurchaseDecision.Allowed;
            _now = new DateTime(2026, 10, 18, 12, 0, 0, DateTimeKind.Utc);
            _svc = Make(new PurchaseLedger(_path));
        }

        [TearDown]
        public void TearDown() { if (File.Exists(_path)) File.Delete(_path); }

        private PurchaseService Make(PurchaseLedger ledger)
        {
            var s = new PurchaseService(_store, _server, ledger, () => _age, null, () => _now);
            _events = new List<PurchaseOutcome>();
            s.OutcomeChanged += (o, id) => _events.Add(o);
            return s;
        }

        private static PurchaseOutcome Run(System.Threading.Tasks.Task<PurchaseOutcome> t) => t.GetAwaiter().GetResult();

        [Test]
        public void Success_GrantsOnlyThroughTheServer_ThenConfirmsWithTheStore()
        {
            Assert.AreEqual(PurchaseOutcome.Success, Run(_svc.BuyAsync("gems_150")));
            Assert.AreEqual(1, _server.Seen.Count, "the receipt went to the server");
            Assert.AreEqual(1, _store.Confirmed.Count, "the store transaction is consumed only after the server accepted");
            Assert.AreEqual(LedgerState.Granted, new PurchaseLedger(_path).All[0].State);
        }

        [Test]
        public void Cancel_ChargesNothing_AndNeverReachesTheServer()
        {
            _store.NextMode = FakeStoreMode.Cancel;
            Assert.AreEqual(PurchaseOutcome.Cancelled, Run(_svc.BuyAsync("gems_150")));
            Assert.AreEqual(0, _server.Seen.Count);
            Assert.AreEqual(0, new PurchaseLedger(_path).All.Count);
        }

        [Test]
        public void Pending_ThenApproved_CompletesThroughTheSamePipeline()
        {
            _store.NextMode = FakeStoreMode.Pending;
            Assert.AreEqual(PurchaseOutcome.Pending, Run(_svc.BuyAsync("gems_750")));
            Assert.AreEqual(0, _server.Seen.Count, "nothing is sent until the store completes the payment");
            _svc.InitializeAsync().GetAwaiter().GetResult();      // subscribes to deferred completions
            _store.CompleteHeld();
            Assert.AreEqual(PurchaseOutcome.Success, _events[_events.Count - 1]);
            Assert.AreEqual(1, _store.Confirmed.Count);
        }

        [Test]
        public void ServerRejection_GrantsNothing_AndLeavesTheStoreTransactionUnconfirmed()
        {
            _server.Rule = t => new PurchaseServerResult { State = PurchaseServerState.Invalid };
            Assert.AreEqual(PurchaseOutcome.Failed, Run(_svc.BuyAsync("gems_150")));
            Assert.AreEqual(0, _store.Confirmed.Count);
            Assert.AreEqual(LedgerState.Rejected, new PurchaseLedger(_path).All[0].State);
        }

        [Test]
        public void ServerSaysOverTheLimit_ShowsOverLimit()
        {
            _server.Rule = t => new PurchaseServerResult { State = PurchaseServerState.Invalid, ErrorCode = PurchaseServerResult.LimitReachedCode };
            Assert.AreEqual(PurchaseOutcome.OverLimit, Run(_svc.BuyAsync("gems_150")));
            Assert.AreEqual(0, _store.Confirmed.Count);
        }

        [Test]
        public void DuplicateReceipt_IsNeverGrantedTwice()
        {
            Run(_svc.BuyAsync("gems_150"));
            LedgerEntry e = new PurchaseLedger(_path).All[0];
            _store.RestorableTransactions.Add(new StoreTransaction { productId = e.productId, transactionId = e.transactionId, receipt = e.receipt, store = e.store });
            Assert.AreEqual(PurchaseOutcome.Success, Run(_svc.RestoreAsync()));
            Assert.AreEqual(1, _server.Seen.Count, "a transaction already granted is not sent again");
            Assert.AreEqual(1, new PurchaseLedger(_path).All.Count);
        }

        [Test]
        public void Restore_ReplaysAnUnknownTransactionThroughTheServer()
        {
            _store.RestorableTransactions.Add(_store.NewTransaction("gems_750"));
            Assert.AreEqual(PurchaseOutcome.Success, Run(_svc.RestoreAsync()));
            Assert.AreEqual(1, _server.Seen.Count);
            Assert.AreEqual(1, _store.Confirmed.Count);
        }

        [Test]
        public void Ceiling_StopsTheNextPurchaseBeforeTheStoreSheetOpens()
        {
            Assert.AreEqual(PurchaseOutcome.Success, Run(_svc.BuyAsync("gems_7500")));      // the whole rolling ceiling
            int seen = _server.Seen.Count;
            _store.NextMode = FakeStoreMode.Fail;      // would fail if the store were opened: the answer must be OverLimit instead
            Assert.AreEqual(PurchaseOutcome.OverLimit, Run(_svc.BuyAsync("gems_150")));
            Assert.AreEqual(seen, _server.Seen.Count);
            _now = _now.AddDays(PurchaseCatalog.CeilingWindowDays + 1);      // the window rolls on
            _store.NextMode = FakeStoreMode.Success;
            Assert.AreEqual(PurchaseOutcome.Success, Run(_svc.BuyAsync("gems_150")));
        }

        [Test]
        public void CrashRecovery_ReplaysAPaidReceiptThatNeverReachedTheServer()
        {
            _server.Rule = t => new PurchaseServerResult();      // the server is unreachable
            Assert.AreEqual(PurchaseOutcome.Pending, Run(_svc.BuyAsync("gems_1500")));
            Assert.AreEqual(0, _store.Confirmed.Count);
            Assert.AreEqual(1, new PurchaseLedger(_path).Awaiting().Count, "the paid purchase is on disk");

            // the app restarts: a new service over the same file, the server is back
            _server.Rule = t => new PurchaseServerResult { State = PurchaseServerState.Validated, GrantApplied = true };
            PurchaseService restarted = Make(new PurchaseLedger(_path));
            restarted.InitializeAsync().GetAwaiter().GetResult();
            Assert.AreEqual(0, new PurchaseLedger(_path).Awaiting().Count);
            Assert.AreEqual(1, _store.Confirmed.Count);
            Assert.AreEqual(PurchaseOutcome.Success, _events[_events.Count - 1]);
        }

        [Test]
        public void Age_BlocksBeforeTheStoreIsOpened()
        {
            _age = PurchaseDecision.AgeRequired;
            Assert.AreEqual(PurchaseOutcome.AgeRequired, Run(_svc.BuyAsync("gems_150")));
            _age = PurchaseDecision.UnderAge;
            Assert.AreEqual(PurchaseOutcome.UnderAge, Run(_svc.BuyAsync("gems_150")));
            Assert.AreEqual(0, _server.Seen.Count);
        }

        [Test]
        public void OncePerAccountBundle_IsAlreadyOwnedAfterItWasGranted()
        {
            Assert.AreEqual(PurchaseOutcome.Success, Run(_svc.BuyAsync("first_muster_bundle")));
            Assert.AreEqual(PurchaseOutcome.AlreadyOwned, Run(_svc.BuyAsync("first_muster_bundle")));
        }

        [Test]
        public void ServerReplay_DoesNotGrantTwice()
        {
            var tx = _store.NewTransaction("gems_150");
            _server.ValidateAndGrantAsync("a", tx).GetAwaiter().GetResult();
            PurchaseServerResult again = _server.ValidateAndGrantAsync("b", tx).GetAwaiter().GetResult();
            Assert.AreEqual(PurchaseServerState.AlreadyCommitted, again.State);
            Assert.IsTrue(again.Accepted);
        }

        [Test]
        public void ServerStateNames_MapToTheClientEnum_AndUnknownIsRetryable()
        {
            Assert.AreEqual(PurchaseServerState.AlreadyCommitted, UnityPurchaseServerGateway.Parse("AlreadyCommitted"));
            Assert.AreEqual(PurchaseServerState.Unavailable, UnityPurchaseServerGateway.Parse("something new"));
        }

        [Test]
        public void Subscription_IsActiveForThirtyDays_ThenExpired_AndCannotBeBoughtTwiceWhileActive()
        {
            Assert.AreEqual(SubscriptionState.None, _svc.GetSubscription().State);
            Assert.AreEqual(PurchaseOutcome.Success, Run(_svc.BuyAsync("monthly_gem_ledger")));
            SubscriptionInfo info = _svc.GetSubscription();
            Assert.AreEqual(SubscriptionState.Active, info.State);
            Assert.Greater(info.DaysLeft, 0);
            Assert.AreEqual(PurchaseOutcome.AlreadyOwned, Run(_svc.BuyAsync("monthly_gem_ledger")));
            _now = _now.AddDays(SubscriptionInfo.DurationDays + 1);
            Assert.AreEqual(SubscriptionState.Expired, _svc.GetSubscription().State);
        }

        [Test]
        public void Subscription_Renewal_IsANewReceiptThatRestartsTheCount()
        {
            Run(_svc.BuyAsync("monthly_gem_ledger"));
            _now = _now.AddDays(SubscriptionInfo.DurationDays + 1);
            _store.RestorableTransactions.Add(_store.NewTransaction("monthly_gem_ledger"));      // the store delivers the renewal
            Assert.AreEqual(PurchaseOutcome.Success, Run(_svc.RestoreAsync()));
            Assert.AreEqual(SubscriptionState.Active, _svc.GetSubscription().State);
        }

        [Test]
        public void Subscription_Refund_IsShownAsRefunded_AndNoLongerCountsAgainstTheCeiling()
        {
            Run(_svc.BuyAsync("monthly_gem_ledger"));
            _now = _now.AddMinutes(5);
            _server.Rule = t => new PurchaseServerResult { State = PurchaseServerState.Refunded };
            _store.RestorableTransactions.Add(_store.NewTransaction("monthly_gem_ledger"));      // the store reports the refunded order on restore
            Assert.AreEqual(PurchaseOutcome.Refunded, Run(_svc.RestoreAsync()));
            Assert.AreEqual(SubscriptionState.Refunded, _svc.GetSubscription().State);
            var ledger = new PurchaseLedger(_path);
            Assert.AreEqual(PurchaseCatalog.Find("monthly_gem_ledger").PriceUsdCents, ledger.SpentInWindow(_now, PurchaseCatalog.CeilingWindowDays), "only the first, granted purchase counts");
        }
    }
}
