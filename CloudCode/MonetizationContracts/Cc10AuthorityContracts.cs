using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MyriadOfDragons.CloudCode.Monetization;

public enum Cc10ProjectState { Unknown, Available, InProgress, Complete, Cancelled, Disabled }
public enum Cc10MissionState { Unknown, Available, Assigned, Active, Delivered, Claimed, Expired, Failed, Disabled }
public enum Cc10GuildMembershipState { Unknown, Member, Officer, Leader, Suspended, Removed }
public enum Cc10TerritoryState { Unknown, Neutral, Contested, Owned, Disabled }
public enum Cc10RankingSeasonState { Unknown, Scheduled, Active, Frozen, Published, Archived, Disabled }

public sealed class Cc10AuthorityEnvelope
{
    public string AccountId { get; init; } = string.Empty;
    public long ServerUtcMs { get; init; }
    public long DisableGeneration { get; init; }
    public long StateVersion { get; init; }
}

public sealed class TavernProjectRowDto
{
    public string ProjectId { get; init; } = string.Empty;
    public string BuildingId { get; init; } = string.Empty;
    public int CurrentLevel { get; init; }
    public int TargetLevel { get; init; }
    public long GoldCost { get; init; }
    public long MaterialsCost { get; init; }
    public long DurationSeconds { get; init; }
    public IReadOnlyList<string> UnlockIds { get; init; } = Array.Empty<string>();
    public Cc10ProjectState State { get; init; }
    public long StartedUtcMs { get; init; }
    public long CompletionUtcMs { get; init; }
    public long StateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public sealed class TavernProjectRequest
{
    public string AccountId { get; init; } = string.Empty;
    public string ProjectId { get; init; } = string.Empty;
    public string BuildingId { get; init; } = string.Empty;
    public int ExpectedTargetLevel { get; init; }
    public long ExpectedStateVersion { get; init; }
    public string RequestId { get; init; } = string.Empty;
}

public sealed class TavernProjectResultDto
{
    public bool Success { get; init; }
    public TavernProjectRowDto? Project { get; init; }
    public string? ReceiptId { get; init; }
    public string? RequestId { get; init; }
    public long ServerUtcMs { get; init; }
    public long StateVersion { get; init; }
}

public sealed class NpcMissionHotspotDto
{
    public string HotspotId { get; init; } = string.Empty;
    public string MissionId { get; init; } = string.Empty;
    public Cc10MissionState State { get; init; }
    public long AvailableUtcMs { get; init; }
    public long ExpiryUtcMs { get; init; }
    public string? EligibilityCode { get; init; }
    public string? LockReason { get; init; }
    public long StateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public sealed class NpcMissionRequest
{
    public string AccountId { get; init; } = string.Empty;
    public string HotspotId { get; init; } = string.Empty;
    public string MissionId { get; init; } = string.Empty;
    public long ExpectedStateVersion { get; init; }
    public string RequestId { get; init; } = string.Empty;
}

public sealed class NpcMissionResultDto
{
    public bool Success { get; init; }
    public NpcMissionHotspotDto? Hotspot { get; init; }
    public string? ReceiptId { get; init; }
    public string? RequestId { get; init; }
    public long ServerUtcMs { get; init; }
    public long StateVersion { get; init; }
}

public sealed class GuildMembershipSnapshotDto
{
    public string AccountId { get; init; } = string.Empty;
    public string GuildId { get; init; } = string.Empty;
    public Cc10GuildMembershipState State { get; init; }
    public long SnapshotUtcMs { get; init; }
    public long StateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public sealed class GuildTerritorySnapshotDto
{
    public string GuildId { get; init; } = string.Empty;
    public string TerritoryId { get; init; } = string.Empty;
    public Cc10TerritoryState State { get; init; }
    public long WindowStartUtcMs { get; init; }
    public long WindowEndUtcMs { get; init; }
    public long StateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public sealed class GuildTerritoryRequest
{
    public string AccountId { get; init; } = string.Empty;
    public string GuildId { get; init; } = string.Empty;
    public string TerritoryId { get; init; } = string.Empty;
    public long ExpectedStateVersion { get; init; }
    public string RequestId { get; init; } = string.Empty;
}

public sealed class GuildTerritoryResultDto
{
    public bool Success { get; init; }
    public GuildTerritorySnapshotDto? Territory { get; init; }
    public string? ReceiptId { get; init; }
    public string? RequestId { get; init; }
    public long ServerUtcMs { get; init; }
    public long StateVersion { get; init; }
}

public sealed class RankingSeasonProjectionDto
{
    public string SeasonId { get; init; } = string.Empty;
    public Cc10RankingSeasonState State { get; init; }
    public long StartUtcMs { get; init; }
    public long FreezeUtcMs { get; init; }
    public long PublishUtcMs { get; init; }
    public long ServerUtcMs { get; init; }
    public long StateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public sealed class RankingEventProjectionDto
{
    public string EventId { get; init; } = string.Empty;
    public string SeasonId { get; init; } = string.Empty;
    public string SubjectId { get; init; } = string.Empty;
    public long AttestedUtcMs { get; init; }
    public long StateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public interface INpcMissionAuthority
{
    Task<MonetizationResult<IReadOnlyList<NpcMissionHotspotDto>>> GetHotspotsAsync(string accountId, CancellationToken cancellationToken);
    Task<MonetizationResult<NpcMissionResultDto>> AssignAsync(NpcMissionRequest request, CancellationToken cancellationToken);
}

public interface IGuildTerritoryAuthority
{
    Task<MonetizationResult<GuildMembershipSnapshotDto>> GetMembershipAsync(string accountId, string guildId, CancellationToken cancellationToken);
    Task<MonetizationResult<GuildTerritorySnapshotDto>> GetTerritoryAsync(string accountId, string guildId, string territoryId, CancellationToken cancellationToken);
    Task<MonetizationResult<GuildTerritoryResultDto>> ContributeAsync(GuildTerritoryRequest request, CancellationToken cancellationToken);
}

public interface IRankingAuthority
{
    Task<MonetizationResult<RankingSeasonProjectionDto>> GetSeasonAsync(string accountId, string seasonId, CancellationToken cancellationToken);
    Task<MonetizationResult<IReadOnlyList<RankingEventProjectionDto>>> GetEventsAsync(string accountId, string seasonId, string? cursor, CancellationToken cancellationToken);
}

public sealed class TavernCollectRequest
{
    public string AccountId { get; init; } = string.Empty;
    public string ProjectId { get; init; } = string.Empty;
    public long ExpectedStateVersion { get; init; }
    public string RequestId { get; init; } = string.Empty;
    public long DisableGeneration { get; init; }
}

public interface ITavernAuthority
{
    Task<MonetizationResult<IReadOnlyList<TavernProjectRowDto>>> GetTavernProjectsAsync(string accountId, CancellationToken cancellationToken);
    Task<MonetizationResult<TavernProjectResultDto>> StartTavernProjectAsync(TavernProjectRequest request, CancellationToken cancellationToken);
    Task<MonetizationResult<TavernProjectResultDto>> CollectTavernProjectAsync(TavernCollectRequest request, CancellationToken cancellationToken);
}
