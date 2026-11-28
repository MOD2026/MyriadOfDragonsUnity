using System.Linq;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1639: the grey-box layout data and the building LOD simplifier (relationships, no magnitudes of art).</summary>
    public class EmpireLayout3DTests
    {
        [Test]
        public void Layout_HasTheElevenLandmarks_EachOnAnExistingTerrace_WithAUX109Pixel()
        {
            Layout3DFile f = EmpireLayout3D.Load();
            Assert.IsNotNull(f);
            string[] kinds = { "Castle", "Barracks", "Gate", "TrainingGrounds", "Storage", "Quarry", "TreeOfKnowledge", "Prison", "Academy", "Embassy", "GuildHall" };
            Assert.AreEqual(kinds.Length, f.landmarks.Length);
            foreach (string k in kinds) Assert.IsTrue(f.landmarks.Any(l => l.kind == k), k);
            foreach (Layout3DLandmark l in f.landmarks)
            {
                Assert.IsNotNull(EmpireLayout3D.TerraceOf(f, l.terrace), l.kind + " terrace");
                Assert.AreEqual(2, l.scenePx.Length, l.kind + " scenePx");
            }
        }

        [Test]
        public void EachLandmark_ProjectsBackToItsUX109Pixel_WithinAFewPixels()
        {
            Layout3DFile f = EmpireLayout3D.Load();
            foreach (Layout3DLandmark l in f.landmarks)
            {
                Layout3DTerrace t = EmpireLayout3D.TerraceOf(f, l.terrace);
                Vector2 p = EmpireLayout3D.ProjectToPixel(f.camera, EmpireLayout3D.LandmarkBase(f, l));      // CR-1683: the SUNK base (the data is solved there); at the deck height the Castle read 6.4 px off, the sink is 0.33 m
                Assert.Less(Vector2.Distance(p, new Vector2(l.scenePx[0], l.scenePx[1])), 4f, l.kind);
            }
        }

        [Test]
        public void Landmarks_SinkIntoTheirDeck_ByTwoToFourPercentOfTheirHeight()
        {
            Layout3DFile f = EmpireLayout3D.Load();
            foreach (Layout3DLandmark l in f.landmarks)
            {
                Layout3DTerrace t = EmpireLayout3D.TerraceOf(f, l.terrace);
                float sunk = (t.y - EmpireLayout3D.LandmarkBase(f, l).y) / (l.h * l.scale);
                Assert.That(sunk, Is.InRange(0.02f, 0.04f), l.kind);
            }
        }

        [Test]
        public void Camera_IsFrontFacing_NotTheHomeDiorama()
        {
            Layout3DCamera c = EmpireLayout3D.Load().camera;
            Assert.LessOrEqual(Mathf.Abs(c.yaw), 10f, "UX109 is a near front-facing oblique, the diorama yaw was -43");
            Assert.That(c.pitch, Is.InRange(25f, 55f));
        }

        [Test]
        public void KeyLandmarks_CastleTreeQuarryAcademy_LandOnTheirUX109Pixels_WithinFourPixels()
        {
            Layout3DFile f = EmpireLayout3D.Load();
            foreach (string kind in new[] { "Castle", "TreeOfKnowledge", "Quarry", "Academy" })
            {
                Layout3DLandmark l = f.landmarks.First(x => x.kind == kind);
                Vector2 p = EmpireLayout3D.ProjectToPixel(f.camera, EmpireLayout3D.LandmarkBase(f, l));
                Assert.Less(Vector2.Distance(p, new Vector2(l.scenePx[0], l.scenePx[1])), 4f, kind);
            }
        }

        [Test]
        public void LandmarkSizes_AreTheRealPrefabNormalisedSizeTimesTheFit()
        {
            Layout3DFile f = EmpireLayout3D.Load();
            foreach (Layout3DLandmark l in f.landmarks)
            {
                Assert.IsNotNull(l.norm, l.kind); Assert.AreEqual(3, l.norm.Length, l.kind); Assert.Greater(l.fit, 0f, l.kind);
                Assert.AreEqual(l.norm[0] * l.fit, l.w, l.w * 0.01f + 0.02f, l.kind + " w");
                Assert.AreEqual(l.norm[1] * l.fit, l.h, l.h * 0.01f + 0.02f, l.kind + " h");
                Assert.AreEqual(l.norm[2] * l.fit, l.d, l.d * 0.01f + 0.02f, l.kind + " d");
            }
        }

        private static Vector2 Px(Layout3DPoint p) => new Vector2(p.x, p.y);
        private static bool Inside(Vector2 p, Layout3DPoint[] poly)
        {
            bool c = false;
            for (int i = 0, n = poly.Length; i < n; i++)
            {
                Vector2 a = new Vector2(poly[i].x, poly[i].z), b = new Vector2(poly[(i + 1) % n].x, poly[(i + 1) % n].z);
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) c = !c;
            }
            return c;
        }
        private static float DistToOutline(Vector2 p, Layout3DPoint[] poly)
        {
            float best = float.MaxValue;
            for (int i = 0, n = poly.Length; i < n; i++)
            {
                Vector2 a = new Vector2(poly[i].x, poly[i].z), b = new Vector2(poly[(i + 1) % n].x, poly[(i + 1) % n].z), ab = b - a;
                float k = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude); best = Mathf.Min(best, Vector2.Distance(p, a + ab * k));
            }
            return best;
        }

        [Test]
        public void Terraces_AreNineSteppedPolygons_StrictlyLowerFromT1ToT9_WithCliffsDown()
        {
            Layout3DFile f = EmpireLayout3D.Load();
            Assert.AreEqual(9, f.terraces.Length);
            for (int k = 1; k <= 9; k++)
            {
                Layout3DTerrace t = EmpireLayout3D.TerraceOf(f, "T" + k);
                Assert.IsNotNull(t, "T" + k); Assert.GreaterOrEqual(t.polygon.Length, 8, "T" + k);
                Assert.Less(t.bottom, t.y - 3f, "T" + k + " has a cliff face of at least 3 m");
                if (k > 1) Assert.Less(t.y, EmpireLayout3D.TerraceOf(f, "T" + (k - 1)).y, "T" + k + " lower than T" + (k - 1));
            }
        }

        [Test]
        public void EveryTerraceOutlineVertex_ProjectsBackToItsUX109Pixel_WithinFourPixels()
        {
            Layout3DFile f = EmpireLayout3D.Load();
            foreach (Layout3DTerrace t in f.terraces)
            {
                Assert.AreEqual(t.polygon.Length, t.scenePolygon.Length, t.id);
                for (int i = 0; i < t.polygon.Length; i++)
                    Assert.Less(Vector2.Distance(EmpireLayout3D.ProjectToPixel(f.camera, new Vector3(t.polygon[i].x, t.y, t.polygon[i].z)), Px(t.scenePolygon[i])), 4f, t.id + " vertex " + i);
            }
        }

        [Test]
        public void EachLandmark_StandsOnTheTerraceHoldingItsUX109Pixel_OrWithinThreeMetresOfItsEdge()
        {
            Layout3DFile f = EmpireLayout3D.Load();
            foreach (Layout3DLandmark l in f.landmarks)
            {
                Layout3DTerrace t = EmpireLayout3D.TerraceOf(f, l.terrace);
                Vector2 c = new Vector2(l.x, l.z);
                Assert.IsTrue(Inside(c, t.polygon) || DistToOutline(c, t.polygon) < 3f, l.kind + " on " + l.terrace);
            }
        }

        [Test]
        public void Bridges_SpanTwoDifferentTerraces_AtTheirHeights_AndStairsJoinNeighbouringLevels()
        {
            Layout3DFile f = EmpireLayout3D.Load();
            Assert.AreEqual(3, f.bridges.Length); Assert.AreEqual(3, f.stairs.Length);
            foreach (Layout3DBridge b in f.bridges)
            {
                Assert.AreNotEqual(b.from, b.to, b.id);
                Assert.AreEqual(EmpireLayout3D.TerraceOf(f, b.from).y, b.a.y, 0.01f, b.id + " start height"); Assert.AreEqual(EmpireLayout3D.TerraceOf(f, b.to).y, b.b.y, 0.01f, b.id + " end height");
                Assert.Less(Vector2.Distance(EmpireLayout3D.ProjectToPixel(f.camera, new Vector3(b.a.x, b.a.y, b.a.z)), new Vector2(b.scenePx[0], b.scenePx[1])), 4f, b.id + " a");
                Assert.Less(Vector2.Distance(EmpireLayout3D.ProjectToPixel(f.camera, new Vector3(b.b.x, b.b.y, b.b.z)), new Vector2(b.scenePx[2], b.scenePx[3])), 4f, b.id + " b");
            }
            foreach (Layout3DStairs s in f.stairs)
            {
                Assert.AreEqual(EmpireLayout3D.TerraceOf(f, s.from).y, s.a.y, 0.01f, s.id); Assert.AreEqual(EmpireLayout3D.TerraceOf(f, s.to).y, s.b.y, 0.01f, s.id);
                Assert.Greater(s.a.y, s.b.y, s.id + " descends");
            }
        }

        [Test]
        public void Waterfalls_AreTallSlabs_FromTheirLipToTheirBasePixel()
        {
            Layout3DFile f = EmpireLayout3D.Load();
            Assert.AreEqual(7, f.falls.Length);
            foreach (Layout3DFall w in f.falls)
            {
                Assert.Greater(w.topY - w.bottomY, 3f, w.id + " is a tall slab, not a sliver"); Assert.GreaterOrEqual(w.width, 2f, w.id);
                Assert.Less(Vector2.Distance(EmpireLayout3D.ProjectToPixel(f.camera, new Vector3(w.x, w.topY, w.z)), new Vector2(w.scenePx[0], w.scenePx[1])), 4f, w.id + " lip");
                Assert.Less(Vector2.Distance(EmpireLayout3D.ProjectToPixel(f.camera, new Vector3(w.bx, w.bottomY, w.bz)), new Vector2(w.scenePx[2], w.scenePx[3])), 4f, w.id + " base");
            }
        }

        [Test]
        public void Simplifier_ReducesAGridMesh_AndKeepsItsTriangleBudget()
        {
            const int n = 60; var pos = new Vector3[(n + 1) * (n + 1)]; var uv = new Vector2[pos.Length]; var tris = new System.Collections.Generic.List<int>();
            for (int j = 0; j <= n; j++) for (int i = 0; i <= n; i++) { pos[j * (n + 1) + i] = new Vector3(i / (float)n, Mathf.Sin(i * 0.3f) * 0.02f, j / (float)n); uv[j * (n + 1) + i] = new Vector2(i / (float)n, j / (float)n); }
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { int a = j * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1; tris.AddRange(new[] { a, c, b, b, c, d }); }
            // CR-1656: the fixture, not the simplifier, was wrong. The UV cell (0.04) keeps vertices of different texture cells apart, so a grid whose UVs span the whole 0..1 square has a floor of about 25 x 25 cells = 1250 or more triangles; a target of 800 is below that floor (it returned about 1400).
            // The target here is above the floor (2000), where the search can land. A real building atlas bake aims at 8000 / 3000 triangles, which sit above this floor too, but that is NOT verified without the Editor bake.
            MeshClusterSimplifier.Result r = MeshClusterSimplifier.ToTarget(pos, null, uv, tris.ToArray(), 2000);
            Assert.Less(r.TriangleCount, tris.Count / 3);
            Assert.That(r.TriangleCount, Is.InRange(1500, 2600));
            foreach (int index in r.Triangles) Assert.Less(index, r.Positions.Length);
        }
    }
}
