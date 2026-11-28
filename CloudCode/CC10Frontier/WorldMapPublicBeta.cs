using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.CC10Frontier;

public sealed class WorldMapCatalogNodeDto
{
    public string NodeId { get; set; } = string.Empty;
    public string RegionId { get; set; } = string.Empty;
    public double MapX { get; set; }
    public double MapY { get; set; }
    public List<string> AdjacentNodeIds { get; set; } = new();
    public int NodeLevel { get; set; }
    public bool StartEligible { get; set; }
    public List<string> Requirements { get; set; } = new();
}

public sealed class WorldMapCatalogResult : CC10ResultBase
{
    public string CatalogVersion { get; set; } = string.Empty;
    public List<WorldMapCatalogNodeDto> Nodes { get; set; } = new();
}

public sealed class WorldMapStateResult : CC10ResultBase
{
    public string CatalogVersion { get; set; } = string.Empty;
    public string? BaseNodeId { get; set; }
    public List<string> DiscoveredNodeIds { get; set; } = new();
    public List<string> ScoutedNodeIds { get; set; } = new();
    public long? RelocationCooldownUntilUtcMs { get; set; }
}

public sealed class PlaceWorldMapBaseRequest : CC10Request
{
    public string? NodeId { get; set; }
    public string? ExpectedCatalogVersion { get; set; }
}

public sealed class RelocateWorldMapBaseRequest : CC10Request
{
    public string? TargetNodeId { get; set; }
    public string? ExpectedCatalogVersion { get; set; }
}

public static class WorldMapPublicBetaCatalog
{
    public const string Version = "world-map-2026-10-18-v1";

    public static IReadOnlyList<WorldMapCatalogNodeDto> Nodes { get; } = new[]
    {
        N("blacktide_isle", "shattered_sea", .038, .299, 1, true, "stormwatch", "unnamed_node_16"),
        N("stormwatch", "stormcoast", .139, .303, 1, true, "blacktide_isle", "glenhollow"),
        N("glenhollow", "emberwood", .274, .368, 2, false, "stormwatch", "ruined_shrine", "dune_bastion"),
        N("ruined_shrine", "emberwood", .355, .305, 1, true, "glenhollow", "iceholm_pass", "northroad"),
        N("iceholm_pass", "frostpeak_range", .515, .183, 1, true, "ruined_shrine", "glacier_watch"),
        N("glacier_watch", "frostpeak_range", .610, .180, 2, false, "iceholm_pass", "northroad"),
        N("northroad", "stonefields", .578, .352, 1, true, "ruined_shrine", "glacier_watch", "ravenford"),
        N("ravenford", "stonefields", .506, .456, 3, false, "northroad", "unnamed_node_18", "caravan_rest"),
        N("caravan_rest", "ashen_wastes", .668, .408, 3, false, "ravenford", "unnamed_node_19", "ashfang_outpost", "Clear nearby patrols"),
        N("ashfang_outpost", "ashen_wastes", .634, .627, 2, true, "caravan_rest", "obsidian_spire", "mistroot"),
        N("obsidian_spire", "ashen_wastes", .749, .622, 5, false, "ashfang_outpost", "unnamed_node_19", "Reach Commander Rank 5"),
        N("mistroot", "verdant_reach", .610, .764, 1, true, "ashfang_outpost", "lakeside_camp", "dune_bastion"),
        N("lakeside_camp", "verdant_reach", .640, .874, 3, false, "mistroot", "unnamed_node_16", "dune_bastion", "Clear nearby patrols"),
        N("dune_bastion", "sunscar_desert", .306, .679, 1, true, "glenhollow", "lakeside_camp", "tomb_of_kings"),
        N("tomb_of_kings", "sunscar_desert", .385, .708, 4, false, "dune_bastion", "unnamed_node_20", "Reach Commander Rank 4"),
        N("unnamed_node_16", "shattered_sea", .710, .713, 5, false, "blacktide_isle", "unnamed_node_17", "lakeside_camp", "Clear nearby patrols"),
        N("unnamed_node_17", "shattered_sea", .749, .713, 6, false, "unnamed_node_16", "unnamed_node_19", "Reach Commander Rank 6"),
        N("unnamed_node_18", "stonefields", .548, .527, 4, false, "ravenford", "unnamed_node_20", "unnamed_node_19", "Clear nearby patrols"),
        N("unnamed_node_19", "ashen_wastes", .704, .535, 6, false, "unnamed_node_18", "unnamed_node_17", "obsidian_spire", "Reach Commander Rank 6"),
        N("unnamed_node_20", "stonefields", .454, .575, 3, false, "unnamed_node_18", "tomb_of_kings", "northroad", "Clear nearby patrols")
    };

