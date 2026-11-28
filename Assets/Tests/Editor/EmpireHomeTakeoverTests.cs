using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-114: written, NOT run (FR rebuilds). The Home -> Empire takeover decision: inputs -> yes/no and the reason.</summary>
    public class EmpireHomeTakeoverTests
    {
        private static EmpireHomeInputs Good() => new EmpireHomeInputs
        {
            BaseSceneFlag = true, HomeFlag = true, MapJson = true, BaseTexture = true, CastleTexture = true,
            HomePresenterExists = true, HomeCanvasExists = true, HomeCanvasActive = true, EmpireBuilt = false, FailedOpens = 0,
        };

        [Test]
        public void AllConditionsMet_Takes_Over()
        {
            var d = EmpireHomeTakeover.Decide(Good());
            Assert.IsTrue(d.Takeover); Assert.IsFalse(d.Waiting); StringAssert.Contains("open", d.Reason);
        }

        [Test]
        public void EachMissingCondition_Falls_Back_WithItsOwnReason()
        {
            EmpireHomeInputs a = Good(); a.BaseSceneFlag = false; AssertFallback(a, "baseScene");
            a = Good(); a.HomeFlag = false; AssertFallback(a, "homeIsEmpire");
            a = Good(); a.MapJson = false; AssertFallback(a, "empire_base_map");
            a = Good(); a.BaseTexture = false; AssertFallback(a, "BareLandBase");
            a = Good(); a.CastleTexture = false; AssertFallback(a, "Castle");
        }

        private static void AssertFallback(EmpireHomeInputs i, string reasonPart)
        {
            var d = EmpireHomeTakeover.Decide(i);
            Assert.IsFalse(d.Takeover); Assert.IsFalse(d.Waiting, "a missing asset or flag is a fall-back, not a wait");
            StringAssert.Contains(reasonPart, d.Reason);
        }

        [Test]
        public void HomeNotReady_Waits_WithoutFallingBack()
        {
            EmpireHomeInputs a = Good(); a.HomePresenterExists = false;
            var d = EmpireHomeTakeover.Decide(a); Assert.IsFalse(d.Takeover); Assert.IsTrue(d.Waiting);
            a = Good(); a.HomeCanvasExists = false; a.HomeCanvasActive = false; d = EmpireHomeTakeover.Decide(a); Assert.IsFalse(d.Takeover); Assert.IsTrue(d.Waiting);
            a = Good(); a.HomeCanvasActive = false; d = EmpireHomeTakeover.Decide(a); Assert.IsFalse(d.Takeover); Assert.IsTrue(d.Waiting, "another screen is open: Home is hidden");
            a = Good(); a.EmpireBuilt = true; d = EmpireHomeTakeover.Decide(a); Assert.IsFalse(d.Takeover); Assert.IsTrue(d.Waiting);
        }

        [Test]
        public void ThreeFailedOpens_StopTheTakeover_AndKeepTheOldHome()
        {
            EmpireHomeInputs a = Good(); a.FailedOpens = EmpireHomeTakeover.MaxFailedOpens;
            var d = EmpireHomeTakeover.Decide(a);
            Assert.IsFalse(d.Takeover); Assert.IsFalse(d.Waiting); StringAssert.Contains("old Home", d.Reason);
        }

        [Test]
        public void TheFlagFile_TurnsBothFlagsOn()
        {
            var ta = UnityEngine.Resources.Load<UnityEngine.TextAsset>("Config/empire_flags");
            Assert.IsNotNull(ta);
            StringAssert.Contains("\"baseScene\": true", ta.text); StringAssert.Contains("\"homeIsEmpire\": true", ta.text);
        }

        [Test]
        public void WaitingNeverEndsTheEvaluation_AFewWaitsThenReady_TakesOver()
        {
            // the FR-63 failure: the decision kept reporting "no HomePagePresenter yet" (the presenter lives on the scene object, not on the boot object). Feed the real sequence frame by frame:
            // no presenter, presenter without a canvas, a hidden canvas, then the active canvas: every step before the last waits, the last takes over.
            var frames = new System.Collections.Generic.List<EmpireHomeInputs>();
            EmpireHomeInputs a = Good(); a.HomePresenterExists = false; a.HomeCanvasExists = false; a.HomeCanvasActive = false;
            frames.Add(a); frames.Add(a); frames.Add(a);
            a.HomePresenterExists = true; frames.Add(a); frames.Add(a);
            a.HomeCanvasExists = true; frames.Add(a);
            a.HomeCanvasActive = true; frames.Add(a);
            int firstYes = -1;
            for (int i = 0; i < frames.Count; i++)
            {
                var d = EmpireHomeTakeover.Decide(frames[i]);
                if (d.Takeover) { firstYes = i; break; }
                Assert.IsTrue(d.Waiting, "frame " + i + ": a wait, never a fall-back");
            }
            Assert.AreEqual(frames.Count - 1, firstYes, "the takeover happens on the first frame where everything exists");
        }

        [Test]
        public void TheLogPolicy_LogsEveryChange_AndAHeartbeatEveryFiveSecondsWhileWaiting()
        {
            const string r1 = "no HomePagePresenter yet", r2 = "Home canvas not built yet";
            Assert.AreEqual(EmpireHomeLogPolicy.Kind.Change, EmpireHomeLogPolicy.Next(r1, null, true, 0f, 0f));
            Assert.AreEqual(EmpireHomeLogPolicy.Kind.None, EmpireHomeLogPolicy.Next(r1, r1, true, 2f, 0f));
            Assert.AreEqual(EmpireHomeLogPolicy.Kind.Heartbeat, EmpireHomeLogPolicy.Next(r1, r1, true, 5f, 0f));
            Assert.AreEqual(EmpireHomeLogPolicy.Kind.None, EmpireHomeLogPolicy.Next(r1, r1, true, 6f, 5f));
            Assert.AreEqual(EmpireHomeLogPolicy.Kind.Change, EmpireHomeLogPolicy.Next(r2, r1, true, 6f, 5f), "a new reason is logged at once");
            Assert.AreEqual(EmpireHomeLogPolicy.Kind.None, EmpireHomeLogPolicy.Next("open", "open", false, 99f, 0f), "a decisive reason is logged once, not repeated");
        }
    }
}
