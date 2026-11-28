using MyriadOfDragons.Save;

namespace MyriadOfDragons.Empire
{
    public enum EmpireUpgradeBlock
    {
        None,
        ProjectActive,
        MaxLevel,
        CastlePrerequisite,
        NeedGold,
        NeedMaterials,

        /// <summary>CD-83 / D156: the seven buildings whose levels no rule reads (Storage, Quarry, Training Grounds, Tree of Knowledge, Prison, Academy, Embassy) cannot be upgraded in REAL builds
        /// (MOS v1.2 11.1: empty levels are prohibited). Appended last so existing values keep their numbers. DEMO builds (MOD_DEMO_DATA) keep the upgrade.</summary>
        NotYetAvailable,

        /// <summary>CR-120b: a building or stage requirement is missing (see <see cref="EmpireUpgradeQuote.Requirement"/>). A missing Castle level keeps <see cref="CastlePrerequisite"/>. Appended last.</summary>
        RequirementNotMet,
    }

    public static class EmpireUpgradeAvailability
    {
        public const string LaterUpdateLine = "No upgrade available for this building right now.";

        /// <summary>CR-1764: true for the seven Materials-only buildings in a real build REGARDLESS of the building_ladders_v2 flag: the Castle interlock rotation (BS-43b) skips them, so enabling their own upgrades never makes a Castle upgrade demand their levels (the economy simulations ran with them skipped). A demo build never skips.</summary>
        public static bool SkippedByCastleRotation(EmpireBuildingId building)
        {
#if MOD_DEMO_DATA
            return false;
#else
            return EmpireBuildingIdMap.IsMaterialsOnly(building);
#endif
        }

        /// <summary>True when upgrading this building is disabled in this build.</summary>
        public static bool IsDisabled(EmpireBuildingId building)
        {
#if MOD_DEMO_DATA
            return false;
#else
            // CR-1757: the flag building_ladders_v2 (default false = exactly as before) enables the shared Materials ladder for these seven buildings in a real build, with the same interlocks and the same-tier Castle gate
            return EmpireBuildingIdMap.IsMaterialsOnly(building) && !MyriadOfDragons.Metagame.ReleaseFlags.BuildingLaddersV2Enabled;
#endif
        }
    }

