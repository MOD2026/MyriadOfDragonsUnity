using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MyriadOfDragons.CloudCode.Monetization;

public enum WorldMapOccupancyState { Unknown, Available, OccupiedBySelf, OccupiedByOther, Locked }
public enum PlacementEligibilityState { Unknown, Eligible, Ineligible, Locked }
public enum ResearchPhase { Unknown, Idle, Available, InProgress, Complete, Collected }

public sealed class WorldMapLocationDto
{
    public string LocationId { get; init; } = string.Empty;
    public string AccountId { get; init; } = string.Empty;
    public int CoordinateX { get; init; }
    public int CoordinateY { get; init; }
    public string ChunkId { get; init; } = string.Empty;
    public WorldMapOccupancyState Occupancy { get; init; }
    public string? LockReason { get; init; }
    public PlacementEligibilityState Eligibility { get; init; }
}

public sealed class WorldMapPlacementRequest
{
    public string AccountId { get; init; } = string.Empty;
    public string LocationId { get; init; } = string.Empty;
    public int CoordinateX { get; init; }
    public int CoordinateY { get; init; }
    public string ChunkId { get; init; } = string.Empty;
    public string RequestId { get; init; } = string.Empty;
    public string ExpectedMapVersion { get; init; } = string.Empty;
    public long ExpectedOccupancyVersion { get; init; }
}

public sealed class WorldMapRelocationRequest
{
    public string AccountId { get; init; } = string.Empty;
    public string CurrentLocationId { get; init; } = string.Empty;
    public string NewLocationId { get; init; } = string.Empty;
    public string ChunkId { get; init; } = string.Empty;
    public string RequestId { get; init; } = string.Empty;
    public string ExpectedMapVersion { get; init; } = string.Empty;
    public long ExpectedOccupancyVersion { get; init; }
}

public sealed class WorldMapPlacementReceiptDto
{
    public string ReceiptId { get; init; } = string.Empty;
    public string RequestId { get; init; } = string.Empty;
    public string AccountId { get; init; } = string.Empty;
    public string LocationId { get; init; } = string.Empty;
    public string MapVersion { get; init; } = string.Empty;
    public long OccupancyVersion { get; init; }
    public long SettledUtcMs { get; init; }
    public bool Replayed { get; init; }
}

public sealed class WorldMapPlacementResultDto
{
    public bool Success { get; init; }
    public string? RejectionCode { get; init; }
    public WorldMapLocationDto? Location { get; init; }
    public WorldMapPlacementReceiptDto? Receipt { get; init; }
}

public sealed class ResearchOptionDto
{
    public string OptionId { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public IReadOnlyList<string> Prerequisites { get; init; } = Array.Empty<string>();
    public IReadOnlyDictionary<string, long> Costs { get; init; } = new Dictionary<string, long>();
    public long DurationMs { get; init; }
}

public sealed class ResearchStateDto
{
    public string AccountId { get; init; } = string.Empty;
    public ResearchPhase Phase { get; init; }
    public string? CommittedOptionId { get; init; }
    public IReadOnlyList<ResearchOptionDto> AvailableOptions { get; init; } = Array.Empty<ResearchOptionDto>();
    public long Progress { get; init; }
    public long CompletionUtcMs { get; init; }
    public string ResearchVersion { get; init; } = string.Empty;
    public long StateVersion { get; init; }
}

public sealed class ResearchCommitRequest
{
    public string AccountId { get; init; } = string.Empty;
    public string OptionId { get; init; } = string.Empty;
    public string RequestId { get; init; } = string.Empty;
    public string ExpectedResearchVersion { get; init; } = string.Empty;
    public long ExpectedStateVersion { get; init; }
}

public sealed class ResearchLifecycleRequest
{
    public string AccountId { get; init; } = string.Empty;
    public string RequestId { get; init; } = string.Empty;
    public string ExpectedResearchVersion { get; init; } = string.Empty;
    public long ExpectedStateVersion { get; init; }
}

public sealed class ResearchActionReceiptDto
{
    public string ReceiptId { get; init; } = string.Empty;
    public string RequestId { get; init; } = string.Empty;
    public string AccountId { get; init; } = string.Empty;
    public string OptionId { get; init; } = string.Empty;
    public long SettledUtcMs { get; init; }
    public bool Replayed { get; init; }
}

public sealed class ResearchActionResultDto
{
    public bool Success { get; init; }
    public string? RejectionCode { get; init; }
    public ResearchStateDto? State { get; init; }
    public ResearchActionReceiptDto? Receipt { get; init; }
}

public interface IWorldMapPlacementAuthority
{
    Task<MonetizationResult<WorldMapLocationDto>> InspectAsync(string authenticatedAccountId, string locationId, CancellationToken cancellationToken);
    Task<MonetizationResult<WorldMapPlacementResultDto>> PlaceAsync(string authenticatedAccountId, WorldMapPlacementRequest request, CancellationToken cancellationToken);
}

public interface IAcademyResearchAuthority
{
    Task<MonetizationResult<ResearchStateDto>> GetStateAsync(string authenticatedAccountId, CancellationToken cancellationToken);
    Task<MonetizationResult<ResearchActionResultDto>> CommitAsync(string authenticatedAccountId, ResearchCommitRequest request, CancellationToken cancellationToken);
}

public sealed partial class UnavailableMonetizationAuthority : IWorldMapPlacementAuthority, IAcademyResearchAuthority
{
    public Task<MonetizationResult<WorldMapLocationDto>> InspectAsync(string authenticatedAccountId, string locationId, CancellationToken cancellationToken) =>
        Task.FromResult(MonetizationResult<WorldMapLocationDto>.Unavailable("world_map_placement_gateway"));

    public Task<MonetizationResult<WorldMapPlacementResultDto>> PlaceAsync(string authenticatedAccountId, WorldMapPlacementRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(MonetizationResult<WorldMapPlacementResultDto>.Unavailable("world_map_placement_gateway"));

    public Task<MonetizationResult<ResearchStateDto>> GetStateAsync(string authenticatedAccountId, CancellationToken cancellationToken) =>
        Task.FromResult(MonetizationResult<ResearchStateDto>.Unavailable("academy_research_gateway"));

    public Task<MonetizationResult<ResearchActionResultDto>> CommitAsync(string authenticatedAccountId, ResearchCommitRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(MonetizationResult<ResearchActionResultDto>.Unavailable("academy_research_gateway"));
}
