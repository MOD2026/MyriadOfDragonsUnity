using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-379: the device tier table and what each tier turns down.</summary>
    public class DeviceTierTests
    {
        [TearDown] public void TearDown() { DeviceTiers.OverrideForTests(null); MotionPolicy.ReduceMotion = false; }

        // (system memory MB, cores, graphics MB) -> tier: example devices
        [TestCase(2048, 4, 512, DeviceTier.Low, TestName = "2 GB / 4 cores: Low")]
        [TestCase(3072, 8, 1024, DeviceTier.Low, TestName = "3 GB / 8 cores: Low (memory)")]
        [TestCase(3800, 6, 1024, DeviceTier.Mid, TestName = "4 GB / 6 cores: Mid")]
        [TestCase(3800, 4, 1024, DeviceTier.Low, TestName = "4 GB / 4 cores: Low (cores)")]
        [TestCase(5800, 8, 2048, DeviceTier.Mid, TestName = "6 GB / 8 cores: Mid")]
        [TestCase(7600, 8, 2048, DeviceTier.High, TestName = "8 GB / 8 cores: High")]
        [TestCase(7600, 6, 2048, DeviceTier.Mid, TestName = "8 GB / 6 cores: Mid")]
        [TestCase(11800, 8, 4096, DeviceTier.High, TestName = "12 GB / 8 cores: High")]
        [TestCase(8000, 8, 256, DeviceTier.Low, TestName = "tiny graphics budget: Low")]
        [TestCase(0, 0, 0, DeviceTier.Mid, TestName = "nothing known: Mid")]
        [TestCase(16000, 12, 0, DeviceTier.High, TestName = "unknown graphics is not held against a strong device")]
        public void TheTierTable(int memoryMb, int cores, int graphicsMb, DeviceTier expected)
        {
            Assert.AreEqual(expected, DeviceTiers.Select(memoryMb, cores, graphicsMb));
        }

        [Test]
        public void EachTier_OnlyEverReducesTheDecoration()
        {
            Assert.AreEqual(12, DeviceTiers.WalkersOnScreenMax(DeviceTier.Mid));
            Assert.AreEqual(6, DeviceTiers.WalkersOnScreenMax(DeviceTier.Low));
            Assert.Greater(DeviceTiers.WalkersOnScreenMax(DeviceTier.High), DeviceTiers.WalkersOnScreenMax(DeviceTier.Mid));
            Assert.Greater(DeviceTiers.WalkerPool(DeviceTier.High), DeviceTiers.WalkerPool(DeviceTier.Mid));
            Assert.GreaterOrEqual(DeviceTiers.WalkerPool(DeviceTier.Mid), DeviceTiers.WalkerPool(DeviceTier.Low));
            Assert.IsTrue(DeviceTiers.MeshWarp(DeviceTier.High)); Assert.IsTrue(DeviceTiers.MeshWarp(DeviceTier.Mid)); Assert.IsFalse(DeviceTiers.MeshWarp(DeviceTier.Low));
            Assert.IsTrue(DeviceTiers.MarchEscort(DeviceTier.Mid)); Assert.IsFalse(DeviceTiers.MarchEscort(DeviceTier.Low));
            Assert.AreEqual(1f, DeviceTiers.ParticleScale(DeviceTier.High));
            Assert.Less(DeviceTiers.ParticleScale(DeviceTier.Mid), 1f); Assert.Less(DeviceTiers.ParticleScale(DeviceTier.Low), DeviceTiers.ParticleScale(DeviceTier.Mid));
            Assert.AreEqual(30f, DeviceTiers.FxFps(30f, DeviceTier.High)); Assert.AreEqual(30f, DeviceTiers.FxFps(30f, DeviceTier.Mid)); Assert.AreEqual(15f, DeviceTiers.FxFps(30f, DeviceTier.Low), "halved on Low");
        }
    }
}
