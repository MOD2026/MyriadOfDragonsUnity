using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-481: the battle frame sampler's numbers (plain functions) and that it only runs in a development build. Not compiled or run here.</summary>
    public class BattleFrameSamplerTests
    {
        [Test]
        public void TheOnePercentLow_IsTheMeanOfTheSlowestPercent_AndNeverBelowTheAverage()
        {
            var ms = new List<float>(); for (int i = 0; i < 200; i++) ms.Add(10f); ms[7] = 40f; ms[150] = 50f;
            float low = BattleFrameSampler.OnePercentLowMs(ms);
            Assert.AreEqual(45f, low, 0.001f, "the slowest 2 of 200 frames");
            Assert.GreaterOrEqual(low, FrameStats.Compute(ms).AverageMs);
            Assert.AreEqual(0f, BattleFrameSampler.OnePercentLowMs(new List<float>()));
            Assert.AreEqual(10f, BattleFrameSampler.OnePercentLowMs(new List<float> { 10f }));
        }

        [Test]
        public void ARun_IsFiledUnderTheNearestOfSixTwelveEighteen()
        {
            Assert.AreEqual(0, BattleFrameSampler.BucketOf(1)); Assert.AreEqual(6, BattleFrameSampler.BucketOf(5)); Assert.AreEqual(12, BattleFrameSampler.BucketOf(13)); Assert.AreEqual(18, BattleFrameSampler.BucketOf(18));
            Assert.AreEqual(18, BattleFrameSampler.BucketOf(40));
        }

        [Test]
        public void TheSampler_RunsInDevelopmentBuildsOnly()
        {
            Assert.IsTrue(BattleFrameSampler.ShouldRun(true)); Assert.IsFalse(BattleFrameSampler.ShouldRun(false));
        }
    }
}
