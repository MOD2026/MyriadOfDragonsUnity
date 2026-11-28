using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>The World Map snapshot adapter exposes server values verbatim for FR/GUI: nothing
    /// derived, nothing defaulted, no epoch invented, no client cooldown rule.</summary>
    public class Cc10WorldMapSnapshotViewTests
    {
        private sealed class Gateway : ICc10FrontierGateway
        {
            public Func<string, object> Handler;
            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct)
                where T : Cc10ResultBase
            {
                object r = Handler(endpoint);
                if (r is Exception ex) throw ex;
                return Task.FromResult((T)r);
            }
        }

        private static Cc10FrontierSnapshot State() => new Cc10FrontierSnapshot
        {
            success = true, serverUtcMs = 1_000_000, stateVersion = 1, authorityGeneration = 1, gold = new Cc10GoldLedgerDto { cap = 900 },
            contestDistricts = new[]
            {
                new Cc10ContestDistrictDto { districtId = "d-opaque-1", status = Cc10ContestStatus.NotEnrolled },
                new Cc10ContestDistrictDto
                {
                    districtId = "d-opaque-2", status = Cc10ContestStatus.Owned, ownerGuildColorToken = "GC05", callerGuildEligible = true,
                },
            },
        };

        private static Cc10WorldMapBaseSnapshotResult Base() => new Cc10WorldMapBaseSnapshotResult
        {
            success = true, serverUtcMs = 1_000_000,
            basePlacement = new Cc10WorldMapBasePlacementDto { status = Cc10WorldMapBaseStatus.Placed, baseNodeId = "node_a" },
            cells = new[] { "node_b", "node_c" }, mapVersion = "mv-9", occupancyVersion = 12,
            cooldownUntilUtc = 1_000_000 + 3_600_000L, eligibilityState = "CooldownActive", playerBaseLocationId = "loc_a",
            playerPrivateOccupancy = new Cc10WorldMapPrivateOccupancyDto { locationId = "loc_a", occupied = true, occupiedBySelf = true },
            markers = new[] { new Cc10WorldMapMarkerDto { id = "m1", type = "npc", status = "active", displayName = "Scout", priority = 2, actions = new[] { "inspect" } } },
        };

        private static async Task<Cc10FrontierClient> Client(Func<string, object> handler)
        {
            var c = new Cc10FrontierClient(new Gateway { Handler = handler });
            await c.RefreshAsync();
            return c;
        }

        [Test]
        public async Task From_ExposesServerValuesVerbatim()
        {
            Cc10FrontierClient c = await Client(e => e == Cc10Endpoints.GetWorldMapBaseSnapshot ? (object)Base() : State());
            await c.RefreshWorldMapBaseSnapshotAsync();

            Cc10WorldMapSnapshotView v = Cc10WorldMapSnapshotView.From(c);

            Assert.IsFalse(v.IsStale);
            Assert.AreEqual("mv-9", v.MapVersion);
            Assert.AreEqual(12, v.OccupancyVersion);
            Assert.AreEqual("loc_a", v.BaseLocationId);
            Assert.AreEqual("node_a", v.BasePlacementNodeId);
            Assert.AreEqual(Cc10WorldMapBaseStatus.Placed, v.BaseStatus);
            Assert.AreEqual("CooldownActive", v.EligibilityState);
            Assert.AreEqual(1_000_000 + 3_600_000L, v.CooldownUntilUtcMs);
            Assert.Greater(v.CooldownRemainingMs, 0L, "Remaining comes from the server clock projection.");
            Assert.AreEqual("loc_a", v.PrivateOccupancyLocationId);
            Assert.AreEqual(true, v.PrivateOccupied);
            Assert.AreEqual(true, v.PrivateOccupiedBySelf);
            CollectionAssert.AreEqual(new[] { "node_b", "node_c" }, v.PlacementCellIds, "Opaque cell ids, order preserved.");
            Assert.AreEqual(1, v.Markers.Length);
            Assert.AreEqual("m1", v.Markers[0].Id);
            Assert.AreEqual("Scout", v.Markers[0].DisplayName);
            Assert.AreEqual(2, v.Markers[0].Priority);
            CollectionAssert.AreEqual(new[] { "inspect" }, v.Markers[0].Actions);
        }

        [Test]
        public async Task From_CentralContest_IsTheServersDistrictsUnchanged()
        {
            Cc10FrontierClient c = await Client(e => e == Cc10Endpoints.GetWorldMapBaseSnapshot ? (object)Base() : State());
            Cc10WorldMapSnapshotView v = Cc10WorldMapSnapshotView.From(c);

            Assert.AreEqual(2, v.CentralContest.Length);
            Assert.AreEqual("d-opaque-1", v.CentralContest[0].DistrictId);
            Assert.AreEqual(Cc10ContestStatus.NotEnrolled, v.CentralContest[0].Status);
            Assert.AreEqual("GC05", v.CentralContest[1].OwnerGuildColorToken, "Opaque token verbatim.");
            Assert.IsNull(v.CentralContest[0].OwnerGuildColorToken, "Absent stays absent - no default colour.");
            Assert.IsTrue(v.CentralContest[1].CallerGuildEligible);
        }

        [Test]
        public async Task From_EpochIsAbsent_NotInventedFromMapVersion()
        {
            Cc10FrontierClient c = await Client(e => e == Cc10Endpoints.GetWorldMapBaseSnapshot ? (object)Base() : State());
            await c.RefreshWorldMapBaseSnapshotAsync();
            Cc10WorldMapSnapshotView v = Cc10WorldMapSnapshotView.From(c);

            Assert.IsFalse(v.EpochAvailable, "The contract carries no epoch/reset identity today.");
            Assert.IsNull(v.EpochId);
            Assert.AreEqual("mv-9", v.MapVersion, "mapVersion is shown as the CAS token it is, not reused as an epoch.");
        }

        [Test]
        public async Task From_NoCooldownReported_ShowsNone_NoClientRule()
        {
            Cc10WorldMapBaseSnapshotResult b = Base();
            b.cooldownUntilUtc = null;
            b.eligibilityState = null;
            Cc10FrontierClient c = await Client(e => e == Cc10Endpoints.GetWorldMapBaseSnapshot ? (object)b : State());
            await c.RefreshWorldMapBaseSnapshotAsync();
            Cc10WorldMapSnapshotView v = Cc10WorldMapSnapshotView.From(c);

            Assert.IsFalse(v.CooldownUntilUtcMs.HasValue);
            Assert.AreEqual(0L, v.CooldownRemainingMs, "No 24h-since-last-change guess.");
            Assert.IsNull(v.EligibilityState);
        }

        [Test]
        public async Task From_RegionFillsGapsButNeverOverridesTheBaseSnapshot()
        {
            Cc10FrontierClient c = await Client(e =>
            {
                if (e == Cc10Endpoints.GetWorldMapBaseSnapshot) return Base();
                if (e == Cc10Endpoints.GetWorldMapRegion) return new Cc10WorldMapRegionSnapshotResult
                {
                    success = true, serverUtcMs = 1_000_001, mapVersion = "mv-OTHER", occupancyVersion = 99,
                    eligibilityState = "FROM_REGION", playerBaseLocationId = "loc_region",
                    cells = new[] { new Cc10WorldMapCellDto { nodeId = "node_z", regionId = "r1", x = 3, y = 4, validPlacement = true, anchorX = null } },
                };
                return State();
            });
            await c.RefreshWorldMapBaseSnapshotAsync();
            await c.RefreshWorldMapRegionAsync(0, 0, 5, 5);
            Cc10WorldMapSnapshotView v = Cc10WorldMapSnapshotView.From(c);

            Assert.AreEqual("mv-9", v.MapVersion, "The base snapshot's CAS token wins.");
            Assert.AreEqual("CooldownActive", v.EligibilityState, "Not overridden by the region value.");
            Assert.AreEqual("loc_a", v.BaseLocationId);
            Assert.AreEqual(1, v.RegionCells.Length);
            Assert.AreEqual("node_z", v.RegionCells[0].NodeId);
            Assert.IsTrue(v.RegionCells[0].ValidPlacement);
            Assert.IsFalse(v.RegionCells[0].AnchorX.HasValue, "A missing anchor is never defaulted to 0.");
        }

        [Test]
        public async Task From_WhenNoBaseSnapshotAccepted_IsMarkedStaleAndEmpty()
        {
            Cc10FrontierClient c = await Client(e => e == Cc10Endpoints.GetWorldMapBaseSnapshot ? (object)new Cc10WorldMapBaseSnapshotResult { success = false } : State());
            await c.RefreshWorldMapBaseSnapshotAsync();
            Cc10WorldMapSnapshotView v = Cc10WorldMapSnapshotView.From(c);

            Assert.IsTrue(v.IsStale);
            Assert.IsNull(v.MapVersion);
            Assert.IsNull(v.OccupancyVersion);
            Assert.AreEqual(0, v.PlacementCellIds.Length);
            Assert.AreEqual(0, v.Markers.Length);
        }

        [Test]
        public void From_NullClient_IsStale()
        {
            Assert.IsTrue(Cc10WorldMapSnapshotView.From(null).IsStale);
        }
    }
}
