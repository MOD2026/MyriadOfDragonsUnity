using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Realm;
using MyriadOfDragons.UI;
using MyriadOfDragons.WorldMap;
using Unity.Services.CloudCode;

namespace MyriadOfDragons.Metagame
{
    // MT-55 / MT-56: the World Map gateways behind the realm screen (MyriadOfDragons.WorldMap.IWorldMapGateway, docs/WORLD_MAP_SERVER_CONTRACT_2026-10-18.md, "CC13 client wire extension").
    //   RealmWorldMapGateway    the real adapter (world_map flag ON): the CC10Frontier functions of the contract, every call limited to 8 s; chunk reads, Place and Relocate go through the existing HttpWorldMapGateway.
    //   LocalWorldMapGateway    the in-memory server (world_map flag OFF): follows the contract's rules, no network, nothing invented beyond the player's own realm.
    //   StickyIdWorldMapGateway keeps one request id per intent until the server gives a definitive answer, so a retry after an offline answer replays the same receipt.
    //   WorldMapServices        the single choice of gateway for the screens. The canned review realm (DemoWorldMapGateway) is used only in a review build (MOD_DEMO_DATA) or the editor.

    /// <summary>The server's error strings (contract names plus the CC10 envelope names) as a small enum, and the one neutral line for each.</summary>
    public enum WorldMapCode { Ok, Offline, Unavailable, Occupied, StaleVersion, OfferExpired, NotEligible, NotEnoughAction, DailyLimit, Conflict, Invalid }

    public static class WorldMapCodes
    {
        public static WorldMapCode Parse(string errorCode)
        {
            if (string.IsNullOrEmpty(errorCode)) return WorldMapCode.Ok;
            switch (errorCode.ToUpperInvariant())
            {
                case "OCCUPIED": return WorldMapCode.Occupied;
                case "STALE_VERSION": case "AUTHORITYSTALE": return WorldMapCode.StaleVersion;
                case "OFFER_EXPIRED": return WorldMapCode.OfferExpired;
                case "NOT_ELIGIBLE": return WorldMapCode.NotEligible;
                case "NOT_ENOUGH_ACTION": return WorldMapCode.NotEnoughAction;
                case "DAILY_LIMIT": case "SCOUT_DAILY_LIMIT": return WorldMapCode.DailyLimit;
                case "CONFLICT": case "REQUEST_ID_REUSED": return WorldMapCode.Conflict;
                case "INVALID_REQUEST": return WorldMapCode.Invalid;
                case "OFFLINE": case "OFFLINE_CLAIM_REJECTED": case "CONNECTION_LOST": return WorldMapCode.Offline;
                default: return WorldMapCode.Unavailable;      // AUTHORITY_UNAVAILABLE, STORAGE_UNAVAILABLE, MODULE_NOT_DEPLOYED, NETWORK_DISABLED, anything unknown: nothing was committed
            }
        }

        /// <summary>True for an answer that says nothing about the request itself (the network or the module was not reachable): the request id is kept for the retry.</summary>
        public static bool IsTransient(string errorCode)
        {
            WorldMapCode c = Parse(errorCode);
            return c == WorldMapCode.Offline || c == WorldMapCode.Unavailable;
        }

        public static string Message(WorldMapCode code)
        {
            switch (code)
            {
                case WorldMapCode.Ok: return null;
                case WorldMapCode.Offline: case WorldMapCode.Unavailable: return OfflineRetryState.Line;
                case WorldMapCode.Occupied: return StringTable.T("worldmap.occupied", "That spot has just been taken. Pick another.");
                case WorldMapCode.OfferExpired: return StringTable.T("worldmap.offer_expired", "These spots have expired. Open the offer again.");
                case WorldMapCode.StaleVersion: case WorldMapCode.Conflict: return StringTable.T("worldmap.refreshing", "The map changed. Refreshing.");
                case WorldMapCode.NotEnoughAction: return StringTable.T("worldmap.not_enough_action", "Not enough Frontier Action yet.");
                case WorldMapCode.DailyLimit: return StringTable.T("worldmap.daily_limit", "No more scouting today.");
                default: return StringTable.T("worldmap.not_eligible", "That is not possible right now.");
            }
        }
    }

