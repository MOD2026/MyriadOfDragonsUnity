namespace MyriadOfDragons.CloudCode.CC10Frontier;

/// <summary>The four server-authored World Map phases (docs/CC10_BETA_WORLD_MAP_PHASE_MODEL_2026-09-27.md §1).
/// Numeric order IS unlock order - a player's CurrentPhase only ever moves forward (PhaseUnlocked is
/// irreversible, §8).</summary>
public enum MapPhase { HomeOutpost = 0, OuterMarches = 1, InnerReach = 2, CentralRealm = 3 }

/// <summary>One phase's unlock condition, evaluated server-side from CC10's own Tavern-level state (real, already
/// server-owned) plus a client-reported Campaign-chapter-complete flag. See the WorldMap file's own header comment
/// for why Campaign completion is a flagged, monotonic client report rather than a true server-verified source -
/// Campaign completion lives in Unity Save/PlayerProfile, which this module must not touch.</summary>
public sealed class PhaseUnlockRow
{
    public MapPhase Phase { get; set; }
    public int RequiredTavernLevel { get; set; }
    /// <summary>0 = no Campaign gate (Phase 0 only).</summary>
    public int RequiredCampaignChapter { get; set; }
}

// Row catalog. ECONOMY values below are copied from the locked authority record/production code and validated by
// CC10RowSet.Validate (the service refuses to start on a catalog that drifts). STRUCTURAL values (timeouts, ids, window
// lengths) carry no currency and are labelled as such; they are the only numbers this module chooses itself.

public sealed class MissionRow
{
    public MissionType Type { get; set; }
    public string RowId { get; set; } = string.Empty;
    /// <summary>Stamina is consumed only at assignment (world map travel costs 0).</summary>
    public int StaminaCost { get; set; }
    public long DurationMs { get; set; }
    public int Gold { get; set; }
    public int Materials { get; set; }
    public int DailyLimit { get; set; }
    /// <summary>Minimum spacing between two assignments of this type (24h / daily limit).</summary>
    public long RefreshMs { get; set; }
    /// <summary>Tavern level that must be COMPLETED before this mission unlocks (canonical 1-10 track: Charter 1-&gt;2
    /// unlocks Patrol, Ledger 3-&gt;4 unlocks Rescue, Dispatch Board 5-&gt;6 unlocks Convoy).</summary>
    public int UnlockTavernLevel { get; set; }
    public string NodeId { get; set; } = string.Empty;
}

public sealed class TavernStepRow
{
    public int FromLevel { get; set; }
    public int Gold { get; set; }
    public int Materials { get; set; }
    public long DurationMs { get; set; }
}

public sealed class MapNodeRow
{
    public string NodeId { get; set; } = string.Empty;
    public string RegionId { get; set; } = string.Empty;
    public bool IsStart { get; set; }
    public string[] Neighbors { get; set; } = Array.Empty<string>();
    /// <summary>Which of the four server-authored World Map phases this node belongs to
    /// (docs/CC10_BETA_WORLD_MAP_PHASE_MODEL_2026-09-27.md §1). A node's own phase gates who may expand into it,
    /// on top of the adjacency check.</summary>
    public MapPhase Phase { get; set; } = MapPhase.HomeOutpost;
    /// <summary>Server-authored encounter band label (§4) - read-only catalog data, never a combat rule or
    /// client multiplier. Battle stays the sole combat authority.</summary>
    public string EncounterBand { get; set; } = "Tutorial";
    /// <summary>True for exactly the Central Realm's three fixed contest districts (§5.1). Personal node
    /// ownership of a contest-district node is independent of a GUILD being enrolled in its contest.</summary>
    public bool IsContestDistrict { get; set; }

    /// <summary>Server-authoritative, hand-authored layout position (a stable grid key, not pixels) - the ONLY
    /// source of a node's on-screen position. WH/GUI must never invent or compute a position client-side; this pair
    /// is fixed catalog data, identical for every player, exactly like EncounterBand/Phase above.</summary>
    public int LayoutX { get; set; }
    public int LayoutY { get; set; }
}

