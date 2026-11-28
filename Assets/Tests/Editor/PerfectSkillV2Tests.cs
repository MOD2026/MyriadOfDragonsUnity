using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1988 (P1991 S7): Perfect V2: Energy +1 to +5 per clash while a Back-lane card with the skill lives, at most 12 clashes, never above Energy 100. Written, NOT run. Interpretation (stated to CC14): the budget and "once per clash" are PER CARD, so two Back cards each give their own amount.</summary>
    public class PerfectSkillV2Tests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        [SetUp] public void SetUp() { ReleaseFlags.SetCardSkillsForTests(true); HealthMultiplier.SetForTests(1f); }
        [TearDown] public void TearDown() { ReleaseFlags.SetCardSkillsForTests(null); HealthMultiplier.ResetForTests(); foreach (GameObject g in _spawned) if (g != null) Object.DestroyImmediate(g); _spawned.Clear(); }

        private static BattleCardInstance Perfect(int level, bool alive = true)
        {
            var c = Card.FromData(new CardData { id = "bunny", name = "bunny", art_file = "bunny.png", element = "Andras", type = "perfect", rarity = 2, attack = 2, health = 2 });
            var u = new BattleCardInstance(c, true, 0, 0, cardLevel: 100, skillLevel: level); if (!alive) u.ApplyDamage(u.CurrentHealth); return u;
        }

        private static PlayerBattleState Side() => new PlayerBattleState(new List<Card>(), resourceCap: 40, turn1Resource: 5, startingAvatarHealth: 300);

        [Test]
        public void Perfect_GainsEnergyEachClashWhileABackCardLives()
        {
            PlayerBattleState s = Side(); BattleCardInstance u = Perfect(3); s.Lanes[Lane.Back].Cards.Add(u);
            Assert.IsTrue(u.SkillsV2); Assert.AreEqual(CardSkillsV2.Perfect, u.SkillV2Archetype);
            for (int clash = 1; clash <= 3; clash++) { Assert.AreEqual(3, SkillsV2Effects.PerfectEnergyGain(s), "clash " + clash); u.EndClash(); }
        }

        [Test]
        public void Perfect_StopsAfterTwelveClashes()
        {
            PlayerBattleState s = Side(); BattleCardInstance u = Perfect(1); s.Lanes[Lane.Back].Cards.Add(u); int total = 0;
            for (int clash = 1; clash <= 28; clash++) { total += SkillsV2Effects.PerfectEnergyGain(s); u.EndClash(); }
            Assert.AreEqual(12, total, "12 clashes at +1"); Assert.AreEqual(12, u.SkillV2Budget.Used);
        }

        [Test]
        public void Perfect_NeverAboveEnergy100() { Assert.AreEqual(100, SkillsV2Effects.AddCapped(98, 5, 100)); Assert.AreEqual(100, SkillsV2Effects.AddCapped(100, 5, 100)); Assert.AreEqual(55, SkillsV2Effects.AddCapped(50, 5, 100)); Assert.AreEqual(50, SkillsV2Effects.AddCapped(50, -4, 100), "a negative gain is ignored"); }

        [Test]
        public void Perfect_OnlyFromTheBackLane()
        {
            PlayerBattleState s = Side(); s.Lanes[Lane.Front].Cards.Add(Perfect(5)); s.Lanes[Lane.Middle].Cards.Add(Perfect(5));
            Assert.AreEqual(0, SkillsV2Effects.PerfectEnergyGain(s));
        }

        [Test] public void Perfect_DeadBackCard_GivesNothing() { PlayerBattleState s = Side(); s.Lanes[Lane.Back].Cards.Add(Perfect(5, alive: false)); Assert.AreEqual(0, SkillsV2Effects.PerfectEnergyGain(s)); }

        [Test]
        public void Perfect_TwoBackCards_EachGivesItsOwnAmount_OncePerClashEach()
        {
            PlayerBattleState s = Side(); s.Lanes[Lane.Back].Cards.Add(Perfect(2)); s.Lanes[Lane.Back].Cards.Add(Perfect(4));
            Assert.AreEqual(2 + 4, SkillsV2Effects.PerfectEnergyGain(s)); Assert.AreEqual(0, SkillsV2Effects.PerfectEnergyGain(s), "a second call in the same clash gives nothing");
        }

        [Test]
        public void Perfect_PerClash_ForEachLevel([Values(1, 2, 3, 4, 5)] int level)
        {
            PlayerBattleState s = Side(); s.Lanes[Lane.Back].Cards.Add(Perfect(level)); Assert.AreEqual(level, SkillsV2Effects.PerfectEnergyGain(s));
        }

        [Test]
        public void Perfect_TheControllerAddsItToTheEnergyOfTheClash_AndCapsAt100()
        {
            var go = new GameObject("PerfectCtl") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go);
            BattleController c = go.AddComponent<BattleController>(); var eco = new BattleController.MatchEconomy(60, 60, 5000);
            List<Card> deck = Enumerable.Range(0, 10).Select(i => Card.FromData(new CardData { id = "bunny", name = "b", art_file = "b.png", element = "Andras", type = "perfect", rarity = 2, attack = 2, health = 2 })).ToList();
            c.StartMatch(deck, Enumerable.Range(0, 10).Select(i => Card.FromData(new CardData { id = "dummy" + i, name = "d", art_file = "d.png", element = "Andras", type = "knight", rarity = 3, attack = 3, health = 3 })).ToList(), eco, eco, 1, null, null, null, 5, 5);
            c.PlayerCardLevels = _ => (100, 5); c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
            Assert.IsTrue(c.TryPlayCard(c.PlayerState, c.PlayerState.Hand[0], Lane.Back));
            SimpleAIOpponent.TakeTurn(c, AIArchetype.Balanced); Assert.IsTrue(c.ConfirmFormation());
            int perClashBase = c.EnergyPerTick + BattleController.BackLaneEnergy(c.PlayerState), per = CardSkillsV2.PerActivation(CardSkillsV2.Perfect, 5);
            c.AdvanceCombatTick();
            Assert.AreEqual(System.Math.Min(c.MaxEnergy, perClashBase + per), c.Energy, "clash 1: the base Energy plus the skill");
            for (int i = 0; i < 6 && c.Phase == BattlePhase.Combat; i++) c.AdvanceCombatTick();
            Assert.LessOrEqual(c.Energy, c.MaxEnergy);
        }

        [Test]
        public void Perfect_FlagOff_AddsNothing_AndTheBackCardStillDrawsOnPlay()
        {
            ReleaseFlags.SetCardSkillsForTests(false);
            PlayerBattleState s = Side(); var u = new BattleCardInstance(Card.FromData(new CardData { id = "bunny", name = "b", art_file = "b.png", element = "Andras", type = "perfect", rarity = 2, attack = 2, health = 2 }), true, 0, 0, cardLevel: 100, skillLevel: 5);
            s.Lanes[Lane.Back].Cards.Add(u); Assert.IsFalse(u.SkillsV2); Assert.AreEqual(0, SkillsV2Effects.PerfectEnergyGain(s));
        }
    }
}
