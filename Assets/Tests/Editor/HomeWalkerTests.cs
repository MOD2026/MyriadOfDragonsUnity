using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-487: the 2D walker simulation on the 3D Home ground. Plain logic; not compiled or run here.</summary>
    public class HomeWalkerTests
    {
        private static EmpireAmbientData Cfg() => EmpireAmbientData.Parse(Resources.Load<TextAsset>("Config/empire_ambient").text);

        private static void Setup(out EmpireGrid g, out Dictionary<string, Vector2Int> layout, out LivingPaths paths)
        {
            g = EmpireGrid.Parse(Resources.Load<TextAsset>("Config/empire_grid").text);
            layout = EmpireWorld3DMapping.Layout(g, null);
            EmpireBaseMap map = EmpireBaseMap.Parse(Resources.Load<TextAsset>("Config/empire_base_map").text);
            map.ApplyFootprints(g);
            map.Register3D(path => { Texture2D tex = Resources.Load<Texture2D>(path); return tex != null ? new Vector2(tex.width, tex.height) : (Vector2?)null; });
            paths = EmpireBaseLayout.BuildPaths(map, g, layout);
        }

        [Test]
        public void TheCount_FollowsTheTier_TenToFourteenOnHigh_FewerOnMid_NoneOnLow()
        {
            EmpireAmbientData cfg = Cfg();
            int high = HomeWalkerRules.CountFor(cfg, DeviceTier.High), mid = HomeWalkerRules.CountFor(cfg, DeviceTier.Mid), low = HomeWalkerRules.CountFor(cfg, DeviceTier.Low);
            Assert.GreaterOrEqual(high, 10); Assert.LessOrEqual(high, 14);
            Assert.Greater(mid, 0); Assert.LessOrEqual(mid, high); Assert.AreEqual(0, low);
            Assert.AreEqual(0, HomeWalkerRules.CountFor(null, DeviceTier.High));
        }

        [Test]
        public void TheWalkers_StayOnTheGround_NeverInsideABuildingFootprint_AndMoveAlongTheRoads()
        {
            Setup(out EmpireGrid g, out Dictionary<string, Vector2Int> layout, out LivingPaths paths);
            Assert.Greater(paths.Roads.Count, 0, "the default layout has roads");
            var sim = new EmpireWalkerSim(paths, 4711); sim.Spawn(HomeWalkerRules.CountFor(Cfg(), DeviceTier.High), paths);
            Assert.AreEqual(HomeWalkerRules.CountFor(Cfg(), DeviceTier.High), sim.Walkers.Length);
            var feet = new List<Rect>();
            foreach (var kv in layout) { Rect r = g.ScenePx(g.Footprint(kv.Key, kv.Value)); feet.Add(new Rect(r.x + 4f, r.y + 4f, Mathf.Max(0.01f, r.width - 8f), Mathf.Max(0.01f, r.height - 8f))); }
            Rect ground = EmpireWorld3DMapping.GroundClampRect(0f);
            var start = new Vector2[sim.Walkers.Length]; for (int i = 0; i < start.Length; i++) start[i] = sim.Walkers[i].Pos;
            float travelled = 0f;
            for (int step = 0; step < 1200; step++)
            {
                sim.Update(0.1f);
                for (int i = 0; i < sim.Walkers.Length; i++)
                {
                    Vector2 p = sim.Walkers[i].Pos;
                    Assert.IsTrue(p.x >= 0f && p.x <= 1920f && p.y >= 0f && p.y <= 1080f, "walker " + i + " is on the picture at step " + step + ": " + p);
                    Vector3 w = HomeWalkerRules.ToWorld(p);
                    Assert.IsTrue(w.x >= ground.xMin && w.x <= ground.xMax && w.z >= ground.yMin && w.z <= ground.yMax, "walker " + i + " is on the world ground");
                    foreach (Rect f in feet) Assert.IsFalse(f.Contains(p), "walker " + i + " inside a building footprint at step " + step + ": " + p);
                    if (step == 1199) travelled += (p - start[i]).magnitude;
                }
            }
            Assert.Greater(travelled, 0f, "they move");
        }

        [Test]
        public void ASceneStep_AndAWorldStep_AgreeOnTheMapping()
        {
            Vector3 a = HomeWalkerRules.ToWorld(new Vector2(960f, 540f));
            Assert.AreEqual(EmpireWorld3DMapping.HomeCentre.x, a.x, 0.001f); Assert.AreEqual(EmpireWorld3DMapping.HomeCentre.y, a.z, 0.001f); Assert.AreEqual(HomeWalkerRules.GroundLift, a.y, 0.0001f);
            Vector3 b = HomeWalkerRules.ToWorld(new Vector2(960f + 100f, 540f));
            Assert.AreEqual(100f * EmpireWorld3DMapping.WorldPerPx, (b - a).magnitude, 0.001f);
        }

        [Test]
        public void TheSpriteRow_MirrorsAOneRowSheet_AndPicksTheHeadingRowOnAFourRowSheet()
        {
            Assert.AreEqual(0, HomeWalkerRules.RowFor(Vector2.left, 1, out bool flipLeft)); Assert.IsTrue(flipLeft);
            HomeWalkerRules.RowFor(Vector2.right, 1, out bool flipRight); Assert.IsFalse(flipRight);
            int row = HomeWalkerRules.RowFor(new Vector2(1f, -1f), 4, out bool flip4); Assert.AreEqual(EmpireWalkerSim.DirectionRow(new Vector2(1f, -1f)), row); Assert.IsFalse(flip4);
        }

        [Test]
        public void TheFrame_WrapsWhileWalking_IsZeroWhenStill_AndTheBobStopsWhenWorkingOrStill()
        {
            for (float t = 0f; t < 5f; t += 0.07f) { int f = HomeWalkerRules.FrameOf(t, 12f, 8, false); Assert.GreaterOrEqual(f, 0); Assert.Less(f, 8); }
            Assert.AreEqual(0, HomeWalkerRules.FrameOf(3.3f, 12f, 8, true), "Reduced Motion: frame 0");
            Assert.Greater(HomeWalkerRules.BobMetres(0.1f, 12f, true, false, 0.5f), 0f);
            Assert.AreEqual(0f, HomeWalkerRules.BobMetres(0.1f, 12f, false, false, 0.5f), "no bob at work");
            Assert.AreEqual(0f, HomeWalkerRules.BobMetres(0.1f, 12f, true, true, 0.5f), "no bob when still");
            Assert.Greater(HomeWalkerRules.QuadHeight(0.5f), 0.5f);
        }

        [Test]
        public void TheWalkerHeight_IsConfigured_AndSmallAgainstTheBuildings()
        {
            float h = Cfg().NpcWorldHeight;
            Assert.Greater(h, 0f); Assert.Less(h, 2f);
            Assert.Less(h, EmpireWorldPilot.ModelHeights[2] * 0.25f, "a walker is tiny next to the smallest model building");
        }
    }
}