/// <summary>Research node. Missing approved economy row means 0 cost / 0 effect (never a client-defined value).</summary>
public sealed class ResearchNodeRow
{
    public string NodeId { get; set; } = string.Empty;
    public ResearchScope Scope { get; set; }
    public string[] Prerequisites { get; set; } = Array.Empty<string>();
    public bool Approved { get; set; }
    public int Gold { get; set; }
    public int Materials { get; set; }
    public long DurationMs { get; set; }
    /// <summary>Guild research: total member contribution points required before it can complete. The approved BS
    /// catalog (CC10_BETA_RESEARCH_INTERCEPT_MINIGAME_DECISION_2026-09-27.md) gates guild nodes on cost + duration
    /// only, no per-member contribution count - 0 for every real row. ContributeGuildResearchAsync stays available
    /// (WH/DTO compatibility) but is a no-op gate when this is 0.</summary>
    public int RequiredContributionPoints { get; set; }
    /// <summary>Plain Tavern-level prerequisite (e.g. "Tavern level 3"), independent of the World Map phase system -
    /// the approved catalog names some prerequisites this way rather than by phase.</summary>
    public int RequiredTavernLevel { get; set; }
    /// <summary>Individual research only: the player's own MapPhase must be at least this to START the node (e.g.
    /// "Frontier Registry" / "Central Realm unlocked"). None = no phase gate beyond ordinary prerequisites.</summary>
    public MapPhase? RequiredPhase { get; set; }
    /// <summary>Guild research only: the enrolling player's own MapPhase must be at least this to START the node
    /// (guild research is always initiated by an authenticated member; there is no separate guild-level phase
    /// concept in this beta). None = no phase gate.</summary>
    public MapPhase? RequiredPlayerPhase { get; set; }
    /// <summary>Guild research only: the guild must be a live top-three-ranked guild in the named season to START
    /// this node (§"guild is eligible for the top-three contest"). False = no ranking gate.</summary>
    public bool RequiresTopThreeGuild { get; set; }
}

/// <summary>The four approved World Map threat bands (docs/CC10_BETA_WORLD_MAP_THREAT_CURVE_DECISION_2026-09-27.md).
/// Multipliers apply only to the server-authored NPC encounter's base HP/damage before Battle resolution runs -
/// CC10 owns no NPC base-stat catalog (that is Battle's AIOpponentScaling), so it exposes the approved multipliers
/// and tier name for Battle's encounter binding, and the pure resolution math (see ThreatBandMath) that Battle - or
/// this service's own tests - can apply to any base value. Reward multiplier is always 1.0: it changes no existing
/// Gold/Materials contract.</summary>
public sealed class ThreatBandRow
{
    public MapPhase Phase { get; set; }
    public string BandName { get; set; } = string.Empty;
    public double HpMultiplier { get; set; }
    public double DamageMultiplier { get; set; }
    public double RewardMultiplier { get; set; }
    /// <summary>Existing AIDifficultyTier name this band selects - not a new tier.</summary>
    public string AiDifficultyTier { get; set; } = string.Empty;
    /// <summary>NPC intercept rate for an ACTIVE cargo mission bound to a node in this band/phase. Separate from the
    /// HP/damage/reward curve (§3: "does not modify the threat multipliers") and applies to cargo only.</summary>
    public int NpcInterceptPercent { get; set; }
}

/// <summary>Deterministic resolved-stat math (§1's exact formula). Pure functions so they are testable without any
/// real NPC base-stat catalog - CC10 does not own one.</summary>
public static class ThreatBandMath
{
    public static int ResolveHp(int baseNpcHp, double hpMultiplier) => Math.Max(1, (int)Math.Ceiling(baseNpcHp * hpMultiplier));
    public static int ResolveDamage(int baseNpcDamage, double damageMultiplier) => Math.Max(1, (int)Math.Floor(baseNpcDamage * damageMultiplier));
}

/// <summary>One approved NPC encounter pool (docs "NPC encounter catalog" §2). Every pool sharing a band shares that
/// band's HP/damage/reward multiplier and AIDifficultyTier exactly (the approved table gives one multiplier set per
/// band row, spanning several exact names) - a pool row adds only the name/encounter-type/archetype/deck-lane-count
/// identity, reusing <see cref="ThreatBandRow"/> for every numeric value so the two can never drift apart.</summary>
public sealed class NpcPoolRow
{
    public string PoolName { get; set; } = string.Empty;
    public MapPhase Band { get; set; }
    public string EncounterType { get; set; } = string.Empty;
    /// <summary>Existing AIArchetype name this pool selects - not a new archetype.</summary>
    public string Archetype { get; set; } = string.Empty;
    public int LaneFront { get; set; }
    public int LaneMiddle { get; set; }
    public int LaneBack { get; set; }
}

