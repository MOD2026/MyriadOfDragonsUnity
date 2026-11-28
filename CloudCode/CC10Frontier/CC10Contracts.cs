using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace MyriadOfDragons.CloudCode.CC10Frontier;

// CC10 beta authority layer (docs/CC10_BETA_AUTHORITY_2026-09-27.md). Everything in this module is SERVER-owned:
// clients send commands (requestId + optional expectedStateVersion) and receive DTOs + signed receipts. Client time
// fields exist only for display and are never read by any rule. PlayerProfile/SaveSystem/MatchResult are untouched.

/// <summary>Emergency-disable scope (authority rule 8). Finer than the nine beta systems so an operator can disable
/// e.g. guild research without touching individual research; all map onto the nine authority-table systems.</summary>
[JsonConverter(typeof(StringEnumConverter))]
public enum CC10SystemId
{
    Tavern,
    Missions,
    WorldMap,
    NpcSpots,
    GuildTerritory,
    IndividualResearch,
    GuildResearch,
    IndividualRankings,
    GuildRankings,
    Minigame,
    Cargo,
}

[JsonConverter(typeof(StringEnumConverter))]
public enum MissionType { NpcPatrol, RelicRescue, VeinConvoy }

[JsonConverter(typeof(StringEnumConverter))]
public enum MissionStatus { Active, Completed, Claimed, Failed, Abandoned, Expired }

[JsonConverter(typeof(StringEnumConverter))]
public enum SpotStatus { Available, Bound, Cleared, Expired }

[JsonConverter(typeof(StringEnumConverter))]
public enum CargoStatus { Accepted, Scouting, Active, Delivered, Claimed, Intercepted, Abandoned, Expired, Failed }

[JsonConverter(typeof(StringEnumConverter))]
public enum ResearchStatus { InProgress, Completed }

[JsonConverter(typeof(StringEnumConverter))]
public enum ResearchScope { Individual, Guild }

[JsonConverter(typeof(StringEnumConverter))]
public enum SeasonState { Created, Accepting, Frozen, Published, Archived }

[JsonConverter(typeof(StringEnumConverter))]
/// <summary>Minigame is its OWN ranking track, separate from Individual (1 point per eligible mission/cargo claim,
/// purely additive) - Vein Relay's own ranking rule ("if a later verified score is higher, atomically replaces the
/// player's prior minigame score") is a max-replace policy that would corrupt Individual's additive semantics if
/// blended into the same dictionary. ProjectRankingEventsAsync branches on this scope to apply max-replace instead
/// of the default sum.</summary>
public enum RankingScope { Individual, Guild, Minigame }

[JsonConverter(typeof(StringEnumConverter))]
/// <summary>0=Front, 1=Middle, 2=Back - Vein Relay's lane vocabulary, mirroring Battle's existing three-lane concept
/// (docs: CC10_BETA_MINIGAME_MECHANICS_SUPERSEDING_2026-09-27.md §1) without resolving cards/damage/Energy.</summary>
public enum MinigameLane { Front = 0, Middle = 1, Back = 2 }

[JsonConverter(typeof(StringEnumConverter))]
public enum BattleOutcome { Victory, Loss }

[JsonConverter(typeof(StringEnumConverter))]
public enum ContestStatus { NotEnrolled, Eligible, Enrolled, Active, Resolving, Owned, Disabled }

[JsonConverter(typeof(StringEnumConverter))]
/// <summary>The packet's full 9-state lifecycle. Available is never a session's own Status - it is the client-inferred
/// state when no session document exists yet (no minigame started). CreateMinigameSession creates the session directly
/// in Started (the approved contract has no separate "declare start" server call, so Started IS the moment the session
/// exists and is playable - the same state prior code called "Active"); Active is reserved for a future explicit
/// mid-session checkpoint and is not currently produced by the server. Verified is deliberately separate from Claimed:
/// a verified result is not itself a claim (BS "Claim remains a separate receipt-protected mutation").</summary>
public enum MinigameStatus { Available, Started, Active, Submitted, Verified, Claimed, Failed, Expired, Abandoned }