    /// <summary>The wire shape of the contract's CC10Frontier replies (one superset class; a field a function does not return stays at its default).</summary>
    [Serializable]
    public sealed class WorldMapWire
    {
        [Serializable] public sealed class Action { public int current, cap; public long nextAccrualUtcMs; }
        [Serializable] public sealed class Cand { public string locationId; public float x, y; }
        [Serializable] public sealed class March { public string cargoId, locationId, state, kind; public int slot, toGx, toGy; public long startUtcMs, endUtcMs; }

        public string errorCode, realmId, offerId, locationId, occupancy, sector;
        public bool isEnclave;
        public long serverUtcMs, stateVersion, expiresUtcMs, nextRefreshUtcMs, mapVersion, occupancyVersion, version, relocationCooldownUntilUtcMs;
        public int playerCount, scoutsToday, slotsAvailable, gx, gy;
        public Action frontierAction;
        public Cand[] candidates;
        public March[] marches;
        public string[] actions;
    }

    public static class WorldMapWireMap
    {
        public static WorldMapState ToState(WorldMapWire w)
        {
            var s = new WorldMapState
            {
                stateVersion = w.stateVersion, serverUtcMs = w.serverUtcMs, relocationCooldownUntilUtcMs = w.relocationCooldownUntilUtcMs, scoutsToday = w.scoutsToday, slotsAvailable = w.slotsAvailable,
                actionCurrent = w.frontierAction == null ? 0 : w.frontierAction.current, actionCap = w.frontierAction == null ? 0 : w.frontierAction.cap, nextAccrualUtcMs = w.frontierAction == null ? 0 : w.frontierAction.nextAccrualUtcMs,
            };
            var list = new List<WorldMapMarch>();
            if (w.marches != null)
                foreach (WorldMapWire.March m in w.marches)
                {
                    if (m == null) continue;
                    int tx = m.toGx, ty = m.toGy;
                    if (tx == 0 && ty == 0 && WorldMapMath.TryParse(m.locationId, out int px, out int py)) { tx = px; ty = py; }
                    list.Add(new WorldMapMarch { cargoId = m.cargoId, slot = m.slot > 0 ? m.slot : list.Count + 1, state = m.state, startUtcMs = m.startUtcMs, endUtcMs = m.endUtcMs, toGx = tx, toGy = ty, kind = string.IsNullOrEmpty(m.kind) ? "Spear" : m.kind });
                }
            s.marches = list.ToArray();
            return s;
        }

        public static PlacementOffer ToOffer(WorldMapWire w)
        {
            int n = w.candidates == null ? 0 : w.candidates.Length;
            var o = new PlacementOffer { offerId = w.offerId, expiresUtcMs = w.expiresUtcMs, serverUtcMs = w.serverUtcMs, locationIds = new string[n], gx = new int[n], gy = new int[n] };
            for (int i = 0; i < n; i++)
            {
                WorldMapWire.Cand c = w.candidates[i];
                o.locationIds[i] = c == null ? null : c.locationId;
                o.gx[i] = c == null ? 0 : (int)System.Math.Round(c.x);
                o.gy[i] = c == null ? 0 : (int)System.Math.Round(c.y);
            }
            return o;
        }

        public static CellOccupancy ParseOccupancy(string s)
        {
            switch ((s ?? string.Empty).ToLowerInvariant())
            {
                case "own": return CellOccupancy.Own;
                case "ally": return CellOccupancy.Ally;
                case "guild": return CellOccupancy.Guild;
                case "other": return CellOccupancy.Other;
                default: return CellOccupancy.Empty;
            }
        }

        public static WorldMapTile ToTile(WorldMapWire w)
        {
            int gx = w.gx, gy = w.gy;
            if (gx == 0 && gy == 0 && WorldMapMath.TryParse(w.locationId, out int px, out int py)) { gx = px; gy = py; }
            int.TryParse(w.sector, out int sector);
            return new WorldMapTile { locationId = w.locationId, gx = gx, gy = gy, sector = sector, occupancy = ParseOccupancy(w.occupancy), actions = w.actions ?? new string[0], occupancyVersion = w.version != 0 ? w.version : w.occupancyVersion, serverUtcMs = w.serverUtcMs };
        }

        public static WorldMapOverview ToOverview(WorldMapWire w) => new WorldMapOverview
        {
            realmId = w.realmId, mapVersion = w.mapVersion, occupancyVersion = w.occupancyVersion, serverUtcMs = w.serverUtcMs, nextRefreshUtcMs = w.nextRefreshUtcMs, zoneChunksX = WorldMapMath.ZoneChunks, zoneChunksY = WorldMapMath.ZoneChunks, players = w.playerCount,
        };