public sealed class CC10RowSet
{
    // ---- locked ECONOMY values (validated)
    public int GoldCapPerUtcDay { get; set; } = 900;
    public int ExpeditionBaseGold { get; set; } = 300;
    public int ExpeditionBaseMaterials { get; set; } = 200;
    /// <summary>300 base + the locked +10% guild bonus (bonus can never raise the daily cap).</summary>
    public int MaxExpeditionGoldPerReport { get; set; } = 330;
    public int CampaignMaterialsSourceTotal { get; set; } = 2300;
    /// <summary>Production Campaign Materials rows totalling 2,300 (1-1..1-4). The 1,815,000 ladder comment is non-authoritative.</summary>
    public Dictionary<string, int> CampaignMaterialsRows { get; set; } = new()
    {
        ["1-1"] = 300,
        ["1-2"] = 450,
        ["1-3"] = 650,
        ["1-4"] = 900,
    };

    public int TavernMaxLevel { get; set; } = 10;
    public List<TavernStepRow> TavernSteps { get; set; } = new()
    {
        new() { FromLevel = 1, Gold = 200, Materials = 200, DurationMs = Minutes(30) },
        new() { FromLevel = 2, Gold = 300, Materials = 300, DurationMs = Minutes(45) },
        new() { FromLevel = 3, Gold = 400, Materials = 400, DurationMs = Minutes(60) },
        new() { FromLevel = 4, Gold = 500, Materials = 500, DurationMs = Minutes(90) },
        new() { FromLevel = 5, Gold = 600, Materials = 600, DurationMs = Minutes(120) },
        new() { FromLevel = 6, Gold = 700, Materials = 700, DurationMs = Minutes(180) },
        new() { FromLevel = 7, Gold = 800, Materials = 800, DurationMs = Minutes(240) },
        new() { FromLevel = 8, Gold = 900, Materials = 900, DurationMs = Minutes(360) },
        new() { FromLevel = 9, Gold = 1000, Materials = 1000, DurationMs = Minutes(480) },
    };

    public List<MissionRow> Missions { get; set; } = new()
    {
        new() { Type = MissionType.NpcPatrol, RowId = "CC10_NPC_PATROL_V1", StaminaCost = 10, DurationMs = Minutes(30), Gold = 300, Materials = 200, DailyLimit = 3, RefreshMs = Hours(8), UnlockTavernLevel = 2, NodeId = "patrol_road" },
        new() { Type = MissionType.RelicRescue, RowId = "CC10_NPC_RELIC_RESCUE_V1", StaminaCost = 10, DurationMs = Minutes(60), Gold = 300, Materials = 200, DailyLimit = 2, RefreshMs = Hours(12), UnlockTavernLevel = 4, NodeId = "ruined_shrine" },
        // NodeId is "titan_vein_depths" (Central Realm), NOT "titan_vein" (Inner Reach) - the packet's cargo table
        // (CC10_BETA_MECHANICS_PACKET_SUPERSEDING_BE_b49d1bd6_2026-09-27.md §4) binds Titan-vein Courier/Vein Convoy
        // to the Central band (30% intercept), so the mission's own target node's phase must actually be Central for
        // AssignMission's ThreatBandFor/NpcPoolFor and ScoutCargo's intercept lookup to agree with it.
        new() { Type = MissionType.VeinConvoy, RowId = "CC10_NPC_VEIN_CONVOY_V1", StaminaCost = 10, DurationMs = Minutes(120), Gold = 300, Materials = 200, DailyLimit = 1, RefreshMs = Hours(24), UnlockTavernLevel = 6, NodeId = "titan_vein_depths" },
    };

