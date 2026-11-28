using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Account;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Purchasing;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-36: funnel_step events. Each of the nine steps is queued at most once per session, nothing before consent or after a declined analytics choice, the choice field is set on next_stage_or_home only, and the event carries no account data.
    /// Fake outbox only. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class FunnelTelemetryTests
    {
        private sealed class NullGateway : IRetentionTelemetryGateway
        {
            public Task<RetentionTelemetryGatewayResult> SendEventAsync(RetentionTelemetryEvent evt, CancellationToken ct) => Task.FromResult(new RetentionTelemetryGatewayResult { success = false, errorCode = "OFFLINE" });
        }

        private string _dir;
        private RetentionTelemetryOutbox _outbox;
        private bool _consent;
        private FunnelTelemetry _funnel;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsFunnel_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            TelemetrySwitch.SetOverrideForTests(true);
            _outbox = new RetentionTelemetryOutbox(new NullGateway(), _dir);
            _consent = true;
            _funnel = new FunnelTelemetry(() => _outbox, () => _consent, () => new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc));
        }

        [TearDown]
        public void TearDown()
        {
            FunnelTelemetryServices.SetForTests(null);
            TelemetrySwitch.SetOverrideForTests(null);
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private int Count => _outbox.QueuedEventsForTests.Count(e => e.eventType == RetentionTelemetryEvents.EventTypeFunnelStep);

        [Test]
        public void EachOfTheNineSteps_FiresOncePerSession()
        {
            Assert.AreEqual(9, FunnelSteps.All.Length);
            foreach (string step in FunnelSteps.All) Assert.IsTrue(_funnel.Fire(step, "next"), step);
            Assert.AreEqual(9, Count);
            foreach (string step in FunnelSteps.All) Assert.IsFalse(_funnel.Fire(step, "next"), step + " a second time");
            Assert.AreEqual(9, Count, "not twice");
        }

        [Test]
        public void NothingIsSent_BeforeConsent_AndTheStepStillFiresOnceConsentExists()
        {
            _consent = false;
            Assert.IsFalse(_funnel.Fire(FunnelSteps.HomeOpen));
            Assert.AreEqual(0, Count);
            _consent = true;
            Assert.IsTrue(_funnel.Fire(FunnelSteps.HomeOpen), "a blocked step is not marked as fired");
            Assert.AreEqual(1, Count);
        }

        [Test]
        public void ADeclinedAnalyticsChoice_SendsNothing_ForTheWholeSession()
        {
            _consent = false;
            foreach (string step in FunnelSteps.All) Assert.IsFalse(_funnel.Fire(step, "home"));
            Assert.AreEqual(0, _outbox.QueuedEventsForTests.Count);
        }

        [Test]
        public void TheChoiceField_IsSetOnNextStageOrHomeOnly()
        {
            _funnel.Fire(FunnelSteps.MatchResult, "retry");
            _funnel.Fire(FunnelSteps.NextStageOrHome, FunnelSteps.ChoiceRetry);
            RetentionTelemetryEvent result = _outbox.QueuedEventsForTests.First(e => e.step == FunnelSteps.MatchResult);
            RetentionTelemetryEvent last = _outbox.QueuedEventsForTests.First(e => e.step == FunnelSteps.NextStageOrHome);
            Assert.IsTrue(string.IsNullOrEmpty(result.choice), "no choice on other steps");      // MT-87: JsonUtility reads a missing string back as empty
            Assert.AreEqual("retry", last.choice);
            foreach (string c in new[] { FunnelSteps.ChoiceNext, FunnelSteps.ChoiceRetry, FunnelSteps.ChoiceMap, FunnelSteps.ChoiceHome }) Assert.IsFalse(string.IsNullOrEmpty(c));
        }

        [Test]
        public void TheEvent_CarriesNoAccountData_AndTheSessionIdIsRandomPerSession()
        {
            _funnel.Fire(FunnelSteps.SessionStart);
            RetentionTelemetryEvent e = _outbox.QueuedEventsForTests.Last();
            Assert.AreEqual(RetentionTelemetryEvents.EventTypeFunnelStep, e.eventType);
            Assert.IsTrue(string.IsNullOrEmpty(e.playerId), "no player id");
            Assert.IsNull(e.mode); Assert.IsNull(e.runId); Assert.IsNull(e.outcome);
            Assert.AreEqual(_funnel.SessionId, e.sessionId);
            Assert.AreEqual(32, e.sessionId.Length);
            Assert.AreEqual(new DateTimeOffset(new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc)).ToUnixTimeMilliseconds(), e.utcMs);
            var other = new FunnelTelemetry(() => _outbox, () => true);
            Assert.AreNotEqual(_funnel.SessionId, other.SessionId, "a new session, a new random id");
        }

        [Test]
        public void AnUnknownStep_IsIgnored()
        {
            Assert.IsFalse(_funnel.Fire("not_a_step"));
            Assert.AreEqual(0, Count);
        }

        [Test]
        public void TheSharedOutboxFile_KeepsEventsFromTwoOutboxInstances()
        {
            var home = new RetentionTelemetryOutbox(new NullGateway(), _dir);      // Home's own instance, loaded before the funnel writes
            _funnel.Fire(FunnelSteps.HomeOpen);
            home.Enqueue(RetentionTelemetryEvents.FeatureEntry("p", "empire"));
            var reread = new RetentionTelemetryOutbox(new NullGateway(), _dir);
            Assert.AreEqual(2, reread.QueuedEventsForTests.Count, "neither instance overwrote the other");
        }
    
        // ---------- MT-37: first session, Shop, wallet ----------

        private System.Collections.Generic.List<RetentionTelemetryEvent> Steps(string step) => _outbox.QueuedEventsForTests.Where(e => e.step == step).ToList();

        [Test]
        public void TheMt37Steps_AreKnown_FireOncePerSession_AndTheChoiceStepsCountPerChoice()
        {
            foreach (string step in FunnelSteps.Mt37) Assert.IsTrue(FunnelSteps.Known(step), step);
            Assert.IsTrue(_funnel.Fire(FunnelSteps.ShopOpen));
            Assert.IsFalse(_funnel.Fire(FunnelSteps.ShopOpen), "shop_open once per session");
            Assert.IsTrue(_funnel.Fire(FunnelSteps.TutorialStep, "opening_story_start"));
            Assert.IsTrue(_funnel.Fire(FunnelSteps.TutorialStep, "opening_story_done"), "each tutorial step is its own event");
            Assert.IsFalse(_funnel.Fire(FunnelSteps.TutorialStep, "opening_story_done"));
            Assert.AreEqual("opening_story_done", Steps(FunnelSteps.TutorialStep).Last().choice);
            Assert.IsTrue(string.IsNullOrEmpty(Steps(FunnelSteps.ShopOpen).Single().choice), "no choice on a step that carries none");      // MT-87: JsonUtility reads a missing string back as empty
        }

        [Test]
        public void AFirstStep_FiresOncePerInstall_AcrossSessions_AndNotBeforeConsent()
        {
            var flags = new MemoryFunnelFlags();
            var a = new FunnelTelemetry(() => _outbox, () => _consent, null, flags);
            _consent = false;
            Assert.IsFalse(a.FireOnce(FunnelSteps.FirstPackOpen), "no consent, nothing, and it is not remembered");
            _consent = true;
            Assert.IsTrue(a.FireOnce(FunnelSteps.FirstPackOpen));
            var nextSession = new FunnelTelemetry(() => _outbox, () => _consent, null, flags);
            Assert.IsFalse(nextSession.FireOnce(FunnelSteps.FirstPackOpen), "already sent on this install");
            Assert.AreEqual(1, Steps(FunnelSteps.FirstPackOpen).Count);
        }

        [Test]
        public void D1Return_FiresOnTheDayAfterTheFirstSession_Once()
        {
            var flags = new MemoryFunnelFlags();
            DateTime now = new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc);
            FunnelTelemetry Session() => new FunnelTelemetry(() => _outbox, () => true, () => now, flags);
            Session().OnSessionStart();
            Assert.AreEqual(1, Steps(FunnelSteps.AppOpen).Count);
            Assert.AreEqual(0, Steps(FunnelSteps.D1Return).Count, "the first day is not a return");
            now = now.AddHours(5);
            Session().OnSessionStart();
            Assert.AreEqual(0, Steps(FunnelSteps.D1Return).Count, "same day");
            now = new DateTime(2026, 10, 21, 8, 0, 0, DateTimeKind.Utc);
            Session().OnSessionStart();
            Assert.AreEqual(1, Steps(FunnelSteps.D1Return).Count);
            Session().OnSessionStart();
            Assert.AreEqual(1, Steps(FunnelSteps.D1Return).Count, "once per install");
            now = new DateTime(2026, 10, 25, 8, 0, 0, DateTimeKind.Utc);
            Session().OnSessionStart();
            Assert.AreEqual(1, Steps(FunnelSteps.D1Return).Count, "day five is not d1");
        }

        [Test]
        public void Record_SessionStartAlsoRecordsAppOpen_AndTheBattleStepsRecordTheFirstOnes()
        {
            FunnelTelemetryServices.SetForTests(new FunnelTelemetry(() => _outbox, () => true, null, new MemoryFunnelFlags()));
            FunnelTelemetryServices.Record(FunnelSteps.SessionStart);
            FunnelTelemetryServices.Record(FunnelSteps.BattleStart);
            FunnelTelemetryServices.Record(FunnelSteps.MatchResult);
            foreach (string step in new[] { FunnelSteps.SessionStart, FunnelSteps.AppOpen, FunnelSteps.BattleStart, FunnelSteps.FirstBattleStart, FunnelSteps.MatchResult, FunnelSteps.FirstBattleEnd })
                Assert.AreEqual(1, Steps(step).Count, step);
        }

        // ---------- consent: nothing is sent before the consent flag is true ----------

        [Test]
        public void TheLiveGate_BlocksEverythingBeforeConsent_AndAfterADecline_InAnOptInRegion()
        {
            Assert.IsFalse(FunnelTelemetryServices.GateFor("DE", null), "no answer yet in an opt-in region");
            Assert.IsFalse(FunnelTelemetryServices.GateFor("DE", new ConsentChoices { analytics = false, crash = true }), "analytics declined");
            Assert.IsTrue(FunnelTelemetryServices.GateFor("DE", new ConsentChoices { analytics = true }), "analytics accepted");
        }

        [Test]
        public void AFunnelOnTheLiveGate_QueuesNothingBeforeConsent_AndEverythingAfterAcceptance()
        {
            ConsentChoices saved = null;
            var live = new FunnelTelemetry(() => _outbox, () => FunnelTelemetryServices.GateFor("DE", saved), null, new MemoryFunnelFlags());
            foreach (string step in FunnelSteps.All.Concat(FunnelSteps.Mt37)) live.Fire(step, "x");
            live.OnSessionStart();
            Assert.AreEqual(0, _outbox.QueuedEventsForTests.Count, "no consent flag, nothing queued, nothing sent");
            saved = new ConsentChoices { analytics = false, crash = false };
            foreach (string step in FunnelSteps.All.Concat(FunnelSteps.Mt37)) live.Fire(step, "x");
            Assert.AreEqual(0, _outbox.QueuedEventsForTests.Count, "declined: still nothing");
            saved = new ConsentChoices { analytics = true };
            Assert.IsTrue(live.Fire(FunnelSteps.HomeOpen));
            Assert.AreEqual(1, _outbox.QueuedEventsForTests.Count);
        }

        // ---------- the real call sites in my files ----------

        [Test]
        public void ABuy_RecordsIapStart_AndIapSuccess_AFailedStoreRecordsIapFail()
        {
            FunnelTelemetryServices.SetForTests(_funnel);
            string dir = Path.Combine(_dir, "iap"); Directory.CreateDirectory(dir);
            var store = new FakeStoreProvider();
            var server = new FakePurchaseServerGateway(t => { });
            var service = new PurchaseService(store, server, new PurchaseLedger(Path.Combine(dir, "ledger.json")), () => PurchaseDecision.Allowed);
            store.InitializeAsync().GetAwaiter().GetResult();
            Assert.AreEqual(PurchaseOutcome.Success, service.BuyAsync("gems_150").GetAwaiter().GetResult());
            Assert.AreEqual(1, Steps(FunnelSteps.IapStart).Count);
            Assert.AreEqual(1, Steps(FunnelSteps.IapSuccess).Count);
            store.NextMode = FakeStoreMode.Fail;
            Assert.AreEqual(PurchaseOutcome.Failed, service.BuyAsync("gems_150").GetAwaiter().GetResult());
            Assert.AreEqual("Failed", Steps(FunnelSteps.IapFail).Single().choice);
        }

        [Test]
        public void ASuccessfulGemSpend_RecordsGemSpend_WithOnlyTheKindWord()
        {
            FunnelTelemetryServices.SetForTests(_funnel);
            int free = 500;
            var fake = new FakeWallet();
            var wallet = new GemsWallet(() => free, v => free = v, fake, fake, new MemoryWalletLocalStore());
            Assert.AreEqual(SpendOutcome.Success, wallet.SpendGemsAsync(100, "pack:starter_pack", "req-1").GetAwaiter().GetResult());
            RetentionTelemetryEvent e = Steps(FunnelSteps.GemSpend).Single();
            Assert.AreEqual("pack", e.choice, "the kind only: no sku, no amount");
            Assert.AreEqual(0, wallet.SpendGemsAsync(0, "x", "req-2").GetAwaiter().GetResult() == SpendOutcome.Success ? 1 : 0);
        }
    }
}
