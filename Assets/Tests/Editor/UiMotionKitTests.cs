using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class UiMotionKitTests
    {
        [Test] public void SharedTiming_UsesRequestedPressAndGlareCadence()
        {
            Assert.AreEqual(0.95f, MotionKit.PressScale, 0.001f);
            Assert.GreaterOrEqual(HomeHudShine.PeriodSeconds, 3f);
            Assert.LessOrEqual(HomeHudShine.PeriodSeconds, 5f);
            Assert.LessOrEqual(HomeHudShine.ActiveSweepCount(0f, 12), 3);
        }

        [Test] public void CountUpAndPopTimingAreDeterministic()
        {
            Assert.AreEqual(0f, MotionKit.CountUp(0f, 100f, 0f));
            Assert.AreEqual(100f, MotionKit.CountUp(0f, 100f, 1f));
            Assert.Greater(MotionKit.ChipPop(0.5f), 1f);
            Assert.AreEqual(new Vector3(1f, 0f, 0f), MotionKit.Drift(0f, 0f));
        }
    }
}
