using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2413 (BS P2399-P2409): Battle V2 phase C3, the Back lane's Resource. Relationships under the V2 profile: income only while a Back-lane card lives, none once the last one dies, a total per side (not per card), the fraction carried and
    /// floored for deployment, never above the Resource cap, both sides, and the classic rules unchanged (the Back lane still pays Energy there).
    /// </summary>
    public class BattleV2ResourceTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private Card _card;

        [SetUp] public void SetUp() { Reset(); _card = Card.FromData(new CardData { id = "v2_res_card_" + System.Guid.NewGuid().ToString("N"), name = "V2 Resource Card", art_file = "x.png", element = "Andras", type = "warrior", rarity = 1 }); }
        [TearDown] public void TearDown() { Reset(); foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go); _spawned.Clear(); }
        private static void Reset() { BattleRulesTestIsolation.Reset(); BattleRules.SetV2(false); BattleRules.SetAdaptiveLength(false); BattleRules.SetV2Scalars(1f, 1f); BattleRules.SetBackLaneResourcePerClash(BattleRules.V2BackLaneResourcePerClashDefault); LaneBattleResolver.ResetRulesToDefault(); }

        private BattleController CombatMatch()
        {
            var go = new GameObject("BattleV2ResourceTests_Controller"); _spawned.Add(go);
            BattleController controller = go.AddComponent<BattleController>();
            var economy = new BattleController.MatchEconomy(20, 5, 100000);
            controller.StartMatch(new List<Card> { _card }, new List<Card> { _card }, economy, economy, equippedSpellIds: new[] { "firestorm" });
            controller.DealFormationHand(controller.PlayerState); controller.DealFormationHand(controller.EnemyState);
            Assert.IsTrue(controller.TryPlayCard(controller.PlayerState, controller.PlayerState.Hand.First(), Lane.Front), "Setup: a legal placement");
            Assert.IsTrue(controller.ConfirmFormation(), "Setup: the formation locks");
            return controller;
        }

        /// <summary>A sturdy unit straight into a Back lane (it survives the clashes of these tests).</summary>
        private BattleCardInstance AddBack(PlayerBattleState side)
        {
            var unit = new BattleCardInstance(_card, side == null, 0, 1000);
            side.Lanes[Lane.Back].Cards.Add(unit);
            return unit;
        }

        private static void Clear(PlayerBattleState side) { foreach (BattleCardInstance u in side.Lanes[Lane.Back].Cards) u.ApplyDamage(100000); }

        [Test]
        public void UnderV2_ASideEarnsTheBackLaneResourceAtTheEndOfAClash_OnlyWhileABackCardLives()
        {
            BattleRules.SetV2(true);
            BattleController controller = CombatMatch();
            Clear(controller.PlayerState); Clear(controller.EnemyState);
            Assert.AreEqual(0f, controller.PlayerBackLaneIncome, "no Back card, no income");
            int before = controller.PlayerState.Resource;
            controller.AdvanceCombatTick();
            Assert.AreEqual(before, controller.PlayerState.Resource, "no income without a living Back card");

            BattleCardInstance back = AddBack(controller.PlayerState);
            Assert.AreEqual(BattleRules.BackLaneResourcePerClash, controller.PlayerBackLaneIncome);
            before = controller.PlayerState.Resource;
            controller.AdvanceCombatTick();
            Assert.AreEqual(before + (int)BattleRules.BackLaneResourcePerClash, controller.PlayerState.Resource, "the Back lane paid at the end of the clash");

            back.ApplyDamage(100000);
            Assert.AreEqual(0f, controller.PlayerBackLaneIncome, "the last Back card died: zero");
            before = controller.PlayerState.Resource;
            controller.AdvanceCombatTick();
            Assert.AreEqual(before, controller.PlayerState.Resource);
        }

        [Test]
        public void TheIncomeIsATotalPerSide_NotPerBackCard()
        {
            BattleRules.SetV2(true);
            BattleController controller = CombatMatch();
            Clear(controller.PlayerState);
            AddBack(controller.PlayerState); AddBack(controller.PlayerState); AddBack(controller.PlayerState);
            Assert.AreEqual(BattleRules.BackLaneResourcePerClash, controller.PlayerBackLaneIncome, "three Back cards pay the same as one");
            int before = controller.PlayerState.Resource;
            controller.AdvanceCombatTick();
            Assert.AreEqual(before + (int)BattleRules.BackLaneResourcePerClash, controller.PlayerState.Resource);
        }

        [Test]
        public void TheMirroredEnemy_EarnsTheSameWay()
        {
            BattleRules.SetV2(true);
            BattleController controller = CombatMatch();
            Clear(controller.EnemyState);
            Assert.AreEqual(0f, controller.EnemyBackLaneIncome);
            AddBack(controller.EnemyState);
            Assert.AreEqual(BattleRules.BackLaneResourcePerClash, controller.EnemyBackLaneIncome);
            int before = controller.EnemyState.Resource;
            controller.AdvanceCombatTick();
            Assert.AreEqual(before + (int)BattleRules.BackLaneResourcePerClash, controller.EnemyState.Resource);
        }

        [Test]
        public void TheFraction_IsCarriedInternally_AndOnlyTheWholePartIsSpendable()
        {
            BattleRules.SetV2(true); BattleRules.SetBackLaneResourcePerClash(0.5f);
            BattleController controller = CombatMatch();
            Clear(controller.PlayerState); AddBack(controller.PlayerState);
            int start = controller.PlayerState.Resource; double exactStart = controller.PlayerResourceExact;
            controller.AdvanceCombatTick();
            Assert.AreEqual(start, controller.PlayerState.Resource, "half a Resource is not spendable yet");
            Assert.AreEqual(exactStart + 0.5, controller.PlayerResourceExact, 1e-6, "but it is carried");
            controller.AdvanceCombatTick();
            Assert.AreEqual(start + 1, controller.PlayerState.Resource, "two half clashes make one whole Resource");

            BattleRules.SetBackLaneResourcePerClash(1.5f);
            var side = new PlayerBattleState(new List<Card>(), 20, 5, 100);
            Assert.AreEqual(1, side.AddResourceIncome(1.5f)); Assert.AreEqual(2, side.AddResourceIncome(1.5f), "1.5 + 0.5 carried = 2"); Assert.AreEqual(1, side.AddResourceIncome(1.5f));
            Assert.AreEqual(side.Resource, (int)System.Math.Floor(side.ResourceExact), "Resource is always the floor of the exact pool");
        }

        [Test]
        public void TheIncome_NeverPassesTheRealResourceCap_AndAFullPoolDropsTheFraction()
        {
            BattleRules.SetV2(true); BattleRules.SetBackLaneResourcePerClash(1.5f);
            BattleController controller = CombatMatch();
            Clear(controller.PlayerState); AddBack(controller.PlayerState);
            controller.PlayerState.Resource = controller.PlayerState.ResourceCap - 1;
            controller.AdvanceCombatTick();
            Assert.AreEqual(controller.PlayerState.ResourceCap, controller.PlayerState.Resource, "filled to the cap");
            controller.AdvanceCombatTick();
            Assert.LessOrEqual(controller.PlayerState.Resource, controller.PlayerState.ResourceCap, "never above it");
            Assert.AreEqual(0.0, controller.PlayerState.ResourceFraction, 1e-9, "a full pool carries no fraction");
            Assert.AreEqual(2, new PlayerBattleState(new List<Card>(), 20, 5, 100) { Resource = 18 }.AddResourceCapped(99), "capped adds stop at the cap");
        }

        [Test]
        public void UnderV2_TheBackLaneNoLongerPaysEnergy_AndTheClassicRulesStillDo()
        {
            BattleRules.SetV2(true);
            BattleController v2 = CombatMatch();
            AddBack(v2.PlayerState); v2.AdvanceCombatTick();
            Assert.AreEqual(0, v2.Energy, "no Energy under V2, from the Back lane or anywhere");

            Reset();
            BattleController classic = CombatMatch();
            AddBack(classic.PlayerState);
            Assert.AreEqual(0f, classic.PlayerBackLaneIncome, "no Resource income outside V2");
            int resourceBefore = classic.PlayerState.Resource, energyBefore = classic.Energy;
            classic.AdvanceCombatTick();
            Assert.AreEqual(resourceBefore, classic.PlayerState.Resource, "the classic Back lane pays no Resource");
            Assert.GreaterOrEqual(classic.Energy - energyBefore, classic.EnergyPerTick + BattleController.BackLaneEnergyPerCard, "the classic Back lane still pays Energy");
        }

        [Test]
        public void ThePerfectSkill_GrantsTwoResourcePerValidTrigger_AtMostTwoPerSidePerBattle_NeverAboveTheCap_EachSideItsOwn()
        {
            Assert.AreEqual(2, BattleRules.V2PerfectResourcePerTrigger); Assert.AreEqual(2, BattleRules.V2PerfectResourcePerSidePerBattle);
            var side = new PlayerBattleState(new List<Card>(), 20, 5, 100);
            int before = side.Resource;
            Assert.AreEqual(0, SkillsV2Effects.PerfectResourceGrant(side, 0), "no valid trigger, nothing");
            Assert.AreEqual(2, SkillsV2Effects.PerfectResourceGrant(side, 1), "+2 for a valid trigger");
            Assert.AreEqual(before + 2, side.Resource);
            Assert.AreEqual(0, SkillsV2Effects.PerfectResourceGrant(side, 3), "the per-side-per-battle maximum is spent: once per side per battle");
            Assert.AreEqual(before + 2, side.Resource); Assert.AreEqual(2, side.PerfectResourceGranted);

            var many = new PlayerBattleState(new List<Card>(), 20, 5, 100);
            Assert.AreEqual(2, SkillsV2Effects.PerfectResourceGrant(many, 5), "several triggers at once still give at most +2");
            var other = new PlayerBattleState(new List<Card>(), 20, 5, 100);
            Assert.AreEqual(2, SkillsV2Effects.PerfectResourceGrant(other, 1), "the other side has its own counter");

            var nearCap = new PlayerBattleState(new List<Card>(), 20, 5, 100) { Resource = 19 };
            Assert.AreEqual(1, SkillsV2Effects.PerfectResourceGrant(nearCap, 1), "never above the Resource cap");
            Assert.AreEqual(nearCap.ResourceCap, nearCap.Resource);
            Assert.AreEqual(0, SkillsV2Effects.PerfectResourceGrant(nearCap, 1), "a full pool takes nothing");
            Assert.LessOrEqual(nearCap.PerfectResourceGranted, BattleRules.V2PerfectResourcePerSidePerBattle);
        }

        [Test]
        public void ThePerfectSkillStep_UsesTheFixedResourceGrantUnderV2_AndTheOldEnergyGainOutsideIt()
        {
            string source = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "Scripts/Battle/BattleController.cs"));
            int pool = source.IndexOf("private void ApplySkillsV2PoolEffects", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(pool, 0);
            string body = source.Substring(pool, 2200);
            int v2Grant = body.IndexOf("PerfectResourceGrant(PlayerState", System.StringComparison.Ordinal), classic = body.IndexOf("Energy = SkillsV2Effects.AddCapped(Energy, SkillsV2Effects.PerfectEnergyGain", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(v2Grant, 0, "the V2 branch grants the fixed Resource"); Assert.GreaterOrEqual(classic, 0, "the classic Energy gain is still there"); Assert.Less(v2Grant, classic, "the V2 branch returns before the classic line");
            Assert.IsFalse(body.Substring(0, classic).Contains("PerfectEnergyGain"), "the old amount is no longer used under V2");
        }
    }
}
