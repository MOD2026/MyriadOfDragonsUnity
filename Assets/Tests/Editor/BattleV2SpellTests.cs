using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2411 (BS P2399-P2409): Battle V2 phase C2, cooldown-only spells. Relationships under the V2 profile: no Energy is needed to cast, the cooldown table is honoured, one cast per side per clash, the first cast is after clash 1,
    /// one Avatar strike per side per battle capped at 75% of the target's maximum HP, mastery is defined but inactive, the five re-timed unlocks, and the loadout rule (one slot, never auto-filled). The classic rules are asserted unchanged.
    /// </summary>
    public class BattleV2SpellTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp] public void SetUp() { Reset(); }
        [TearDown] public void TearDown() { Reset(); foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go); _spawned.Clear(); }
        private static void Reset() { BattleRulesTestIsolation.Reset(); BattleRules.SetV2(false); BattleRules.SetAdaptiveLength(false); BattleRules.SetV2Scalars(1f, 1f); ReleaseFlags.SetBattleV2ForTests(null); LaneBattleResolver.ResetRulesToDefault(); }

        private BattleController CombatMatch(int enemyHp, params string[] spellIds)
        {
            var go = new GameObject("BattleV2SpellTests_Controller"); _spawned.Add(go);
            BattleController controller = go.AddComponent<BattleController>();
            Card card = Card.FromData(new CardData { id = "v2_spell_card_" + System.Guid.NewGuid().ToString("N"), name = "V2 Spell Card", art_file = "x.png", element = "Andras", type = "warrior", rarity = 1 });
            var playerEconomy = new BattleController.MatchEconomy(20, 20, 100000);
            var enemyEconomy = new BattleController.MatchEconomy(20, 20, enemyHp);
            controller.StartMatch(new List<Card> { card }, new List<Card> { card }, playerEconomy, enemyEconomy, equippedSpellIds: spellIds);
            controller.DealFormationHand(controller.PlayerState); controller.DealFormationHand(controller.EnemyState);
            Assert.IsTrue(controller.TryPlayCard(controller.PlayerState, controller.PlayerState.Hand.First(), Lane.Front), "Setup: a legal placement");
            Assert.IsTrue(controller.ConfirmFormation(), "Setup: the formation locks");
            return controller;
        }

        // ---------- the table ----------

        [Test]
        public void TheCooldownTable_CoversEveryCatalogSpell_InClashes_NeverBelowTheMinimum_AndStrikesAreTheLongest()
        {
            List<AvatarSpell> catalog = AvatarSpell.CreateCatalog();
            Assert.AreEqual(36, catalog.Count);
            foreach (AvatarSpell spell in catalog)
            {
                Assert.IsTrue(SpellCooldowns.TryGet(spell.Id, out int clashes), spell.Id + " is in the table");
                Assert.GreaterOrEqual(clashes, SpellCooldowns.MinimumClashes, spell.Id);
            }
            int longestOrdinary = catalog.Where(s => s.Effect != SpellEffect.AvatarStrike).Max(s => SpellCooldowns.Table[s.Id]);
            foreach (AvatarSpell strike in catalog.Where(s => s.Effect == SpellEffect.AvatarStrike))
                Assert.GreaterOrEqual(SpellCooldowns.Table[strike.Id], longestOrdinary, strike.Id + ": a strike never recharges faster than an ordinary spell");
            Assert.Less(SpellCooldowns.Table["sun_lance"], SpellCooldowns.Table["blood_price"]); Assert.Less(SpellCooldowns.Table["blood_price"], SpellCooldowns.Table["divine_bolt"]);
            Assert.Less(SpellCooldowns.Table["divine_bolt"], SpellCooldowns.Table["stone_judgment"]); Assert.Less(SpellCooldowns.Table["stone_judgment"], SpellCooldowns.Table["celestial_verdict"]);
        }

        [Test]
        public void TheMastery_IsDefinedAndTested_ButInactiveInTheBetaWindow_AndNeverGoesBelowSeven()
        {
            Assert.IsFalse(SpellCooldowns.MasteryEnabled, "inactive: the data is ready");
            AvatarSpell firestorm = AvatarSpell.CreateCatalog().First(s => s.Id == "firestorm");
            Assert.AreEqual(SpellCooldowns.Table["firestorm"], SpellCooldowns.ClashesFor(firestorm, 100), "mastery changes nothing while it is disabled");
            Assert.AreEqual(17, SpellCooldowns.WithMastery(17, 69));
            Assert.AreEqual(16, SpellCooldowns.WithMastery(17, 70)); Assert.AreEqual(15, SpellCooldowns.WithMastery(17, 85)); Assert.AreEqual(14, SpellCooldowns.WithMastery(17, 100));
            Assert.AreEqual(14, SpellCooldowns.WithMastery(14, 70), "level 70 only touches a base of 17 or more");
            Assert.AreEqual(13, SpellCooldowns.WithMastery(14, 85), "level 85 touches 10 or more");
            Assert.AreEqual(9, SpellCooldowns.WithMastery(10, 85)); Assert.AreEqual(8, SpellCooldowns.WithMastery(10, 100));
            Assert.AreEqual(7, SpellCooldowns.WithMastery(7, 100), "a base of 7 is already the minimum");
            foreach (int baseClashes in SpellCooldowns.Table.Values) foreach (int level in new[] { 0, 70, 85, 100 })
                Assert.GreaterOrEqual(SpellCooldowns.WithMastery(baseClashes, level), SpellCooldowns.MinimumClashes);
        }

        // ---------- the casting rules under V2 ----------

        [Test]
        public void UnderV2_ASpellNeedsNoEnergy_NoEnergyPoolRuns_AndTheFirstCastIsAfterClashOne()
        {
            BattleRules.SetV2(true);
            BattleController controller = CombatMatch(100000, "firestorm");
            Assert.AreEqual(0, controller.Energy);
            Assert.IsFalse(controller.TryCastSpell(0, Lane.Front, out _), "not before clash 1 has resolved");
            controller.AdvanceCombatTick();
            Assert.AreEqual(1, controller.TickCount);
            Assert.AreEqual(0, controller.Energy, "no Energy pool under V2");
            Assert.IsTrue(SpellAffordability.IsCastable(controller.Spellbook[0], controller.Energy, controller.TickCount), "castable with no Energy");
            Assert.IsTrue(controller.TryCastSpell(0, Lane.Front, out _), "cast with no Energy");
            Assert.AreEqual(0, controller.Energy, "nothing was spent");
            controller.SetEnergyForTests(100); Assert.AreEqual(0, controller.Energy, "the tutorial Energy setter is neutral under V2");
        }

        [Test]
        public void TheClassicRules_StillRunTheEnergyPool_AndStillChargeTheCost()
        {
            BattleController controller = CombatMatch(100000, "firestorm");
            controller.AdvanceCombatTick();
            Assert.Greater(controller.Energy, 0, "the classic Energy pool runs");
            int guard = 0; while (controller.Energy < controller.Spellbook[0].EnergyCost && guard++ < 10) controller.AdvanceCombatTick();      // one clash gives 18 Energy; the spell costs more: wait until it is affordable
            Assert.GreaterOrEqual(controller.Energy, controller.Spellbook[0].EnergyCost, "the pool filled to the cost");
            int before = controller.Energy;
            Assert.IsTrue(controller.TryCastSpell(0, Lane.Front, out _));
            Assert.Less(controller.Energy, before, "the classic cast pays Energy");
        }

        [Test]
        public void UnderV2_TheCooldownIsTheTableValueInClashes_AndIsHonoured()
        {
            BattleRules.SetV2(true);
            BattleController controller = CombatMatch(100000, "firestorm");
            controller.AdvanceCombatTick();
            Assert.IsTrue(controller.TryCastSpell(0, Lane.Front, out _));
            AvatarSpell spell = controller.Spellbook[0];
            Assert.AreEqual(SpellCooldowns.Table["firestorm"], spell.CooldownRemaining, "the cast puts it on the table cooldown");
            int castTick = controller.TickCount, guard = 0;
            while (!spell.IsOffCooldown && guard++ < 60) { Assert.IsFalse(controller.TryCastSpell(0, Lane.Front, out _), "not castable while cooling down"); controller.AdvanceCombatTick(); }
            Assert.AreEqual(SpellCooldowns.Table["firestorm"], controller.TickCount - castTick, "castable again exactly the cooldown in clashes later");
            Assert.IsTrue(controller.TryCastSpell(0, Lane.Front, out _));
        }

        [Test]
        public void UnderV2_OneSpellPerSidePerClash_TheOtherWaitsForTheNextClash()
        {
            BattleRules.SetV2(true);
            BattleController controller = CombatMatch(100000, "firestorm", "mend");
            controller.AdvanceCombatTick();
            Assert.IsTrue(controller.TryCastSpell(0, Lane.Front, out _));
            Assert.IsFalse(controller.TryCastSpell(1, Lane.Front, out _), "the global lock: one cast per clash");
            controller.AdvanceCombatTick();
            Assert.IsTrue(controller.TryCastSpell(1, Lane.Front, out _), "the next clash it is open");
        }

        [Test]
        public void UnderV2_OneAvatarStrikePerSidePerBattle_AndItsDamageIsCappedAtSeventyFivePercentOfTheTargetsMaxHp()
        {
            BattleRules.SetV2(true);
            BattleController controller = CombatMatch(100, "divine_bolt", "sun_lance");      // strikes of 100 and 75 against an Avatar of 100
            while (controller.TickCount < BattleController.MinimumCombatTickForAvatarStrike) controller.AdvanceCombatTick();
            controller.EnemyState.AvatarStrikeDamageTaken = 40;      // strikes may already have taken 40 of the 75 the cap allows
            int before = controller.EnemyState.AvatarHealth, roomBefore = controller.EnemyState.AvatarStrikeRoomLeft;
            Assert.AreEqual(100 * BattleRules.V2StrikeCapPercent / 100 - 40, roomBefore, "the cap is 75% of the target's maximum HP, less what strikes already did");
            Assert.IsTrue(controller.TryCastSpell(0, Lane.Front, out int dealt));
            Assert.AreEqual(System.Math.Min(System.Math.Min(100, before), roomBefore), dealt, "a strike takes the least of its magnitude, the Avatar's remaining HP (clashes may have hurt it already) and the room the cap leaves");
            Assert.LessOrEqual(dealt, roomBefore, "never past the cap");
            Assert.AreEqual(before - dealt, controller.EnemyState.AvatarHealth);
            controller.AdvanceCombatTick();
            Assert.IsFalse(controller.TryCastSpell(1, Lane.Front, out _), "the second strike of the battle is refused");
            Assert.AreEqual(1, controller.PlayerState.AvatarStrikesCast);
        }

        [Test]
        public void AStrikeOnAFullAvatar_TakesExactlySeventyFivePercentOfItsMaxHp_UnderV2_AndTheWholeStrikeOutsideIt()
        {
            AvatarSpell bolt = AvatarSpell.CreateCatalog().First(s => s.Id == "divine_bolt");      // magnitude 100
            BattleRules.SetV2(true);
            var caster = new PlayerBattleState(new List<Card>(), 20, 20, 1000); var target = new PlayerBattleState(new List<Card>(), 20, 20, 100);
            Assert.AreEqual(75, bolt.Cast(caster, target, Lane.Front), "75% of a 100 HP Avatar");
            Assert.AreEqual(25, target.AvatarHealth); Assert.AreEqual(75, target.AvatarStrikeDamageTaken); Assert.AreEqual(1, caster.AvatarStrikesCast); Assert.AreEqual(0, target.AvatarStrikeRoomLeft);
            BattleRules.SetV2(false);
            var classicTarget = new PlayerBattleState(new List<Card>(), 20, 20, 100);
            Assert.AreEqual(100, bolt.Cast(new PlayerBattleState(new List<Card>(), 20, 20, 1000), classicTarget, Lane.Front), "the classic strike is not capped");
        }

        [Test]
        public void TheStrikeCap_IsSeventyFivePercentOfMaxHp_ForTheNamedAvatarSizes()
        {
            foreach ((int max, int cap) in new[] { (200, 150), (360, 270), (2000, 1500) })
                Assert.AreEqual(cap, new PlayerBattleState(new List<Card>(), 20, 20, max).AvatarStrikeRoomLeft, "max HP " + max);
            var side = new PlayerBattleState(new List<Card>(), 20, 20, 200);
            side.AvatarStrikeDamageTaken = 100; Assert.AreEqual(50, side.AvatarStrikeRoomLeft, "what strikes already did is deducted"); side.AvatarStrikeDamageTaken = 999; Assert.AreEqual(0, side.AvatarStrikeRoomLeft);
        }

        [Test]
        public void UnderV2_TheMirroredEnemy_FollowsTheSameRules_NoEnergy_AfterClashOne_OneStrike()
        {
            BattleRules.SetV2(true);
            // The test calls TryCastEnemySpell itself, so the AI caster stays OFF (BattleController.AdvanceCombatTick runs AISpellCaster.TryCastDuringCombatTick when mirrored spells are enabled: its gate roll is random (MatchRngSeed is a fresh Guid
            // unless a seed is given) and on clash 1 it could already have cast Firestorm, leaving it cooling and the enemy's one cast of the clash spent: the direct cast below was then refused, in a random share of runs).
            BattleController controller = CombatMatch(100000, "firestorm", "divine_bolt");
            Assert.IsFalse(controller.MirroredEnemySpellsEnabled, "the AI caster is off: only the direct casts of this test happen");
            Assert.IsTrue(controller.EnemySpellbook.Count > 0);
            int strikeIndex = controller.EnemySpellbook.FindIndex(s => s.Effect == SpellEffect.AvatarStrike), ordinaryIndex = controller.EnemySpellbook.FindIndex(s => s.Effect != SpellEffect.AvatarStrike);
            Assert.GreaterOrEqual(ordinaryIndex, 0);
            Assert.AreEqual(0, controller.EnemyEnergy);
            Assert.IsFalse(controller.TryCastEnemySpell(ordinaryIndex, Lane.Front, out _), "not before clash 1 has resolved");
            controller.AdvanceCombatTick();
            Assert.AreEqual(0, controller.EnemyEnergy, "no Energy pool for the enemy either");
            Assert.IsTrue(controller.TryCastEnemySpell(ordinaryIndex, Lane.Front, out _), "cast with no Energy");
            if (strikeIndex >= 0)
            {
                while (controller.TickCount < BattleController.MinimumCombatTickForAvatarStrike) controller.AdvanceCombatTick();
                Assert.IsTrue(controller.TryCastEnemySpell(strikeIndex, Lane.Front, out _), "the enemy's one strike");
                controller.AdvanceCombatTick();
                controller.EnemySpellbook[strikeIndex].RollbackCooldown(0);
                Assert.IsFalse(controller.TryCastEnemySpell(strikeIndex, Lane.Front, out _), "no second strike for the enemy");
            }
        }

        // ---------- unlocks and the loadout ----------

        [Test]
        public void TheFiveRetimedUnlocks_AreStagesUnderV2_AndTheOldRulesWhenTheFlagIsOff()
        {
            List<AvatarSpell> catalog = AvatarSpell.CreateCatalog();
            AvatarSpell Spell(string id) => catalog.First(s => s.Id == id);
            var retimed = new Dictionary<string, string> { { "ember_wave", "1-2" }, { "rallying_gale", "1-6" }, { "cleansing_root", "1-12" }, { "oracle_sight", "2-8" }, { "titan_seal", "3-3" } };
            ReleaseFlags.SetBattleV2ForTests(false);
            foreach (string id in retimed.Keys) Assert.IsFalse(SpellUnlockResolver.IsUnlocked(Spell(id), 1, new List<string> { retimed[id] }), id + ": the classic rule is a level, not this stage");
            Assert.IsTrue(SpellUnlockResolver.IsUnlocked(Spell("ember_wave"), 5, null), "classic: Avatar level 5");
            ReleaseFlags.SetBattleV2ForTests(true);
            foreach (KeyValuePair<string, string> row in retimed)
            {
                Assert.IsTrue(SpellUnlockResolver.IsUnlocked(Spell(row.Key), 1, new List<string> { row.Value }), row.Key + " unlocks at stage " + row.Value);
                Assert.IsFalse(SpellUnlockResolver.IsUnlocked(Spell(row.Key), 99, new List<string>()), row.Key + " is no longer a level unlock");
                StringAssert.Contains(row.Value, SpellUnlockResolver.UnlockRequirementLabel(Spell(row.Key)));
            }
            Assert.IsTrue(SpellUnlockResolver.IsUnlocked(Spell("stone_judgment"), 12, null), "Stone Judgment stays Avatar 12");
            Assert.IsTrue(SpellUnlockResolver.IsUnlocked(Spell("blood_price"), 18, null), "Blood Price stays Avatar 18");
            Assert.IsTrue(SpellUnlockResolver.IsUnlocked(Spell("divine_bolt"), 1, null), "Divine Bolt stays a starter");
            Assert.IsTrue(SpellUnlockResolver.IsUnlocked(Spell("ember_wave"), 1, new List<string> { "1-2" }) && SpellUnlockResolver.IsUnlocked(Spell("cinder_lash"), 1, new List<string> { "1-2" }), "several spells may unlock at one stage");
        }

        [Test]
        public void UnderV2_ANewPlayerEquipsFirestormOnly_DivineBoltIsOwnedNotEquipped_AndTheFd01SlotIsNeverAutoFilled()
        {
            ReleaseFlags.SetBattleV2ForTests(true);
            var profile = new PlayerProfile { avatarLevel = 1 };
            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);
            CollectionAssert.AreEqual(new[] { "firestorm" }, profile.equippedSpellIds, "one equipped spell: Firestorm");
            CollectionAssert.Contains(profile.ownedSpellIds, "divine_bolt");
            CollectionAssert.DoesNotContain(profile.equippedSpellIds, "divine_bolt");
            Assert.AreEqual(1, SpellLoadoutAutoEquip.SlotCountFor(profile));

            profile.research.items.Add(new ResearchItemProgress { itemId = SpellLoadoutAutoEquip.FormationDoctrineNodeId, completedRank = 1 });
            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);
            Assert.AreEqual(2, SpellLoadoutAutoEquip.SlotCountFor(profile), "FD-01 opens slot 2");
            CollectionAssert.AreEqual(new[] { "firestorm" }, profile.equippedSpellIds, "slot 2 is open but empty: the player equips it");
            Assert.AreEqual(1, SpellLoadoutAutoEquip.AutoEquip(20, new List<string> { "1-1", "1-2", "1-6" }, true).Count, "no auto-fill of an opened slot");
            Assert.AreEqual(SpellLoadoutAutoEquip.AvatarLevelForSlot3, 10); Assert.AreEqual(SpellLoadoutAutoEquip.AvatarLevelForSlot4, 20);
            Assert.AreEqual(1 + 1 + 1 + 1, SpellLoadoutAutoEquip.RequiredSlotCount(20, true), "the gates at Avatar 10 and 20 are unchanged");

            ReleaseFlags.SetBattleV2ForTests(false);
            var classic = new PlayerProfile { avatarLevel = 1 };
            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(classic);
            Assert.AreEqual(4, classic.equippedSpellIds.Count, "the classic default list is untouched while the flag is off");
        }
    }
}
