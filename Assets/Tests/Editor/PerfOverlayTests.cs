using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-379: the hidden performance overlay: five quick taps, the line it shows, and that it opens and closes.</summary>
    public class PerfOverlayTests
    {
        [TearDown] public void TearDown() { if (PerfOverlay.IsOn) PerfOverlay.Toggle(); DeviceTiers.OverrideForTests(null); }

        [Test]
        public void FiveQuickTaps_OpenIt_FourDoNot_AndASlowGapStartsOver()
        {
            var c = new TapCounter();
            Assert.IsFalse(c.Tap(0f)); Assert.IsFalse(c.Tap(0.5f)); Assert.IsFalse(c.Tap(1f)); Assert.IsFalse(c.Tap(1.5f), "four taps are not enough");
            Assert.IsTrue(c.Tap(2f), "the fifth tap completes it");
            var d = new TapCounter();
            Assert.IsFalse(d.Tap(0f)); Assert.IsFalse(d.Tap(1f)); Assert.IsFalse(d.Tap(2f)); Assert.IsFalse(d.Tap(3f));
            Assert.IsFalse(d.Tap(6f), "a gap over two seconds starts the count again");
            Assert.IsFalse(d.Tap(6.5f)); Assert.IsFalse(d.Tap(7f)); Assert.IsFalse(d.Tap(7.5f));
            Assert.IsTrue(d.Tap(8f));
        }

        [Test]
        public void TheLine_ShowsFpsTierAndTheAnimatedMeshCount_AndNothingElse()
        {
            Assert.AreEqual("FPS 58   Tier Mid   Animated meshes 12", PerfOverlay.Format(58.4f, DeviceTier.Mid, 12));
        }

        [Test]
        public void Toggle_OpensAndClosesTheOverlay_WhichShowsTheCurrentTier()
        {
            DeviceTiers.OverrideForTests(DeviceTier.Low);
            Assert.IsFalse(PerfOverlay.IsOn);
            PerfOverlay.Toggle();
            Assert.IsTrue(PerfOverlay.IsOn);
            GameObject go = GameObject.Find(PerfOverlay.Name);
            Assert.IsNotNull(go);
            StringAssert.Contains("Tier Low", go.GetComponent<PerfOverlay>().TextForTests);
            Assert.IsFalse(go.GetComponentInChildren<Text>().raycastTarget, "the overlay never takes a tap");
            PerfOverlay.Toggle();
            Assert.IsFalse(PerfOverlay.IsOn);
        }
    }
}
