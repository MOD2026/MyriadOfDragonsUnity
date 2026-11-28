using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-500: the interrupted-battle refund (flag set at start, cleared on result or a confirmed leave, refunded once at startup) and the audio pause on background. Relationships only. Written, NOT run.</summary>
    public class BattleInterruptGuardTests
    {
        private sealed class Store : IInterruptStore
        {
            public readonly Dictionary<string, string> D = new Dictionary<string, string>();
            public string Get(string k) => D.TryGetValue(k, out string v) ? v : string.Empty;
            public void Set(string k, string v) { D[k] = v; }
            public void Delete(string k) { D.Remove(k); }
        }

        [Test]
        public void Started_SetsTheFlag_AndTheResultOrALeaveClearsIt()
        {
            var g = new BattleInterruptGuard(new Store());
            Assert.IsFalse(g.IsSet);
            g.MarkStarted("c1_s3", 1); Assert.IsTrue(g.IsSet);
            g.Clear(); Assert.IsFalse(g.IsSet);
            g.Clear(); Assert.IsFalse(g.IsSet, "clearing twice is harmless");
        }

        [Test]
        public void ASetFlagAtStartup_RefundsTheSpentStaminaOnce()
        {
            var store = new Store(); var g = new BattleInterruptGuard(store);
            g.MarkStarted("c1_s3", 2);
            int given = 0;
            Assert.AreEqual(2, g.TryRefund(n => { given += n; return true; }));
            Assert.AreEqual(2, given);
            Assert.IsFalse(g.IsSet, "cleared");
            Assert.AreEqual(0, new BattleInterruptGuard(store).TryRefund(n => { given += n; return true; }), "the next launch refunds nothing");
            Assert.AreEqual(2, given, "never twice");
        }

        [Test]
        public void AClearFlag_RefundsNothing_AndAFreeBattleLeavesNoFlag()
        {
            var g = new BattleInterruptGuard(new Store()); int calls = 0;
            Assert.AreEqual(0, g.TryRefund(n => { calls++; return true; }));
            Assert.AreEqual(0, calls);
            g.MarkStarted("x", 0); Assert.IsFalse(g.IsSet);
        }

        [Test]
        public void AFailedOrBrokenRefund_IsNotReportedAsGiven_AndTheFlagStillClears_SoItNeverDoubles()
        {
            var store = new Store(); var g = new BattleInterruptGuard(store); g.MarkStarted("s", 1);
            Assert.AreEqual(0, g.TryRefund(n => false));
            Assert.IsFalse(g.IsSet);
            g.MarkStarted("s", 1);
            Assert.AreEqual(0, g.TryRefund(n => throw new System.Exception("boom")));
            Assert.IsFalse(g.IsSet);
            store.Set(BattleInterruptGuard.Key, "garbage");
            Assert.AreEqual(0, g.TryRefund(n => true)); Assert.IsFalse(g.IsSet);
        }

        [Test]
        public void AStageIdWithABar_CannotBreakTheValue()
        {
            var g = new BattleInterruptGuard(new Store()); g.MarkStarted("a|b", 3);
            Assert.AreEqual(3, g.TryRefund(n => true));
        }

        [Test]
        public void Toast_FadesOutAtTheEnd_AndTheMessageSaysStaminaRefunded()
        {
            Assert.AreEqual(1f, BattleInterruptToast.AlphaAt(0f)); Assert.AreEqual(1f, BattleInterruptToast.AlphaAt(1f));
            Assert.AreEqual(0f, BattleInterruptToast.AlphaAt(BattleInterruptToast.Seconds));
            Assert.Less(BattleInterruptToast.AlphaAt(BattleInterruptToast.Seconds - 0.1f), 1f);
            StringAssert.Contains("Stamina refunded", BattleInterruptGuard.Message());
        }

        [Test]
        public void Lifecycle_PausesTheAudioWhenBackgrounded_AndResumesItBack()
        {
            var seen = new List<bool>();
            var c = new AppLifecycleCoordinator { SetAudioPaused = p => seen.Add(p) };
            c.OnPause(true); Assert.IsTrue(c.AudioPaused);
            c.OnPause(false); Assert.IsFalse(c.AudioPaused);
            c.OnPause(false);
            CollectionAssert.AreEqual(new[] { true, false }, seen, "once each way; a repeated report does nothing");
            Assert.IsTrue(AppLifecycleCoordinator.AudioPausedFor(true)); Assert.IsFalse(AppLifecycleCoordinator.AudioPausedFor(false));
        }
    }
}