public static class CC10Errors
{
    public const string AuthenticationRequired = "AUTHENTICATION_REQUIRED";
    public const string InvalidRequest = "INVALID_REQUEST";
    public const string InvalidRequestId = "INVALID_REQUEST_ID";
    public const string RequestIdReused = "REQUEST_ID_REUSED";
    public const string SystemDisabled = "SYSTEM_DISABLED";
    public const string AuthorityUnavailable = "AUTHORITY_UNAVAILABLE";
    public const string AuthorityStale = "AuthorityStale";
    public const string Conflict = "Conflict";
    public const string AlreadyCommitted = "AlreadyCommitted";
    public const string OfflineClaimRejected = "OFFLINE_CLAIM_REJECTED";
    public const string ClockRollback = "CLOCK_ROLLBACK";
    public const string StorageUnavailable = "STORAGE_UNAVAILABLE";
    public const string SigningNotConfigured = "SIGNING_NOT_CONFIGURED";
    public const string UnknownEntity = "UNKNOWN_ENTITY";
    public const string InvalidState = "INVALID_STATE";
    public const string NotReady = "NOT_READY";
    public const string TavernMaxLevel = "TAVERN_MAX_LEVEL";
    public const string ProjectActive = "PROJECT_ACTIVE";
    public const string MissionLocked = "MISSION_LOCKED";
    public const string DailyLimitReached = "DAILY_LIMIT_REACHED";
    public const string RefreshNotReady = "REFRESH_NOT_READY";
    public const string MissionActive = "MISSION_ACTIVE";
    public const string NodeUndiscovered = "NODE_UNDISCOVERED";
    public const string GoldCapExceeded = "GoldCapExceeded";
    public const string AttestationInvalid = "ATTESTATION_INVALID";
    public const string AttestationUnverified = "ATTESTATION_UNVERIFIED";
    public const string AttemptAlreadyUsed = "ATTEMPT_ALREADY_USED";
    public const string TamperLocked = "TAMPER_LOCKED";
    public const string PrerequisiteNotMet = "PREREQUISITE_NOT_MET";
    public const string NotAMember = "NOT_A_MEMBER";
    public const string MembershipInvalid = "MEMBERSHIP_SNAPSHOT_INVALID";
    public const string WindowClosed = "WINDOW_CLOSED";
    public const string WindowOpen = "WINDOW_OPEN";
    public const string ContributionLimitReached = "CONTRIBUTION_LIMIT_REACHED";
    public const string SeasonStateInvalid = "SEASON_STATE_INVALID";
    public const string OperatorRequired = "OPERATOR_REQUIRED";
    public const string SessionExpired = "SESSION_EXPIRED";
    public const string ResultImplausible = "RESULT_IMPLAUSIBLE";
    public const string CargoExpired = "CARGO_EXPIRED";
    public const string PhaseLocked = "PHASE_LOCKED";
    public const string NotAdjacent = "NOT_ADJACENT";
    public const string AlreadyOwned = "ALREADY_OWNED";
    public const string CampaignChapterNotAdvancing = "CAMPAIGN_CHAPTER_NOT_ADVANCING";
    public const string NotEligible = "NOT_ELIGIBLE";
    public const string DistrictTaken = "DISTRICT_TAKEN";
    public const string AlreadyEnrolledElsewhere = "ALREADY_ENROLLED_ELSEWHERE";
    public const string RateLimited = "RATE_LIMITED";
    public const string MinigameCoolingDown = "MINIGAME_COOLING_DOWN";
    public const string MissionSlotsFull = "MISSION_SLOTS_FULL";
    public const string MinigameInvalidStream = "MINIGAME_INVALID_STREAM";
    public const string BaseRequired = "BASE_REQUIRED";
    public const string MarchActive = "MARCH_ACTIVE";
    public const string RelocationCooldownActive = "RELOCATION_COOLDOWN_ACTIVE";
    public const string InsufficientFrontierAction = "INSUFFICIENT_FRONTIER_ACTION";
}

// ------------------------------------------------------------------------------------------------ requests

/// <summary>Base of every mutating command. RequestId is the idempotency key; ExpectedStateVersion (optional) pins
/// the state the client acted on (first valid compare-and-swap wins); ExpectedAuthorityGeneration (optional) makes a
/// reconnecting client reload after an emergency-disable/authority change. ClientDisplayUtcMs is display-only and
/// NEVER read by a rule. OfflineQueued=true marks a command that was built while offline: it is rejected (no offline
/// claims) unless its requestId was already committed, in which case the original receipt is replayed.</summary>
public class CC10Request
{
    public string? RequestId { get; set; }
    public long? ExpectedStateVersion { get; set; }
    public long? ExpectedAuthorityGeneration { get; set; }
    public long? ClientDisplayUtcMs { get; set; }
    public bool OfflineQueued { get; set; }
}

