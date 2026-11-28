using NUnit.Framework;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public class HomeHudShineTests
    {
        [Test]
        public void Shine_IsStaggeredAndReducedMotionSafeByTimingContract()
        {
            Assert.IsTrue(HomeHudShine.IsSweepActive(0f, 0));
            Assert.IsFalse(HomeHudShine.IsSweepActive(0f, 1));
            Assert.LessOrEqual(HomeHudShine.ActiveSweepCount(0f, 4), 3);
            Assert.LessOrEqual(HomeHudShine.ActiveSweepCount(1.05f, 4), 3);
        }
    }
}
