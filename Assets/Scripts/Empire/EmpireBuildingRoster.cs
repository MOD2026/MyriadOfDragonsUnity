using System;
using System.Collections.Generic;
using System.Linq;

namespace MyriadOfDragons.Empire
{
    /// <summary>
    /// Empire construction v2 - the 11-building roster locked in
    /// docs/LOCKED_DECISIONS_REGISTER.md ("Empire construction — STRUCTURE LOCKED 2026-08-23").
    /// Pure data/logic only, deliberately not wired into BattleController/GameBootstrap or any UI,
    /// and does not touch PlayerProfile/SaveSystem/SaveMigration/SaveManager - none of those have a
    /// field for a v2 construction project, a Materials balance, or per-building levels yet, and
    /// adding one needs a save-shape conversation with the owner first (frozen files, per
    /// CLAUDE.md). Building/upgrading anything through this layer therefore has nowhere to persist
    /// yet - see the "still open" list at the bottom of this file's own comments.
    ///
    /// This is a separate system from the currently-shipped Castle/Barracks/Gate Gold-based
    /// single-slot flow in EmpireConstructionRules.cs/PlayerEmpireData.cs (EmpireBuildingId there
    /// has only Castle/Barracks/Gate, uses Gold not Materials, and is already wired end to end into
    /// EmpirePresenter). That v1 system is untouched here - this file does not modify it, extend
    /// it, or share its enum, so the two never collide.
    /// </summary>
    public enum EmpireBuildingKind
    {
        Castle,
        Barracks,
        Storage,
        TrainingGrounds,
        Quarry,
        Gate,
        Academy,
        Embassy,
        TreeOfKnowledge,
        Prison,
        GuildHall,
    }

    /// <summary>
    /// Maps a building kind to the level stored on the profile. One place, so the detail popup,
    /// the Empire rows and anything added later cannot drift apart on which field backs which
    /// building.
    ///
    /// EVERY kind now has a stored level. Embassy, Prison and Guild Hall were deliberately
    /// unbacked until 2026-08-26, when the owner signed off on their fields to unblock the
    /// 11-building interlock (Day-1 rule: all visible at Level 1, upgrade-gated not access-gated).
    /// The 0-return path is kept: LevelOf(null, ...) returns 0, and 0 has always meant "no level
    /// field" here - never "level zero".
    /// </summary>
    public static class EmpireBuildingLevels
    {
        /// <summary>True for every one of the 11 buildings as of 2026-08-26. Kept as a method
        /// rather than inlined "always true" so a future kind added to the enum without a field is
        /// still answered honestly.</summary>
        public static bool HasStoredLevel(EmpireBuildingKind kind) =>
            kind == EmpireBuildingKind.Castle || kind == EmpireBuildingKind.Barracks ||
            kind == EmpireBuildingKind.Gate || kind == EmpireBuildingKind.Storage ||
            kind == EmpireBuildingKind.TrainingGrounds || kind == EmpireBuildingKind.Quarry ||
            kind == EmpireBuildingKind.Academy || kind == EmpireBuildingKind.TreeOfKnowledge ||
            kind == EmpireBuildingKind.Embassy || kind == EmpireBuildingKind.Prison ||
            kind == EmpireBuildingKind.GuildHall;

        public static void SetLevel(MyriadOfDragons.Save.PlayerProfile profile, EmpireBuildingKind kind, int level)
        {
            if (profile == null) return;
            switch (kind)
            {
                case EmpireBuildingKind.Castle: profile.castleLevel = level; break;
                case EmpireBuildingKind.Barracks: profile.barracksLevel = level; break;
                case EmpireBuildingKind.Gate: profile.gateLevel = level; break;
                case EmpireBuildingKind.Storage: profile.storageLevel = level; break;
                case EmpireBuildingKind.TrainingGrounds: profile.trainingGroundsLevel = level; break;
                case EmpireBuildingKind.Quarry: profile.quarryLevel = level; break;
                case EmpireBuildingKind.Academy: profile.academyLevel = level; break;
                case EmpireBuildingKind.TreeOfKnowledge: profile.treeOfKnowledgeLevel = level; break;
                case EmpireBuildingKind.Embassy: profile.embassyLevel = level; break;
                case EmpireBuildingKind.Prison: profile.prisonLevel = level; break;
                case EmpireBuildingKind.GuildHall: profile.guildHallLevel = level; break;
            }
        }