        /// <summary>The reply as a result: an error code wins; a reply with no body is a lost connection.</summary>
        public static WorldMapResult<T> Wrap<T>(WorldMapWire w, Func<WorldMapWire, T> map)
        {
            if (w == null) return WorldMapResult<T>.Fail("CONNECTION_LOST");
            return string.IsNullOrEmpty(w.errorCode) ? WorldMapResult<T>.Ok(map(w)) : WorldMapResult<T>.Fail(w.errorCode);
        }
    }

    /// <summary>The real adapter (world_map flag ON): module CC10Frontier, the function names of the contract, each call limited to 8 s, any failure a typed error and nothing committed or faked. Chunk reads, Place and Relocate go to the existing registered functions through <see cref="HttpWorldMapGateway"/>.
    /// NOT VERIFIED against a deployed module (the contract says the new functions are not deployed yet).</summary>
    public sealed class RealmWorldMapGateway : IWorldMapGateway
    {
        public const string Module = "CC10Frontier";
        public const string FnOverview = "GetWorldMapOverview", FnTile = "GetWorldMapTile", FnOffer = "GetWorldMapPlacementOffer", FnState = "GetWorldMapState", FnScout = "ScoutWorldMapNode", FnStartMarch = "StartWorldMapMarch", FnRecall = "RecallWorldMapMarch";

        /// <summary>Tests only: replaces the sign-in and Cloud Code call (a fake that may never answer).</summary>
        public static Func<string, Dictionary<string, object>, Task<WorldMapWire>> TransportForTests;

        private readonly IWorldMapGateway _registered;      // chunk reads, Place, Relocate, the base snapshot

        public RealmWorldMapGateway(IWorldMapGateway registered) { _registered = registered; }

        private static async Task<WorldMapResult<T>> Call<T>(string function, Dictionary<string, object> request, Func<WorldMapWire, T> map)
        {
            try
            {
                if (!ReleaseFlags.ModuleEnabled(ReleaseFlags.Module.WorldMap)) return WorldMapResult<T>.Fail("NETWORK_DISABLED");
                Task<WorldMapWire> call = TransportForTests != null ? TransportForTests(function, request) : LiveAsync(function, request);
                WorldMapWire w = await NetworkTimeout.Run(call).ConfigureAwait(false);
                return WorldMapWireMap.Wrap(w, map);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception) { return WorldMapResult<T>.Fail("CONNECTION_LOST"); }
        }

        private static async Task<WorldMapWire> LiveAsync(string function, Dictionary<string, object> request)
        {
            await new MyriadOfDragons.Social.UnityAuthenticationIdentityBootstrapGateway().BootstrapAsync(CancellationToken.None);
            var args = request == null || request.Count == 0 ? new Dictionary<string, object>() : new Dictionary<string, object> { { "request", request } };
            return await CloudCodeService.Instance.CallModuleEndpointAsync<WorldMapWire>(Module, function, args);
        }

        private static Dictionary<string, object> Mut(string requestId, long expectedStateVersion) => new Dictionary<string, object> { { "requestId", requestId }, { "expectedStateVersion", expectedStateVersion } };

        public Task<WorldMapResult<WorldMapOverview>> GetOverviewAsync(CancellationToken ct) => Call(FnOverview, null, WorldMapWireMap.ToOverview);
        public Task<WorldMapResult<WorldMapTile>> GetTileAsync(string locationId, CancellationToken ct) => Call(FnTile, new Dictionary<string, object> { { "locationId", locationId } }, WorldMapWireMap.ToTile);
        public Task<WorldMapResult<PlacementOffer>> GetPlacementOfferAsync(CancellationToken ct) => Call(FnOffer, null, WorldMapWireMap.ToOffer);

        public Task<WorldMapResult<WorldMapChunk>> GetZoneChunkAsync(string zoneId, int chunkX, int chunkY, CancellationToken ct) => _registered.GetZoneChunkAsync(zoneId, chunkX, chunkY, ct);
        public Task<WorldMapResult<WorldMapState>> PlaceBaseAsync(string offerId, string locationId, string requestId, long expectedStateVersion, CancellationToken ct) => _registered.PlaceBaseAsync(offerId, locationId, requestId, expectedStateVersion, ct);
        public Task<WorldMapResult<WorldMapState>> RelocateBaseAsync(string targetLocationId, string requestId, long expectedStateVersion, CancellationToken ct) => _registered.RelocateBaseAsync(targetLocationId, requestId, expectedStateVersion, ct);

