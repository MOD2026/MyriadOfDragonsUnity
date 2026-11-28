using MyriadOfDragons.Combat;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>D47: battle speed x1 / x2 changes only waits and presentation durations. Asserted by relationship; AdvanceCombatTick and BattleController
    /// never read BattleSpeed, so results are identical at both speeds (nothing in the tick path takes a speed).</summary>
    public class BattleSpeedTests
    {
        [TearDown]
        public void TearDown() => BattleSpeed.Set(BattleSpeed.Normal);

        [Test]
        public void TickWait_IsHalvedAtDoubleSpeed()
        {
            Assert.AreEqual(GameBootstrap.CombatTickWaitSecondsAt(1) / 2f, GameBootstrap.CombatTickWaitSecondsAt(2), 0.0001f);
            BattleSpeed.Set(BattleSpeed.Double);
            Assert.AreEqual(GameBootstrap.CombatTickWaitSecondsAt(2), GameBootstrap.CombatTickWaitSeconds(), 0.0001f);
        }

        [Test]
        public void PresentationDurations_ScaleDown_ButReducedMotionStaysImmediate()
        {
            int normal = CombatPresentationPolicy.ResolveDurationMs(400, false);
            BattleSpeed.Set(BattleSpeed.Double);
            Assert.AreEqual(normal / 2, CombatPresentationPolicy.ResolveDurationMs(400, false));
            Assert.AreEqual(0, CombatPresentationPolicy.ResolveDurationMs(400, true), "Reduced Motion resolves immediately at every speed.");
            BattleBeatTiming hit = BattleBeatPolicy.Resolve(BattleBeat.Hit, false);
            BattleSpeed.Set(BattleSpeed.Normal);
            Assert.LessOrEqual(hit.AnimatedMs, BattleBeatPolicy.Resolve(BattleBeat.Hit, false).AnimatedMs);
            BattleSpeed.Set(BattleSpeed.Double);
            // CR-527: a plain Hit holds 450 ms by design (the others hold InformationalHoldMs); the rule under test is that the speed never scales the hold.
            int holdAtDouble = BattleBeatPolicy.Resolve(BattleBeat.Hit, true).StaticHoldMs;
            BattleSpeed.Set(BattleSpeed.Normal);
            Assert.AreEqual(holdAtDouble, BattleBeatPolicy.Resolve(BattleBeat.Hit, true).StaticHoldMs, "The reduced-motion static hold is not scaled.");
            Assert.Greater(holdAtDouble, 0);
            Assert.AreEqual(BattleBeatPolicy.InformationalHoldMs, BattleBeatPolicy.Resolve(BattleBeat.Defeat, true).StaticHoldMs);
        }

        [Test]
        public void Toggle_FlipsBetweenOneAndTwo_AndClampsOtherValues()
        {
            Assert.AreEqual(2, BattleSpeed.Toggle());
            Assert.AreEqual(1, BattleSpeed.Toggle());
            BattleSpeed.Set(7); Assert.AreEqual(2, BattleSpeed.Multiplier);
            BattleSpeed.Set(0); Assert.AreEqual(1, BattleSpeed.Multiplier);
        }
    }
}