        public static int LevelOf(MyriadOfDragons.Save.PlayerProfile profile, EmpireBuildingKind kind)
        {
            if (profile == null) return 0;
            switch (kind)
            {
                case EmpireBuildingKind.Castle: return profile.castleLevel;
                case EmpireBuildingKind.Barracks: return profile.barracksLevel;
                case EmpireBuildingKind.Gate: return profile.gateLevel;
                case EmpireBuildingKind.Storage: return profile.storageLevel;
                case EmpireBuildingKind.TrainingGrounds: return profile.trainingGroundsLevel;
                case EmpireBuildingKind.Quarry: return profile.quarryLevel;
                case EmpireBuildingKind.Academy: return profile.academyLevel;
                case EmpireBuildingKind.TreeOfKnowledge: return profile.treeOfKnowledgeLevel;
                case EmpireBuildingKind.Embassy: return profile.embassyLevel;
                case EmpireBuildingKind.Prison: return profile.prisonLevel;
                case EmpireBuildingKind.GuildHall: return profile.guildHallLevel;
                default: return 0;
            }
        }
    }

    /// <summary>One row of the locked 11-building roster table.</summary>
    public class EmpireBuildingDefinition
    {
        public readonly EmpireBuildingKind Kind;
        private readonly string _displayName;
        private readonly string _phase1Function;

        /// <summary>MT-121: building.&lt;kind&gt;.name in the current language, English default.</summary>
        public string DisplayName => MyriadOfDragons.UI.StringTable.T(NameKey(Kind), _displayName);

        /// <summary>MT-121: building.&lt;kind&gt;.effect in the current language, English default.</summary>
        public string Phase1Function => ClosedTestEffect(Kind, _phase1Function)
            ? MyriadOfDragons.UI.StringTable.T("building.coming_later", "Coming in a later update")
            : MyriadOfDragons.UI.StringTable.T(EffectKey(Kind), _phase1Function);
        public static bool ClosedTestEffect(EmpireBuildingKind kind, string normal) => ClosedTestEffect(kind, normal,
            MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.WorldMap),
            MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled);
        public static bool ClosedTestEffect(EmpireBuildingKind kind, string normal, bool worldMapEnabled, bool socialEnabled) =>
            kind == EmpireBuildingKind.Gate && !worldMapEnabled
                ? true
                : (kind == EmpireBuildingKind.Academy || kind == EmpireBuildingKind.Embassy || kind == EmpireBuildingKind.Prison || kind == EmpireBuildingKind.GuildHall)
                    && !socialEnabled;

        public static string NameKey(EmpireBuildingKind kind) => "building." + kind.ToString().ToLowerInvariant() + ".name";
        public static string EffectKey(EmpireBuildingKind kind) => "building." + kind.ToString().ToLowerInvariant() + ".effect";
        public string EnglishName => _displayName;
        public string EnglishEffect => _phase1Function;
        public readonly string ServerStatus;

        /// <summary>False only for Guild Hall - "flat, single-level, no upgrade ladder; entry
        /// point only" per the locked roster table. Every other building uses the Materials
        /// ladder (see <see cref="EmpireMaterialsLadder"/>).</summary>
        public readonly bool HasUpgradeLadder;

