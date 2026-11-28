using MyriadOfDragons.Showcase;
using MyriadOfDragons.UI;
using NUnit.Framework;
using System.Linq;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-480: reduced motion mode, big-hit shake by HP share, banner pop and reward count-up. Relationships, not magnitudes. Not compiled or run here.</summary>
    public class BattleMotionCr480Tests
    {
        private static BattleMotionData D => new BattleMotionData();

        [Test]
        public void TheMode_FollowsTheFlag_AndReducedMotionIsStill()
        {
            Assert.AreEqual(BattleMotion.MotionMode.Legacy, BattleMotion.ModeFor(false, false));
            Assert.AreEqual(BattleMotion.MotionMode.Legacy, BattleMotion.ModeFor(false, true));
            Assert.AreEqual(BattleMotion.MotionMode.Full, BattleMotion.ModeFor(true, false));
            Assert.AreEqual(BattleMotion.MotionMode.Still, BattleMotion.ModeFor(true, true));
        }

        [Test]
        public void ASmallHit_DoesNotShake_AndTheShakeGrowsWithTheShareOfMaxHp()
        {
            BattleMotionData d = D;
            Assert.AreEqual(0f, BattleMotion.ShakeAmplitudeByShare(d.bigHitShare * 0.5f, d));
            float last = 0f;
            for (float share = d.bigHitShare; share <= 1f; share += 0.05f) { float a = BattleMotion.ShakeAmplitudeByShare(share, d); Assert.GreaterOrEqual(a, last - 0.0001f); Assert.LessOrEqual(a, d.hit.shakeMax + 0.0001f); last = a; }
            Assert.Greater(BattleMotion.ShakeAmplitudeByShare(1f, d), BattleMotion.ShakeAmplitudeByShare(d.bigHitShare, d));
            Assert.AreEqual(Vector2.zero, BattleMotion.ShakeOffsetByShare(d.hit.shakeSeconds, 1f, d), "the shake ends");
            Assert.AreEqual(Vector2.zero, BattleMotion.ShakeOffsetByShare(0.05f, 0f, d), "no shake for a small hit");
        }

        [Test]
        public void TheDamageShare_IsAFractionOfMaxHp()
        {
            Assert.AreEqual(0.25f, BattleMotion.DamageShare(5f, 20f), 0.0001f);
            Assert.AreEqual(1f, BattleMotion.DamageShare(50f, 20f));
            Assert.AreEqual(0f, BattleMotion.DamageShare(5f, 0f));
            Assert.IsTrue(BattleMotion.IsBigHit(D.bigHitShare, D));
        }

        [Test]
        public void TheBannerPop_StartsSmall_OvershootsOne_AndEndsAtExactlyOne()
        {
            BattleMotionData d = D;
            Assert.Less(BattleMotion.BannerScale(0f, d), 1f);
            float peak = 0f; for (float t = 0f; t <= d.result.bannerSeconds; t += 0.005f) peak = Mathf.Max(peak, BattleMotion.BannerScale(t, d));
            Assert.Greater(peak, 1f, "overshoot");
            Assert.AreEqual(1f, BattleMotion.BannerScale(d.result.bannerSeconds, d), 0.0001f);
            Assert.AreEqual(1f, BattleMotion.BannerScale(d.result.bannerSeconds + 5f, d));
        }

        [Test]
        public void TheCountUp_StartsAtZero_NeverDecreases_NeverPassesTheTarget_AndEndsOnIt()
        {
            BattleMotionData d = D; const int target = 250;
            Assert.AreEqual(0, BattleMotion.CountUp(0f, target, d));
            int last = 0; float end = d.result.countDelay + d.result.countSeconds;
            for (float t = 0f; t <= end + 0.5f; t += 0.01f) { int v = BattleMotion.CountUp(t, target, d); Assert.GreaterOrEqual(v, last); Assert.LessOrEqual(v, target); last = v; }
            Assert.AreEqual(target, BattleMotion.CountUp(end, target, d));
            Assert.AreEqual(0, BattleMotion.CountUp(10f, 0, d), "nothing to count");
        }

        [Test]
        public void TheFlash_IsShort_AndTheNumberRisesAndFades()
        {
            BattleMotionData d = D;
            Assert.LessOrEqual(d.hit.flashSeconds, 0.15f); Assert.GreaterOrEqual(d.hit.flashSeconds, 0.05f);
            BattleMotion.NumberPose(0f, d, out float s0, out float r0, out float a0); BattleMotion.NumberPose(d.number.seconds, d, out float s1, out float r1, out float a1);
            Assert.Greater(r1, r0, "rises"); Assert.Less(a1, a0 + 0.0001f, "fades"); Assert.AreEqual(1f, s1, 0.0001f);
        }

        [Test]
        public void TheBattleMotionRoute_SavesSixFramesPointFourSecondsApart_AfterTheClashStarts()
        {
            var steps = AutopilotSteps.BattleMotion().ToList();
            for (int i = 0; i < 6; i++) Assert.Contains("s:battle_motion_" + i, steps);
            for (int i = 0; i < 5; i++) Assert.AreEqual("w:0.4", steps[steps.IndexOf("s:battle_motion_" + i) + 1]);
            Assert.Less(steps.IndexOf("a:start"), steps.IndexOf("s:battle_motion_0"));
        }
    }
}
