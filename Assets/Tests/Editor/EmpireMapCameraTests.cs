using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-141: written, NOT run. Pan clamp, zoom limits, tap versus drag, inertia, double tap, and the 2x ground name; relationships only.</summary>
    public class EmpireMapCameraTests
    {
        private static readonly Vector2 View = new Vector2(1920f, 1080f), Scene = new Vector2(1920f, 1080f);

        [Test]
        public void TheDefaultZoom_IsInsideTheLimits_AndTheBaseIsLargerThanTheScreenThere()
        {
            Assert.GreaterOrEqual(EmpireMapCamera.DefaultZoom, EmpireMapCamera.MinZoom);
            Assert.LessOrEqual(EmpireMapCamera.DefaultZoom, EmpireMapCamera.MaxZoom);
            Assert.Greater(Scene.x * EmpireMapCamera.DefaultZoom, View.x);
        }

        [Test]
        public void ZoomIsClamped_BetweenOneAndTwo()
        {
            Assert.AreEqual(EmpireMapCamera.MinZoom, EmpireMapCamera.ClampZoom(0.2f));
            Assert.AreEqual(EmpireMapCamera.MaxZoom, EmpireMapCamera.ClampZoom(9f));
            Assert.AreEqual(1.35f, EmpireMapCamera.ClampZoom(1.35f), 1e-5f);
        }

        [Test]
        public void ThePanClamp_NeverLeavesABlankEdge_AtAnyZoom()
        {
            foreach (float z in new[] { 1f, 1.35f, 1.7f, 2f })
                foreach (Vector2 p in new[] { new Vector2(5000f, 5000f), new Vector2(-5000f, -5000f), new Vector2(5000f, -5000f), Vector2.zero })
                {
                    Vector2 c = EmpireMapCamera.ClampPan(p, z, View, Scene);
                    Assert.LessOrEqual(Mathf.Abs(c.x), (Scene.x * z - View.x) * 0.5f + 1e-3f, "x at " + z);
                    Assert.LessOrEqual(Mathf.Abs(c.y), (Scene.y * z - View.y) * 0.5f + 1e-3f, "y at " + z);
                }
            Assert.AreEqual(Vector2.zero, EmpireMapCamera.ClampPan(new Vector2(300f, 300f), 1f, View, Scene), "at zoom 1 the scene exactly fits: no pan at all");
        }

        [Test]
        public void ThePanClamp_IsIndependentOfTheGroundResolution_BecauseItUsesTheSceneFrame()
        {
            // a 3840x2160 ground is drawn into the same 1920x1080 scene frame: the clamp takes the frame, not the texture
            Assert.AreEqual(EmpireMapCamera.ClampPan(new Vector2(900f, 900f), 1.35f, View, Scene), EmpireMapCamera.ClampPan(new Vector2(900f, 900f), 1.35f, View, new Vector2(1920f, 1080f)));
            Assert.AreEqual(0.5f, EmpireBaseMap.GroundScale(3840f), 1e-5f);
            Assert.AreEqual(1f, EmpireBaseMap.GroundScale(1920f), 1e-5f);
            var map = new EmpireBaseMap();
            Assert.AreEqual(EmpireBaseMap.Ground3D2xRes, map.ResolveGroundRes(p => true), "the 2x ground wins when present");
            Assert.AreEqual(EmpireBaseMap.Ground3DRes, map.ResolveGroundRes(p => p == EmpireBaseMap.Ground3DRes));
            Assert.AreEqual(map.BaseRes, map.ResolveGroundRes(p => false), "else the old base");
        }

        [Test]
        public void ZoomingAboutAPoint_KeepsThatContentPointUnderTheFinger()
        {
            Vector2 pos = new Vector2(40f, -25f), pt = new Vector2(300f, 120f);
            Vector2 content = (pt - pos) / 1.35f;
            Vector2 after = EmpireMapCamera.ZoomAbout(pos, 1.35f, 1.8f, pt);
            Assert.AreEqual(pt.x, after.x + content.x * 1.8f, 1e-3f); Assert.AreEqual(pt.y, after.y + content.y * 1.8f, 1e-3f);
        }

        [Test]
        public void ADragBeyondTheThreshold_IsNeverATap_AndABitOfJitterIs()
        {
            float th = EmpireMapCamera.DragThreshold(160f);
            Assert.IsFalse(EmpireMapCamera.IsDrag(Vector2.zero, new Vector2(th * 0.5f, 0f), th));
            Assert.IsTrue(EmpireMapCamera.IsDrag(Vector2.zero, new Vector2(th * 1.5f, 0f), th));
            Assert.GreaterOrEqual(EmpireMapCamera.DragThreshold(0f), 12f);
            Assert.GreaterOrEqual(EmpireMapCamera.DragThreshold(600f), EmpireMapCamera.DragThreshold(160f), "denser screens tolerate more jitter");
            Assert.LessOrEqual(EmpireMapCamera.DragThreshold(9999f), 36f);
        }

        [Test]
        public void Inertia_SlowsToAStop_StaysInsideTheClamp_AndStopsAtAnEdge()
        {
            Vector2 pos = Vector2.zero, vel = new Vector2(1500f, 0f);
            float z = 1.35f; float maxX = (Scene.x * z - View.x) * 0.5f;
            float prev = vel.magnitude;
            for (int i = 0; i < 600 && vel != Vector2.zero; i++)
            {
                EmpireMapCamera.StepInertia(ref pos, ref vel, 1f / 60f, z, View, Scene);
                Assert.LessOrEqual(vel.magnitude, prev + 1e-3f); prev = vel.magnitude;
                Assert.LessOrEqual(Mathf.Abs(pos.x), maxX + 1e-3f);
            }
            Assert.AreEqual(Vector2.zero, vel, "it comes to rest");
            Assert.AreEqual(maxX, pos.x, 1e-2f, "a hard throw runs into the edge and stops there");
        }

        [Test]
        public void ADoubleTap_NeedsTheSameBuildingInsideTheWindow()
        {
            Assert.IsTrue(EmpireMapCamera.IsDoubleTap(1f, "Castle", 1.2f, "Castle"));
            Assert.IsFalse(EmpireMapCamera.IsDoubleTap(1f, "Castle", 1f + EmpireMapCamera.DoubleTapSeconds + 0.1f, "Castle"));
            Assert.IsFalse(EmpireMapCamera.IsDoubleTap(1f, "Castle", 1.2f, "Gate"));
            Assert.IsFalse(EmpireMapCamera.IsDoubleTap(1f, null, 1.2f, null));
        }
    }
}
