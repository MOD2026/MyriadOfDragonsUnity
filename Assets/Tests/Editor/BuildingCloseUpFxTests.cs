using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;
using MyriadOfDragons.Empire;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1283: the close-up FX rules and config, without a scene.</summary>
    public class BuildingCloseUpFxTests
    {
        [Test]
        public void Config_HasEveryCastleStage_AndBarracksTier_WithAnchorsInsidePieceSpace()
        {
            var cfg = BuildingCloseUpFxMath.Load();
            Assert.IsNotNull(cfg, "building_close_fx.json parses");
            foreach (string t in new[] { "S1", "S2", "S3", "S4", "S5" }) Assert.IsNotNull(cfg.Find("Castle", t), "Castle " + t);
            foreach (string t in new[] { "T1", "T2", "T3" }) Assert.IsNotNull(cfg.Find("Barracks", t), "Barracks " + t);
            foreach (var p in cfg.placements)
                foreach (var a in p.fx)
                {
                    Assert.IsTrue(BuildingCloseUpFxMath.TryKind(a.type, out _), p.building + p.tier + " type " + a.type);
                    Assert.That(a.x, Is.InRange(0f, BuildingCloseUpFxMath.PieceSpace)); Assert.That(a.y, Is.InRange(0f, BuildingCloseUpFxMath.PieceSpace));
                }
        }

        [Test]
        public void EveryNewArtBuilding_HasThreeTierPlacements()
        {
            var cfg = BuildingCloseUpFxMath.Load();
            foreach (string b in new[] { "Barracks", "Gate", "Quarry", "Embassy", "Storage", "Academy", "TrainingGrounds", "Prison", "TreeOfKnowledge" })
                foreach (string t in new[] { "T1", "T2", "T3" }) Assert.IsNotNull(cfg.Find(b, t), b + " " + t);
        }

        [Test]
        public void TierKey_ComesFromTheEmpireSceneCode()
        {
            Assert.AreEqual("S1", BuildingCloseUpFxMath.TierKey("Castle", 6, true));
            Assert.AreEqual("S2", BuildingCloseUpFxMath.TierKey("Castle", 7, true));
            Assert.AreEqual("S5", BuildingCloseUpFxMath.TierKey("Castle", 30, true));
            Assert.AreEqual("T2", BuildingCloseUpFxMath.TierKey("Castle", 12, false));
            Assert.AreEqual("T3", BuildingCloseUpFxMath.TierKey("Barracks", 25, false));
            Assert.AreEqual(EmpireBaseMap.TierOf(10), 2);
        }

        [Test]
        public void Cap_IsZeroOnLowAndUnderReducedMotion_AndHalvedOnMid()
        {
            Assert.AreEqual(0, BuildingCloseUpFxMath.CapFor(DeviceTier.Low, false));
            Assert.AreEqual(0, BuildingCloseUpFxMath.CapFor(DeviceTier.High, true));
            Assert.Less(BuildingCloseUpFxMath.CapFor(DeviceTier.Mid, false), BuildingCloseUpFxMath.CapFor(DeviceTier.High, false));
        }

        [Test]
        public void Geometry_AnchorCentreIsLocalOrigin_AndFramesLoop()
        {
            Vector2 d = BuildingCloseUpFxMath.DrawnSize(new Vector2(1000f, 992f), 617f, 677f);
            Assert.That(d.y, Is.EqualTo(992f).Within(0.01f)); Assert.Less(d.x, 1000f);
            Assert.That((BuildingCloseUpFxMath.LocalPoint(d, 512f, 512f)).magnitude, Is.LessThan(0.01f));
            Assert.Greater(BuildingCloseUpFxMath.LocalPoint(d, 100f, 100f).y, 0f, "top of the piece is above the centre (y up)");
            Assert.AreEqual(0, BuildingCloseUpFxMath.FrameAt(0f, 12f, 36, 0f));
            Assert.AreEqual(1, BuildingCloseUpFxMath.FrameAt(1f / 12f + 0.001f, 12f, 36, 0f));
            Assert.AreEqual(0, BuildingCloseUpFxMath.FrameAt(3f, 12f, 36, 0f), "36 frames at 12 fps loop every 3 s");
        }
    }
}