    // ---- STRUCTURAL values (no currency)
    public List<MapNodeRow> Nodes { get; set; } = new()
    {
        new() { NodeId = "hub", RegionId = "frontier", IsStart = true, Neighbors = new[] { "patrol_road" }, Phase = MapPhase.HomeOutpost, EncounterBand = "Tutorial", LayoutX = 0, LayoutY = 0 },
        new() { NodeId = "patrol_road", RegionId = "frontier", Neighbors = new[] { "hub", "ruined_shrine" }, Phase = MapPhase.OuterMarches, EncounterBand = "Outer", LayoutX = 1, LayoutY = 0 },
        new() { NodeId = "ruined_shrine", RegionId = "frontier", Neighbors = new[] { "patrol_road", "titan_vein" }, Phase = MapPhase.OuterMarches, EncounterBand = "Outer", LayoutX = 2, LayoutY = 0 },
        new() { NodeId = "titan_vein", RegionId = "frontier", Neighbors = new[] { "ruined_shrine", "inner_hollow", "titan_vein_depths" }, Phase = MapPhase.InnerReach, EncounterBand = "Inner", LayoutX = 3, LayoutY = 0 },
        // The Vein Convoy mission's real target: adjacent to titan_vein (Inner) but itself Central Realm band, so its
        // HP/damage multiplier, NPC pool and cargo intercept rate (30%) are all the approved Central values, not
        // Inner's. Not a contest district - those stay the three fixed central_* nodes below.
        new() { NodeId = "titan_vein_depths", RegionId = "central", Neighbors = new[] { "titan_vein" }, Phase = MapPhase.CentralRealm, EncounterBand = "Central", LayoutX = 4, LayoutY = 1 },
        new() { NodeId = "inner_hollow", RegionId = "frontier", Neighbors = new[] { "titan_vein", "central_ashfall", "central_ember", "central_ironquarry" }, Phase = MapPhase.InnerReach, EncounterBand = "Inner", LayoutX = 4, LayoutY = 0 },
        new() { NodeId = "central_ashfall", RegionId = "central", Neighbors = new[] { "inner_hollow" }, Phase = MapPhase.CentralRealm, EncounterBand = "Central", IsContestDistrict = true, LayoutX = 5, LayoutY = -1 },
        new() { NodeId = "central_ember", RegionId = "central", Neighbors = new[] { "inner_hollow" }, Phase = MapPhase.CentralRealm, EncounterBand = "Central", IsContestDistrict = true, LayoutX = 5, LayoutY = 0 },
        new() { NodeId = "central_ironquarry", RegionId = "central", Neighbors = new[] { "inner_hollow" }, Phase = MapPhase.CentralRealm, EncounterBand = "Central", IsContestDistrict = true, LayoutX = 5, LayoutY = 1 },
    };

    /// <summary>The approved BS research catalog (CC10_BETA_RESEARCH_INTERCEPT_MINIGAME_DECISION_2026-09-27.md §1).
    /// "Frontier Registry" and "Central Realm unlocked" are the same milestone this module already models as the
    /// CentralRealm phase unlock (Tavern level 7 - see PhaseUnlocks's own doc comment); IND_CODEX_01 and
    /// IND_EXPEDITION_01 both gate on it, matching the catalog naming it twice at increasing prerequisite depth.
    /// Guild rows gate on the STARTING PLAYER's own phase/top-three status (guild research has no separate
    /// guild-level phase concept in this beta - see CC10FrontierService.WorldMap.cs's flagged-gap comment).</summary>
    public List<ResearchNodeRow> ResearchNodes { get; set; } = new()
    {
        new() { NodeId = "IND_CAPACITY_01", Scope = ResearchScope.Individual, Approved = true, RequiredTavernLevel = 3, Gold = 200, Materials = 100, DurationMs = Minutes(30) },
        new() { NodeId = "IND_CONSTRUCTION_01", Scope = ResearchScope.Individual, Approved = true, Prerequisites = new[] { "IND_CAPACITY_01" }, RequiredTavernLevel = 5, Gold = 300, Materials = 150, DurationMs = Minutes(45) },
        new() { NodeId = "IND_CODEX_01", Scope = ResearchScope.Individual, Approved = true, Prerequisites = new[] { "IND_CONSTRUCTION_01" }, RequiredPhase = MapPhase.CentralRealm, Gold = 400, Materials = 200, DurationMs = Minutes(60) },
        new() { NodeId = "IND_EXPEDITION_01", Scope = ResearchScope.Individual, Approved = true, Prerequisites = new[] { "IND_CODEX_01" }, RequiredPhase = MapPhase.CentralRealm, Gold = 500, Materials = 250, DurationMs = Minutes(90) },
        new() { NodeId = "GUILD_TERRITORY_01", Scope = ResearchScope.Guild, Approved = true, RequiredPlayerPhase = MapPhase.CentralRealm, RequiresTopThreeGuild = true, Gold = 500, Materials = 300, DurationMs = Hours(1) },
        new() { NodeId = "GUILD_RESEARCH_01", Scope = ResearchScope.Guild, Approved = true, Prerequisites = new[] { "GUILD_TERRITORY_01" }, Gold = 700, Materials = 400, DurationMs = Hours(2) },
        new() { NodeId = "GUILD_CHRONICLE_01", Scope = ResearchScope.Guild, Approved = true, Prerequisites = new[] { "GUILD_RESEARCH_01" }, Gold = 900, Materials = 500, DurationMs = Hours(3) },
    };

