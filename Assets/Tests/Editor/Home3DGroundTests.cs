using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-486: the painted ground and the building pads in plain geometry. The scale is 44 m per 1920 scene px across the screen (0.0229 m per px) and 0.0229 / sin(pitch) m per px in depth. Not compiled or run here.</summary>
    public class Home3DGroundTests
    {
        [TearDown] public void Reset() { PilotCameraMath.GroundClamp = null; PilotCameraMath.ViewClamp = null; EmpireWorldPilot.FlatGround = false; }

        [Test]
        public void ThePaintedGround_IsLaidWithTheSameMappingAsTheBuildings()
        {
            Vector3[] c = EmpireWorld3DMapping.GroundCorners(0.03f);
            Assert.AreEqual(4, c.Length);
            Assert.AreEqual(EmpireWorld3DMapping.ScenePxToWorld(new Vector2(0f, 0f), 0.03f), c[0]);
            Assert.AreEqual(EmpireWorld3DMapping.ScenePxToWorld(new Vector2(1920f, 1080f), 0.03f), c[2]);
            Vector3 mid = EmpireWorld3DMapping.ScenePxToWorld(new Vector2(960f, 540f));
            Assert.AreEqual(EmpireWorld3DMapping.HomeCentre.x, mid.x, 0.001f); Assert.AreEqual(EmpireWorld3DMapping.HomeCentre.y, mid.z, 0.001f, "the middle of the picture is the Home centre");
            Assert.AreEqual(44f / 1920f, EmpireWorld3DMapping.WorldPerPx, 1e-6f);
            float across = (c[1] - c[0]).magnitude; Assert.AreEqual(44f, across, 0.01f, "the picture is 44 m wide along the screen-right axis");
        }

        [Test]
        public void TheCameraClamp_KeepsTheTargetInsideTheGround_AndIsOffByDefault()
        {
            Assert.IsFalse(PilotCameraMath.GroundClamp.HasValue);
            Vector2 far = new Vector2(500f, -500f);
            Assert.AreEqual(PilotCameraMath.PanHalfExtent, PilotCameraMath.ClampTarget(far).x, 0.0001f, "the old square without a painted ground");
            Rect r = EmpireWorld3DMapping.GroundClampRect(8f);
            Rect bigger = EmpireWorld3DMapping.GroundClampRect(0f);
            Assert.Greater(r.xMin, bigger.xMin); Assert.Less(r.xMax, bigger.xMax); Assert.Greater(r.yMin, bigger.yMin); Assert.Less(r.yMax, bigger.yMax);
            PilotCameraMath.GroundClamp = r;
            Vector2 t = PilotCameraMath.ClampTarget(far);
            Assert.IsTrue(t.x >= r.xMin && t.x <= r.xMax && t.y >= r.yMin && t.y <= r.yMax);
            Vector2 inside = r.center; Assert.AreEqual(inside, PilotCameraMath.ClampTarget(inside));
        }

        [Test]
        public void AFlatGround_PutsEveryBuildingOnTheSameLevel()
        {
            EmpireWorldPilot.FlatGround = true;
            foreach (Vector2 p in new[] { new Vector2(0f, 0f), new Vector2(14f, -9f), new Vector2(-22f, 18f) }) Assert.AreEqual(0f, EmpireWorldPilot.TerrainHeight(p.x, p.y));
        }

        [Test]
        public void TheFitWidth_GrowsWithThePad_AndNeverBelowTheFootprintItself()
        {
            Assert.Greater(EmpireWorld3DMapping.FitWidth(480f), EmpireWorld3DMapping.FitWidth(240f));
            Assert.GreaterOrEqual(EmpireWorld3DMapping.FitWidth(240f), 240f * EmpireWorld3DMapping.WorldPerPx);
        }

        [Test]
        public void TheDefaultBuildings_StandOnTheirOwnPads_WithoutTheirBoxesOverlapping()
        {
            EmpireGrid g = EmpireGrid.Parse(Resources.Load<TextAsset>("Config/empire_grid").text);
            Dictionary<string, Vector2Int> layout = EmpireWorld3DMapping.Layout(g, null);
            Assert.GreaterOrEqual(layout.Count, 3);
            var boxes = new List<KeyValuePair<string, Rect>>();
            foreach (var kv in layout)
            {
                Rect px = g.ScenePx(g.Footprint(kv.Key, kv.Value));
                boxes.Add(new KeyValuePair<string, Rect>(kv.Key, EmpireWorld3DMapping.GroundBox(px.center, px.width)));
            }
            for (int i = 0; i < boxes.Count; i++) for (int j = i + 1; j < boxes.Count; j++)
                Assert.IsFalse(boxes[i].Value.Overlaps(boxes[j].Value), boxes[i].Key + " overlaps " + boxes[j].Key);
        }

        [Test]
        public void TwoBarracks_ThreeCellsApart_DoNotOverlap_TheArtOverhangIsLessThanOnePad()
        {
            // the overhang (fit factor 1.4) is under one extra pad: two 2-cell buildings with one free cell between them never overlap in the ground box
            EmpireGrid g = EmpireGrid.Parse(Resources.Load<TextAsset>("Config/empire_grid").text);
            Rect a = g.ScenePx(g.Footprint("Barracks", new Vector2Int(2, 5))), b = g.ScenePx(g.Footprint("Barracks", new Vector2Int(5, 5)));
            Assert.IsFalse(EmpireWorld3DMapping.GroundBox(a.center, a.width).Overlaps(EmpireWorld3DMapping.GroundBox(b.center, b.width)));
        }

        [Test]
        public void TheAutoButton_IsShownWheneverTheFormationIsOpen_AlsoInTheTutorial_ButNotWithABadDeckOrAFullBoard()
        {
            Assert.IsTrue(GameBootstrap.AutoButtonVisible(true, false, false, false));
            Assert.IsTrue(GameBootstrap.AutoButtonVisible(true, true, false, false), "tutorial");
            Assert.IsTrue(GameBootstrap.AutoButtonVisible(true, true, true, false), "a tutorial match ignores the saved deck");
            Assert.IsFalse(GameBootstrap.AutoButtonVisible(true, false, true, false), "no valid deck");
            Assert.IsFalse(GameBootstrap.AutoButtonVisible(true, false, false, true), "every lane filled");
            Assert.IsFalse(GameBootstrap.AutoButtonVisible(false, false, false, false), "combat");
        }
    }
}