        /// <summary>The Frontier Action, scouts and marches come from GetWorldMapState; the base comes from the registered base snapshot. Either one alone is enough to draw the map: a server without the new function still shows the base.</summary>
        public async Task<WorldMapResult<WorldMapState>> GetStateAsync(CancellationToken ct)
        {
            WorldMapResult<WorldMapState> live = await Call(FnState, null, WorldMapWireMap.ToState).ConfigureAwait(false);
            WorldMapResult<WorldMapState> baseSnap = await _registered.GetStateAsync(ct).ConfigureAwait(false);
            if (!live.success) return baseSnap != null && baseSnap.success ? baseSnap : live;
            if (baseSnap != null && baseSnap.success && baseSnap.value != null)
            {
                live.value.baseLocationId = baseSnap.value.baseLocationId; live.value.baseGx = baseSnap.value.baseGx; live.value.baseGy = baseSnap.value.baseGy;
                if (baseSnap.value.relocationCooldownUntilUtcMs > 0) live.value.relocationCooldownUntilUtcMs = baseSnap.value.relocationCooldownUntilUtcMs;
            }
            return live;
        }

        private Task<WorldMapResult<WorldMapState>> Mutate(string function, Dictionary<string, object> r) => MutateThenMerge(Call(function, r, WorldMapWireMap.ToState));

        /// <summary>A mutation answer carries the new state without the base: keep the base from the last read so the screen does not lose it.</summary>
        private async Task<WorldMapResult<WorldMapState>> MutateThenMerge(Task<WorldMapResult<WorldMapState>> call)
        {
            WorldMapResult<WorldMapState> r = await call.ConfigureAwait(false);
            if (!r.success || r.value == null) return r;
            WorldMapResult<WorldMapState> baseSnap = await _registered.GetStateAsync(CancellationToken.None).ConfigureAwait(false);
            if (baseSnap != null && baseSnap.success && baseSnap.value != null) { r.value.baseLocationId = baseSnap.value.baseLocationId; r.value.baseGx = baseSnap.value.baseGx; r.value.baseGy = baseSnap.value.baseGy; }
            return r;
        }

        public Task<WorldMapResult<WorldMapState>> ScoutAsync(string locationId, string requestId, long expectedStateVersion, CancellationToken ct)
        {
            Dictionary<string, object> r = Mut(requestId, expectedStateVersion); r["locationId"] = locationId;
            return Mutate(FnScout, r);
        }

        public Task<WorldMapResult<WorldMapState>> MarchAsync(string locationId, string requestId, long expectedStateVersion, CancellationToken ct)
        {
            Dictionary<string, object> r = Mut(requestId, expectedStateVersion); r["locationId"] = locationId;
            return Mutate(FnStartMarch, r);
        }

        public Task<WorldMapResult<WorldMapState>> RecallMarchAsync(string cargoId, string requestId, long expectedStateVersion, CancellationToken ct)
        {
            Dictionary<string, object> r = Mut(requestId, expectedStateVersion); r["cargoId"] = cargoId;
            return Mutate(FnRecall, r);
        }
    }

    /// <summary>Keeps one request id per intent (operation + target) until the server gives a definitive answer: the screen asks with a fresh id every time, so without this an offline retry would be a second request. A transient answer (offline, unavailable) keeps the id; any other answer ends the intent.</summary>
    public sealed class StickyIdWorldMapGateway : IWorldMapGateway
    {
        private readonly IWorldMapGateway _inner;
        public StickyIdWorldMapGateway(IWorldMapGateway inner) { _inner = inner; }

        private async Task<WorldMapResult<WorldMapState>> Sticky(string intent, Func<string, Task<WorldMapResult<WorldMapState>>> call)
        {
            string key = "worldmap:" + intent;
            WorldMapResult<WorldMapState> r = await call(RealmRequestIds.Intent(key)).ConfigureAwait(false);
            if (r != null && (r.success || !WorldMapCodes.IsTransient(r.errorCode))) RealmRequestIds.Done(key);
            return r;
        }