    /// <summary>
    /// Everything the Empire screen needs to explain one upgrade before the player presses it: exact Gold and
    /// Materials cost, build time, Castle prerequisite, what it unlocks, and the ONE reason it cannot start now
    /// (checked in the same order EmpireConstructionRules.TryStart checks it, so the screen never claims a
    /// different reason than a real press would). Read-only: it reuses the existing rules, tables and timer and
    /// changes no cost, prerequisite, duration, Save or economy behavior.
    /// </summary>
    public readonly struct EmpireUpgradeQuote
    {
        public EmpireBuildingId Building { get; }
        public int CurrentLevel { get; }
        public int TargetLevel { get; }
        public int GoldCost { get; }
        public int MaterialsCost { get; }
        public int DurationSeconds { get; }
        public int RequiredCastleLevel { get; }
        public int GoldShort { get; }
        public int MaterialsShort { get; }
        public EmpireUpgradeBlock Block { get; }
        public string Unlocks { get; }
        /// <summary>CR-120b: the first missing requirement as the player reads it ("Requires Academy Lv 1"); null when nothing is missing.</summary>
        public string Requirement { get; }
        /// <summary>P2628: the same requirement without the "Requires" lead-in.</summary>
        public string RequirementBody { get; }

        /// <summary>True for the two blocks that mean "something is required first" (the plate lock icon and the cost hiding use it).</summary>
        public static bool IsRequirementBlock(EmpireUpgradeBlock b) => b == EmpireUpgradeBlock.CastlePrerequisite || b == EmpireUpgradeBlock.RequirementNotMet;

        public bool Startable => Block == EmpireUpgradeBlock.None;

        private EmpireUpgradeQuote(EmpireBuildingId building, int current, int target, int gold, int materials,
            int duration, int requiredCastle, int goldShort, int materialsShort, EmpireUpgradeBlock block, string unlocks, string requirement = null, string requirementBody = null)
        {
            Building = building; CurrentLevel = current; TargetLevel = target; GoldCost = gold;
            MaterialsCost = materials; DurationSeconds = duration; RequiredCastleLevel = requiredCastle;
            GoldShort = goldShort; MaterialsShort = materialsShort; Block = block; Unlocks = unlocks; Requirement = requirement; RequirementBody = requirementBody;
        }

        /// <summary>The quote for any roster building (Guild Hall has no ladder and reports MaxLevel).</summary>
        public static EmpireUpgradeQuote For(PlayerProfile profile, EmpireBuildingKind kind) =>
            For(profile, EmpireBuildingIdMap.IdOf(kind));

        public static EmpireUpgradeQuote For(PlayerProfile profile, EmpireBuildingId building)
        {
            int castle = profile.castleLevel;
            // CR-119: blocked only when this building already has a project or both slots are in use (one slot until the second persisted slot is approved)
            bool projectActive = EmpireConstructionSlots.BlockReason(EmpireConstructionSlots.OfProfile(profile), building) != null;

            int current, target, gold, requiredCastle = 0;
            string unlocks;
            switch (building)
            {
                case EmpireBuildingId.Castle:
                    current = profile.castleLevel;
                    target = current >= PlayerEmpireData.MaxCastleLevel ? 0 : current + 1;
                    gold = target == 0 ? 0 : PlayerEmpireData.GoldCostForCastleUpgrade(current);
                    unlocks = target == 0 ? string.Empty : CastleUnlocks(profile, target);
                    break;
                case EmpireBuildingId.Barracks:
                    current = profile.barracksLevel;
                    target = PlayerEmpireData.NextPaidBarracksMilestone(current);
                    gold = target == 0 ? 0 : PlayerEmpireData.GoldCostForBarracksUpgrade(current, target);
                    requiredCastle = target == 0 ? 0 : PlayerEmpireData.MinimumCastleForBarracksLevel(target);
                    unlocks = target == 0 ? string.Empty
                        : MyriadOfDragons.UI.StringTable.F("empirebuildingdetailcopy.deck_slots", "{0} Deck Slots", PlayerEmpireData.DeckSlotsForBarracksLevel(target));
                    break;
                case EmpireBuildingId.Gate:
                    current = profile.gateLevel;
                    target = PlayerEmpireData.NextPaidGateMilestone(current);
                    gold = target == 0 ? 0 : PlayerEmpireData.GoldCostForGateUpgrade(current, target);
                    requiredCastle = target == 0 ? 0 : PlayerEmpireData.MinimumCastleForGateLevel(target);
                    unlocks = target == 0 ? string.Empty : GateUnlocks(profile.gateLevel, target);
                    break;
                default:
                    if (EmpireBuildingIdMap.IsMaterialsOnly(building))
                    {
                        // D51: Materials ladder only: +1 level per project, no Gold, no Castle prerequisite table yet.
                        current = EmpireBuildingLevels.LevelOf(profile, EmpireBuildingIdMap.KindOf(building).Value);
                        target = current >= 1 && current < PlayerEmpireData.MaxCastleLevel ? current + 1 : 0;
                        gold = 0;
                        unlocks = string.Empty;
                        break;
                    }
                    return new EmpireUpgradeQuote(building, 0, 0, 0, 0, 0, 0, 0, 0, EmpireUpgradeBlock.MaxLevel, string.Empty);
            }

            if (target == 0)
                return new EmpireUpgradeQuote(building, current, 0, 0, 0, 0, 0, 0, 0, EmpireUpgradeBlock.MaxLevel, string.Empty);

            gold = AcademyResearchSandbox.ApplyConstructionGoldCost(gold, profile.research);

            int materials = EmpireMaterialsLadder.CostBetween(current, target);
            int duration = EmpireConstructionTimer.DurationSecondsForTargetLevel(target);
            if (building == EmpireBuildingId.Barracks) { materials = PlayerEmpireData.BarracksScaled(materials); duration = PlayerEmpireData.BarracksScaled(duration); }      // CR-203
            int goldShort = System.Math.Max(0, gold - profile.gold);
            int materialsShort = System.Math.Max(0, materials - profile.constructionMaterials);

            // CR-120b: the Castle rotation (BS-43b), the same-tier gate and the Gate / Barracks Castle floors, in one place
            EmpireInterlockRules.Requirement requirement = EmpireInterlockRules.ForUpgrade(EmpireInterlockRules.Facts.Of(profile), building, target);
            if (EmpireInterlockRules.IsSameTier(building)) requiredCastle = target;     // the same-tier gate: shown as the Castle level the target needs

            EmpireUpgradeBlock block;
            if (EmpireUpgradeAvailability.IsDisabled(building)) block = EmpireUpgradeBlock.NotYetAvailable;
            else if (projectActive) block = EmpireUpgradeBlock.ProjectActive;
            else if (requirement != null && !MyriadOfDragons.Metagame.ReleaseFlags.BetaUnlockAllEnabled) block = requirement.CastleLevel > 0 ? EmpireUpgradeBlock.CastlePrerequisite : EmpireUpgradeBlock.RequirementNotMet;
            else if (goldShort > 0) block = EmpireUpgradeBlock.NeedGold;
            else if (materialsShort > 0) block = EmpireUpgradeBlock.NeedMaterials;
            else block = EmpireUpgradeBlock.None;

            return new EmpireUpgradeQuote(building, current, target, gold, materials, duration, requiredCastle,
                goldShort, materialsShort, block, unlocks, requirement?.Text, requirement?.Body);
        }

        private static string CastleUnlocks(PlayerProfile profile, int target)
        {
            string s = MyriadOfDragons.UI.StringTable.F("empireupgradequote.castle_l", "Castle L{0}", target);
            int gateNext = PlayerEmpireData.NextPaidGateMilestone(profile.gateLevel);
            if (gateNext > 0 && PlayerEmpireData.MinimumCastleForGateLevel(gateNext) == target)
                s += " - " + MyriadOfDragons.UI.StringTable.F("empireupgradequote.lets_gate", "lets you upgrade Gate to L{0}", gateNext);
            int barNext = PlayerEmpireData.NextPaidBarracksMilestone(profile.barracksLevel);
            if (barNext > 0 && PlayerEmpireData.MinimumCastleForBarracksLevel(barNext) == target)
                s += " - " + MyriadOfDragons.UI.StringTable.F("empireupgradequote.lets_barracks", "lets you upgrade Barracks to L{0}", barNext);
            return s;
        }

        private static string GateUnlocks(int currentGate, int targetGate)
        {
            int now = PlayerEmpireData.GetHighestCampaignChapterAllowed(currentGate);
            int next = PlayerEmpireData.GetHighestCampaignChapterAllowed(targetGate);
            return next > now ? MyriadOfDragons.UI.StringTable.F("empireupgradequote.campaign_ch", "Campaign Ch{0}", next) : MyriadOfDragons.UI.StringTable.F("empireupgradequote.gate_stays", "Gate L{0} (Campaign stays Ch{1})", targetGate, now);
        }

        public const string MaterialsSources =
            "Materials come from Campaign stage first-clears, Empire Expedition clears and Daily Quests.";
        public const string GoldSources =
            "Gold comes from Campaign stage clears, Daily Quests and the Shop.";

        /// <summary>One line: what this upgrade costs, takes, and unlocks.</summary>
        public string Summary()
        {
            if (Block == EmpireUpgradeBlock.MaxLevel) return Building + " is at max level.";
            string dur = EmpireConstructionTimer.FormatDuration(DurationSeconds);
            string s = $"{Building} L{CurrentLevel}->L{TargetLevel}: {GoldCost:N0} Gold + {MaterialsCost:N0} Materials, {dur} build";
            if (RequiredCastleLevel > 0) s += ", needs Castle L" + RequiredCastleLevel;
            if (!string.IsNullOrEmpty(Unlocks)) s += " -> unlocks " + Unlocks;
            return s;
        }

        /// <summary>The real reason (and the way out) when the upgrade cannot start; empty when it can.</summary>
        public string BlockedMessage(int castleLevel)
        {
            switch (Block)
            {
                case EmpireUpgradeBlock.NotYetAvailable:
                    return MyriadOfDragons.UI.StringTable.T("empireupgradequote.later_update", "No upgrade available for this building right now.");
                case EmpireUpgradeBlock.ProjectActive:
                    return MyriadOfDragons.UI.StringTable.T("empireupgradequote.one_at_a_time", "One upgrade at a time: collect it or wait for the timer.");      // CR-622: fits the status block without being cut
                case EmpireUpgradeBlock.CastlePrerequisite:
                    return MyriadOfDragons.UI.StringTable.F("empireupgradequote.you_have", "{0} (you have Lv {1}).", Requirement, castleLevel);
                case EmpireUpgradeBlock.RequirementNotMet:
                    return Requirement + ".";
                case EmpireUpgradeBlock.NeedGold:
                    return MyriadOfDragons.UI.StringTable.F("empireupgradequote.need_gold", "Need {0} more Gold. {1}", GoldShort.ToString("N0"), MyriadOfDragons.UI.StringTable.T("empireupgradequote.gold_sources", "Gold comes from Campaign stage clears, Daily Quests and the Shop."));
                case EmpireUpgradeBlock.NeedMaterials:
                    return MyriadOfDragons.UI.StringTable.F("empireupgradequote.need_materials", "Need {0} more Materials. {1}", MaterialsShort.ToString("N0"), MyriadOfDragons.UI.StringTable.T("empireupgradequote.materials_sources", "Materials come from Campaign stage first-clears, Empire Expedition clears and Daily Quests."));
                default:
                    return string.Empty;
            }
        }

        /// <summary>Short label for the row's action button so it never reads as a dead "UPGRADE".</summary>
        public string ButtonLabel()
        {
            switch (Block)
            {
                case EmpireUpgradeBlock.NotYetAvailable: return MyriadOfDragons.UI.StringTable.T("empireupgradequote.btn_later", "LATER UPDATE");
                case EmpireUpgradeBlock.MaxLevel: return MyriadOfDragons.UI.StringTable.T("empirebuildingdetailpresenter.cost_max", "MAX");
                case EmpireUpgradeBlock.ProjectActive: return MyriadOfDragons.UI.StringTable.T("empireupgradequote.btn_busy", "BUSY");
                case EmpireUpgradeBlock.CastlePrerequisite: return MyriadOfDragons.UI.StringTable.F("empireupgradequote.btn_castle_first", "CASTLE L{0} FIRST", RequiredCastleLevel);
                case EmpireUpgradeBlock.RequirementNotMet: return MyriadOfDragons.UI.StringTable.T("empireupgradequote.btn_see_req", "SEE REQUIREMENT");
                case EmpireUpgradeBlock.NeedGold: return MyriadOfDragons.UI.StringTable.T("empireupgradequote.btn_need_gold", "NEED GOLD");
                case EmpireUpgradeBlock.NeedMaterials: return MyriadOfDragons.UI.StringTable.T("empireupgradequote.btn_earn_mats", "EARN MATERIALS");
                default: return MyriadOfDragons.UI.StringTable.T("empirebuildingdetailpresenter.upgrade", "UPGRADE");
            }
        }

        /// <summary>Next goal on the Gate (the Campaign gate): the Gate quote, or the Castle step that unblocks it.</summary>
        public static string GoalLine(PlayerProfile profile)
        {
            EmpireUpgradeQuote gate = For(profile, EmpireBuildingId.Gate);
            if (gate.Block == EmpireUpgradeBlock.MaxLevel) return "Gate is at max level.";
            string line = "GOAL - " + gate.Summary();
            if (IsRequirementBlock(gate.Block))
            {
                EmpireUpgradeQuote castle = For(profile, EmpireBuildingId.Castle);
                if (castle.Block != EmpireUpgradeBlock.MaxLevel)
                    line += ". Next step: " + castle.Summary();
            }
            return line;
        }
    }
}
