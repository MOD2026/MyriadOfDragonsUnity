using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-406 phase 1: the 3D Home behind the EmpireHomeStyle.World3D flag: the pure grid-to-terrain mapping and layout rules, the tier rule (Low keeps the sprite Home), the pick boxes that replace the 2D tap areas, the level tags, and a sun-sweep capture.</summary>
    public class EmpireWorld3DHomeTests
    {
        private string _scratch; private bool _flag;

        [SetUp]
        public void SetUp()
        {
            _flag = EmpireHomeStyle.World3D;
            _scratch = Path.Combine(Path.GetTempPath(), "MoDWorld3DHome_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratch);
            SaveSystem.OverrideRootDirectoryForTests(_scratch);
            SaveSystem.ResetCurrentProfileForTests();
            DeviceTiers.OverrideForTests(DeviceTier.High);
        }

        [TearDown]
        public void TearDown()
        {
            EmpireWorldPilot.Close();
            EmpireHomeStyle.World3D = _flag;
            DeviceTiers.OverrideForTests(null);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratch != null && Directory.Exists(_scratch)) Directory.Delete(_scratch, true);
        }

        private static EmpireGrid Grid() => EmpireGrid.Parse(Resources.Load<TextAsset>("Config/empire_grid").text);

        [Test]
        public void TheFlag_IsOffByDefault_AndLowTierNeverShowsTheWorld()
        {
            Assert.IsFalse(_flag, "EmpireHomeStyle.World3D defaults to OFF");
            EmpireHomeStyle.World3D = false;
            Assert.IsFalse(EmpireHomeStyle.World3DActive(DeviceTier.High));
            EmpireHomeStyle.World3D = true;
            Assert.IsTrue(EmpireHomeStyle.World3DActive(DeviceTier.High));
            Assert.IsTrue(EmpireHomeStyle.World3DActive(DeviceTier.Mid));
            Assert.IsFalse(EmpireHomeStyle.World3DActive(DeviceTier.Low), "Low keeps today's sprite Home");
        }

        [Test]
        public void TheMapping_KeepsTheSceneOrder_LeftIsLeftOnScreen_AndLowerIsNearer()
        {
            PilotCameraMath.GroundAxes(out Vector2 right, out Vector2 forward);
            Vector3 centre = EmpireWorld3DMapping.ScenePxToWorld(new Vector2(960f, 540f)), left = EmpireWorld3DMapping.ScenePxToWorld(new Vector2(400f, 540f)), rightP = EmpireWorld3DMapping.ScenePxToWorld(new Vector2(1500f, 540f));
            Assert.Less(Vector2.Dot(new Vector2(left.x - centre.x, left.z - centre.z), right), 0f, "a point left in the scene is left on the screen");
            Assert.Greater(Vector2.Dot(new Vector2(rightP.x - centre.x, rightP.z - centre.z), right), 0f);
            Vector3 up = EmpireWorld3DMapping.ScenePxToWorld(new Vector2(960f, 200f)), down = EmpireWorld3DMapping.ScenePxToWorld(new Vector2(960f, 900f));
            Assert.Greater(Vector2.Dot(new Vector2(up.x - down.x, up.z - down.z), forward), 0f, "higher in the scene is farther from the camera");
            Assert.AreEqual(0f, Vector2.Dot(new Vector2(left.x - centre.x, left.z - centre.z), forward), 0.01f, "a horizontal scene move stays horizontal on screen");
        }

        [Test]
        public void TheMapping_StaysInsideThePanArea_ForEveryCellOfTheGrid()
        {
            EmpireGrid g = Grid();
            for (int x = 0; x < g.Cols; x++)
                for (int y = 0; y < g.Rows; y++)
                {
                    Vector3 w = EmpireWorld3DMapping.ScenePxToWorld(g.CellMin(new Vector2Int(x, y)) + new Vector2(g.CellSize, g.CellHeight) * 0.5f);
                    Assert.LessOrEqual(Mathf.Abs(w.x), PilotCameraMath.PanHalfExtent * 1.6f, "cell " + x + "," + y + " x"); Assert.LessOrEqual(Mathf.Abs(w.z), PilotCameraMath.PanHalfExtent * 1.6f, "cell " + x + "," + y + " z");
                }
        }

        private static readonly string[] AllEleven = { "Castle", "Barracks", "Storage", "TrainingGrounds", "Quarry", "Gate", "Academy", "Embassy", "TreeOfKnowledge", "Prison", "GuildHall" };

        [Test]
        public void TheLayout_StandsAllElevenBuildings_AndTheSavedPlacementsAreAuthoritative()
        {
            EmpireGrid g = Grid();
            Dictionary<string, Vector2Int> fresh = EmpireWorld3DMapping.Layout(g, null);
            CollectionAssert.AreEquivalent(AllEleven, fresh.Keys, "K-5: a new profile stands all 11 buildings of the roster");
            var saved = new Dictionary<string, Vector2Int> { { "Storage", new Vector2Int(5, 5) } };
            Dictionary<string, Vector2Int> layout = EmpireWorld3DMapping.Layout(g, saved);
            Assert.AreEqual(new Vector2Int(5, 5), layout["Storage"], "a saved placement is authoritative");
            Assert.AreEqual(fresh["Castle"], layout["Castle"], "the fixed buildings never move");
            var outside = new Dictionary<string, Vector2Int> { { "Quarry", new Vector2Int(99, 99) } };
            Assert.AreNotEqual(new Vector2Int(99, 99), EmpireWorld3DMapping.Layout(g, outside)["Quarry"], "a placement outside the grid is dropped: the building takes its default slot");
        }

        [Test]
        public void TheElevenSlots_DoNotOverlap_StayInTheGrid_AndKeepTheirCentresApart()
        {
            EmpireGrid g = Grid();
            Dictionary<string, Vector2Int> layout = EmpireWorld3DMapping.Layout(g, null);
            var kinds = new List<string>(layout.Keys);
            for (int i = 0; i < kinds.Count; i++)
            {
                Assert.IsTrue(g.InGrid(g.Footprint(kinds[i], layout[kinds[i]])), kinds[i] + " is inside the grid");
                Vector2 ci = g.FootprintCentre(kinds[i], layout[kinds[i]]);
                Assert.IsTrue(EmpireWorld3DMapping.PanSceneRect.Contains(ci), kinds[i] + " is reachable inside the pan rectangle");
                for (int j = i + 1; j < kinds.Count; j++)
                {
                    Assert.IsFalse(EmpireGrid.Overlaps(g.Footprint(kinds[i], layout[kinds[i]]), g.Footprint(kinds[j], layout[kinds[j]])), kinds[i] + " overlaps " + kinds[j]);
                    Assert.GreaterOrEqual((ci - g.FootprintCentre(kinds[j], layout[kinds[j]])).magnitude, 220f, kinds[i] + " too close to " + kinds[j]);
                }
            }
        }

        [Test]
        public void TheWorldToSceneMapping_IsTheInverse_AndThePanBoundKeepsTheTargetOnTheLand()
        {
            Vector3 w = EmpireWorld3DMapping.ScenePxToWorld(new Vector2(700f, 500f));
            Vector2 back = EmpireWorld3DMapping.WorldToScenePx(new Vector2(w.x, w.z));
            Assert.AreEqual(700f, back.x, 0.05f); Assert.AreEqual(500f, back.y, 0.05f);
            Vector3 far = EmpireWorld3DMapping.ScenePxToWorld(new Vector2(-900f, 2000f));
            Vector2 clamped = EmpireWorld3DMapping.WorldToScenePx(EmpireWorld3DMapping.ClampTargetToLand(new Vector2(far.x, far.z)));
            Assert.IsTrue(EmpireWorld3DMapping.PanSceneRect.Contains(new Vector2(Mathf.Clamp(clamped.x, EmpireWorld3DMapping.PanSceneRect.xMin + 0.1f, EmpireWorld3DMapping.PanSceneRect.xMax - 0.1f), Mathf.Clamp(clamped.y, EmpireWorld3DMapping.PanSceneRect.yMin + 0.1f, EmpireWorld3DMapping.PanSceneRect.yMax - 0.1f))));
            Assert.AreEqual(EmpireWorld3DMapping.PanSceneRect.xMin, clamped.x, 0.1f);
            Assert.AreEqual(EmpireWorld3DMapping.PanSceneRect.yMax, clamped.y, 0.1f);
        }

        [Test]
        public void TheTagSeparation_LeavesNoTwoPlatesOverlapping()
        {
            var pos = new List<Vector2> { new Vector2(500f, 500f), new Vector2(520f, 510f), new Vector2(505f, 490f), new Vector2(900f, 300f) };
            EmpireWorldPilot.SeparateTags(pos, HomeTagLook.PlateSize);
            for (int i = 0; i < pos.Count; i++) for (int j = i + 1; j < pos.Count; j++)
                Assert.IsTrue(Mathf.Abs(pos[i].x - pos[j].x) >= HomeTagLook.PlateSize.x || Mathf.Abs(pos[i].y - pos[j].y) >= HomeTagLook.PlateSize.y, "plates " + i + " and " + j + " overlap");
        }

        [Test]
        public void TheHeights_KeepThePilotsForTheThreeModels_AndGrowWithTheFootprintForTheRest()
        {
            Assert.AreEqual(EmpireWorldPilot.ModelHeights[0], EmpireWorld3DMapping.HeightOf("Castle", new Vector2Int(4, 3)));
            Assert.Greater(EmpireWorld3DMapping.HeightOf("Academy", new Vector2Int(3, 3)), EmpireWorld3DMapping.HeightOf("Storage", new Vector2Int(2, 2)));
        }

        [Test]
        public void TheHomeScene_StandsTheLayoutBuildings_WithPickBoxes_AndATapRunsTheHomeRoute()
        {
            EmpireBuildingKind? tapped = null;
            EmpireWorldPilot p = EmpireWorldPilot.OpenHome(k => tapped = k);
            Assert.IsNotNull(p); Assert.IsTrue(p.HomeMode);
            CollectionAssert.AreEquivalent(System.Enum.GetValues(typeof(EmpireBuildingKind)).Cast<EmpireBuildingKind>().ToArray(), p.HomeTags.Select(t => t.Kind).ToArray(), "K-5: the default layout of a new profile stands all 11 buildings");
            Transform freeBanners = p.transform.Find("Banners");
            Assert.IsTrue(freeBanners == null || !freeBanners.gameObject.activeSelf, "the pilot's free-standing banners are hidden in the Home");

            foreach (HomeBuildingTag tag in p.HomeTags)
            {
                Assert.IsNotNull(tag.GetComponent<BoxCollider>(), tag.KindName + " has a pick box");
                Vector3 sp = p.Cam.WorldToScreenPoint(tag.transform.position);
                Assert.IsTrue(p.TryPickBuilding(new Vector2(sp.x, sp.y), out EmpireBuildingKind kind), tag.KindName + ": a ray through its box picks it (pos " + tag.transform.position + ", box " + tag.GetComponent<BoxCollider>().bounds + ", screen " + sp + ", cam " + p.Cam.transform.position + ")");
                // a wider hero model can stand in front of another along the camera line: then the ray rightly picks the NEARER box (the relationship is "the first box the ray meets")
                if (kind != tag.Kind)
                {
                    Ray ray = p.Cam.ScreenPointToRay(new Vector2(sp.x, sp.y));
                    Assert.IsTrue(tag.GetComponent<BoxCollider>().Raycast(ray, out RaycastHit own, 500f), tag.KindName + ": its own box is on the ray");
                    Assert.IsTrue(Physics.Raycast(ray, out RaycastHit first, 500f)); Assert.LessOrEqual(first.distance, own.distance + 0.01f, tag.KindName + ": only a box met earlier on the ray may take the pick");
                }
                tapped = null;
                Assert.IsTrue(p.TapAt(new Vector2(sp.x, sp.y)));
                Assert.AreEqual(kind, tapped, "the tap runs the Home's own building route for the picked building");
            }
            Assert.IsFalse(p.TapAt(new Vector2(2f, 2f)), "a tap on bare ground picks nothing");
        }

        [Test]
        public void TheLevelTags_StandOnTheExistingBuildingPlate_WithTheLevelMedallion()
        {
            EmpireWorldPilot p = EmpireWorldPilot.OpenHome(null);
            Assert.IsNotNull(p.Hud, "the tag canvas exists");
            var labels = p.Hud.GetComponentsInChildren<UnityEngine.UI.Text>(true).Where(t => t.name.StartsWith("Tag_")).ToArray();
            Assert.AreEqual(p.HomeTags.Count, labels.Length);
            foreach (var l in labels) { StringAssert.Contains("Lv ", l.text); StringAssert.Contains("\n", l.text, "the name, then the level"); }
            // CR-455: every tag has the plate (the building-plate art) behind its number, and the level medallion on it
            Assert.AreEqual(labels.Length, p.Hud.GetComponentsInChildren<UnityEngine.UI.Image>(true).Count(i => i.name.StartsWith("Plate_") && i.sprite != null), "each tag has its own Plate_<Kind> (the plates are named per building since CR-482, so the old exact name \"Plate\" matched none)");
            Assert.AreEqual(System.Enum.GetValues(typeof(EmpireBuildingKind)).Length, labels.Length, "K-5: one tag per building, all 11");
        }

        [Test]
        public void CaptureHome3D_SunSweep()
        {
            EmpireWorldPilot p = EmpireWorldPilot.OpenHome(null);
            p.DriftDay = true;      // the capture sweeps the sun; the live Home holds a steady early-dusk look
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "mock_pilot_empire_3d_work");
            foreach (float t in new[] { 0f, 30f, 60f, 90f, 120f, 150f })
            {
                p.SetTimeForTests(t);
                Assert.IsTrue(p.RenderPng(Path.Combine(dir, "home3d_sweep_" + (int)t + ".png")));
            }
        }
    }
}