        public Task<WorldMapResult<WorldMapOverview>> GetOverviewAsync(CancellationToken ct) => _inner.GetOverviewAsync(ct);
        public Task<WorldMapResult<WorldMapChunk>> GetZoneChunkAsync(string zoneId, int chunkX, int chunkY, CancellationToken ct) => _inner.GetZoneChunkAsync(zoneId, chunkX, chunkY, ct);
        public Task<WorldMapResult<WorldMapTile>> GetTileAsync(string locationId, CancellationToken ct) => _inner.GetTileAsync(locationId, ct);
        public Task<WorldMapResult<WorldMapState>> GetStateAsync(CancellationToken ct) => _inner.GetStateAsync(ct);
        public Task<WorldMapResult<PlacementOffer>> GetPlacementOfferAsync(CancellationToken ct) => _inner.GetPlacementOfferAsync(ct);
        public Task<WorldMapResult<WorldMapState>> PlaceBaseAsync(string offerId, string locationId, string requestId, long v, CancellationToken ct) => Sticky("place:" + locationId, id => _inner.PlaceBaseAsync(offerId, locationId, id, v, ct));
        public Task<WorldMapResult<WorldMapState>> RelocateBaseAsync(string target, string requestId, long v, CancellationToken ct) => Sticky("relocate:" + target, id => _inner.RelocateBaseAsync(target, id, v, ct));
        public Task<WorldMapResult<WorldMapState>> RecallMarchAsync(string cargoId, string requestId, long v, CancellationToken ct) => Sticky("recall:" + cargoId, id => _inner.RecallMarchAsync(cargoId, id, v, ct));
        public Task<WorldMapResult<WorldMapState>> ScoutAsync(string locationId, string requestId, long v, CancellationToken ct) => Sticky("scout:" + locationId, id => _inner.ScoutAsync(locationId, id, v, ct));
        public Task<WorldMapResult<WorldMapState>> MarchAsync(string locationId, string requestId, long v, CancellationToken ct) => Sticky("march:" + locationId, id => _inner.MarchAsync(locationId, id, v, ct));
    }

    /// <summary>The in-memory server used while the world_map flag is OFF. It follows the contract's rules for the player's own realm (an offer of exactly three cells that expires after 10 minutes, one winner per cell, 60 Frontier Action accruing 1 per 30 minutes, scout cost 2 and two a day, march slots, recall only before departure, replay of an identical request id and Conflict for a changed payload)
    /// and has no other players. Times are the screen's map clock (<see cref="WorldMapMath.ClockMs"/> unless a test passes its own clock).</summary>
    public sealed class LocalWorldMapGateway : IWorldMapGateway
    {
        public const int ActionCap = 60, ScoutCost = 2, ScoutsPerDay = 2, OfferMinutes = 10, AccrualMinutes = 30, MarchSeconds = 120, RelocationCooldownHours = 24, FogRadius = 8, SightRadius = 30;
        public static readonly int[] OfferGx = { 46, 50, 54 }, OfferGy = { 52, 46, 53 };

        public Func<long> ClockMs = () => WorldMapMath.ClockMs;
        public readonly HashSet<string> OccupiedByOthers = new HashSet<string>();
        public int Slots = 1;

        private long _version = 1;
        private int _action = ActionCap;
        private long _lastAccrual;
        private long _day = -1;
        private int _scoutsToday;
        private string _base; private int _baseGx = -1, _baseGy = -1;
        private string _offerId; private long _offerExpires;
        private long _cooldownUntil;
        private int _cargoSeq;
        private readonly List<int[]> _revealed = new List<int[]>();
        private readonly List<WorldMapMarch> _marches = new List<WorldMapMarch>();
        private readonly Dictionary<string, KeyValuePair<string, WorldMapState>> _receipts = new Dictionary<string, KeyValuePair<string, WorldMapState>>();

        public LocalWorldMapGateway(Func<long> clock = null) { if (clock != null) ClockMs = clock; _lastAccrual = ClockMs(); }

        private static Task<WorldMapResult<T>> Done<T>(T v) => Task.FromResult(WorldMapResult<T>.Ok(v));
        private static Task<WorldMapResult<T>> Fail<T>(string c) => Task.FromResult(WorldMapResult<T>.Fail(c));

        private void Tick()
        {
            long now = ClockMs();
            long step = AccrualMinutes * 60000L;
            while (_action < ActionCap && now - _lastAccrual >= step) { _action++; _lastAccrual += step; }
            if (_action >= ActionCap) _lastAccrual = now;
            long day = now / 86400000L;
            if (day != _day) { _day = day; _scoutsToday = 0; }
        }

