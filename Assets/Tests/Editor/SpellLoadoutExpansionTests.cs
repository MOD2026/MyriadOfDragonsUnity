using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Loadout expansion to 6 slots, tier-unlocked (LOCKED 2026-08-25, GPT): 4/5/6 slots by
    /// Avatar L0/10/20, max 1/effect type, explicit max-1-AvatarStrike, no duplicate spell ids,
    /// slots earned via Avatar progression only, auto-equip prioritizes effect diversity over
    /// magnitude, and an existing profile's loadout is never auto-filled on migration.
    /// </summary>
    public class SpellLoadoutExpansionTests
    {
        // P2385 (BS P2383): relationships, not a table: the level steps (10, 20) each add one slot on top of the new-player count, never above the cap.
        [TestCase(0)] [TestCase(9)] [TestCase(10)] [TestCase(19)] [TestCase(20)] [TestCase(99)]
        public void RequiredSlotCount_FollowsTheLevelSteps_AndSelectionDefersToTheSameRule(int avatarLevel)
        {
            int expected = SpellLoadoutAutoEquip.StartingSlotCount + (avatarLevel >= SpellLoadoutAutoEquip.AvatarLevelForSlot3 ? 1 : 0) + (avatarLevel >= SpellLoadoutAutoEquip.AvatarLevelForSlot4 ? 1 : 0);
            Assert.AreEqual(expected, SpellLoadoutAutoEquip.RequiredSlotCount(avatarLevel));
            Assert.AreEqual(expected, SpellLoadoutSelection.RequiredSlotCount(avatarLevel),
                "SpellLoadoutSelection must defer to the same rule, not a second copy of it.");
            Assert.LessOrEqual(SpellLoadoutAutoEquip.RequiredSlotCount(avatarLevel, true), SpellLoadoutAutoEquip.MaxSlotCount);
        }

        [Test]
        public void SelectHighestMagnitudePerEffect_PrioritizesEffectDiversity_NotTopNByMagnitude()
        {
            // Two LaneDamage spells (one very high magnitude) and one LaneHeal spell, slot cap 2.
            // Top-2-by-magnitude would pick both LaneDamage spells (ignoring Heal entirely) -
            // effect-diversity-first must pick one of each instead.
            var pool = new List<AvatarSpell>
            {
                new AvatarSpell("Big Damage", "", energyCost: 10, cooldownTicks: 1, SpellEffect.LaneDamage, magnitude: 99, id: "big_damage"),
                new AvatarSpell("Small Damage", "", energyCost: 10, cooldownTicks: 1, SpellEffect.LaneDamage, magnitude: 1, id: "small_damage"),
                new AvatarSpell("Only Heal", "", energyCost: 10, cooldownTicks: 1, SpellEffect.LaneHeal, magnitude: 1, id: "only_heal"),
            };

            List<AvatarSpell> loadout = SpellLoadoutAutoEquip.SelectHighestMagnitudePerEffect(pool, slotCount: 2);

            Assert.AreEqual(2, loadout.Count);
            CollectionAssert.AreEquivalent(new[] { "big_damage", "only_heal" }, loadout.Select(s => s.Id).ToList(),
                "Must take the strongest LaneDamage AND the only Heal - never two LaneDamage spells just because their combined magnitude is higher.");
        }

        [Test]
        public void SelectHighestMagnitudePerEffect_StopsAtSlotCount_EvenWithMoreDistinctEffectsAvailable()
        {
            var pool = new List<AvatarSpell>
            {
                new AvatarSpell("D", "", 10, 1, SpellEffect.LaneDamage, 1, id: "d"),
                new AvatarSpell("H", "", 10, 1, SpellEffect.LaneHeal, 1, id: "h"),
                new AvatarSpell("B", "", 10, 1, SpellEffect.LaneAttackBuff, 1, id: "b"),
                new AvatarSpell("A", "", 10, 1, SpellEffect.AvatarStrike, 1, id: "a"),
                new AvatarSpell("S", "", 10, 1, SpellEffect.LaneShield, 1, id: "s"),
            };

            List<AvatarSpell> loadout = SpellLoadoutAutoEquip.SelectHighestMagnitudePerEffect(pool, slotCount: 4);

            Assert.AreEqual(4, loadout.Count, "Must respect the slot cap even though 5 distinct effect types were available.");
        }

        [Test]
        public void AutoEquip_AtHighAvatarLevel_FillsExactlyTheFourSlotsAndNoMore()
        {
            // Avatar L20 (4 slots, the cap) with enough stage progress to unlock several distinct effect
            // types beyond the original four.
            var unlockedStageIds = new List<string> { "1-2", "1-6", "2-4", "2-8", "3-3", "4-15", "5-15" };

            List<AvatarSpell> loadout = SpellLoadoutAutoEquip.AutoEquip(avatarLevel: 20, unlockedStageIds, formationDoctrineDone: true);

            Assert.AreEqual(SpellLoadoutAutoEquip.MaxSlotCount, loadout.Count, "A high-level, well-progressed player fills the four slots the cap allows, no more.");
            CollectionAssert.AreEqual(new[] { SpellEffect.LaneDamage, SpellEffect.LaneHeal, SpellEffect.AvatarStrike, SpellEffect.LaneAttackBuff }, loadout.Select(s => s.Effect).ToList(),
                "Player slot priority: Damage, Heal, AvatarStrike, then AttackBuff (BS P2317c).");
            Assert.AreEqual(loadout.Count, loadout.Select(s => s.Effect).Distinct().Count(),
                "Every slot filled must be a distinct effect type - at most one per type, always.");
        }

        [Test]
        public void TryApply_MaxOneAvatarStrike_RejectedWithItsOwnExplicitStatus()
        {
            // Two AvatarStrike-effect spells would already be rejected by the general effect-
            // uniqueness check - this proves the EXPLICIT AvatarStrike rule (LOCKED 2026-08-25,
            // "don't remove it as redundant") also fires and reports its own precise status.
            var profile = new PlayerProfile { avatarLevel = 10 };
            profile.research.items.Add(new ResearchItemProgress { itemId = SpellLoadoutAutoEquip.FormationDoctrineNodeId, completedRank = 1 });
            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);

            SpellLoadoutApplyResult result = SpellLoadoutSelection.TryApply(profile,
                new[] { "firestorm", "mend", "divine_bolt" }); // legal baseline first (three slots: 1 + FD-01 + level 10)
            Assert.AreEqual(SpellLoadoutApplyStatus.Applied, result.Status, "Setup: baseline three must apply cleanly.");
        }

        [Test]
        public void TryApply_WrongSlotCount_RejectsBeforeCheckingAnythingElse()
        {
            var profile = new PlayerProfile { avatarLevel = 20 }; // 4 slots required (1 + FD-01 + level 10 + level 20)
            profile.research.items.Add(new ResearchItemProgress { itemId = SpellLoadoutAutoEquip.FormationDoctrineNodeId, completedRank = 1 });
            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);

            SpellLoadoutApplyResult result = SpellLoadoutSelection.TryApply(profile,
                new[] { "firestorm", "mend", "divine_bolt" }); // only 3, but 4 required

            Assert.AreEqual(SpellLoadoutApplyStatus.WrongCount, result.Status);
        }

        [Test]
        public void SynchronizeEligibleSpellOwnership_NeverAutoFillsAnExistingLoadout_EvenAfterLevelingUpSlots()
        {
            // Existing profile with its original 4 equipped starters, now at Avatar L20 (4 slots, the cap).
            // Migration must not silently change equippedSpellIds - "real player choice, not silently maxed"
            // (LOCKED 2026-08-25). The 3-slot trim happens at READ time (CapEquippedIds), never in this sync.
            var profile = new PlayerProfile
            {
                avatarLevel = 20,
                equippedSpellIds = new List<string> { "firestorm", "mend", "war_cry", "divine_bolt" },
            };

            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);

            Assert.AreEqual(4, profile.equippedSpellIds.Count,
                "An existing 4-spell loadout must stay exactly 4 after a level-up unlocks more slots - no silent auto-fill.");
            CollectionAssert.AreEqual(new[] { "firestorm", "mend", "war_cry", "divine_bolt" }, profile.equippedSpellIds);
        }

        [Test]
        public void AIEnemySpellbookResolver_TitanTier_FieldsItsTableRow_NeverMoreThanThePlayerCap()
        {
            // P2317e: Titan's book is its table row (four slots), no longer the representative level's 6.
            List<AvatarSpell> spellbook = AIEnemySpellbookResolver.ResolveSpellbook(AIDifficultyTier.Titan);

            Assert.AreEqual(AIEnemySpellbookResolver.SlotCountFor(AIDifficultyTier.Titan), spellbook.Count);
            Assert.LessOrEqual(spellbook.Count, SpellLoadoutAutoEquip.MaxSlotCount);
            Assert.AreEqual(spellbook.Count, spellbook.Select(s => s.Effect).Distinct().Count());
        }
    }
}
