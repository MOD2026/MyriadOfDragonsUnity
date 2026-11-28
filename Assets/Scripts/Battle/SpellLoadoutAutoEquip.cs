using System.Collections.Generic;
using System.Linq;

namespace MyriadOfDragons.Battle
{
        /// <summary>
        /// Auto-equip stopgap used when equippedSpellIds is empty (migration / fresh profile).
        /// Manual choice goes through SpellLoadoutPickerPresenter -> SpellLoadoutSelection; this
        /// heuristic remains the StartMatch/OwnershipSync fallback.
        ///
        /// Loadout expansion (LOCKED 2026-08-25, GPT): slot count is now tier-unlocked by Avatar
        /// level (3, then 4 from Avatar level 10 - see RequiredSlotCount), not a fixed 4. At most one spell per
        /// SpellEffect type, still - with ~14 live effect types and a 4-slot cap, filling every
        /// slot is a real omission choice now, not "one of each of everything."
        /// Heuristic: "prioritize effect diversity first, then existing per-effect ranking" (the
        /// locked wording) - walks FullEffectPriorityOrder and takes the highest-Magnitude
        /// unlocked spell for the first N distinct effect types that have one, N = the slot count.
        /// Deterministic, no randomness; ties within a type break on catalog order.
        ///
        /// A freshly-started player (Avatar L1, only Stage 1-1 unlocked, 3 slots) now resolves
        /// to the starter three (Firestorm/Mend/Divine Bolt, PlayerSlotPriority) - those are the only
        /// unlocked spell in the first four priority types, unchanged from the original behaviour.
        /// </summary>
    public static class SpellLoadoutAutoEquip
    {
        /// <summary>The original four (Damage -> Heal -> Buff -> AvatarStrike), kept as its own
        /// array since it's still what a level-1 player's whole selectable pool actually spans,
        /// and what the current manual picker UI (SpellLoadoutPickerPresenter) still renders one
        /// column per. See FullEffectPriorityOrder for the complete list the tier-unlocked
        /// loadout now uses.</summary>
        public static readonly SpellEffect[] EquipSlotOrder =
        {
            SpellEffect.LaneDamage, SpellEffect.LaneHeal, SpellEffect.LaneAttackBuff, SpellEffect.AvatarStrike,
        };

        /// <summary>Every live SpellEffect type, in auto-equip priority order - the original four
        /// unchanged, then every Wave 3+ effect type in the order it was added to the catalog.
        /// The exact ordering of the ten added types is this implementation's own reasonable
        /// default (the locked spec says "existing per-effect ranking" for the original four but
        /// does not prescribe an order for the rest) - not a separately re-confirmed locked list.</summary>
        public static readonly SpellEffect[] FullEffectPriorityOrder = EquipSlotOrder.Concat(new[]
        {
            SpellEffect.LaneShield, SpellEffect.Cleanse, SpellEffect.Dispel, SpellEffect.Vulnerability,
            SpellEffect.AllLaneAttackBuff, SpellEffect.CrossLaneDamage, SpellEffect.AllLaneDamage,
            SpellEffect.DrawCards, SpellEffect.Reposition, SpellEffect.Silence,
        }).ToArray();

        /// <summary>Slots by Avatar level (BS P2317, owner-delegated 2026-11-24): new player 3, Avatar level 10 = 4, and 4 stays the cap at level 20 (shipped before: 4 / 5 / 6).
        /// Earned via Avatar progression ONLY - never Gems/subscription/VIP/Shop, so this method
        /// deliberately takes only avatarLevel, nothing that could smuggle a purchased slot in.
        /// The fourth slot unlocks EMPTY: nothing here (or in SpellOwnershipSync) ever fills it.</summary>
        public const int StartingSlotCount = 1;      // P2385 (BS P2383): a new profile has ONE slot
        public const string FormationDoctrineNodeId = "FD-01";      // the personal research that opens slot 2
        public const int AvatarLevelForSlot3 = 10;
        public const int AvatarLevelForSlot4 = 20;
        public const int MaxSlotCount = 4;