        private WorldMapState Snapshot()
        {
            Tick();
            var list = new List<WorldMapMarch>();
            foreach (WorldMapMarch m in _marches) list.Add(new WorldMapMarch { cargoId = m.cargoId, slot = m.slot, state = m.state, startUtcMs = m.startUtcMs, endUtcMs = m.endUtcMs, toGx = m.toGx, toGy = m.toGy, kind = m.kind });
            return new WorldMapState
            {
                stateVersion = _version, serverUtcMs = ClockMs(), baseLocationId = _base, baseGx = _baseGx, baseGy = _baseGy, actionCurrent = _action, actionCap = ActionCap, scoutsToday = _scoutsToday,
                nextAccrualUtcMs = _lastAccrual + AccrualMinutes * 60000L, relocationCooldownUntilUtcMs = _cooldownUntil, marches = list.ToArray(), slotsAvailable = Slots,
            };
        }

        private static bool IsOffered(int gx, int gy) { for (int i = 0; i < OfferGx.Length; i++) if (OfferGx[i] == gx && OfferGy[i] == gy) return true; return false; }

        private bool Fogged(int gx, int gy)
        {
            if (_base == null) return false;
            if (System.Math.Abs(gx - _baseGx) + System.Math.Abs(gy - _baseGy) <= SightRadius) return false;
            foreach (int[] r in _revealed) if (System.Math.Abs(gx - r[0]) + System.Math.Abs(gy - r[1]) <= r[2]) return false;
            return true;
        }

        private CellOccupancy OccupancyAt(int gx, int gy) => _base != null && gx == _baseGx && gy == _baseGy ? CellOccupancy.Own : OccupiedByOthers.Contains(WorldMapMath.LocationId(gx, gy)) ? CellOccupancy.Other : CellOccupancy.Empty;

        /// <summary>The idempotent-mutation envelope: the same id and payload replay the receipt, the same id with another payload is a Conflict, a stale version is refused.</summary>
        private Task<WorldMapResult<WorldMapState>> Mutate(string requestId, string payload, long expectedStateVersion, Func<string> apply)
        {
            Tick();
            if (_receipts.TryGetValue(requestId, out KeyValuePair<string, WorldMapState> prior)) return prior.Key == payload ? Done(prior.Value) : Fail<WorldMapState>("CONFLICT");
            if (expectedStateVersion != _version) return Fail<WorldMapState>("STALE_VERSION");
            string error = apply();
            if (error != null) return Fail<WorldMapState>(error);
            _version++;
            WorldMapState after = Snapshot();
            _receipts[requestId] = new KeyValuePair<string, WorldMapState>(payload, after);
            return Done(after);
        }

        public Task<WorldMapResult<WorldMapOverview>> GetOverviewAsync(CancellationToken ct) =>
            Done(new WorldMapOverview { realmId = "local", mapVersion = 1, occupancyVersion = _version, serverUtcMs = ClockMs(), nextRefreshUtcMs = ClockMs() + 60000L, zoneChunksX = WorldMapMath.ZoneChunks, zoneChunksY = WorldMapMath.ZoneChunks, players = 1 });

        public Task<WorldMapResult<WorldMapChunk>> GetZoneChunkAsync(string zoneId, int cx, int cy, CancellationToken ct)
        {
            if (cx < 0 || cy < 0 || cx >= WorldMapMath.ZoneChunks || cy >= WorldMapMath.ZoneChunks) return Fail<WorldMapChunk>("INVALID_REQUEST");
            var cells = new List<WorldMapCell>(); var markers = new List<WorldMapMarker>();
            for (int j = 0; j < WorldMapMath.ChunkCells; j++)
                for (int i = 0; i < WorldMapMath.ChunkCells; i++)
                {
                    int gx = cx * WorldMapMath.ChunkCells + i, gy = cy * WorldMapMath.ChunkCells + j;
                    CellOccupancy occ = OccupancyAt(gx, gy);
                    cells.Add(new WorldMapCell { locationId = WorldMapMath.LocationId(gx, gy), gx = gx, gy = gy, sector = DemoWorldMapGateway.SectorOf(gx, gy), occupancy = occ, enclave = false, fogged = Fogged(gx, gy) });
                    if (occ == CellOccupancy.Own) markers.Add(new WorldMapMarker { markerId = "b" + gx + "_" + gy, kind = MarkerKind.BaseOwn, locationId = WorldMapMath.LocationId(gx, gy), gx = gx, gy = gy });
                }
            var tokens = new List<WorldMapCargoToken>();
            if (_base != null && cx == _baseGx / WorldMapMath.ChunkCells && cy == _baseGy / WorldMapMath.ChunkCells)
                foreach (WorldMapMarch m in _marches)
                    tokens.Add(new WorldMapCargoToken { kind = m.kind, tokenId = m.cargoId, fromGx = _baseGx, fromGy = _baseGy, toGx = m.toGx, toGy = m.toGy, startUtcMs = m.startUtcMs, endUtcMs = m.endUtcMs, mine = true });
            return Done(new WorldMapChunk { realmId = "local", zoneId = zoneId, chunkX = cx, chunkY = cy, mapVersion = 1, occupancyVersion = _version, serverUtcMs = ClockMs(), cells = cells.ToArray(), markers = markers.ToArray(), tokens = tokens.ToArray() });
        }

