using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;

namespace MyriadOfDragons.WorldMap
{
    /// <summary>CR-270: the real World Map gateway: the same <see cref="IWorldMapGateway"/> the screen already uses, answered by BE's CC10Frontier Cloud Code functions through the existing <see cref="ICc10FrontierGateway"/>
    /// transport (the name says HTTP; the wire is Cloud Code). Implemented against what BE has REGISTERED today: GetWorldMapRegion (chunks), GetWorldMapBaseSnapshot (private base state), PlaceWorldMapBase and
    /// RelocateWorldMapBase. Everything the contract still lists as "proposed" (overview, tile, placement offer, scout, march, recall, Frontier Action) fails closed with AUTHORITY_UNAVAILABLE: nothing is faked.
    /// The server sends no terrain sector, other players' bases or fog today, so a chunk shows only the player's own base, valid placement cells and BE's markers; terrain is a client hash of the region id (visual only).
    /// Used only outside the review build (see <see cref="WorldMapGateways"/>).</summary>
    public sealed class HttpWorldMapGateway : IWorldMapGateway
    {
        public const string Unavailable = "AUTHORITY_UNAVAILABLE";
        private readonly ICc10FrontierGateway _gw;
        private WorldMapState _state = new WorldMapState();

        public HttpWorldMapGateway(ICc10FrontierGateway gateway) { _gw = gateway; }

        private async Task<WorldMapResult<T>> Guard<T>(Func<Task<WorldMapResult<T>>> call)
        {
            if (_gw == null) return WorldMapResult<T>.Fail(Unavailable);
            try { return await call().ConfigureAwait(false); }
            catch (OperationCanceledException) { throw; }
            catch (Exception) { return WorldMapResult<T>.Fail("CONNECTION_LOST"); }
        }

        public Task<WorldMapResult<WorldMapOverview>> GetOverviewAsync(CancellationToken ct) => Task.FromResult(WorldMapResult<WorldMapOverview>.Fail(Unavailable));
        public Task<WorldMapResult<WorldMapTile>> GetTileAsync(string locationId, CancellationToken ct) => Task.FromResult(WorldMapResult<WorldMapTile>.Fail(Unavailable));
        public Task<WorldMapResult<PlacementOffer>> GetPlacementOfferAsync(CancellationToken ct) => Task.FromResult(WorldMapResult<PlacementOffer>.Fail(Unavailable));
        public Task<WorldMapResult<WorldMapState>> RecallMarchAsync(string cargoId, string requestId, long expectedStateVersion, CancellationToken ct) => Task.FromResult(WorldMapResult<WorldMapState>.Fail(Unavailable));
        public Task<WorldMapResult<WorldMapState>> ScoutAsync(string locationId, string requestId, long expectedStateVersion, CancellationToken ct) => Task.FromResult(WorldMapResult<WorldMapState>.Fail(Unavailable));
        public Task<WorldMapResult<WorldMapState>> MarchAsync(string locationId, string requestId, long expectedStateVersion, CancellationToken ct) => Task.FromResult(WorldMapResult<WorldMapState>.Fail(Unavailable));

        public Task<WorldMapResult<WorldMapChunk>> GetZoneChunkAsync(string zoneId, int chunkX, int chunkY, CancellationToken ct) => Guard(async () =>
        {
            int c = WorldMapMath.ChunkCells;
            var request = new Dictionary<string, object> { ["minX"] = chunkX * c, ["minY"] = chunkY * c, ["maxX"] = chunkX * c + c - 1, ["maxY"] = chunkY * c + c - 1 };
            var r = await _gw.CallAsync<Cc10WorldMapRegionSnapshotResult>(Cc10Endpoints.GetWorldMapRegion, request, ct).ConfigureAwait(false);
            if (r == null) return WorldMapResult<WorldMapChunk>.Fail("CONNECTION_LOST");
            if (!r.success) return WorldMapResult<WorldMapChunk>.Fail(string.IsNullOrEmpty(r.errorCode) ? Unavailable : r.errorCode);
            return WorldMapResult<WorldMapChunk>.Ok(MapRegion(r, zoneId, chunkX, chunkY));
        });

        /// <summary>Plain mapping (testable): BE's logical cells become chunk cells; occupiedByYou becomes the own base; BE marker types become marker kinds.</summary>
        public static WorldMapChunk MapRegion(Cc10WorldMapRegionSnapshotResult r, string zoneId, int chunkX, int chunkY)
        {
            var cells = new List<WorldMapCell>(); var markers = new List<WorldMapMarker>(); var byLocation = new Dictionary<string, WorldMapCell>();
            if (r.cells != null)
                foreach (Cc10WorldMapCellDto d in r.cells)
                {
                    if (d == null) continue;
                    var cell = new WorldMapCell { locationId = d.nodeId, gx = d.x, gy = d.y, sector = SectorOfRegion(d.regionId), occupancy = d.occupiedByYou ? CellOccupancy.Own : CellOccupancy.Empty };
                    cells.Add(cell); if (!string.IsNullOrEmpty(d.nodeId)) byLocation[d.nodeId] = cell;
                    if (d.occupiedByYou) markers.Add(new WorldMapMarker { markerId = "own_" + d.nodeId, kind = MarkerKind.BaseOwn, locationId = d.nodeId, gx = d.x, gy = d.y });
                }
            if (r.markers != null)
                foreach (Cc10WorldMapMarkerDto m in r.markers)
                {
                    if (m == null || string.IsNullOrEmpty(m.locationId) || !byLocation.TryGetValue(m.locationId, out WorldMapCell at)) continue;
                    string type = m.markerType ?? m.type ?? string.Empty;
                    MarkerKind kind = type.IndexOf("Relic", StringComparison.OrdinalIgnoreCase) >= 0 ? MarkerKind.HotspotRelic : type.IndexOf("Convoy", StringComparison.OrdinalIgnoreCase) >= 0 ? MarkerKind.HotspotConvoy : MarkerKind.HotspotPatrol;
                    markers.Add(new WorldMapMarker { markerId = m.markerId ?? m.id, kind = kind, locationId = m.locationId, gx = at.gx, gy = at.gy });
                }
            long.TryParse(r.mapVersion, out long mapVersion);
            return new WorldMapChunk { zoneId = zoneId, chunkX = chunkX, chunkY = chunkY, mapVersion = mapVersion, occupancyVersion = r.occupancyVersion, serverUtcMs = r.serverUtcMs, cells = cells.ToArray(), markers = markers.ToArray() };
        }

