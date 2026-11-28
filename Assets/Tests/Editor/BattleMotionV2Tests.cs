using MyriadOfDragons.Metagame;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-446: the battle motion curves and timings (docs/BATTLE_MOTION_SPEC_2026-10-24.md): the lunge reaches the target at the strike time, the flash follows the character mask and never a box, recoil and shake scale with damage, numbers pop and fade,
    /// death holds then dissolves, nothing changes with the flag off, the data file holds the spec numbers, and the impact sheets used exist. Written without a Unity run (no Library in the cr-440 worktree): compile and results are NOT verified here; FR runs this class when it ports.</summary>
    public class BattleMotionV2Tests
    {
        private static BattleMotionData D => new BattleMotionData();

        [TearDown]
        public void TearDown() { ReleaseFlags.SetSnapshotForTests(null); BattleMotion.SetDataForTests(null); }

        [Test]
        public void TheLunge_PullsBackFirst_ReachesTheTargetAtTheStrikeTime_OvershootsAndRecovers()
        {
            BattleMotionData d = D; float dist = 100f;
            Assert.AreEqual(0f, BattleMotion.LungePx(0f, dist, d), 0.001f);
            Assert.Less(BattleMotion.LungePx(d.attack.anticipation * 0.5f, dist, d), 0f, "anticipation: pulled back, away from the target");
            Assert.AreEqual(-d.attack.anticipationPx, BattleMotion.LungePx(d.attack.anticipation, dist, d), 0.01f);
            Assert.AreEqual(dist, BattleMotion.LungePx(BattleMotion.StrikeEnd(d), dist, d), 0.01f, "the figure is at the target exactly when the strike ends");
            Assert.AreEqual(0.26f, BattleMotion.StrikeEnd(d), 0.001f, "BS-92: 0.14 anticipation + 0.12 strike");
            Assert.AreEqual(0.12f, d.attack.strike, 0.0001f); Assert.AreEqual(0.20f, d.attack.recovery, 0.0001f);
            Assert.AreEqual(dist * (1f + d.attack.overshootFraction), BattleMotion.LungePx(BattleMotion.StrikeEnd(d) + d.attack.overshoot, dist, d), 0.01f, "overshoot 10 percent");
            Assert.AreEqual(0f, BattleMotion.LungePx(BattleMotion.AttackTotal(d), dist, d), 0.001f);
            Assert.AreEqual(0f, BattleMotion.LungePx(BattleMotion.AttackTotal(d) + 1f, dist, d), 0.001f);
            float last = -1000f;
            for (float t = d.attack.anticipation; t <= BattleMotion.StrikeEnd(d); t += 0.005f) { float v = BattleMotion.LungePx(t, dist, d); Assert.GreaterOrEqual(v, last - 0.001f, "the strike only moves toward the target"); last = v; }
        }

        [Test]
        public void TheLungeDistance_IsTheReachFraction_AndCapped()
        {
            BattleMotionData d = D;
            Assert.AreEqual(85f, BattleMotion.LungeDistance(100f, d), 0.001f);
            Assert.AreEqual(150f, BattleMotion.LungeDistance(900f, d), 0.001f);
            Assert.AreEqual(0f, BattleMotion.LungeDistance(-5f, d), 0.001f);
        }

        [Test]
        public void TheFlash_StartsAtThePeak_FallsToZero_AndGoesFromWhiteToRed()
        {
            BattleMotionData d = D;
            Assert.AreEqual(d.hit.flashPeak, BattleMotion.FlashAmount(0f, d), 0.001f);
            Assert.AreEqual(0f, BattleMotion.FlashAmount(d.hit.flashSeconds, d), 0.0001f);
            Assert.AreEqual(0f, BattleMotion.FlashAmount(-0.1f, d));
            float last = 2f;
            for (float t = 0f; t < d.hit.flashSeconds; t += 0.005f) { float a = BattleMotion.FlashAmount(t, d); Assert.LessOrEqual(a, last + 0.0001f); last = a; }
            Assert.AreEqual(Color.white, BattleMotion.FlashColour(0f, d));
            Color end = BattleMotion.FlashColour(d.hit.flashSeconds, d);
            Assert.Greater(end.r, end.g, "cooled to red");
        }

        [Test]
        public void TheMaskedFlash_FollowsTheSpriteAlpha_NeverABox()
        {
            Color flash = Color.white;
            Color clear = MaskedFlash.Blend(new Color(0.2f, 0.4f, 0.6f, 0f), 0.85f, flash);
            Assert.AreEqual(0f, clear.a, "a transparent pixel stays transparent: the corners of the sprite do not flash");
            Color half = MaskedFlash.Blend(new Color(0.2f, 0.4f, 0.6f, 0.5f), 0.85f, flash);
            Assert.AreEqual(0.5f, half.a, 0.0001f, "the alpha of the character is the mask");
            Color solid = MaskedFlash.Blend(new Color(0.2f, 0.4f, 0.6f, 1f), 1f, new Color(1f, 0f, 0f, 1f));
            Assert.AreEqual(new Color(1f, 0f, 0f, 1f), solid);
            Color none = MaskedFlash.Blend(new Color(0.2f, 0.4f, 0.6f, 1f), 0f, flash);
            Assert.AreEqual(new Color(0.2f, 0.4f, 0.6f, 1f), none, "amount 0 changes nothing");
        }

        [Test]
        public void Recoil_PushesBackByTheDamage_AndReturns()
        {
            BattleMotionData d = D;
            Assert.AreEqual(8f, BattleMotion.RecoilDistance(0f, d), 0.001f);
            Assert.Less(BattleMotion.RecoilDistance(1f, d), BattleMotion.RecoilDistance(5f, d));
            Assert.AreEqual(28f, BattleMotion.RecoilDistance(99f, d), 0.001f, "capped");
            Assert.AreEqual(BattleMotion.RecoilDistance(4f, d), BattleMotion.RecoilPx(d.hit.recoilOut, 4f, d), 0.01f, "the peak is at the end of the push");
            Assert.AreEqual(0f, BattleMotion.RecoilPx(0f, 4f, d), 0.001f);
            Assert.AreEqual(0f, BattleMotion.RecoilPx(BattleMotion.RecoilTotal(d), 4f, d), 0.001f);
            Assert.AreEqual(0.15f, BattleMotion.RecoilTotal(d), 0.001f, "BS-92: recoil 150 ms");
        }

        [Test]
        public void TheShake_ScalesWithDamage_IsCapped_AndEnds()
        {
            BattleMotionData d = D;
            Assert.AreEqual(0f, BattleMotion.ShakeAmplitude(0f, d));
            Assert.Less(BattleMotion.ShakeAmplitude(1f, d), BattleMotion.ShakeAmplitude(6f, d));
            Assert.AreEqual(10f, BattleMotion.ShakeAmplitude(99f, d), 0.001f);
            Assert.AreEqual(Vector2.zero, BattleMotion.ShakeOffset(d.hit.shakeSeconds + 0.01f, 5f, d));
            Assert.AreEqual(Vector2.zero, BattleMotion.ShakeOffset(0.05f, 0f, d), "no damage, no shake");
            Assert.LessOrEqual(Mathf.Abs(BattleMotion.ShakeOffset(0.02f, 99f, d).x), 10.001f);
        }

        [Test]
        public void TheNumber_PopsToThePeak_RisesAndFades()
        {
            BattleMotionData d = D;
            BattleMotion.NumberPose(0f, d, out float s0, out float r0, out float a0);
            Assert.AreEqual(d.number.startScale, s0, 0.001f); Assert.AreEqual(0f, r0, 0.001f); Assert.AreEqual(1f, a0, 0.001f);
            BattleMotion.NumberPose(d.number.popIn, d, out float sp, out _, out _);
            Assert.AreEqual(d.number.peakScale, sp, 0.001f);
            BattleMotion.NumberPose(d.number.popIn + d.number.popOut, d, out float sr, out _, out _);
            Assert.AreEqual(1f, sr, 0.001f, "settles to 1");
            BattleMotion.NumberPose(d.number.seconds, d, out _, out float rEnd, out float aEnd);
            Assert.AreEqual(d.number.risePx, rEnd, 0.001f); Assert.AreEqual(0f, aEnd, 0.001f);
            BattleMotion.NumberPose(d.number.seconds * 0.5f, d, out _, out _, out float aMid);
            Assert.AreEqual(1f, aMid, 0.001f, "opaque for the first 60 percent");
        }

        [Test]
        public void TheDeath_HoldsThenTiltsFallsAndDissolves()
        {
            BattleMotionData d = D;
            BattleMotion.DeathPose(0.05f, d, out float r0, out float f0, out float dis0);
            Assert.AreEqual(0f, r0); Assert.AreEqual(0f, f0); Assert.AreEqual(0f, dis0, "the hit-stop: nothing moves");
            BattleMotion.DeathPose(BattleMotion.DeathTotal(d), d, out float r1, out float f1, out float dis1);
            Assert.AreEqual(70f, r1, 0.01f); Assert.AreEqual(24f, f1, 0.01f); Assert.AreEqual(1f, dis1, 0.001f);
            Assert.AreEqual(0.25f, d.death.seconds, 0.0001f, "BS-92: the dissolve on defeat is 250 ms");
            Assert.AreEqual(0.35f, BattleMotion.DeathTotal(d), 0.001f, "100 ms hit-stop on the flash, then the 250 ms dissolve");
        }

        [Test]
        public void TheEmissionFlash_ScalesTheFlashColour_AndStaysOpaque()
        {
            Color e = BattleMotion.EmissionColour(0.5f, new Color(1f, 0.5f, 0.25f, 1f));
            Assert.AreEqual(1f, e.r, 0.0001f); Assert.AreEqual(0.5f, e.g, 0.0001f); Assert.AreEqual(0.25f, e.b, 0.0001f); Assert.AreEqual(1f, e.a);
            Color none = BattleMotion.EmissionColour(0f, Color.white);
            Assert.AreEqual(0f, none.r); Assert.AreEqual(0f, none.g);
            Assert.IsNull(BattleFigure3D.For(null), "no tile, no figure");
            var tile = new GameObject("tile", typeof(RectTransform)).GetComponent<RectTransform>();
            try { Assert.IsNull(BattleFigure3D.For(tile), "a unit with no live figure keeps its standee"); } finally { Object.DestroyImmediate(tile.gameObject); }
        }

        [Test]
        public void TheContactHitStop_IsAlwaysBetween60And100Ms()
        {
            BattleMotionData d = D;
            Assert.AreEqual(0.08f, BattleMotion.ContactHitStop(d), 0.0001f);
            d.attack.contactHitStop = 0.01f; Assert.AreEqual(0.06f, BattleMotion.ContactHitStop(d), 0.0001f);
            d.attack.contactHitStop = 0.5f; Assert.AreEqual(0.10f, BattleMotion.ContactHitStop(d), 0.0001f);
        }

        private sealed class U { public readonly string Name; public U(string n) { Name = n; } }

        [Test]
        public void OnlyTheFeaturedAttackerAndTarget_MayAnimate()
        {
            var a1 = new U("p-front"); var a2 = new U("p-back"); var b1 = new U("e-front"); var b2 = new U("e-back");
            var list = new System.Collections.Generic.List<(U unit, bool enemy, int loss, int lane)> { (a1, false, 1, 0), (a2, false, 0, 2), (b1, true, 4, 0), (b2, true, 2, 2) };
            BattleAnimBudget.PickFeatured(list, out U attacker, out U target);
            Assert.AreSame(b1, target, "the target is the unit that lost the most");
            Assert.AreSame(a1, attacker, "the attacker is an opposite-side unit of the same lane");
            Assert.IsTrue(BattleAnimBudget.MayAnimate(attacker, attacker, target)); Assert.IsTrue(BattleAnimBudget.MayAnimate(target, attacker, target));
            Assert.IsFalse(BattleAnimBudget.MayAnimate(a2, attacker, target)); Assert.IsFalse(BattleAnimBudget.MayAnimate(b2, attacker, target), "every other unit holds a static pose");
            int animating = 0; foreach (var e in list) if (BattleAnimBudget.MayAnimate(e.unit, attacker, target)) animating++;
            Assert.AreEqual(2, animating, "at most two units animate at once");
        }

        [Test]
        public void WhenNobodyLosesAnything_NobodyAnimates_AndWithoutASameLaneOpponentAnyOppositeUnitAttacks()
        {
            var a = new U("p"); var b = new U("e");
            BattleAnimBudget.PickFeatured(new System.Collections.Generic.List<(U unit, bool enemy, int loss, int lane)> { (a, false, 0, 0), (b, true, 0, 0) }, out U at0, out U tg0);
            Assert.IsNull(at0); Assert.IsNull(tg0);
            BattleAnimBudget.PickFeatured(new System.Collections.Generic.List<(U unit, bool enemy, int loss, int lane)> { (a, false, 0, 0), (b, true, 3, 2) }, out U at1, out U tg1);
            Assert.AreSame(b, tg1); Assert.AreSame(a, at1);
            BattleAnimBudget.PickFeatured<U>(null, out U atn, out U tgn); Assert.IsNull(atn); Assert.IsNull(tgn);
        }

        [Test]
        public void TheIdleWeightShift_StaysSmall_AndDiffersPerFigure()
        {
            BattleMotionData d = D;
            for (float t = 0f; t < 12f; t += 0.37f) { BattleMotion.Idle(t, 0.4f, d, out float dx, out float roll); Assert.LessOrEqual(Mathf.Abs(dx), 1.5001f); Assert.LessOrEqual(Mathf.Abs(roll), 1.2001f); }
            BattleMotion.Idle(1f, 0.0f, d, out float a, out _); BattleMotion.Idle(1f, 1.3f, d, out float b, out _);
            Assert.AreNotEqual(a, b, "a row does not sway in step");
        }

        [Test]
        public void WithTheFlagOff_TheNewMotionIsNotUsed_AndTheShippedConfigIsOff()
        {
            ReleaseFlags.SetSnapshotForTests(ReleaseFlags.Defaults(false));
            Assert.IsFalse(BattleMotion.Enabled, "off: every caller keeps the earlier motion");
            ReleaseFlags.SetSnapshotForTests(ReleaseFlags.Defaults(true));
            Assert.IsTrue(BattleMotion.Enabled);
            var asset = Resources.Load<TextAsset>(ReleaseFlags.ConfigResource);
            Assert.IsNotNull(asset);
            StringAssert.Contains("\"_battle_motion_v2\"", asset.text, "the flag has its one-line comment");
            Assert.IsTrue(ReleaseFlags.Parse(asset.text).battle_motion_v2, "CR-480: on by default");
        }

        [Test]
        public void TheDataFile_HoldsTheSpecNumbers_AndABrokenFileFallsBackToThem()
        {
            BattleMotionData fromFile = BattleMotionData.Parse(Resources.Load<TextAsset>(BattleMotion.DataResource).text);
            BattleMotionData spec = D;
            Assert.AreEqual(spec.attack.anticipation, fromFile.attack.anticipation, 0.0001f);
            Assert.AreEqual(spec.attack.strike, fromFile.attack.strike, 0.0001f);
            Assert.AreEqual(spec.attack.recovery, fromFile.attack.recovery, 0.0001f);
            Assert.AreEqual(spec.hit.flashSeconds, fromFile.hit.flashSeconds, 0.0001f);
            Assert.AreEqual(spec.death.seconds, fromFile.death.seconds, 0.0001f);
            Assert.AreEqual(spec.impact.lightSheet, fromFile.impact.lightSheet);
            Assert.AreEqual(spec.attack.anticipation, BattleMotionData.Parse("{ not json").attack.anticipation, 0.0001f);
            Assert.AreEqual(spec.attack.anticipation, BattleMotionData.Parse(null).attack.anticipation, 0.0001f);
        }

        [Test]
        public void TheImpactSheets_AreTheExistingArt_PickedByDamage()
        {
            BattleMotionData d = D;
            Assert.AreEqual("Blood_Splash", BattleMotion.ImpactSheet(1f, false, d));
            Assert.AreEqual("Critical_Slash", BattleMotion.ImpactSheet(3f, false, d));
            Assert.AreEqual("Kill_Burst", BattleMotion.ImpactSheet(1f, true, d));
            Assert.Greater(BattleMotion.ImpactSize(5f, d), BattleMotion.ImpactSize(1f, d));
            foreach (string sheet in new[] { d.impact.lightSheet, d.impact.heavySheet, d.impact.deathSheet })
                Assert.IsNotNull(Resources.Load<Texture2D>("UI/VFX/Sheets/" + sheet + "_sheet_8"), sheet + " exists under Resources/UI/VFX/Sheets");
        }
    }
}
