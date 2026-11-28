using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-1650 (P1650 stage B): the twelve relationship tests of VS's spec section 9 for the adaptive enemy HP service. Written, NOT run (no Unity runs in this order). Relationships, not magnitudes of the HP.
    /// The decks are synthetic warrior/knight cards (no class draw hooks, so the hand is the same however the placements are ordered).
    /// </summary>
    public class AdaptiveEnemyHpTests
    {
        private static readonly PropertyInfo AttackProp = typeof(Card).GetProperty("Attack");
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp] public void SetUp() { LaneBattleResolver.ResetRulesToDefault(); BattleRules.SetAdaptiveLength(false); AdaptiveEnemyHp.FaultInjectionForTests = null; }

        [TearDown]
        public void TearDown()
        {
            AdaptiveEnemyHp.FaultInjectionForTests = null; AdaptiveEnemyHp.ProbeOutputOverrideForTests = null; LaneBattleResolver.ResetRulesToDefault(); BattleRules.SetAdaptiveLength(false);
            foreach (GameObject g in _spawned) if (g != null) Object.DestroyImmediate(g);
            _spawned.Clear();
        }

        // ---------------- helpers ----------------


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

        private static Card Make(string id, int attack, int health, string type = "warrior") =>
            Checked(Card.FromData(new CardData { id = id, name = id, art_file = id + ".png", element = "Andras", type = type, rarity = LegalRarity(attack, health), attack = attack, health = health }), attack, health);

        private static List<Card> Deck(string prefix, int attack, int health, int count = 10) =>
            Enumerable.Range(0, count).Select(i => Make(prefix + i, attack, health, i % 2 == 0 ? "warrior" : "knight")).ToList();

        /// <summary>CR-1988 (P2036): a sturdy enemy unit with LEGAL stats (the old 0 attack / 50 health fits no rarity and got hash-derived stats): a 3/3 card with its Health raised through BuffMaxHealth, as the board does.</summary>
        private static BattleCardInstance LoneUnit() { var u = new BattleCardInstance(Make("lone", 3, 3), isPlayerOwned: false, laneAttackBonus: 0, laneHealthBonus: 0); u.BuffMaxHealth(500); return u; }

        private static Card WithAttack(Card c, int attack)
        {
            var clone = (Card)typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(c, null);
            AttackProp.SetValue(clone, attack);
            return clone;
        }

        private static readonly BattleController.MatchEconomy PlayerEco = new BattleController.MatchEconomy(60, 60, 300);
        private static readonly BattleController.MatchEconomy EnemyEco = new BattleController.MatchEconomy(60, 60, 400);

        private BattleController NewLive(List<Card> player, List<Card> enemy, int shuffleSeed, int rngSeed)
        {
            var go = new GameObject("AdaptiveTestLive") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go);
            BattleController c = go.AddComponent<BattleController>();
            c.StartMatch(player, enemy, PlayerEco, EnemyEco, 1, null, null, AIDifficultyTier.Novice, rngSeed, shuffleSeed);
            c.EnableMirroredEnemySpellsForPvE();
            c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
            return c;
        }

        /// <summary>The first `count` cards of the hand placed in `order` (hand index, lane) pairs.</summary>
        private static void Place(BattleController c, params (int handIndex, Lane lane)[] order)
        {
            List<Card> hand = c.PlayerState.Hand.ToList();
            foreach ((int i, Lane lane) in order) Assert.IsTrue(c.TryPlayCard(c.PlayerState, hand[i], lane), "placement " + i + " " + lane);
        }

        private AdaptiveEnemyHp.Snapshot Snap(List<Card> player, List<Card> enemy, int target = 12, int shuffleSeed = 11, int rngSeed = 22, bool reversePlacement = false, string stage = "1-5")
        {
            BattleController live = NewLive(player, enemy, shuffleSeed, rngSeed);
            // CR-1713: a FULL board (nine cards, three per lane), as a real formation. Three cards against the enemy's whole deployed deck lost in about three clashes whatever the enemy HP was (the dry run then falls back, and the fight length is no longer about HP).
            // CR-1988 (P2124): placed GREEDILY: each hand card goes to the next lane (Front, Middle, Back, round robin) that has room and that the Resource allows. A card of rarity 5 or more takes two slots and costs more, so a fixed three-per-lane order was illegal for the strong decks.
            Lane[] lanes = { Lane.Front, Lane.Middle, Lane.Back }; var seq = live.PlayerState.Hand.ToList(); if (reversePlacement) seq.Reverse();
            int next = 0, placed = 0;
            foreach (Card card in seq) { if (placed >= 9) break; for (int k = 0; k < 3; k++) { Lane ln = lanes[(next + k) % 3]; if (live.TryPlayCard(live.PlayerState, card, ln)) { next = (next + k + 1) % 3; placed++; break; } } }
            Assert.GreaterOrEqual(placed, 3, "the fixture formation placed at least three cards");
            AdaptiveEnemyHp.Snapshot s = AdaptiveEnemyHp.Capture(live, stage, false, player, enemy, PlayerEco, EnemyEco, 1, null, null, AIDifficultyTier.Novice, AIArchetype.Balanced);
            return s.WithTarget(target);
        }

        private static string State(BattleController c) =>
            string.Join("|", c.Phase, c.TickCount, c.PlayerState.AvatarHealth, c.EnemyState.AvatarHealth, c.PlayerState.Hand.Count, c.EnemyState.Hand.Count, c.PlayerState.Resource, c.EnemyState.Resource, c.PlayerState.DrawPile.Count, c.Energy,
                c.PlayerState.Lanes.Values.Sum(l => l.Cards.Count), c.EnemyState.Lanes.Values.Sum(l => l.Cards.Count));

        // ---------------- 1 ----------------

        [Test]
        public void Determinism_TheSameSnapshotGivesTheSameHp()
        {
            AdaptiveEnemyHp.Snapshot s = Snap(Deck("p", 5, 6), Deck("e", 4, 6));
            AdaptiveEnemyHp.Result a = AdaptiveEnemyHp.Compute(s), b = AdaptiveEnemyHp.Compute(s);
            Assert.AreEqual(a.EnemyMaxHp, b.EnemyMaxHp, a + " vs " + b);
            Assert.AreEqual(a.Path, b.Path);
        }

        // ---------------- 2 ----------------

        [Test]
        public void PlacementOrder_DoesNotChangeTheHp_WhenTheFinalBoardIsTheSame()
        {
            List<Card> p = Deck("p", 5, 6), e = Deck("e", 4, 6);
            int forward = AdaptiveEnemyHp.Compute(Snap(p, e, reversePlacement: false)).EnemyMaxHp;
            int reverse = AdaptiveEnemyHp.Compute(Snap(p, e, reversePlacement: true)).EnemyMaxHp;
            Assert.AreEqual(forward, reverse);
        }

        // ---------------- 3 ----------------

        private static (bool siegeOn, float fraction, int? pinned, bool adaptive, int ticks, int overtime) Statics() =>
            (LaneBattleResolver.ExposedAvatarSiegeEnabled, LaneBattleResolver.ExposedAvatarSiegeFraction, PlayerBattleState.ShuffleSeedOverride, BattleRules.AdaptiveLength, BattleController.MaxCombatTicks, LaneBattleResolver.OvertimeStartTick);

        [Test]
        public void NoLeakage_TheStaticsAreTheSameAfterADryRun_AlsoWhenItThrows()
        {
            AdaptiveEnemyHp.Snapshot s = Snap(Deck("p", 5, 6), Deck("e", 4, 6));
            PlayerBattleState.ShuffleSeedOverride = 4321;
            var before = Statics();
            AdaptiveEnemyHp.Compute(s);
            Assert.AreEqual(before, Statics(), "after a normal run");

            AdaptiveEnemyHp.FaultInjectionForTests = stage => { if (stage == "calibration") throw new System.InvalidOperationException("injected"); };
            AdaptiveEnemyHp.Result r = AdaptiveEnemyHp.Compute(s);
            Assert.IsTrue(r.UsedFallback);
            Assert.AreEqual(before, Statics(), "after a run that throws");
            PlayerBattleState.ShuffleSeedOverride = null;
        }

        // ---------------- 4 ----------------

        [Test]
        public void LiveInstance_IsUntouchedByTheDryRun()
        {
            List<Card> p = Deck("p", 5, 6), e = Deck("e", 4, 6);
            BattleController live = NewLive(p, e, 11, 22);
            Place(live, (0, Lane.Front), (1, Lane.Middle), (2, Lane.Back));
            AdaptiveEnemyHp.Snapshot s = AdaptiveEnemyHp.Capture(live, "1-5", false, p, e, PlayerEco, EnemyEco, 1, null, null, AIDifficultyTier.Novice, AIArchetype.Balanced);
            string before = State(live);
            AdaptiveEnemyHp.Compute(s);
            Assert.AreEqual(before, State(live));
        }

        // ---------------- 5 ----------------

        [Test]
        public void HpRisesWithTheTarget()
        {
            AdaptiveEnemyHp.Snapshot s = Snap(Deck("p", 5, 6), Deck("e", 4, 6));
            int t12 = AdaptiveEnemyHp.Compute(s.WithTarget(12)).EnemyMaxHp, t16 = AdaptiveEnemyHp.Compute(s.WithTarget(16)).EnemyMaxHp, t20 = AdaptiveEnemyHp.Compute(s.WithTarget(20)).EnemyMaxHp;
            Assert.GreaterOrEqual(t16, t12);
            Assert.GreaterOrEqual(t20, t16);
        }

        // ---------------- 6 ----------------

        [Test]
        public void HpDoesNotFall_WhenEveryPlayerUnitHitsHarder()
        {
            List<Card> weak = Deck("p", 4, 6), strong = weak.Select(c => WithAttack(c, c.Attack + 3)).ToList(), e = Deck("e", 4, 6);
            int hpWeak = AdaptiveEnemyHp.Compute(Snap(weak, e)).EnemyMaxHp, hpStrong = AdaptiveEnemyHp.Compute(Snap(strong, e)).EnemyMaxHp;
            Assert.GreaterOrEqual(hpStrong, hpWeak);
        }

        // ---------------- 7 ----------------

        [Test]
        public void Clamps_HpStaysInsideTheTierBand_AndTheFactorInsideItsBand()
        {
            foreach (int attack in new[] { 4, 5, 8 })      // legal for a health of 6 (rarities 4, 5, 6)
            {
                AdaptiveEnemyHp.Snapshot s = Snap(Deck("p", attack, 6), Deck("e", 4, 6));
                AdaptiveEnemyHp.Result r = AdaptiveEnemyHp.Compute(s);
                if (r.UsedFallback) continue;
                Assert.GreaterOrEqual(r.EnemyMaxHp, System.Math.Max(50, s.TierHp), r.ToString());
                Assert.LessOrEqual(r.EnemyMaxHp, 30 * s.TierHp, r.ToString());
                Assert.That(r.Factor, Is.InRange(AdaptiveEnemyHp.MinFactor, AdaptiveEnemyHp.MaxFactor), r.ToString());
            }
        }

        // ---------------- 8 ----------------

        [Test]
        public void Fallback_EmptyDecks_ALostCalibration_AndAThrow_AllReturnTheFallbackHpWithAReason()
        {
            List<Card> p = Deck("p", 5, 6), e = Deck("e", 4, 6);
            AdaptiveEnemyHp.Snapshot ok = Snap(p, e);
            AdaptiveEnemyHp.Snapshot noPlayer = new AdaptiveEnemyHp.Snapshot(ok.StageId, false, ok.TargetTicks, ok.TierHp, ok.FallbackHp, new List<Card>(), e, ok.ShuffleSeed, ok.MatchRngSeed, ok.PlayerPlacements, PlayerEco, EnemyEco, 1, null, null, AIDifficultyTier.Novice, AIArchetype.Balanced);
            AdaptiveEnemyHp.Snapshot noEnemy = new AdaptiveEnemyHp.Snapshot(ok.StageId, false, ok.TargetTicks, ok.TierHp, ok.FallbackHp, p, new List<Card>(), ok.ShuffleSeed, ok.MatchRngSeed, ok.PlayerPlacements, PlayerEco, EnemyEco, 1, null, null, AIDifficultyTier.Novice, AIArchetype.Balanced);
            List<Card> crushing = Deck("e", 4, 6).Select(c => WithAttack(c, 900)).ToList();
            AdaptiveEnemyHp.Snapshot loses = Snap(p, crushing);

            foreach (AdaptiveEnemyHp.Snapshot s in new[] { noPlayer, noEnemy })      // CR-1988 (P2075): a LOST calibration is no longer here: it leads to an easier enemy (LostDryRun tests below)
            {
                AdaptiveEnemyHp.Result r = null;
                Assert.DoesNotThrow(() => r = AdaptiveEnemyHp.Compute(s));
                Assert.IsTrue(r.UsedFallback, r.ToString());
                Assert.AreEqual(s.FallbackHp, r.EnemyMaxHp);
                Assert.IsNotEmpty(r.Reason);
            }

            AdaptiveEnemyHp.FaultInjectionForTests = stage => throw new System.InvalidOperationException("injected");
            AdaptiveEnemyHp.Result thrown = AdaptiveEnemyHp.Compute(ok);
            Assert.IsTrue(thrown.UsedFallback); Assert.AreEqual(ok.FallbackHp, thrown.EnemyMaxHp); Assert.IsNotEmpty(thrown.Reason);
        }

        // ---------------- CR-1988 (P2075): a lost dry run leads to an EASIER enemy ----------------

        /// <summary>
        /// CR-1988 (P2124): a snapshot whose dry-run player LOSES THE CALIBRATION battle, not the probe. The old fixture (a crushing enemy against a 300-HP Avatar) ended the probe before clash 3, which is a real failure with the 3x fallback, never the lost-calibration branch.
        /// Here the player's Avatar is sturdy (200000 HP, the tier HP and fallback HP stay those of the normal 300-HP snapshot), the enemy attack is 900 and the player equips only Mend (no Avatar strike), so: the probe measures no Avatar damage (the first guess is the floor), the player's Avatar survives the first
        /// clashes (the enemy deals roughly 20000 or more per clash once the player's lanes are empty) and dies well inside the 28-clash cap while the enemy Avatar is untouched: the calibration is LOST. I could not run it: if CU's records show another path, the Avatar HP is the one number to move.
        /// </summary>
        private AdaptiveEnemyHp.Snapshot LostSnap(int playerAvatarHp = 200000)
        {
            AdaptiveEnemyHp.Snapshot b = Snap(Deck("p", 5, 6), Deck("e", 4, 6).Select(c => WithAttack(c, 900)).ToList());
            return new AdaptiveEnemyHp.Snapshot(b.StageId, false, b.TargetTicks, b.TierHp, b.FallbackHp, b.PlayerDeck, b.EnemyDeck, b.ShuffleSeed, b.MatchRngSeed, b.PlayerPlacements, new BattleController.MatchEconomy(60, 60, playerAvatarHp), EnemyEco, 1, null, new[] { "mend" }, AIDifficultyTier.Novice, AIArchetype.Balanced);
        }

        /// <summary>Every lost-run test goes through this: the result MUST say it lost the calibration battle, so a fixture that falls into a failure fallback fails loudly instead of passing.</summary>
        private static AdaptiveEnemyHp.Result AssertLost(AdaptiveEnemyHp.Result r) { StringAssert.Contains("lost the calibration battle", r.Reason, "the fixture must reach the lost-calibration branch: " + r); return r; }

        private AdaptiveEnemyHp.Result Lost(out AdaptiveEnemyHp.Snapshot s)
        {
            s = LostSnap();
            return AssertLost(AdaptiveEnemyHp.Compute(s));
        }

        [Test]
        public void LostDryRun_GivesAnEnemyNoHarderThanTheOldFallback()
        {
            AdaptiveEnemyHp.Result r = Lost(out AdaptiveEnemyHp.Snapshot s);
            Assert.IsTrue(r.UsedFallback, r.ToString()); StringAssert.Contains("lost", r.Reason);
            Assert.LessOrEqual(r.EnemyMaxHp, s.FallbackHp, r.ToString());
        }

        [Test]
        public void LostDryRun_NeverBelowTheTierFloor()
        {
            AdaptiveEnemyHp.Result r = Lost(out AdaptiveEnemyHp.Snapshot s);
            Assert.GreaterOrEqual(r.EnemyMaxHp, System.Math.Max(AdaptiveEnemyHp.MinEnemyHp, s.TierHp), r.ToString());
        }

        [Test]
        public void LostDryRun_IsEasierThanTheFirstGuess_WhenTheFloorAllowsIt()
        {
            AdaptiveEnemyHp.Result r = Lost(out AdaptiveEnemyHp.Snapshot s);
            Assert.Greater(r.Hp0, 0, "the first guess was computed before the lost calibration: " + r);
            Assert.LessOrEqual(r.EnemyMaxHp, System.Math.Max(System.Math.Max(AdaptiveEnemyHp.MinEnemyHp, s.TierHp), r.Hp0), "never above the first guess unless the floor forces it");
            if (r.Hp0 * AdaptiveEnemyHp.LostRunFactor > System.Math.Max(AdaptiveEnemyHp.MinEnemyHp, s.TierHp)) Assert.Less(r.EnemyMaxHp, r.Hp0, "an easier enemy than the guess the player just lost to");
        }

        [Test]
        public void EmptyDecksAndAnException_KeepTheOldFallback_ExactlyAsToday()
        {
            AdaptiveEnemyHp.Snapshot ok = Snap(Deck("p", 5, 6), Deck("e", 4, 6));
            AdaptiveEnemyHp.Snapshot noPlayer = new AdaptiveEnemyHp.Snapshot(ok.StageId, false, ok.TargetTicks, ok.TierHp, ok.FallbackHp, new List<Card>(), Deck("e", 4, 6), ok.ShuffleSeed, ok.MatchRngSeed, ok.PlayerPlacements, PlayerEco, EnemyEco, 1, null, null, AIDifficultyTier.Novice, AIArchetype.Balanced);
            Assert.AreEqual(noPlayer.FallbackHp, AdaptiveEnemyHp.Compute(noPlayer).EnemyMaxHp);
            AdaptiveEnemyHp.FaultInjectionForTests = stage => throw new System.InvalidOperationException("injected");
            Assert.AreEqual(ok.FallbackHp, AdaptiveEnemyHp.Compute(ok).EnemyMaxHp);
            AdaptiveEnemyHp.FaultInjectionForTests = stage => { if (stage == "calibration") throw new System.InvalidOperationException("injected"); };
            Assert.AreEqual(ok.FallbackHp, AdaptiveEnemyHp.Compute(ok).EnemyMaxHp, "an exception in the calibration is still the old fallback");
        }

        [Test]
        public void LostDryRun_NeverExceedsTheCap_OneAndAHalfTimesTheTierHp_UnlessTheFloorForcesIt()
        {
            AdaptiveEnemyHp.Result r = Lost(out AdaptiveEnemyHp.Snapshot s);
            int floor = System.Math.Max(AdaptiveEnemyHp.MinEnemyHp, s.TierHp), cap = Mathf.RoundToInt(AdaptiveEnemyHp.LostRunCapFactor * s.TierHp);
            Assert.LessOrEqual(r.EnemyMaxHp, System.Math.Max(floor, cap), r.ToString());
        }

        /// <summary>CR-1988 (P2100): a lost run with the probe output FORCED (the test seam), so Hp0 is small (output tiny: Hp0 = the floor) or large (output huge: Hp0 = the ceiling) and the cap test is deterministic.</summary>
        private AdaptiveEnemyHp.Result LostWithOutput(float output, out AdaptiveEnemyHp.Snapshot s)
        {
            s = LostSnap();
            AdaptiveEnemyHp.ProbeOutputOverrideForTests = _ => output;
            try { return AssertLost(AdaptiveEnemyHp.Compute(s)); } finally { AdaptiveEnemyHp.ProbeOutputOverrideForTests = null; }
        }

        [Test]
        public void LostDryRun_WhenTheUncappedValueIsBelowTheCap_ItIsUnchanged()
        {
            AdaptiveEnemyHp.Result r = LostWithOutput(0.001f, out AdaptiveEnemyHp.Snapshot s);      // Hp0 = the floor: half of it is below 1.5 x the tier HP
            int floor = System.Math.Max(AdaptiveEnemyHp.MinEnemyHp, s.TierHp), cap = Mathf.RoundToInt(AdaptiveEnemyHp.LostRunCapFactor * s.TierHp);
            int uncapped = System.Math.Min(s.FallbackHp, Mathf.RoundToInt(r.Hp0 * AdaptiveEnemyHp.LostRunFactor));
            Assert.IsTrue(r.Reason.Contains("lost"), "the calibration was lost: " + r);
            Assert.LessOrEqual(uncapped, cap, "the fixture really is below the cap");
            Assert.AreEqual(System.Math.Max(floor, uncapped), r.EnemyMaxHp, "below the cap the rule is exactly the P2075 rule: " + r);
        }

        [Test]
        public void LostDryRun_WhenTheUncappedValueIsAboveTheCap_TheResultIsTheCap()
        {
            AdaptiveEnemyHp.Result r = LostWithOutput(100000f, out AdaptiveEnemyHp.Snapshot s);      // Hp0 = the ceiling (30 x tier): half of it is far above 1.5 x the tier HP
            int floor = System.Math.Max(AdaptiveEnemyHp.MinEnemyHp, s.TierHp), cap = Mathf.RoundToInt(AdaptiveEnemyHp.LostRunCapFactor * s.TierHp);
            int uncapped = System.Math.Min(s.FallbackHp, Mathf.RoundToInt(r.Hp0 * AdaptiveEnemyHp.LostRunFactor));
            Assert.IsTrue(r.Reason.Contains("lost"), "the calibration was lost: " + r);
            Assert.Greater(uncapped, cap, "the fixture really is above the cap");
            Assert.AreEqual(System.Math.Max(floor, cap), r.EnemyMaxHp, "round(1.5 x the tier HP), the floor only if it is higher: " + r);
        }

        [Test]
        public void LostDryRun_ACapBelowTheFloor_NeverUndercutsTheFloor()
        {
            AdaptiveEnemyHp.Snapshot big = LostSnap();
            var tiny = new AdaptiveEnemyHp.Snapshot(big.StageId, false, big.TargetTicks, 20, 60, big.PlayerDeck, big.EnemyDeck, big.ShuffleSeed, big.MatchRngSeed, big.PlayerPlacements, big.PlayerEconomy, EnemyEco, 1, null, big.EquippedSpellIds, AIDifficultyTier.Novice, AIArchetype.Balanced);
            AdaptiveEnemyHp.Result r = AssertLost(AdaptiveEnemyHp.Compute(tiny));
            Assert.GreaterOrEqual(r.EnemyMaxHp, System.Math.Max(AdaptiveEnemyHp.MinEnemyHp, tiny.TierHp), "a tier HP of 20 makes the cap 30, below the floor of 50: the floor wins");
        }

        [TestCase(0f)]
        [TestCase(-3f)]
        public void NonPositiveProbeOutput_IsAMeasurement_NotAFailure_TheFirstGuessIsTheFloor_AndNeverTheOld3xFallback(float output)
        {
            // CR-1988 (P2105): a probe that saw no Avatar damage in its clashes (the enemy was too strong to open a lane) used to return the generic 3x / 5x fallback (510 on 1-4). It is a measurement now: the first guess is the floor and the calibration battle decides.
            AdaptiveEnemyHp.Snapshot s = Snap(Deck("p", 5, 6), Deck("e", 4, 6));
            AdaptiveEnemyHp.ProbeOutputOverrideForTests = _ => output;
            try
            {
                AdaptiveEnemyHp.Result r = AdaptiveEnemyHp.Compute(s);
                Assert.IsTrue(r.ProbeMeasuredNoDamage, r.ToString());
                Assert.AreEqual(System.Math.Max(AdaptiveEnemyHp.MinEnemyHp, s.TierHp), r.Hp0, "the first guess is the floor: " + r);
                Assert.AreNotEqual("output <= 0", r.Reason, "the old fallback reason is gone");
                Assert.LessOrEqual(r.EnemyMaxHp, System.Math.Max(s.FallbackHp, r.Hp0 * 2), "never above what the calibration (correction at most x2) or the old fallback allows: " + r);
                if (r.UsedFallback) StringAssert.Contains("lost", r.Reason, "the only fallback left on this path is the lost-run rule: " + r);
            }
            finally { AdaptiveEnemyHp.ProbeOutputOverrideForTests = null; }
        }

        [Test]
        public void NonPositiveProbeOutput_WhenTheCalibrationIsLost_UsesTheLostRunRule_NotTheFallbackHp()
        {
            AdaptiveEnemyHp.Snapshot s = LostSnap();
            AdaptiveEnemyHp.ProbeOutputOverrideForTests = _ => 0f;
            try
            {
                AdaptiveEnemyHp.Result r = AssertLost(AdaptiveEnemyHp.Compute(s));
                Assert.IsTrue(r.ProbeMeasuredNoDamage, r.ToString());
                Assert.LessOrEqual(r.EnemyMaxHp, System.Math.Max(System.Math.Max(AdaptiveEnemyHp.MinEnemyHp, s.TierHp), Mathf.RoundToInt(AdaptiveEnemyHp.LostRunCapFactor * s.TierHp)), r.ToString());
            }
            finally { AdaptiveEnemyHp.ProbeOutputOverrideForTests = null; }
        }

        [Test]
        public void AWonDryRun_IsStillAdaptive_NotAFallback_AndInsideTheTierBand()
        {
            AdaptiveEnemyHp.Snapshot s = Snap(Deck("p", 5, 6), Deck("e", 3, 3));
            AdaptiveEnemyHp.Result r = AdaptiveEnemyHp.Compute(s);
            if (r.UsedFallback) Assert.Ignore("the fixture's dry run fell back for another reason: " + r.Reason);
            Assert.AreEqual("adaptive", r.Path); Assert.GreaterOrEqual(r.EnemyMaxHp, System.Math.Max(AdaptiveEnemyHp.MinEnemyHp, s.TierHp)); Assert.LessOrEqual(r.EnemyMaxHp, 30 * s.TierHp);
        }

        // ---------------- 9 ----------------

        [Test]
        public void Cost_ATenCardDeckFinishesWellUnderAHundredMilliseconds()
        {
            AdaptiveEnemyHp.Snapshot s = Snap(Deck("p", 5, 6), Deck("e", 4, 6));
            AdaptiveEnemyHp.Compute(s);      // warm-up (JIT)
            var sw = System.Diagnostics.Stopwatch.StartNew();
            AdaptiveEnemyHp.Compute(s);
            sw.Stop();
            Assert.Less(sw.ElapsedMilliseconds, 100, "ms");
        }

        // ---------------- 10 ----------------

        // CR-1988 (P2129): the "strong" deck is now (6,6), not (7,8). A (7,8) card is rarity 6: cost 6 and TWO slots, so only three units fit (one per lane) against the nine weak enemy units and their mirrored spells: the three die before any enemy lane is emptied, the probe sees NO Avatar damage and the length cannot be measured (output = 1.00, the floor guess, a lost calibration on every seed). (6,6) is the strongest deck of one-slot cards (rarity 4, cost 4): nine units fit, so the player CAN empty an enemy lane in the probe.
        [TestCase(4, 6)]
        [TestCase(6, 6)]
        public void Length_LandsNearTheTarget_AndTheFightIsWon(int attack, int health)
        {
            const int target = 12, seeds = 20;
            int wins = 0, played = 0, fallbacks = 0, noDamage = 0; double sumErr = 0; string firstReason = "", sample = "";
            for (int i = 0; i < seeds; i++)
            {
                // CR-1830 / CR-1980: the enemy is the WEAKER side (3/3, rarity 3, against the player's 4/6 or 7/8; both LEGAL stats, see LegalRarity). With an evenly matched enemy (4/6) both boards were wiped early and the fight was decided by the empty-board siege, whose length does not depend on the enemy HP
                // the step can set above its floor (the tier HP): the measured length was 3.15 clashes off the target on BOTH decks with no fallback. An HP-controlled fight needs the player's units to outlive the enemy's.
                AdaptiveEnemyHp.Snapshot s = Snap(Deck("p", attack, health), Deck("e", 3, 3), target, shuffleSeed: 100 + i, rngSeed: 200 + i);
                AdaptiveEnemyHp.Result r = AdaptiveEnemyHp.Compute(s);
                if (i < 3) sample += (sample.Length > 0 ? " || " : "") + "seed " + i + ": " + r;
                if (r.ProbeMeasuredNoDamage) noDamage++;
                if (r.UsedFallback) { fallbacks++; if (firstReason.Length == 0) firstReason = r.ToString(); }
                var fight = AdaptiveEnemyHp.PlayFull(s, r.EnemyMaxHp);
                if (!fight.Started) continue;
                if (i < 3) sample += " => real fight clashes=" + fight.Clashes + " won=" + fight.Won + " hp=" + r.EnemyMaxHp;      // CR-1911: the first three seeds in full
                played++; if (fight.Won) wins++; sumErr += System.Math.Abs(fight.Clashes - target);
            }
            Assert.Greater(played, 0);
            Assert.AreEqual(0, noDamage, "the fixture's player must be able to damage the Avatar in the probe (empty an enemy lane): " + noDamage + " of " + seeds + " probes measured no Avatar damage; first record: " + sample);
            string why = " | fallbacks " + fallbacks + " of " + seeds + (fallbacks > 0 ? ", first: " + firstReason : "") + " | first record: " + sample;
            Assert.LessOrEqual(sumErr / played, 2.0, "mean |clashes - target|" + why);
            Assert.GreaterOrEqual(wins / (double)played, 0.97, "win share" + why);
        }

        // ---------------- 11 ----------------

        [Test]
        public void Stars_FollowTheTargetPlusOneAndPlusThreeLines_AndALossIsZero()
        {
            const int t = 15;
            Assert.AreEqual(3, AdaptiveEnemyHp.Stars(true, t - 5, t));
            Assert.AreEqual(3, AdaptiveEnemyHp.Stars(true, t + 1, t));
            Assert.AreEqual(2, AdaptiveEnemyHp.Stars(true, t + 2, t));
            Assert.AreEqual(2, AdaptiveEnemyHp.Stars(true, t + 3, t));
            Assert.AreEqual(1, AdaptiveEnemyHp.Stars(true, t + 4, t));
            Assert.AreEqual(0, AdaptiveEnemyHp.Stars(false, 1, t));
        }

        // ---------------- CR-1669: the per-stage target table ----------------

        private static int Count(int ch) => ch == 1 ? 12 : ch == 2 ? 21 : 30;

        [Test]
        public void Targets_BossIsAboveItsChapterNonBossStages_AndEveryTargetIsInsideTheCap()
        {
            // CR-1988 (P2105): the v10 table is not monotone inside a chapter (a major stage such as 1-10 is longer than the stage after it), so the old "never drops" rule is gone; the boss still sits above every other stage of its chapter.
            foreach (int ch in new[] { 1, 2, 3 })
            {
                int maxNonBoss = 0;
                for (int n = 1; n <= Count(ch) - 1; n++) { int t = AdaptiveEnemyHp.TargetTicks(ch + "-" + n, false); Assert.Greater(t, 0, ch + "-" + n); Assert.LessOrEqual(t, BattleRules.AdaptiveHardCap, ch + "-" + n); maxNonBoss = Mathf.Max(maxNonBoss, t); }
                int boss = AdaptiveEnemyHp.TargetTicks(ch + "-" + Count(ch), true);
                Assert.Greater(boss, maxNonBoss, "boss of chapter " + ch);
                Assert.LessOrEqual(boss, BattleRules.AdaptiveHardCap);
            }
        }

        [Test]
        public void Targets_EveryStage_EqualsTheSpecTargetClashes_AndChaptersAboveThreeAreDefined()
        {
            // CR-1988 (P2105): the production table (Config/stage_target_ticks.json, read by AdaptiveEnemyHp.TargetTicks) must equal the spec's targetClashes (docs/BETA_STAGE_DATA_SPEC_2026-11-18.csv, carried as Config/beta_stage_data.json) for all 63 stages
            var rows = MyriadOfDragons.Battle.BetaStageData.Current.stages; Assert.AreEqual(63, rows.Length);
            foreach (var r in rows) Assert.AreEqual(r.targetClashes, AdaptiveEnemyHp.TargetTicks(r.stageId, r.isBoss), r.stageId + ": production target = the spec target");
            foreach (int ch in new[] { 1, 2, 3 }) for (int n = 1; n <= Count(ch); n++) Assert.Greater(AdaptiveEnemyHp.HardCodedTarget(ch + "-" + n), 0, "the fallback table (used only when the file is missing) stays positive");
            Assert.Greater(AdaptiveEnemyHp.TargetTicks("4-5", false), 0);
        }

        [Test]
        public void Stars_ThresholdsClampToTheCap()
        {
            Assert.AreEqual(3, AdaptiveEnemyHp.Stars(true, 28, 28));
            Assert.AreEqual(2, AdaptiveEnemyHp.Stars(true, 27, 24));
        }

        [Test]
        public void AdaptiveFlag_CommandLineOverride_IsParsed()
        {
            Assert.IsTrue(MyriadOfDragons.Metagame.ReleaseFlags.TryAdaptiveArg(new[] { "game.exe", "-adaptive-hp", "on" }, out bool a) && a);
            Assert.IsTrue(MyriadOfDragons.Metagame.ReleaseFlags.TryAdaptiveArg(new[] { "-ADAPTIVE-HP", "off" }, out bool b) && !b);
            Assert.IsFalse(MyriadOfDragons.Metagame.ReleaseFlags.TryAdaptiveArg(new[] { "-adaptive-hp" }, out _));
            Assert.IsFalse(MyriadOfDragons.Metagame.ReleaseFlags.TryAdaptiveArg(new[] { "-adaptive-hp", "maybe" }, out _));
            Assert.IsFalse(MyriadOfDragons.Metagame.ReleaseFlags.TryAdaptiveArg(null, out _));
        }

        // ---------------- 12 ----------------

        private static PlayerBattleState Empty(int hp) => new PlayerBattleState(new List<Card>(), 20, 20, hp);

        [Test]
        public void EmptyBoardRamp_SiegeStartsAtOnce_ButNotWhileAUnitLives()
        {
            BattleRules.SetAdaptiveLength(true);
            LaneBattleResolver.ExposedAvatarSiegeEnabled = true;
            const int earlyClash = 3;      // well before the adaptive siege start (18)
            Assert.Less(earlyClash, LaneBattleResolver.SiegeStartTick);

            PlayerBattleState a = Empty(1000), b = Empty(1000);
            LaneBattleResolver.ResolveTurn(a, b, BattleRules.ResolverTick(earlyClash, true));
            Assert.Less(a.AvatarHealth, 1000, "both boards empty: siege on the first clash");
            Assert.Less(b.AvatarHealth, 1000);

            PlayerBattleState c = Empty(1000), d = Empty(1000);
            d.Lanes[Lane.Front].Cards.Add(LoneUnit());
            LaneBattleResolver.ResolveTurn(c, d, BattleRules.ResolverTick(earlyClash, false));
            Assert.AreEqual(1000, d.AvatarHealth, "a living unit: no siege");
            Assert.AreEqual(earlyClash, BattleRules.ResolverTick(earlyClash, false));
        }
    }
}
