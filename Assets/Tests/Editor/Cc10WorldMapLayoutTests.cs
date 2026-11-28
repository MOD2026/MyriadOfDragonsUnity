using System.Collections.Generic;
using MyriadOfDragons.Frontier;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>Pure World Map spatial layout logic (docs/CC10_FRONTIER_RUNTIME_ASSET_HANDOFF_2026-09-27.md
    /// v4/v5). Every input is a real server field or a real adjacency computation over neighbors[] -
    /// this class never invents a node, an owner, a phase, or a hotspot; it only decides where a real
    /// id sits and which approved atlas cell its real state maps to.</summary>
    public class Cc10WorldMapLayoutTests
    {
        [Test]
        public void SectorFor_MatchesTheApprovedGrid_480x360_4x3()
        {
            Assert.AreEqual((0, 0), Cc10WorldMapLayout.SectorFor(0, 0));
            Assert.AreEqual((0, 0), Cc10WorldMapLayout.SectorFor(479, 359));
            Assert.AreEqual((1, 0), Cc10WorldMapLayout.SectorFor(480, 0));
            Assert.AreEqual((0, 1), Cc10WorldMapLayout.SectorFor(0, 360));
            Assert.AreEqual((3, 2), Cc10WorldMapLayout.SectorFor(1919, 1079));
        }

        [Test]
        public void WorldPositionFor_IsDeterministic_ForTheSameRealId()
        {
            (float x1, float y1) = Cc10WorldMapLayout.WorldPositionFor("n1");
            (float x2, float y2) = Cc10WorldMapLayout.WorldPositionFor("n1");
            Assert.AreEqual(x1, x2); Assert.AreEqual(y1, y2);
        }

        [Test]
        public void WorldPositionFor_DiffersAcrossRealIds_AndStaysWithinTheSafeMargin()
        {
            var seen = new HashSet<(float, float)>();
            foreach (string id in new[] { "n1", "n2", "n3", "hub", "patrol_road", "titan_vein_depths" })
            {
                (float x, float y) = Cc10WorldMapLayout.WorldPositionFor(id);
                Assert.GreaterOrEqual(x, 0f); Assert.LessOrEqual(x, Cc10WorldMapLayout.WorldWidth);
                Assert.GreaterOrEqual(y, 0f); Assert.LessOrEqual(y, Cc10WorldMapLayout.WorldHeight);
                seen.Add((x, y));
            }
            Assert.Greater(seen.Count, 1, "Different real node ids must not all collapse onto the same point.");
        }

        [Test]
        public void WorldPositionForNode_UsesOnlyTheServersLayoutXY_BE_fe0a2f5d()
        {
            var node = new Cc10MapNodeDto { nodeId = "titan_vein_depths", layoutX = 640, layoutY = 300 };
            (float x, float y) = Cc10WorldMapLayout.WorldPositionForNode(node);
            Assert.AreEqual(640f, x);
            Assert.AreEqual(300f, y);
        }

        [Test]
        public void WorldPositionForNode_NeverMatchesTheHashFallback_ForTheSameId()
        {
            // Proves the node path does not fall back to the old invented hash position even when a
            // real server LayoutX/LayoutY happens to be present - the server value always wins.
            var node = new Cc10MapNodeDto { nodeId = "n1", layoutX = 10, layoutY = 20 };
            (float hashX, float hashY) = Cc10WorldMapLayout.WorldPositionFor("n1");
            (float nodeX, float nodeY) = Cc10WorldMapLayout.WorldPositionForNode(node);
            Assert.AreEqual(10f, nodeX);
            Assert.AreEqual(20f, nodeY);
            Assert.IsFalse(nodeX == hashX && nodeY == hashY, "The real server layout key, not the hash fallback, must be used.");
        }

        [Test]
        public void PlacementWellCellIndex_OwnedIsAlwaysOccupied_RegardlessOfOtherFlags()
        {
            Assert.AreEqual(3, Cc10WorldMapLayout.PlacementWellCellIndex(owned: true, phaseUnlocked: false, adjacentToOwned: false, discovered: false));
            Assert.AreEqual(3, Cc10WorldMapLayout.PlacementWellCellIndex(owned: true, phaseUnlocked: true, adjacentToOwned: true, discovered: true));
        }

        [Test]
        public void PlacementWellCellIndex_UnownedAdjacentAndUnlocked_IsAvailable()
        {
            Assert.AreEqual(1, Cc10WorldMapLayout.PlacementWellCellIndex(owned: false, phaseUnlocked: true, adjacentToOwned: true, discovered: true));
        }

        [Test]
        public void PlacementWellCellIndex_UnownedNotAdjacent_IsLocked()
        {
            Assert.AreEqual(2, Cc10WorldMapLayout.PlacementWellCellIndex(owned: false, phaseUnlocked: true, adjacentToOwned: false, discovered: false));
            Assert.AreEqual(2, Cc10WorldMapLayout.PlacementWellCellIndex(owned: false, phaseUnlocked: false, adjacentToOwned: false, discovered: true));
        }

        [Test]
        public void IsAdjacentToOwned_UsesOnlyRealNeighborEdges_NeverInventsAdjacency()
        {
            var nodes = new[]
            {
                new Cc10MapNodeDto { nodeId = "hub", owned = true, neighbors = new[] { "n1" } },
                new Cc10MapNodeDto { nodeId = "n1", owned = false, neighbors = new[] { "hub" } },
                new Cc10MapNodeDto { nodeId = "n2", owned = false, neighbors = System.Array.Empty<string>() },
            };
            Assert.IsTrue(Cc10WorldMapLayout.IsAdjacentToOwned(nodes, "n1"), "n1 is a real neighbor of the owned hub.");
            Assert.IsFalse(Cc10WorldMapLayout.IsAdjacentToOwned(nodes, "n2"), "n2 has no real edge to any owned node.");
        }

        [Test]
        public void ThreatTierForBand_MapsTheFourRealPhaseNames_OuterToCentral()
        {
            Assert.AreEqual(0, Cc10WorldMapLayout.ThreatTierForBand(Cc10MapPhase.HomeOutpost));
            Assert.AreEqual(1, Cc10WorldMapLayout.ThreatTierForBand(Cc10MapPhase.OuterMarches));
            Assert.AreEqual(2, Cc10WorldMapLayout.ThreatTierForBand(Cc10MapPhase.InnerReach));
            Assert.AreEqual(3, Cc10WorldMapLayout.ThreatTierForBand(Cc10MapPhase.CentralRealm));
        }

        [Test]
        public void ClampPan_NeverShowsPastTheRealmBounds_AtEitherApprovedScale()
        {
            foreach (float scale in new[] { Cc10WorldMapLayout.PlacementScale, Cc10WorldMapLayout.StrategicScale })
            {
                (float x, float y) = Cc10WorldMapLayout.ClampPan(9999f, 9999f, scale, 1824f, 656f);
                Assert.LessOrEqual(x, 0f); Assert.LessOrEqual(y, 0f);
                (float x2, float y2) = Cc10WorldMapLayout.ClampPan(-9999f, -9999f, scale, 1824f, 656f);
                float worldW = Cc10WorldMapLayout.WorldWidth * scale, worldH = Cc10WorldMapLayout.WorldHeight * scale;
                Assert.GreaterOrEqual(x2, System.Math.Min(0f, 1824f - worldW) - 0.01f);
                Assert.GreaterOrEqual(y2, System.Math.Min(0f, 656f - worldH) - 0.01f);
            }
        }

        [Test]
        public void ApprovedScaleConstants_AreWithinTheHandoffsDeclaredRanges()
        {
            Assert.GreaterOrEqual(Cc10WorldMapLayout.PlacementScale, 1.00f);
            Assert.LessOrEqual(Cc10WorldMapLayout.PlacementScale, 1.35f);
            Assert.GreaterOrEqual(Cc10WorldMapLayout.StrategicScale, 0.55f);
            Assert.LessOrEqual(Cc10WorldMapLayout.StrategicScale, 0.85f);
        }

        [Test]
        public void WorldToScreen_IsAPureLinearTransform_OfPanAndScale()
        {
            (float sx, float sy) = Cc10WorldMapLayout.WorldToScreen(100f, 200f, 10f, -5f, 2f);
            Assert.AreEqual(100f * 2f + 10f, sx, 0.001f);
            Assert.AreEqual(200f * 2f + (-5f), sy, 0.001f);
        }
    }
}
