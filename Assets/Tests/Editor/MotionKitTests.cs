using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

public class MotionKitTests
{
    [Test] public void Breath_StaysWithinSpec()
    {
        for (float t = 0; t < 7f; t += 0.1f)
        {
            Assert.LessOrEqual(MotionKit.BreathScaleAt(t), 1.0121f);
            Assert.GreaterOrEqual(MotionKit.BreathScaleAt(t), 0.9999f);
            Assert.LessOrEqual(MotionKit.BreathBobAt(t), 3.001f);
        }
    }

    [Test] public void Wobble_FeetStayHeadMoves() { Assert.AreEqual(0f, MotionKit.WobbleWeight(0f)); Assert.Greater(MotionKit.WobbleWeight(1f), MotionKit.WobbleWeight(0.5f)); }
    [Test] public void CountUp_EndsAtTarget() { Assert.AreEqual(500f, MotionKit.CountUp(100f, 500f, 1f)); Assert.AreEqual(100f, MotionKit.CountUp(100f, 500f, 0f)); }
    [Test] public void Press_ReachesSpecScale() { Assert.AreEqual(MotionKit.PressScale, MotionKit.PressScaleAt(1f), 1e-4f); Assert.AreEqual(1f, MotionKit.PressScaleAt(0f)); }
    [Test] public void Drift_ClampedToOnePercent() { Assert.LessOrEqual(MotionKit.Drift(3f, 0.5f).x, 1.0101f); }
    [Test] public void Sway_PoleFixed() { Assert.AreEqual(0f, MotionKit.SwayOffset(1.7f, 0f)); }

    [Test] public void Particles_InBoxAndDeterministic()
    {
        foreach (MotionKit.Ambient k in new[] { MotionKit.Ambient.Embers, MotionKit.Ambient.Dust, MotionKit.Ambient.Fireflies, MotionKit.Ambient.Shafts })
            for (int i = 0; i < 50; i++)
            {
                MotionKit.Particle(k, i, 12.3f, out Vector2 p, out float a, out float s);
                MotionKit.Particle(k, i, 12.3f, out Vector2 p2, out float a2, out float s2);
                Assert.That(p.x, Is.InRange(0f, 1f)); Assert.That(p.y, Is.InRange(0f, 1f)); Assert.That(a, Is.InRange(0f, 1f));
                Assert.AreEqual(p, p2); Assert.AreEqual(a, a2);
            }
    }
}
