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
    /// <summary>CR-1988 (P1991 S6): Strategist V2: Resource at each OPEN reinforcement window while the unit lives, up to 3 activations, never above the Resource cap; it no longer draws on play (flag on). Written, NOT run.</summary>
    public class StrategistSkillV2Tests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        [SetUp] public void SetUp() { ReleaseFlags.SetCardSkillsForTests(true); HealthMultiplier.SetForTests(1f); }
        [TearDown] public void TearDown() { ReleaseFlags.SetCardSkillsForTests(null); HealthMultiplier.ResetForTests(); foreach (GameObject g in _spawned) if (g != null) Object.DestroyImmediate(g); _spawned.Clear(); }

        private static BattleCardInstance Strategist(int level, bool alive = true)
        {
            var c = Card.FromData(new CardData { id = "dragonqueen", name = "dq", art_file = "dq.png", element = "Andras", type = "strategist", rarity = 7, attack = 7, health = 7 });
            var u = new BattleCardInstance(c, true, 0, 0, cardLevel: 100, skillLevel: level); if (!alive) u.ApplyDamage(u.CurrentHealth); return u;
        }

        private static PlayerBattleState Side(int resource, int cap = 40) => new PlayerBattleState(new List<Card>(), resourceCap: cap, turn1Resource: resource, startingAvatarHealth: 300) { Resource = resource };

        [Test]
        public void Strategist_GainsResourceAtEachOpenWindow_Max2()
        {
            PlayerBattleState s = Side(0); BattleCardInstance u = Strategist(3); s.Lanes[Lane.Back].Cards.Add(u);
            Assert.IsTrue(u.SkillsV2); Assert.AreEqual(CardSkillsV2.Strategist, u.SkillV2Archetype);
            int per = CardSkillsV2.PerActivation(CardSkillsV2.Strategist, 3), total = 0;
            for (int w = 0; w < 5; w++) { total += SkillsV2Effects.ApplyStrategistWindow(s, 4 * (w + 1)); u.EndClash(); }
            Assert.AreEqual(2 * per, total, "two activations (BS P2073), then nothing"); Assert.AreEqual(2, u.SkillV2Budget.Used);
        }

        [Test]
        public void Strategist_NeverAboveTheResourceCap()
        {
            PlayerBattleState s = Side(39, 40); s.Lanes[Lane.Back].Cards.Add(Strategist(5));
            Assert.AreEqual(1, SkillsV2Effects.ApplyStrategistWindow(s, 4)); Assert.AreEqual(40, s.Resource);
            Assert.AreEqual(0, SkillsV2Effects.ApplyStrategistWindow(s, 8), "at the cap: nothing gained"); Assert.AreEqual(40, s.Resource);
        }

        [Test]
        public void Strategist_AtTheCap_SpendsNoActivation() { PlayerBattleState s = Side(40, 40); BattleCardInstance u = Strategist(3); s.Lanes[Lane.Back].Cards.Add(u); SkillsV2Effects.ApplyStrategistWindow(s, 4); Assert.AreEqual(0, u.SkillV2Budget.Used); }

        [Test] public void Strategist_DeadUnit_GainsNothing() { PlayerBattleState s = Side(0); s.Lanes[Lane.Back].Cards.Add(Strategist(5, alive: false)); Assert.AreEqual(0, SkillsV2Effects.ApplyStrategistWindow(s, 4)); Assert.AreEqual(0, s.Resource); }

        [Test]
        public void Strategist_PerWindowAndTotal_MatchTheTable([Values(1, 2, 3, 4, 5)] int level)
        {
            PlayerBattleState s = Side(0, 100); BattleCardInstance u = Strategist(level); s.Lanes[Lane.Back].Cards.Add(u);
            Assert.AreEqual(level, CardSkillsV2.PerActivation(CardSkillsV2.Strategist, level), "+1 to +5 per window");
            for (int w = 1; w <= 4; w++) { SkillsV2Effects.ApplyStrategistWindow(s, 4 * w); u.EndClash(); }
            Assert.AreEqual(CardSkillsV2.TotalFor(CardSkillsV2.Strategist, level), s.Resource, "2 / 4 / 6 / 8 / 10");
        }

        [Test]
        public void Strategist_TwoCards_EachGivesItsOwnAmount_OncePerClashEach()
        {
            PlayerBattleState s = Side(0); s.Lanes[Lane.Back].Cards.Add(Strategist(2)); s.Lanes[Lane.Front].Cards.Add(Strategist(2));
            Assert.AreEqual(4, SkillsV2Effects.ApplyStrategistWindow(s, 4));
        }

        [Test] public void Strategist_OnlyTheStrategistArchetype_AHexCardGivesNothing() { PlayerBattleState s = Side(0); var hex = new BattleCardInstance(Card.FromData(new CardData { id = "warrior", name = "w", art_file = "w.png", element = "Andras", type = "warrior", rarity = 3, attack = 3, health = 3 }), true, 0, 0, cardLevel: 100, skillLevel: 5); s.Lanes[Lane.Front].Cards.Add(hex); Assert.AreEqual(0, SkillsV2Effects.ApplyStrategistWindow(s, 4)); }

        [Test]
        public void Strategist_TheControllerGivesItAtTheOpenWindowsOnly_NotAtOtherClashes()
        {
            var go = new GameObject("StrategistCtl") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go);
            BattleController c = go.AddComponent<BattleController>();
            var eco = new BattleController.MatchEconomy(60, 60, 5000);
            List<Card> deck = Enumerable.Range(0, 10).Select(i => Card.FromData(new CardData { id = "dragonqueen", name = "dq", art_file = "dq.png", element = "Andras", type = "strategist", rarity = 7, attack = 7, health = 7 })).ToList();
            c.StartMatch(deck, Enumerable.Range(0, 10).Select(i => Card.FromData(new CardData { id = "dummy" + i, name = "d", art_file = "d.png", element = "Andras", type = "knight", rarity = 3, attack = 3, health = 3 })).ToList(), eco, eco, 1, null, null, null, 5, 5);
            c.PlayerCardLevels = _ => (100, 3); c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
            Assert.IsTrue(c.TryPlayCard(c.PlayerState, c.PlayerState.Hand[0], Lane.Back));
            SimpleAIOpponent.TakeTurn(c, AIArchetype.Balanced); Assert.IsTrue(c.ConfirmFormation());
            foreach (BattleCardInstance u in c.PlayerState.Lanes.Values.SelectMany(l => l.Cards)) u.BuffMaxHealth(100000);      // CR-1988 (P2108): the Strategist (rarity 7, Health 7 at M = 1) sat in the Back lane opposite an attack-3 enemy and DIED at clash 3 (3 x 3 >= 7), so at clash 4 no living unit gave Resource: expected 3, got 0. The effect needs a living unit; the fixture now keeps it alive
            c.PlayerState.Resource = 0;      // CR-1988 (P2095): the test economy starts with 60 Resource so a rarity-7 card can be PLAYED (it started with 5, TryPlayCard returned false: the failing assertion); the Resource is then zeroed to measure the skill alone
            int per = CardSkillsV2.PerActivation(CardSkillsV2.Strategist, 3);
            for (int t = 1; t <= 3; t++) { c.AdvanceCombatTick(); }
            Assert.AreEqual(0, c.PlayerState.Resource, "clashes 1 to 3: no window, no gain");
            c.AdvanceCombatTick();
            Assert.AreEqual(per, c.PlayerState.Resource, "clash 4 is an open window");
        }

        [Test]
        public void Strategist_NoLongerDrawsOnPlay_WithTheFlagOn_AndTheFlagOffKeepsTheOldDraw()
        {
            int Draws(bool flag)
            {
                ReleaseFlags.SetCardSkillsForTests(flag);
                var go = new GameObject("StrategistDraw") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go);
                BattleController c = go.AddComponent<BattleController>(); var eco = new BattleController.MatchEconomy(60, 60, 300);
                List<Card> deck = Enumerable.Range(0, 16).Select(i => Card.FromData(new CardData { id = "dragonqueen", name = "dq", art_file = "dq.png", element = "Andras", type = "strategist", rarity = 7, attack = 7, health = 7 })).ToList();
                c.StartMatch(deck, Enumerable.Range(0, 16).Select(i => Card.FromData(new CardData { id = "dummy" + i, name = "d", art_file = "d.png", element = "Andras", type = "knight", rarity = 3, attack = 3, health = 3 })).ToList(), eco, eco, 1, null, null, null, 5, 5);
                c.PlayerCardLevels = _ => (100, 3); c.DealFormationHand(c.PlayerState);
                int before = c.PlayerState.DrawPile.Count; Assert.IsTrue(c.TryPlayCard(c.PlayerState, c.PlayerState.Hand[0], Lane.Front)); return before - c.PlayerState.DrawPile.Count;
            }
            Assert.AreEqual(0, Draws(true)); Assert.AreEqual(1, Draws(false));
        }

        // ----- CR-1988 (P2082): two activations, only at the open windows -----

        [Test]
        public void Strategist_TotalOverABattle_NeverExceedsTwoTimesThePerWindowValue([Values(1, 2, 3, 4, 5)] int level)
        {
            PlayerBattleState s = Side(0, 1000); BattleCardInstance u = Strategist(level); s.Lanes[Lane.Back].Cards.Add(u);
            for (int clash = 1; clash <= 28; clash++) { SkillsV2Effects.ApplyStrategistWindow(s, clash); u.EndClash(); }
            Assert.LessOrEqual(s.Resource, 2 * CardSkillsV2.PerActivation(CardSkillsV2.Strategist, level));
            Assert.AreEqual(2, CardSkillsV2.Activations(CardSkillsV2.Strategist), "the data says two, never a third that cannot fire");
        }

        [Test]
        public void Strategist_TheControllerGivesResourceOnlyAtTheOpenWindows_AndAtNoOtherClash()
        {
            var go = new GameObject("StrategistWindows") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go);
            BattleController c = go.AddComponent<BattleController>(); var eco = new BattleController.MatchEconomy(60, 60, 50000);
            List<Card> deck = Enumerable.Range(0, 10).Select(i => Card.FromData(new CardData { id = "dragonqueen", name = "dq", art_file = "dq.png", element = "Andras", type = "strategist", rarity = 7, attack = 7, health = 7 })).ToList();
            c.StartMatch(deck, Enumerable.Range(0, 10).Select(i => Card.FromData(new CardData { id = "dummy" + i, name = "d", art_file = "d.png", element = "Andras", type = "knight", rarity = 3, attack = 3, health = 3 })).ToList(), eco, new BattleController.MatchEconomy(60, 60, 50000), 1, null, null, null, 5, 5);
            c.PlayerCardLevels = _ => (100, 4); c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
            Assert.IsTrue(c.TryPlayCard(c.PlayerState, c.PlayerState.Hand[0], Lane.Back));
            SimpleAIOpponent.TakeTurn(c, AIArchetype.Balanced); Assert.IsTrue(c.ConfirmFormation());
            foreach (BattleCardInstance u in c.PlayerState.Lanes.Values.SelectMany(l => l.Cards)) u.BuffMaxHealth(100000);
            c.PlayerState.Resource = 0; var gainAtClash = new Dictionary<int, int>();
            for (int clash = 1; clash <= 10 && c.Phase == BattlePhase.Combat; clash++) { int before = c.PlayerState.Resource; c.AdvanceCombatTick(); gainAtClash[clash] = c.PlayerState.Resource - before; }
            foreach (var kv in gainAtClash) { if (System.Array.IndexOf(BattleController.ReinforcementTicks, kv.Key) >= 0) Assert.Greater(kv.Value, 0, "an open window gives Resource: clash " + kv.Key); else Assert.AreEqual(0, kv.Value, "no Resource at clash " + kv.Key); }
        }
    }
}
