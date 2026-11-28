using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-111 / CR-1988 (P2264b): plain maths of the tutorial TAP cue (a ring on what to tap; the drag ghost is gone) and of the short hint.</summary>
    public class TutorialCueTests
    {
        [Test]
        public void TapRing_PulsesInsideItsAlphaBand_AndRepeatsEachPulse()
        {
            for (float time = 0f; time <= 3f; time += 0.05f) Assert.That(TutorialCueMath.TapRingAlpha(time, false), Is.InRange(TutorialCueMath.TapRingMinAlpha - 1e-4f, TutorialCueMath.TapRingMaxAlpha + 1e-4f));
            Assert.AreEqual(TutorialCueMath.TapRingMinAlpha, TutorialCueMath.TapRingAlpha(0f, false), 1e-4f, "the pulse starts at its dimmest");
            Assert.AreEqual(TutorialCueMath.TapRingMaxAlpha, TutorialCueMath.TapRingAlpha(TutorialCueMath.TapPulseSeconds * 0.5f, false), 1e-4f, "and is brightest half a pulse later");
            Assert.AreEqual(TutorialCueMath.TapRingAlpha(0.3f, false), TutorialCueMath.TapRingAlpha(0.3f + TutorialCueMath.TapPulseSeconds, false), 1e-4f);
        }

        [Test]
        public void TapRing_IsSteadyUnderReducedMotion_AndStillReadable()
        {
            float firstAlpha = TutorialCueMath.TapRingAlpha(0f, true), laterAlpha = TutorialCueMath.TapRingAlpha(0.77f, true);
            Assert.AreEqual(firstAlpha, laterAlpha, 1e-4f); Assert.Greater(firstAlpha, TutorialCueMath.TapRingMinAlpha);
        }

        [Test]
        public void TapRing_IsLargerThanItsTargetOnEverySide()
        {
            Vector2 ringSize = TutorialCueMath.TapRingSize(new Vector2(126f, 126f));
            Assert.AreEqual(166f, ringSize.x, 1e-4f); Assert.AreEqual(166f, ringSize.y, 1e-4f);
        }

        [Test]
        public void Hint_DisappearsAfterFourSeconds_AndStaysGone()
        {
            Assert.AreEqual(1f, TutorialCueMath.HintAlpha(0f)); Assert.AreEqual(1f, TutorialCueMath.HintAlpha(3.9f));
            Assert.AreEqual(0f, TutorialCueMath.HintAlpha(4.5f)); Assert.AreEqual(0f, TutorialCueMath.HintAlpha(60f));
        }
    }
}
