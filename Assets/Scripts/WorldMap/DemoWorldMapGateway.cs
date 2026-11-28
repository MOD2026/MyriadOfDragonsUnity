using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MyriadOfDragons.WorldMap
{
    /// <summary>CR-265: canned realm for the review build and captures: a 100 x 100 cell zone (5 x 5 chunks), 300 deterministic players, hotspots, my base and one march with one cargo squad. Synchronous
    /// completions (no yield). It does not re-implement server rules: it only answers self-consistent canned data and the typed errors.</summary>
    public sealed class DemoWorldMapGateway : IWorldMapGateway
    {
        public const long Now = 1_800_000_000_000L;
        public const int Players = 300;
        public int MyGx = 50, MyGy = 50;
        public bool Placed = true;
        private long _version = 1;
        private readonly MyriadOfDragons.Metagame.LocalSandboxState _sandboxState;
        private readonly Dictionary<long, CellOccupancy> _bases = new Dictionary<long, CellOccupancy>();
        private const string OfferId = "offer-1";
        private WorldMapMarch[] _marches;
        private int _action = 44;
        private readonly List<int[]> _revealed = new List<int[]>();      // scouted discs: gx, gy, radius
        private bool Fogged(int gx, int gy) { if (Math.Abs(gx - MyGx) + Math.Abs(gy - MyGy) <= 30) return false; foreach (int[] r in _revealed) if (Math.Abs(gx - r[0]) + Math.Abs(gy - r[1]) <= r[2]) return false; return true; }

        public DemoWorldMapGateway()
        {
            _sandboxState = MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled ? MyriadOfDragons.Metagame.LocalSandboxState.Load() : null;
            if (_sandboxState != null) _version = Math.Max(1L, _sandboxState.revision);
            for (int i = 0; i < Players; i++)
            {
                int gx = 4 + WorldMapMath.Hash(i, 7, WorldMapMath.ZoneCells - 8), gy = 4 + WorldMapMath.Hash(i, 13, WorldMapMath.ZoneCells - 8);
                if (Math.Abs(gx - MyGx) + Math.Abs(gy - MyGy) < 3) continue;
                long k = Key(gx, gy); if (_bases.ContainsKey(k)) continue;
                _bases[k] = i % 9 == 0 ? CellOccupancy.Ally : i % 11 == 0 ? CellOccupancy.Guild : CellOccupancy.Other;
            }
            _marches = new[] { new WorldMapMarch { cargoId = "cargo-1", slot = 1, state = "Scouting", startUtcMs = Now - 20000L, endUtcMs = Now + 100000L, toGx = MyGx + 9, toGy = MyGy + 4, kind = "Cavalry" } };
        }

        private static long Key(int gx, int gy) => ((long)gx << 32) ^ (uint)gy;
        private static Task<WorldMapResult<T>> Done<T>(T v) => Task.FromResult(WorldMapResult<T>.Ok(v));
        private static Task<WorldMapResult<T>> Fail<T>(string c) => Task.FromResult(WorldMapResult<T>.Fail(c));

        /// <summary>Terrain sector of a cell (the renderer maps it to a Terrain_* piece): five bands plus water on the border (5).</summary>
        public static int SectorOf(int gx, int gy)
        {
            if (gx < 3 || gy < 3 || gx >= WorldMapMath.ZoneCells - 3 || gy >= WorldMapMath.ZoneCells - 3) return 5;
            return ((gx / 17) + 2 * (gy / 17)) % 5;      // 0 grass, 1 forest, 2 snow, 3 desert, 4 ash
        }

        /// <summary>CR-370: every base of the demo realm as an overview dot (the player's own first).</summary>
        private static readonly string[] DemoNames = { "Aldric", "Brenna", "Corvin", "Dagna", "Edda", "Fenwick", "Garrick", "Hilde" }, DemoTags = { "DRG", "ASH", "VOW", "IRN" };      // review-realm sample names (a real server sends its own)

        private WorldMapDot[] Dots()
        {
            var list = new List<WorldMapDot>();
            if (Placed) list.Add(new WorldMapDot { gx = MyGx, gy = MyGy, occupancy = CellOccupancy.Own });
            foreach (var kv in _bases) list.Add(new WorldMapDot { gx = (int)(kv.Key >> 32), gy = (int)(uint)(kv.Key & 0xFFFFFFFFL), occupancy = kv.Value });
            return list.ToArray();
        }

        private CellOccupancy OccupancyAt(int gx, int gy) =>
            Placed && gx == MyGx && gy == MyGy ? CellOccupancy.Own : _bases.TryGetValue(Key(gx, gy), out var o) ? o : CellOccupancy.Empty;

        public Task<WorldMapResult<WorldMapOverview>> GetOverviewAsync(CancellationToken ct) =>
            Done(new WorldMapOverview { realmId = "demo-realm", mapVersion = 1, occupancyVersion = _version, serverUtcMs = Now, nextRefreshUtcMs = Now + 60000L, zoneChunksX = WorldMapMath.ZoneChunks, zoneChunksY = WorldMapMath.ZoneChunks, players = Players, dots = Dots() });

        public Task<WorldMapResult<WorldMapChunk>> GetZoneChunkAsync(string zoneId, int cx, int cy, CancellationToken ct)
        {
            if (cx < 0 || cy < 0 || cx >= WorldMapMath.ZoneChunks || cy >= WorldMapMath.ZoneChunks) return Fail<WorldMapChunk>("INVALID_REQUEST");
            var cells = new List<WorldMapCell>(); var markers = new List<WorldMapMarker>();
            for (int j = 0; j < WorldMapMath.ChunkCells; j++)
                for (int i = 0; i < WorldMapMath.ChunkCells; i++)
                {
                    int gx = cx * WorldMapMath.ChunkCells + i, gy = cy * WorldMapMath.ChunkCells + j;
                    CellOccupancy occ = OccupancyAt(gx, gy);
                    int sector = SectorOf(gx, gy);
                    cells.Add(new WorldMapCell { locationId = WorldMapMath.LocationId(gx, gy), gx = gx, gy = gy, sector = sector, occupancy = occ, enclave = gx >= 60 && gx < 68 && gy >= 30 && gy < 38, fogged = Fogged(gx, gy) });
                    if (occ != CellOccupancy.Empty)
                        markers.Add(new WorldMapMarker { markerId = "b" + gx + "_" + gy, kind = occ == CellOccupancy.Own ? MarkerKind.BaseOwn : occ == CellOccupancy.Guild ? MarkerKind.BaseGuild : MarkerKind.BaseAlly, locationId = WorldMapMath.LocationId(gx, gy), gx = gx, gy = gy,
                            ownerName = occ == CellOccupancy.Own ? null : DemoNames[WorldMapMath.Hash(gx, gy, DemoNames.Length)], guildTag = occ == CellOccupancy.Own ? null : DemoTags[WorldMapMath.Hash(gy, gx, DemoTags.Length)] });
                    else if (sector != 5 && WorldMapMath.Hash(gx, gy, 90) == 0)
                        markers.Add(new WorldMapMarker { markerId = "h" + gx + "_" + gy, kind = (MarkerKind)((int)MarkerKind.HotspotPatrol + WorldMapMath.Hash(gy, gx, 3)), locationId = WorldMapMath.LocationId(gx, gy), gx = gx, gy = gy });
                }
            var tokens = new List<WorldMapCargoToken>();
            if (cx == MyGx / WorldMapMath.ChunkCells && cy == MyGy / WorldMapMath.ChunkCells)
                foreach (WorldMapMarch m in _marches)
                    tokens.Add(new WorldMapCargoToken { kind = m.kind, tokenId = m.cargoId, fromGx = MyGx, fromGy = MyGy, toGx = m.toGx, toGy = m.toGy, startUtcMs = m.startUtcMs, endUtcMs = m.endUtcMs, mine = true });
            return Done(new WorldMapChunk { zoneId = zoneId, chunkX = cx, chunkY = cy, mapVersion = 1, occupancyVersion = _version, serverUtcMs = Now, cells = cells.ToArray(), markers = markers.ToArray(), tokens = tokens.ToArray() });
        }

        public Task<WorldMapResult<WorldMapTile>> GetTileAsync(string id, CancellationToken ct)
        {
            if (!WorldMapMath.TryParse(id, out int gx, out int gy)) return Fail<WorldMapTile>("INVALID_REQUEST");
            CellOccupancy occ = OccupancyAt(gx, gy);
            return Done(new WorldMapTile { locationId = id, gx = gx, gy = gy, sector = SectorOf(gx, gy), occupancy = occ, occupancyVersion = _version, serverUtcMs = Now, actions = occ == CellOccupancy.Own ? new[] { "Relocate" } : occ == CellOccupancy.Empty ? new[] { "Scout", "March", "Relocate" } : new[] { "Scout", "March" } });
        }

        public Task<WorldMapResult<WorldMapState>> GetStateAsync(CancellationToken ct) => Done(StateNow());

        private WorldMapState StateNow() => new WorldMapState
        {
            stateVersion = _version, serverUtcMs = Now, baseLocationId = Placed ? WorldMapMath.LocationId(MyGx, MyGy) : null, baseGx = Placed ? MyGx : -1, baseGy = Placed ? MyGy : -1,
            actionCurrent = _action, actionCap = 60, scoutsToday = 1, nextAccrualUtcMs = Now + 600000L, marches = _marches, slotsAvailable = 3,
        };

        public Task<WorldMapResult<PlacementOffer>> GetPlacementOfferAsync(CancellationToken ct)
        {
            var o = new PlacementOffer { offerId = OfferId, expiresUtcMs = Now + 600000L, serverUtcMs = Now, locationIds = new string[3], gx = new[] { 22, 48, 74 }, gy = new[] { 70, 24, 66 } };
            for (int i = 0; i < 3; i++) o.locationIds[i] = WorldMapMath.LocationId(o.gx[i], o.gy[i]);
            return Done(o);
        }

        public Task<WorldMapResult<WorldMapState>> PlaceBaseAsync(string offerId, string locationId, string requestId, long expectedStateVersion, CancellationToken ct)
        {
            if (offerId != OfferId) return Fail<WorldMapState>("OFFER_EXPIRED");
            if (expectedStateVersion != _version) return Fail<WorldMapState>("STALE_VERSION");
            if (!WorldMapMath.TryParse(locationId, out int gx, out int gy)) return Fail<WorldMapState>("INVALID_REQUEST");
            if (_bases.ContainsKey(Key(gx, gy))) return Fail<WorldMapState>("OCCUPIED");
            MyGx = gx; MyGy = gy; Placed = true; _version++; PersistSandboxState();
            return Done(StateNow());
        }

        public Task<WorldMapResult<WorldMapState>> RelocateBaseAsync(string target, string requestId, long expectedStateVersion, CancellationToken ct)
        {
            if (expectedStateVersion != _version) return Fail<WorldMapState>("STALE_VERSION");
            if (!WorldMapMath.TryParse(target, out int gx, out int gy)) return Fail<WorldMapState>("INVALID_REQUEST");
            if (_bases.ContainsKey(Key(gx, gy))) return Fail<WorldMapState>("OCCUPIED");
            if (_marches.Length > 0) return Fail<WorldMapState>("NOT_ELIGIBLE");      // an active march blocks relocation
            MyGx = gx; MyGy = gy; _version++; PersistSandboxState();
            return Done(StateNow());
        }

        public Task<WorldMapResult<WorldMapState>> ScoutAsync(string target, string requestId, long expectedStateVersion, CancellationToken ct)
        {
            if (expectedStateVersion != _version) return Fail<WorldMapState>("STALE_VERSION");
            if (!WorldMapMath.TryParse(target, out int gx, out int gy)) return Fail<WorldMapState>("INVALID_REQUEST");
            if (_action < 2) return Fail<WorldMapState>("NOT_ENOUGH_ACTION");
            _action -= 2; _revealed.Add(new[] { gx, gy, 8 }); _version++; PersistSandboxState();
            return Done(StateNow());
        }

        public Task<WorldMapResult<WorldMapState>> MarchAsync(string target, string requestId, long expectedStateVersion, CancellationToken ct)
        {
            if (expectedStateVersion != _version) return Fail<WorldMapState>("STALE_VERSION");
            if (!WorldMapMath.TryParse(target, out int gx, out int gy)) return Fail<WorldMapState>("INVALID_REQUEST");
            if (_marches.Length >= 3) return Fail<WorldMapState>("NOT_ELIGIBLE");      // no free slot
            var list = new List<WorldMapMarch>(_marches);
            list.Add(new WorldMapMarch { cargoId = "march-" + (_version + 1), slot = list.Count + 1, state = "Marching", startUtcMs = WorldMapMath.ClockMs, endUtcMs = WorldMapMath.ClockMs + 120000L, toGx = gx, toGy = gy, kind = (list.Count % 2 == 0) ? "Archer" : "Spear" });
            _marches = list.ToArray(); _version++; PersistSandboxState();
            return Done(StateNow());
        }

        public Task<WorldMapResult<WorldMapState>> RecallMarchAsync(string cargoId, string requestId, long expectedStateVersion, CancellationToken ct)
        {
            if (expectedStateVersion != _version) return Fail<WorldMapState>("STALE_VERSION");
            _marches = new WorldMapMarch[0]; _version++; PersistSandboxState();
            return Done(StateNow());
        }

        private void PersistSandboxState()
        {
            if (_sandboxState == null) return;
            _sandboxState.revision = _version;
            _sandboxState.Save();
        }
    }
}
