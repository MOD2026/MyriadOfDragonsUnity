using MyriadOfDragons.UI;
using NUnit.Framework;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class WH415PurePresentationTests
    {
        [Test]
        public void LocaleFit_PreservesWidthOrderAndFloorAndOverflowAgreement()
        {
            float shortWidth = LocaleFit.EstimateWidth("ABC", 22);
            float longWidth = LocaleFit.EstimateWidth("ABCDE", 22);
            Assert.Greater(longWidth, shortWidth);
            Assert.GreaterOrEqual(LocaleFit.FitFontSize("A very long label", 26, 1f), LocaleFit.FloorSize);
            const float box = 60f;
            bool expected = LocaleFit.EstimateWidth("LONG LABEL", 18) > box;
            Assert.AreEqual(expected, LocaleFit.Overflows("LONG LABEL", 18, box));
        }

        [Test]
        public void ColorSafety_ClampsChannelsAndKeepsGreyAndDistanceSymmetric()
        {
            Color grey = new Color(.5f, .5f, .5f, 1f);
            for (int type = 0; type < ColorSafety.Types.Length; type++)
            {
                Vector3 simulated = ColorSafety.Simulate(grey, type);
                Assert.That(simulated.x, Is.InRange(0f, 1f));
                Assert.That(simulated.y, Is.InRange(0f, 1f));
                Assert.That(simulated.z, Is.InRange(0f, 1f));
                Assert.That(simulated.x, Is.EqualTo(simulated.y).Within(.001f));
                Assert.That(simulated.y, Is.EqualTo(simulated.z).Within(.001f));
                Assert.That(ColorSafety.Distance(Color.red, Color.blue, type), Is.EqualTo(ColorSafety.Distance(Color.blue, Color.red, type)).Within(.0001f));
            }
        }

        [Test]
        public void TouchTarget_EffectiveSizeUsesNegativePaddingAsExpansion()
        {
            GameObject go = new GameObject("TouchTargetTest", typeof(RectTransform), typeof(Image), typeof(Button));
            try
            {
                Button button = go.GetComponent<Button>();
                Image image = go.GetComponent<Image>();
                button.targetGraphic = image;
                image.raycastPadding = new Vector4(-10f, -8f, -10f, -8f);
                Vector2 size = TouchTarget.EffectiveSize(button, new Rect(0f, 0f, 40f, 40f));
                Assert.Greater(size.x, 40f);
                Assert.Greater(size.y, 40f);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void BattleVfxPool_ReleaseThenTakeReusesAndClearEmpties()
        {
            GameObject parent = new GameObject("PoolParent");
            try
            {
                BattleVfxPool.Clear();
                GameObject first = BattleVfxPool.Take("Hit", parent.transform);
                Assert.IsTrue(BattleVfxPool.ReleaseOrDestroy(first));
                GameObject reused = BattleVfxPool.Take("Hit", parent.transform);
                Assert.AreSame(first, reused);
                Assert.IsTrue(BattleVfxPool.ReleaseOrDestroy(reused));
                Assert.IsFalse(BattleVfxPool.ReleaseOrDestroy(reused), "a double release must not enqueue the same object twice");
                GameObject afterDoubleRelease = BattleVfxPool.Take("Hit", parent.transform);
                GameObject second = BattleVfxPool.Take("Hit", parent.transform);
                Assert.AreNotSame(afterDoubleRelease, second);
                BattleVfxPool.Clear();
                GameObject afterClear = BattleVfxPool.Take("Hit", parent.transform);
                Assert.AreNotSame(afterDoubleRelease, afterClear);
            }
            finally { BattleVfxPool.Clear(); Object.DestroyImmediate(parent); }
        }

        [Test]
        public void BattleGcAllocationAudit_EndClashTwiceCountsOneClash()
        {
            BattleGcAllocationAudit audit = new BattleGcAllocationAudit();
            audit.BeginClash();
            audit.EndClash();
            audit.EndClash();
            FieldInfo clashes = typeof(BattleGcAllocationAudit).GetField("_clashes", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(clashes);
            Assert.AreEqual(1, clashes.GetValue(audit));
            audit.FinishBattle();
            Assert.IsFalse(audit.Active);
            Assert.GreaterOrEqual(BattleGcAllocationAudit.LastBattleBytes, 0L);
        }

        [Test]
        public void DeviceTiers_LowerTierNeverAppearsWithMoreRam()
        {
            DeviceTier low = DeviceTiers.Select(4096, 8, 1024, 1920, 1080);
            DeviceTier mid = DeviceTiers.Select(6144, 8, 1024, 1920, 1080);
            DeviceTier high = DeviceTiers.Select(8192, 8, 1024, 1920, 1080);
            Assert.AreEqual(DeviceTier.Low, low);
            Assert.That((int)mid, Is.GreaterThanOrEqualTo((int)low));
            Assert.That((int)high, Is.GreaterThanOrEqualTo((int)mid));
            Assert.AreEqual(DeviceTier.Low, DeviceTiers.Select(8192, 8, 1024, 1920, 720));
        }

        [Test]
        public void BattleFigureRoleConfig_VariantIndex_IsDeterministicAndBounded()
        {
            for (int clash = 0; clash < 12; clash++)
            {
                int a = BattleFigureRoleConfig.VariantIndex("warrior", clash, 5);
                int b = BattleFigureRoleConfig.VariantIndex("warrior", clash, 5);
                Assert.AreEqual(a, b);
                Assert.That(a, Is.InRange(0, 4));
            }
            Assert.AreEqual(-1, BattleFigureRoleConfig.VariantIndex("warrior", 0, 0));
        }
    }
}
