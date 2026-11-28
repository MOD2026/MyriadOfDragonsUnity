using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace MyriadOfDragons.CloudCode.Monetization;

public enum GuildOfficeState { Unknown, Vacant, Held, Expired, Disabled }
public enum GuildResearchState { Unknown, Available, Committed, InProgress, Complete, Disabled }
public enum CargoEligibilityState { Unknown, Eligible, Ineligible, Locked, Expired, Disabled }

public sealed class GuildMemberRecordDto
{
    public string AccountId { get; init; } = string.Empty;
    public string GuildId { get; init; } = string.Empty;
    public Cc10GuildMembershipState MembershipState { get; init; }
    public string RoleId { get; init; } = string.Empty;
    public long SnapshotUtcMs { get; init; }
    public long StateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public sealed class GuildMemberSearchRequest
{
    public string AccountId { get; init; } = string.Empty; // authenticated claim; server authority wins
    public string GuildId { get; init; } = string.Empty;
    public string Query { get; init; } = string.Empty;
    public string? Cursor { get; init; }
    public long? PageSize { get; init; } // server clamps; no client limit is authoritative
}

public sealed class GuildMemberSearchResponseDto
{
    public string GuildId { get; init; } = string.Empty;
    public IReadOnlyList<GuildMemberRecordDto> Members { get; init; } = Array.Empty<GuildMemberRecordDto>();
    public string? NextCursor { get; init; }
    public long ServerUtcMs { get; init; }
    public long StateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public sealed class GuildOfficePositionDto
{
    public string OfficeId { get; init; } = string.Empty;
    public string PositionId { get; init; } = string.Empty;
    public string? HolderAccountId { get; init; }
    public GuildOfficeState State { get; init; }
    public long SnapshotUtcMs { get; init; }
    public long StateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public sealed class GuildResearchSnapshotDto
{
    public string GuildId { get; init; } = string.Empty;
    public string ResearchId { get; init; } = string.Empty;
    public GuildResearchState State { get; init; }
    public IReadOnlyList<string> Prerequisites { get; init; } = Array.Empty<string>();
    public long Progress { get; init; }
    public long SnapshotUtcMs { get; init; }
    public long StateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public sealed class GuildAnnouncementSettingsSnapshotDto
{
    public string GuildId { get; init; } = string.Empty;
    public string AnnouncementStateId { get; init; } = string.Empty;
    public string SettingsStateId { get; init; } = string.Empty;
    public long SnapshotUtcMs { get; init; }
    public long StateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public sealed class GuildRankingSnapshotDto
{
    public string GuildId { get; init; } = string.Empty;
    public string SeasonId { get; init; } = string.Empty;
    public Cc10RankingSeasonState SeasonState { get; init; }
    public long SnapshotUtcMs { get; init; }
    public long StateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public interface IGuildManagementAuthority
{
    Task<MonetizationResult<GuildMemberSearchResponseDto>> SearchMembersAsync(GuildMemberSearchRequest request, CancellationToken cancellationToken);
    Task<MonetizationResult<IReadOnlyList<GuildOfficePositionDto>>> GetOfficesAsync(string accountId, string guildId, CancellationToken cancellationToken);
    Task<MonetizationResult<IReadOnlyList<GuildResearchSnapshotDto>>> GetResearchAsync(string accountId, string guildId, CancellationToken cancellationToken);
    Task<MonetizationResult<GuildAnnouncementSettingsSnapshotDto>> GetAnnouncementSettingsAsync(string accountId, string guildId, CancellationToken cancellationToken);
    Task<MonetizationResult<GuildRankingSnapshotDto>> GetRankingsAsync(string accountId, string guildId, CancellationToken cancellationToken);
}

public sealed class CargoArmyEligibilityRequest
{
    [JsonProperty("accountId")]
    public string AccountId { get; init; } = string.Empty; // authenticated claim; server authority wins
    [JsonProperty("cargoId")]
    public string CargoId { get; init; } = string.Empty;
    [JsonProperty("armyId")]
    public string ArmyId { get; init; } = string.Empty;
    [JsonProperty("formationId")]
    public string FormationId { get; init; } = string.Empty;
    [JsonProperty("requestId")]
    public string RequestId { get; init; } = string.Empty;
    [JsonProperty("expectedStateVersion")]
    public long ExpectedStateVersion { get; init; }
    [JsonProperty("disableGeneration")]
    public long DisableGeneration { get; init; }
}

public sealed class CargoArmyEligibilitySnapshotDto
{
    [JsonProperty("cargoId")]
    public string CargoId { get; init; } = string.Empty;
    [JsonProperty("armyId")]
    public string ArmyId { get; init; } = string.Empty;
    [JsonProperty("formationId")]
    public string FormationId { get; init; } = string.Empty;
    [JsonProperty("state")]
    [JsonConverter(typeof(StringEnumConverter))]
    public CargoEligibilityState State { get; init; }
    [JsonProperty("reasonCode", NullValueHandling = NullValueHandling.Ignore)]
    public string? ReasonCode { get; init; }
    [JsonProperty("catalogVersion")]
    public string CatalogVersion { get; init; } = string.Empty;
    [JsonProperty("snapshotUtcMs")]
    public long SnapshotUtcMs { get; init; }
    [JsonProperty("stateVersion")]
    public long StateVersion { get; init; }
    [JsonProperty("disableGeneration")]
    public long DisableGeneration { get; init; }
}

public sealed class CargoParticipantLockRequest
{
    [JsonProperty("accountId")]
    public string AccountId { get; init; } = string.Empty; // authenticated claim; server authority wins
    [JsonProperty("cargoId")]
    public string CargoId { get; init; } = string.Empty;
    [JsonProperty("armyId")]
    public string ArmyId { get; init; } = string.Empty;
    [JsonProperty("formationId")]
    public string FormationId { get; init; } = string.Empty;
    [JsonProperty("requestId")]
    public string RequestId { get; init; } = string.Empty;
    [JsonProperty("expectedStateVersion")]
    public long ExpectedStateVersion { get; init; }
    [JsonProperty("disableGeneration")]
    public long DisableGeneration { get; init; }
}

public sealed class CargoParticipantLockDto
{
    [JsonProperty("lockId")]
    public string LockId { get; init; } = string.Empty;
    [JsonProperty("ownerAccountId")]
    public string OwnerAccountId { get; init; } = string.Empty;
    [JsonProperty("cargoId")]
    public string CargoId { get; init; } = string.Empty;
    [JsonProperty("armyId")]
    public string ArmyId { get; init; } = string.Empty;
    [JsonProperty("formationId")]
    public string FormationId { get; init; } = string.Empty;
    [JsonProperty("state")]
    [JsonConverter(typeof(StringEnumConverter))]
    public FrontierParticipantLockState State { get; init; }
    [JsonProperty("expiresUtcMs")]
    public long ExpiresUtcMs { get; init; }
    [JsonProperty("stateVersion")]
    public long StateVersion { get; init; }
}

public sealed class CargoParticipantLockResultDto
{
    [JsonProperty("lock", NullValueHandling = NullValueHandling.Ignore)]
    public CargoParticipantLockDto? Lock { get; init; }
    [JsonProperty("receiptId", NullValueHandling = NullValueHandling.Ignore)]
    public string? ReceiptId { get; init; }
    [JsonProperty("requestId", NullValueHandling = NullValueHandling.Ignore)]
    public string? RequestId { get; init; }
    [JsonProperty("serverUtcMs")]
    public long ServerUtcMs { get; init; }
    [JsonProperty("stateVersion")]
    public long StateVersion { get; init; }
    [JsonProperty("disableGeneration")]
    public long DisableGeneration { get; init; }
}

public interface ICargoEligibilityAuthority
{
    Task<MonetizationResult<CargoArmyEligibilitySnapshotDto>> GetEligibilityAsync(CargoArmyEligibilityRequest request, CancellationToken cancellationToken);
    Task<MonetizationResult<CargoParticipantLockResultDto>> AcquireParticipantLockAsync(CargoParticipantLockRequest request, CancellationToken cancellationToken);
}

public sealed partial class UnavailableMonetizationAuthority : IGuildManagementAuthority, IGuildTerritoryAuthority, IRankingAuthority, ICargoEligibilityAuthority
{
    public Task<MonetizationResult<GuildMemberSearchResponseDto>> SearchMembersAsync(GuildMemberSearchRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(MonetizationResult<GuildMemberSearchResponseDto>.Unavailable("guild_authority_gateway"));

    public Task<MonetizationResult<IReadOnlyList<GuildOfficePositionDto>>> GetOfficesAsync(string accountId, string guildId, CancellationToken cancellationToken) =>
        Task.FromResult(MonetizationResult<IReadOnlyList<GuildOfficePositionDto>>.Unavailable("guild_authority_gateway"));

    public Task<MonetizationResult<IReadOnlyList<GuildResearchSnapshotDto>>> GetResearchAsync(string accountId, string guildId, CancellationToken cancellationToken) =>
        Task.FromResult(MonetizationResult<IReadOnlyList<GuildResearchSnapshotDto>>.Unavailable("guild_authority_gateway"));

    public Task<MonetizationResult<GuildAnnouncementSettingsSnapshotDto>> GetAnnouncementSettingsAsync(string accountId, string guildId, CancellationToken cancellationToken) =>
        Task.FromResult(MonetizationResult<GuildAnnouncementSettingsSnapshotDto>.Unavailable("guild_authority_gateway"));

    public Task<MonetizationResult<GuildRankingSnapshotDto>> GetRankingsAsync(string accountId, string guildId, CancellationToken cancellationToken) =>
        Task.FromResult(MonetizationResult<GuildRankingSnapshotDto>.Unavailable("guild_authority_gateway"));

    public Task<MonetizationResult<GuildMembershipSnapshotDto>> GetMembershipAsync(string accountId, string guildId, CancellationToken cancellationToken) =>
        Task.FromResult(MonetizationResult<GuildMembershipSnapshotDto>.Unavailable("guild_authority_gateway"));

    public Task<MonetizationResult<GuildTerritorySnapshotDto>> GetTerritoryAsync(string accountId, string guildId, string territoryId, CancellationToken cancellationToken) =>
        Task.FromResult(MonetizationResult<GuildTerritorySnapshotDto>.Unavailable("guild_authority_gateway"));

    public Task<MonetizationResult<GuildTerritoryResultDto>> ContributeAsync(GuildTerritoryRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(MonetizationResult<GuildTerritoryResultDto>.Unavailable("guild_authority_gateway"));

    public Task<MonetizationResult<RankingSeasonProjectionDto>> GetSeasonAsync(string accountId, string seasonId, CancellationToken cancellationToken) =>
        Task.FromResult(MonetizationResult<RankingSeasonProjectionDto>.Unavailable("ranking_authority_gateway"));

    public Task<MonetizationResult<IReadOnlyList<RankingEventProjectionDto>>> GetEventsAsync(string accountId, string seasonId, string? cursor, CancellationToken cancellationToken) =>
        Task.FromResult(MonetizationResult<IReadOnlyList<RankingEventProjectionDto>>.Unavailable("ranking_authority_gateway"));

    public Task<MonetizationResult<CargoArmyEligibilitySnapshotDto>> GetEligibilityAsync(CargoArmyEligibilityRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(MonetizationResult<CargoArmyEligibilitySnapshotDto>.Unavailable("cargo_eligibility_gateway"));

    public Task<MonetizationResult<CargoParticipantLockResultDto>> AcquireParticipantLockAsync(CargoParticipantLockRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(MonetizationResult<CargoParticipantLockResultDto>.Unavailable("cargo_eligibility_gateway"));
}

public static class GuildCargoAuthorityContractRules
{
    public static string? ValidateCargoRequest(string authenticatedAccountId, CargoArmyEligibilityRequest? request)
        => request == null || string.IsNullOrWhiteSpace(authenticatedAccountId) ? "AUTHENTICATION_REQUIRED"
        : request.AccountId != authenticatedAccountId ? "ACCOUNT_BINDING_REQUIRED"
        : string.IsNullOrWhiteSpace(request.CargoId) || string.IsNullOrWhiteSpace(request.ArmyId)
          || string.IsNullOrWhiteSpace(request.FormationId) || string.IsNullOrWhiteSpace(request.RequestId)
          || request.ExpectedStateVersion < 0 ? "INVALID_REQUEST" : null;

    public static string? ValidateParticipantLockRequest(string authenticatedAccountId, CargoParticipantLockRequest? request)
        => request == null || string.IsNullOrWhiteSpace(authenticatedAccountId) ? "AUTHENTICATION_REQUIRED"
        : request.AccountId != authenticatedAccountId ? "ACCOUNT_BINDING_REQUIRED"
        : string.IsNullOrWhiteSpace(request.CargoId) || string.IsNullOrWhiteSpace(request.ArmyId)
          || string.IsNullOrWhiteSpace(request.FormationId) || string.IsNullOrWhiteSpace(request.RequestId)
          || request.ExpectedStateVersion < 0 ? "INVALID_REQUEST" : null;
}
