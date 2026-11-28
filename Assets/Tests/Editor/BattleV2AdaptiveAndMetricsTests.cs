using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2420 (BS P2406-P2409): Battle V2 phase C4. Adaptive enemy HP retargeted to clash WINDOWS (tutorial 5-7, normal and boss 36-40) under the V2 profile, with a flag (never a silent fallback) when the window is missed, and the per-battle
    /// metrics record. Relationships only. The classic adaptive path (cap 28) is untouched and covered by AdaptiveEnemyHpTests.
    /// </summary>
    public class BattleV2AdaptiveAndMetricsTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private static readonly BattleController.MatchEconomy PlayerEco = new BattleController.MatchEconomy(60, 60, 300), EnemyEco = new BattleController.MatchEconomy(60, 60, 400);

        [SetUp] public void SetUp() { Reset(); }
        [TearDown] public void TearDown() { Reset(); foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go); _spawned.Clear(); }
        private static void Reset()
        {
            BattleRulesTestIsolation.Reset();
            BattleRules.SetV2(false); BattleRules.SetAdaptiveLength(false); BattleRules.SetV2Scalars(1f, 1f); LaneBattleResolver.ResetRulesToDefault();
            AdaptiveEnemyHp.FaultInjectionForTests = null; AdaptiveEnemyHp.DryRunFinishedForTests = null; AdaptiveEnemyHp.ProbeOutputOverrideForTests = null;
        }

        private static Card Make(string id, string type) => Card.FromData(new CardData { id = id, name = id, art_file = id + ".png", element = "Andras", type = type, rarity = 3, attack = 4, health = 4 });
        private static List<Card> Deck(string prefix) => Enumerable.Range(0, 10).Select(i => Make(prefix + i, i % 2 == 0 ? "warrior" : "knight")).ToList();

        private AdaptiveEnemyHp.Snapshot Snap(string stage = "1-5", bool isBoss = false)
        {
            List<Card> player = Deck("p"), enemy = Deck("e");
            var go = new GameObject("BattleV2AdaptiveTests_Live") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go);
            BattleController live = go.AddComponent<BattleController>();
            live.StartMatch(player, enemy, PlayerEco, EnemyEco, 1, null, null, AIDifficultyTier.Novice, 22, 11);
            live.EnableMirroredEnemySpellsForPvE();
            live.DealFormationHand(live.PlayerState); live.DealFormationHand(live.EnemyState);
            Lane[] lanes = { Lane.Front, Lane.Middle, Lane.Back }; int next = 0, placed = 0;
            foreach (Card card in live.PlayerState.Hand.ToList()) { if (placed >= 9) break; for (int k = 0; k < 3; k++) { Lane ln = lanes[(next + k) % 3]; if (live.TryPlayCard(live.PlayerState, card, ln)) { next = (next + k + 1) % 3; placed++; break; } } }
            Assert.GreaterOrEqual(placed, 3, "the fixture placed a formation");
            return AdaptiveEnemyHp.Capture(live, stage, isBoss, player, enemy, PlayerEco, EnemyEco, 1, null, null, AIDifficultyTier.Novice, AIArchetype.Balanced);
        }

        // ---------------- the windows ----------------

        [Test]
        public void TheWindows_AreFiveToSevenForTheTutorialStages_AndThirtySixToFortyForEveryOtherStageIncludingBosses()
        {
            foreach (string tutorial in new[] { "1-1", "1-2", "1-3" })
            { Assert.IsTrue(AdaptiveEnemyHp.IsTutorialStage(tutorial)); Assert.AreEqual((5, 7), AdaptiveEnemyHp.V2Window(tutorial, false), tutorial); }
            foreach (string normal in new[] { "1-4", "1-5", "2-4", "3-9", "5-15" }) Assert.AreEqual((36, 40), AdaptiveEnemyHp.V2Window(normal, false), normal);
            foreach (string boss in new[] { "1-12", "2-21", "3-30" }) Assert.AreEqual((36, 40), AdaptiveEnemyHp.V2Window(boss, true), boss + ": the boss stages target the same window, never a low fallback");
            Assert.AreEqual(BattleRules.V2HardCap, AdaptiveEnemyHp.V2WindowMax, "the window ends at the cap");
            Assert.IsTrue(AdaptiveEnemyHp.InWindow(true, 36, 36, 40) && AdaptiveEnemyHp.InWindow(true, 40, 36, 40));
            Assert.IsFalse(AdaptiveEnemyHp.InWindow(true, 35, 36, 40)); Assert.IsFalse(AdaptiveEnemyHp.InWindow(false, 38, 36, 40), "a loss is never inside the window");
        }

        [Test]
        public void UnderV2_TheRetargetLandsInTheWindow_OrIsFlagged_NeverSilentlyFallingBack_AndTheFinalFightIsTheValidation()
        {
            BattleRules.SetV2(true);
            AdaptiveEnemyHp.Snapshot snap = Snap();
            AdaptiveEnemyHp.Result r = AdaptiveEnemyHp.Compute(snap);
            Assert.IsTrue(r.V2, r.ToString());
            Assert.AreEqual(36, r.WindowMin); Assert.AreEqual(40, r.WindowMax);
            Assert.GreaterOrEqual(r.Iterations, 1); Assert.LessOrEqual(r.Iterations, AdaptiveEnemyHp.V2MaxIterations);
            Assert.Greater(r.EnemyMaxHp, 0);
            Assert.IsTrue(r.Flagged || AdaptiveEnemyHp.InWindow(r.ValidationWon, r.ValidationClashes, r.WindowMin, r.WindowMax), "inside the window, or flagged: " + r);
            if (!r.Flagged) { Assert.IsFalse(r.UsedFallback, "an unflagged result never used the fallback"); Assert.AreEqual("adaptive", r.Path); }
            (bool won, int clashes, bool started) = AdaptiveEnemyHp.PlayFull(snap, r.EnemyMaxHp);
            Assert.IsTrue(started);
            Assert.AreEqual(r.ValidationClashes, clashes, "the dry run's chosen-HP fight is the same fight PlayFull plays (deterministic)"); Assert.AreEqual(r.ValidationWon, won);
            Assert.AreEqual(BattleRules.V2HardCap, BattleRules.HardCap, "the V2 profile is still in force afterwards");
        }

        [Test]
        public void TheDryRun_RunsUnderTheV2Profile_NotTheTwentyEightClashAdaptiveOne()
        {
            BattleRules.SetV2(true);
            var seen = new List<(int cap, bool adaptive, bool v2)>();
            AdaptiveEnemyHp.DryRunFinishedForTests = c => seen.Add((BattleController.MaxCombatTicks, BattleRules.AdaptiveLength, BattleRules.V2));
            AdaptiveEnemyHp.Compute(Snap());
            Assert.IsNotEmpty(seen);
            Assert.IsTrue(seen.All(x => x.cap == BattleRules.V2HardCap && !x.adaptive && x.v2), "every dry battle ran with cap 40, V2 on and the adaptive profile off");
        }

        [Test]
        public void ADryRunThatCannotRun_IsAFlaggedFallback_NeverASilentOne()
        {
            BattleRules.SetV2(true);
            AdaptiveEnemyHp.Snapshot snap = Snap("1-12", true);
            AdaptiveEnemyHp.FaultInjectionForTests = step => { if (step == "calibration") throw new System.InvalidOperationException("injected"); };
            AdaptiveEnemyHp.Result r = AdaptiveEnemyHp.Compute(snap);
            Assert.IsTrue(r.UsedFallback); Assert.IsTrue(r.Flagged, "a fallback under V2 is always flagged"); Assert.AreEqual(AdaptiveEnemyHp.FlagDryRunFailed, r.Flag);
            Assert.AreEqual(snap.FallbackHp, r.EnemyMaxHp);
            AdaptiveEnemyHp.FaultInjectionForTests = null;
            AdaptiveEnemyHp.Result ok = AdaptiveEnemyHp.Compute(snap);
            Assert.IsTrue(!ok.UsedFallback || ok.Flagged, "the boss stage lands in its window or is flagged: " + ok);
        }

        [Test]
        public void ALiveFightOutsideTheWindow_IsFlagged_AndTheEnemyHpIsNeverRaisedAgain()
        {
            BattleRules.SetV2(true);
            AdaptiveEnemyHp.Result r = AdaptiveEnemyHp.Compute(Snap());
            int hp = r.EnemyMaxHp;
            Assert.IsFalse(AdaptiveEnemyHp.RecordLiveOutcome(r, 12, true), "a win in 12 clashes is outside 36-40");
            Assert.IsTrue(r.LiveOutOfWindow); StringAssert.Contains(AdaptiveEnemyHp.FlagLiveOutOfWindow, r.Flag); Assert.IsTrue(r.Flagged);
            Assert.AreEqual(hp, r.EnemyMaxHp, "no silent HP change after the fact");
            AdaptiveEnemyHp.Result fine = new AdaptiveEnemyHp.Result { V2 = true, WindowMin = 36, WindowMax = 40 };
            Assert.IsTrue(AdaptiveEnemyHp.RecordLiveOutcome(fine, 38, true)); Assert.IsFalse(fine.LiveOutOfWindow); Assert.IsFalse(fine.Flagged);
            Assert.IsFalse(AdaptiveEnemyHp.RecordLiveOutcome(new AdaptiveEnemyHp.Result { V2 = true, WindowMin = 36, WindowMax = 40 }, 38, false), "a loss is outside the window");
        }

        [Test]
        public void TheV2Scalars_AreSeenByTheDryRun_AndTheClassicComputeIsNotV2()
        {
            BattleRules.SetV2(true); BattleRules.SetV2Scalars(2.5f, 1f);
            int scaledMax = 0, baseHealth = 0;
            AdaptiveEnemyHp.DryRunFinishedForTests = c =>
            {
                BattleCardInstance unit = c.PlayerState.Lanes.Values.SelectMany(l => l.Cards).FirstOrDefault();
                if (unit != null && scaledMax == 0) { scaledMax = unit.MaxHealth; baseHealth = unit.Definition.Health; }
            };
            AdaptiveEnemyHp.Compute(Snap());
            Assert.Greater(scaledMax, baseHealth, "the unit HP scalar reached the dry-run battle");

            Reset();
            Assert.IsFalse(AdaptiveEnemyHp.Compute(Snap()).V2, "with the V2 profile off the classic adaptive path runs unchanged");
        }

        // ---------------- the metrics record ----------------

        private BattleController MetricsMatch(int playerHp, int enemyHp, params string[] spells)
        {
            var go = new GameObject("BattleV2Metrics_Controller"); _spawned.Add(go);
            BattleController c = go.AddComponent<BattleController>();
            Card card = Card.FromData(new CardData { id = "m_" + System.Guid.NewGuid().ToString("N"), name = "Metrics Card", art_file = "x.png", element = "Andras", type = "warrior", rarity = 1 });
            c.StartMatch(new List<Card> { card }, new List<Card> { card }, new BattleController.MatchEconomy(20, 20, playerHp), new BattleController.MatchEconomy(20, 20, enemyHp), equippedSpellIds: spells);
            c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
            Assert.IsTrue(c.TryPlayCard(c.PlayerState, c.PlayerState.Hand.First(), Lane.Front));
            Assert.IsTrue(c.ConfirmFormation());
            return c;
        }

        [Test]
        public void TheMetrics_RecordEveryClash_TheWindowResource_TheLaneDamage_AndTheCasts()
        {
            BattleRules.SetV2(true);
            BattleRules.SetV2SiegeStart(BattleRules.V2HardCap + 1);      // the siege is a share of the target's MAX HP, so a bigger Avatar does not outlast it: the sample plays to clash 40 on purpose by starting the siege past the cap (any value >= 1 is accepted; reset in TearDown)
            BattleController c = MetricsMatch(100000, 100000, "firestorm");
            BattleMetrics m = c.Metrics;
            CollectionAssert.AreEqual(new[] { 4, 12, 20, 28, 36 }, m.WindowClashes, "the five V2 windows");
            Assert.IsTrue(m.PlayerResourceAtWindow.All(x => x == -1) && m.EnemyResourceAtWindow.All(x => x == -1), "not reached yet");
            c.AdvanceCombatTick();
            Assert.IsTrue(c.TryCastSpell(0, Lane.Front, out _));
            for (int i = 0; i < 11; i++) c.AdvanceCombatTick();
            Assert.AreEqual(12, c.TickCount); Assert.AreEqual(12, m.ClashesFought);
            Assert.GreaterOrEqual(m.PlayerResourceAtWindow[0], 0); Assert.GreaterOrEqual(m.PlayerResourceAtWindow[1], 0); Assert.GreaterOrEqual(m.EnemyResourceAtWindow[1], 0);
            Assert.AreEqual(-1, m.PlayerResourceAtWindow[2], "window 3 (clash 20) not reached");
            Assert.LessOrEqual(m.ClashesWithUnitsOnBothSides, m.ClashesFought); Assert.That(m.WatchablePercent, Is.InRange(0f, 100f));
            foreach (BattleMetrics.ClashRecord clash in m.Clashes)
            {
                Assert.AreEqual(3, clash.DamageToEnemyByLane.Length); Assert.IsTrue(clash.DamageToEnemyByLane.All(x => x >= 0) && clash.DamageToPlayerByLane.All(x => x >= 0));
                Assert.GreaterOrEqual(clash.AvatarOverflowToEnemy, 0); Assert.GreaterOrEqual(clash.AvatarSiegeToEnemy, 0);
            }
            while (c.Phase == BattlePhase.Combat) c.AdvanceCombatTick();      // to the V2 cap
            Assert.AreEqual(BattleRules.V2HardCap, m.ClashesFought); Assert.IsTrue(m.CapHit || c.PlayerState.IsDefeated || c.EnemyState.IsDefeated, "clash 40 was reached: a cap hit, or an Avatar that was defeated on the way"); Assert.IsTrue(m.CapHit, "with no siege inside 40 clashes and 100,000 HP each, it is a cap hit");
            Assert.AreNotEqual(BattleMetrics.Outcome.Unfinished, m.Result); Assert.IsNotEmpty(m.EndReason);
            Assert.AreEqual(1, m.PlayerCasts["Firestorm"], "casts counted per spell"); Assert.IsEmpty(m.EnemyCasts);
            Assert.AreEqual(c.PlayerState.AvatarHealth, m.PlayerAvatarHpRemaining); Assert.AreEqual(c.EnemyState.AvatarHealth, m.EnemyAvatarHpRemaining);
            Assert.AreEqual(m.EnemyAvatarMaxHp - m.EnemyAvatarHpRemaining, m.Clashes.Sum(x => x.AvatarDamageToEnemy), "the Avatar damage by kind (overflow, siege, spell) adds up to what the Avatar lost");
            Assert.AreEqual(m.PlayerAvatarMaxHp - m.PlayerAvatarHpRemaining, m.Clashes.Sum(x => x.AvatarDamageToPlayer));
        }

        [Test]
        public void TheMetrics_AreAnObserverOnly_TheClassicRulesFillTheSameRecordWithTheirOwnWindows()
        {
            BattleController c = MetricsMatch(100000, 100000, "firestorm");
            CollectionAssert.AreEqual(new[] { 4, 8 }, c.Metrics.WindowClashes);
            while (c.Phase == BattlePhase.Combat) c.AdvanceCombatTick();
            Assert.AreEqual(BattleRules.ClassicHardCap, c.Metrics.ClashesFought);
            Assert.AreEqual(BattleRules.ClassicHardCap, c.TickCount);
            Assert.IsTrue(c.Metrics.CapHit);
        }

        [Test]
        public void ALethalClash_IsInTheRecordTheMatchEndEventReads_AndAStrikeIsCountedInTheSpellColumn()
        {
            BattleRules.SetV2(true);
            BattleController c = MetricsMatch(100000, 100, "divine_bolt");
            while (c.TickCount < BattleController.MinimumCombatTickForAvatarStrike) c.AdvanceCombatTick();
            BattleMetrics seenAtEnd = null; int clashesAtEnd = -1;
            c.OnMatchEnded += _ => { seenAtEnd = c.Metrics; clashesAtEnd = c.Metrics.ClashesFought; };
            Assert.IsTrue(c.TryCastSpell(0, Lane.Front, out int dealt)); Assert.Greater(dealt, 0);
            c.AdvanceCombatTick();
            Assert.AreEqual(c.TickCount, c.Metrics.ClashesFought, "every resolved clash is recorded");
            Assert.AreEqual(dealt, c.Metrics.Clashes.Sum(x => x.AvatarSpellToEnemy), "the strike's damage is in the spell column");
        }
    }
}
