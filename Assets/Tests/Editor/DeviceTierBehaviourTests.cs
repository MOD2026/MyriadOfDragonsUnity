using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-379: what Low and Mid actually switch off in the running systems.</summary>
    public class DeviceTierBehaviourTests
    {
        [TearDown] public void TearDown() { DeviceTiers.OverrideForTests(null); MotionPolicy.ReduceMotion = false; }

        private static FigureMotionRig NewRig()
        {
            var host = new GameObject("TierRigHost", typeof(RectTransform), typeof(Canvas));
            var img = new GameObject("Figure", typeof(RectTransform), typeof(Image)); img.transform.SetParent(host.transform, false);
            ((RectTransform)img.transform).sizeDelta = new Vector2(100f, 200f);
            return FigureMotionRig.Attach(img.GetComponent<Image>(), "tierfigure");
        }

        private static VertexHelper Quad()
        {
            var vh = new VertexHelper();
            vh.AddVert(new Vector3(-50f, -100f), Color.white, Vector2.zero); vh.AddVert(new Vector3(-50f, 100f), Color.white, Vector2.up);
            vh.AddVert(new Vector3(50f, 100f), Color.white, Vector2.one); vh.AddVert(new Vector3(50f, -100f), Color.white, Vector2.right);
            vh.AddTriangle(0, 1, 2); vh.AddTriangle(2, 3, 0);
            return vh;
        }

        [Test]
        public void OnLow_TheFigureDoesNotWarp_ButOnMidItDoes()
        {
            MotionPolicy.ReduceMotion = false;
            FigureMotionRig rig = NewRig();
            try
            {
                float peak = 1.6f - FigureMotionMath.PhaseFor("tierfigure");
                rig.SetTimeForTests(peak);
                DeviceTiers.OverrideForTests(DeviceTier.Mid);
                rig.ModifyMesh(Quad());
                Assert.IsFalse(rig.LastReduce, "Mid keeps the breathing warp");
                Assert.Greater(rig.LastMaxOffsetPx, 0.5f);
                DeviceTiers.OverrideForTests(DeviceTier.Low);
                rig.ModifyMesh(Quad());
                Assert.IsTrue(rig.LastReduce, "Low draws a static figure");
                Assert.AreEqual(0f, rig.LastMaxOffsetPx, 1e-4f, "no offset at all");
            }
            finally { Object.DestroyImmediate(rig.transform.parent.gameObject); }
        }

        [Test]
        public void TheWalkerBudgets_FollowTheTier_AndTheSceneReadsThem()
        {
            DeviceTiers.OverrideForTests(DeviceTier.Low);
            Assert.AreEqual(6, EmpireLivingSceneView.WalkersOnScreenMaxNow);
            Assert.AreEqual(DeviceTiers.WalkerPool(DeviceTier.Low), EmpireLivingSceneView.WalkerPoolNow);
            DeviceTiers.OverrideForTests(DeviceTier.Mid);
            Assert.AreEqual(12, EmpireLivingSceneView.WalkersOnScreenMaxNow);
            DeviceTiers.OverrideForTests(DeviceTier.High);
            Assert.AreEqual(EmpireLivingSceneView.HighWalkersMax, EmpireLivingSceneView.WalkersOnScreenMaxNow, "High keeps the configured count");
        }
    }
}
