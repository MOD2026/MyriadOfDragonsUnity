using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.CC10Frontier;

public sealed class ScoutWorldMapNodeRequest : CC10Request { public string? NodeId { get; set; } public string? ExpectedCatalogVersion { get; set; } }
public sealed class WorldMapScoutDto { public string NodeId { get; set; } = string.Empty; public long StartedUtcMs { get; set; } public long ReadyUtcMs { get; set; } }
public sealed class WorldMapFrontierActionDto { public int Current { get; set; } public int Cap { get; set; } = 60; public long NextAccrualUtcMs { get; set; } }
public sealed class WorldMapDailyMarkerDto { public string MarkerId { get; set; } = string.Empty; public string MarkerType { get; set; } = string.Empty; public string NodeId { get; set; } = string.Empty; public string DayKey { get; set; } = string.Empty; public string Seed { get; set; } = string.Empty; }
public sealed class WorldMapDailyMarkersResult : CC10ResultBase { public string DayKey { get; set; } = string.Empty; public string Seed { get; set; } = string.Empty; public List<WorldMapDailyMarkerDto> Markers { get; set; } = new(); }
public sealed class WorldMapMarchesResult : CC10ResultBase
{
    public List<CargoDto> Marches { get; set; } = new();
    public bool EligibilityAuthorityAvailable { get; set; }
    public int? BarracksLevel { get; set; }
    public int? FrontierLogisticsTier { get; set; }
    public int? VipTier { get; set; }
    public bool? Eligible { get; set; }
    public string? EligibilityReason { get; set; }
}
public sealed class AcceptWorldMapMarkerRequest : CC10Request { public string? MarkerId { get; set; } }
public sealed class StartWorldMapMarchRequest : CC10Request { public string? CargoId { get; set; } public int Slot { get; set; } }
public sealed class RecallWorldMapMarchRequest : CC10Request { public string? CargoId { get; set; } }
public sealed class WorldMapRaidStateResult : CC10ResultBase { public string DayKey { get; set; } = string.Empty; public int SeededRaidsToday { get; set; } public int MaximumRaidsPerUtcDay { get; set; } = 2; }

public sealed partial class CC10FrontierService
{
    private const int FrontierActionCap = 60;
    private const long FrontierActionIntervalMs = 30 * 60 * 1000L;
    private const long ScoutDurationMs = 10 * 60 * 1000L;
    private const int ScoutDailyLimit = 2;

    public Task<CC10CommandResult> ScoutWorldMapNodeAsync(IExecutionContext context, IGameApiClient apiClient, ScoutWorldMapNodeRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.WorldMap, "ScoutWorldMapNode", request, ctx =>
        {
            if (request == null || !IsSafeId(request.NodeId) || request.ExpectedCatalogVersion != WorldMapPublicBetaCatalog.Version) return Task.FromResult(Outcome.Fail(CC10Errors.AuthorityStale));
            AccrueFrontierAction(ctx.Doc, ctx.NowMs);
            var node = WorldMapPublicBetaCatalog.Nodes.FirstOrDefault(n => n.NodeId == request.NodeId);
            if (node == null) return Task.FromResult(Outcome.Fail(CC10Errors.UnknownEntity));
            if (ctx.Doc.WorldMapScoutDayKey != ctx.DayKey) { ctx.Doc.WorldMapScoutDayKey = ctx.DayKey; ctx.Doc.WorldMapScoutCount = 0; }
            if (ctx.Doc.WorldMapScoutCount >= ScoutDailyLimit) return Task.FromResult(Outcome.Fail(CC10Errors.DailyLimitReached));
            if (ctx.Doc.DiscoveredNodes.ContainsKey(node.NodeId) || ctx.Doc.WorldMapScoutedNodes.Contains(node.NodeId) || ctx.Doc.WorldMapPendingScouts.Any(s => s.NodeId == node.NodeId)) return Task.FromResult(Outcome.Fail(CC10Errors.AlreadyOwned));
            var discovered = new HashSet<string>(ctx.Doc.DiscoveredNodes.Keys, StringComparer.Ordinal);
            if (!string.IsNullOrEmpty(ctx.Doc.WorldMapBaseNodeId)) discovered.Add(ctx.Doc.WorldMapBaseNodeId);
            if (!discovered.Any(source => WorldMapPublicBetaCatalog.Nodes.First(n => n.NodeId == source).AdjacentNodeIds.Contains(node.NodeId, StringComparer.Ordinal))) return Task.FromResult(Outcome.Fail(CC10Errors.NotAdjacent));
            if (ctx.Doc.FrontierActionCurrent < 2) return Task.FromResult(Outcome.Fail(CC10Errors.InsufficientFrontierAction));
            ctx.Doc.FrontierActionCurrent -= 2;
            ctx.Doc.WorldMapScoutCount++;
            ctx.Doc.WorldMapPendingScouts.Add(new WorldMapScoutDto { NodeId = node.NodeId, StartedUtcMs = ctx.NowMs, ReadyUtcMs = ctx.NowMs + ScoutDurationMs });
            var spec = new ReceiptSpec { Namespace = "world-map-scout", EntityId = node.NodeId, AttemptId = ctx.Doc.WorldMapScoutCount.ToString(), RewardContract = "WorldMapScout" };
            return Task.FromResult(Outcome.Ok(spec, result => result.CatalogVersion = WorldMapPublicBetaCatalog.Version));
        });

