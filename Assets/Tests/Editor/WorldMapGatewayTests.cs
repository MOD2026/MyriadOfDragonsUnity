using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Realm;
using MyriadOfDragons.WorldMap;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-55 / MT-56: the World Map gateways (the in-memory server, the real adapter on its test transport, the sticky request ids, the choice of gateway). Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class WorldMapGatewayTests
    {
        private long _now;
        private LocalWorldMapGateway _g;
        private static readonly CancellationToken Ct = CancellationToken.None;

        private static T Run<T>(Task<T> t) => t.GetAwaiter().GetResult();

        [SetUp]
        public void SetUp()
        {
            RealmRequestIds.ClearForTests();
            WorldMapServices.ResetForTests();
            _now = 1_800_000_000_000L;
            _g = new LocalWorldMapGateway(() => _now);
        }

        [TearDown]
        public void TearDown()
        {
            RealmWorldMapGateway.TransportForTests = null;
            NetworkTimeout.OverrideMsForTests = 0;
            ReleaseFlags.SetOverrideForTests(null);
            ReleaseFlags.SetSnapshotForTests(null);
            WorldMapServices.ResetForTests();
        }

        private WorldMapState Place()
        {
            PlacementOffer o = Run(_g.GetPlacementOfferAsync(Ct)).value;
            WorldMapState s = Run(_g.GetStateAsync(Ct)).value;
            WorldMapResult<WorldMapState> r = Run(_g.PlaceBaseAsync(o.offerId, o.locationIds[0], "place-1", s.stateVersion, Ct));
            Assert.IsTrue(r.success, r.errorCode);
            return r.value;
        }

        [Test]
        public void TheOffer_IsExactlyThreeCells_NotRerolled_AndExpiresAfterTenMinutes()
        {
            PlacementOffer a = Run(_g.GetPlacementOfferAsync(Ct)).value;
            Assert.AreEqual(3, a.locationIds.Length);
            _now += 5 * 60000L;
            Assert.AreEqual(a.offerId, Run(_g.GetPlacementOfferAsync(Ct)).value.offerId, "no reroll while open");
            _now += 6 * 60000L;
            Assert.AreEqual("OFFER_EXPIRED", Run(_g.PlaceBaseAsync(a.offerId, a.locationIds[0], "late", 1, Ct)).errorCode);
        }

        [Test]
        public void PlacingABase_Works_AndAnotherPlayerCannotTakeThatCell()
        {
            WorldMapState s = Place();
            Assert.AreEqual(WorldMapMath.LocationId(46, 52), s.baseLocationId);
            Assert.AreEqual(46, s.baseGx);
            Assert.Greater(s.stateVersion, 1);
            var other = new LocalWorldMapGateway(() => _now);
            other.OccupiedByOthers.Add(WorldMapMath.LocationId(46, 52));
            PlacementOffer o = Run(other.GetPlacementOfferAsync(Ct)).value;
            Assert.AreEqual("OCCUPIED", Run(other.PlaceBaseAsync(o.offerId, o.locationIds[0], "x", 1, Ct)).errorCode);
        }

        [Test]
        public void AStaleStateVersion_IsRefused_AndNothingChanges()
        {
            PlacementOffer o = Run(_g.GetPlacementOfferAsync(Ct)).value;
            Assert.AreEqual("STALE_VERSION", Run(_g.PlaceBaseAsync(o.offerId, o.locationIds[0], "r1", 99, Ct)).errorCode);
            Assert.AreEqual(-1, Run(_g.GetStateAsync(Ct)).value.baseGx);
        }

        [Test]
        public void Scouting_CostsTwoAction_AndTwoADayIsTheLimit()
        {
            WorldMapState s = Place();
            WorldMapResult<WorldMapState> one = Run(_g.ScoutAsync(WorldMapMath.LocationId(60, 60), "s1", s.stateVersion, Ct));
            Assert.IsTrue(one.success);
            Assert.AreEqual(s.actionCurrent - 2, one.value.actionCurrent);
            WorldMapResult<WorldMapState> two = Run(_g.ScoutAsync(WorldMapMath.LocationId(61, 60), "s2", one.value.stateVersion, Ct));
            Assert.IsTrue(two.success);
            Assert.AreEqual("DAILY_LIMIT", Run(_g.ScoutAsync(WorldMapMath.LocationId(62, 60), "s3", two.value.stateVersion, Ct)).errorCode);
            _now += 86400000L;
            Assert.AreEqual(0, Run(_g.GetStateAsync(Ct)).value.scoutsToday, "a new UTC day");
        }

        [Test]
        public void FrontierAction_AccruesOnePerThirtyMinutes_NeverAboveTheCap()
        {
            WorldMapState s = Place();
            Assert.AreEqual(58, Run(_g.ScoutAsync(WorldMapMath.LocationId(60, 60), "s1", s.stateVersion, Ct)).value.actionCurrent);
            _now += 61 * 60000L;
            Assert.AreEqual(60, Run(_g.GetStateAsync(Ct)).value.actionCurrent);
            _now += 3 * 86400000L;
            Assert.AreEqual(LocalWorldMapGateway.ActionCap, Run(_g.GetStateAsync(Ct)).value.actionCurrent);
        }

        [Test]
        public void AMarch_UsesTheSlot_AndRecallWorksOnlyBeforeDeparture()
        {
            WorldMapState s = Place();
            WorldMapResult<WorldMapState> m = Run(_g.MarchAsync(WorldMapMath.LocationId(60, 60), "m1", s.stateVersion, Ct));
            Assert.IsTrue(m.success);
            string cargo = m.value.marches[0].cargoId;
            Assert.AreEqual(1, m.value.marches.Length);
            Assert.AreEqual("NOT_ELIGIBLE", Run(_g.MarchAsync(WorldMapMath.LocationId(61, 60), "m2", m.value.stateVersion, Ct)).errorCode, "one slot");
            _g.AdvanceMarchForTests(cargo, "Active");
            long v = Run(_g.GetStateAsync(Ct)).value.stateVersion;
            Assert.AreEqual("NOT_ELIGIBLE", Run(_g.RecallMarchAsync(cargo, "r1", v, Ct)).errorCode, "recall only in Accepted or Scouting");
            _g.AdvanceMarchForTests(cargo, "Accepted");
            v = Run(_g.GetStateAsync(Ct)).value.stateVersion;
            WorldMapResult<WorldMapState> rec = Run(_g.RecallMarchAsync(cargo, "r2", v, Ct));
            Assert.IsTrue(rec.success);
            Assert.AreEqual(0, rec.value.marches.Length);
        }

        [Test]
        public void ADeliveredMarch_IsShownAsDelivered_SoTheScreenCanClaimIt()
        {
            WorldMapState s = Place();
            string cargo = Run(_g.MarchAsync(WorldMapMath.LocationId(60, 60), "m1", s.stateVersion, Ct)).value.marches[0].cargoId;
            _g.AdvanceMarchForTests(cargo, "Delivered");
            Assert.AreEqual("Delivered", Run(_g.GetStateAsync(Ct)).value.marches[0].state);
        }

        [Test]
        public void AnIdenticalRetry_ReplaysTheReceipt_AndAChangedPayloadIsAConflict()
        {
            PlacementOffer o = Run(_g.GetPlacementOfferAsync(Ct)).value;
            WorldMapResult<WorldMapState> a = Run(_g.PlaceBaseAsync(o.offerId, o.locationIds[0], "same", 1, Ct));
            WorldMapResult<WorldMapState> b = Run(_g.PlaceBaseAsync(o.offerId, o.locationIds[0], "same", 1, Ct));
            Assert.IsTrue(b.success);
            Assert.AreEqual(a.value.stateVersion, b.value.stateVersion, "the same receipt, not a second placement");
            Assert.AreEqual("CONFLICT", Run(_g.PlaceBaseAsync(o.offerId, o.locationIds[1], "same", 1, Ct)).errorCode);
        }

        [Test]
        public void Relocation_NeedsNoMarch_AFoggedCellIsRefused_AndTheCooldownStarts()
        {
            WorldMapState s = Place();
            WorldMapResult<WorldMapState> far = Run(_g.RelocateBaseAsync(WorldMapMath.LocationId(95, 95), "rl1", s.stateVersion, Ct));
            Assert.AreEqual("NOT_ELIGIBLE", far.errorCode, "not scouted");
            WorldMapResult<WorldMapState> near = Run(_g.RelocateBaseAsync(WorldMapMath.LocationId(50, 50), "rl2", s.stateVersion, Ct));
            Assert.IsTrue(near.success);
            Assert.AreEqual(50, near.value.baseGx);
            Assert.Greater(near.value.relocationCooldownUntilUtcMs, _now);
            Assert.AreEqual("NOT_ELIGIBLE", Run(_g.RelocateBaseAsync(WorldMapMath.LocationId(51, 50), "rl3", near.value.stateVersion, Ct)).errorCode, "cooldown");
        }

        [Test]
        public void TheChunk_ShowsTheOwnBaseAndFog_AndTheTileOffersActions()
        {
            Place();
            WorldMapChunk c = Run(_g.GetZoneChunkAsync("z0", 2, 2, Ct)).value;
            Assert.AreEqual(WorldMapMath.ChunkCells * WorldMapMath.ChunkCells, c.cells.Length);
            Assert.IsTrue(Array.Exists(c.markers, m => m.kind == MarkerKind.BaseOwn));
            WorldMapTile own = Run(_g.GetTileAsync(WorldMapMath.LocationId(46, 52), Ct)).value;
            CollectionAssert.Contains(own.actions, "Relocate");
            WorldMapTile open = Run(_g.GetTileAsync(WorldMapMath.LocationId(48, 52), Ct)).value;
            CollectionAssert.Contains(open.actions, "Scout");
            CollectionAssert.Contains(open.actions, "March");
        }

        // ---------- the real adapter ----------

        private static ReleaseFlags.Snapshot FlagsOn(bool worldMap)
        {
            ReleaseFlags.Snapshot s = ReleaseFlags.Defaults(true);
            s.world_map = worldMap;
            return s;
        }

        [Test]
        public void TheRealAdapter_IsGatedByTheFlag_AndNeverAnsweringIsAnErrorWithinTheLimit()
        {
            ReleaseFlags.SetSnapshotForTests(FlagsOn(false));
            var real = new RealmWorldMapGateway(new LocalWorldMapGateway(() => _now));
            Assert.AreEqual("NETWORK_DISABLED", Run(real.GetOverviewAsync(Ct)).errorCode, "flag off: no call");
            ReleaseFlags.SetSnapshotForTests(FlagsOn(true));
            NetworkTimeout.OverrideMsForTests = 150;
            RealmWorldMapGateway.TransportForTests = (fn, req) => new TaskCompletionSource<WorldMapWire>().Task;      // never answers
            var sw = System.Diagnostics.Stopwatch.StartNew();
            WorldMapResult<PlacementOffer> r = Run(real.GetPlacementOfferAsync(Ct));
            sw.Stop();
            Assert.IsFalse(r.success);
            Assert.AreEqual(WorldMapCode.Offline, WorldMapCodes.Parse(r.errorCode));
            Assert.Less(sw.ElapsedMilliseconds, 3000);
        }

        [Test]
        public void TheRealAdapter_SendsTheContractNames_AndMapsTheWireReplies()
        {
            ReleaseFlags.SetSnapshotForTests(FlagsOn(true));
            var seen = new List<string>();
            RealmWorldMapGateway.TransportForTests = (fn, req) =>
            {
                seen.Add(fn);
                if (fn == RealmWorldMapGateway.FnOffer)
                    return Task.FromResult(new WorldMapWire { offerId = "o1", expiresUtcMs = 9, serverUtcMs = 1, candidates = new[] { new WorldMapWire.Cand { locationId = "L1_2", x = 1, y = 2 }, new WorldMapWire.Cand { locationId = "L3_4", x = 3, y = 4 }, new WorldMapWire.Cand { locationId = "L5_6", x = 5, y = 6 } } });
                return Task.FromResult(new WorldMapWire { stateVersion = 7, serverUtcMs = 5, frontierAction = new WorldMapWire.Action { current = 40, cap = 60 }, marches = new[] { new WorldMapWire.March { cargoId = "c1", state = "Accepted", locationId = "L9_8", endUtcMs = 99 } } });
            };
            var real = new RealmWorldMapGateway(new LocalWorldMapGateway(() => _now));
            PlacementOffer offer = Run(real.GetPlacementOfferAsync(Ct)).value;
            Assert.AreEqual("o1", offer.offerId);
            Assert.AreEqual(new[] { 1, 3, 5 }, offer.gx);
            Assert.AreEqual(new[] { 2, 4, 6 }, offer.gy);
            WorldMapState s = Run(real.GetStateAsync(Ct)).value;
            Assert.AreEqual(7, s.stateVersion);
            Assert.AreEqual(40, s.actionCurrent);
            Assert.AreEqual(9, s.marches[0].toGx, "the target comes from the opaque id the server sent");
            Assert.AreEqual(8, s.marches[0].toGy);
            WorldMapResult<WorldMapState> sc = Run(real.ScoutAsync("L1_2", "r", 7, Ct));
            Assert.IsTrue(sc.success);
            CollectionAssert.Contains(seen, RealmWorldMapGateway.FnState);
            CollectionAssert.Contains(seen, RealmWorldMapGateway.FnScout);
            Assert.AreEqual("CC10Frontier", RealmWorldMapGateway.Module);
        }

        [Test]
        public void ARealAdapterErrorCode_IsATypedFailure_NothingCommittedOrFaked()
        {
            ReleaseFlags.SetSnapshotForTests(FlagsOn(true));
            var real = new RealmWorldMapGateway(new LocalWorldMapGateway(() => _now));
            RealmWorldMapGateway.TransportForTests = (fn, req) => Task.FromResult(new WorldMapWire { errorCode = "NOT_ENOUGH_ACTION" });
            Assert.AreEqual(WorldMapCode.NotEnoughAction, WorldMapCodes.Parse(Run(real.ScoutAsync("L1_2", "r", 1, Ct)).errorCode));
            RealmWorldMapGateway.TransportForTests = (fn, req) => Task.FromResult(new WorldMapWire { errorCode = "AUTHORITY_UNAVAILABLE" });
            WorldMapResult<WorldMapOverview> o = Run(real.GetOverviewAsync(Ct));
            Assert.IsFalse(o.success);
            Assert.AreEqual(WorldMapCode.Unavailable, WorldMapCodes.Parse(o.errorCode));
        }

        // ---------- sticky request ids ----------

        private sealed class Spy : IWorldMapGateway
        {
            public readonly List<string> Ids = new List<string>();
            public bool Down;
            private static Task<WorldMapResult<T>> R<T>(bool down, T v) => Task.FromResult(down ? WorldMapResult<T>.Fail("CONNECTION_LOST") : WorldMapResult<T>.Ok(v));
            public Task<WorldMapResult<WorldMapOverview>> GetOverviewAsync(CancellationToken ct) => R(Down, new WorldMapOverview());
            public Task<WorldMapResult<WorldMapChunk>> GetZoneChunkAsync(string z, int x, int y, CancellationToken ct) => R(Down, new WorldMapChunk());
            public Task<WorldMapResult<WorldMapTile>> GetTileAsync(string l, CancellationToken ct) => R(Down, new WorldMapTile());
            public Task<WorldMapResult<WorldMapState>> GetStateAsync(CancellationToken ct) => R(Down, new WorldMapState());
            public Task<WorldMapResult<PlacementOffer>> GetPlacementOfferAsync(CancellationToken ct) => R(Down, new PlacementOffer());
            public Task<WorldMapResult<WorldMapState>> PlaceBaseAsync(string o, string l, string r, long v, CancellationToken ct) { Ids.Add(r); return R(Down, new WorldMapState()); }
            public Task<WorldMapResult<WorldMapState>> RelocateBaseAsync(string t, string r, long v, CancellationToken ct) { Ids.Add(r); return R(Down, new WorldMapState()); }
            public Task<WorldMapResult<WorldMapState>> RecallMarchAsync(string c, string r, long v, CancellationToken ct) { Ids.Add(r); return R(Down, new WorldMapState()); }
            public Task<WorldMapResult<WorldMapState>> ScoutAsync(string l, string r, long v, CancellationToken ct) { Ids.Add(r); return R(Down, new WorldMapState()); }
            public Task<WorldMapResult<WorldMapState>> MarchAsync(string l, string r, long v, CancellationToken ct) { Ids.Add(r); return R(Down, new WorldMapState()); }
        }

        [Test]
        public void AnOfflineRetry_KeepsTheRequestId_AndADefinitiveAnswerReleasesIt()
        {
            var spy = new Spy { Down = true };
            var sticky = new StickyIdWorldMapGateway(spy);
            Run(sticky.ScoutAsync("L1_1", Guid.NewGuid().ToString("N"), 1, Ct));
            Run(sticky.ScoutAsync("L1_1", Guid.NewGuid().ToString("N"), 1, Ct));
            Assert.AreEqual(spy.Ids[0], spy.Ids[1], "the screen asks with a new id each time; the retry still carries the first one");
            spy.Down = false;
            Run(sticky.ScoutAsync("L1_1", Guid.NewGuid().ToString("N"), 1, Ct));
            Assert.AreEqual(spy.Ids[0], spy.Ids[2], "the answer that finally came used the same id");
            Run(sticky.ScoutAsync("L1_1", Guid.NewGuid().ToString("N"), 2, Ct));
            Assert.AreNotEqual(spy.Ids[2], spy.Ids[3], "a new intent after a definitive answer");
            Run(sticky.ScoutAsync("L2_2", Guid.NewGuid().ToString("N"), 2, Ct));
            Assert.AreNotEqual(spy.Ids[3], spy.Ids[4], "another target is another intent");
        }

        // ---------- the choice of gateway ----------

        [Test]
        public void WithTheFlagOff_TheScreensGetTheInMemoryServer_AFreshRealmWithNoBase()
        {
            ReleaseFlags.SetSnapshotForTests(FlagsOn(false));
            IWorldMapGateway g = WorldMapServices.Gateway();
            Assert.IsNotNull(g);
            Assert.AreEqual(-1, Run(g.GetStateAsync(Ct)).value.baseGx);
            Assert.AreEqual(3, Run(g.GetPlacementOfferAsync(Ct)).value.locationIds.Length);
            Assert.AreSame(g, WorldMapServices.Gateway(), "one realm for the session");
        }

        [Test]
        public void WithTheFlagOn_TheScreensGetTheRealAdapter_AndWithoutAServerItFailsClosed()
        {
            ReleaseFlags.SetSnapshotForTests(FlagsOn(true));
            RealmWorldMapGateway.TransportForTests = (fn, req) => Task.FromResult<WorldMapWire>(null);      // no server
            IWorldMapGateway g = WorldMapServices.Gateway();
            WorldMapResult<WorldMapState> r = Run(g.GetStateAsync(Ct));
            Assert.IsFalse(r.success, "no server and the Cc10 module is not deployed: nothing is invented");
            ReleaseFlags.SetSnapshotForTests(FlagsOn(false));
            Assert.IsTrue(Run(WorldMapServices.Gateway().GetStateAsync(Ct)).success, "switching the flag off changes the gateway");
        }

        [Test]
        public void TheOverride_WinsForTests_AndEveryMessageIsNeutral()
        {
            var spy = new Spy();
            WorldMapServices.GatewayOverride = spy;
            Assert.AreSame(spy, WorldMapServices.Gateway());
            Assert.IsNull(WorldMapCodes.Message(WorldMapCode.Ok));
            foreach (WorldMapCode c in Enum.GetValues(typeof(WorldMapCode)))
                if (c != WorldMapCode.Ok) Assert.IsTrue(MyriadOfDragons.UI.OfflineRetryState.IsClean(WorldMapCodes.Message(c)), c.ToString());
            Assert.IsTrue(WorldMapServices.UseRealmScreen);
        }
    }
}
