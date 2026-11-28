using System;
using System.Collections.Generic;
using System.Linq;

namespace MyriadOfDragons.Frontier
{
    /// <summary>
    /// MS-owned, read-only projection of everything the World Map contract currently carries, for
    /// FR/GUI to consume without reaching into the client's mutable state. Pure data: nothing here
    /// is computed, defaulted or interpreted - every field is the server's own value copied
    /// verbatim, or null/false when the server did not supply it. In particular:
    ///  - opaque ids (node/location/marker/district) are never parsed or reformatted;
    ///  - serverNow is the client's server-clock projection, not the device clock;
    ///  - mapVersion/occupancyVersion are the server's CAS tokens, shown not generated;
    ///  - cooldown and eligibility are the server's cooldownUntilUtc/eligibilityState (no client
    ///    24h rule, no eligibility derived from coordinates or occupancy);
    ///  - epoch/reset identity: the contract has NO such field today, so <see cref="EpochAvailable"/>
    ///    is false and <see cref="EpochId"/> stays null - it is not guessed from mapVersion.
    /// Place/Relocate behavior, request ids and CAS handling stay in Cc10FrontierClient unchanged.
    /// </summary>
    public sealed class Cc10WorldMapSnapshotView
    {
        public sealed class Cell
        {
            public string NodeId;
            public string RegionId;
            public bool ValidPlacement;
            public bool OccupiedByYou;
            public int X, Y;
            public int? AnchorX, AnchorY;
        }

        public sealed class Marker
        {
            public string Id, DisplayName, Type, Status, RegionId, MarkerId, MarkerType, LocationId, LabelKey, SortKey;
            public int? Priority;
            public string[] Actions;
        }

        public sealed class Contest
        {
            public string DistrictId, Status;
            public bool CallerGuildEligible;
            /// <summary>Opaque "GC01".."GC12" presentation tokens, verbatim; null when the server sent none.</summary>
            public string EnrolledGuildColorToken, OwnerGuildColorToken;
        }

        // ---- freshness / availability (verbatim client read states)
        public Cc10Connection Connection;
        public Cc10ReadRefresh BaseSnapshotRefresh;
        public Cc10ReadRefresh RegionRefresh;
        /// <summary>True when no accepted base snapshot is held (never read, offline or malformed):
        /// everything below is then absent or last-known, and FR must say so.</summary>
        public bool IsStale;
        public bool WorldMapDisabled;

        // ---- server clock + versions
        public bool HasServerClock;
        public long ServerNowUtcMs;
        public string MapVersion;
        public int? OccupancyVersion;
        public bool EpochAvailable;
        public string EpochId;

        // ---- player base / occupancy / eligibility
        public string BaseStatus;
        public string BaseLocationId;           // BaseSnapshot.playerBaseLocationId, server field only
        public string BasePlacementNodeId;      // BasePlacement.baseNodeId, server field only
        public string PendingNodeId;
        public string PrivateOccupancyLocationId;
        public bool? PrivateOccupied;
        public bool? PrivateOccupiedBySelf;
        public long? CooldownUntilUtcMs;
        public long CooldownRemainingMs;        // from the server clock; 0 when none reported
        public string EligibilityState;

        // ---- map content
        public string[] PlacementCellIds = Array.Empty<string>();
        public Cell[] RegionCells = Array.Empty<Cell>();
        public Marker[] Markers = Array.Empty<Marker>();
        public Contest[] CentralContest = Array.Empty<Contest>();

