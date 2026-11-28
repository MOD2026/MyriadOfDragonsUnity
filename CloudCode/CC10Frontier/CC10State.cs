using Newtonsoft.Json;

namespace MyriadOfDragons.CloudCode.CC10Frontier;

/// <summary>Common shape of every server-owned CC10 document (player, guild, season): a monotonically increasing
/// StateVersion (the client-visible compare-and-swap value), the last server UTC the document was committed at (monotonic
/// clock guard), a bounded request ledger for idempotent replay, and a receipt store + permanent receipt index that make
/// settlements unique by (namespace, entity, attempt, reward contract, settlement version).</summary>
public abstract class FrontierDocBase
{
    public const int MaxRequestLedger = 256;
    public const int MaxStoredReceipts = 200;

    [JsonProperty("stateVersion")] public long StateVersion { get; set; }
    [JsonProperty("lastServerUtcMs")] public long LastServerUtcMs { get; set; }
    [JsonProperty("requestLedger")] public List<RequestRecord> RequestLedger { get; set; } = new();
    [JsonProperty("receipts")] public List<CC10Receipt> Receipts { get; set; } = new();
    /// <summary>receipt key -> receipt id. NEVER trimmed: it is what makes a settlement unique for the life of the entity.</summary>
    [JsonProperty("receiptIndex")] public Dictionary<string, string> ReceiptIndex { get; set; } = new();
    [JsonProperty("rankingOutbox")] public List<RankingEvent> RankingOutbox { get; set; } = new();
    [JsonProperty("nextRankingSeq")] public long NextRankingSeq { get; set; } = 1;

    /// <summary>Set by the store on load; not part of the persisted document.</summary>
    [JsonIgnore] public string? VersionToken { get; set; }
}

public sealed class RequestRecord
{
    [JsonProperty("requestId")] public string RequestId { get; set; } = string.Empty;
    [JsonProperty("action")] public string Action { get; set; } = string.Empty;
    [JsonProperty("receiptKey")] public string ReceiptKey { get; set; } = string.Empty;
    [JsonProperty("receiptId")] public string ReceiptId { get; set; } = string.Empty;
}

public sealed class RankingEvent
{
    [JsonProperty("seq")] public long Seq { get; set; }
    [JsonProperty("eventId")] public string EventId { get; set; } = string.Empty;
    [JsonProperty("scope")] public RankingScope Scope { get; set; }
    [JsonProperty("kind")] public string Kind { get; set; } = string.Empty;
    [JsonProperty("subject")] public string SubjectPseudonym { get; set; } = string.Empty;
    [JsonProperty("points")] public int Points { get; set; }
    [JsonProperty("sourceReceiptId")] public string SourceReceiptId { get; set; } = string.Empty;
    [JsonProperty("serverUtcMs")] public long ServerUtcMs { get; set; }
}

public sealed class GoldLedgerState
{
    [JsonProperty("dayKey")] public string DayKey { get; set; } = string.Empty;
    [JsonProperty("cc10Gold")] public int Cc10Gold { get; set; }
    [JsonProperty("expeditionGold")] public int ExpeditionGold { get; set; }
}

public sealed class PlayerFrontierState : FrontierDocBase
{
    public const int MaxJournal = 100;
    public const int MaxUsedAttempts = 500;

