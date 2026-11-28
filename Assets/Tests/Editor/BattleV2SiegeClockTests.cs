using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Battle V2, "the siege is the clock" (BS, final): under the V2 geometry no battle ends as a draw because it reached clash 40. After the last legal heal and the normal damage of clash 40 a FINAL SIEGE RESOLUTION applies to both Avatars; the higher HP
    /// fraction measured BEFORE it wins, an exact tie is decided by the pinned combat seed, and the siege texts show only when the siege decided it. Classic and tutorial geometry keep their DRAW and texts. Relationships only. NOT RUN (no Unity here).
    /// </summary>
    public class BattleV2SiegeClockTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        [SetUp] public void SetUp() { Reset(); }
        [TearDown] public void TearDown() { Reset(); foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go); _spawned.Clear(); }
        private static void Reset()
        {
            BattleRules.SetV2(false); BattleRules.SetAdaptiveLength(false); BattleRules.ResetV2ProfileStatics(); BattleRules.SetV2Scalars(1f, 1f);
            BattleRules.SetV2SiegeRampStartFraction(BattleRules.V2SiegeRampStartFractionDefault); LaneBattleResolver.ResetRulesToDefault();
        }

        /// <summary>Two identical single-card boards (Front each): the match is symmetric, so the Avatars stay equal unless the test changes them.</summary>
        private BattleController Match(int seed, int hp, bool enemyBoard = true, params string[] spells)
        {
            var go = new GameObject("SiegeClock_Controller"); _spawned.Add(go);
            BattleController c = go.AddComponent<BattleController>();
            Card card = Card.FromData(new CardData { id = "siege_card_" + System.Guid.NewGuid().ToString("N"), name = "Siege Card", art_file = "x.png", element = "Andras", type = "warrior", rarity = 1 });
            var economy = new BattleController.MatchEconomy(20, 5, hp);
            c.StartMatch(new List<Card> { card }, new List<Card> { card }, economy, economy, equippedSpellIds: spells.Length > 0 ? spells : new[] { "mend" }, rngSeed: seed);
            c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
            Assert.IsTrue(c.TryPlayCard(c.PlayerState, c.PlayerState.Hand.First(), Lane.Front));
            if (enemyBoard) Assert.IsTrue(c.TryPlayCard(c.EnemyState, c.EnemyState.Hand.First(), Lane.Front));
            Assert.IsTrue(c.ConfirmFormation());
            return c;
        }

        private static void AdvanceTo(BattleController c, int clash) { while (c.Phase == BattlePhase.Combat && c.TickCount < clash) c.AdvanceCombatTick(); }

        // ---------------- the plain decisions ----------------

        [Test]
        public void TheWinnerOfADoubleFall_IsTheHigherFractionBeforeTheResolution_NotTheHigherRawHp()
        {
            Assert.IsTrue(BattleController.SiegeWinnerIsPlayer(50, 100, 40, 100, 1, out bool tie)); Assert.IsFalse(tie);
            Assert.IsFalse(BattleController.SiegeWinnerIsPlayer(40, 100, 50, 100, 1, out tie)); Assert.IsFalse(tie);
            Assert.IsTrue(BattleController.SiegeWinnerIsPlayer(30, 60, 40, 100, 1, out tie), "30/60 = 50% beats 40/100 = 40% although 30 < 40"); Assert.IsFalse(tie);
            Assert.IsFalse(BattleController.SiegeWinnerIsPlayer(60, 200, 40, 100, 1, out tie), "30% loses to 40% although 60 > 40");
        }

        [Test]
        public void AnExactTie_IsDecidedByTheSeedAlone_Deterministically_AndTheSeedMattersAcrossMatches()
        {
            int playerWins = 0;
            for (int seed = 0; seed < 64; seed++)
            {
                bool first = BattleController.SiegeWinnerIsPlayer(50, 100, 100, 200, seed, out bool tie);      // 50% = 50%, different maximums: still exactly equal
                bool second = BattleController.SiegeWinnerIsPlayer(50, 100, 100, 200, seed, out _);
                Assert.IsTrue(tie, "seed " + seed + ": an exact tie"); Assert.AreEqual(first, second, "the same seed always gives the same winner");
                Assert.AreEqual(new System.Random(seed).Next(2) == 0, first, "a pure function of the match's own seed: no new randomness");
                if (first) playerWins++;
            }
            Assert.Greater(playerWins, 0); Assert.Less(playerWins, 64, "the seed decides: it is not a fixed side");
        }

        [Test]
        public void TheSiegeIsNeeded_OnlyWhenTheNonSiegeDamageWouldNotHaveKilled()
        {
            Assert.IsTrue(BattleController.SiegeWasNeeded(100, 100, 60), "40 of non-siege damage leaves 60: the siege made the fall");
            Assert.IsTrue(BattleController.SiegeWasNeeded(100, 100, 5), "95 of non-siege damage leaves 5 HP: the last 5 were the siege's");
            Assert.IsFalse(BattleController.SiegeWasNeeded(100, 120, 5), "115 of non-siege damage kills on its own");
            Assert.IsFalse(BattleController.SiegeWasNeeded(100, 100, 0), "no siege damage this clash");
        }

        // ---------------- clash 40: the final siege resolution ----------------

        [Test]
        public void AtClashForty_TheFinalSiegeResolves_BothFall_AndTheHigherFractionBeforeItWins()
        {
            foreach (bool playerAhead in new[] { true, false })
            {
                BattleRules.SetV2(true); BattleRules.SetV2SiegeStart(BattleRules.V2HardCap + 1);      // the normal siege stays out of the way: the sample reaches the cap on its own legs
                BattleController c = Match(seed: 5, hp: 100000);
                AdvanceTo(c, BattleRules.V2HardCap - 1);
                Assert.AreEqual(BattlePhase.Combat, c.Phase, "alive before the last clash");
                int playerSet = playerAhead ? 70000 : 50000, enemySet = playerAhead ? 50000 : 70000;
                int playerHpBeforeSet = c.PlayerState.AvatarHealth, enemyHpBeforeSet = c.EnemyState.AvatarHealth;      // P2462: the HP the clashes 1-39 really left (their damage IS recorded)
                c.PlayerState.AvatarHealth = playerSet; c.EnemyState.AvatarHealth = enemySet;
                int playerPresetLoss = playerHpBeforeSet - playerSet, enemyPresetLoss = enemyHpBeforeSet - enemySet;      // P2462: only the CHANGE made by hand has no damage record. The old 'max - set' counted the damage of clashes 1-39 twice (it was already recorded): the 12 of the CU run (30012 vs 30000). The game's metrics were right
                c.AdvanceCombatTick();
                Assert.AreEqual(BattlePhase.Resolved, c.Phase, "clash 40 ends the battle");
                Assert.IsTrue(c.EndedByFinalSiege); Assert.IsTrue(c.EndedBySiege);

                PlayerBattleState winner = playerAhead ? c.PlayerState : c.EnemyState, loser = playerAhead ? c.EnemyState : c.PlayerState;
                Assert.Greater(winner.AvatarHealth, 0, "the WINNER keeps its pre-siege Avatar HP"); Assert.AreEqual(0, loser.AvatarHealth, "only the LOSER falls to 0");
                Assert.AreEqual(playerAhead ? BattleController.SiegeVictoryText : BattleController.SiegeDefeatText, c.OutcomeReason, "the higher pre-siege fraction wins");
                Assert.AreEqual(playerAhead ? BattleMetrics.Outcome.Win : BattleMetrics.Outcome.Loss, c.Metrics.Result); Assert.IsTrue(c.Metrics.EndedBySiege); Assert.IsTrue(c.Metrics.CapHit, "it reached the cap");
                StringAssert.DoesNotContain("DRAW", c.OutcomeReason.ToUpperInvariant());
                Assert.AreEqual(c.Metrics.PlayerAvatarMaxHp - c.Metrics.PlayerAvatarHpRemaining, c.Metrics.Clashes.Sum(x => x.AvatarDamageToPlayer) + playerPresetLoss, "recorded damage (the final siege included) + the loss set by hand = max - remaining, player");
                Assert.AreEqual(c.Metrics.EnemyAvatarMaxHp - c.Metrics.EnemyAvatarHpRemaining, c.Metrics.Clashes.Sum(x => x.AvatarDamageToEnemy) + enemyPresetLoss, "and the same for the enemy: only the loser's siege damage was added");
                BattleMetrics.ClashRecord finalClash = c.Metrics.Clashes[c.Metrics.Clashes.Count - 1];
                Assert.AreEqual(BattleRules.V2HardCap, finalClash.Clash, "the last record is clash 40");
                int loserSiege = playerAhead ? finalClash.AvatarSiegeToEnemy : finalClash.AvatarSiegeToPlayer, winnerSiege = playerAhead ? finalClash.AvatarSiegeToPlayer : finalClash.AvatarSiegeToEnemy;
                int loserPreSiegeHp = (playerAhead ? enemySet : playerSet) - (playerAhead ? finalClash.AvatarOverflowToEnemy : finalClash.AvatarOverflowToPlayer);      // what the loser had before the final resolution (the set HP less the normal damage of clash 40, none on this symmetric board)
                Assert.AreEqual(loserPreSiegeHp, loserSiege, "the siege column of clash 40 is the LOSER's pre-siege HP"); Assert.AreEqual(0, winnerSiege, "the winner took no siege damage in the final resolution");
                Assert.AreEqual(winner.AvatarHealth, playerAhead ? c.Metrics.PlayerAvatarHpRemaining : c.Metrics.EnemyAvatarHpRemaining, "the metrics show the winner's HP");
                Reset();
            }
        }

        [Test]
        public void ALastHeal_CannotPreventTheFinalResolution_ItCanOnlyChangeTheWinner()
        {
            BattleRules.SetV2(true); BattleRules.SetV2SiegeStart(BattleRules.V2HardCap + 1);
            BattleController c = Match(seed: 9, hp: 100000, spells: "mend");
            AdvanceTo(c, BattleRules.V2HardCap - 1);
            Assert.IsTrue(c.TryCastSpell(0, Lane.Front, out _), "Mend stays legal at clash 39 (and during the siege)");
            c.AdvanceCombatTick();
            Assert.AreEqual(BattlePhase.Resolved, c.Phase, "the heal did not prevent the clash-40 resolution"); Assert.IsTrue(c.EndedByFinalSiege);
            Assert.AreEqual(BattleRules.V2HardCap, c.TickCount);
        }

        [Test]
        public void AnExactTieAtClashForty_IsNeverADraw_AndTheSameSeedGivesTheSameWinner()
        {
            var winners = new List<bool>();
            foreach (int seed in new[] { 3, 3, 4, 11 })
            {
                BattleRules.SetV2(true); BattleRules.SetV2SiegeStart(BattleRules.V2HardCap + 1);
                BattleController c = Match(seed, 100000);
                AdvanceTo(c, BattleRules.V2HardCap - 1);
                c.PlayerState.AvatarHealth = 80000; c.EnemyState.AvatarHealth = 80000;
                c.AdvanceCombatTick();
                Assert.AreEqual(BattlePhase.Resolved, c.Phase);
                Assert.AreNotEqual(BattleMetrics.Outcome.Draw, c.Metrics.Result, "never a draw in V2"); StringAssert.DoesNotStartWith("DRAW", c.OutcomeReason);
                bool expected = BattleController.SiegeWinnerIsPlayer(80000, 100000, 80000, 100000, c.MatchRngSeed, out bool tie); Assert.IsTrue(tie);
                Assert.AreEqual(expected ? BattleController.SiegeVictoryText : BattleController.SiegeDefeatText, c.OutcomeReason, "decided by the match's pinned seed");
                winners.Add(c.Metrics.Result == BattleMetrics.Outcome.Win);
                Reset();
            }
            Assert.AreEqual(winners[0], winners[1], "the same seed, the same winner");
        }

        // ---------------- the texts, only when the siege decided it ----------------

        [Test]
        public void TheSiegeTexts_AppearWhenTheSiegeMadeTheFall_AndNotForAnOrdinaryKnockout()
        {
            // an ordinary knockout: the enemy Avatar is tiny and the player's unit hits it through an empty lane
            BattleRules.SetV2(true); BattleRules.SetV2SiegeStart(BattleRules.V2HardCap + 1);
            BattleController ordinary = Match(seed: 2, hp: 100000, enemyBoard: false);
            ordinary.EnemyState.SetStartingAvatarHealth(2);
            AdvanceTo(ordinary, 6);
            Assert.AreEqual(BattlePhase.Resolved, ordinary.Phase, "the overflow killed the enemy Avatar");
            Assert.IsFalse(ordinary.EndedBySiege, "no siege damage decided it"); Assert.AreNotEqual(BattleController.SiegeVictoryText, ordinary.OutcomeReason); Assert.AreNotEqual(BattleController.SiegeDefeatText, ordinary.OutcomeReason);
            Reset();

            // a siege knockout: no enemy board, the siege from clash 1 at full strength
            BattleRules.SetV2(true); BattleRules.SetV2SiegeStart(1); BattleRules.SetV2SiegeRampSteps(new[] { 1f });
            BattleController sieged = Match(seed: 2, hp: 100000, enemyBoard: false);
            AdvanceTo(sieged, 30);
            Assert.AreEqual(BattlePhase.Resolved, sieged.Phase, "the siege killed the enemy Avatar");
            Assert.IsTrue(sieged.EndedBySiege); Assert.IsFalse(sieged.EndedByFinalSiege, "before clash 40: a siege knockout, not the final resolution");
            Assert.AreEqual(BattleController.SiegeVictoryText, sieged.OutcomeReason); Assert.IsTrue(sieged.Metrics.EndedBySiege);
            Assert.AreEqual(BattleMetrics.Outcome.Win, sieged.Metrics.Result);
        }

        [Test]
        public void TheClassicAndTheTutorialGeometry_KeepTheirDrawAndTheirTexts()
        {
            // the classic geometry: a symmetric match is a DRAW at the 12-clash cap, as before
            BattleController classic = Match(seed: 6, hp: 100000);
            AdvanceTo(classic, BattleRules.ClassicHardCap);
            Assert.AreEqual(BattlePhase.Resolved, classic.Phase); StringAssert.StartsWith("DRAW after 12 clashes", classic.OutcomeReason); Assert.IsFalse(classic.EndedBySiege); Assert.AreEqual(BattleMetrics.Outcome.Draw, classic.Metrics.Result);
            Reset();
            // the tutorial: the V2 rules on the classic geometry: the same cap rule
            using (new TutorialEncounterRunner.TutorialRules())
            {
                BattleController tutorial = Match(seed: 6, hp: 100000);
                AdvanceTo(tutorial, BattleRules.ClassicHardCap);
                Assert.AreEqual(BattlePhase.Resolved, tutorial.Phase); StringAssert.StartsWith("DRAW after 12 clashes", tutorial.OutcomeReason, "the tutorial keeps the cap rule and its texts"); Assert.IsFalse(tutorial.EndedByFinalSiege);
            }
        }

        // ---------------- the keys ----------------

        [System.Serializable] private class KeyEntry { public string k; public string v; }
        [System.Serializable] private class KeyFile { public KeyEntry[] entries; }

        [Test]
        public void TheTwoSiegeTexts_AreInEnJson_WithTheDecidedWording()
        {
            var file = JsonUtility.FromJson<KeyFile>(File.ReadAllText(Path.Combine(Application.dataPath, "Resources/Localization/en.json")));
            var map = file.entries.ToDictionary(e => e.k, e => e.v);
            Assert.AreEqual("Victory - You survived the siege.", map["battle.v2.siege_victory"]); Assert.AreEqual("Defeat - Your Avatar was overwhelmed by the siege.", map["battle.v2.siege_defeat"]);
            Assert.AreEqual(map["battle.v2.siege_victory"], BattleController.SiegeVictoryText); Assert.AreEqual(map["battle.v2.siege_defeat"], BattleController.SiegeDefeatText);
        }
    }
}
