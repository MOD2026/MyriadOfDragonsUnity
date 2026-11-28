using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.CloudCode.Monetization;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;
namespace MyriadOfDragons.CloudCode.Frontier;
public sealed class FrontierModule
{
    private readonly FrontierOperations _operations;
    private readonly ITavernAuthority _tavern;
    private readonly IGuildManagementAuthority _guild;
    private readonly IGuildTerritoryAuthority _guildTerritory;
    private readonly IRankingAuthority _ranking;
    private readonly ICargoEligibilityAuthority _cargo;
    public FrontierModule() : this(new CloudSaveFrontierStore(), new UnavailableMonetizationAuthority()) { }
    internal FrontierModule(IFrontierStore store, ITavernAuthority tavern, IGuildManagementAuthority? guild = null, IGuildTerritoryAuthority? guildTerritory = null, IRankingAuthority? ranking = null, ICargoEligibilityAuthority? cargo = null)
    {
        _operations = new FrontierOperations(store);
        _tavern = tavern;
        _guild = guild ?? new UnavailableMonetizationAuthority();
        _guildTerritory = guildTerritory ?? new UnavailableMonetizationAuthority();
        _ranking = ranking ?? new UnavailableMonetizationAuthority();
        _cargo = cargo ?? new UnavailableMonetizationAuthority();
    }
    [CloudCodeFunction("InspectWorldMapLocation")]
    public Task<MonetizationResult<WorldMapLocationDto>> InspectWorldMapLocation(IExecutionContext context, IGameApiClient apiClient, string locationId, CancellationToken cancellationToken = default) => _operations.InspectAsync(context, apiClient, locationId, cancellationToken);
    [CloudCodeFunction("PlaceWorldMapBase")]
    public Task<MonetizationResult<WorldMapPlacementResultDto>> PlaceWorldMapBase(IExecutionContext context, IGameApiClient apiClient, WorldMapPlacementRequest request, CancellationToken cancellationToken = default) => _operations.PlaceAsync(context, apiClient, request, cancellationToken);
    [CloudCodeFunction("RelocateWorldMapBase")]
    public Task<MonetizationResult<WorldMapPlacementResultDto>> RelocateWorldMapBase(IExecutionContext context, IGameApiClient apiClient, WorldMapRelocationRequest request, CancellationToken cancellationToken = default) => _operations.RelocateAsync(context, apiClient, request, cancellationToken);
    [CloudCodeFunction("GetAcademyResearch")]
    public Task<MonetizationResult<ResearchStateDto>> GetAcademyResearch(IExecutionContext context, IGameApiClient apiClient, CancellationToken cancellationToken = default) => _operations.GetResearchAsync(context, apiClient, cancellationToken);
    [CloudCodeFunction("CommitAcademyResearch")]
    public Task<MonetizationResult<ResearchActionResultDto>> CommitAcademyResearch(IExecutionContext context, IGameApiClient apiClient, ResearchCommitRequest request, CancellationToken cancellationToken = default) => _operations.CommitResearchAsync(context, apiClient, request, cancellationToken);
    [CloudCodeFunction("CompleteAcademyResearch")]
    public Task<MonetizationResult<ResearchActionResultDto>> CompleteAcademyResearch(IExecutionContext context, IGameApiClient apiClient, ResearchLifecycleRequest request, CancellationToken cancellationToken = default) => _operations.CompleteResearchAsync(context, apiClient, request, cancellationToken);
    [CloudCodeFunction("CancelAcademyResearch")]
    public Task<MonetizationResult<ResearchActionResultDto>> CancelAcademyResearch(IExecutionContext context, IGameApiClient apiClient, ResearchLifecycleRequest request, CancellationToken cancellationToken = default) => _operations.CancelResearchAsync(context, apiClient, request, cancellationToken);
    [CloudCodeFunction("GetTavernProjects")]
    public Task<MonetizationResult<IReadOnlyList<TavernProjectRowDto>>> GetTavernProjects(IExecutionContext context, IGameApiClient apiClient, CancellationToken cancellationToken = default) => _tavern.GetTavernProjectsAsync(context.PlayerId ?? string.Empty, cancellationToken);
    [CloudCodeFunction("StartTavernProject")]
    public Task<MonetizationResult<TavernProjectResultDto>> StartTavernProject(IExecutionContext context, IGameApiClient apiClient, TavernProjectRequest request, CancellationToken cancellationToken = default) => _tavern.StartTavernProjectAsync(request, cancellationToken);
    [CloudCodeFunction("CollectTavernProject")]
    public Task<MonetizationResult<TavernProjectResultDto>> CollectTavernProject(IExecutionContext context, IGameApiClient apiClient, TavernCollectRequest request, CancellationToken cancellationToken = default) => _tavern.CollectTavernProjectAsync(request, cancellationToken);
    [CloudCodeFunction("SearchGuildMembers")]
    public Task<MonetizationResult<GuildMemberSearchResponseDto>> SearchGuildMembers(IExecutionContext context, IGameApiClient apiClient, GuildMemberSearchRequest request, CancellationToken cancellationToken = default) => _guild.SearchMembersAsync(BindGuildAccount(context, request), cancellationToken);
    [CloudCodeFunction("GetGuildOffices")]
    public Task<MonetizationResult<IReadOnlyList<GuildOfficePositionDto>>> GetGuildOffices(IExecutionContext context, IGameApiClient apiClient, string guildId, CancellationToken cancellationToken = default) => _guild.GetOfficesAsync(AuthenticatedAccount(context), guildId, cancellationToken);
    [CloudCodeFunction("GetGuildResearch")]
    public Task<MonetizationResult<IReadOnlyList<GuildResearchSnapshotDto>>> GetGuildResearch(IExecutionContext context, IGameApiClient apiClient, string guildId, CancellationToken cancellationToken = default) => _guild.GetResearchAsync(AuthenticatedAccount(context), guildId, cancellationToken);
    [CloudCodeFunction("GetGuildAnnouncementSettings")]
    public Task<MonetizationResult<GuildAnnouncementSettingsSnapshotDto>> GetGuildAnnouncementSettings(IExecutionContext context, IGameApiClient apiClient, string guildId, CancellationToken cancellationToken = default) => _guild.GetAnnouncementSettingsAsync(AuthenticatedAccount(context), guildId, cancellationToken);
    [CloudCodeFunction("GetGuildRankings")]
    public Task<MonetizationResult<GuildRankingSnapshotDto>> GetGuildRankings(IExecutionContext context, IGameApiClient apiClient, string guildId, CancellationToken cancellationToken = default) => _guild.GetRankingsAsync(AuthenticatedAccount(context), guildId, cancellationToken);
    [CloudCodeFunction("GetGuildMembership")]
    public Task<MonetizationResult<GuildMembershipSnapshotDto>> GetGuildMembership(IExecutionContext context, IGameApiClient apiClient, string guildId, CancellationToken cancellationToken = default) => _guildTerritory.GetMembershipAsync(AuthenticatedAccount(context), guildId, cancellationToken);
    [CloudCodeFunction("GetGuildTerritory")]
    public Task<MonetizationResult<GuildTerritorySnapshotDto>> GetGuildTerritory(IExecutionContext context, IGameApiClient apiClient, string guildId, string territoryId, CancellationToken cancellationToken = default) => _guildTerritory.GetTerritoryAsync(AuthenticatedAccount(context), guildId, territoryId, cancellationToken);
    [CloudCodeFunction("ContributeGuildTerritory")]
    public Task<MonetizationResult<GuildTerritoryResultDto>> ContributeGuildTerritory(IExecutionContext context, IGameApiClient apiClient, GuildTerritoryRequest request, CancellationToken cancellationToken = default) => _guildTerritory.ContributeAsync(BindGuildTerritoryAccount(context, request), cancellationToken);
    [CloudCodeFunction("GetRankingSeason")]
    public Task<MonetizationResult<RankingSeasonProjectionDto>> GetRankingSeason(IExecutionContext context, IGameApiClient apiClient, string seasonId, CancellationToken cancellationToken = default) => _ranking.GetSeasonAsync(AuthenticatedAccount(context), seasonId, cancellationToken);
    [CloudCodeFunction("GetRankingEvents")]
    public Task<MonetizationResult<IReadOnlyList<RankingEventProjectionDto>>> GetRankingEvents(IExecutionContext context, IGameApiClient apiClient, string seasonId, string? cursor = null, CancellationToken cancellationToken = default) => _ranking.GetEventsAsync(AuthenticatedAccount(context), seasonId, cursor, cancellationToken);
    [CloudCodeFunction("GetCargoArmyEligibility")]
    public Task<MonetizationResult<CargoArmyEligibilitySnapshotDto>> GetCargoArmyEligibility(IExecutionContext context, IGameApiClient apiClient, CargoArmyEligibilityRequest request, CancellationToken cancellationToken = default) => _cargo.GetEligibilityAsync(BindCargoEligibilityAccount(context, request), cancellationToken);
    [CloudCodeFunction("AcquireCargoParticipantLock")]
    public Task<MonetizationResult<CargoParticipantLockResultDto>> AcquireCargoParticipantLock(IExecutionContext context, IGameApiClient apiClient, CargoParticipantLockRequest request, CancellationToken cancellationToken = default) => _cargo.AcquireParticipantLockAsync(BindCargoLockAccount(context, request), cancellationToken);
    private static string AuthenticatedAccount(IExecutionContext context) => context.PlayerId ?? string.Empty;
    private static GuildMemberSearchRequest BindGuildAccount(IExecutionContext context, GuildMemberSearchRequest? request) => new() { AccountId = AuthenticatedAccount(context), GuildId = request?.GuildId ?? string.Empty, Query = request?.Query ?? string.Empty, Cursor = request?.Cursor, PageSize = request?.PageSize ?? 0 };
    private static GuildTerritoryRequest BindGuildTerritoryAccount(IExecutionContext context, GuildTerritoryRequest? request) => new() { AccountId = AuthenticatedAccount(context), GuildId = request?.GuildId ?? string.Empty, TerritoryId = request?.TerritoryId ?? string.Empty, ExpectedStateVersion = request?.ExpectedStateVersion ?? 0, RequestId = request?.RequestId ?? string.Empty };
    private static CargoArmyEligibilityRequest BindCargoEligibilityAccount(IExecutionContext context, CargoArmyEligibilityRequest? request) => new() { AccountId = AuthenticatedAccount(context), CargoId = request?.CargoId ?? string.Empty, ArmyId = request?.ArmyId ?? string.Empty, FormationId = request?.FormationId ?? string.Empty, RequestId = request?.RequestId ?? string.Empty, ExpectedStateVersion = request?.ExpectedStateVersion ?? 0, DisableGeneration = request?.DisableGeneration ?? 0 };
    private static CargoParticipantLockRequest BindCargoLockAccount(IExecutionContext context, CargoParticipantLockRequest? request) => new() { AccountId = AuthenticatedAccount(context), CargoId = request?.CargoId ?? string.Empty, ArmyId = request?.ArmyId ?? string.Empty, FormationId = request?.FormationId ?? string.Empty, RequestId = request?.RequestId ?? string.Empty, ExpectedStateVersion = request?.ExpectedStateVersion ?? 0, DisableGeneration = request?.DisableGeneration ?? 0 };
}
