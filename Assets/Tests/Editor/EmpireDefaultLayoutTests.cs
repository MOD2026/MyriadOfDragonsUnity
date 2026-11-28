using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-131 (D394): written, NOT run. Footprints for all 11 buildings live in empire_grid.json; a NEW profile has only Castle, Gate and Barracks placed; saved placements are authoritative; routes never cross a footprint.</summary>
    public class EmpireDefaultLayoutTests
    {
        private static EmpireBaseMap Map()
        {
            TextAsset ta = Resources.Load<TextAsset>("Config/empire_base_map");
            Assert.IsNotNull(ta); return EmpireBaseMap.Parse(ta.text);
        }

        private static EmpireGrid Grid(EmpireBaseMap m)
        {
            TextAsset ta = Resources.Load<TextAsset>("Config/empire_grid");
            Assert.IsNotNull(ta); EmpireGrid g = EmpireGrid.Parse(ta.text); m.ApplyFootprints(g); return g;
        }

        [SetUp] public void SetUp() => EmpireBuildingPlacements.ResetConfigForTests();
        [TearDown] public void TearDown() => EmpireBuildingPlacements.ResetConfigForTests();

        // ---------------------------------------------------------------- data
        [Test]
        public void TheGridFile_HoldsTheElevenFootprints_AndDefaultTwoByTwo()
        {
            EmpireGrid g = Grid(Map());
            var expected = new Dictionary<string, Vector2Int>
            {
                { "Castle", new Vector2Int(4, 3) }, { "Gate", new Vector2Int(3, 2) }, { "Barracks", new Vector2Int(2, 2) }, { "Storage", new Vector2Int(2, 2) },
                { "TrainingGrounds", new Vector2Int(3, 3) }, { "Quarry", new Vector2Int(3, 2) }, { "Academy", new Vector2Int(3, 3) }, { "Embassy", new Vector2Int(3, 3) },
                { "TreeOfKnowledge", new Vector2Int(3, 3) }, { "Prison", new Vector2Int(2, 2) }, { "GuildHall", new Vector2Int(3, 2) },
            };
            foreach (var kv in expected) Assert.AreEqual(kv.Value, g.FootprintOf(kv.Key), kv.Key);
            Assert.AreEqual(new Vector2Int(2, 2), g.DefaultFootprint);
        }

        [Test]
        public void TheGridFilesFootprints_WinOverTheSpriteTable()
        {
            EmpireBaseMap m = Map();
            EmpireGrid g = Grid(m);
            Assert.AreEqual(new Vector2Int(3, 3), g.FootprintOf("TrainingGrounds"), "the grid file is the data truth, whatever BuildingsV2 says");
        }

        [Test]
        public void TheMask_IsEightHalfOpenRects_SixtyNineCells()
        {
            EmpireGrid g = Grid(Map());
            Assert.AreEqual(69, g.Mask.Count);
            Assert.IsTrue(g.IsBuildableCell(9, 2)); Assert.IsFalse(g.IsBuildableCell(13, 2), "x1 is exclusive (rect 9,2,13,5)");
            Assert.IsTrue(g.IsBuildableCell(12, 4)); Assert.IsFalse(g.IsBuildableCell(12, 5 + 3), "(12,8) is outside every rect"); Assert.IsFalse(g.IsBuildableCell(0, 0));
        }

        // ---------------------------------------------------------------- the default layout
        [Test]
        public void TheDefaultLayout_IsExactlyCastle_Gate_Barracks_AtTheStatedCells()
        {
            EmpireBaseMap m = Map(); EmpireGrid g = Grid(m);
            Dictionary<string, Vector2Int> layout = m.DefaultLayout(g);
            Assert.AreEqual(3, layout.Count);
            Assert.AreEqual(new Vector2Int(3, 1), layout["Castle"]);
            Assert.AreEqual(new Vector2Int(11, 8), layout["Gate"]);
            Assert.AreEqual(new Vector2Int(12, 5), layout["Barracks"]);
            foreach (string eight in new[] { "Storage", "Quarry", "TrainingGrounds", "Academy", "Embassy", "TreeOfKnowledge", "Prison", "GuildHall" })
                Assert.IsFalse(layout.ContainsKey(eight), eight + " is not drawn by default");
        }

        [Test]
        public void TheDefaultThree_DoNotOverlap_AreInTheGrid_AndBarracksIsInTheMask_CastleAndGateAreTheExceptions()
        {
            EmpireBaseMap m = Map(); EmpireGrid g = Grid(m);
            Dictionary<string, Vector2Int> layout = m.DefaultLayout(g);
            var rects = layout.ToDictionary(kv => kv.Key, kv => g.Footprint(kv.Key, kv.Value));
            foreach (var kv in rects) Assert.IsTrue(g.InGrid(kv.Value), kv.Key + " is inside the grid");
            foreach (var a in rects) foreach (var b in rects) if (string.CompareOrdinal(a.Key, b.Key) < 0) Assert.IsFalse(EmpireGrid.Overlaps(a.Value, b.Value), a.Key + " overlaps " + b.Key);
            Assert.IsTrue(g.IsBuildable(rects["Barracks"]), "Barracks stands on buildable land");
            Assert.IsFalse(g.IsBuildable(rects["Castle"]), "Castle is a fixed exception to the mask");
            Assert.IsFalse(g.IsBuildable(rects["Gate"]), "Gate is a fixed exception to the mask");
        }

        [Test]
        public void TheEmptyLand_HasSixtyFiveFreeBuildableCells()
        {
            EmpireBaseMap m = Map(); EmpireGrid g = Grid(m);
            var taken = new HashSet<Vector2Int>();
            foreach (var kv in m.DefaultLayout(g))
            {
                RectInt fp = g.Footprint(kv.Key, kv.Value);
                for (int x = fp.xMin; x < fp.xMax; x++) for (int y = fp.yMin; y < fp.yMax; y++) taken.Add(new Vector2Int(x, y));
            }
            int free = g.Mask.Count(c => !taken.Contains(c));
            Assert.AreEqual(69 - 4, free, "the 69 mask cells minus the 2x2 Barracks (Castle and Gate stand outside the mask)");
        }

        // ---------------------------------------------------------------- saved placements are authoritative
        [Test]
        public void ANewProfile_HasCastleGateAndBarracksPlaced()
        {
            var p = new PlayerProfile();
            var kinds = p.buildingPlacements.Select(x => x.buildingId).ToList();
            CollectionAssert.AreEquivalent(new[] { EmpireBuildingKind.Castle, EmpireBuildingKind.Gate, EmpireBuildingKind.Barracks }, kinds);
            Assert.IsEmpty(EmpireBuildingPlacements.Validate(p.buildingPlacements));
        }

        [Test]
        public void AProfileThatAlreadyHasPlacements_NeverGetsTheDefaultLayoutReapplied()
        {
            var p = new PlayerProfile();
            p.buildingPlacements = new[]
            {
                new EmpireBuildingPlacement(EmpireBuildingKind.Castle, 3, 1), new EmpireBuildingPlacement(EmpireBuildingKind.Gate, 11, 8),
            };
            EmpireBuildingPlacements.Repair(p);
            Assert.IsFalse(p.buildingPlacements.Any(x => x.buildingId == EmpireBuildingKind.Barracks), "no Barracks is invented for a profile that does not hold one");
            Assert.AreEqual(2, p.buildingPlacements.Length);
        }

        [Test]
        public void ASavedPlacement_IsDrawnWhereItWasPlaced_EvenForABuildingThatCannotBeUpgradedInThisBuild()
        {
            EmpireBaseMap m = Map(); EmpireGrid g = Grid(m);
            var saved = new Dictionary<string, Vector2Int> { { "Storage", new Vector2Int(5, 5) }, { "Barracks", new Vector2Int(12, 5) } };
            Dictionary<string, Vector2Int> layout = m.Resolve(g, saved);
            Assert.AreEqual(new Vector2Int(5, 5), layout["Storage"]);
            Assert.AreEqual(new Vector2Int(12, 5), layout["Barracks"]);
            Assert.IsTrue(layout.ContainsKey("Castle") && layout.ContainsKey("Gate"));
            Assert.IsFalse(layout.ContainsKey("Academy"), "nothing the player did not place appears");
        }

        [Test]
        public void ANothingSavedAtAll_DrawsTheDefaultThree()
        {
            EmpireBaseMap m = Map(); EmpireGrid g = Grid(m);
            Assert.AreEqual(3, m.Resolve(g, null).Count);
        }

        // ---------------------------------------------------------------- routes
        [Test]
        public void TheRoutesOfTheDefaultThree_NeverCrossAFootprint_AndEveryBuildingKeepsAClearApproach()
        {
            EmpireBaseMap m = Map(); EmpireGrid g = Grid(m);
            Dictionary<string, Vector2Int> layout = m.DefaultLayout(g);
            LivingPaths paths = EmpireBaseLayout.BuildPaths(m, g, layout);
            var blocks = layout.Select(kv => g.ScenePx(g.Footprint(kv.Key, kv.Value))).ToList();
            foreach (LivingRoad road in paths.Roads) Assert.IsFalse(EmpireBaseLayout.PathCrosses(road.Points, blocks), road.Name + " crosses a footprint");
            foreach (var kv in layout)
            {
                Vector2 approach = EmpireBaseLayout.Approach(g, kv.Key, kv.Value);
                foreach (Rect r in blocks) Assert.IsFalse(r.Contains(approach), kv.Key + "'s approach point stands inside a footprint");
                Assert.IsTrue(paths.Roads.Any(r => r.Points.Contains(approach)), kv.Key + " has at least one route");
            }
        }

        [Test]
        public void TheRouter_GoesAround_AWallBetweenTwoPoints_AndKeepsTheEndPoints()
        {
            var wall = new List<Rect> { new Rect(100f, 0f, 100f, 300f) };
            Vector2 a = new Vector2(20f, 150f), b = new Vector2(300f, 150f);
            Vector2[] route = EmpireBaseLayout.Route(a, b, wall);
            Assert.AreEqual(a, route[0]); Assert.AreEqual(b, route[route.Length - 1]);
            Assert.IsFalse(EmpireBaseLayout.PathCrosses(route, wall));
            Assert.AreEqual(2, EmpireBaseLayout.Route(a, new Vector2(60f, 150f), wall).Length, "a clear road stays straight");
        }
    }
}