public sealed class AssignMissionRequest : CC10Request
{
    public MissionType MissionType { get; set; }
    public string? SpotId { get; set; }
    /// <summary>Hash of the deck the player will fight with; the attestation must bind to the same value.</summary>
    public string? DeckSnapshotHash { get; set; }
}

public sealed class MissionResultRequest : CC10Request
{
    public string? MissionId { get; set; }
    public BattleAttestation? Attestation { get; set; }
}

public sealed class MissionRequest : CC10Request
{
    public string? MissionId { get; set; }
}

public sealed class NodeRequest : CC10Request
{
    public string? NodeId { get; set; }
}

public sealed class ExpandNodeRequest : CC10Request
{
    public string? NodeId { get; set; }
}

public sealed class ReportCampaignChapterRequest : CC10Request
{
    public int Chapter { get; set; }
}

public sealed class ContestEnrollRequest : CC10Request
{
    public string? GuildId { get; set; }
    public string? DistrictId { get; set; }
    public string? SeasonId { get; set; }
}

public sealed class ContestResolveRequest : CC10Request
{
    public string? DistrictId { get; set; }
}

public sealed class ExpeditionGoldReportRequest : CC10Request
{
    /// <summary>Gold the client's existing Empire Expedition transaction just granted (advisory: it can only USE UP the
    /// shared daily cap, never raise it).</summary>
    public int Gold { get; set; }
}

public sealed class ResearchRequest : CC10Request
{
    public string? NodeId { get; set; }
    public string? GuildId { get; set; }
    /// <summary>Guild research only, only needed by nodes with RequiresTopThreeGuild (e.g. GUILD_TERRITORY_01): the
    /// season whose live ranking snapshot proves the guild is currently top-three.</summary>
    public string? SeasonId { get; set; }
}

public sealed class GuildRequest : CC10Request
{
    public string? GuildId { get; set; }
    public string? TerritoryId { get; set; }
}

public sealed class InstallMembershipRequest : CC10Request
{
    public SignedMembershipSnapshot? Snapshot { get; set; }
}

public sealed class SeasonRequest : CC10Request
{
    public string? SeasonId { get; set; }
}

public sealed class ProjectRankingRequest : CC10Request
{
    public RankingScope Scope { get; set; }
    public string? GuildId { get; set; }
}

public sealed class RankingQueryRequest
{
    public RankingScope Scope { get; set; }
    public string? SeasonId { get; set; }
    public string? GuildId { get; set; }
}

public sealed class GuildQueryRequest
{
    public string? GuildId { get; set; }
}

public sealed class MinigameSessionRequest : CC10Request
{
    public string? SessionId { get; set; }
}

/// <summary>One accepted Vein Relay round input (docs §3). ClientTick is informational only - the server's own
/// receipt tick (ctx.NowMs, via the shared RunAsync pipeline) is server UTC authority.</summary>
public sealed class MinigameActionDto
{
    public int RoundIndex { get; set; }
    public MinigameLane SelectedLane { get; set; }
    public long ClientTick { get; set; }
}

/// <summary>No client score is ever accepted (docs §2, Submitted row) - the server replays <see cref="Actions"/>
/// against its own server-issued seed and computes the score itself. <see cref="TranscriptHash"/> is the client's
/// own claimed canonical hash of the stream; the server recomputes it and a mismatch fails verification (a changed/
/// tampered stream), never trusted at face value.</summary>
public sealed class MinigameSubmitRequest : CC10Request
{
    public string? SessionId { get; set; }
    public List<MinigameActionDto> Actions { get; set; } = new();
    public string? TranscriptHash { get; set; }
}

public sealed class CargoRequest : CC10Request
{
    public string? CargoId { get; set; }
    /// <summary>Deliver only, and only when the server says an encounter is required.</summary>
    public BattleAttestation? Attestation { get; set; }
}