        private static int SectorOfRegion(string regionId) => string.IsNullOrEmpty(regionId) ? 0 : Math.Abs(regionId.GetHashCode()) % 5;

        public Task<WorldMapResult<WorldMapState>> GetStateAsync(CancellationToken ct) => Guard(async () =>
        {
            var r = await _gw.CallAsync<Cc10WorldMapBaseSnapshotResult>(Cc10Endpoints.GetWorldMapBaseSnapshot, null, ct).ConfigureAwait(false);
            if (r == null) return WorldMapResult<WorldMapState>.Fail("CONNECTION_LOST");
            if (!r.success) return WorldMapResult<WorldMapState>.Fail(string.IsNullOrEmpty(r.errorCode) ? Unavailable : r.errorCode);
            return WorldMapResult<WorldMapState>.Ok(_state = MapState(r));
        });

        /// <summary>Plain mapping (testable). Frontier Action and marches are not in this snapshot (GetWorldMapState is still proposed), so they stay zero/empty rather than invented.</summary>
        public static WorldMapState MapState(Cc10WorldMapBaseSnapshotResult r)
        {
            var s = new WorldMapState { stateVersion = r.stateVersion, serverUtcMs = r.serverUtcMs };
            Cc10WorldMapBasePlacementDto p = r.basePlacement;
            if (p != null && p.status != Cc10WorldMapBaseStatus.Unplaced && !string.IsNullOrEmpty(p.baseNodeId)) { s.baseLocationId = p.baseNodeId; s.baseGx = p.x; s.baseGy = p.y; }
            if (r.cooldownUntilUtc.HasValue) s.relocationCooldownUntilUtcMs = r.cooldownUntilUtc.Value;
            return s;
        }

        public Task<WorldMapResult<WorldMapState>> PlaceBaseAsync(string offerId, string locationId, string requestId, long expectedStateVersion, CancellationToken ct) => ChangeBase(Cc10WorldMapBaseOperation.Place, locationId, requestId, expectedStateVersion, ct);
        public Task<WorldMapResult<WorldMapState>> RelocateBaseAsync(string targetLocationId, string requestId, long expectedStateVersion, CancellationToken ct) => ChangeBase(Cc10WorldMapBaseOperation.Relocate, targetLocationId, requestId, expectedStateVersion, ct);

        private Task<WorldMapResult<WorldMapState>> ChangeBase(string operation, string nodeId, string requestId, long expectedStateVersion, CancellationToken ct) => Guard(async () =>
        {
            if (string.IsNullOrEmpty(nodeId)) return WorldMapResult<WorldMapState>.Fail("INVALID_REQUEST");
            var request = new Dictionary<string, object> { ["operation"] = operation, ["nodeId"] = nodeId, ["requestId"] = requestId, ["expectedStateVersion"] = expectedStateVersion };
            string endpoint = operation == Cc10WorldMapBaseOperation.Place ? Cc10Endpoints.PlaceWorldMapBase : Cc10Endpoints.RelocateWorldMapBase;
            var r = await _gw.CallAsync<Cc10WorldMapBasePlacementResult>(endpoint, request, ct).ConfigureAwait(false);
            if (r == null) return WorldMapResult<WorldMapState>.Fail("CONNECTION_LOST");
            if (!r.success) return WorldMapResult<WorldMapState>.Fail(string.IsNullOrEmpty(r.errorCode) ? Unavailable : r.errorCode);
            var s = new WorldMapState { stateVersion = r.stateVersion, serverUtcMs = r.serverUtcMs, baseLocationId = r.basePlacement != null ? r.basePlacement.baseNodeId : nodeId, baseGx = r.basePlacement != null ? r.basePlacement.x : -1, baseGy = r.basePlacement != null ? r.basePlacement.y : -1 };
            return WorldMapResult<WorldMapState>.Ok(_state = s);
        });
    }

    /// <summary>Chooses the gateway: the canned demo in the review build, the real Cloud Code gateway everywhere else (fail-closed while the network is switched off or the module is not deployed).</summary>
    public static class WorldMapGateways
    {
        public static IWorldMapGateway Create(ICc10FrontierGateway transport = null)
        {
            if (MyriadOfDragons.Metagame.ReviewBuild.IsOn) return new DemoWorldMapGateway();
            return new HttpWorldMapGateway(transport ?? new UnityCloudCodeCc10FrontierGateway());
        }
    }
}