    /// <summary>The approved threat curve (CC10_BETA_WORLD_MAP_THREAT_CURVE_DECISION_2026-09-27.md §1) and the
    /// approved per-band cargo NPC intercept rate (CC10_BETA_RESEARCH_INTERCEPT_MINIGAME_DECISION_2026-09-27.md §2) -
    /// separate concerns on the same band, kept in one row since both key off MapPhase.</summary>
    public List<ThreatBandRow> ThreatBands { get; set; } = new()
    {
        new() { Phase = MapPhase.HomeOutpost, BandName = "Tutorial", HpMultiplier = 0.75, DamageMultiplier = 0.75, RewardMultiplier = 1.0, AiDifficultyTier = "Novice", NpcInterceptPercent = 0 },
        new() { Phase = MapPhase.OuterMarches, BandName = "Outer", HpMultiplier = 1.00, DamageMultiplier = 1.00, RewardMultiplier = 1.0, AiDifficultyTier = "Apprentice", NpcInterceptPercent = 10 },
        new() { Phase = MapPhase.InnerReach, BandName = "Inner", HpMultiplier = 1.15, DamageMultiplier = 1.10, RewardMultiplier = 1.0, AiDifficultyTier = "Veteran", NpcInterceptPercent = 20 },
        new() { Phase = MapPhase.CentralRealm, BandName = "Central", HpMultiplier = 1.30, DamageMultiplier = 1.20, RewardMultiplier = 1.0, AiDifficultyTier = "Master", NpcInterceptPercent = 30 },
    };

    /// <summary>Test-only override: forces InterceptRoll's rate regardless of the cargo's real band, so a test can force
    /// a deterministic Intercepted/Delivered outcome without depending on a specific node's real band percentage.
    /// Production wiring never sets this (defaults null = use the real per-band rate).</summary>
    public int? NpcInterceptPercentOverrideForTests { get; set; }

    public ThreatBandRow ThreatBandFor(MapPhase phase) => ThreatBands.First(b => b.Phase == phase);

    /// <summary>The ten approved NPC encounter pools (docs §2). Lane counts follow the band exactly: Tutorial 2/2/2,
    /// Outer 3/3/3, Inner 4/4/4, Central 5/5/5.</summary>
    public List<NpcPoolRow> NpcPools { get; set; } = new()
    {
        new() { PoolName = "Ashen Initiates", Band = MapPhase.HomeOutpost, EncounterType = "Tutorial patrol", Archetype = "Balanced", LaneFront = 2, LaneMiddle = 2, LaneBack = 2 },
        new() { PoolName = "Ashroad Bandits", Band = MapPhase.OuterMarches, EncounterType = "Patrol", Archetype = "Aggressive", LaneFront = 3, LaneMiddle = 3, LaneBack = 3 },
        new() { PoolName = "Vein Wolves", Band = MapPhase.OuterMarches, EncounterType = "Patrol", Archetype = "Balanced", LaneFront = 3, LaneMiddle = 3, LaneBack = 3 },
        new() { PoolName = "Ruin Wardens", Band = MapPhase.OuterMarches, EncounterType = "Patrol", Archetype = "Defensive", LaneFront = 3, LaneMiddle = 3, LaneBack = 3 },
        new() { PoolName = "Ironroot Druids", Band = MapPhase.InnerReach, EncounterType = "Relic guard", Archetype = "Defensive", LaneFront = 4, LaneMiddle = 4, LaneBack = 4 },
        new() { PoolName = "Bone Legion", Band = MapPhase.InnerReach, EncounterType = "Relic guard", Archetype = "Aggressive", LaneFront = 4, LaneMiddle = 4, LaneBack = 4 },
        new() { PoolName = "Titanbound Marauders", Band = MapPhase.InnerReach, EncounterType = "Relic guard", Archetype = "Tactical", LaneFront = 4, LaneMiddle = 4, LaneBack = 4 },
        new() { PoolName = "Olympus Envoy", Band = MapPhase.CentralRealm, EncounterType = "Vein guardian", Archetype = "Tactical", LaneFront = 5, LaneMiddle = 5, LaneBack = 5 },
        new() { PoolName = "Elder Dragon", Band = MapPhase.CentralRealm, EncounterType = "Vein guardian", Archetype = "Balanced", LaneFront = 5, LaneMiddle = 5, LaneBack = 5 },
        new() { PoolName = "Titan Warden", Band = MapPhase.CentralRealm, EncounterType = "Vein guardian", Archetype = "Defensive", LaneFront = 5, LaneMiddle = 5, LaneBack = 5 },
    };

    /// <summary>Deterministic pool pick within a band: the same encounter seed always resolves to the same pool. Never
    /// client-chosen, never random per-request.</summary>
    public NpcPoolRow NpcPoolFor(MapPhase band, string encounterSeed)
    {
        var pools = NpcPools.Where(p => p.Band == band).OrderBy(p => p.PoolName, StringComparer.Ordinal).ToList();
        string hex = CC10Hashing.Sha256Hex(encounterSeed + "|npcPool").Substring(0, 8);
        long value = long.Parse(hex, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture);
        return pools[(int)(value % pools.Count)];
    }