/// <summary>Frozen-MatchResult attestation envelope (authority rule 4). Built by the Battle adapter, verified by the
/// server. It binds mission, encounter, attempt, seed, deck snapshot, ruleset, result hash, replay hash and outcome;
/// client data is advisory until verified.</summary>
public sealed class BattleAttestation
{
    public string? MissionId { get; set; }
    public string? EncounterId { get; set; }
    public string? BattleAttemptId { get; set; }
    public string? EncounterSeed { get; set; }
    public string? DeckSnapshotHash { get; set; }
    public string? RulesetVersion { get; set; }
    public string? MatchResultHash { get; set; }
    public string? ReplayTranscriptHash { get; set; }
    public BattleOutcome Outcome { get; set; }
    /// <summary>SUPERSEDED as of the authenticated-transcript-store pass: verification now FETCHES the transcript
    /// from the trusted store by <see cref="ReplayTranscriptHash"/> reference (<see cref="ITranscriptBlobStore"/>)
    /// rather than trusting whatever the client submits inline here - an inline client-submitted blob can never be
    /// stronger evidence than the seed/deck/ruleset binding already provides, since the client could submit ANY
    /// self-consistent blob+hash pair for a transcript it does not actually hold. Kept only for backward wire
    /// compatibility with older clients; <see cref="HeadlessReplayBattleAttestationVerifier"/> no longer reads it.</summary>
    public string? ReplayTranscriptBlob { get; set; }

    // ---- raw claimed-result fields (additive to this pass's authenticated replay boundary) ----
    // BE's wire attestation previously carried only the opaque MatchResultHash, which cannot itself be replayed or
    // independently re-hashed. These fields let BE construct the exact PureMatchResult CR's ported
    // AttestationCore.AttestationHashing.MatchResultHash expects, so BE can confirm MatchResultHash was genuinely
    // computed from THESE claimed values (not merely well-formed hex) before ever comparing anything to a replay.
    // This is BE's OWN wire envelope, not the frozen engine MatchResult struct - additive, no engine change.
    public int ClaimedTicksTaken { get; set; }
    public int ClaimedPlayerHealthRemaining { get; set; }
    public int ClaimedPlayerMaxHealth { get; set; }
    public int ClaimedEnemyHealthRemaining { get; set; }
    public int ClaimedEnemyMaxHealth { get; set; }
    public string? ClaimedOutcomeReason { get; set; }
}

public sealed class SignedMembershipSnapshot
{
    public string? GuildId { get; set; }
    public long Epoch { get; set; }
    public long IssuedUtcMs { get; set; }
    public long ExpiresUtcMs { get; set; }
    public List<string> MemberPlayerIds { get; set; } = new();
    public string? Signature { get; set; }
}

// ------------------------------------------------------------------------------------------------ DTOs

public sealed class TavernProjectDto
{
    public int FromLevel { get; set; }
    public int ToLevel { get; set; }
    public long StartedUtcMs { get; set; }
    public long ReadyUtcMs { get; set; }
    public int GoldCost { get; set; }
    public int MaterialsCost { get; set; }
    public string ReceiptId { get; set; } = string.Empty;
}

public sealed class TavernDto
{
    public int Level { get; set; } = 1;
    public TavernProjectDto? ActiveProject { get; set; }
    /// <summary>Derived, never client-set: the packet's per-level active-mission cap (L1-3: 2, L4-7: 3, L8-9: 4,
    /// L10: 5), recomputed from the real Tavern level on every command/read. AssignMission enforces this
    /// server-side; the client uses it only to render remaining slots.</summary>
    public int ActiveMissionSlots { get; set; }
}

/// <summary>One row of the read-only 1-10 Tavern cost/duration track catalog, for the client to render the whole
/// track (not just the current level/active project).</summary>
public sealed class TavernLevelRowDto
{
    public int FromLevel { get; set; }
    public int ToLevel { get; set; }
    public int GoldCost { get; set; }
    public int MaterialsCost { get; set; }
    public long DurationMs { get; set; }
}