        /// <summary>P2385: slots = 1 + research FD-01 + Avatar level 10 + Avatar level 20, never above MaxSlotCount. Read from the profile each time; nothing here is stored.</summary>
        public static int RequiredSlotCount(int avatarLevel, bool formationDoctrineDone)
        {
            if (MyriadOfDragons.Metagame.ReleaseFlags.BetaUnlockAllEnabled) return MaxSlotCount;      // P2506: beta_unlock_all opens all four spell slots at runtime
            int slots = StartingSlotCount + (formationDoctrineDone ? 1 : 0) + (avatarLevel >= AvatarLevelForSlot3 ? 1 : 0) + (avatarLevel >= AvatarLevelForSlot4 ? 1 : 0);
            return slots > MaxSlotCount ? MaxSlotCount : slots;
        }

        /// <summary>The level-only count (no research): what a profile with FD-01 not researched has.</summary>
        public static int RequiredSlotCount(int avatarLevel) => RequiredSlotCount(avatarLevel, false);

        public static bool HasFormationDoctrine(MyriadOfDragons.Save.PlayerProfile profile) =>
            profile != null && profile.research != null && profile.research.items != null && profile.research.items.Any(i => i != null && i.itemId == FormationDoctrineNodeId && i.completedRank > 0);

        /// <summary>The slot count of a profile (research completed + Avatar level). A null profile is a new player: 1.</summary>
        public static int SlotCountFor(MyriadOfDragons.Save.PlayerProfile profile) => RequiredSlotCount(profile != null && profile.avatarLevel > 0 ? profile.avatarLevel : 1, HasFormationDoctrine(profile));

        /// <summary>What is still missing for the slots beyond the open count, in display order: research FD-01, Avatar level 10, Avatar level 20. Each entry is one unmet requirement (one locked slot each).</summary>
        public static List<string> UnmetSlotRequirements(int avatarLevel, bool formationDoctrineDone)
        {
            var unmet = new List<string>();
            if (!formationDoctrineDone) unmet.Add(FormationDoctrineNodeId);
            if (avatarLevel < AvatarLevelForSlot3) unmet.Add(AvatarLevelForSlot3.ToString());
            if (avatarLevel < AvatarLevelForSlot4) unmet.Add(AvatarLevelForSlot4.ToString());
            return unmet;
        }

        /// <summary>Which effects a PLAYER keeps when the loadout is capped or auto-equipped (BS P2317c): Damage, Heal, AvatarStrike, then AttackBuff, then the rest in
        /// FullEffectPriorityOrder. With 3 slots that is Firestorm / Mend / Divine Bolt (War Cry is the one dropped); with 4, War Cry is the fourth. FullEffectPriorityOrder
        /// itself is NOT changed: the saved write order, the picker's column order and the enemy spellbook resolver all still read it.</summary>
        public static readonly SpellEffect[] PlayerSlotPriority = new[]
        {
            SpellEffect.LaneDamage, SpellEffect.LaneHeal, SpellEffect.AvatarStrike, SpellEffect.LaneAttackBuff,
        }.Concat(FullEffectPriorityOrder.Where(e => e != SpellEffect.LaneDamage && e != SpellEffect.LaneHeal && e != SpellEffect.AvatarStrike && e != SpellEffect.LaneAttackBuff)).ToArray();

        public static List<AvatarSpell> AutoEquip(int avatarLevel, IReadOnlyCollection<string> unlockedStageIds) => AutoEquip(avatarLevel, unlockedStageIds, false);

        /// <summary>P2385: the book of a match that was started with NO explicit equipped list (the engine tests and simulations; the game always passes the profile's capped list). It keeps the
        /// pre-P2385 engine default (three spells, four from Avatar level 10) so those callers and every simulation are unchanged: the 1-slot rule is the PROFILE's (SlotCountFor), applied where the profile enters the match.</summary>
        public const int EngineDefaultSlotCount = 3, EngineDefaultSlotCountFromLevel10 = 4;
        public static List<AvatarSpell> AutoEquipEngineDefault(int avatarLevel, IReadOnlyCollection<string> unlockedStageIds)
        {
            List<AvatarSpell> unlocked = SpellUnlockResolver.ResolveUnlockedSpells(avatarLevel, unlockedStageIds);
            return SelectHighestMagnitudePerEffect(unlocked, avatarLevel >= AvatarLevelForSlot3 ? EngineDefaultSlotCountFromLevel10 : EngineDefaultSlotCount, PlayerSlotPriority);
        }