    [JsonProperty("tavern")] public TavernDto Tavern { get; set; } = new();
    [JsonProperty("gold")] public GoldLedgerState Gold { get; set; } = new();
    [JsonProperty("missions")] public List<MissionDto> Missions { get; set; } = new();
    [JsonProperty("nextMissionSeq")] public long NextMissionSeq { get; set; } = 1;
    [JsonProperty("spots")] public List<NpcSpotDto> Spots { get; set; } = new();
    [JsonProperty("spotsDayKey")] public string SpotsDayKey { get; set; } = string.Empty;
    /// <summary>Assignments per mission type in the current UTC day (key = "type"), reset when DayCountKey rolls.</summary>
    [JsonProperty("dayCounts")] public Dictionary<string, int> DayCounts { get; set; } = new();
    [JsonProperty("dayCountKey")] public string DayCountKey { get; set; } = string.Empty;
    [JsonProperty("lastAssignedUtcMs")] public Dictionary<string, long> LastAssignedUtcMs { get; set; } = new();
    [JsonProperty("discoveredNodes")] public Dictionary<string, long> DiscoveredNodes { get; set; } = new();
    [JsonProperty("research")] public List<ResearchDto> Research { get; set; } = new();
    /// <summary>Per-node start counter: makes every start/complete/cancel receipt unique across restarts of the same node.</summary>
    [JsonProperty("researchAttempts")] public Dictionary<string, int> ResearchAttempts { get; set; } = new();
    [JsonProperty("cargo")] public List<CargoDto> Cargo { get; set; } = new();
    [JsonProperty("nextCargoSeq")] public long NextCargoSeq { get; set; } = 1;
    [JsonProperty("minigame")] public MinigameSessionDto? Minigame { get; set; }
    /// <summary>10-minute server cooldown after a Failed/Expired/Abandoned minigame session (BS §3 cooldown/anti-replay).</summary>
    [JsonProperty("minigameCooldownUntilUtcMs")] public long MinigameCooldownUntilUtcMs { get; set; }
    [JsonProperty("nextMinigameSeq")] public long NextMinigameSeq { get; set; } = 1;
    [JsonProperty("usedBattleAttemptIds")] public List<string> UsedBattleAttemptIds { get; set; } = new();
    [JsonProperty("tamperStrikes")] public int TamperStrikes { get; set; }
    [JsonProperty("journal")] public List<JournalEntryDto> Journal { get; set; } = new();

    // ---- World Map (docs/CC10_BETA_WORLD_MAP_PHASE_MODEL_2026-09-27.md) ----
    /// <summary>Monotonic - PhaseUnlocked is irreversible (§8); only ever advances forward.</summary>
    [JsonProperty("mapPhase")] public MapPhase MapPhase { get; set; } = MapPhase.HomeOutpost;
    /// <summary>Client-reported, monotonic, set-once-per-chapter flag - see CC10FrontierService.WorldMap.cs's header
    /// comment for why Campaign completion cannot be independently server-verified without touching Save/PlayerProfile.</summary>
    [JsonProperty("campaignChaptersReported")] public HashSet<int> CampaignChaptersReported { get; set; } = new();
    /// <summary>Node id -> UTC ms first Owned. A prior location is never removed from this set - no relocation,
    /// no abandonment, no ownership transfer exists in beta (§2.5).</summary>
    [JsonProperty("ownedNodes")] public Dictionary<string, long> OwnedNodes { get; set; } = new();
    /// <summary>Owned nodes that themselves have at least one further Owned neighbour ("Expanded" per §8's node
    /// state machine, distinct from a frontier Owned node with no further expansion yet).</summary>
    [JsonProperty("expandedNodes")] public HashSet<string> ExpandedNodes { get; set; } = new();
    [JsonProperty("worldMapCatalogVersion")] public string WorldMapCatalogVersion { get; set; } = string.Empty;
    [JsonProperty("worldMapBaseNodeId")] public string? WorldMapBaseNodeId { get; set; }
    [JsonProperty("worldMapRelocationCooldownUntilUtcMs")] public long WorldMapRelocationCooldownUntilUtcMs { get; set; }
    [JsonProperty("worldMapScoutedNodes")] public HashSet<string> WorldMapScoutedNodes { get; set; } = new();
    [JsonProperty("frontierActionCurrent")] public int FrontierActionCurrent { get; set; } = 60;
    [JsonProperty("frontierActionLastAccrualUtcMs")] public long FrontierActionLastAccrualUtcMs { get; set; }
    [JsonProperty("worldMapScoutDayKey")] public string WorldMapScoutDayKey { get; set; } = string.Empty;
    [JsonProperty("worldMapScoutCount")] public int WorldMapScoutCount { get; set; }
    [JsonProperty("worldMapPendingScouts")] public List<WorldMapScoutDto> WorldMapPendingScouts { get; set; } = new();
    [JsonProperty("worldMapRaidDayKey")] public string WorldMapRaidDayKey { get; set; } = string.Empty;
    [JsonProperty("worldMapRaidCount")] public int WorldMapRaidCount { get; set; }
}

