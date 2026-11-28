using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Combat;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2410 (BS P2406-P2409, AD-80): Battle V2 phase C1. Relationships only: the V2 profile's cap 40, overtime 26 / 34 and siege 26 with a ramp, the window list 4 / 12 / 20 / 28 / 36, the clash pace, the unit scalars
    /// (default 1.0, V2 engine only), the battle_v2 flag (false in the editor), and the r9 identity. The classic profile (the tutorial's) is asserted unchanged. NOTE for VS / CR: with battle_v2 true the existing tests that assert the
    /// 12-clash cap, windows 4 and 8, or the 2.2 s clash on a NORMAL (non-tutorial) match would change; none of them runs with it on until they are moved (the editor ignores the file value).
    /// </summary>
    public class BattleV2RulesTests
    {
        [SetUp] public void SetUp() { Reset(); }
        [TearDown] public void TearDown() { Reset(); }
        private static void Reset() { BattleRulesTestIsolation.Reset(); BattleRules.SetV2SiegeRampStartFraction(BattleRules.V2SiegeRampStartFractionDefault); BattleRules.SetV2(false); BattleRules.SetAdaptiveLength(false); BattleRules.SetV2Scalars(1f, 1f); ReleaseFlags.SetBattleV2ForTests(null); LaneBattleResolver.ResetRulesToDefault(); }

        [Test]
        public void TheClassicProfile_StaysTwelveClashes_OvertimeSevenAndTen_WindowsFourAndEight_TwoPointTwoSeconds()
        {
            Assert.IsFalse(BattleRules.V2);
            Assert.AreEqual(BattleRules.ClassicHardCap, BattleRules.HardCap); Assert.AreEqual(BattleRules.ClassicHardCap, BattleController.MaxCombatTicks);
            Assert.AreEqual(BattleRules.ClassicOvertimeStart, BattleRules.OvertimeStart); Assert.AreEqual(BattleRules.ClassicLateOvertimeStart, BattleRules.LateOvertimeStart); Assert.AreEqual(BattleRules.ClassicSiegeStart, BattleRules.SiegeStart);
            CollectionAssert.AreEqual(new[] { 4, 8 }, BattleController.ReinforcementTicks);
            Assert.AreEqual(2.2f, BattleRules.ClashSeconds, 0.0001f);
            Assert.AreEqual(1f, BattleRules.SiegeRamp(BattleRules.SiegeStart + 3), 0.0001f, "no ramp outside V2");
        }

        [Test]
        public void TheV2Profile_CapsAtForty_OvertimeFromTwentySix_LateFromThirtyFour_SiegeFromTwentySix()
        {
            BattleRules.SetV2(true);
            Assert.IsTrue(BattleRules.V2);
            Assert.AreEqual(40, BattleRules.HardCap); Assert.AreEqual(40, BattleController.MaxCombatTicks);
            Assert.AreEqual(26, BattleRules.OvertimeStart); Assert.AreEqual(34, BattleRules.LateOvertimeStart); Assert.AreEqual(26, BattleRules.SiegeStart);
            Assert.AreEqual(26, LaneBattleResolver.OvertimeStartTick); Assert.AreEqual(34, LaneBattleResolver.LateOvertimeStartTick); Assert.AreEqual(26, LaneBattleResolver.SiegeStartTick);
            Assert.Less(BattleRules.OvertimeStart, BattleRules.LateOvertimeStart); Assert.Less(BattleRules.LateOvertimeStart, BattleRules.HardCap);
            int before = LaneBattleResolver.AvatarDamageMultiplierForTick(25), at = LaneBattleResolver.AvatarDamageMultiplierForTick(26), late = LaneBattleResolver.AvatarDamageMultiplierForTick(34);
            Assert.Less(before, at, "overtime begins at 26"); Assert.Less(at, late, "late overtime begins at 34");
            Assert.AreEqual(at, LaneBattleResolver.AvatarDamageMultiplierForTick(33)); Assert.AreEqual(late, LaneBattleResolver.AvatarDamageMultiplierForTick(40));
            BattleRules.SetV2(false);
            Assert.AreEqual(BattleRules.ClassicHardCap, BattleRules.HardCap, "switching it off restores the classic profile");
        }

        [Test]
        public void TheAdaptiveProfile_StillWinsWhileItsDryRunsAreRunning_AndNeverBackstopsAV2Battle()
        {
            BattleRules.SetV2(true); BattleRules.SetAdaptiveLength(true);
            Assert.AreEqual(BattleRules.AdaptiveHardCap, BattleRules.HardCap, "an adaptive dry run (it sets and restores the profile) reads its own cap");
            BattleRules.SetAdaptiveLength(false);
            Assert.AreEqual(BattleRules.V2HardCap, BattleRules.HardCap, "with the adaptive profile off the V2 one is in force: the 28-clash cap is not a fallback");
        }

        [Test]
        public void TheReinforcementWindows_AreFourTwelveTwentyTwentyEightThirtySix_InV2_AndTheWindowTestReadsTheList()
        {
            BattleRules.SetV2(true);
            CollectionAssert.AreEqual(new[] { 4, 12, 20, 28, 36 }, BattleController.ReinforcementTicks);
            Assert.AreEqual(5, BattleController.ReinforcementTicks.Length);
            Assert.IsTrue(BattleController.ReinforcementTicks.All(w => w < BattleRules.HardCap), "every window is inside the battle");
            Assert.IsTrue(BattleController.ReinforcementTicks.Zip(BattleController.ReinforcementTicks.Skip(1), (a, b) => b > a).All(x => x), "ascending");
            Assert.IsTrue(BattleFormationV3Layout.IsWindowNode(28)); Assert.IsFalse(BattleFormationV3Layout.IsWindowNode(8), "8 is a classic window only");
            BattleRules.SetV2(false);
            CollectionAssert.AreEqual(new[] { 4, 8 }, BattleController.ReinforcementTicks, "the tutorial keeps its own windows");
        }

        [Test]
        public void TheStrategistEffect_RunsAtTheWindowsOfTheProfileInForce_NotAtFourAndEightOnly()
        {
            string source = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "Scripts/Battle/BattleController.cs"));
            int pool = source.IndexOf("private void ApplySkillsV2PoolEffects", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(pool, 0);
            string body = source.Substring(pool, 700);
            StringAssert.Contains("ReinforcementTicks", body, "the Strategist step reads the window list");
            Assert.IsFalse(body.Contains("== 4") || body.Contains("== 8"), "no hard-coded window clash");
        }

        [Test]
        public void TheSiegeRamp_StartsAtAQuarterAtClashTwentySix_RisesToFullAtTheCap_AndNeverFalls()
        {
            BattleRules.SetV2(true);
            Assert.AreEqual(BattleRules.V2SiegeRampStartFraction, BattleRules.SiegeRamp(26), 0.0001f);
            Assert.AreEqual(1f, BattleRules.SiegeRamp(BattleRules.V2SiegeRampFullClash), 0.0001f);
            Assert.AreEqual(1f, BattleRules.SiegeRamp(99), 0.0001f);
            float previous = 0f;
            for (int clash = 26; clash <= 40; clash++) { float ramp = BattleRules.SiegeRamp(clash); Assert.GreaterOrEqual(ramp, previous, "clash " + clash); Assert.LessOrEqual(ramp, 1f); previous = ramp; }
            Assert.Less(BattleRules.SiegeRamp(30), 1f, "still ramping before the end");
        }

        [Test]
        public void TheSiegeRampStart_DefaultsToAQuarter_TheSetterChangesTheRamp_AndRestoringPutsItBack()
        {
            BattleRules.SetV2(true);
            Assert.AreEqual(0.25f, BattleRules.V2SiegeRampStartFraction, 0.0001f); Assert.AreEqual(BattleRules.V2SiegeRampStartFractionDefault, BattleRules.V2SiegeRampStartFraction);
            float defaultMid = BattleRules.SiegeRamp(33);
            try
            {
                BattleRules.SetV2SiegeRampStartFraction(0.10f);
                Assert.AreEqual(0.10f, BattleRules.SiegeRamp(26), 0.0001f, "the ramp now starts at 10%");
                Assert.Less(BattleRules.SiegeRamp(33), defaultMid, "a lower start lowers the ramp between the start and the cap");
                Assert.AreEqual(1f, BattleRules.SiegeRamp(40), 0.0001f, "it still reaches the full value at the cap");
                BattleRules.SetV2SiegeRampStartFraction(-3f); Assert.AreEqual(BattleRules.V2SiegeRampStartFractionDefault, BattleRules.V2SiegeRampStartFraction, "an invalid value falls back to the default");
            }
            finally { BattleRules.SetV2SiegeRampStartFraction(BattleRules.V2SiegeRampStartFractionDefault); }
            Assert.AreEqual(0.25f, BattleRules.SiegeRamp(26), 0.0001f); Assert.AreEqual(defaultMid, BattleRules.SiegeRamp(33), 0.0001f);
            BattleRules.SetV2(false); BattleRules.SetV2SiegeRampStartFraction(0.1f);
            Assert.AreEqual(1f, BattleRules.SiegeRamp(26), 0.0001f, "classic unchanged: no ramp outside V2"); BattleRules.SetV2SiegeRampStartFraction(BattleRules.V2SiegeRampStartFractionDefault);
        }

        [Test]
        public void TheSiegeDamage_IsNothingBeforeTheSiegeStart_SmallAtTheStart_AndNeverFallsAsTheCapApproaches()
        {
            BattleRules.SetV2(true); LaneBattleResolver.ResetRulesToDefault();
            var bare = new PlayerBattleState(new List<Card>(), resourceCap: 20, turn1Resource: 20, startingAvatarHealth: 400);
            Assert.AreEqual(0, LaneBattleResolver.SiegeDamageFor(bare, 25), "before the siege start");
            int first = LaneBattleResolver.SiegeDamageFor(bare, 26), last = LaneBattleResolver.SiegeDamageFor(bare, 40);
            Assert.GreaterOrEqual(first, 1, "never literally nothing");
            Assert.Greater(last, first, "the ramp makes the end of the battle bleed more than its start");
            int previous = 0;
            for (int clash = 26; clash <= 40; clash++) { int damage = LaneBattleResolver.SiegeDamageFor(bare, clash); Assert.GreaterOrEqual(damage, previous, "clash " + clash); previous = damage; }
        }

        [Test]
        public void TheClashPace_IsTwoPointTwoForClassic_FourPointFiveForV2_AndTheSpeedButtonStillScalesIt()
        {
            float classicWait = GameBootstrap.CombatTickWaitSecondsAt(1);
            BattleRules.SetV2(true);
            float v2Wait = GameBootstrap.CombatTickWaitSecondsAt(1);
            Assert.AreEqual(BattleRules.V2ClashSeconds, v2Wait, 0.0001f); Assert.AreEqual(BattleRules.ClassicClashSeconds, classicWait, 0.0001f);
            Assert.Greater(v2Wait, classicWait);
            Assert.Less(GameBootstrap.CombatTickWaitSecondsAt(BattleSpeed.Double), v2Wait, "double speed is faster than normal");
            Assert.AreEqual(v2Wait / BattleSpeed.Double, GameBootstrap.CombatTickWaitSecondsAt(BattleSpeed.Double), 0.0001f);
        }

        private static Card SomeCard()
        {
            var host = new GameObject("BattleV2RulesTests_Cards"); var db = host.AddComponent<CardDatabase>(); db.Initialize();
            try { return db.AllCards.First(c => c.Attack > 0 && c.Health > 1); } finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void TheUnitScalars_DefaultToOne_ChangeNothing_AndApplyOnlyInsideTheV2Engine()
        {
            Card card = SomeCard();
            var plain = new BattleCardInstance(card, true, 0, 0);
            BattleRules.SetV2Scalars(2f, 2f);      // set, but V2 is off: nothing changes (the tutorial and the classic rules)
            var offV2 = new BattleCardInstance(card, true, 0, 0);
            Assert.AreEqual(plain.MaxHealth, offV2.MaxHealth); Assert.AreEqual(plain.Attack, offV2.Attack);
            BattleRules.SetV2(true); BattleRules.SetV2Scalars(1f, 1f);
            var defaults = new BattleCardInstance(card, true, 0, 0);
            Assert.AreEqual(plain.MaxHealth, defaults.MaxHealth, "default 1.0: no behaviour change"); Assert.AreEqual(plain.Attack, defaults.Attack);
            BattleRules.SetV2Scalars(2.5f, 0.7f);
            var scaled = new BattleCardInstance(card, true, 0, 0);
            Assert.Greater(scaled.MaxHealth, plain.MaxHealth, "HP scalar above 1 raises unit HP"); Assert.LessOrEqual(scaled.Attack, plain.Attack, "damage scalar below 1 does not raise unit damage"); Assert.GreaterOrEqual(scaled.Attack, 1);
            Assert.AreEqual(card.Health, plain.MaxHealth, "the card data and the 1-12 display scale are untouched"); Assert.AreEqual(card.Attack, card.Attack);
            Assert.AreEqual(5, BattleRules.ScaleUnitValue(5, 1f)); Assert.AreEqual(1, BattleRules.ScaleUnitValue(1, 0.1f), "never below 1 for a positive value"); Assert.AreEqual(0, BattleRules.ScaleUnitValue(0, 2f));
        }

        [Test]
        public void TheBattleV2Flag_IsOffInTheEditorByDefault_FollowsTheTestHook_AndIsOnInTheShippedFile()
        {
            Assert.IsFalse(ReleaseFlags.BattleV2Enabled, "the editor ignores the file value until VS and CR move the tests");
            ReleaseFlags.SetBattleV2ForTests(true); Assert.IsTrue(ReleaseFlags.BattleV2Enabled);
            ReleaseFlags.SetBattleV2ForTests(false); Assert.IsFalse(ReleaseFlags.BattleV2Enabled);
            TextAsset shipped = Resources.Load<TextAsset>("Config/release_flags");
            Assert.IsNotNull(shipped);
            Assert.IsTrue(ReleaseFlags.Parse(shipped.text).battle_v2, "release_flags.json ships battle_v2 true");
            Assert.IsFalse(new ReleaseFlags.Snapshot().battle_v2, "false by default (Snapshot is a class: default() is null)");
        }

        [Test]
        public void TheRulesetIdentity_IsRevisionNine_AndCurrentSaysSo()
        {
            Assert.GreaterOrEqual(BattleAttestationRuleset.Revision, 9, "r9 carries Battle V2 phase C1");
            Assert.AreEqual(BattleAttestationRuleset.Family + "/r" + BattleAttestationRuleset.Revision, BattleAttestationRuleset.Current);
            Assert.IsTrue(BattleAttestationRuleset.Current.EndsWith("/r" + BattleAttestationRuleset.Revision));
        }
    }
}
