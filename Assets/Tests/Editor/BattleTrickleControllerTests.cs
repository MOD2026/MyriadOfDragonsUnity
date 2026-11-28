using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1988 (r6 step 4b): the controller side of the enemy trickle (ArriveEnemyUnit, the AdvanceCombatTick hook, StartMatch reset) and the adaptive snapshot field. Written, NOT run.</summary>
    public class BattleTrickleControllerTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private static readonly BattleController.MatchEconomy PlayerEco = new BattleController.MatchEconomy(60, 60, 5000), EnemyEco = new BattleController.MatchEconomy(60, 60, 5000);

        [SetUp] public void SetUp() { PlayerBattleState.SetShuffleSeedForTests(5); HealthMultiplier.SetForTests(1f); }
        [TearDown] public void TearDown() { PlayerBattleState.ClearShuffleSeedForTests(); HealthMultiplier.ResetForTests(); foreach (GameObject g in _spawned) if (g != null) Object.DestroyImmediate(g); _spawned.Clear(); }

        private static Card Make(string id, string type = "knight") => Card.FromData(new CardData { id = id, name = id, art_file = id + ".png", element = "Andras", type = type, rarity = 3, attack = 3, health = 3 });
        private static List<Card> Deck(string prefix) => Enumerable.Range(0, 10).Select(i => Make(prefix + i, i % 2 == 0 ? "warrior" : "knight")).ToList();

        private BattleController Fight()
        {
            var go = new GameObject("TrickleCtl") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go);
            BattleController c = go.AddComponent<BattleController>();
            c.StartMatch(Deck("p"), Deck("e"), PlayerEco, EnemyEco, 1, null, null, AIDifficultyTier.Novice, 22, 11);
            c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
            AutoFormation.Deploy(c, c.PlayerState);
            SimpleAIOpponent.TakeTurn(c, AIArchetype.Balanced);
            Assert.IsTrue(c.ConfirmFormation());
            c.TrickleCardResolver = id => Make(id);
            return c;
        }

        private static TrickleSchedule At(int clash, params string[] ids) => new TrickleSchedule { StageId = "t", Waves = new[] { new TrickleWaveDef { Clash = clash, Arrivals = ids.Select(i => new TrickleArrivalDef { CardId = i }).ToArray() } } };

        [Test]
        public void ArriveEnemyUnit_CostsNoResource()
        {
            BattleController c = Fight(); int res = c.EnemyState.Resource, hand = c.EnemyState.Hand.Count;
            foreach (Lane l in new[] { Lane.Front, Lane.Middle, Lane.Back }) c.EnemyState.Lanes[l].Cards.Clear();
            Assert.IsNotNull(c.ArriveEnemyUnit(Make("a1"), Lane.Back));
            Assert.AreEqual(res, c.EnemyState.Resource); Assert.AreEqual(hand, c.EnemyState.Hand.Count);
        }

        [Test]
        public void ArriveEnemyUnit_AppliesTheLaneBonuses()
        {
            BattleController c = Fight(); foreach (Lane l in new[] { Lane.Front, Lane.Middle, Lane.Back }) c.EnemyState.Lanes[l].Cards.Clear();
            Card card = Make("a2");
            Assert.AreEqual(card.Attack + BattleController.FrontLaneAttackBonus, c.ArriveEnemyUnit(card, Lane.Front).Attack);
            Assert.AreEqual(card.Health + BattleController.MiddleLaneHealthBonus, c.ArriveEnemyUnit(Make("a3"), Lane.Middle).MaxHealth);
            BattleCardInstance back = c.ArriveEnemyUnit(Make("a4"), Lane.Back); Assert.AreEqual(card.Attack, back.Attack); Assert.AreEqual(card.Health, back.MaxHealth);
        }

        [Test]
        public void ArriveEnemyUnit_RunsNoClassHook_AndDoesNotRecomputeSynergy()
        {
            BattleController c = Fight(); foreach (Lane l in new[] { Lane.Front, Lane.Middle, Lane.Back }) c.EnemyState.Lanes[l].Cards.Clear();
            var syn = c.EnemySynergy; int res = c.EnemyState.Resource, hand = c.EnemyState.Hand.Count, draw = c.EnemyState.DrawPile.Count;
            c.ArriveEnemyUnit(Make("s1", "strategist"), Lane.Back); c.ArriveEnemyUnit(Make("p1", "perfect"), Lane.Back);
            Assert.AreEqual(res, c.EnemyState.Resource, "a Strategist arrival gains no Resource"); Assert.AreEqual(hand, c.EnemyState.Hand.Count); Assert.AreEqual(draw, c.EnemyState.DrawPile.Count);
            Assert.AreEqual(syn.AttackBonus, c.EnemySynergy.AttackBonus); Assert.AreEqual(syn.HealthBonus, c.EnemySynergy.HealthBonus);
        }

        [Test]
        public void ArriveEnemyUnit_RaisesOnEnemyArrival_AndRefusesAFullLane()
        {
            BattleController c = Fight(); foreach (Lane l in new[] { Lane.Front, Lane.Middle, Lane.Back }) c.EnemyState.Lanes[l].Cards.Clear();
            Lane seen = Lane.Front; BattleCardInstance got = null; c.OnEnemyArrival += (u, l) => { got = u; seen = l; };
            BattleCardInstance u1 = c.ArriveEnemyUnit(Make("a5"), Lane.Middle);
            Assert.AreSame(u1, got); Assert.AreEqual(Lane.Middle, seen);
            c.ArriveEnemyUnit(Make("a6"), Lane.Middle); c.ArriveEnemyUnit(Make("a7"), Lane.Middle);
            Assert.IsNull(c.ArriveEnemyUnit(Make("a8"), Lane.Middle), "the lane has three units: no room");
        }

        [Test]
        public void AdvanceCombatTick_AnArrivalFightsInTheClashItArrivesFor()
        {
            BattleController c = Fight(); foreach (Lane l in new[] { Lane.Front, Lane.Middle, Lane.Back }) c.EnemyState.Lanes[l].Cards.Clear();
            c.SetTrickleSchedule(At(1, "arr1")); int tickSeen = -1; c.OnEnemyArrival += (u, l) => tickSeen = c.TickCount;
            c.AdvanceCombatTick();
            Assert.AreEqual(1, tickSeen, "the arrival happens in clash 1, before its resolution");
            Assert.AreEqual(1, c.TrickleApplied); Assert.AreEqual(0, c.TrickleDropped);
        }

        [Test]
        public void AdvanceCombatTick_WithoutASchedule_IsIdenticalToToday()
        {
            string Run(bool setEmpty) { BattleController c = Fight(); if (setEmpty) c.SetTrickleSchedule(new TrickleSchedule()); var o = new List<int>(); while (c.Phase == BattlePhase.Combat && c.TickCount < 12) { c.AdvanceCombatTick(); o.Add(c.PlayerState.AvatarHealth * 100000 + c.EnemyState.AvatarHealth); } return string.Join(",", o); }
            Assert.AreEqual(Run(false), Run(true));
        }

        [Test]
        public void StartMatch_ResetsTheTrickleState()
        {
            BattleController c = Fight(); foreach (Lane l in new[] { Lane.Front, Lane.Middle, Lane.Back }) c.EnemyState.Lanes[l].Cards.Clear();      // CR-1988 (P2124): the AI had filled the enemy lanes, so the arrival was deferred, not applied
            c.SetTrickleSchedule(At(1, "arr2")); c.AdvanceCombatTick(); Assert.AreEqual(1, c.TrickleApplied);
            PlayerBattleState.SetShuffleSeedForTests(5);
            c.StartMatch(Deck("p"), Deck("e"), PlayerEco, EnemyEco, 1, null, null, AIDifficultyTier.Novice, 22, 11);
            Assert.IsTrue(c.TrickleSchedule.IsEmpty); Assert.AreEqual(0, c.TrickleApplied); Assert.AreEqual(0, c.TrickleDropped);
            // the cursors of the boss second wave are reset too: dirty them through the private state, start another match, read them again
            System.Reflection.FieldInfo f = typeof(BattleController).GetField("_trickleState", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); Assert.IsNotNull(f);
            var st = (TrickleState)f.GetValue(c); st.NextWave = 2; st.SecondStart = 5; st.NextSecondWave = 1;
            PlayerBattleState.SetShuffleSeedForTests(5);
            c.StartMatch(Deck("p"), Deck("e"), PlayerEco, EnemyEco, 1, null, null, AIDifficultyTier.Novice, 22, 11);
            var fresh = (TrickleState)f.GetValue(c);
            Assert.AreEqual(0, fresh.NextWave); Assert.AreEqual(0, fresh.SecondStart, "SecondStart is reset"); Assert.AreEqual(0, fresh.NextSecondWave, "NextSecondWave is reset"); Assert.AreEqual(0, fresh.Deferred.Count);
        }

        [Test]
        public void ABoardThatNeverFreesASlot_DoesNotStallTheMatch()
        {
            BattleController c = Fight();
            foreach (Lane l in new[] { Lane.Front, Lane.Middle, Lane.Back }) { c.EnemyState.Lanes[l].Cards.Clear(); for (int i = 0; i < 3; i++) c.EnemyState.Lanes[l].Cards.Add(new BattleCardInstance(Make("w" + l + i), false, 0, 0)); }
            foreach (BattleCardInstance u in c.EnemyState.Lanes.Values.SelectMany(l => l.Cards)) u.BuffMaxHealth(100000);
            c.SetTrickleSchedule(At(1, "x1", "x2"));
            int guard = 0; while (c.Phase == BattlePhase.Combat && guard++ < 40) c.AdvanceCombatTick();
            Assert.Less(guard, 40, "the match ends by its own cap");
            Assert.AreEqual(0, c.TrickleApplied); Assert.AreEqual(2, c.TrickleDropped, "the two cards were deferred and then dropped, never stuck");
        }

        // ----- adaptive (D1 = A) -----

        [Test]
        public void Snapshot_CarriesTheTrickleStageId()
        {
            BattleController c = Fight(); c.SetTrickleSchedule(new TrickleSchedule { StageId = "1-5", Waves = At(4, "z").Waves });
            AdaptiveEnemyHp.Snapshot s = AdaptiveEnemyHp.Capture(c, "1-5", false, Deck("p"), Deck("e"), PlayerEco, EnemyEco, 1, null, null, AIDifficultyTier.Novice, AIArchetype.Balanced);
            Assert.AreEqual("1-5", s.TrickleStageId);
            Assert.AreEqual("1-5", s.WithTarget(9).TrickleStageId, "a retargeted snapshot keeps it");
            Assert.AreEqual(string.Empty, AdaptiveEnemyHp.Capture(Fight(), "1-5", false, Deck("p"), Deck("e"), PlayerEco, EnemyEco, 1, null, null, AIDifficultyTier.Novice, AIArchetype.Balanced).TrickleStageId, "no schedule = empty");
        }

        [Test]
        public void Compute_WithASchedule_IsDeterministic_AndKeepsTheSnapshotFrozen()
        {
            EnemyTrickle.SetFileTextForTests("{\"stages\":[{\"stageId\":\"1-5\",\"waves\":[{\"clash\":4,\"arrivals\":[{\"cardId\":\"e3\",\"lanes\":[]}]}]}]}");
            try
            {
                BattleController c = Fight(); c.SetTrickleSchedule(EnemyTrickle.ForStage("1-5")); c.TrickleCardResolver = id => Make(id);
                AdaptiveEnemyHp.Snapshot s = AdaptiveEnemyHp.Capture(c, "1-5", false, Deck("p"), Deck("e"), PlayerEco, EnemyEco, 1, null, null, AIDifficultyTier.Novice, AIArchetype.Balanced).WithTarget(10);
                AdaptiveEnemyHp.Result a = AdaptiveEnemyHp.Compute(s), b = AdaptiveEnemyHp.Compute(s);
                Assert.AreEqual(a.EnemyMaxHp, b.EnemyMaxHp); Assert.AreEqual(a.Path, b.Path);
                c.AdvanceCombatTick(); c.AdvanceCombatTick();
                Assert.AreEqual("1-5", s.TrickleStageId, "the snapshot does not change with the live match");
            }
            finally { EnemyTrickle.ResetCacheForTests(); }
        }
    }
}