public sealed class MissionDto
{
    public string MissionId { get; set; } = string.Empty;
    public MissionType Type { get; set; }
    public MissionStatus Status { get; set; }
    public string SpotId { get; set; } = string.Empty;
    public string NodeId { get; set; } = string.Empty;
    public long AssignedUtcMs { get; set; }
    public long ReadyUtcMs { get; set; }
    public long ExpiresUtcMs { get; set; }
    public string EncounterId { get; set; } = string.Empty;
    public string EncounterSeed { get; set; } = string.Empty;
    public string DeckSnapshotHash { get; set; } = string.Empty;
    public string? BattleAttemptId { get; set; }
    public BattleOutcome? Outcome { get; set; }
    public string? CargoId { get; set; }
    public string? ClaimReceiptId { get; set; }
    /// <summary>Additive (never null in a real response): the approved threat band this mission's encounter is bound
    /// to. Battle's real attestation verifier reads this to select the AIDifficultyTier and apply the approved
    /// HP/damage multiplier - CC10 does not compute the resolved NPC stats itself (it owns no NPC base-stat catalog).</summary>
    public ThreatBandDto? ThreatBand { get; set; }
    /// <summary>Additive (never null in a real response): the deterministically-selected named NPC pool this mission's
    /// encounter draws from (docs/CC10_BETA_MECHANICS_PACKET_SUPERSEDING_BE_b49d1bd6_2026-09-27.md). Selection is a pure
    /// function of the mission's own EncounterSeed, so it is stable and reproducible for the verifier/replay.</summary>
    public NpcPoolDto? NpcPool { get; set; }
}

/// <summary>Read-only catalog data for one approved named NPC pool. Shares its band's ThreatBandRow HP/damage/reward
/// multipliers (no separate per-pool multiplier exists) and adds the pool's own encounter flavor and lane composition.</summary>
public sealed class NpcPoolDto
{
    public string PoolName { get; set; } = string.Empty;
    public MapPhase Band { get; set; }
    public string EncounterType { get; set; } = string.Empty;
    public string Archetype { get; set; } = string.Empty;
    public int LaneFront { get; set; }
    public int LaneMiddle { get; set; }
    public int LaneBack { get; set; }
}

/// <summary>Read-only catalog data for one World Map threat band (docs/CC10_BETA_WORLD_MAP_THREAT_CURVE_DECISION_2026-09-27.md).
/// RewardMultiplier is always 1.0 - it changes no existing Gold/Materials contract.</summary>
public sealed class ThreatBandDto
{
    public MapPhase Phase { get; set; }
    public string BandName { get; set; } = string.Empty;
    public double HpMultiplier { get; set; }
    public double DamageMultiplier { get; set; }
    public double RewardMultiplier { get; set; }
    public string AiDifficultyTier { get; set; } = string.Empty;
}

/// <summary>DTO required by WH for the World Map screen. Discovered/Owned/Expanded are independent booleans (not a
/// single enum) so the client can render "visible but not yet owned" (Available) distinctly from Owned - the true
/// server state machine (§8) is Locked/Available/Owned/Expanded, collapsed here to booleans because "Available" and
/// "Discovered" are the same concept in this beta's flat node model (no fog-of-war beyond phase+adjacency).</summary>
public sealed class MapNodeDto
{
    public string NodeId { get; set; } = string.Empty;
    public string RegionId { get; set; } = string.Empty;
    public MapPhase Phase { get; set; }
    public string EncounterBand { get; set; } = string.Empty;
    public bool IsContestDistrict { get; set; }
    public bool Discovered { get; set; }
    public long DiscoveredUtcMs { get; set; }
    public bool PhaseUnlocked { get; set; }
    public bool Available { get; set; }
    public bool Owned { get; set; }
    public long OwnedUtcMs { get; set; }
    public bool Expanded { get; set; }
    public List<string> Neighbors { get; set; } = new();

    // ---- strategic occupancy read data (additive; docs: CC10 World Map occupancy dispatch) ----

    /// <summary>Server-authoritative, hand-authored layout key - never computed or invented client-side. The only
    /// source of a node's on-screen position; identical for every player and every read.</summary>
    public int LayoutX { get; set; }
    public int LayoutY { get; set; }

    /// <summary>Occupant identity, privacy-safe and stable: the CALLING player's own pseudonym when THEY own this
    /// node, null otherwise. This beta's World Map has no cross-player visibility of other players' base positions
    /// (each player's own OwnedNodes is private per-player state, not a shared board) - the only occupant identity
    /// ever exposed here is the caller's own, never another player's raw id, pseudonym, or any other identifying
    /// data. Central Realm contest ownership (a genuinely shared, cross-guild concern) is exposed separately via
    /// <see cref="ContestDistrictDto"/>, never folded into this per-player field.</summary>
    public string? OccupantDisplayId { get; set; }

