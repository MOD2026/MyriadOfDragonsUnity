using System.Linq;
using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-152: the AN-7B effects: sheet geometry, frame selection, loop / one-shot / Reduced Motion, rarity selection, switches and the overlay table.</summary>
    public class An7bEffectsTests
    {
        private bool _reduce; private bool _lr, _hr, _sn, _fl, _ws, _gf;
        [SetUp]
        public void SetUp()
        {
            _reduce = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = false;
            _lr = ScreenMotion.LightRain; _hr = ScreenMotion.HeavyRain; _sn = ScreenMotion.Snow; _fl = ScreenMotion.FallingLeaves; _ws = ScreenMotion.WaterShimmer; _gf = ScreenMotion.GroundFog;
            An7bEffects.ResetForTests();
        }
        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduce;
            ScreenMotion.LightRain = _lr; ScreenMotion.HeavyRain = _hr; ScreenMotion.Snow = _sn; ScreenMotion.FallingLeaves = _fl; ScreenMotion.WaterShimmer = _ws; ScreenMotion.GroundFog = _gf;
        }

        [Test]
        public void TheTwelveBoundClips_AreImported_WithTheSheetGeometryOfThePacket()
        {
            CollectionAssert.Contains(An7bEffects.Bound, An7bEffects.DefeatAsh);      // CR-229: defeat_ash and crystal_glow are bound (the count itself moves with every new clip)
            CollectionAssert.Contains(An7bEffects.Bound, An7bEffects.CrystalGlow);
            foreach (An7bClip c in An7bEffects.Bound)
            {
                Texture2D tex = Resources.Load<Texture2D>(c.Resource);
                Assert.IsNotNull(tex, c.Name);
                bool an17 = c.Root == An7bEffects.An17Root;      // CR-177: the AN-17 strips are 12 cells of 456x256 (not the 341x192 AN-7B grid)
                float cw = an17 ? 456f : An7bEffects.CellW, ch = an17 ? 256f : An7bEffects.CellH;
                // MT-193: the MT-119 cap shrinks these sheets, so the packet's cell size is asserted as the grid's shape (columns x rows proportion kept) and as never larger than the source, not as the source pixel size
                float sourceW = cw * c.Cols, sourceH = ch * c.Rows;
                Assert.AreEqual(sourceW / sourceH, (float)tex.width / tex.height, 0.02f * sourceW / sourceH, c.Name + " keeps the grid's proportion");
                Assert.LessOrEqual(tex.width, sourceW, c.Name + " width"); Assert.LessOrEqual(tex.height, sourceH, c.Name + " height");
                if (!an17) { Assert.LessOrEqual(tex.width, 2048); Assert.LessOrEqual(tex.height, 2048); }
                Assert.LessOrEqual(c.Frames, c.Cols * c.Rows, c.Name);
                Assert.Greater(c.Frames, (c.Rows - 1) * c.Cols, c.Name + ": the last row is used");
            }
        }

        [Test]
        public void LoopsAreThirtyEightFramesAndOneShotsFortyEight_AtTwelveFps()
        {
            foreach (string n in new[] { "rain_light", "rain_heavy", "snow", "falling_leaves", "water_shimmer", "ground_fog" }) { Assert.IsTrue(An7bEffects.ByName(n).Loop, n); Assert.AreEqual(38, An7bEffects.ByName(n).Frames, n); }
            foreach (string n in new[] { "tap_ripple", "found_item", "levelup_pillar", "reveal_rare", "reveal_legendary", "upgrade_dust" }) { Assert.IsFalse(An7bEffects.ByName(n).Loop, n); Assert.AreEqual(48, An7bEffects.ByName(n).Frames, n); }
            Assert.AreEqual(12f, An7bEffects.Fps);
        }

        [Test]
        public void TheFrameRect_IsRowMajorFromTheTopLeft_InsideTheTexture_AndNeverOverlapsAnother()
        {
            An7bClip c = An7bEffects.RainLight; float w = 2046f, h = 1344f;
            Rect f0 = An7bEffects.FrameRect(c, 0, w, h), f1 = An7bEffects.FrameRect(c, 1, w, h), f6 = An7bEffects.FrameRect(c, 6, w, h);
            Assert.AreEqual(0f, f0.x); Assert.AreEqual(h - An7bEffects.CellH, f0.y, "frame 0 is the TOP-left cell");
            Assert.AreEqual(An7bEffects.CellW, f1.x, 1e-3f); Assert.AreEqual(f0.y, f1.y);
            Assert.AreEqual(0f, f6.x); Assert.AreEqual(f0.y - An7bEffects.CellH, f6.y, 1e-3f, "frame 6 starts the second row");
            for (int i = 0; i < c.Frames; i++)
            {
                Rect r = An7bEffects.FrameRect(c, i, w, h);
                Assert.GreaterOrEqual(r.xMin, 0f); Assert.GreaterOrEqual(r.yMin, 0f); Assert.LessOrEqual(r.xMax, w + 1e-3f); Assert.LessOrEqual(r.yMax, h + 1e-3f);
                for (int j = i + 1; j < c.Frames; j++) Assert.IsFalse(r.Overlaps(An7bEffects.FrameRect(c, j, w, h)), i + " vs " + j);
            }
        }

        [Test]
        public void ALoopWrapsOnTheLastFrame_AndAOneShotHoldsIt()
        {
            An7bClip loop = An7bEffects.GroundFog, shot = An7bEffects.FoundItem;
            Assert.AreEqual(0, An7bEffects.FrameIndex(loop, 0f, false));
            Assert.AreEqual(37, An7bEffects.FrameIndex(loop, 37f / 12f + 0.01f, false));
            Assert.AreEqual(0, An7bEffects.FrameIndex(loop, 38f / 12f + 0.01f, false), "wraps");
            Assert.AreEqual(47, An7bEffects.FrameIndex(shot, 99f, false), "a one-shot holds its last frame");
            Assert.IsFalse(An7bEffects.IsFinished(loop, 9999f, false), "a loop never finishes");
            Assert.IsFalse(An7bEffects.IsFinished(shot, 3.9f, false)); Assert.IsTrue(An7bEffects.IsFinished(shot, 4.01f, false));
        }

        [Test]
        public void UnderReducedMotion_EveryClipIsOneStillFrame()
        {
            foreach (An7bClip c in An7bEffects.Bound)
            {
                int still = An7bEffects.FrameIndex(c, 0f, true);
                Assert.AreEqual(still, An7bEffects.FrameIndex(c, 5.5f, true), c.Name);
                Assert.That(still, Is.InRange(0, c.Frames - 1));
                if (!c.Loop) Assert.IsTrue(An7bEffects.IsFinished(c, An7bEffects.StillSeconds + 0.01f, true), c.Name + ": the still is held briefly, then removed");
            }
        }

        [Test]
        public void TheRevealClip_FollowsRarity_CommonAndEpicAreNotBound()
        {
            Assert.AreSame(An7bEffects.RevealCommon, An7bEffects.ForReveal(1)); Assert.AreSame(An7bEffects.RevealCommon, An7bEffects.ForReveal(2));      // CR-177: reveal_common is bound
            Assert.AreSame(An7bEffects.RevealRare, An7bEffects.ForReveal(3)); Assert.AreSame(An7bEffects.RevealRare, An7bEffects.ForReveal(4));
            Assert.AreSame(An7bEffects.RevealEpic, An7bEffects.ForReveal(5), "CR-177: the AN-17 reveal_epic sheet is bound");
            Assert.AreSame(An7bEffects.RevealLegendary, An7bEffects.ForReveal(6)); Assert.AreSame(An7bEffects.RevealLegendary, An7bEffects.ForReveal(7));
        }

        [Test]
        public void VictoryConfettiAndRevealEpic_AreBound_AndRevealCommonKeepsItsStaticRing()
        {
            Assert.IsEmpty(An7bEffects.Pending);
            Assert.AreSame(An7bEffects.VictoryConfetti, An7bEffects.ByName("victory_confetti"));
            Assert.AreSame(An7bEffects.RevealEpic, An7bEffects.ByName("reveal_epic"));
            Assert.AreSame(An7bEffects.RevealCommon, An7bEffects.ByName(An7bEffects.KeptStatic));
        }

        [Test]
        public void TheGlowsAreAdditive_AndRainSnowLeavesAndDustAreNot()
        {
            foreach (string n in new[] { "water_shimmer", "ground_fog", "tap_ripple", "found_item", "levelup_pillar", "reveal_rare", "reveal_legendary" }) Assert.AreEqual(An7bBlend.Additive, An7bEffects.ByName(n).Blend, n);
            foreach (string n in new[] { "rain_light", "rain_heavy", "snow", "falling_leaves", "upgrade_dust" }) Assert.AreEqual(An7bBlend.Normal, An7bEffects.ByName(n).Blend, n);
        }

        [Test]
        public void TheSwitches_RainSnowAndLeavesAreOffByDefault_FogAndShimmerAreOn()
        {
            // SetUp saved the values the switches had when the test started (nothing else in the suite turns them on and leaves them on)
            Assert.IsFalse(_lr, "light rain default OFF"); Assert.IsFalse(_hr, "heavy rain default OFF"); Assert.IsFalse(_sn, "snow default OFF"); Assert.IsFalse(_fl, "falling leaves default OFF");
            Assert.IsTrue(_ws, "water shimmer default ON"); Assert.IsTrue(_gf, "ground fog default ON");
        }

        [Test]
        public void TheOverlayTable_HeavyRainReplacesLightRain_AndFogIsTheBottomThird()
        {
            var table = EmpireAn7bOverlays.Table();
            var light = table.First(d => d.Clip == An7bEffects.RainLight); var heavy = table.First(d => d.Clip == An7bEffects.RainHeavy);
            ScreenMotion.LightRain = true; ScreenMotion.HeavyRain = false;
            Assert.IsTrue(light.On()); Assert.IsFalse(heavy.On());
            ScreenMotion.HeavyRain = true;
            Assert.IsFalse(light.On(), "the heavy storm replaces the light rain"); Assert.IsTrue(heavy.On());
            var fog = table.First(d => d.Clip == An7bEffects.GroundFog);
            Assert.AreEqual(0f, fog.Min.y); Assert.AreEqual(1f / 3f, fog.Max.y, 1e-4f); Assert.AreEqual(An7bBlend.Additive, fog.Clip.Blend);
            ScreenMotion.Snow = false; ScreenMotion.FallingLeaves = false;
            Assert.IsFalse(table.First(d => d.Clip == An7bEffects.Snow).On()); Assert.IsFalse(table.First(d => d.Clip == An7bEffects.FallingLeaves).On());
            foreach (var d in table) { Assert.That(d.Alpha, Is.InRange(0.05f, 1f)); Assert.IsNotNull(d.On); }
        }

        [Test]
        public void UpgradeDust_IsSixtyPercent()
        {
            Assert.AreEqual(0.6f, An7bEffects.UpgradeDustAlpha);
        }

        [Test]
        public void ThePlayers_AreBuiltFromTheRealSheets_ARaycastFreeImage_AndTheOverlayLayerHoldsSix()
        {
            var root = new GameObject("root", typeof(RectTransform));
            try
            {
                An7bPlayer once = An7bPlayer.PlayOnce(root.transform, Vector2.zero, new Vector2(200f, 100f), An7bEffects.FoundItem, 0.8f);
                Assert.IsNotNull(once);
                var img = once.GetComponent<UnityEngine.UI.Image>();
                Assert.IsFalse(img.raycastTarget); Assert.AreEqual(0.8f, img.color.a, 1e-4f); Assert.IsNotNull(img.sprite);
                Assert.IsNotNull(An7bPlayer.Loop(root.transform, An7bEffects.GroundFog, Vector2.zero, new Vector2(1f, 1f / 3f), 0.5f));
                EmpireAn7bOverlays layer = EmpireAn7bOverlays.Add(root.transform);
                Assert.AreEqual(6, layer.GetComponentsInChildren<An7bPlayer>(true).Length);
                Assert.IsNull(An7bPlayer.PlayOnce(null, Vector2.zero, Vector2.one, An7bEffects.FoundItem));
                Assert.IsNull(An7bPlayer.PlayOnce(root.transform, Vector2.zero, Vector2.one, null));
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