    public Task<CC10CommandResult> CompleteWorldMapScoutAsync(IExecutionContext context, IGameApiClient apiClient, CC10Request? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.WorldMap, "CompleteWorldMapScout", request, ctx =>
        {
            var pending = ctx.Doc.WorldMapPendingScouts.FirstOrDefault(s => s.ReadyUtcMs <= ctx.NowMs);
            if (pending == null) return Task.FromResult(Outcome.Fail(CC10Errors.NotReady));
            ctx.Doc.WorldMapPendingScouts.Remove(pending); ctx.Doc.WorldMapScoutedNodes.Add(pending.NodeId);
            var spec = new ReceiptSpec { Namespace = "world-map-scout", EntityId = pending.NodeId, AttemptId = "complete", RewardContract = "WorldMapScoutReveal" };
            return Task.FromResult(Outcome.Ok(spec, result => result.CatalogVersion = WorldMapPublicBetaCatalog.Version));
        });

    public async Task<WorldMapDailyMarkersResult> GetWorldMapDailyMarkersAsync(IExecutionContext context, IGameApiClient apiClient)
    {
        var result = new WorldMapDailyMarkersResult();
        if (context == null || string.IsNullOrWhiteSpace(context.PlayerId)) return Reject(result, CC10Errors.AuthenticationRequired);
        var now = _clock.UtcNowMs; result.ServerUtcMs = now; result.DayKey = CC10Time.DayKey(now); result.Seed = CC10Hashing.Sha256Hex("world-map-markers|" + result.DayKey).Substring(0, 32);
        try
        {
            var state = await _store.LoadAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context));
            var nodes = state.DiscoveredNodes.Keys.Concat(state.WorldMapScoutedNodes).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList();
            if (nodes.Count == 0 && !string.IsNullOrEmpty(state.WorldMapBaseNodeId)) nodes.Add(state.WorldMapBaseNodeId);
            if (nodes.Count == 0) return Reject(result, CC10Errors.AuthorityUnavailable);
            string[] types = { "Patrol", "RelicRescue", "VeinConvoy" };
            for (int i = 0; i < types.Length; i++) result.Markers.Add(new WorldMapDailyMarkerDto { MarkerId = "marker_" + result.DayKey + "_" + i, MarkerType = types[i], NodeId = nodes[i % nodes.Count], DayKey = result.DayKey, Seed = result.Seed });
            result.StateVersion = state.StateVersion; result.Success = true; return result;
        }
        catch (CC10StorageException exception) { return Reject(result, exception.ErrorCode); }
    }

    public Task<CC10CommandResult> AcceptWorldMapMarkerAsync(IExecutionContext context, IGameApiClient apiClient, AcceptWorldMapMarkerRequest? request) => Task.FromResult(Reject(new CC10CommandResult(), CC10Errors.AuthorityUnavailable));
    public Task<WorldMapMarchesResult> GetWorldMapMarchesAsync(IExecutionContext context, IGameApiClient apiClient) => Task.FromResult(new WorldMapMarchesResult { EligibilityAuthorityAvailable = false, ErrorCode = CC10Errors.AuthorityUnavailable });
    public Task<CC10CommandResult> StartWorldMapMarchAsync(IExecutionContext context, IGameApiClient apiClient, StartWorldMapMarchRequest? request) => Task.FromResult(Reject(new CC10CommandResult(), CC10Errors.AuthorityUnavailable));

    public Task<CC10CommandResult> RecallWorldMapMarchAsync(IExecutionContext context, IGameApiClient apiClient, RecallWorldMapMarchRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.WorldMap, "RecallWorldMapMarch", request, ctx =>
        {
            var cargo = ctx.Doc.Cargo.FirstOrDefault(c => c.CargoId == request?.CargoId);
            if (cargo == null) return Task.FromResult(Outcome.Fail(CC10Errors.UnknownEntity));
            if (cargo.Status is not (CargoStatus.Accepted or CargoStatus.Scouting)) return Task.FromResult(Outcome.Fail(CC10Errors.InvalidState));
            cargo.Status = CargoStatus.Abandoned;
            var spec = new ReceiptSpec { Namespace = "world-map-march", EntityId = cargo.CargoId, AttemptId = "recall", RewardContract = "WorldMapMarchRecall" };
            return Task.FromResult(Outcome.Ok(spec, result => result.Cargo = cargo));
        });

    public Task<WorldMapRaidStateResult> GetWorldMapRaidStateAsync(IExecutionContext context, IGameApiClient apiClient)
    {
        var result = new WorldMapRaidStateResult();
        if (context == null || string.IsNullOrWhiteSpace(context.PlayerId)) return Task.FromResult(Reject(result, CC10Errors.AuthenticationRequired));
        result.ServerUtcMs = _clock.UtcNowMs; result.DayKey = CC10Time.DayKey(result.ServerUtcMs); result.Success = true; return Task.FromResult(result);
    }

    private static void AccrueFrontierAction(PlayerFrontierState state, long now)
    {
        if (state.FrontierActionLastAccrualUtcMs <= 0) { state.FrontierActionLastAccrualUtcMs = now; state.FrontierActionCurrent = FrontierActionCap; return; }
        long elapsed = Math.Max(0, now - state.FrontierActionLastAccrualUtcMs); long units = elapsed / FrontierActionIntervalMs;
        if (units > 0) { state.FrontierActionCurrent = Math.Min(FrontierActionCap, state.FrontierActionCurrent + (int)units); state.FrontierActionLastAccrualUtcMs += units * FrontierActionIntervalMs; }
    }
}