    public List<string> TerritoryIds { get; set; } = new() { "territory.ashen_ridge", "territory.ember_hollow", "territory.iron_quarry" };

    /// <summary>§1's four phase rows. "Dispatch Board" (Phase 2) is the same Tavern level-5->6 milestone the canonical
    /// 1-10 project track already names for Vein Convoy's unlock; "Frontier Registry" (Phase 3) is modelled the same
    /// way one level later (6->7 the doc's own Tavern-level-7 condition, so the registry milestone is that same
    /// level - no separate, un-authored Tavern row is invented).</summary>
    public List<PhaseUnlockRow> PhaseUnlocks { get; set; } = new()
    {
        new() { Phase = MapPhase.HomeOutpost, RequiredTavernLevel = 1, RequiredCampaignChapter = 0 },
        new() { Phase = MapPhase.OuterMarches, RequiredTavernLevel = 3, RequiredCampaignChapter = 1 },
        new() { Phase = MapPhase.InnerReach, RequiredTavernLevel = 5, RequiredCampaignChapter = 2 },
        new() { Phase = MapPhase.CentralRealm, RequiredTavernLevel = 7, RequiredCampaignChapter = 3 },
    };

    /// <summary>The World Map catalog version fed into the deterministic hotspot-id formula (§3): mapCatalogVersion +
    /// regionId + serverCycleKey + hotspotOrdinal. Bumping this reshuffles every hotspot placement deterministically -
    /// it is catalog data, not a per-request value.</summary>
    public string MapCatalogVersion { get; set; } = "worldmap-beta-1";
    public int HotspotOrdinalsPerNode { get; set; } = 1;

    /// <summary>D328/CR-106: r2 is active. r1 is rejected because no approved compatibility-window
    /// end or migration deployment has been supplied; accepting it would make the ruleset boundary ambiguous.</summary>
    public string RulesetVersion { get; set; } = "ruleset-2";
    public List<string> AcceptedLegacyRulesetVersions { get; set; } = new();
    /// <summary>Reserved for a separately approved compatibility window; zero means no legacy acceptance.</summary>
    public long LegacyRulesetAcceptanceUntilUtcMs { get; set; }
    public long MissionExpiryAfterReadyMs { get; set; } = Hours(24);
    public long CargoGraceMs { get; set; } = Hours(24);
    public int MemberContributionsPerWindow { get; set; } = 1;
    public int TerritoryPointsPerContribution { get; set; } = 1;
    public int RankingPointsPerEvent { get; set; } = 1;
    public int RankingTopN { get; set; } = 100;
    /// <summary>Vein Relay's approved 30-second maximum active session time (docs §1), measured from Start, not
    /// Create.</summary>
    public long MinigameSessionTtlMs { get; set; } = 30_000;
    public int MinigameRounds { get; set; } = 12;
    public int MinigameSuccessThreshold { get; set; } = 9;
    public int MinigamePointsPerCorrect { get; set; } = 100;
    public int MinigameMaxScore { get; set; } = 1_200;
    /// <summary>10-minute server cooldown after Failed, Expired, or Abandoned before a new session may start (docs §4).</summary>
    public long MinigameCooldownMs { get; set; } = Minutes(10);
    public int MaxTamperStrikes { get; set; } = 3;
    public long ClockBackwardToleranceMs { get; set; } = 2_000;

    public static long Minutes(int m) => m * 60_000L;
    public static long Hours(int h) => h * 3_600_000L;

    /// <summary>The packet's per-level active-mission slot cap (§5): L1-3 = 2, L4-7 = 3, L8-9 = 4, L10 = 5. A mission
    /// counts against its slot while Active (assigned, not yet Completed/Claimed/Failed/Abandoned/Expired).</summary>
    public int MaxActiveMissionsForLevel(int level) => level switch
    {
        <= 3 => 2,
        <= 7 => 3,
        <= 9 => 4,
        _ => 5,
    };

    public MissionRow MissionFor(MissionType type) => Missions.First(m => m.Type == type);
    public TavernStepRow? TavernStep(int fromLevel) => TavernSteps.FirstOrDefault(s => s.FromLevel == fromLevel);
    public ResearchNodeRow? ResearchNode(string nodeId, ResearchScope scope) =>
        ResearchNodes.FirstOrDefault(n => n.NodeId == nodeId && n.Scope == scope);
    public MapNodeRow? Node(string nodeId) => Nodes.FirstOrDefault(n => n.NodeId == nodeId);

