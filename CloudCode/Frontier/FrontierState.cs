using System.Collections.Generic;
using MyriadOfDragons.CloudCode.Monetization;
using Newtonsoft.Json;
namespace MyriadOfDragons.CloudCode.Frontier;
public sealed class FrontierState
{
    [JsonProperty("mapVersion")] public string MapVersion { get; set; } = "1";
    [JsonProperty("occupancyVersion")] public long OccupancyVersion { get; set; }
    [JsonProperty("baseLocationId")] public string? BaseLocationId { get; set; }
    [JsonProperty("cooldownUntilUtc")] public long CooldownUntilUtc { get; set; }
    [JsonProperty("locations")] public List<FrontierLocation> Locations { get; set; } = new();
    [JsonProperty("research")] public FrontierResearch Research { get; set; } = new();
    [JsonProperty("receipts")] public List<FrontierReceipt> Receipts { get; set; } = new();
    [JsonIgnore] public string? WriteLock { get; set; }
}
public sealed class FrontierLocation
{
    public string LocationId { get; set; } = string.Empty; public string ChunkId { get; set; } = string.Empty;
    public int X { get; set; } public int Y { get; set; }
    public WorldMapOccupancyState Occupancy { get; set; } = WorldMapOccupancyState.Available;
    public PlacementEligibilityState Eligibility { get; set; } = PlacementEligibilityState.Eligible;
    public string? LockReason { get; set; }
}
public sealed class FrontierResearch
{
    public string ResearchVersion { get; set; } = "1"; public long StateVersion { get; set; }
    public ResearchPhase Phase { get; set; } = ResearchPhase.Available; public string? CommittedOptionId { get; set; }
    public long Progress { get; set; } public long CompletionUtcMs { get; set; }
    public List<ResearchOptionDto> Options { get; set; } = new();
}
public sealed class FrontierReceipt
{
    public string RequestId { get; set; } = string.Empty; public string ReceiptId { get; set; } = string.Empty;
    public string Operation { get; set; } = string.Empty; public long SettledUtcMs { get; set; }
    public string PayloadJson { get; set; } = string.Empty;
}
