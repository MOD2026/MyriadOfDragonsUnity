using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-105: written, NOT run (no test runs without a named decision). Plain logic of the standee AN animation.</summary>
    public class StandeeAnimationTests
    {
        [Test]
        public void FrameIndex_LoopsAndHolds()
        {
            Assert.AreEqual(0, StandeeAnimMath.FrameIndex(0f, 6f, 24, true));
            Assert.AreEqual(1, StandeeAnimMath.FrameIndex(1f / 6f + 0.001f, 6f, 24, true));
            Assert.AreEqual(0, StandeeAnimMath.FrameIndex(24f / 6f + 0.001f, 6f, 24, true), "a loop wraps to frame 0");
            Assert.AreEqual(23, StandeeAnimMath.FrameIndex(99f, 6f, 24, false), "a one-shot holds its last frame");
        }

        [Test]
        public void FrameUv_FirstFrameIsTopLeft_AndAllCellsAreInsideTheSheet()
        {
            Rect first = StandeeAnimMath.FrameUv(0, 8, 3);
            Assert.AreEqual(0f, first.x, 1e-5f); Assert.AreEqual(2f / 3f, first.y, 1e-5f);
            for (int i = 0; i < 24; i++)
            {
                Rect r = StandeeAnimMath.FrameUv(i, 8, 3);
                Assert.GreaterOrEqual(r.xMin, 0f); Assert.LessOrEqual(r.xMax, 1f + 1e-5f);
                Assert.GreaterOrEqual(r.yMin, 0f); Assert.LessOrEqual(r.yMax, 1f + 1e-5f);
            }
        }

        [Test]
        public void State_IdleThenReactionThenIdle()
        {
            var s = new StandeeAnimState(24, 6f, 24, 6f);
            Assert.AreEqual(StandeeClip.Idle, s.Clip);
            Assert.IsTrue(s.Trigger());
            Assert.AreEqual(StandeeClip.Reaction, s.Clip);
            Assert.IsFalse(s.Trigger(), "a reaction already playing is not restarted");
            s.Advance(StandeeAnimMath.Duration(24, 6f) + 0.01f);
            Assert.AreEqual(StandeeClip.Idle, s.Clip);
            Assert.AreEqual(0f, s.Time);
            Assert.IsTrue(s.Trigger(), "a second reaction can follow once idle again");
        }

        [Test]
        public void State_WithoutAReactionClip_NeverReacts()
        {
            var s = new StandeeAnimState(24, 6f, 0, 0f);
            Assert.IsFalse(s.Trigger());
            Assert.AreEqual(StandeeClip.Idle, s.Clip);
        }

        [Test]
        public void ReducedMotion_ShowsTheFirstIdleFrameOnly()
        {
            var s = new StandeeAnimState(24, 6f, 24, 6f) { ReducedMotion = true };
            Assert.IsFalse(s.Trigger());
            s.Advance(5f);
            Assert.AreEqual(StandeeClip.Idle, s.Clip);
            Assert.AreEqual(0, s.Frame);
        }

        [Test]
        public void State_AdvanceDuringIdle_WrapsAndNeverLeavesTheSheet()
        {
            var s = new StandeeAnimState(24, 6f, 24, 6f);
            for (int i = 0; i < 1000; i++) { s.Advance(0.05f); Assert.That(s.Frame, Is.InRange(0, 23)); }
        }
    }
}
