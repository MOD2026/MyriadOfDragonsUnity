using MyriadOfDragons.Data;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.Empire
{
    public enum EmpireBuildingDetailUpgradeStatus
    {
        StartedV1,
        NonUpgradeBuilding,
        OpenValuesNotLocked,
        V2PersistNotWired,
        Failed,
    }

    public sealed class EmpireBuildingDetailUpgradeResult
    {
        public EmpireBuildingDetailUpgradeStatus Status;
        public string Message;
    }

    /// <summary>
    /// Copy + upgrade-cost wells for Empire Building Detail Popup V1.
    /// Materials ladder amounts and build-duration bands are locked in the register.
    /// </summary>
    public static class EmpireBuildingDetailCopy
    {
        public const string RuntimePlaceholder = "[runtime]";

        public const string DurationOpenNote =
            "Build duration uses the locked Empire pacing curve (30min–14d by target band).";

        /// <summary>
        /// Locked tooltip for the three interlock-only buildings (BS, 2026-08-26).
        ///
        /// CAPTURED BUT NOT YET DISPLAYED: this popup has no tooltip mechanism at all - no hover
        /// host, no long-press handler, nothing to attach it to. Inventing one as a side effect of
        /// a copy change would be a UI feature nobody asked for, so the string lives here, locked
        /// and ready, and whoever builds tooltip support wires it up. Flagged rather than silently
        /// dropped, because locked copy with no host is exactly the kind of thing that gets
        /// "delivered" and never appears.
        /// </summary>
        public const string StructureLevelTooltip =
            "Structure Level affects Empire interlocks and construction progression. It does not " +
            "imply that this building's online feature is currently active.";

        /// <summary>The three buildings whose level is real but whose online feature is not live.</summary>
        public static bool UsesStructureLevelWording(EmpireBuildingKind kind) =>
            kind == EmpireBuildingKind.GuildHall || kind == EmpireBuildingKind.Embassy ||
            kind == EmpireBuildingKind.Prison;

        public static string FormatVariantFraming(EmpireBuildingKind kind)
        {
            switch (kind)
            {
                // Status lines locked by BS 2026-08-26, alongside the STRUCTURE LEVEL wording.
                // Each says the same two things in the building's own terms: the structure
                // progression is REAL, and the online feature is NOT live yet.
                //
                // Guild Hall's previous "NON-UPGRADE BUILDING" was the same inconsistency I flagged
                // on the level line, in a second place - it now has a real persisted level, so
                // calling it a non-upgrade building was already untrue here.
                case EmpireBuildingKind.GuildHall:
                    return MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.supports_embassy", "Supports Embassy interlock progression.");
                case EmpireBuildingKind.Prison:
                    return MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.structure_active", "Structure progression active.");
                case EmpireBuildingKind.Embassy:
#if MOD_DEMO_DATA
                    // D7: the DEMO variant does not show the offline note (real builds stay honest).
                    return MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.structure_active", "Structure progression active.");
#else
                    return MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.structure_active", "Structure progression active.");
#endif
                case EmpireBuildingKind.Castle:
                case EmpireBuildingKind.Barracks:
                    return EmpireBuildingRoster.Get(kind).ServerStatus;
                case EmpireBuildingKind.Gate:
                    return MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.gate_status", "Opens Campaign chapters. Raid defence needs online services.");      // CR-248: only what the code does
                default:      // CR-248: Storage, Training Grounds, Quarry, Academy and Tree of Knowledge levels are read by no rule: the roster's "Fully functional" is not shown
                    return MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.structure_active", "Structure progression active.");
            }
        }

        public static string FormatUpgradeCostLine(EmpireBuildingKind kind, PlayerProfile profile)
        {
            EmpireBuildingDefinition def = EmpireBuildingRoster.Get(kind);
            if (!def.HasUpgradeLadder)
                return MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.non_upgrade", "NON-UPGRADE BUILDING");

            if (profile != null)
            {
                // D51: one source for the cost line: the same quote the Empire screen and EmpireConstructionRules.TryStart use.
                EmpireUpgradeQuote quote = EmpireUpgradeQuote.For(profile, kind);
                if (quote.Block == EmpireUpgradeBlock.MaxLevel)
                    return MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.max_ladder", "MAX (Materials ladder)");
                string gold = quote.GoldCost > 0 ? MyriadOfDragons.UI.StringTable.F("empirebuildingdetailcopy.cost_gold", "{0} Gold", quote.GoldCost.ToString("N0")) : null;
                string mats = quote.MaterialsCost > 0 ? MyriadOfDragons.UI.StringTable.F("empirebuildingdetailcopy.cost_materials", "{0} Materials", quote.MaterialsCost.ToString("N0")) : null;
                if (gold != null && mats != null) return gold + ", " + mats;
                return gold ?? mats ?? MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.no_cost", "No cost");
            }

            int fromLevel = 1;
            int toLevelExclusive = 2;
            string goldPart = null;
            if (profile != null)
            {
                if (kind == EmpireBuildingKind.Castle)
                {
                    fromLevel = System.Math.Max(1, profile.castleLevel);
                    toLevelExclusive = fromLevel + 1;
                    int gold = PlayerEmpireData.GoldCostForCastleUpgrade(profile.castleLevel);
                    if (gold > 0) goldPart = MyriadOfDragons.UI.StringTable.F("empirebuildingdetailcopy.cost_gold", "{0} Gold", gold.ToString("N0"));
                }
                else if (kind == EmpireBuildingKind.Barracks)
                {
                    fromLevel = System.Math.Max(1, profile.barracksLevel);
                    int target = PlayerEmpireData.NextPaidBarracksMilestone(profile.barracksLevel);
                    toLevelExclusive = target > 0 ? target : fromLevel;
                    int gold = target == 0 ? 0 : PlayerEmpireData.GoldCostForBarracksUpgrade(profile.barracksLevel, target);
                    if (gold > 0) goldPart = MyriadOfDragons.UI.StringTable.F("empirebuildingdetailcopy.cost_gold", "{0} Gold", gold.ToString("N0"));
                }
                else if (kind == EmpireBuildingKind.Gate)
                {
                    fromLevel = System.Math.Max(1, profile.gateLevel);
                    int target = PlayerEmpireData.NextPaidGateMilestone(profile.gateLevel);
                    toLevelExclusive = target > 0 ? target : fromLevel;
                    int gold = target == 0 ? 0 : PlayerEmpireData.GoldCostForGateUpgrade(profile.gateLevel, target);
                    if (gold > 0) goldPart = MyriadOfDragons.UI.StringTable.F("empirebuildingdetailcopy.cost_gold", "{0} Gold", gold.ToString("N0"));
                }
            }

            int materials = EmpireMaterialsLadder.CostBetween(fromLevel, toLevelExclusive);
            if (kind == EmpireBuildingKind.Barracks) materials = PlayerEmpireData.BarracksScaled(materials);      // CR-203: the same factor the quote charges
            string materialsPart = materials > 0
                ? MyriadOfDragons.UI.StringTable.F("empirebuildingdetailcopy.cost_materials", "{0} Materials", materials.ToString("N0"))
                : MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.max_ladder", "MAX (Materials ladder)");

            return goldPart != null ? $"{goldPart}, {materialsPart}" : materialsPart;
        }

        public static string FormatDurationLine(PlayerProfile profile, EmpireBuildingKind kind)
        {
            int targetLevel = ResolveNextTargetLevel(kind, profile);
            if (targetLevel <= 0)
                return MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.max_no_timer", "MAX — no further build timer");

            int seconds = EmpireConstructionTimer.DurationSecondsForTargetLevel(targetLevel);
            if (kind == EmpireBuildingKind.Barracks) seconds = PlayerEmpireData.BarracksScaled(seconds);      // CR-203
            return $"{EmpireConstructionTimer.FormatDuration(seconds)} — {DurationOpenNote}";
        }

        /// <summary>Back-compat overload for callers that only need the locked-curve note.</summary>
        public static string FormatDurationLine() =>
            FormatDurationLine(null, EmpireBuildingKind.Castle);

        private static int ResolveNextTargetLevel(EmpireBuildingKind kind, PlayerProfile profile)
        {
            if (profile == null)
                return 2;

            switch (kind)
            {
                case EmpireBuildingKind.Castle:
                    return profile.castleLevel >= PlayerEmpireData.MaxCastleLevel
                        ? 0
                        : profile.castleLevel + 1;
                case EmpireBuildingKind.Barracks:
                    return PlayerEmpireData.NextPaidBarracksMilestone(profile.barracksLevel);
                case EmpireBuildingKind.Gate:
                    return PlayerEmpireData.NextPaidGateMilestone(profile.gateLevel);
                default:
                    // Every other building climbs the same locked 1-30 Materials ladder one level at a time, so its next
                    // project has a real target level (and therefore a real pacing-curve duration); only the top level is "MAX".
                    if (EmpireBuildingLevels.HasStoredLevel(kind) && EmpireBuildingRoster.Get(kind).HasUpgradeLadder)
                    {
                        int level = EmpireBuildingLevels.LevelOf(profile, kind);
                        return level >= 1 && level < PlayerEmpireData.MaxCastleLevel ? level + 1 : 0;
                    }
                    return 0;
            }
        }

        public static string FormatCurrentBenefit(EmpireBuildingKind kind, PlayerProfile profile)
        {
            EmpireBuildingDefinition def = EmpireBuildingRoster.Get(kind);
            if (profile == null)
                return FormatPurposeLine(kind);      // CR-248: only Castle / Barracks / Gate carry roster text; the rest promise nothing

            if (kind == EmpireBuildingKind.Castle)
            {
                profile.ApplyDataToEmpire();
                return MyriadOfDragons.UI.StringTable.F("empirebuildingdetailcopy.cap_hp_v2", "Cap {0}, Start HP {1}", profile.Empire.ResourceCap, profile.Empire.StartingAvatarHealth);
            }

            if (kind == EmpireBuildingKind.Barracks)
            {
                profile.ApplyDataToEmpire();
                return MyriadOfDragons.UI.StringTable.F("empirebuildingdetailcopy.deck_slots", "{0} Deck Slots", profile.Empire.DeckSlotCount);
            }

            if (kind == EmpireBuildingKind.Gate)
            {
                int chapter = PlayerEmpireData.GetHighestCampaignChapterAllowed(profile.gateLevel);
                return MyriadOfDragons.UI.StringTable.F("empirebuildingdetailcopy.campaign_open", "Campaign open: Ch{0}", chapter);
            }

            // CR-79 (MOS 11.1): every other building's level is read by nothing, so no effect is promised (the roster text and the Embassy help curve are not applied).
            return NoEffectLine;
        }

        public static string NoEffectLine => MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.no_effect", "This building's current level is active.");

        /// <summary>The Prerequisites row of the building popup, from the existing upgrade rules only: the Castle level the
        /// next upgrade needs (Barracks / Gate), "None" for the Castle itself. Buildings without an upgrade ladder carry no
        /// prerequisite data yet, so they return an empty line rather than an invented one.</summary>
        public static string FormatPrerequisiteLine(EmpireBuildingKind kind, PlayerProfile profile)
        {
            if (kind == EmpireBuildingKind.Castle) return MyriadOfDragons.UI.StringTable.T("empirebuildingdetailpresenter.none", "None");
            EmpireBuildingId id = kind == EmpireBuildingKind.Barracks ? EmpireBuildingId.Barracks
                : kind == EmpireBuildingKind.Gate ? EmpireBuildingId.Gate : EmpireBuildingId.None;
            if (id == EmpireBuildingId.None || profile == null) return string.Empty;
            EmpireUpgradeQuote quote = EmpireUpgradeQuote.For(profile, id);
            return quote.RequiredCastleLevel > 0 ? MyriadOfDragons.UI.StringTable.F("empirebuildingdetailcopy.castle_lv", "Castle Lv. {0}", quote.RequiredCastleLevel) : MyriadOfDragons.UI.StringTable.T("empirebuildingdetailpresenter.none", "None");
        }

        /// <summary>Embassy construction-help at one level, from the locked 6-band curve (EmpireEmbassyHelp): charges per day and
        /// minutes taken off per charge.</summary>
        private static string EmbassyHelpLine(int level)
        {
            int clamped = System.Math.Max(1, System.Math.Min(PlayerEmpireData.MaxCastleLevel, level));
            int charges = BuildingEffects.EmbassyHelpCharges(clamped, GuildResearchSandbox.LoadSession());
            int minutes = EmpireEmbassyHelp.ReductionMinutesPerChargeForBand(clamped);
            return charges == 1 ? MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.embassy_one_v2", "{0} help charge a day, each saves {1} min", charges, minutes) : MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.embassy_many_v2", "{0} help charges a day, each saves {1} min", charges, minutes);
        }

        /// <summary>The player-facing one-line purpose. The roster's Phase1Function is design-doc text (it carries the cap formula and
        /// "approved max hours"), so the Embassy gets a short player line built from the same locked rules; every other building keeps
        /// its roster text.</summary>
        public static string FormatPurposeLine(EmpireBuildingKind kind)
        {
            // CR-79: only the Castle, Barracks and Gate levels are read by any rule; the roster's Phase-1 text (and the Embassy help curve) promise effects that are not applied.
            if (kind == EmpireBuildingKind.Castle || kind == EmpireBuildingKind.Barracks || kind == EmpireBuildingKind.Gate)
                return EmpireBuildingRoster.Get(kind).Phase1Function;
            return NoEffectLine;
        }

        /// <summary>Next-benefit line with the player's real level. Embassy: the first higher level where the locked help curve
        /// improves (or "highest help band reached"). Other kinds fall back to the level-less overload.</summary>
        public static string FormatNextBenefit(EmpireBuildingKind kind, PlayerProfile profile)
        {
            if (profile != null && EmpireBuildingRoster.Get(kind).HasUpgradeLadder)
            {
                EmpireUpgradeQuote quote = EmpireUpgradeQuote.For(profile, kind);
                if (quote.Block == EmpireUpgradeBlock.MaxLevel)
                    return MyriadOfDragons.UI.StringTable.T("empirebuildingdetailpresenter.max_level_reached", "Max level reached.");
                string effect;
                switch (kind)
                {
                    case EmpireBuildingKind.Castle:
                        effect = MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.castle_next", "higher Resource cap and Start HP");
                        int cut = (quote.Unlocks ?? string.Empty).IndexOf(" - ", System.StringComparison.Ordinal);
                        if (cut >= 0) effect += ", " + quote.Unlocks.Substring(cut + 3).Replace(" - ", ", ");
                        break;
                    case EmpireBuildingKind.Barracks:
                    case EmpireBuildingKind.Gate:
                        effect = string.IsNullOrEmpty(quote.Unlocks) ? MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.next_tier", "next tier") : quote.Unlocks;
                        break;
                    default:
                        return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.next_level", "Level {0}: {1}", quote.TargetLevel, NoEffectLine); // CR-79: no invented next-level effect
                }
                return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.next_level", "Level {0}: {1}", quote.TargetLevel, effect);
            }
            return FormatNextBenefit(kind);
        }

        public static string NoFurtherEffectLine => MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.current_reached", "Current level reached.");

        /// <summary>
        /// CR-142: the NEXT EFFECT row, always present. The effect of the next level (the real next target above the CURRENT level), or "Maximum level reached." at the top, or <see cref="NoFurtherEffectLine"/> for a building whose
        /// levels no rule reads (nothing is invented).
        /// </summary>
        public static string FormatNextEffect(EmpireBuildingKind kind, PlayerProfile profile)
        {
            if (!EmpireBuildingRoster.Get(kind).HasUpgradeLadder)
            {
                // Guild Hall is a flat building with no upgrade panel, but the owner asked for a current AND a next line on every building (R3 #11): say it is flat.
                if (kind == EmpireBuildingKind.GuildHall) return profile == null ? NoFurtherEffectLine : EmpireBuildingEffectLogic.NextEffect(kind, profile);
                return string.Empty;   // no upgrade panel for buildings without an upgrade ladder
            }
            if (profile == null) return NoFurtherEffectLine;
            EmpireUpgradeQuote quote = EmpireUpgradeQuote.For(profile, kind);
            if (quote.Block == EmpireUpgradeBlock.MaxLevel) return MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.maximum_reached", "Maximum level reached.");
            if (kind == EmpireBuildingKind.Castle || kind == EmpireBuildingKind.Barracks || kind == EmpireBuildingKind.Gate) return FormatNextBenefit(kind, profile);
            return MyriadOfDragons.UI.StringTable.F("empirebuildingeffect.next_level", "Level {0}: {1}", quote.TargetLevel, NoFurtherEffectLine);
        }

        public static string FormatNextBenefit(EmpireBuildingKind kind)
        {
            if (kind == EmpireBuildingKind.GuildHall)
                return MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.flat", "Flat building: no further upgrades.");

            if (kind == EmpireBuildingKind.Castle || kind == EmpireBuildingKind.Barracks || kind == EmpireBuildingKind.Gate)
                return MyriadOfDragons.UI.StringTable.T("empirebuildingdetailcopy.next_tier_payoff", "Next-tier payoff is on the Empire row before Gold commit (v1).");

            return NoEffectLine; // CR-79
        }

        public static string FormatLevelLine(EmpireBuildingKind kind, PlayerProfile profile)
        {
            // "STRUCTURE LEVEL", never a bare "LEVEL n", for the three buildings whose level is
            // real and persisted but whose online feature is not live (BS, locked 2026-08-26).
            // BS's reasoning, kept because it is the whole point of the wording: "Do not show
            // simply 'LEVEL 12' - that would imply the building has a functioning Level-12 feature
            // set." The level IS real and drives Empire interlocks; the FEATURE is not.
            //
            // Guild Hall's old "LEVEL — (flat)" is deliberately gone rather than reverted to: it
            // now carries a real 1-30 level matching the shipped interlock.
            if (kind == EmpireBuildingKind.GuildHall || kind == EmpireBuildingKind.Embassy ||
                kind == EmpireBuildingKind.Prison)
            {
                if (profile == null) return MyriadOfDragons.UI.StringTable.F("empirebuildingdetailcopy.structure_level", "STRUCTURE LEVEL {0}", RuntimePlaceholder);
                return MyriadOfDragons.UI.StringTable.F("empirebuildingdetailcopy.structure_level", "STRUCTURE LEVEL {0}", EmpireBuildingLevels.LevelOf(profile, kind));
            }

            if (profile == null)
                return MyriadOfDragons.UI.StringTable.F("empirebuildingdetailcopy.level", "LEVEL {0}", RuntimePlaceholder);

            // Storage / Training Grounds / Quarry / Academy / Tree of Knowledge used to fall
            // through to the "[runtime]" marker below because no level field existed for them.
            // Those fields are on the save now (owner-locked 2026-08-25), so the marker would be a
            // lie - it is reserved for values that genuinely are not persisted yet.
            if (EmpireBuildingLevels.HasStoredLevel(kind))
                return MyriadOfDragons.UI.StringTable.F("empirebuildingdetailcopy.level", "LEVEL {0}", EmpireBuildingLevels.LevelOf(profile, kind));

            return MyriadOfDragons.UI.StringTable.F("empirebuildingdetailcopy.level", "LEVEL {0}", 1);
        }
    }
}
