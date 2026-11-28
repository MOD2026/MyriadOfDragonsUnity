using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.Empire
{
    public enum ResearchSandboxEffectType { Reference, ConstructionDurationMultiplier, ResearchDurationMultiplier, StaminaCap, QuestGoldPercent, ConstructionGoldDiscountPercent, SpellSlot }

    [Serializable]
    public sealed class ResearchSandboxNode
    {
        public string id;
        public string branch;
        public int academyLevel;
        public string prerequisite;
        public int goldCost;
        public int durationSeconds;
        public ResearchSandboxEffectType effectType;
        public int effectValue;
    }

    public enum ResearchStartStatus { Started, Disabled, UnknownNode, PrerequisiteMissing, AcademyLevelTooLow, NoFreeSlot, NotEnoughGold, AlreadyOwned }

    public sealed class ResearchStartResult
    {
        public ResearchStartStatus status;
        public int slotIndex = -1;
        public bool Succeeded => status == ResearchStartStatus.Started;
    }

    /// <summary>Closed-test-only personal research rules. It uses the existing ResearchProfileState
    /// persistence shape and the Academy's single-slot state convention; no save shape is added.</summary>
    public static class AcademyResearchSandbox
    {
        public static string SandboxDataLabel => MyriadOfDragons.UI.StringTable.T("closedtest.data_tag", "CLOSED TEST DATA");
        public const int MaxConstructionReductionPercent = 3;
        public const int MaxResearchReductionPercent = 3;
        public const int MaxStaminaCapBonus = 10;
        public const int MaxQuestGoldPercent = 5;
        public const int MaxConstructionGoldDiscountPercent = 4;

        public static bool Enabled => ReleaseFlags.ResearchSandboxEnabled;

        public static ResearchSandboxNode[] DefaultNodes => new[]
        {
            Node("CS-01", "CapacitySupport", 1, "", 250, 1800, ResearchSandboxEffectType.StaminaCap, 5),
            Node("CS-02", "CapacitySupport", 3, "CS-01", 500, 21600, ResearchSandboxEffectType.QuestGoldPercent, 5),
            Node("CS-03", "CapacitySupport", 5, "CS-02", 750, 172800, ResearchSandboxEffectType.StaminaCap, 5),
            Node("CP-01", "ConstructionPlanning", 1, "", 250, 1800, ResearchSandboxEffectType.ConstructionDurationMultiplier, -1),
            Node("CP-02", "ConstructionPlanning", 3, "CP-01", 500, 21600, ResearchSandboxEffectType.ConstructionDurationMultiplier, -1),
            Node("CP-03", "ConstructionPlanning", 5, "CP-02", 750, 172800, ResearchSandboxEffectType.ConstructionDurationMultiplier, -1),
            Node("EU-01", "ExpeditionUtility", 1, "", 250, 1800, ResearchSandboxEffectType.ResearchDurationMultiplier, -1),
            Node("EU-02", "ExpeditionUtility", 3, "EU-01", 500, 21600, ResearchSandboxEffectType.ResearchDurationMultiplier, -1),
            Node("EU-03", "ExpeditionUtility", 5, "EU-02", 750, 172800, ResearchSandboxEffectType.ResearchDurationMultiplier, -1),
            Node("CG-01", "ConstructionGold", 3, "", 500, 21600, ResearchSandboxEffectType.ConstructionGoldDiscountPercent, 2),
            Node("CG-02", "ConstructionGold", 5, "CG-01", 750, 172800, ResearchSandboxEffectType.ConstructionGoldDiscountPercent, 2),
            Node("FD-01", "FormationDoctrine", 3, "", 500, 21600, ResearchSandboxEffectType.SpellSlot, 1),      // P2385 (BS P2383): the personal research that opens spell slot 2
        };

        public static ResearchStartStatus CanStart(PlayerProfile profile, ResearchSandboxNode node)
        {
            if (!Enabled) return ResearchStartStatus.Disabled;
            if (profile == null || node == null) return ResearchStartStatus.UnknownNode;
            SaveMigration.Normalize(profile);
            BuildingEffects.SyncAcademySlots(profile);      // CR-1772: Academy Lv15 / Lv25 open slots 2 / 3 (flag building_ladders_v2)
            if (profile.research.items.Any(i => i.itemId == node.id && i.completedRank > 0)) return ResearchStartStatus.AlreadyOwned;
            bool unlockAll = MyriadOfDragons.Metagame.ReleaseFlags.BetaUnlockAllEnabled;      // P2506: beta_unlock_all: the prerequisite node and the Academy level do not block a research (cost, slots and Gold still apply)
            if (!unlockAll && !string.IsNullOrEmpty(node.prerequisite) && !IsCompleted(profile.research, node.prerequisite)) return ResearchStartStatus.PrerequisiteMissing;
            if (!unlockAll && profile.academyLevel < node.academyLevel) return ResearchStartStatus.AcademyLevelTooLow;
            if (FindFreeSlot(profile.research) < 0) return ResearchStartStatus.NoFreeSlot;
            return profile.gold >= node.goldCost ? ResearchStartStatus.Started : ResearchStartStatus.NotEnoughGold;
        }

        public static ResearchStartResult Start(PlayerProfile profile, ResearchSandboxNode node, long startedUtcMs)
        {
            ResearchStartResult result = new ResearchStartResult { status = CanStart(profile, node) };
            if (!result.Succeeded) return result;
            SaveMigration.Normalize(profile);
            result.slotIndex = FindFreeSlot(profile.research);
            profile.gold -= node.goldCost;
            int personalReduction = ResearchMultiplierPercent(profile.research);
            int guildReduction = GuildResearchSandbox.ResearchMultiplierPercent(GuildResearchSandbox.LoadSession());
            int combinedReduction = GuildResearchSandbox.CombinedDurationReductionPercent(personalReduction, guildReduction);
            int durationSeconds = ApplyDurationSeconds(node.durationSeconds, -combinedReduction);
            profile.research.activeSlots.Add(new ResearchSlotState { slotIndex = result.slotIndex, itemId = node.id, targetRank = 1, startedUtcMs = Math.Max(1L, startedUtcMs), durationSeconds = durationSeconds });
            return result;
        }

        public static bool IsComplete(ResearchProfileState state, ResearchSandboxNode node, long nowUtcMs)
        {
            ResearchSlotState slot = FindSlot(state, node);
            return slot != null && nowUtcMs >= slot.startedUtcMs + slot.durationSeconds * 1000L;
        }

        public static bool Complete(ResearchProfileState state, ResearchSandboxNode node, long nowUtcMs)
        {
            return IsComplete(state, node, nowUtcMs);
        }

        public static bool Collect(ResearchProfileState state, ResearchSandboxNode node)
        {
            ResearchSlotState slot = FindSlot(state, node);
            if (slot == null) return false;
            state.activeSlots.Remove(slot);
            ResearchItemProgress item = state.items.FirstOrDefault(i => i.itemId == node.id);
            if (item == null) state.items.Add(new ResearchItemProgress { itemId = node.id, completedRank = 1 });
            else item.completedRank = Math.Max(1, item.completedRank);
            return true;
        }

        public static int ConstructionMultiplierPercent(ResearchProfileState state) => Enabled ? -Math.Min(MaxConstructionReductionPercent, EffectTotal(state, ResearchSandboxEffectType.ConstructionDurationMultiplier)) : 0;
        public static int ResearchMultiplierPercent(ResearchProfileState state) => Enabled ? -Math.Min(MaxResearchReductionPercent, EffectTotal(state, ResearchSandboxEffectType.ResearchDurationMultiplier)) : 0;
        public static int StaminaCapBonus(ResearchProfileState state) => Enabled ? Math.Min(MaxStaminaCapBonus, EffectTotal(state, ResearchSandboxEffectType.StaminaCap)) : 0;
        public static int QuestGoldBonusPercent(ResearchProfileState state) => Enabled ? Math.Min(MaxQuestGoldPercent, EffectTotal(state, ResearchSandboxEffectType.QuestGoldPercent)) : 0;
        /// <summary>P2385: extra spell slots from completed research (FD-01 = +1). Read from the profile, never stored; it does not depend on the sandbox flag (a slot is a player rule, not a sandbox bonus).</summary>
        public static int SpellSlotBonus(ResearchProfileState state) => EffectTotal(state, ResearchSandboxEffectType.SpellSlot);
        public static int ConstructionGoldDiscountPercent(ResearchProfileState state) => Enabled ? Math.Min(MaxConstructionGoldDiscountPercent, EffectTotal(state, ResearchSandboxEffectType.ConstructionGoldDiscountPercent)) : 0;
        public static int ApplyConstructionGoldCost(int baseGold, ResearchProfileState state)
        {
            int price = Math.Max(0, baseGold);
            int discount = ConstructionGoldDiscountPercent(state);
            if (price <= 0 || discount <= 0) return price;
            return Math.Max(1, (int)Math.Floor(price * (100 - discount) / 100.0));
        }
        public static int ApplyDurationSeconds(int baseSeconds, int reductionPercent)
        {
            if (baseSeconds <= 0 || reductionPercent <= 0) return baseSeconds;
            int reduced = (int)Math.Floor(baseSeconds * (100 - Math.Min(100, reductionPercent)) / 100.0);
            return Math.Max(1, Math.Min(baseSeconds - 1, reduced));
        }

        private static ResearchSandboxNode Node(string id, string branch, int gate, string prerequisite, int cost, int duration, ResearchSandboxEffectType type, int value) => new ResearchSandboxNode { id = id, branch = branch, academyLevel = gate, prerequisite = prerequisite, goldCost = cost, durationSeconds = duration, effectType = type, effectValue = value };
        private static int FindFreeSlot(ResearchProfileState state) { for (int i = 0; i < state.ownedSlotCount; i++) if (!state.activeSlots.Any(s => s.slotIndex == i)) return i; return -1; }
        private static ResearchSlotState FindSlot(ResearchProfileState state, ResearchSandboxNode node) => state != null && node != null && state.activeSlots != null ? state.activeSlots.FirstOrDefault(s => s.itemId == node.id) : null;
        private static bool IsCompleted(ResearchProfileState state, string id) => state.items.Any(i => i.itemId == id && i.completedRank > 0);
        private static int EffectTotal(ResearchProfileState state, ResearchSandboxEffectType type) => state == null || state.items == null ? 0 : DefaultNodes.Where(n => n.effectType == type && state.items.Any(i => i.itemId == n.id && i.completedRank > 0)).Sum(n => Math.Abs(n.effectValue));
    }
}