public sealed class GuildFrontierState : FrontierDocBase
{
    [JsonProperty("guildPseudonym")] public string GuildPseudonym { get; set; } = string.Empty;
    /// <summary>Verified membership snapshot, stored as PSEUDONYMS only (guild documents are readable by clients; raw
    /// player ids never leave the verification step).</summary>
    [JsonProperty("membershipEpoch")] public long MembershipEpoch { get; set; }
    [JsonProperty("membershipExpiresUtcMs")] public long MembershipExpiresUtcMs { get; set; }
    [JsonProperty("memberPseudonyms")] public List<string> MemberPseudonyms { get; set; } = new();
    [JsonProperty("territories")] public List<TerritoryDto> Territories { get; set; } = new();
    [JsonProperty("research")] public List<ResearchDto> Research { get; set; } = new();
    /// <summary>Per-node start count, exactly like PlayerFrontierState.ResearchAttempts: a Cancel-then-restart on the
    /// same node must get a fresh receipt key, never collide with (and be silently replayed as) the prior attempt's.</summary>
    [JsonProperty("researchAttempts")] public Dictionary<string, int> ResearchAttempts { get; set; } = new();
}

/// <summary>Guild view of a territory lives in the season-independent TerritoryBoard so ownership/contest state is
/// shared between guilds (first valid CAS wins).</summary>
public sealed class TerritoryBoardState : FrontierDocBase
{
    [JsonProperty("territories")] public List<TerritoryDto> Territories { get; set; } = new();
}

/// <summary>Shared cross-guild state for the Central Realm's three fixed contest districts (§5) - same reasoning as
/// TerritoryBoardState: contest ownership is contested BETWEEN guilds, so it cannot live on any one guild's own
/// document, or "first valid CAS wins" would mean nothing.</summary>
public sealed class ContestBoardState : FrontierDocBase
{
    [JsonProperty("districts")] public List<ContestDistrictState> Districts { get; set; } = new();
}

public sealed class ContestDistrictState
{
    [JsonProperty("districtId")] public string DistrictId { get; set; } = string.Empty;
    [JsonProperty("seasonId")] public string SeasonId { get; set; } = string.Empty;
    [JsonProperty("status")] public ContestStatus Status { get; set; } = ContestStatus.NotEnrolled;
    [JsonProperty("enrolledGuildPseudonym")] public string? EnrolledGuildPseudonym { get; set; }
    [JsonProperty("enrolledUtcMs")] public long EnrolledUtcMs { get; set; }
    [JsonProperty("ownerGuildPseudonym")] public string? OwnerGuildPseudonym { get; set; }
}

public sealed class SeasonScoreState
{
    [JsonProperty("points")] public int Points { get; set; }
    [JsonProperty("lastScoredUtcMs")] public long LastScoredUtcMs { get; set; }
}

public sealed class SeasonEntryState
{
    [JsonProperty("seasonId")] public string SeasonId { get; set; } = string.Empty;
    [JsonProperty("state")] public SeasonState State { get; set; }
    [JsonProperty("createdUtcMs")] public long CreatedUtcMs { get; set; }
    [JsonProperty("transitionUtcMs")] public Dictionary<string, long> TransitionUtcMs { get; set; } = new();
    [JsonProperty("individual")] public Dictionary<string, SeasonScoreState> Individual { get; set; } = new();
    [JsonProperty("guild")] public Dictionary<string, SeasonScoreState> Guild { get; set; } = new();
    /// <summary>Vein Relay's own max-replace ranking track (docs §5: "if a later verified score is higher,
    /// atomically replaces the player's prior minigame score") - kept separate from Individual's purely-additive
    /// per-claim points so the two policies never corrupt each other.</summary>
    [JsonProperty("minigame")] public Dictionary<string, SeasonScoreState> Minigame { get; set; } = new();
    /// <summary>Replay-safe event cursors: highest outbox seq already applied per subject document.</summary>
    [JsonProperty("cursors")] public Dictionary<string, long> Cursors { get; set; } = new();
}

public sealed class RankingSeasonState : FrontierDocBase
{
    [JsonProperty("seasons")] public List<SeasonEntryState> Seasons { get; set; } = new();
}