    // NOTE: no per-node OwnerGuildColorKey here - a player-owned exploration node has no guild-affiliation concept
    // in this beta (PlayerFrontierState carries no guild reference at all; membership lives only on the GUILD's own
    // document, keyed by pseudonym). Guild ownership/color is a real, shared, cross-guild concern only for the
    // three Central Realm contest districts - see ContestDistrictDto.OwnerGuildColorKey below, which resolves the
    // real, already-verified OwnerGuildPseudonym on the shared contest board, never a client-supplied guild.
}

public sealed class PhaseDto
{
    public MapPhase Phase { get; set; }
    public bool Unlocked { get; set; }
    public int RequiredTavernLevel { get; set; }
    public int RequiredCampaignChapter { get; set; }
}

public sealed class ContestDistrictDto
{
    public string DistrictId { get; set; } = string.Empty;
    public ContestStatus Status { get; set; }
    public string? EnrolledGuildPseudonym { get; set; }
    public string? OwnerGuildPseudonym { get; set; }
    public bool CallerGuildEligible { get; set; }

    /// <summary>CC10Hashing.GuildColorKey(EnrolledGuildPseudonym) - null when no guild is enrolled. Server-derived
    /// from the already-verified enrolled guild's own pseudonym on the shared contest board, never client-supplied.</summary>
    public int? EnrolledGuildColorKey { get; set; }

    /// <summary>CC10Hashing.GuildColorKey(OwnerGuildPseudonym) - null when the district has no resolved owner yet.
    /// Same derivation, same guarantee: real, shared, cross-guild ownership data, never invented client-side.</summary>
    public int? OwnerGuildColorKey { get; set; }
}

public sealed class NpcSpotDto
{
    public string SpotId { get; set; } = string.Empty;
    public string NodeId { get; set; } = string.Empty;
    public MissionType MissionType { get; set; }
    public string DayKey { get; set; } = string.Empty;
    public int Slot { get; set; }
    /// <summary>Derived from the bound mission row (spots are not independent faucets).</summary>
    public SpotStatus Status { get; set; }
    public string? BoundMissionId { get; set; }
}

public sealed class ResearchDto
{
    public string NodeId { get; set; } = string.Empty;
    public ResearchScope Scope { get; set; }
    public ResearchStatus Status { get; set; }
    public long StartedUtcMs { get; set; }
    public long ReadyUtcMs { get; set; }
    public long CompletedUtcMs { get; set; }
    /// <summary>Guild research only: contribution ledger keyed by member pseudonym.</summary>
    public Dictionary<string, int> Contributions { get; set; } = new();
}

public sealed class TerritoryDto
{
    public string TerritoryId { get; set; } = string.Empty;
    public string WindowId { get; set; } = string.Empty;
    public long WindowStartUtcMs { get; set; }
    public long WindowEndUtcMs { get; set; }
    public string? OwnerGuildPseudonym { get; set; }
    /// <summary>Contribution points per guild pseudonym for the CURRENT window.</summary>
    public Dictionary<string, int> Contributions { get; set; } = new();
    public Dictionary<string, long> FirstContributionUtcMs { get; set; } = new();
    /// <summary>Members (pseudonyms) that already contributed this window (one contribution per member per window).</summary>
    public List<string> ContributedMembers { get; set; } = new();
}

public sealed class CargoDto
{
    public string CargoId { get; set; } = string.Empty;
    public string MissionId { get; set; } = string.Empty;
    public CargoStatus Status { get; set; }
    public long AcceptedUtcMs { get; set; }
    public long ScoutedUtcMs { get; set; }
    public long DispatchedUtcMs { get; set; }
    public long ArriveUtcMs { get; set; }
    public long ExpiresUtcMs { get; set; }
    public string TargetNodeId { get; set; } = string.Empty;
    public List<string> RouteNodeIds { get; set; } = new();
    public string? DefenseSnapshotHash { get; set; }
    public bool EncounterRequired { get; set; }
    public string EncounterId { get; set; } = string.Empty;
    public string EncounterSeed { get; set; } = string.Empty;
    public string? RaidDayKey { get; set; }
    public int? RaidIndex { get; set; }
    public string? RaidSeed { get; set; }
    /// <summary>Temporary haul held in custody (the Convoy mission's existing reward row). It is NOT in the wallet until
    /// the claim receipt settles it; permanent progression is never exposed.</summary>
    public int HaulGold { get; set; }
    public int HaulMaterials { get; set; }
    public string? ClaimReceiptId { get; set; }
    public string? TerminalReason { get; set; }
}