    public static string? Validate()
    {
        if (Nodes.Count != 20) return "World Map catalog must contain 20 nodes.";
        if (Nodes.Count(n => n.StartEligible) != 8) return "World Map catalog must contain exactly eight start nodes.";
        if (Nodes.Where(n => n.StartEligible).Select(n => n.RegionId).Distinct(StringComparer.Ordinal).Count() != 8) return "Start nodes must cover eight regions.";
        var ids = new HashSet<string>(Nodes.Select(n => n.NodeId), StringComparer.Ordinal);
        foreach (var node in Nodes)
        {
            if (node.AdjacentNodeIds.Count is < 1 or > 4) return $"Invalid adjacency count for {node.NodeId}.";
            foreach (var adjacent in node.AdjacentNodeIds)
            {
                if (!ids.Contains(adjacent)) return $"Unknown adjacent node {adjacent}.";
                var other = Nodes.First(n => n.NodeId == adjacent);
                if (!other.AdjacentNodeIds.Contains(node.NodeId, StringComparer.Ordinal)) return $"Asymmetric adjacency {node.NodeId}/{adjacent}.";
            }
        }
        return null;
    }

    private static WorldMapCatalogNodeDto N(string id, string region, double x, double y, int level, bool start, params string[] values)
    {
        var node = new WorldMapCatalogNodeDto { NodeId = id, RegionId = region, MapX = x, MapY = y, NodeLevel = level, StartEligible = start };
        int split = Array.FindIndex(values, value => value.IndexOf(' ') >= 0);
        if (split < 0) split = values.Length;
        node.AdjacentNodeIds.AddRange(values.Take(split));
        if (split < values.Length) node.Requirements.Add(values[split]);
        return node;
    }
}

public sealed partial class CC10FrontierService
{
    public Task<WorldMapCatalogResult> GetWorldMapCatalogAsync(IExecutionContext context, IGameApiClient apiClient)
    {
        var result = new WorldMapCatalogResult { CatalogVersion = WorldMapPublicBetaCatalog.Version };
        if (context == null || string.IsNullOrWhiteSpace(context.PlayerId)) return Task.FromResult(Reject(result, CC10Errors.AuthenticationRequired));
        if (WorldMapPublicBetaCatalog.Validate() != null) return Task.FromResult(Reject(result, CC10Errors.AuthorityUnavailable));
        result.Nodes = WorldMapPublicBetaCatalog.Nodes.Select(CloneNode).ToList();
        result.ServerUtcMs = _clock.UtcNowMs;
        result.UtcDayKey = CC10Time.DayKey(result.ServerUtcMs);
        result.Success = true;
        return Task.FromResult(result);
    }

    public async Task<WorldMapStateResult> GetWorldMapStateAsync(IExecutionContext context, IGameApiClient apiClient)
    {
        var result = new WorldMapStateResult { CatalogVersion = WorldMapPublicBetaCatalog.Version };
        if (context == null || string.IsNullOrWhiteSpace(context.PlayerId)) return Reject(result, CC10Errors.AuthenticationRequired);
        try
        {
            var state = await _store.LoadAsync<PlayerFrontierState>(context, apiClient, new CC10DocId(CC10DocKind.Player, context.PlayerId));
            result.ServerUtcMs = _clock.UtcNowMs;
            result.UtcDayKey = CC10Time.DayKey(result.ServerUtcMs);
            result.StateVersion = state.StateVersion;
            result.BaseNodeId = state.WorldMapBaseNodeId;
            result.DiscoveredNodeIds = state.DiscoveredNodes.Keys.OrderBy(id => id, StringComparer.Ordinal).ToList();
            result.ScoutedNodeIds = state.WorldMapScoutedNodes.OrderBy(id => id, StringComparer.Ordinal).ToList();
            result.RelocationCooldownUntilUtcMs = state.WorldMapRelocationCooldownUntilUtcMs == 0 ? null : state.WorldMapRelocationCooldownUntilUtcMs;
            result.Success = true;
            return result;
        }
        catch (CC10StorageException exception) { return Reject(result, exception.ErrorCode); }
    }

