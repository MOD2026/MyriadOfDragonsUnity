using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Empire;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-109: written, NOT run (no test runs without a named decision). Plain logic of the bare-land scene: grid with flattened cells, buildable mask, default layout, sprite placement, roads, saved-layout resolution.</summary>
    public class EmpireBaseSceneTests
    {
        private static EmpireBaseMap Map()
        {
            TextAsset ta = Resources.Load<TextAsset>("Config/empire_base_map");
            Assert.IsNotNull(ta, "Config/empire_base_map is missing");
            return EmpireBaseMap.Parse(ta.text);
        }

        private static EmpireGrid Grid(EmpireBaseMap m)
        {
            TextAsset ta = Resources.Load<TextAsset>("Config/empire_grid");
            EmpireGrid g = EmpireGrid.Parse(ta != null ? ta.text : null);
            m.ApplyFootprints(g);
            return g;
        }

        [Test]
        public void FlattenedCells_AreUsedForYAndSnapRoundTrips()
        {
            EmpireGrid g = EmpireGrid.Parse("{\"cellSize\":120,\"cellHeight\":60,\"origin\":[0,60],\"cols\":16,\"rows\":16}");
            Assert.AreEqual(new Vector2Int(2, 3), g.CellOf(new Vector2(250f, 60f + 3 * 60f + 5f)));
            Assert.AreEqual(new Vector2(240f, 240f), g.CellMin(new Vector2Int(2, 3)));
            Rect r = g.ScenePx(new RectInt(2, 3, 2, 2));
            Assert.AreEqual(new Vector2(240f, 120f), r.size);
        }

        [Test]
        public void EveryBuildingIsInTheMap_WithAPositiveFootprint()
        {
            EmpireBaseMap m = Map();
            foreach (string k in new[] { "Castle", "Barracks", "Gate", "Storage", "TrainingGrounds", "Quarry", "Academy", "Embassy", "Prison", "TreeOfKnowledge", "GuildHall" })
            {
                Assert.IsTrue(m.Sprites.ContainsKey(k), k);
                Assert.Greater(m.Sprites[k].Fw * m.Sprites[k].Fh, 0);
            }
        }

        [Test]
        public void DefaultLayout_IsOnlyCastleGateAndBarracks_InsideTheGrid_WithoutOverlap_AndBarracksOnBuildableLand()
        {
            EmpireBaseMap m = Map(); EmpireGrid g = Grid(m);
            Dictionary<string, Vector2Int> layout = m.DefaultLayout(g);
            Assert.AreEqual(3, layout.Count, "D394: a new profile has only Castle, Gate and Barracks placed");
            CollectionAssert.AreEquivalent(new[] { "Castle", "Gate", "Barracks" }, layout.Keys);
            var rects = layout.ToDictionary(kv => kv.Key, kv => g.Footprint(kv.Key, kv.Value));
            foreach (var kv in rects)
            {
                Assert.IsTrue(g.InGrid(kv.Value), kv.Key);
                if (!EmpireGrid.IsFixed(kv.Key)) Assert.IsTrue(m.Buildable(g, kv.Value), kv.Key + " must stand on buildable land");
            }
            foreach (var a in rects) foreach (var b in rects) if (string.CompareOrdinal(a.Key, b.Key) < 0) Assert.IsFalse(EmpireGrid.Overlaps(a.Value, b.Value), a.Key + " overlaps " + b.Key);
        }

        [Test]
        public void GridJsonMask_MatchesThePlazaMask_AndTheQuarryIsThreeByTwo()
        {
            EmpireBaseMap m = Map(); EmpireGrid g = Grid(m);
            Assert.IsTrue(g.HasMask, "empire_grid.json must carry the buildable mask");
            Assert.AreEqual(new Vector2Int(3, 2), g.FootprintOf("Quarry"));
            var plazaOnly = Grid(m); plazaOnly.Mask.Clear();
            for (int x = 0; x < g.Cols; x++) for (int y = 0; y < g.Rows; y++)
                Assert.AreEqual(m.Buildable(plazaOnly, new RectInt(x, y, 1, 1)), g.IsBuildableCell(x, y), "cell " + x + "," + y);
        }

        [Test]
        public void DefaultLayout_IsDeterministic()
        {
            EmpireBaseMap m = Map(); EmpireGrid g = Grid(m);
            Dictionary<string, Vector2Int> one = m.DefaultLayout(g), two = m.DefaultLayout(g);
            foreach (var kv in one) Assert.AreEqual(kv.Value, two[kv.Key]);
        }

        [Test]
        public void Resolve_SavedPlacementsAreAuthoritative_AValidOneIsDrawn_AnInvalidOneIsDropped_AndNothingIsReapplied()
        {
            EmpireBaseMap m = Map(); EmpireGrid g = Grid(m);
            var saved = new Dictionary<string, Vector2Int> { { "Storage", new Vector2Int(5, 5) }, { "Quarry", new Vector2Int(0, 0) }, { "Castle", new Vector2Int(5, 5) } };
            Dictionary<string, Vector2Int> r = m.Resolve(g, saved);
            Assert.AreEqual(new Vector2Int(5, 5), r["Storage"], "a valid saved placement is drawn there (even if the building cannot be upgraded in this build)");
            Assert.IsFalse(r.ContainsKey("Quarry"), "(0,0) is not buildable land: dropped, never relocated");
            Assert.IsFalse(r.ContainsKey("Barracks"), "the default layout is not re-applied over a saved list that does not hold it");
            Assert.AreEqual(m.FixedAnchor(g, "Castle"), r["Castle"], "the fixed Castle is never moved by a save");
            Assert.AreEqual(3, m.Resolve(g, null).Count, "no saved list at all: the three default buildings");
        }

        [Test]
        public void Sprite_BaseCentreLandsOnTheFootprintCentre_AndTheSpriteScalesWithTheFootprint()
        {
            EmpireBaseMap m = Map(); EmpireGrid g = Grid(m);
            Vector2Int a = new Vector2Int(6, 5);
            Rect r = m.SpriteRect(g, "Barracks", a);
            EmpireSpriteInfo info = m.SpriteOf("Barracks"); float s = m.SpriteScale(g, "Barracks", a);
            Vector2 baseCentre = new Vector2(r.xMin + info.Ax * s, r.yMin + info.Ay * s);
            Assert.AreEqual(m.BaseCentre(g, "Barracks", a).x, baseCentre.x, 0.01f);
            Assert.AreEqual(m.BaseCentre(g, "Barracks", a).y, baseCentre.y, 0.01f);
            Dictionary<string, Vector2Int> layout = m.DefaultLayout(g);
            // CR-131: each sprite is scaled to its own footprint (the fit rule), so the drawn width follows that building's footprint, not another building's: it never exceeds 1.3 footprints wide
            foreach (string kind in new[] { "Castle", "Barracks" })
            {
                float drawn = m.SpriteScale(g, kind, layout[kind]) * m.SpriteOf(kind).W, footprintPx = g.FootprintOf(kind).x * g.CellSize;
                Assert.Greater(drawn, 0f, kind); Assert.LessOrEqual(drawn, footprintPx * 1.3f, kind + " is drawn within its own footprint width");
            }
        }

        [Test]
        public void EverySprite_StaysInsideTheScreenWithA48pxMargin_AtTheDefaultLayout()
        {
            EmpireBaseMap m = Map(); EmpireGrid g = Grid(m);
            foreach (var kv in m.DefaultLayout(g))
            {
                Rect r = m.SpriteRect(g, kv.Key, kv.Value);
                Assert.GreaterOrEqual(r.xMin, 48f - 0.5f, kv.Key); Assert.GreaterOrEqual(r.yMin, 48f - 0.5f, kv.Key);
                Assert.LessOrEqual(r.xMax, 1920f - 48f + 0.5f, kv.Key); Assert.LessOrEqual(r.yMax, 1080f - 48f + 0.5f, kv.Key);
            }
        }

        [Test]
        public void PlateResolver_NeverLeavesTwoPlatesOverlapping_OrFallsBackToTheMedallion()
        {
            var boxes = new List<EmpirePlateBox>();
            for (int i = 0; i < 6; i++) boxes.Add(new EmpirePlateBox { Anchor = new Vector2(500f + i * 20f, 400f + (i % 2) * 6f), Building = i == 2 });
            var off = new float[boxes.Count]; var name = new bool[boxes.Count];
            EmpirePlateLayout.Resolve(boxes, 1f, off, name);
            for (int a = 0; a < boxes.Count; a++)
                for (int b = a + 1; b < boxes.Count; b++)
                {
                    Rect ra = EmpirePlateLayout.BoxRect(boxes[a].Anchor, off[a], name[a], boxes[a].Building, 1f), rb = EmpirePlateLayout.BoxRect(boxes[b].Anchor, off[b], name[b], boxes[b].Building, 1f);
                    Assert.IsFalse(ra.Overlaps(rb) && name[a] && name[b], "two full plates must not overlap");
                }
            Assert.IsTrue(name.Any(n => !n) || off.Any(o => o < 0f), "crowded plates were moved or reduced to medallions");
        }

        [Test]
        public void PlateSizes_MatchTheApprovedScale()
        {
            // rule 5: relationships, not magnitudes (the name plate was retuned from 150 to 190 px wide when the tags became plain text): a name is wider than its medallion and has a height
            Assert.Greater(EmpirePlateLayout.MedallionPx, 0f); Assert.Greater(EmpirePlateLayout.NameW, EmpirePlateLayout.MedallionPx); Assert.Greater(EmpirePlateLayout.NameH, 0f);
            Vector3 plain = EmpirePlateLayout.Extent(true, false), building = EmpirePlateLayout.Extent(true, true);
            Assert.Greater(building.z, plain.z, "the bar and timer extend the plate only while building");
        }

        [Test]
        public void Moving_ASpriteMovesItsAnchors_ByTheSameDelta()
        {
            EmpireBaseMap m = Map(); EmpireGrid g = Grid(m);
            LivingBuilding a = EmpireBaseLayout.BuildOne(m, g, "Storage", new Vector2Int(4, 4)), b = EmpireBaseLayout.BuildOne(m, g, "Storage", new Vector2Int(5, 5));
            Vector2 d = new Vector2(g.CellSize, g.CellHeight);
            Assert.AreEqual(a.Badge + d, b.Badge); Assert.AreEqual(a.WorkSpots[0] + d, b.WorkSpots[0]); Assert.AreEqual(a.TapPolygon[2] + d, b.TapPolygon[2]);
        }

        [Test]
        public void Roads_ConnectEveryBuilding()
        {
            EmpireBaseMap m = Map(); EmpireGrid g = Grid(m);
            LivingPaths p = EmpireBaseLayout.BuildPaths(m, g, m.DefaultLayout(g));
            Assert.AreEqual(3, p.Buildings.Count);
            // CR-131: routes avoid the footprints, so the roads no longer share exact junction points; the relationship is that a road ends at every building's approach point
            Assert.Greater(p.Roads.Count, 0, "the scene has roads");
            foreach (var kv in m.DefaultLayout(g))
            {
                Vector2 approach = EmpireBaseLayout.Approach(g, kv.Key, kv.Value);
                Assert.IsTrue(p.Roads.Any(r => r.Points.Length > 0 && (Vector2.Distance(r.Points[0], approach) < 2f || Vector2.Distance(r.Points[r.Points.Length - 1], approach) < 2f)),
                    kv.Key + ": a road reaches its approach point");
            }
        }

        [Test]
        public void Mask_RejectsAFootprintOutsideThePlazas_ThroughTheBuildMode()
        {
            EmpireBaseMap m = Map(); EmpireGrid g = Grid(m);
            var store = new InMemoryEmpirePlacementStore();
            foreach (var kv in m.DefaultLayout(g)) store.Seed(kv.Key, kv.Value);
            var mode = new EmpireBuildMode(g, store) { Buildable = fp => m.Buildable(g, fp) };
            mode.SetEnabled(true);
            Assert.IsTrue(mode.BeginMoving("Barracks"));
            mode.SetGhostAnchor(new Vector2Int(0, 0));
            Assert.AreEqual(PlacementCheck.NotBuildable, mode.GhostCheck);
            Assert.IsFalse(mode.Confirm());
        }

        [Test]
        public void PlateModel_PieceNamesMatchTheKit()
        {
            foreach (EmpireBuildingPlateState s in System.Enum.GetValues(typeof(EmpireBuildingPlateState)))
            {
                Assert.IsNotNull(Resources.Load<Sprite>("UI/EmpireStatesKit/ES_Medallion_" + EmpirePlateModel.Piece(s) + "_Ring_Empty"), s.ToString());
                Assert.IsNotNull(Resources.Load<Sprite>("UI/EmpireStatesKit/ES_Plate_" + EmpirePlateModel.Piece(s) + "_Empty"), s.ToString());
            }
        }
    }
}
