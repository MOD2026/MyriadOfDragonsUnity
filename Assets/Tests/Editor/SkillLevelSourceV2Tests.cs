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
    /// <summary>CR-1988 (P1991 S8): where a unit's skill level comes from: enemy cards use the stage's skill level, the player's cards their own record, a locked skill does nothing, an evolved card is the same, flag off keeps magnitude 1. Written, NOT run.</summary>
    public class SkillLevelSourceV2Tests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        [SetUp] public void SetUp() { ReleaseFlags.SetCardSkillsForTests(true); HealthMultiplier.SetForTests(1f); }
        [TearDown] public void TearDown() { ReleaseFlags.SetCardSkillsForTests(null); HealthMultiplier.ResetForTests(); foreach (GameObject g in _spawned) if (g != null) Object.DestroyImmediate(g); _spawned.Clear(); }

        private static Card Warrior() => Card.FromData(new CardData { id = "warrior", name = "w", art_file = "w.png", element = "Andras", type = "warrior", rarity = 3, attack = 3, health = 3 });
        private static Card Plain(string id) => Card.FromData(new CardData { id = id, name = id, art_file = id + ".png", element = "Andras", type = "knight", rarity = 3, attack = 3, health = 3 });

        private BattleController Controller()
        {
            var go = new GameObject("SkillLevelCtl") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go);
            BattleController c = go.AddComponent<BattleController>(); var eco = new BattleController.MatchEconomy(60, 60, 5000);
            c.StartMatch(Enumerable.Range(0, 10).Select(_ => Warrior()).ToList(), Enumerable.Range(0, 10).Select(_ => Warrior()).ToList(), eco, eco, 1, null, null, null, 5, 5);
            c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState); return c;
        }

        [Test]
        public void EnemyCards_UseTheStageSkillLevel_AlwaysUnlocked()
        {
            BattleController c = Controller(); c.EnemySkillLevel = 4;
            Assert.IsTrue(c.TryPlayCard(c.EnemyState, c.EnemyState.Hand[0], Lane.Front));
            BattleCardInstance u = c.EnemyState.Lanes[Lane.Front].Cards[0];
            Assert.IsTrue(u.SkillsV2, "unlocked although the chapter number is far below the card's unlock level"); Assert.AreEqual(CardSkillsV2.PerActivation(CardSkillsV2.Hex, 4), u.SkillV2PerActivation);
        }

        [Test]
        public void EnemyArrivals_UseTheStageSkillLevel_TooTrickle()
        {
            BattleController c = Controller(); c.EnemySkillLevel = 5;
            foreach (Lane l in new[] { Lane.Front, Lane.Middle, Lane.Back }) c.EnemyState.Lanes[l].Cards.Clear();
            BattleCardInstance u = c.ArriveEnemyUnit(Warrior(), Lane.Middle);
            Assert.IsTrue(u.SkillsV2); Assert.AreEqual(CardSkillsV2.PerActivation(CardSkillsV2.Hex, 5), u.SkillV2PerActivation);
        }

        [Test]
        public void PlayerCards_UseTheirOwnLevels()
        {
            BattleController c = Controller(); c.PlayerCardLevels = id => (100, 2);
            Assert.IsTrue(c.TryPlayCard(c.PlayerState, c.PlayerState.Hand[0], Lane.Front));
            Assert.AreEqual(CardSkillsV2.PerActivation(CardSkillsV2.Hex, 2), c.PlayerState.Lanes[Lane.Front].Cards[0].SkillV2PerActivation);
        }

        [Test]
        public void AnEvolvedCard_HasTheSameSkill_ByCardId()
        {
            Card evolved = Warrior().WithStatBonus(0, 1);
            var plain = new BattleCardInstance(Warrior(), true, 0, 0, cardLevel: 100, skillLevel: 3); var evo = new BattleCardInstance(evolved, true, 0, 0, cardLevel: 100, skillLevel: 3);
            Assert.AreEqual(plain.SkillV2Archetype, evo.SkillV2Archetype); Assert.AreEqual(plain.SkillV2PerActivation, evo.SkillV2PerActivation); Assert.AreEqual(plain.SkillV2Budget.Activations, evo.SkillV2Budget.Activations);
        }

        [Test]
        public void LockedSkill_BelowTheUnlockLevel_DoesNothing()
        {
            int unlock = CardSkillCatalog.UnlockCardLevel("warrior"); Assume.That(unlock > 1, "the warrior unlocks above card level 1");
            var locked = new BattleCardInstance(Warrior(), true, 0, 0, cardLevel: unlock - 1, skillLevel: 5);
            Assert.IsFalse(locked.SkillsV2); Assert.AreEqual(CardTriggerAbility.None, locked.Ability);
            Assert.IsTrue(new BattleCardInstance(Warrior(), true, 0, 0, cardLevel: unlock, skillLevel: 1).SkillsV2);
        }

        [Test]
        public void ACardWithoutAnArchetype_HasNoSkillV2() { var u = new BattleCardInstance(Plain("dummy_wall"), true, 0, 0, cardLevel: 100, skillLevel: 5); Assert.IsFalse(u.SkillsV2); Assert.AreEqual(string.Empty, u.SkillV2Archetype); }

        [Test]
        public void FlagOff_EveryAbilityKeepsMagnitudeOne_AndNoSkillsV2()
        {
            ReleaseFlags.SetCardSkillsForTests(false);
            var u = new BattleCardInstance(Plain("goblin_caster"), true, 0, 0, cardLevel: 100, skillLevel: 5);
            Assert.IsFalse(u.SkillsV2); Assert.AreEqual(1, u.AbilityMagnitude);
        }

        [Test]
        public void SkillLevel_IsClamped_AboveFiveBehavesAsFive() { var u = new BattleCardInstance(Warrior(), true, 0, 0, cardLevel: 100, skillLevel: 9); Assert.AreEqual(CardSkillsV2.PerActivation(CardSkillsV2.Hex, 5), u.SkillV2PerActivation); }
    }
}