        public Task<WorldMapResult<WorldMapTile>> GetTileAsync(string id, CancellationToken ct)
        {
            if (!WorldMapMath.TryParse(id, out int gx, out int gy)) return Fail<WorldMapTile>("INVALID_REQUEST");
            CellOccupancy occ = OccupancyAt(gx, gy);
            string[] actions = occ == CellOccupancy.Own ? new[] { "Relocate" } : occ == CellOccupancy.Empty && !Fogged(gx, gy) ? new[] { "Scout", "March", "Relocate" } : new string[0];
            return Done(new WorldMapTile { locationId = id, gx = gx, gy = gy, sector = DemoWorldMapGateway.SectorOf(gx, gy), occupancy = occ, occupancyVersion = _version, serverUtcMs = ClockMs(), actions = actions });
        }

        public Task<WorldMapResult<WorldMapState>> GetStateAsync(CancellationToken ct) => Done(Snapshot());

        public Task<WorldMapResult<PlacementOffer>> GetPlacementOfferAsync(CancellationToken ct)
        {
            if (_base != null) return Fail<PlacementOffer>("NOT_ELIGIBLE");
            long now = ClockMs();
            if (_offerId == null || now >= _offerExpires) { _offerId = "offer-" + now; _offerExpires = now + OfferMinutes * 60000L; }      // an open offer is not rerolled
            var o = new PlacementOffer { offerId = _offerId, expiresUtcMs = _offerExpires, serverUtcMs = now, locationIds = new string[3], gx = (int[])OfferGx.Clone(), gy = (int[])OfferGy.Clone() };
            for (int i = 0; i < 3; i++) o.locationIds[i] = WorldMapMath.LocationId(o.gx[i], o.gy[i]);
            return Done(o);
        }

        public Task<WorldMapResult<WorldMapState>> PlaceBaseAsync(string offerId, string locationId, string requestId, long expectedStateVersion, CancellationToken ct)
            => Mutate(requestId, "place|" + offerId + "|" + locationId, expectedStateVersion, () =>
            {
                if (_base != null) return "NOT_ELIGIBLE";
                if (offerId != _offerId || ClockMs() >= _offerExpires) return "OFFER_EXPIRED";
                if (!WorldMapMath.TryParse(locationId, out int gx, out int gy) || !IsOffered(gx, gy)) return "INVALID_REQUEST";
                if (OccupiedByOthers.Contains(locationId)) return "OCCUPIED";
                _base = locationId; _baseGx = gx; _baseGy = gy;
                return null;
            });

        public Task<WorldMapResult<WorldMapState>> RelocateBaseAsync(string target, string requestId, long expectedStateVersion, CancellationToken ct)
            => Mutate(requestId, "relocate|" + target, expectedStateVersion, () =>
            {
                if (_base == null || !WorldMapMath.TryParse(target, out int gx, out int gy)) return "INVALID_REQUEST";
                if (OccupiedByOthers.Contains(target)) return "OCCUPIED";
                if (_marches.Count > 0 || ClockMs() < _cooldownUntil || Fogged(gx, gy)) return "NOT_ELIGIBLE";      // an active march, the cooldown or an unscouted cell blocks it
                _base = target; _baseGx = gx; _baseGy = gy; _cooldownUntil = ClockMs() + RelocationCooldownHours * 3600000L;
                return null;
            });

