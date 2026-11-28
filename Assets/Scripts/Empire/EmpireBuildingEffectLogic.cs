using MyriadOfDragons.Data;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.Empire
{
    /// <summary>Pure, flag-aware value composition for the building detail sheet.</summary>
    public static class EmpireBuildingEffectLogic
    {
        /// <summary>P2682: one number format for building effect lines: thousands separators ("102,640"), never a raw run of digits.</summary>
        public static string Num(int value) => value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        public static string CurrentEffect(EmpireBuildingKind kind, PlayerProfile profile)
        {
            if (profile == null) return string.Empty;
            EmpireBuildingDefinition definition = EmpireBuildingRoster.Get(kind);
            string template = MyriadOfDragons.UI.StringTable.T(EmpireBuildingDefinition.EffectKey(kind), definition.EnglishEffect);
            int level = EmpireBuildingLevels.LevelOf(profile, kind), value = 0;
            if (kind == EmpireBuildingKind.Castle || kind == EmpireBuildingKind.Barracks || kind == EmpireBuildingKind.Gate) return CoreEffect(kind, profile, level);
            if (kind == EmpireBuildingKind.Storage) return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.storage_held", "Holds {0} of {1} Materials", Num(profile.constructionMaterials), Num(BuildingEffects.StorageMaterialsCap(level)));      // P2682: one readable sentence, no raw "102640 - 4000/102640"
            string numeric = NumericEffect(kind, level);      // P2534: every building shows a NUMBER (the roster text of Academy / Training Grounds / Quarry / Tree / Prison had no {value}: "Supports research, Codex, and recipes")
            if (numeric != null) return numeric;
            switch (kind)
            {
                case EmpireBuildingKind.Storage:
                    int cap = BuildingEffects.StorageMaterialsCap(level), balance = profile.constructionMaterials;
                    return template.Replace("{value}", cap.ToString()) + ", " + balance + "/" + cap;
                case EmpireBuildingKind.Quarry: value = BuildingEffects.QuarryMaterialsPerDay(level); break;
                case EmpireBuildingKind.TrainingGrounds: value = BuildingEffects.TrainingBonusXp(level); break;
                case EmpireBuildingKind.Academy: value = BuildingEffects.AcademyResearchSlots(level); break;
                case EmpireBuildingKind.Embassy: return EmbassyEffect(level);
                case EmpireBuildingKind.TreeOfKnowledge: value = BuildingEffects.EvolutionGoldDiscountPercent(level); break;
                case EmpireBuildingKind.Prison: value = BuildingEffects.SkillUpGoldDiscountPercent(level); break;
                case EmpireBuildingKind.GuildHall: return MyriadOfDragons.UI.StringTable.T("empirebuildingeffect.no_active", "No active effect.");
                default: return template;
            }
            return template.Replace("{value}", value.ToString());
        }

        public static string NextEffect(EmpireBuildingKind kind, PlayerProfile profile)
        {
            if (profile == null) return string.Empty;
            if (kind == EmpireBuildingKind.Castle || kind == EmpireBuildingKind.Barracks || kind == EmpireBuildingKind.Gate)
            {
                int cur = EmpireBuildingLevels.LevelOf(profile, kind);
                if (cur >= BuildingEffects.MaxLevel) return MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.maximum_reached", "Maximum level reached.");
                return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.next_level", "Level {0}: {1}", cur + 1, CoreEffect(kind, profile, cur + 1));      // P2534: numbers, not "higher Resource cap and Start HP"
            }
            if (kind == EmpireBuildingKind.GuildHall) return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.guildhall_next", "Flat building: capacity stays {0} members", MyriadOfDragons.Realm.FakeGuildWorld.MaxMembers);      // P2534
            int level = EmpireBuildingLevels.LevelOf(profile, kind);
            if (level >= BuildingEffects.MaxLevel) return MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.maximum_reached", "Maximum level reached.");
            int nextLevel = level + 1;
            EmpireBuildingDefinition definition = EmpireBuildingRoster.Get(kind);
            string template = MyriadOfDragons.UI.StringTable.T(EmpireBuildingDefinition.EffectKey(kind), definition.EnglishEffect);
            string numericNext = NumericEffect(kind, nextLevel);      // P2534
            if (numericNext != null) return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.next_level", "Level {0}: {1}", nextLevel, numericNext);
            switch (kind)
            {
                case EmpireBuildingKind.Storage:
                    int nextCap = BuildingEffects.StorageMaterialsCap(nextLevel);
                    return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.next_level", "Level {0}: {1}", nextLevel, template.Replace("{value}", nextCap.ToString()));
                case EmpireBuildingKind.Quarry: return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.next_level", "Level {0}: {1}", nextLevel, template.Replace("{value}", BuildingEffects.QuarryMaterialsPerDay(nextLevel).ToString()));
                case EmpireBuildingKind.TrainingGrounds: return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.next_level", "Level {0}: {1}", nextLevel, template.Replace("{value}", BuildingEffects.TrainingBonusXp(nextLevel).ToString()));
                case EmpireBuildingKind.Academy: return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.next_level", "Level {0}: {1}", nextLevel, template.Replace("{value}", BuildingEffects.AcademyResearchSlots(nextLevel).ToString()));
                case EmpireBuildingKind.Embassy: return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.next_level", "Level {0}: {1}", nextLevel, EmbassyEffect(nextLevel));
                case EmpireBuildingKind.TreeOfKnowledge: return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.next_level", "Level {0}: {1}", nextLevel, template.Replace("{value}", BuildingEffects.EvolutionGoldDiscountPercent(nextLevel).ToString()));
                case EmpireBuildingKind.Prison: return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.next_level", "Level {0}: {1}", nextLevel, template.Replace("{value}", BuildingEffects.SkillUpGoldDiscountPercent(nextLevel).ToString()));
                default: return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.no_next", "No next-level effect.");
            }
        }

        /// <summary>P2534 (owner: "every building must show a numeric current and next effect"): the live value of the building at a level from BuildingEffects (the same functions the game applies), or null for the buildings whose existing line already carries its numbers (Castle, Barracks, Gate, Storage, Embassy).</summary>
        public static string NumericEffect(EmpireBuildingKind kind, int level)
        {
            switch (kind)
            {
                case EmpireBuildingKind.Storage: return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.storage", "Materials cap {0}", Num(BuildingEffects.StorageMaterialsCap(level)));
                case EmpireBuildingKind.Quarry: return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.quarry", "{0} Materials per day", Num(BuildingEffects.QuarryMaterialsPerDay(level)));
                case EmpireBuildingKind.TrainingGrounds: return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.training", "+{0} training XP per session", BuildingEffects.TrainingBonusXp(level));
                case EmpireBuildingKind.Academy: { int slots = BuildingEffects.AcademyResearchSlots(level); return slots == 1 ? MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.academy_one", "{0} research slot", slots) : MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.academy_many", "{0} research slots", slots); }
                case EmpireBuildingKind.TreeOfKnowledge: return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.tree", "-{0}% Evolution Gold cost", BuildingEffects.EvolutionGoldDiscountPercent(level));
                case EmpireBuildingKind.Prison: return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.prison", "-{0}% skill-up Gold cost", BuildingEffects.SkillUpGoldDiscountPercent(level));
                case EmpireBuildingKind.GuildHall: return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.guildhall", "Guild capacity {0} members", MyriadOfDragons.Realm.FakeGuildWorld.MaxMembers);
                default: return null;
            }
        }

        /// <summary>P2534: Castle (Resource cap and starting HP), Barracks (deck slots) and Gate (campaign chapters open) at a level, from the same PlayerEmpireData functions the match uses; <paramref name="level"/> may be the next level (the Avatar part is kept as it is).</summary>
        private static string CoreEffect(EmpireBuildingKind kind, PlayerProfile profile, int level)
        {
            profile.ApplyDataToEmpire();
            int cur = EmpireBuildingLevels.LevelOf(profile, kind);
            switch (kind)
            {
                case EmpireBuildingKind.Castle:
                {
                    int cap = profile.Empire.ResourceCap - PlayerEmpireData.CastleResourceBonusForLevel(cur) + PlayerEmpireData.CastleResourceBonusForLevel(level);
                    int hp = profile.Empire.StartingAvatarHealth - PlayerEmpireData.CastleHealthBonusForLevel(cur) + PlayerEmpireData.CastleHealthBonusForLevel(level);
                    return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.castle_v2", "Resource cap {0}, start HP {1}", cap, hp);
                }
                case EmpireBuildingKind.Barracks:
                    return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.barracks", "{0} deck slots", PlayerEmpireData.DeckSlotsForBarracksLevel(level));
                default:
                    return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.gate", "Campaign open to chapter {0}", PlayerEmpireData.GetHighestCampaignChapterAllowed(level));
            }
        }

        private static string EmbassyEffect(int level)
        {
            int clamped = System.Math.Max(1, System.Math.Min(BuildingEffects.MaxLevel, level));
            int charges = BuildingEffects.EmbassyHelpCharges(clamped, GuildResearchSandbox.LoadSession());
            int minutes = EmpireEmbassyHelp.ReductionMinutesPerChargeForBand(clamped);
            return charges == 1 ? MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.embassy_one_v2", "{0} help charge a day, each saves {1} min", charges, minutes) : MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.embassy_many_v2", "{0} help charges a day, each saves {1} min", charges, minutes);
        }

        public static bool IsQuarryClaimVisible(EmpireBuildingKind kind, bool enabled) => enabled && kind == EmpireBuildingKind.Quarry;
        public static bool IsQuarryClaimEnabled(EmpireBuildingKind kind, bool enabled, bool claimedToday) => IsQuarryClaimVisible(kind, enabled) && !claimedToday;
    }
}