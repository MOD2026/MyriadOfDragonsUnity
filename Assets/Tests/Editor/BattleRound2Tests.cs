using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2364 (owner round 2): the figure idle is a small vertical breath only (no sway, no roll, no pitch), and the reinforcement hold is the 10 real seconds the countdown shows.</summary>
    public class BattleRound2Tests
    {
        [Test]
        public void TheFigureIdle_IsVerticalOnly_AndSmall()
        {
            for (float seconds = 0f; seconds < 12f; seconds += 0.31f)
            {
                BattleFigurePolicy.Idle(seconds, 0.4f, out float rise, out float roll);
                Assert.AreEqual(0f, roll, "no roll (the boat-like sway)");
                Assert.AreEqual(0f, BattleFigurePolicy.IdleSwayX(seconds, 0.4f), "no pitch");
                Assert.LessOrEqual(Mathf.Abs(rise), 2.001f, "a small breath");
            }
            BattleFigurePolicy.Idle(0.6f, 0.0f, out float first, out _); BattleFigurePolicy.Idle(0.6f, 1.1f, out float second, out _);
            Assert.AreNotEqual(first, second, "a row does not breathe in step");
        }

        [Test]
        public void TheReinforcementHold_TimesOutAtTenRealSeconds_TheNumberTheCountdownShows()
        {
            var hold = new ReinforcementHold();
            Assert.IsTrue(hold.Open(ReinforcementHold.OpenAtFirstClash, 1, false));
            Assert.AreEqual(10f, ReinforcementHold.SafetyTimeoutSeconds);
            hold.Advance(9.9f); Assert.IsTrue(hold.IsHolding, "still holding at 9.9 s");
            hold.Advance(0.2f); Assert.IsFalse(hold.IsHolding, "released by the timeout"); Assert.AreEqual(ReinforcementHold.Outcome.ReleasedByTimeout, hold.Last);
        }
    }
}