        public Task<WorldMapResult<WorldMapState>> ScoutAsync(string target, string requestId, long expectedStateVersion, CancellationToken ct)
            => Mutate(requestId, "scout|" + target, expectedStateVersion, () =>
            {
                if (_base == null || !WorldMapMath.TryParse(target, out int gx, out int gy)) return "NOT_ELIGIBLE";
                if (_scoutsToday >= ScoutsPerDay) return "DAILY_LIMIT";
                if (_action < ScoutCost) return "NOT_ENOUGH_ACTION";
                _action -= ScoutCost; _scoutsToday++; _revealed.Add(new[] { gx, gy, FogRadius });
                return null;
            });

        public Task<WorldMapResult<WorldMapState>> MarchAsync(string target, string requestId, long expectedStateVersion, CancellationToken ct)
            => Mutate(requestId, "march|" + target, expectedStateVersion, () =>
            {
                if (_base == null || !WorldMapMath.TryParse(target, out int gx, out int gy)) return "NOT_ELIGIBLE";
                if (_marches.Count >= Slots) return "NOT_ELIGIBLE";      // no free slot
                long now = ClockMs();
                _marches.Add(new WorldMapMarch { cargoId = "cargo-" + (++_cargoSeq), slot = _marches.Count + 1, state = "Accepted", startUtcMs = now, endUtcMs = now + MarchSeconds * 1000L, toGx = gx, toGy = gy, kind = "Spear" });
                return null;
            });

        public Task<WorldMapResult<WorldMapState>> RecallMarchAsync(string cargoId, string requestId, long expectedStateVersion, CancellationToken ct)
            => Mutate(requestId, "recall|" + cargoId, expectedStateVersion, () =>
            {
                WorldMapMarch m = _marches.Find(x => x.cargoId == cargoId);
                if (m == null || (m.state != "Accepted" && m.state != "Scouting")) return "NOT_ELIGIBLE";      // recall only before departure
                _marches.Remove(m);
                return null;
            });

        /// <summary>Test helper: moves a march to a later state, as the server's clock would.</summary>
        public void AdvanceMarchForTests(string cargoId, string state) { WorldMapMarch m = _marches.Find(x => x.cargoId == cargoId); if (m != null) { m.state = state; _version++; } }
    }

    /// <summary>The screens' single choice of gateway. A review build (MOD_DEMO_DATA) or the editor uses the canned review realm; otherwise the world_map flag decides between the real adapter and the in-memory server.</summary>
    public static class WorldMapServices
    {
        /// <summary>Tests only: replaces the choice.</summary>
        public static IWorldMapGateway GatewayOverride;

        /// <summary>Tests that exercise the older Cc10 map panel set this; the realm screen is the World Map everywhere else.</summary>
        public static bool LegacyMapForTests;
        // The closed-test sandbox uses the Cc10 UX74 renderer so its local frontier snapshot
        // supplies the region/node states and the existing requirements/rewards/EXPAND panel.
        // Live builds retain the gateway-backed realm screen.
        public static bool UseRealmScreen => !LegacyMapForTests && !ReleaseFlags.ClosedTestSandboxEnabled;

        private static IWorldMapGateway _demo, _live;
        private static bool _liveIsRealm;

        public static IWorldMapGateway Gateway()
        {
            if (GatewayOverride != null) return GatewayOverride;
#if MOD_DEMO_DATA || UNITY_EDITOR
            if (ReviewBuild.IsOn || ReleaseFlags.ClosedTestSandboxEnabled) return _demo ?? (_demo = new DemoWorldMapGateway());
#else
            if (ReleaseFlags.ClosedTestSandboxEnabled) return _demo ?? (_demo = new DemoWorldMapGateway());
#endif
            bool realm = ReleaseFlags.ModuleEnabled(ReleaseFlags.Module.WorldMap);
            if (_live == null || _liveIsRealm != realm)
            {
                _liveIsRealm = realm;
                _live = realm ? (IWorldMapGateway)new StickyIdWorldMapGateway(new RealmWorldMapGateway(new HttpWorldMapGateway(new UnityCloudCodeCc10FrontierGateway()))) : new StickyIdWorldMapGateway(new LocalWorldMapGateway());
            }
            return _live;
        }

        public static void ResetForTests() { _demo = null; _live = null; GatewayOverride = null; LegacyMapForTests = false; }
    }
}
