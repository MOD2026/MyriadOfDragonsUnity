using System.IO;
using System.Linq;
using MyriadOfDragons.Account;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-118 (owner decision): analytics and crash reporting are OFF in every region until the player opts in. Before an answer, and after a decline, nothing is queued, sent or captured: the live funnel gate, the telemetry
    /// switch, the crash-capture gate and the consent screen's switch defaults all say no, for every region.</summary>
    public class ConsentDefaultOffTests
    {
        private static readonly string[] Regions = { "MY", "US", "SG", "JP", "ID", "TH", "AU", "DE", "GB", "BR", "KR", "" };
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDConsentOff_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            ConsentStore.OverridePathForTests(Path.Combine(_dir, "consent.json"));
            TelemetrySwitch.SetOverrideForTests(true);
        }

        [TearDown]
        public void TearDown()
        {
            ConsentStore.OverridePathForTests(null);
            TelemetrySwitch.SetOverrideForTests(null);
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void WithNoAnswerSaved_EveryRegionSaysNo_AndTheConsentScreenIsDue()
        {
            Assert.IsNull(ConsentStore.Load(), "nothing saved yet");
            Assert.IsTrue(ConsentGate.NeedsPromptNow);
            foreach (string region in Regions)
            {
                Assert.IsFalse(ConsentGate.AnalyticsAllowed(region, ConsentStore.Load()), "analytics " + region);
                Assert.IsFalse(ConsentGate.CrashReportingAllowed(region, ConsentStore.Load()), "crash " + region);
                Assert.IsFalse(ConsentGate.DefaultOn(region), "switches are never pre-ticked: " + region);
            }
            Assert.IsFalse(ConsentGate.AnalyticsAllowedNow);
            Assert.IsFalse(ConsentGate.CrashReportingAllowedNow);
        }

        [Test]
        public void ADecline_SavesNo_ForBoth_AndStaysNo()
        {
            Assert.IsTrue(ConsentStore.Save(false, false));
            Assert.IsFalse(ConsentGate.NeedsPromptNow, "answered");
            Assert.IsFalse(ConsentGate.AnalyticsAllowedNow);
            Assert.IsFalse(ConsentGate.CrashReportingAllowedNow);
        }

        [Test]
        public void TheLiveFunnelGate_BlocksEveryRegion_BeforeAnAnswer_AndAfterADecline()
        {
            foreach (string region in Regions)
            {
                Assert.IsFalse(FunnelTelemetryServices.GateFor(region, null), "unanswered " + region);
                Assert.IsFalse(FunnelTelemetryServices.GateFor(region, new ConsentChoices { analytics = false, crash = false }), "declined " + region);
            }
        }

        [Test]
        public void AFunnelOnTheLiveGate_QueuesAndSendsNothing_UntilAcceptance_InAnyRegion()
        {
            foreach (string region in new[] { "MY", "US", "DE" })
            {
                string dir = Path.Combine(_dir, "outbox_" + region);
                Directory.CreateDirectory(dir);
                var gateway = new FakeRetentionTelemetryGateway();
                var outbox = new RetentionTelemetryOutbox(gateway, dir);
                ConsentChoices saved = null;
                var live = new FunnelTelemetry(() => outbox, () => FunnelTelemetryServices.GateFor(region, saved), null, new MemoryFunnelFlags());
                foreach (string step in FunnelSteps.All.Concat(FunnelSteps.Mt37)) live.Fire(step, "x");
                live.OnSessionStart();
                Assert.AreEqual(0, outbox.QueuedEventsForTests.Count + gateway.SentEvents.Count, region + ": unanswered, nothing queued and nothing sent");
                saved = new ConsentChoices { analytics = false, crash = false };
                foreach (string step in FunnelSteps.All.Concat(FunnelSteps.Mt37)) live.Fire(step, "x");
                Assert.AreEqual(0, outbox.QueuedEventsForTests.Count + gateway.SentEvents.Count, region + ": declined, nothing queued and nothing sent");
                saved = new ConsentChoices { analytics = true, crash = false };
                Assert.IsTrue(live.Fire(FunnelSteps.HomeOpen), region + ": accepted, the first step goes through");
                Assert.AreEqual(1, outbox.QueuedEventsForTests.Count + gateway.SentEvents.Count, "queued or sent, once");      // the fake gateway accepts an event at once, so it leaves the queue
            }
        }

        [Test]
        public void TheTelemetrySwitch_FollowsConsent_NotTheRegion()
        {
            // with the override cleared, the real-build rule applies: Enabled needs the player's analytics consent
            TelemetrySwitch.SetOverrideForTests(null);
#if !(MOD_DEMO_DATA || UNITY_EDITOR)
            Assert.IsFalse(TelemetrySwitch.Enabled, "unanswered: off");
#endif
            Assert.IsFalse(ConsentGate.AnalyticsAllowedNow);
        }
    }
}
