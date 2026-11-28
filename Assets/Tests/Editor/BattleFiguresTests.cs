using System.Linq;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-430 slice 1: which model a card shows per evolution step, the per-tier live-figure caps, the kill switch, and the fallback to the 2D standee.</summary>
    public class BattleFiguresTests
    {
        [TearDown]
        public void TearDown()
        {
            ReleaseFlags.SetSnapshotForTests(null);
            DeviceTiers.OverrideForTests(null);
            BattleFigureStage.Close();
        }

        [Test]
        public void EvolutionSteps0To2_UseTheBaseModel_Step3_UsesThePremium()
        {
            System.Func<string, bool> all = id => true;
            foreach (int step in new[] { 0, 1, 2 }) Assert.AreEqual("haroth", FigureModelId.Resolve("haroth", step, all), "step " + step);
            Assert.AreEqual("haroth_premium", FigureModelId.Resolve("haroth", 3, all));
        }

        [Test]
        public void AMissingPremium_FallsBackToTheBase_AndAMissingBaseToNothing()
        {
            Assert.AreEqual("haroth", FigureModelId.Resolve("haroth", 3, id => id == "haroth"), "no premium: the base model");
            Assert.IsNull(FigureModelId.Resolve("haroth", 0, id => false), "no model: the caller keeps the 2D standee");
            Assert.IsNull(FigureModelId.Resolve(null, 0, id => true));
            Assert.IsNull(FigureModelId.Resolve("", 0, id => true));
            Assert.IsNull(FigureModelId.Resolve("haroth", 0, null));
        }

        [Test]
        public void High_AllowsTheWholeBoard_Mid_OnlyTheFrontRow_Low_Nobody()
        {
            for (int n = 0; n < BattleFigurePolicy.HighCap; n++) Assert.IsTrue(BattleFigurePolicy.LiveAllowed(DeviceTier.High, 2, n), "High, count " + n);
            Assert.IsFalse(BattleFigurePolicy.LiveAllowed(DeviceTier.High, 0, BattleFigurePolicy.HighCap), "the 19th is an impostor");
            Assert.IsTrue(BattleFigurePolicy.LiveAllowed(DeviceTier.Mid, 0, 0));
            Assert.IsFalse(BattleFigurePolicy.LiveAllowed(DeviceTier.Mid, 1, 0), "Mid: middle row is an impostor");
            Assert.IsFalse(BattleFigurePolicy.LiveAllowed(DeviceTier.Mid, 2, 0), "Mid: back row is an impostor");
            Assert.IsFalse(BattleFigurePolicy.LiveAllowed(DeviceTier.Mid, 0, BattleFigurePolicy.MidCap));
            Assert.IsFalse(BattleFigurePolicy.LiveAllowed(DeviceTier.Low, 0, 0), "Low: every unit keeps its sprite");
        }

        [Test]
        public void TheKillSwitch_IsOffInTheShippedConfig_AndOnInTheReviewDefaults()
        {
            var asset = Resources.Load<TextAsset>(ReleaseFlags.ConfigResource);
            Assert.IsNotNull(asset);
            StringAssert.Contains("\"_battle_3d_figures\"", asset.text, "the flag has its one-line comment");
            Assert.IsTrue(ReleaseFlags.Parse(asset.text).battle_3d_figures, "CR-481: on by default; a card with no baked prefab keeps its 2D standee");
            Assert.IsTrue(ReleaseFlags.Defaults(true).battle_3d_figures);
            Assert.IsFalse(ReleaseFlags.Defaults(false).battle_3d_figures);
        }

        [Test]
        public void FlagOff_NoFigureIsAttached_AndTheStageIsNotBuilt()
        {
            ReleaseFlags.SetSnapshotForTests(ReleaseFlags.Defaults(false));
            DeviceTiers.OverrideForTests(DeviceTier.High);
            var tile = new GameObject("tile", typeof(RectTransform)).GetComponent<RectTransform>();
            try
            {
                Assert.IsNull(BattleFigure3D.TryAttach(tile, "haroth", 0, false, null, 1f, 0, null));
                Assert.IsNull(BattleFigureStage.Instance, "off: no camera and no RenderTexture exist");
            }
            finally { Object.DestroyImmediate(tile.gameObject); }
        }

        [Test]
        public void FlagOn_ButNoBakedModel_KeepsTheStandee()
        {
            var s = ReleaseFlags.Defaults(false); s.battle_3d_figures = true;
            ReleaseFlags.SetSnapshotForTests(s);
            DeviceTiers.OverrideForTests(DeviceTier.High);
            var tile = new GameObject("tile", typeof(RectTransform)).GetComponent<RectTransform>();
            try
            {
                Assert.IsNull(BattleFigure3D.TryAttach(tile, "card_with_no_model_xyz", 0, false, null, 1f, 0, null), "no model under Resources/BattleFigures: the 2D standee stays");
                Assert.IsNull(BattleFigureStage.Instance);
            }
            finally { Object.DestroyImmediate(tile.gameObject); }
        }

        [Test]
        public void TheLungeCurve_StartsAndEndsAtRest_AndPeaksInTheMiddle()
        {
            Assert.AreEqual(0f, BattleFigurePolicy.Lunge01(0f)); Assert.AreEqual(0f, BattleFigurePolicy.Lunge01(1f));
            Assert.Greater(BattleFigurePolicy.Lunge01(0.5f), 0.99f);
            BattleFigurePolicy.Idle(3f, 0.4f, out float rise, out float sway);
            Assert.LessOrEqual(Mathf.Abs(rise), 2.5f + 0.001f); Assert.LessOrEqual(Mathf.Abs(sway), 2f + 0.001f);
        }

        [Test]
        public void CreatureMotionCurves_ReturnToStart_AndUsePositiveDurations()
        {
            Assert.AreEqual(0f, CreatureMotionProfiles.Loop01(0f, 1f));
            Assert.AreEqual(0f, CreatureMotionProfiles.Loop01(1f, 1f));
            Assert.AreEqual(0f, CreatureMotionProfiles.PingPong01(0f, 1f));
            Assert.AreEqual(0f, CreatureMotionProfiles.PingPong01(1f, 1f));
            Assert.Greater(CreatureMotionProfiles.For("ancient_dragon").runOutSeconds, 0f);
            Assert.Greater(CreatureMotionProfiles.For("centaur").attackASeconds, 0f);
        }
    }
}
