using MyriadOfDragons.WorldMap;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-680 (P680): the procedural walk curves stay inside their stated envelopes (relationships, not magnitudes of a tuning).</summary>
    public class MapUnitCurvesTests
    {
        [Test]
        public void Bob_IsAHopWithinTheEnvelope_AndZeroWhenStopped()
        {
            for (float t = 0f; t < 3f; t += 0.01f)
            {
                float b = MapUnitCurves.Bob(t, 1f, 1f);
                Assert.GreaterOrEqual(b, 0f); Assert.LessOrEqual(b, MapUnitCurves.BobPxAt1x + 0.001f);
                Assert.AreEqual(0f, MapUnitCurves.Bob(t, 0f, 1f), 0.0001f);
            }
        }

        [Test]
        public void Bob_HasTwoStepsASecond()
        {
            int peaks = 0; float prev = 0f, prev2 = 0f;
            for (float t = 0f; t < 1.0001f; t += 0.002f)
            {
                float b = MapUnitCurves.Bob(t, 1f, 1f);
                if (prev > prev2 && prev > b && prev > MapUnitCurves.BobPxAt1x * 0.9f) peaks++;
                prev2 = prev; prev = b;
            }
            Assert.AreEqual((int)MapUnitCurves.StepsPerSecond, peaks);
        }

        [Test]
        public void Tilt_NeverExceedsFourDegrees_AndLeansIntoTheHeading()
        {
            for (float t = 0f; t < 4f; t += 0.01f)
                foreach (float h in new[] { -1f, 0f, 1f, 5f, -5f }) Assert.LessOrEqual(Mathf.Abs(MapUnitCurves.Tilt(t, h, 1f)), MapUnitCurves.MaxTiltDeg + 0.0001f);
            float sumRight = 0f, sumLeft = 0f;
            for (float t = 0f; t < 2f; t += 0.01f) { sumRight += MapUnitCurves.Tilt(t, 1f, 1f); sumLeft += MapUnitCurves.Tilt(t, -1f, 1f); }
            Assert.Greater(sumRight, 0f); Assert.Less(sumLeft, 0f);
        }

        [Test]
        public void Squash_IsWithinThreePercent_AndKeepsTheVolume()
        {
            for (float t = 0f; t < 2f; t += 0.01f)
            {
                Vector2 s = MapUnitCurves.Squash(t, 1f);
                Assert.LessOrEqual(Mathf.Abs(s.y - 1f), MapUnitCurves.SquashAmount + 0.0001f);
                Assert.AreEqual(2f, s.x + s.y, 0.0001f);
            }
        }

        [Test]
        public void Breathe_StaysBetweenOneAndOnePointZeroTwo()
        {
            for (float t = 0f; t < 6f; t += 0.01f) { float b = MapUnitCurves.Breathe(t); Assert.GreaterOrEqual(b, 1f - 0.0001f); Assert.LessOrEqual(b, 1.02f + 0.0001f); }
        }

        [Test]
        public void EscortFps_FollowsTheMarchSpeed_WithinFourToSixteen()
        {
            Assert.AreEqual(4f, MapUnitCurves.EscortFps(0f, 8), 0.0001f);
            Assert.AreEqual(16f, MapUnitCurves.EscortFps(10000f, 8), 0.0001f);
            Assert.Greater(MapUnitCurves.EscortFps(30f, 8), MapUnitCurves.EscortFps(8f, 8));
        }

        [Test]
        public void EscortFrame_StaysInRange_AndSoldiersAreOutOfStep()
        {
            for (float t = 0f; t < 5f; t += 0.07f) for (int k = 0; k < 5; k++) { int f = MapUnitCurves.EscortFrame(t, 9f, k, 8); Assert.GreaterOrEqual(f, 0); Assert.Less(f, 8); }
            Assert.AreNotEqual(MapUnitCurves.EscortFrame(1f, 8f, 1, 8), MapUnitCurves.EscortFrame(1f, 8f, 2, 8));
        }

        [Test]
        public void RouteDotAlpha_IsBrightAheadAndFadesBehindTheUnit()
        {
            Assert.AreEqual(0.6f, MapUnitCurves.RouteDotAlpha(0.9f, 0.5f), 0.0001f);
            Assert.Greater(MapUnitCurves.RouteDotAlpha(0.45f, 0.5f), MapUnitCurves.RouteDotAlpha(0.2f, 0.5f));
            Assert.AreEqual(0f, MapUnitCurves.RouteDotAlpha(0.0f, 0.8f), 0.0001f);
        }

        [Test]
        public void Dust_OnlyWhenMovingUnderFullMotionAndNotOnTheLowTier()
        {
            Assert.IsTrue(MapUnitCurves.DustAllowed(true, true, false));
            Assert.IsFalse(MapUnitCurves.DustAllowed(false, true, false));
            Assert.IsFalse(MapUnitCurves.DustAllowed(true, false, false));      // Reduced Motion
            Assert.IsFalse(MapUnitCurves.DustAllowed(true, true, true));      // Low tier
            Assert.AreEqual(6, MapUnitCurves.DustPoolSize);
        }
    }
}
