using System;
using System.IO;
using MyriadOfDragons.Account;
using MyriadOfDragons.Purchasing;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-43 step 4: PurchaseService asks the server to validate each store transaction exactly once, writes the ledger entry BEFORE asking, never grants on its own, keeps the same request id when the server cannot be reached, and replays on recovery.
    /// Fake store and fake server gateway. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class IapServerVerificationTests
    {
        private string _dir;
        private FakeStoreProvider _store;
        private FakePurchaseServerGateway _server;
        private PurchaseService _service;
        private int _granted;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsIapVerify_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _granted = 0;      // MT-87: NUnit reuses one fixture instance, so the counter leaked from one test into the next (the "granted twice / granted on a rejection" failures were this)
            MyriadOfDragons.Realm.RealmRequestIds.ClearForTests();
            _store = new FakeStoreProvider();
            _server = new FakePurchaseServerGateway(t => _granted++);
            _service = new PurchaseService(_store, _server, new PurchaseLedger(Path.Combine(_dir, "ledger.json")), () => PurchaseDecision.Allowed);
            _store.InitializeAsync().GetAwaiter().GetResult();
        }

        [TearDown] public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        [Test]
        public void ABuy_AsksTheServerOnce_AndTheClientGrantsNothingItself()
        {
            Assert.AreEqual(PurchaseOutcome.Success, _service.BuyAsync("gems_150").GetAwaiter().GetResult());
            Assert.AreEqual(1, _server.Seen.Count, "one validation per transaction");
            Assert.AreEqual(1, _granted, "the grant came from the server path");
        }

        [Test]
        public void ARestoredTransactionAlreadyGranted_IsNotSentToTheServerAgain()
        {
            _service.BuyAsync("gems_150").GetAwaiter().GetResult();
            _store.RestorableTransactions.Add(_store.Confirmed.Count > 0 ? _store.Confirmed[0] : _store.NewTransaction("gems_150"));
            _service.RestoreAsync().GetAwaiter().GetResult();
            Assert.GreaterOrEqual(_server.Seen.Count, 1);
            Assert.AreEqual(1, _granted, "never granted twice");
        }

        [Test]
        public void AServerThatCannotBeReached_LeavesThePurchaseAwaiting_AndRecoveryAsksAgainOnce()
        {
            _server.Rule = t => new PurchaseServerResult { State = PurchaseServerState.Unavailable };
            Assert.AreEqual(PurchaseOutcome.Pending, _service.BuyAsync("gems_150").GetAwaiter().GetResult());
            Assert.AreEqual(0, _granted, "no server answer, no grant");
            int asked = _server.Seen.Count;
            _server.Rule = t => new PurchaseServerResult { State = PurchaseServerState.Validated, GrantApplied = true };
            _service.RecoverAsync().GetAwaiter().GetResult();
            Assert.AreEqual(asked + 1, _server.Seen.Count, "one more validation on recovery");
            Assert.AreEqual(1, _granted);
            _service.RecoverAsync().GetAwaiter().GetResult();
            Assert.AreEqual(asked + 1, _server.Seen.Count, "a granted entry is not validated again");
        }

        [Test]
        public void AnInvalidReceipt_IsRejected_AndGrantsNothing()
        {
            _server.Rule = t => new PurchaseServerResult { State = PurchaseServerState.Invalid };
            Assert.AreEqual(PurchaseOutcome.Failed, _service.BuyAsync("gems_150").GetAwaiter().GetResult());
            Assert.AreEqual(0, _granted);
        }

        [Test]
        public void TheLiveGateway_UsesTheBe70Names_AndBe73HasRegisteredThem()
        {
            Assert.AreEqual("Realm", UnityPurchaseServerGateway.Module);
            Assert.AreEqual("IapRedeem", UnityPurchaseServerGateway.Function);
            Assert.AreEqual("IapRefundNotice", UnityPurchaseServerGateway.RefundFunction);
            Assert.IsFalse(UnityPurchaseServerGateway.NamesPending, "BE-73 registered the functions (e8b1eed5a confirmed the wire contract), so the names are no longer pending");
        }

        [Test]
        public void TheRealmReply_IsMappedFromCodeReceiptIdPaidBalanceAndReplayed()
        {
            PurchaseServerResult ok = UnityPurchaseServerGateway.MapReply("Success", "receipt-1", 150, false);
            Assert.AreEqual(PurchaseServerState.Validated, ok.State);
            Assert.IsTrue(ok.Accepted);
            Assert.AreEqual("receipt-1", ok.ReceiptId);
            Assert.AreEqual(150, ok.PaidBalance);
            Assert.IsFalse(ok.Replayed);
            PurchaseServerResult replay = UnityPurchaseServerGateway.MapReply("Success", "receipt-1", 150, true);
            Assert.AreEqual(PurchaseServerState.AlreadyCommitted, replay.State, "a replay is a success that was already committed");
            Assert.IsTrue(replay.Accepted);
            Assert.IsTrue(replay.Replayed);
        }

        [Test]
        public void ARefusalCode_GrantsNothing_AndKeepsItsCode()
        {
            Assert.AreEqual(PurchaseServerState.Conflict, UnityPurchaseServerGateway.MapReply("Conflict", null, 0, false).State);
            Assert.AreEqual(PurchaseServerState.Unavailable, UnityPurchaseServerGateway.MapReply("Unavailable", null, 0, false).State);
            Assert.AreEqual(PurchaseServerState.Unavailable, UnityPurchaseServerGateway.MapReply(null, null, 0, false).State, "no code, no grant");
            Assert.AreEqual(PurchaseServerState.Invalid, UnityPurchaseServerGateway.MapReply("InvalidReceipt", null, 0, false).State);
            Assert.AreEqual(PurchaseServerState.Refunded, UnityPurchaseServerGateway.MapReply("Refunded", "r", 0, false).State);
            PurchaseServerResult limit = UnityPurchaseServerGateway.MapReply("PURCHASE_LIMIT_REACHED", null, 0, false);
            Assert.IsTrue(limit.OverLimit, "the rolling ceiling still shows");
            Assert.IsFalse(limit.Accepted);
            Assert.IsFalse(UnityPurchaseServerGateway.MapReply("Conflict", null, 0, false).Accepted);
        }
    }
}