    /// <summary>Refuses a catalog that contradicts the locked authority record. Returns the first violation or null.</summary>
    public string? Validate()
    {
        if (GoldCapPerUtcDay != 900) return "GoldCapPerUtcDay must be the shared 900 Gold UTC-day cap.";
        if (ExpeditionBaseGold != 300 || ExpeditionBaseMaterials != 200) return "Expedition base reward must be 300 Gold / 200 Materials.";
        if (MaxExpeditionGoldPerReport < ExpeditionBaseGold || MaxExpeditionGoldPerReport > GoldCapPerUtcDay) return "MaxExpeditionGoldPerReport out of range.";
        if (CampaignMaterialsSourceTotal != 2300 || CampaignMaterialsRows.Values.Sum() != 2300) return "Campaign Materials source must total exactly 2,300.";
        if (CampaignMaterialsRows.Values.Any(v => v <= 0)) return "Campaign Materials rows must be positive.";
        if (TavernMaxLevel != 10 || TavernSteps.Count != 9) return "Tavern track must be levels 1-10 (9 steps).";
        if (TavernSteps.Sum(s => (long)s.Gold) != 5400 || TavernSteps.Sum(s => (long)s.Materials) != 5400) return "Tavern total must be 5,400 Gold + 5,400 Materials.";
        if (TavernSteps.Sum(s => s.DurationMs) != Minutes(26 * 60 + 45)) return "Tavern total time must be 26h45m.";
        for (int i = 0; i < TavernSteps.Count; i++)
        {
            if (TavernSteps[i].FromLevel != i + 1) return "Tavern steps must be consecutive from level 1.";
        }

        if (Missions.Count != 3) return "Exactly the three locked mission rows are allowed.";
        foreach (var m in Missions)
        {
            if (m.StaminaCost != 10 || m.Gold != 300 || m.Materials != 200) return $"{m.RowId}: locked 10 Stamina / 300 Gold / 200 Materials.";
            if (m.DailyLimit <= 0 || m.RefreshMs != Hours(24) / m.DailyLimit) return $"{m.RowId}: refresh must be 24h / daily limit.";
            if (Node(m.NodeId) == null) return $"{m.RowId}: unknown node.";
        }

        if (MissionFor(MissionType.NpcPatrol).DurationMs != Minutes(30) || MissionFor(MissionType.NpcPatrol).DailyLimit != 3) return "Patrol row is locked at 30m / 3 per day.";
        if (MissionFor(MissionType.RelicRescue).DurationMs != Minutes(60) || MissionFor(MissionType.RelicRescue).DailyLimit != 2) return "Rescue row is locked at 60m / 2 per day.";
        if (MissionFor(MissionType.VeinConvoy).DurationMs != Minutes(120) || MissionFor(MissionType.VeinConvoy).DailyLimit != 1) return "Convoy row is locked at 120m / 1 per day.";

        foreach (var n in ResearchNodes)
        {
            if (!n.Approved && (n.Gold != 0 || n.Materials != 0 || n.DurationMs != 0 || n.RequiredContributionPoints != 0))
                return $"{n.NodeId}: an unapproved row must be 0 cost / 0 effect.";
        }

        if (ThreatBands.Count != 4 || ThreatBands.Select(b => b.Phase).Distinct().Count() != 4) return "Exactly one threat band per World Map phase is required.";
        var tutorial = ThreatBandFor(MapPhase.HomeOutpost); var outer = ThreatBandFor(MapPhase.OuterMarches);
        var inner = ThreatBandFor(MapPhase.InnerReach); var central = ThreatBandFor(MapPhase.CentralRealm);
        if (tutorial.HpMultiplier != 0.75 || tutorial.DamageMultiplier != 0.75) return "Tutorial/Entry band must be HP 0.75 / damage 0.75.";
        if (outer.HpMultiplier != 1.00 || outer.DamageMultiplier != 1.00) return "Outer band must be HP 1.00 / damage 1.00.";
        if (inner.HpMultiplier != 1.15 || inner.DamageMultiplier != 1.10) return "Inner band must be HP 1.15 / damage 1.10.";
        if (central.HpMultiplier != 1.30 || central.DamageMultiplier != 1.20) return "Central band must be HP 1.30 / damage 1.20.";
        if (ThreatBands.Any(b => b.RewardMultiplier != 1.0)) return "Every band's reward multiplier must be exactly 1.0.";

        if (NpcPools.Count != 10) return "Exactly ten approved NPC pools are required.";
        if (NpcPools.Count(p => p.Band == MapPhase.HomeOutpost) != 1) return "Home Outpost must have exactly one NPC pool (Ashen Initiates).";
        if (NpcPools.Count(p => p.Band == MapPhase.OuterMarches) != 3) return "Outer Marches must have exactly three NPC pools.";
        if (NpcPools.Count(p => p.Band == MapPhase.InnerReach) != 3) return "Inner Reach must have exactly three NPC pools.";
        if (NpcPools.Count(p => p.Band == MapPhase.CentralRealm) != 3) return "Central Realm must have exactly three NPC pools.";
        foreach (var pool in NpcPools)
        {
            int expectedLanes = pool.Band switch { MapPhase.HomeOutpost => 2, MapPhase.OuterMarches => 3, MapPhase.InnerReach => 4, MapPhase.CentralRealm => 5, _ => -1 };
            if (pool.LaneFront != expectedLanes || pool.LaneMiddle != expectedLanes || pool.LaneBack != expectedLanes)
            {
                return $"{pool.PoolName}: lane counts must be {expectedLanes}/{expectedLanes}/{expectedLanes} for its band.";
            }
        }

        if (NpcPools.Select(p => p.PoolName).Distinct().Count() != NpcPools.Count) return "NPC pool names must be unique.";

        if (MinigameSessionTtlMs != 30_000) return "Vein Relay session duration must be exactly 30 seconds.";
        if (MinigameRounds != 12) return "Vein Relay must have exactly 12 rounds.";
        if (MinigameSuccessThreshold != 9) return "Vein Relay success threshold must be 9 of 12 correct.";
        if (MinigamePointsPerCorrect != 100) return "Vein Relay score must be correctSelections x 100.";
        if (MinigameMaxScore != 1_200) return "Vein Relay max score must be 1,200 (12 x 100).";
        if (MinigameCooldownMs != Minutes(10)) return "Vein Relay retry cooldown must be exactly 10 minutes.";

        var expectedSlotsByLevel = new Dictionary<int, int> { [1] = 2, [2] = 2, [3] = 2, [4] = 3, [5] = 3, [6] = 3, [7] = 3, [8] = 4, [9] = 4, [10] = 5 };
        foreach (var (level, expectedSlots) in expectedSlotsByLevel)
        {
            if (MaxActiveMissionsForLevel(level) != expectedSlots)
            {
                return $"Tavern level {level} must allow exactly {expectedSlots} active missions.";
            }
        }

        if (tutorial.NpcInterceptPercent != 0 || outer.NpcInterceptPercent != 10 || inner.NpcInterceptPercent != 20 || central.NpcInterceptPercent != 30)
        {
            return "NPC intercept rate must be Home Outpost 0% / Outer 10% / Inner 20% / Central 30%.";
        }

        if (PhaseUnlocks.Select(p => p.Phase).Distinct().Count() != 4) return "Exactly the four World Map phases must be authored.";
        foreach (var p in PhaseUnlocks)
        {
            var prior = PhaseUnlocks.Where(x => x.Phase < p.Phase).ToList();
            if (prior.Any(x => x.RequiredTavernLevel >= p.RequiredTavernLevel)) return $"Phase {p.Phase}: unlock levels must strictly increase with phase.";
        }

        if (Nodes.Select(n => (n.LayoutX, n.LayoutY)).Distinct().Count() != Nodes.Count)
        {
            return "Every World Map node must have a unique layout position - no two nodes may share a coordinate.";
        }

        var contestDistricts = Nodes.Where(n => n.IsContestDistrict).ToList();
        if (contestDistricts.Count != 3) return "Central Realm must have exactly three fixed contest districts.";
        if (contestDistricts.Any(n => n.Phase != MapPhase.CentralRealm)) return "A contest district must be a Central Realm node.";
        foreach (var node in Nodes)
        {
            if (!node.IsStart && node.Neighbors.Length == 0) return $"{node.NodeId}: every non-start node needs at least one neighbor (adjacency-only expansion).";
            foreach (string neighbor in node.Neighbors)
            {
                if (Node(neighbor) == null) return $"{node.NodeId}: neighbor '{neighbor}' does not exist.";
            }
        }

        return null;
    }
}

public interface ICC10RowCatalog
{
    CC10RowSet Rows { get; }
}

public sealed class StaticCC10RowCatalog : ICC10RowCatalog
{
    public StaticCC10RowCatalog(CC10RowSet? rows = null)
    {
        Rows = rows ?? new CC10RowSet();
    }

    public CC10RowSet Rows { get; }
}