        public static List<AvatarSpell> AutoEquip(int avatarLevel, IReadOnlyCollection<string> unlockedStageIds, bool formationDoctrineDone)
        {
            List<AvatarSpell> unlocked = SpellUnlockResolver.ResolveUnlockedSpells(avatarLevel, unlockedStageIds);
            int slots = MyriadOfDragons.Metagame.ReleaseFlags.BattleV2Enabled ? StartingSlotCount : RequiredSlotCount(avatarLevel, formationDoctrineDone);      // P2411: under Battle V2 only the first slot (Firestorm) is ever filled for the player; a later slot is never auto-filled
            return SelectHighestMagnitudePerEffect(unlocked, slots, PlayerSlotPriority);
        }

        /// <summary>Read-time cap of a saved loadout (BS P2317c): when the saved list holds more spells than the Avatar level has slots, keeps the `RequiredSlotCount` spells whose
        /// effects rank best in PlayerSlotPriority, in their saved order. Dropped spells are NOT removed from ownedSpellIds - they are only left out of the match (and the picker's slots).
        /// Never adds a spell, so a fourth slot that was just unlocked stays empty. Pure: no profile is read or written (PlayerProfile / SaveSystem / SaveMigration are untouched).</summary>
        public static List<string> CapEquippedIds(IReadOnlyList<string> savedIds, int avatarLevel) => CapEquippedIds(savedIds, avatarLevel, false);

        public static List<string> CapEquippedIds(IReadOnlyList<string> savedIds, int avatarLevel, bool formationDoctrineDone)
        {
            var kept = new List<string>();
            if (savedIds == null) return kept;
            int slots = RequiredSlotCount(avatarLevel, formationDoctrineDone);
            if (savedIds.Count <= slots) { kept.AddRange(savedIds); return kept; }
            List<AvatarSpell> catalog = AvatarSpell.CreateCatalog();
            var ranked = new List<KeyValuePair<int, int>>();      // (rank by PlayerSlotPriority, position in the saved list)
            for (int position = 0; position < savedIds.Count; position++)
            {
                AvatarSpell spell = string.IsNullOrEmpty(savedIds[position]) ? null : catalog.FirstOrDefault(c => c.Id == savedIds[position]);
                int rank = spell == null ? int.MaxValue : System.Array.IndexOf(PlayerSlotPriority, spell.Effect);
                ranked.Add(new KeyValuePair<int, int>(rank < 0 ? int.MaxValue - 1 : rank, position));
            }
            var keepPositions = new HashSet<int>(ranked.OrderBy(r => r.Key).ThenBy(r => r.Value).Take(slots).Select(r => r.Value));
            for (int position = 0; position < savedIds.Count; position++) if (keepPositions.Contains(position)) kept.Add(savedIds[position]);
            return kept;
        }

        /// <summary>"Effect diversity first, then existing per-effect ranking, NOT top-N-by-
        /// magnitude" (the locked wording) - walks FullEffectPriorityOrder and takes the highest-
        /// Magnitude unlocked spell for the first `slotCount` distinct effect types that have one.
        /// Exposed for callers (AIEnemySpellbookResolver) that build their own unlocked-spell pool
        /// by a different rule than avatarLevel/unlockedStageIds.</summary>
        public static List<AvatarSpell> SelectHighestMagnitudePerEffect(IEnumerable<AvatarSpell> unlocked, int slotCount) => SelectHighestMagnitudePerEffect(unlocked, slotCount, FullEffectPriorityOrder);

        public static List<AvatarSpell> SelectHighestMagnitudePerEffect(IEnumerable<AvatarSpell> unlocked, int slotCount, SpellEffect[] effectOrder)
        {
            List<AvatarSpell> unlockedList = unlocked as List<AvatarSpell> ?? unlocked.ToList();
            var loadout = new List<AvatarSpell>();
            foreach (SpellEffect effect in effectOrder)
            {
                if (loadout.Count >= slotCount) break;
                AvatarSpell best = unlockedList
                    .Where(s => s.Effect == effect)
                    .OrderByDescending(s => s.Magnitude)
                    .FirstOrDefault();
                if (best != null) loadout.Add(best);
            }
            return loadout;
        }
    }
}