        public static Cc10WorldMapSnapshotView From(Cc10FrontierClient client)
        {
            var v = new Cc10WorldMapSnapshotView();
            if (client == null) { v.IsStale = true; return v; }

            v.Connection = client.Connection;
            v.BaseSnapshotRefresh = client.LastBaseSnapshotRefresh;
            v.RegionRefresh = client.LastWorldMapRegionRefresh;
            v.IsStale = client.LastBaseSnapshotRefresh != Cc10ReadRefresh.Accepted;
            v.WorldMapDisabled = client.IsSystemDisabled(Cc10SystemId.WorldMap);
            v.HasServerClock = client.Clock != null && client.Clock.HasSample;
            v.ServerNowUtcMs = v.HasServerClock ? client.Clock.DisplayNowUtcMs : 0L;
            v.EpochAvailable = false;
            v.EpochId = null;

            Cc10WorldMapBaseSnapshotResult b = client.BaseSnapshot;
            Cc10WorldMapRegionSnapshotResult r = client.WorldMapRegion;
            // Versions come from the base snapshot - the one the Place/Relocate CAS is built from.
            if (b != null) { v.MapVersion = b.mapVersion; v.OccupancyVersion = b.occupancyVersion; }
            else if (r != null) { v.MapVersion = r.mapVersion; v.OccupancyVersion = r.occupancyVersion; }

            if (client.BasePlacement != null)
            {
                v.BaseStatus = client.BasePlacement.status;
                v.BasePlacementNodeId = client.BasePlacement.baseNodeId;
                v.PendingNodeId = client.BasePlacement.pendingNodeId;
            }
            if (b != null)
            {
                v.BaseLocationId = b.playerBaseLocationId;
                v.EligibilityState = b.eligibilityState;
                v.CooldownUntilUtcMs = b.cooldownUntilUtc;
                if (b.playerPrivateOccupancy != null)
                {
                    v.PrivateOccupancyLocationId = b.playerPrivateOccupancy.locationId;
                    v.PrivateOccupied = b.playerPrivateOccupancy.occupied;
                    v.PrivateOccupiedBySelf = b.playerPrivateOccupancy.occupiedBySelf;
                }
                v.Markers = Copy(b.markers);
            }
            if (v.CooldownUntilUtcMs.HasValue && v.HasServerClock)
                v.CooldownRemainingMs = client.Clock.RemainingMs(v.CooldownUntilUtcMs.Value);

            v.PlacementCellIds = client.BaseCells != null ? (string[])client.BaseCells.Clone() : Array.Empty<string>();

            if (r != null)
            {
                if (r.cells != null)
                    v.RegionCells = r.cells.Where(c => c != null).Select(c => new Cell
                    {
                        NodeId = c.nodeId, RegionId = c.regionId, ValidPlacement = c.validPlacement,
                        OccupiedByYou = c.occupiedByYou, X = c.x, Y = c.y, AnchorX = c.anchorX, AnchorY = c.anchorY,
                    }).ToArray();
                // Region data fills fields the base snapshot did not supply, never overrides them.
                if (v.Markers.Length == 0) v.Markers = Copy(r.markers);
                if (v.EligibilityState == null) v.EligibilityState = r.eligibilityState;
                if (!v.CooldownUntilUtcMs.HasValue && r.cooldownUntilUtc.HasValue)
                {
                    v.CooldownUntilUtcMs = r.cooldownUntilUtc;
                    if (v.HasServerClock) v.CooldownRemainingMs = client.Clock.RemainingMs(r.cooldownUntilUtc.Value);
                }
                if (v.BaseLocationId == null) v.BaseLocationId = r.playerBaseLocationId;
                if (v.PrivateOccupancyLocationId == null && r.playerPrivateOccupancy != null)
                {
                    v.PrivateOccupancyLocationId = r.playerPrivateOccupancy.locationId;
                    v.PrivateOccupied = r.playerPrivateOccupancy.occupied;
                    v.PrivateOccupiedBySelf = r.playerPrivateOccupancy.occupiedBySelf;
                }
            }

            Cc10ContestDistrictDto[] districts = client.Snapshot != null ? client.Snapshot.contestDistricts : null;
            if (districts != null)
                v.CentralContest = districts.Where(d => d != null).Select(d => new Contest
                {
                    DistrictId = d.districtId, Status = d.status,
                    CallerGuildEligible = d.callerGuildEligible,
                    EnrolledGuildColorToken = d.enrolledGuildColorToken, OwnerGuildColorToken = d.ownerGuildColorToken,
                }).ToArray();
            return v;
        }

        private static Marker[] Copy(Cc10WorldMapMarkerDto[] src) =>
            src == null ? Array.Empty<Marker>() : src.Where(m => m != null).Select(m => new Marker
            {
                Id = m.id, DisplayName = m.displayName, Type = m.type, Status = m.status, RegionId = m.regionId,
                Priority = m.priority, Actions = m.actions == null ? Array.Empty<string>() : (string[])m.actions.Clone(),
                MarkerId = m.markerId, MarkerType = m.markerType, LocationId = m.locationId, LabelKey = m.labelKey, SortKey = m.sortKey,
            }).ToArray();
    }
}
