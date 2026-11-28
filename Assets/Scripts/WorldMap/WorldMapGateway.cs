using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MyriadOfDragons.WorldMap
{
    /// <summary>CR-265: client DTOs for the shared-realm World Map (docs/WORLD_MAP_SERVER_CONTRACT_2026-10-18.md). Ids are opaque; the client never derives legality from coordinates.</summary>
    public enum CellOccupancy { Empty, Own, Ally, Other, Guild }
    public enum MarkerKind { BaseOwn, BaseAlly, BaseGuild, EnclaveCorner, HotspotPatrol, HotspotRelic, HotspotConvoy, ScoutCamp, Raider }

    [Serializable] public sealed class WorldMapCell
    {
        public string locationId; public int gx, gy;      // gx, gy: realm cell coordinates (for drawing only)
        public int sector;                                // terrain sector id from the catalog (the renderer maps it to Terrain_*)
        public CellOccupancy occupancy; public bool enclave, fogged;
    }
    [Serializable] public sealed class WorldMapMarker { public string markerId; public MarkerKind kind; public string locationId; public int gx, gy; public string ownerName, guildTag; }      // CR-376: the name label above a castle (additive: empty when the server sends none)
    [Serializable] public sealed class WorldMapCargoToken { public string kind = "Spear"; public string tokenId; public int fromGx, fromGy, toGx, toGy; public long startUtcMs, endUtcMs; public bool mine; }
    [Serializable] public sealed class WorldMapChunk
    {
        public string realmId = "demo-realm", zoneId = "z0"; public int chunkX, chunkY; public long mapVersion, occupancyVersion, serverUtcMs;
        public WorldMapCell[] cells = new WorldMapCell[0]; public WorldMapMarker[] markers = new WorldMapMarker[0]; public WorldMapCargoToken[] tokens = new WorldMapCargoToken[0];
    }
    /// <summary>CR-370: one base on the overview (the minimap draws a dot per base without loading every chunk). Additive: a server that sends none gets an empty list.</summary>
    [Serializable] public sealed class WorldMapDot { public int gx, gy; public CellOccupancy occupancy; }
    [Serializable] public sealed class WorldMapOverview { public string realmId; public long mapVersion, occupancyVersion, serverUtcMs, nextRefreshUtcMs; public int zoneChunksX, zoneChunksY; public int players; public WorldMapDot[] dots = new WorldMapDot[0]; }
    [Serializable] public sealed class WorldMapTile { public string locationId; public int gx, gy, sector; public CellOccupancy occupancy; public string[] actions = new string[0]; public long occupancyVersion, serverUtcMs; }
    [Serializable] public sealed class PlacementOffer { public string offerId; public string[] locationIds = new string[0]; public int[] gx = new int[0], gy = new int[0]; public long expiresUtcMs, serverUtcMs; }
    [Serializable] public sealed class WorldMapMarch { public string cargoId; public int slot; public string state; public long startUtcMs, endUtcMs; public int toGx, toGy; public string kind = "Spear"; }
    [Serializable] public sealed class WorldMapState
    {
        public long stateVersion, serverUtcMs; public string baseLocationId; public int baseGx = -1, baseGy = -1;
        public int actionCurrent, actionCap, scoutsToday; public long nextAccrualUtcMs; public long relocationCooldownUntilUtcMs;
        public WorldMapMarch[] marches = new WorldMapMarch[0]; public int slotsAvailable;
    }
    public sealed class WorldMapResult<T>
    {
        public bool success; public string errorCode; public T value;
        public static WorldMapResult<T> Ok(T v) => new WorldMapResult<T> { success = true, value = v };
        public static WorldMapResult<T> Fail(string code) => new WorldMapResult<T> { errorCode = code };
    }

    /// <summary>The seam to the Realm service. Every mutation carries an immutable requestId and expectedStateVersion; an identical retry replays the receipt. The real implementation is a Cloud Code caller (not built); DemoWorldMapGateway answers canned data.</summary>
    public interface IWorldMapGateway
    {
        Task<WorldMapResult<WorldMapOverview>> GetOverviewAsync(CancellationToken ct);
        Task<WorldMapResult<WorldMapChunk>> GetZoneChunkAsync(string zoneId, int chunkX, int chunkY, CancellationToken ct);
        Task<WorldMapResult<WorldMapTile>> GetTileAsync(string locationId, CancellationToken ct);
        Task<WorldMapResult<WorldMapState>> GetStateAsync(CancellationToken ct);
        Task<WorldMapResult<PlacementOffer>> GetPlacementOfferAsync(CancellationToken ct);
        Task<WorldMapResult<WorldMapState>> PlaceBaseAsync(string offerId, string locationId, string requestId, long expectedStateVersion, CancellationToken ct);
        Task<WorldMapResult<WorldMapState>> RelocateBaseAsync(string targetLocationId, string requestId, long expectedStateVersion, CancellationToken ct);
        Task<WorldMapResult<WorldMapState>> RecallMarchAsync(string cargoId, string requestId, long expectedStateVersion, CancellationToken ct);
        Task<WorldMapResult<WorldMapState>> ScoutAsync(string locationId, string requestId, long expectedStateVersion, CancellationToken ct);
        Task<WorldMapResult<WorldMapState>> MarchAsync(string locationId, string requestId, long expectedStateVersion, CancellationToken ct);
    }

    /// <summary>Pure cell math shared by the gateway and the renderer: chunk size, ids and the isometric projection (160 x 80 px diamond at zoom 1).</summary>
    public static class WorldMapMath
    {
        /// <summary>The demo clock (ms): the screen advances it; captures set it. Real gateways use server time.</summary>
        public static long ClockMs = 1_800_000_000_000L;
        public const int ChunkCells = 20, ZoneChunks = 20, ZoneCells = ChunkCells * ZoneChunks;
        public const float TileW = 160f, TileH = 80f;

        public static string LocationId(int gx, int gy) => "L" + gx + "_" + gy;
        public static bool TryParse(string id, out int gx, out int gy)
        {
            gx = gy = 0;
            if (string.IsNullOrEmpty(id) || id[0] != 'L') return false;
            string[] p = id.Substring(1).Split('_');
            return p.Length == 2 && int.TryParse(p[0], out gx) && int.TryParse(p[1], out gy);
        }
        public static int ChunkOf(int g) => g < 0 ? (g - ChunkCells + 1) / ChunkCells : g / ChunkCells;
        /// <summary>Cell centre on the map plane (pixels, y down) at zoom 1: x = (gx - gy) * W/2, y = (gx + gy) * H/2.</summary>
        public static (float x, float y) ToPlane(int gx, int gy) => ((gx - gy) * TileW * 0.5f, (gx + gy) * TileH * 0.5f);
        /// <summary>The cell under a map-plane point (inverse of ToPlane, rounded to the nearest cell centre).</summary>
        public static (int gx, int gy) FromPlane(float x, float y)
        {
            float a = x / (TileW * 0.5f), b = y / (TileH * 0.5f);      // a = gx - gy, b = gx + gy
            return (UnityEngine.Mathf.RoundToInt((a + b) * 0.5f), UnityEngine.Mathf.RoundToInt((b - a) * 0.5f));
        }
        /// <summary>Back-to-front draw order: larger gx + gy draws later (in front).</summary>
        public static int Depth(int gx, int gy) => gx + gy;
        /// <summary>Deterministic 0..n-1 from a cell id (terrain variety inside a sector).</summary>
        public static int Hash(int gx, int gy, int n)
        {
            unchecked { uint h = 2166136261u; h = (h ^ (uint)gx) * 16777619u; h = (h ^ (uint)gy) * 16777619u; h ^= h >> 13; return (int)(h % (uint)Math.Max(1, n)); }
        }
    }
}