public sealed class MinigameSessionDto
{
    public string SessionId { get; set; } = string.Empty;
    public string Seed { get; set; } = string.Empty;
    public string RulesetVersion { get; set; } = string.Empty;
    public MinigameStatus Status { get; set; }
    public long CreatedUtcMs { get; set; }
    public long StartedUtcMs { get; set; }
    /// <summary>30-second deadline (docs §1) from <see cref="StartedUtcMs"/>, not from creation - a created-but-not-
    /// yet-started session never expires.</summary>
    public long ExpiresUtcMs { get; set; }
    public int? VerifiedScore { get; set; }
    public int? CorrectSelections { get; set; }
    /// <summary>Set once, on the first genuine Submit attempt - a later resubmission (any requestId) for this same
    /// session is checked against it: an identical stream/hash is a harmless replay, anything else is Conflict
    /// (docs §5).</summary>
    public string? SubmittedTranscriptHash { get; set; }
    public string? StartReceiptId { get; set; }
}

public sealed class GoldLedgerDto
{
    public string DayKey { get; set; } = string.Empty;
    public int Cc10Gold { get; set; }
    public int ExpeditionGold { get; set; }
    public int Cap { get; set; }
    public int Remaining { get; set; }
}

public sealed class JournalEntryDto
{
    public long ServerUtcMs { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string ReceiptId { get; set; } = string.Empty;
}

public sealed class RankingEntryDto
{
    public int Rank { get; set; }
    public string SubjectPseudonym { get; set; } = string.Empty;
    public int Points { get; set; }
}

public sealed class RankingViewDto
{
    public string SeasonId { get; set; } = string.Empty;
    public SeasonState State { get; set; }
    public RankingScope Scope { get; set; }
    public List<RankingEntryDto> Entries { get; set; } = new();
    /// <summary>The caller's own rank (pseudonymous) when present; never any other player's personal data.</summary>
    public RankingEntryDto? You { get; set; }
}

// ------------------------------------------------------------------------------------------------ receipts

/// <summary>Durable settlement record. Unique by player, namespace, entity, attempt, reward contract and settlement
/// version (authority rule 5): <see cref="Key"/>. Amounts are settlement INSTRUCTIONS against the existing wallet
/// contracts (Gold, Materials, Stamina); the client applies a receipt at most once, keyed by <see cref="ReceiptId"/>.</summary>
public sealed class CC10Receipt
{
    [JsonProperty("receiptId")] public string ReceiptId { get; set; } = string.Empty;
    [JsonProperty("key")] public string Key { get; set; } = string.Empty;
    [JsonProperty("requestId")] public string RequestId { get; set; } = string.Empty;
    [JsonProperty("action")] public string Action { get; set; } = string.Empty;
    [JsonProperty("namespace")] public string Namespace { get; set; } = string.Empty;
    [JsonProperty("entityId")] public string EntityId { get; set; } = string.Empty;
    [JsonProperty("attemptId")] public string AttemptId { get; set; } = string.Empty;
    [JsonProperty("rewardContract")] public string RewardContract { get; set; } = string.Empty;
    [JsonProperty("settlementVersion")] public int SettlementVersion { get; set; } = 1;
    [JsonProperty("serverUtcMs")] public long ServerUtcMs { get; set; }
    [JsonProperty("stateVersionAfter")] public long StateVersionAfter { get; set; }
    [JsonProperty("goldCredit")] public int GoldCredit { get; set; }
    [JsonProperty("materialsCredit")] public int MaterialsCredit { get; set; }
    [JsonProperty("goldDebit")] public int GoldDebit { get; set; }
    [JsonProperty("materialsDebit")] public int MaterialsDebit { get; set; }
    [JsonProperty("staminaDebit")] public int StaminaDebit { get; set; }
    [JsonProperty("signature")] public string Signature { get; set; } = string.Empty;
}

// ------------------------------------------------------------------------------------------------ results

public class CC10ResultBase
{
    [JsonProperty("success")] public bool Success { get; set; }
    [JsonProperty("errorCode")] public string? ErrorCode { get; set; }
    /// <summary>GetServerUtc() authority: the only clock any rule uses.</summary>
    [JsonProperty("serverUtcMs")] public long ServerUtcMs { get; set; }
    [JsonProperty("utcDayKey")] public string UtcDayKey { get; set; } = string.Empty;
    [JsonProperty("authorityGeneration")] public long AuthorityGeneration { get; set; }
    [JsonProperty("stateVersion")] public long StateVersion { get; set; }
}

public sealed class ServerUtcResult : CC10ResultBase
{
}

/// <summary>Result of every mutating command: the replay/commit flags, the signed receipt, and the entity DTO the
/// command touched.</summary>
public sealed class CC10CommandResult : CC10ResultBase
{
    [JsonProperty("replayed")] public bool Replayed { get; set; }
    [JsonProperty("receipt")] public CC10Receipt? Receipt { get; set; }
    [JsonProperty("tavern")] public TavernDto? Tavern { get; set; }
    [JsonProperty("mission")] public MissionDto? Mission { get; set; }
    [JsonProperty("node")] public MapNodeDto? Node { get; set; }
    [JsonProperty("research")] public ResearchDto? Research { get; set; }
    [JsonProperty("territory")] public TerritoryDto? Territory { get; set; }
    [JsonProperty("cargo")] public CargoDto? Cargo { get; set; }
    [JsonProperty("minigame")] public MinigameSessionDto? Minigame { get; set; }
    [JsonProperty("gold")] public GoldLedgerDto? Gold { get; set; }
    [JsonProperty("acceptedGold")] public int AcceptedGold { get; set; }
    [JsonProperty("projectedEvents")] public int ProjectedEvents { get; set; }
    [JsonProperty("phase")] public MapPhase? Phase { get; set; }
    [JsonProperty("contestDistrict")] public ContestDistrictDto? ContestDistrict { get; set; }
    [JsonProperty("baseNodeId")] public string? BaseNodeId { get; set; }
    [JsonProperty("catalogVersion")] public string? CatalogVersion { get; set; }
    [JsonProperty("relocationCooldownUntilUtcMs")] public long? RelocationCooldownUntilUtcMs { get; set; }
}

public sealed class FrontierSnapshotResult : CC10ResultBase
{
    [JsonProperty("disabledSystems")] public List<CC10SystemId> DisabledSystems { get; set; } = new();
    [JsonProperty("tavern")] public TavernDto Tavern { get; set; } = new();
    [JsonProperty("missions")] public List<MissionDto> Missions { get; set; } = new();
    [JsonProperty("nodes")] public List<MapNodeDto> Nodes { get; set; } = new();
    [JsonProperty("spots")] public List<NpcSpotDto> Spots { get; set; } = new();
    [JsonProperty("research")] public List<ResearchDto> Research { get; set; } = new();
    [JsonProperty("cargo")] public List<CargoDto> Cargo { get; set; } = new();
    [JsonProperty("minigame")] public MinigameSessionDto? Minigame { get; set; }
    [JsonProperty("gold")] public GoldLedgerDto Gold { get; set; } = new();
    [JsonProperty("journal")] public List<JournalEntryDto> Journal { get; set; } = new();
    [JsonProperty("phase")] public MapPhase Phase { get; set; }
    [JsonProperty("phases")] public List<PhaseDto> Phases { get; set; } = new();
    [JsonProperty("contestDistricts")] public List<ContestDistrictDto> ContestDistricts { get; set; } = new();
    [JsonProperty("threatBands")] public List<ThreatBandDto> ThreatBands { get; set; } = new();
    [JsonProperty("tavernCatalog")] public List<TavernLevelRowDto> TavernCatalog { get; set; } = new();
    [JsonProperty("npcPools")] public List<NpcPoolDto> NpcPools { get; set; } = new();
    /// <summary>The caller's own privacy-safe, stable base-identity display id (their pseudonym) - the same value
    /// MapNodeDto.OccupantDisplayId carries for any node they themselves own. Never another player's id.</summary>
    [JsonProperty("yourDisplayId")] public string YourDisplayId { get; set; } = string.Empty;
}

public sealed class GuildSnapshotResult : CC10ResultBase
{
    [JsonProperty("disabledSystems")] public List<CC10SystemId> DisabledSystems { get; set; } = new();
    [JsonProperty("territories")] public List<TerritoryDto> Territories { get; set; } = new();
    [JsonProperty("research")] public List<ResearchDto> Research { get; set; } = new();
    [JsonProperty("membershipEpoch")] public long MembershipEpoch { get; set; }
    [JsonProperty("memberCount")] public int MemberCount { get; set; }
}

public sealed class RankingResult : CC10ResultBase
{
    [JsonProperty("view")] public RankingViewDto? View { get; set; }
}
