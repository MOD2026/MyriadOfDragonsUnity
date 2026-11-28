using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-404: FX_SPEC items 1-11 (existing art, no credits). Per effect: the art it plays exists, the trigger builds the player, and Reduced Motion shows the still (or nothing, as the spec lists).
    /// Items 1, 2, 3, 5, 6, 7, 8 and 10 were bound by CR-229 / CR-230 (tap ripple, clash pulse, defeat ash, crystal glow, draw sweep, coin burst, confetti, rarity ring); items 4 and 9 are bound here;
    /// item 11 has no spell effect to bind (no frost, poison or resurrect effect in <see cref="SpellEffect"/>); item 12 (lane-break shockwave) is HELD and not bound.
    /// </summary>
    public class FxSpecBindingTests
    {
        private bool _reduce; private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _reduce = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = false;
            _host = new GameObject("FxSpecHost", typeof(RectTransform));
        }

        [TearDown]
        public void TearDown() { MotionPolicy.ReduceMotion = _reduce; if (_host != null) Object.DestroyImmediate(_host); }

        private static void AssertAn7bOneShot(An7bClip clip, Transform parent)
        {
            Assert.IsNotNull(Resources.Load<Texture2D>(clip.Resource), clip.Name + ": the sheet is in Resources");
            MotionPolicy.ReduceMotion = false;
            An7bPlayer p = An7bPlayer.PlayOnce(parent, Vector2.zero, new Vector2(200f, 112f), clip, 0.8f);
            Assert.IsNotNull(p, clip.Name + ": the trigger builds the player");
            Object.DestroyImmediate(p.gameObject);
            MotionPolicy.ReduceMotion = true;
            Assert.IsNull(An7bPlayer.PlayOnce(parent, Vector2.zero, new Vector2(200f, 112f), clip, 0.8f), clip.Name + ": Reduced Motion plays no AN effect (never a frozen mid-frame)");
        }

        [Test] public void Item1_ButtonPressRipple_PlaysTheTapRippleSheet_AndNothingUnderReducedMotion() => AssertAn7bOneShot(An7bEffects.TapRipple, _host.transform);

        [Test]
        public void Item2_ClashResultPulse_BothStripsExist_ForTheWinAndTheLossSide()
        {
            // the pulse plays the sheet strip when one is imported and otherwise the existing still of the same name (SpriteStrip.Load is null without a strip)
            foreach (string name in new[] { "Generic_Magic_Impact", "Critical_Slash" })
            {
                Sprite[] strip = SpriteStrip.Load(name);
                Assert.IsTrue((strip != null && strip.Length > 0) || Resources.Load<Sprite>("UI/VFX/" + name) != null, name + ": a strip or the still exists");
            }
        }

        [Test]
        public void Item3_DefeatAsh_IsALoopedNormalBlendSheet_PlayedOnTheResultScreen_NothingUnderReducedMotion()
        {
            Assert.IsTrue(An7bEffects.DefeatAsh.Loop); Assert.AreEqual(An7bBlend.Normal, An7bEffects.DefeatAsh.Blend); Assert.AreEqual(38, An7bEffects.DefeatAsh.Frames);
            AssertAn7bOneShot(An7bEffects.DefeatAsh, _host.transform);
        }

        [Test]
        public void Item4_StageStars_OneStaggeredBurstPerEarnedStar_RingStillUnderReducedMotion()
        {
            RewardFxLayer[] s0 = RewardFxPlan.ForStageStar(0), s2 = RewardFxPlan.ForStageStar(2);
            Assert.AreEqual(2, s0.Length, "a rune ring behind the star and a sparkle fall over it");
            Assert.AreEqual(RewardFxPlan.RingGold, s0[0].Sheet); Assert.AreEqual(RewardFxPlan.SparkleFall, s0[1].Sheet);
            Assert.AreEqual(RewardFxPlan.StarStagger * 2f, s2[0].Delay - s0[0].Delay, 0.0001f, "stars start 0.25 s apart");
            Assert.AreEqual(RewardFxPlan.ForStageStar(1)[0].Delay, RewardFxPlan.For(RewardFxMoment.StageStar, 1)[0].Delay, "the moment table agrees");
            foreach (RewardFxLayer l in s0) Assert.AreEqual(8, SpriteStrip.Load(l.Sheet).Length, l.Sheet + ": an 8-frame sheet");

            MotionPolicy.ReduceMotion = false;
            RewardFxPlayer play = RewardFxPlayer.Play(_host.transform, new Vector2(960f, 400f), s0);
            Assert.IsNotNull(play, "the trigger plays the sheets"); Assert.AreEqual(2, play.transform.childCount);
            Object.DestroyImmediate(play.gameObject);
            MotionPolicy.ReduceMotion = true;
            RewardFxPlayer still = RewardFxPlayer.Play(_host.transform, new Vector2(960f, 400f), s0);
            Assert.IsNotNull(still); Assert.AreEqual(1, still.transform.childCount, "Reduced Motion: the ring as one still, no sparkle fall");
        }

        [Test]
        public void Item5_LoadingCrystalGlow_IsAnAdditiveLoop_NothingUnderReducedMotion()
        {
            Assert.IsTrue(An7bEffects.CrystalGlow.Loop); Assert.AreEqual(An7bBlend.Additive, An7bEffects.CrystalGlow.Blend);
            Assert.IsNotNull(Resources.Load<Texture2D>(An7bEffects.CrystalGlow.Resource));
            MotionPolicy.ReduceMotion = false;
            An7bPlayer p = An7bPlayer.Loop(_host.transform, An7bEffects.CrystalGlow, new Vector2(0.2f, 0.15f), new Vector2(0.8f, 0.85f), 0.6f, "CrystalGlow");
            Assert.IsNotNull(p); Object.DestroyImmediate(p.gameObject);
            MotionPolicy.ReduceMotion = true;
            Assert.IsNull(An7bPlayer.Loop(_host.transform, An7bEffects.CrystalGlow, new Vector2(0.2f, 0.15f), new Vector2(0.8f, 0.85f), 0.6f, "CrystalGlow"), "the static sigil alone remains");
        }

        [Test]
        public void Item6_CardDrawSweep_ResolvesTheDrawMovementArt_InBothMotionModes()
        {
            AvatarSpell draw = AvatarSpell.CreateCatalog().FirstOrDefault(s => s.Effect == SpellEffect.DrawCards);
            Assert.IsNotNull(draw, "the catalog has a draw spell");
            foreach (bool reduce in new[] { false, true })
            {
                SpellVfxCatalog.Resolution r = SpellVfxCatalog.Resolve(draw, reduce);
                Assert.IsNotNull(r.Sprite, "Draw_Movement resolves (reduceMotion=" + reduce + ")");
                StringAssert.Contains("Draw_Movement", r.AssetPath);
            }
        }

        [Test]
        public void Item7_LevelUpBurst_PillarIsBound_CoinBurstSheetExists_PillarSkippedUnderReducedMotion()
        {
            AssertAn7bOneShot(An7bEffects.LevelUpPillar, _host.transform);
            Assert.AreEqual(8, SpriteStrip.Load(RewardFxPlan.BurstCoin).Length, "the coin burst is an 8-frame sheet");
            Assert.IsNotEmpty(RewardFxPlan.For(RewardFxMoment.LevelUp));
            MotionPolicy.ReduceMotion = true;
            RewardFxPlayer still = RewardFxPlayer.Play(_host.transform, Vector2.zero, new[] { new RewardFxLayer(RewardFxPlan.BurstCoin, new Vector2(220f, 220f), Vector2.zero, 0.15f) });
            Assert.IsNotNull(still); Assert.AreEqual(1, still.transform.childCount, "the coin burst is one still");
        }

        [Test]
        public void Item8_VictoryConfetti_TheRewardFxSheetExists_AndTheBoundAn17ClipIsSilentUnderReducedMotion()
        {
            Assert.AreEqual(8, SpriteStrip.Load(RewardFxPlan.Root + "FX_Confetti_160x480_8f").Length);
            MotionPolicy.ReduceMotion = true;
            Assert.IsNull(An7bPlayer.PlayOnce(_host.transform, Vector2.zero, new Vector2(1920f, 1080f), An7bEffects.VictoryConfetti, 0.45f));
        }

        [Test]
        public void Item9_ChestOpen_IsAFourStepSequenceOfExistingSheets_AboutTwoAndAHalfSeconds_OneStillUnderReducedMotion()
        {
            RewardFxLayer[] plan = RewardFxPlan.For(RewardFxMoment.ChestOpen);
            Assert.AreEqual(4, plan.Length);
            for (int i = 1; i < plan.Length; i++) Assert.Greater(plan[i].Delay, plan[i - 1].Delay, "ring, shaft, burst, coins in order");
            float end = plan.Max(l => l.Delay) + 8f / RewardFxPlan.Fps;
            Assert.That(end, Is.InRange(2f, 3f), "about 2.5 s in all");
            foreach (RewardFxLayer l in plan) Assert.AreEqual(8, SpriteStrip.Load(l.Sheet).Length, l.Sheet);
            MotionPolicy.ReduceMotion = true;
            RewardFxPlayer still = RewardFxPlayer.Play(_host.transform, new Vector2(960f, 452f), plan);
            Assert.IsNotNull(still); Assert.AreEqual(1, still.transform.childCount, "Reduced Motion: the ring still only");
        }

        [Test]
        public void Item10_RarityRing_ExistsForRarity3To7_AsA512Still()
        {
            string[] rings = { "FX_Rarity_3_Ice_ThreePieces_512", "FX_Rarity_4_Teal_512", "FX_Rarity_5_Purple_512", "FX_Rarity_6_Gold_512", "FX_Rarity_7_RainbowGold_512" };
            foreach (string r in rings)
            {
                Sprite s = Resources.Load<Sprite>("UI/RewardFx/" + r);
                Assert.IsNotNull(s, r); Assert.AreEqual(512, s.texture.width, r);
            }
        }

        [Test]
        public void Item11_ExtraSpellFamilies_ArtExists_ButNoFrostPoisonOrResurrectEffectYetToBindThemTo()
        {
            foreach (string name in new[] { "Ice_Explosion", "Poison_Cloud", "Resurrection_Glow" })
                Assert.IsNotNull(Resources.Load<Sprite>("UI/VFX/" + name), name + " is imported and waiting");
            string[] effects = System.Enum.GetNames(typeof(SpellEffect));
            foreach (string e in effects) Assert.IsFalse(e.Contains("Frost") || e.Contains("Poison") || e.Contains("Resurrect") || e.Contains("Revive"),
                "a new spell effect '" + e + "' needs its entry in SpellVfxCatalog.FamilyAssetBaseName (Ice_Explosion, Poison_Cloud, Resurrection_Glow; scale up at most 2x)");
        }
    }
}
