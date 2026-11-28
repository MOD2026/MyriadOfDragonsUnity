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
    /// CR-1911: the adaptive dry run must replay the player's REAL placements under the SAME shuffle rule as the live match. A pinned shuffle seed (PlayerBattleState.SetShuffleSeedForTests, which every seeded test and the stage win rule use) beats the stored seed and shuffles both decks;
    /// the dry run used to clear the pin, drew another hand and fell back with "placement could not be replayed". Here the live match is pinned and uses the shared AUTO formation (AutoFormation.Deploy, FR-767 / FR-984). Written, NOT run.
    /// </summary>
    public class AdaptiveReplayPinTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private static readonly BattleController.MatchEconomy PlayerEco = new BattleController.MatchEconomy(60, 60, 300), EnemyEco = new BattleController.MatchEconomy(60, 60, 400);

        [TearDown] public void TearDown() { PlayerBattleState.ClearShuffleSeedForTests(); foreach (GameObject g in _spawned) if (g != null) Object.DestroyImmediate(g); _spawned.Clear(); }


        /// <summary>CR-1980: the rarity whose LEGAL stat range holds this attack and health (Card.RarityTable: 1: 1-2 / 1-2, 2: 2-3 / 2-3, 3: 3-4 / 3-4, 4: 4-6 / 4-6, 5: 5-7 / 5-7, 6: 6-9 / 6-9, 7: 7-12 / 7-12; a Warrior may add 1 to the attack). Card.ComputeStats IGNORES an authored value outside the range and derives the stat from the card id (a hash),
        /// so the old fixture (rarity 3 with health 5 to 8) never had the stats it asked for: every deck with the same ids was the same deck whatever (attack, health) said, which is why the length error was 3.15 on every variant.</summary>
        private static int LegalRarity(int attack, int health)
        {
            int[,] t = { { 1, 2, 1, 2 }, { 2, 3, 2, 3 }, { 3, 4, 3, 4 }, { 4, 6, 4, 6 }, { 5, 7, 5, 7 }, { 6, 9, 6, 9 }, { 7, 12, 7, 12 } };
            for (int r = 0; r < 7; r++) if (attack >= t[r, 0] && attack <= t[r, 1] && health >= t[r, 2] && health <= t[r, 3]) return r + 1;
            return 3;
        }

        private static Card Checked(Card c, int attack, int health)
        {
            Assert.AreEqual(attack, c.Attack, c.Id + ": the authored attack is illegal for its rarity, so the card got hash-derived stats (Card.ComputeStats)");
            Assert.AreEqual(health, c.BaseHealth, c.Id + ": the authored health is illegal for its rarity, so the card got hash-derived stats (Card.ComputeStats)");
            return c;
        }

        private static Card Make(string id, int attack, int health, string type) =>
            Checked(Card.FromData(new CardData { id = id, name = id, art_file = id + ".png", element = "Andras", type = type, rarity = LegalRarity(attack, health), attack = attack, health = health }), attack, health);

        private static List<Card> Deck(string prefix, int attack, int health) => Enumerable.Range(0, 10).Select(i => Make(prefix + i, System.Math.Min(attack + i % 3, MaxAttackOf(attack, health)), health, i % 2 == 0 ? "warrior" : "knight")).ToList();      // CR-1988 (P2036): the variation stays INSIDE the rarity (e5 = 3 + 2 was illegal for health 4 and got a hash-derived 3)

        private static int MaxAttackOf(int attack, int health) { int[] hi = { 2, 3, 4, 6, 7, 9, 12 }; return hi[LegalRarity(attack, health) - 1]; }

        private AdaptiveEnemyHp.Snapshot LiveAuto(int pin, int shuffleSeed)
        {
            if (pin >= 0) PlayerBattleState.SetShuffleSeedForTests(pin); else PlayerBattleState.ClearShuffleSeedForTests();
            var go = new GameObject("AdaptivePinLive") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go);
            BattleController c = go.AddComponent<BattleController>();
            List<Card> p = Deck("p", 4, 6), e = Deck("e", 3, 4);
            c.StartMatch(p, e, PlayerEco, EnemyEco, 1, null, null, AIDifficultyTier.Novice, 22, shuffleSeed);
            c.EnableMirroredEnemySpellsForPvE();
            c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
            AutoFormation.Deploy(c, c.PlayerState);
            Assert.Greater(c.FormationPlacements.Count, 0, "the AUTO formation placed cards");
            return AdaptiveEnemyHp.Capture(c, "1-5", false, p, e, PlayerEco, EnemyEco, 1, null, null, AIDifficultyTier.Novice, AIArchetype.Balanced);
        }

        [TestCase(-1)]
        [TestCase(42)]
        [TestCase(1017)]
        public void TheAutoFormationOfAPinnedOrUnpinnedMatch_IsReplayedByTheDryRun_NoFallbackForPlacement(int pin)
        {
            AdaptiveEnemyHp.Snapshot s = LiveAuto(pin, 11);
            Assert.AreEqual(pin >= 0 ? (int?)pin : null, s.PinnedShuffleSeed, "the snapshot records the pin of the live match");
            AdaptiveEnemyHp.Result r = AdaptiveEnemyHp.Compute(s.WithTarget(12));
            StringAssert.DoesNotContain("could not be replayed", r.Reason, r.ToString());
        }

        [Test]
        public void TheDryRun_RestoresThePin_AndDrawsTheSameHandAsTheLiveMatch()
        {
            AdaptiveEnemyHp.Snapshot s = LiveAuto(77, 11);
            int? before = PlayerBattleState.ShuffleSeedOverride;
            AdaptiveEnemyHp.Compute(s.WithTarget(12));
            Assert.AreEqual(before, PlayerBattleState.ShuffleSeedOverride, "the dry run leaves the static as it found it");
            // the same pinned rule twice gives the same opening hand
            string Hand() { var go = new GameObject("h") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go); BattleController c = go.AddComponent<BattleController>(); c.StartMatch(Deck("p", 4, 6), Deck("e", 3, 4), PlayerEco, EnemyEco, 1, null, null, null, 22, 5); c.DealFormationHand(c.PlayerState); return string.Join(",", c.PlayerState.Hand.Select(x => x.Id)); }
            PlayerBattleState.SetShuffleSeedForTests(77);
            Assert.AreEqual(Hand(), Hand(), "a pinned shuffle is reproducible");
        }
    }
}