    public Task<CC10CommandResult> PlaceWorldMapBaseAsync(IExecutionContext context, IGameApiClient apiClient, PlaceWorldMapBaseRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, new CC10DocId(CC10DocKind.Player, context?.PlayerId ?? string.Empty), CC10SystemId.WorldMap, "PlaceWorldMapBase", request, async ctx =>
        {
            if (request == null || !IsSafeId(request.NodeId) || request.ExpectedCatalogVersion != WorldMapPublicBetaCatalog.Version) return Outcome.Fail(CC10Errors.AuthorityStale);
            if (!string.IsNullOrEmpty(ctx.Doc.WorldMapBaseNodeId)) return Outcome.Fail(CC10Errors.AlreadyOwned);
            var node = WorldMapPublicBetaCatalog.Nodes.FirstOrDefault(n => n.NodeId == request.NodeId);
            if (node == null) return Outcome.Fail(CC10Errors.UnknownEntity);
            if (!node.StartEligible || node.Requirements.Count != 0) return Outcome.Fail(CC10Errors.NotEligible);
            ctx.Doc.WorldMapBaseNodeId = node.NodeId;
            ctx.Doc.WorldMapCatalogVersion = WorldMapPublicBetaCatalog.Version;
            var spec = new ReceiptSpec { Namespace = "world-map", EntityId = node.NodeId, AttemptId = "place", RewardContract = "WorldMapBasePlacement" };
            return Outcome.Ok(spec, result => { result.BaseNodeId = node.NodeId; result.CatalogVersion = WorldMapPublicBetaCatalog.Version; });
        });

    public Task<CC10CommandResult> RelocateWorldMapBaseAsync(IExecutionContext context, IGameApiClient apiClient, RelocateWorldMapBaseRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, new CC10DocId(CC10DocKind.Player, context?.PlayerId ?? string.Empty), CC10SystemId.WorldMap, "RelocateWorldMapBase", request, async ctx =>
        {
            if (request == null || !IsSafeId(request.TargetNodeId) || request.ExpectedCatalogVersion != WorldMapPublicBetaCatalog.Version) return Outcome.Fail(CC10Errors.AuthorityStale);
            if (string.IsNullOrEmpty(ctx.Doc.WorldMapBaseNodeId)) return Outcome.Fail(CC10Errors.BaseRequired);
            var target = WorldMapPublicBetaCatalog.Nodes.FirstOrDefault(n => n.NodeId == request.TargetNodeId);
            if (target == null) return Outcome.Fail(CC10Errors.UnknownEntity);
            if (!ctx.Doc.DiscoveredNodes.ContainsKey(target.NodeId) && !ctx.Doc.WorldMapScoutedNodes.Contains(target.NodeId)) return Outcome.Fail(CC10Errors.NodeUndiscovered);
            if (ctx.Doc.Cargo.Any(c => c.Status is CargoStatus.Accepted or CargoStatus.Scouting or CargoStatus.Active)) return Outcome.Fail(CC10Errors.MarchActive);
            if (ctx.NowMs < ctx.Doc.WorldMapRelocationCooldownUntilUtcMs) return Outcome.Fail(CC10Errors.RelocationCooldownActive);
            string previous = ctx.Doc.WorldMapBaseNodeId;
            ctx.Doc.WorldMapBaseNodeId = target.NodeId;
            ctx.Doc.WorldMapCatalogVersion = WorldMapPublicBetaCatalog.Version;
            ctx.Doc.WorldMapRelocationCooldownUntilUtcMs = checked(ctx.NowMs + TimeSpan.FromDays(7).Ticks / TimeSpan.TicksPerMillisecond);
            var spec = new ReceiptSpec { Namespace = "world-map", EntityId = target.NodeId, AttemptId = previous, RewardContract = "WorldMapBaseRelocation", GoldDebit = 100000, MaterialsDebit = 15000 };
            return Outcome.Ok(spec, result => { result.BaseNodeId = target.NodeId; result.CatalogVersion = WorldMapPublicBetaCatalog.Version; result.RelocationCooldownUntilUtcMs = ctx.Doc.WorldMapRelocationCooldownUntilUtcMs; });
        });

    private static WorldMapCatalogNodeDto CloneNode(WorldMapCatalogNodeDto node) => new()
    {
        NodeId = node.NodeId, RegionId = node.RegionId, MapX = node.MapX, MapY = node.MapY, NodeLevel = node.NodeLevel,
        StartEligible = node.StartEligible, AdjacentNodeIds = new List<string>(node.AdjacentNodeIds), Requirements = new List<string>(node.Requirements)
    };
}