        public EmpireBuildingDefinition(EmpireBuildingKind kind, string displayName, string phase1Function,
            string serverStatus, bool hasUpgradeLadder)
        {
            Kind = kind;
            _displayName = displayName;
            _phase1Function = phase1Function;
            ServerStatus = serverStatus;
            HasUpgradeLadder = hasUpgradeLadder;
        }
    }

    public static class EmpireBuildingRoster
    {
        /// <summary>The exact 11 rows from the locked roster table, in the doc's own order.</summary>
        public static readonly IReadOnlyList<EmpireBuildingDefinition> Buildings = new[]
        {
            new EmpireBuildingDefinition(EmpireBuildingKind.Castle, "Castle",
                "Progression and capacity milestones", "Fully functional", hasUpgradeLadder: true),
            new EmpireBuildingDefinition(EmpireBuildingKind.Barracks, "Barracks",
                "Recruits soldiers and supports deck and resource capacity",
                "Fully functional", hasUpgradeLadder: true),
            new EmpireBuildingDefinition(EmpireBuildingKind.Storage, "Storage",
                "Stores Gold and Materials; production pauses at capacity",
                "Fully functional", hasUpgradeLadder: true),
            new EmpireBuildingDefinition(EmpireBuildingKind.TrainingGrounds, "Training Grounds",
                "Supports soldier and card upgrades through Collection and Evolution",
                "Fully functional", hasUpgradeLadder: true),
            new EmpireBuildingDefinition(EmpireBuildingKind.Quarry, "Quarry",
                "Produces Materials passively",
                "Fully functional", hasUpgradeLadder: true),
            new EmpireBuildingDefinition(EmpireBuildingKind.Gate, "Gate",
                "Supports world-map defence and protected loot", "Solo stand-in; raid enforcement needs server",
                hasUpgradeLadder: true),
            new EmpireBuildingDefinition(EmpireBuildingKind.Academy, "Academy",
                "Supports research, codex, and recipes", "Solo works; guild research later", hasUpgradeLadder: true),
            new EmpireBuildingDefinition(EmpireBuildingKind.Embassy, "Embassy",
                "Supports construction help for projects",
                "Personal stand-in; guild help needs server", hasUpgradeLadder: true),
            new EmpireBuildingDefinition(EmpireBuildingKind.TreeOfKnowledge, "Tree of Knowledge",
                "Supports card Evolution and progression",
                "Fully functional", hasUpgradeLadder: true),
            new EmpireBuildingDefinition(EmpireBuildingKind.Prison, "Prison",
                "Supports captive and sacrifice records", "Server-dependent stand-in", hasUpgradeLadder: true),
            new EmpireBuildingDefinition(EmpireBuildingKind.GuildHall, "Guild Hall",
                "Guild entry point", "Server-dependent stand-in",
                hasUpgradeLadder: false),
        };

        public static EmpireBuildingDefinition Get(EmpireBuildingKind kind) =>
            Buildings.Single(b => b.Kind == kind);

        /// <summary>The 10 buildings that use the Materials ladder (every building except Guild
        /// Hall, which is flat/single-level per its own roster row).</summary>
        public static IEnumerable<EmpireBuildingDefinition> LaddedBuildings =>
            Buildings.Where(b => b.HasUpgradeLadder);

        /// <summary>Locked: "Barracks/Gate/Castle/Academy/Embassy available Phase-1 start, ungated
        /// by Castle level" - the 5-building core spine. The register does not state a start-gate
        /// condition for the other 6 (Storage/Training Grounds/Quarry/Tree of Knowledge/Prison/
        /// Guild Hall) either way, so this reports only the roster's own confirmed claim - it does
        /// not invent a gate for the other six.</summary>
        public static readonly IReadOnlyList<EmpireBuildingKind> CoreSpineUngatedAtPhase1Start = new[]
        {
            EmpireBuildingKind.Castle, EmpireBuildingKind.Barracks, EmpireBuildingKind.Gate,
            EmpireBuildingKind.Academy, EmpireBuildingKind.Embassy,
        };
    }

    /// <summary>
    /// The locked Materials cost ladder ("RATES LOCKED 2026-08-23 — full packet closed"): per
    /// building, 5×1,100 (L1-5) + 5×2,200 (L6-10) + 5×4,400 (L11-15) + 5×7,700 (L16-20) +
    /// 5×11,000 (L21-25) + 4×12,375 (L26-30) = 181,500 Materials exactly to take one building from
    /// L1 to L30 (29 upgrade steps, banded into 6 pricing tiers - the last tier is only 4 steps,
    /// not 5, since a building starts at L1 not L0). ×10 laddered buildings = 1,815,000. [CORRECTED CR-137: this does NOT match the campaign faucet, which pays 31,750 Materials in all; see
    /// docs/MATERIALS_FAUCET_MEASURED_2026-10-15.md. The next sentences are the old claim.] Old text: matching the existing campaign Materials faucet exactly (locked, CC-verified, no faucet recompute
    /// needed). Applies identically to all 10 laddered buildings - the roster locks one shared
    /// ladder, not a per-building curve.
    /// </summary>
    public static class EmpireMaterialsLadder
    {
        public const int MaxLevel = 30;

        /// <summary>(band start level inclusive, band end level exclusive, Materials cost per
        /// upgrade step within the band).</summary>
        private static readonly (int startLevel, int endLevelExclusive, int costPerStep)[] Bands =
        {
            (1, 6, 1_100),
            (6, 11, 2_200),
            (11, 16, 4_400),
            (16, 21, 7_700),
            (21, 26, 11_000),
            (26, 30, 12_375),
        };

        /// <summary>Materials cost to upgrade a building from <paramref name="currentLevel"/> to
        /// currentLevel + 1. Returns 0 for an out-of-range or already-maxed level.</summary>
        public static int CostToUpgrade(int currentLevel)
        {
            if (currentLevel < 1 || currentLevel >= MaxLevel) return 0;
            foreach ((int startLevel, int endLevelExclusive, int costPerStep) in Bands)
            {
                if (currentLevel >= startLevel && currentLevel < endLevelExclusive)
                    return costPerStep;
            }

            return 0;
        }

        /// <summary>Sum of per-step Materials costs from <paramref name="fromLevel"/> inclusive to
        /// <paramref name="toLevelExclusive"/> exclusive (Barracks/Gate milestone jumps).</summary>
        public static int CostBetween(int fromLevel, int toLevelExclusive)
        {
            if (toLevelExclusive <= fromLevel) return 0;
            int total = 0;
            for (int level = fromLevel; level < toLevelExclusive; level++)
                total += CostToUpgrade(level);
            return total;
        }

        /// <summary>Total Materials to take one building from <paramref name="fromLevel"/> (default
        /// L1) all the way to <see cref="MaxLevel"/>. 181,500 from L1, matching the locked total.</summary>
        public static int TotalMaterialsToMax(int fromLevel = 1)
        {
            int total = 0;
            for (int level = Math.Max(1, fromLevel); level < MaxLevel; level++)
                total += CostToUpgrade(level);
            return total;
        }
    }

    /// <summary>
    /// Embassy's level-scaling construction-help curve. Full 6-band curve locked (GPT "Exact
    /// Rates" reply, relayed 2026-08-23 - the register's original text compressed this down to
    /// just the two endpoints, corrected there too): charges/day and reduction-minutes/charge both
    /// scale by the same 6 bands as the Materials ladder, 1/10min at L1-5 up through 6/90min at
    /// L26-30.
    ///
    /// The lifetime-per-project safety cap is also locked: min(30% of the project's own timer,
    /// 6 hours).
    /// </summary>
    public static class EmpireEmbassyHelp
    {
        /// <summary>(band start level inclusive, band end level inclusive, charges/day, reduction
        /// minutes per charge).</summary>
        private static readonly (int startLevel, int endLevelInclusive, int chargesPerDay, int reductionMinutesPerCharge)[] Bands =
        {
            (1, 5, 1, 10),
            (6, 10, 2, 20),
            (11, 15, 3, 30),
            (16, 20, 4, 45),
            (21, 25, 5, 60),
            (26, 30, 6, 90),
        };

        private static readonly TimeSpan LifetimeCapCeiling = TimeSpan.FromHours(6);
        private const double LifetimeCapFractionOfTimer = 0.30;

        /// <summary>Locked: "lifetime cap per project (not daily), min(30% of timer, approved max
        /// hours)" - approved max is 6 hours.</summary>
        public static TimeSpan LifetimeCapPerProject(TimeSpan projectTimer)
        {
            TimeSpan thirtyPercentOfTimer = TimeSpan.FromTicks((long)(projectTimer.Ticks * LifetimeCapFractionOfTimer));
            return thirtyPercentOfTimer < LifetimeCapCeiling ? thirtyPercentOfTimer : LifetimeCapCeiling;
        }

        public static int ChargesPerDayForBand(int embassyLevel) => ResolveBand(embassyLevel).chargesPerDay;

        public static int ReductionMinutesPerChargeForBand(int embassyLevel) => ResolveBand(embassyLevel).reductionMinutesPerCharge;

        private static (int startLevel, int endLevelInclusive, int chargesPerDay, int reductionMinutesPerCharge) ResolveBand(int embassyLevel)
        {
            foreach (var band in Bands)
            {
                if (embassyLevel >= band.startLevel && embassyLevel <= band.endLevelInclusive)
                    return band;
            }

            throw new ArgumentOutOfRangeException(nameof(embassyLevel), embassyLevel,
                "Embassy level must be within the locked 1-30 range.");
        }
    }

    /// <summary>
    /// Castle-level interlock: NOT implemented. docs/LOCKED_DECISIONS_REGISTER.md's only numeric
    /// artifact for this ("e.g. Castle 15 → Barracks max 15 / Gate max 13") lives entirely inside a
    /// section the same doc explicitly labels "Superseded — prior reopened/partial versions (kept
    /// for history only)" and "STALE until the 5-building recompute lands." One qualitative rule
    /// ("Barracks/Gate max level tracks Castle level") plus one stale illustrative example is not
    /// enough to derive a real 1-30 table - Barracks' relationship could plausibly be read as 1:1
    /// from that one example, but Gate's cannot (15→13 is a single point; a flat offset, a ratio,
    /// and a milestone-banded curve like the *already-shipped* v1 Gate system's
    /// PlayerEmpireData.MinimumCastleForGateLevel all fit that one point equally well, and v1's own
    /// real numbers do not match 15→13 either). Building a function here would be inventing a
    /// design number, not implementing a locked one - flagged in this task's completion report
    /// instead. This class exists as the explicit placeholder for that gap.
    /// </summary>
    public static class EmpireCastleInterlock
    {
        /// <summary>Short, player-facing copy for the requirements button. Separate from
        /// <see cref="StatusNote"/>, which is a developer note about a missing interlock
        /// table and is not player copy. StatusNote is unchanged for its other readers.</summary>
        public const string PlayerStatus = "Upgrade requirements aren't final yet.";

        public const string StatusNote =
            "No locked 1-30 interlock table exists for the 11-building v2 roster - only one stale " +
            "illustrative example (Castle 15 -> Barracks 15 / Gate 13) predating the 5-building reopen. " +
            "Needs a real recompute before this can be implemented.";
    }
}
