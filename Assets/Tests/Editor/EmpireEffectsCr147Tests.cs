using System.Collections.Generic;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-147: written, NOT run. Torches, reward effects, the heavy-rain switch and the World Map read model.</summary>
    public class EmpireEffectsCr147Tests
    {
        // ---------------------------------------------------------------- (a) torches
        [Test]
        public void TheShippedAmbientFile_HasTwentyFourVerifiedTorches_InsideTheSceneFrame_AndNoDuplicates()
        {
            TextAsset ta = Resources.Load<TextAsset>("Config/empire_ambient");
            EmpireAmbientData d = EmpireAmbientData.Parse(ta.text);
            Assert.AreEqual(24, d.Torches3D.Count);
            var seen = new HashSet<Vector2>();
            foreach (Vector2 p in d.Torches3D)
            {
                Assert.That(p.x, Is.InRange(0f, 1920f)); Assert.That(p.y, Is.InRange(0f, 1080f));
                Assert.IsTrue(seen.Add(p), "duplicate " + p);
            }
            Assert.AreEqual(12, d.Torches.Count, "the old painted scene's torch list is untouched");
            Assert.IsNotNull(Resources.Load<Texture2D>("UI/Empire/Ambient/Torch_Flicker_loop_8"), "the existing flame loop");
        }

        [Test]
        public void TheBareLandScene_ShowsEveryTorchInTheWindow_NotJustFour()
        {
            Assert.AreEqual(24, EmpireLivingSceneView.MaxBaseTorches);
            Assert.Greater(EmpireLivingSceneView.MaxBaseTorches, EmpireLivingSceneView.MaxTorches);
            // the flame is drawn from a 256 px frame; its size is a tuned design number (a flame core is 20 to 40 px), so what is asserted is that it is visible and never bigger than the first 0.25x draw
            Assert.GreaterOrEqual(EmpireLivingSceneView.BaseTorchSize, 20f);
            Assert.LessOrEqual(EmpireLivingSceneView.BaseTorchSize, 256f * 0.25f);
        }

        // ---------------------------------------------------------------- (b) reward effects
        [Test]
        public void EveryPlannedLayer_IsAnExistingRewardFxSheet()
        {
            foreach (RewardFxMoment m in System.Enum.GetValues(typeof(RewardFxMoment)))
                for (int rarity = 1; rarity <= 7; rarity++)
                    foreach (RewardFxLayer l in RewardFxPlan.For(m, rarity))
                        Assert.IsNotNull(Resources.Load<Texture2D>(l.Sheet), m + " r" + rarity + ": " + l.Sheet);
        }

        [Test]
        public void BuildComplete_IsRingShaftAndBurst_AndLevelUpIsTheBlueSet()
        {
            RewardFxLayer[] b = RewardFxPlan.For(RewardFxMoment.BuildComplete);
            Assert.AreEqual(3, b.Length);
            Assert.AreEqual(RewardFxPlan.RingGold, b[0].Sheet); Assert.AreEqual(RewardFxPlan.ShaftGold, b[1].Sheet); Assert.AreEqual(RewardFxPlan.BurstMaterial, b[2].Sheet);
            Assert.Less(b[1].Offset.y, 0f, "the shaft rises");
            RewardFxLayer[] l = RewardFxPlan.For(RewardFxMoment.LevelUp);
            Assert.AreEqual(RewardFxPlan.RingBlue, l[0].Sheet); Assert.AreEqual(RewardFxPlan.ShaftBlue, l[1].Sheet);
        }

        [Test]
        public void ThePackRevealLadder_GrowsWithRarity_AndMatchesTheExistingRule()
        {
            Assert.AreEqual(0, RewardFxPlan.For(RewardFxMoment.PackReveal, 1).Length);
            Assert.AreEqual(0, RewardFxPlan.For(RewardFxMoment.PackReveal, 2).Length);
            Assert.AreEqual(RewardFxPlan.BurstMaterial, RewardFxPlan.For(RewardFxMoment.PackReveal, 3)[0].Sheet);
            Assert.AreEqual(RewardFxPlan.BurstMaterial, RewardFxPlan.For(RewardFxMoment.PackReveal, 4)[0].Sheet);
            Assert.AreEqual(RewardFxPlan.ShaftPurple, RewardFxPlan.For(RewardFxMoment.PackReveal, 5)[0].Sheet);
            Assert.AreEqual(RewardFxPlan.RingGold, RewardFxPlan.For(RewardFxMoment.PackReveal, 6)[0].Sheet);
            Assert.AreEqual(RewardFxPlan.RingGold, RewardFxPlan.For(RewardFxMoment.PackReveal, 7)[0].Sheet);
            Assert.AreEqual(RewardRevealEffect.FullCelebration, RewardEffectLogic.EffectForRarity(6));
        }

        [Test]
        public void ALevelUp_NeedsASeenLevel_AndARise()
        {
            Assert.IsFalse(RewardFxPlan.IsLevelUp(-1, 5), "the first look never celebrates");
            Assert.IsFalse(RewardFxPlan.IsLevelUp(5, 5));
            Assert.IsFalse(RewardFxPlan.IsLevelUp(6, 5));
            Assert.IsTrue(RewardFxPlan.IsLevelUp(5, 6));
        }

        [Test]
        public void ThePlayer_PlaysOnceAndCleansUp_AndUnderReducedMotionShowsOneStill()
        {
            bool old = MotionPolicy.ReduceMotion;
            var root = new GameObject("fxroot", typeof(RectTransform));
            try
            {
                MotionPolicy.ReduceMotion = true;
                RewardFxPlayer p = RewardFxPlayer.Play(root.transform, new Vector2(100f, 100f), RewardFxPlan.For(RewardFxMoment.BuildComplete));
                Assert.IsNotNull(p);
                Assert.AreEqual(1, p.transform.childCount, "one still frame, not three layers");
                Assert.IsNull(RewardFxPlayer.Play(root.transform, Vector2.zero, new RewardFxLayer[0]));
            }
            finally { MotionPolicy.ReduceMotion = old; Object.DestroyImmediate(root); }
        }

        // ---------------------------------------------------------------- (c) heavy rain
        [Test]
        public void HeavyRain_IsOffByDefault_AndTurnsOnAndOffWithoutLosingTheConfiguredValues()
        {
            Assert.IsFalse(ScreenMotion.HeavyRain, "default OFF until AN-9 has re-checked it");
            var cfg = new EmpireAmbientData();
            var w = new EmpireWeather(cfg, new List<Vector2>(), 1);
            float i0 = w.Intensity, a0 = w.RainAlpha;
            w.SetHeavyRain(true);
            Assert.AreEqual(1f, w.Intensity); Assert.GreaterOrEqual(w.RainAlpha, a0); Assert.GreaterOrEqual(w.RainAlpha, EmpireWeather.HeavyRainAlpha);
            Assert.GreaterOrEqual(w.ActiveCount(), 0); Assert.LessOrEqual(w.ActiveCount(), EmpireWeather.Cap);
            w.SetHeavyRain(false);
            Assert.AreEqual(i0, w.Intensity); Assert.AreEqual(a0, w.RainAlpha);
        }

        [Test]
        public void HeavyRain_AddsRainDrops_ComparedWithTheNormalSetting()
        {
            var w = new EmpireWeather(new EmpireAmbientData(), new List<Vector2>(), 1);
            int normal = w.ActiveCount(); w.SetHeavyRain(true);
            Assert.Greater(w.ActiveCount(), normal);
        }

        // ---------------------------------------------------------------- (d) World Map read model
        private static Cc10MapNodeDto Node(string id, bool owned = false, bool discovered = false, bool available = false, int x = 100, int y = 100) =>
            new Cc10MapNodeDto { nodeId = id, owned = owned, discovered = discovered, available = available, layoutX = x, layoutY = y };

        [Test]
        public void TheFogState_ComesOnlyFromServerFields_InAFixedOrder()
        {
            Assert.AreEqual(Cc10NodeFog.Owned, Cc10WorldMapReadModel.FogOf(Node("a", owned: true, discovered: true)));
            Assert.AreEqual(Cc10NodeFog.Discovered, Cc10WorldMapReadModel.FogOf(Node("a", discovered: true, available: true)));
            Assert.AreEqual(Cc10NodeFog.Reachable, Cc10WorldMapReadModel.FogOf(Node("a", available: true)));
            Assert.AreEqual(Cc10NodeFog.Fogged, Cc10WorldMapReadModel.FogOf(Node("a")));
            Assert.AreEqual(Cc10NodeFog.Fogged, Cc10WorldMapReadModel.FogOf(null));
        }

        [Test]
        public void TheNodeList_IsOrderedOwnedFirst_ThenById_AndSkipsNullsAndBlankIds()
        {
            var nodes = new[] { Node("zeta"), Node("beta", discovered: true), null, Node(""), Node("alpha", owned: true), Node("gamma", available: true), Node("alpine_pass", owned: true) };
            var list = Cc10WorldMapReadModel.NodeList(nodes);
            CollectionAssert.AreEqual(new[] { "alpha", "alpine_pass", "beta", "gamma", "zeta" }, list.ConvertAll(e => e.NodeId));
            Assert.AreEqual("Alpine Pass", list[1].Title);
            Assert.AreEqual(0, Cc10WorldMapReadModel.NodeList(null).Count);
        }

        [Test]
        public void TheSummary_CountsEachState()
        {
            var nodes = new[] { Node("a", owned: true), Node("b", owned: true), Node("c", discovered: true), Node("d", available: true), Node("e"), Node("f") };
            Assert.AreEqual("2 owned, 1 discovered, 1 reachable, 2 unexplored", Cc10WorldMapReadModel.Summary(nodes));
        }

        [Test]
        public void TheMinimapDots_AreTheServerLayout_NormalisedAndClamped()
        {
            var dots = Cc10WorldMapReadModel.MinimapDots(new[] { Node("a", x: 960, y: 540), Node("b", x: 5000, y: -20) });
            Assert.AreEqual(0.5f, dots[0].Norm.x, 1e-4f); Assert.AreEqual(0.5f, dots[0].Norm.y, 1e-4f);
            Assert.AreEqual(1f, dots[1].Norm.x); Assert.AreEqual(0f, dots[1].Norm.y);
        }

        [Test]
        public void TheMinimapFrame_IsTheWholeWorldWhenFitted_AndSmallerWhenZoomedIn()
        {
            float fit = Mathf.Max(1488f / Cc10WorldMapLayout.WorldWidth, 940f / Cc10WorldMapLayout.WorldHeight);
            Rect whole = Cc10WorldMapReadModel.MinimapViewport(0f, 0f, fit, 1488f, 940f);
            Assert.AreEqual(0f, whole.xMin); Assert.AreEqual(0f, whole.yMin);
            Rect zoomed = Cc10WorldMapReadModel.MinimapViewport(0f, 0f, fit * 2f, 1488f, 940f);
            Assert.Less(zoomed.width, whole.width + 1e-4f); Assert.Less(zoomed.height, whole.height + 1e-4f);
            Assert.GreaterOrEqual(zoomed.xMin, 0f); Assert.LessOrEqual(zoomed.xMax, 1f);
        }

        [Test]
        public void PanToCentre_PutsTheNodeInTheMiddle_ButNeverPastTheRealm()
        {
            const float scale = 1.5f, vw = 1488f, vh = 940f;
            (float x, float y) = Cc10WorldMapReadModel.PanToCentre(960f, 540f, scale, vw, vh);
            Assert.AreEqual(vw * 0.5f, 960f * scale + x, 1e-2f); Assert.AreEqual(vh * 0.5f, 540f * scale + y, 1e-2f);
            (float cx, float cy) = Cc10WorldMapReadModel.PanToCentre(0f, 0f, scale, vw, vh);
            Assert.AreEqual(0f, cx); Assert.AreEqual(0f, cy, "a corner node cannot pull the map past its edge");
        }
    }
}
