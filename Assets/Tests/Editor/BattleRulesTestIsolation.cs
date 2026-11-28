using MyriadOfDragons.Battle;
using MyriadOfDragons.Metagame;
using NUnit.Framework;
using NUnit.Framework.Interfaces;

// Every test of this assembly starts and ends on the classic rules. The V2 statics of BattleRules are process-wide: a test (or the production start of a tutorial or a V2 battle that a test drives, GameBootstrap.StartApprovedTutorialBattle sets the V2 rules and never
// restores them) used to leave V2Rules on for the tests that ran after it. The EditMode GameBootstrap does not run OnDestroy, so the isolation is a test action.
[assembly: MyriadOfDragons.Tests.BattleRulesIsolation]

namespace MyriadOfDragons.Tests
{
    public static class BattleRulesTestIsolation
    {
        /// <summary>The classic rules, every V2 static at its default.</summary>
        public static void Reset()
        {
            BattleRules.SetV2(false);                 // geometry AND rules off
            BattleRules.SetAdaptiveLength(false);
            BattleRules.ResetV2ProfileStatics();      // overtime / late overtime / siege start and the ramp step table
            BattleRules.SetV2Scalars(1f, 1f);
            BattleRules.SetV2SiegeRampStartFraction(BattleRules.V2SiegeRampStartFractionDefault);
            BattleRules.SetBackLaneResourcePerClash(BattleRules.V2BackLaneResourcePerClashDefault);
            ReleaseFlags.SetBattleV2ForTests(null);
            LaneBattleResolver.ResetRulesToDefault();
            BattleV2Config.Reset();                   // P2496: the frozen chapter multipliers back to neutral
        }
    }

    /// <summary>Assembly-wide test action: <see cref="BattleRulesTestIsolation.Reset"/> before and after every test.</summary>
    [System.AttributeUsage(System.AttributeTargets.Assembly | System.AttributeTargets.Class | System.AttributeTargets.Method)]
    public sealed class BattleRulesIsolationAttribute : System.Attribute, ITestAction
    {
        public ActionTargets Targets => ActionTargets.Test;
        public void BeforeTest(ITest test) { BattleRulesTestIsolation.Reset(); }
        public void AfterTest(ITest test) { BattleRulesTestIsolation.Reset(); }
    }
}
