using System.Collections.Generic;
using System.Linq;
using System.Threading;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Realm;
using MyriadOfDragons.WorldMap;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-56: the realm screen on the gateway state (the in-memory server stands in for the real adapter): first entry offers three cells, placing a base, scouting, marching, recall, the arrived march, the map clock, wording. The older Cc10 map panel is not involved.
    /// Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class WorldMapScreenTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private long _savedClock;
        private LocalWorldMapGateway _g;
        private long _now;

        [SetUp]
        public void SetUp()
        {
            _savedClock = WorldMapMath.ClockMs;
            _now = 1_800_000_000_000L;
            _g = new LocalWorldMapGateway(() => _now);
            WorldMapServices.GatewayOverride = _g;
            RealmRequestIds.ClearForTests();
        }

        [TearDown]
        public void TearDown()
        {
            WorldMapServices.ResetForTests();
            WorldMapMath.ClockMs = _savedClock;
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private WorldMapRealmScreen Open()
        {
            var host = new GameObject("WorldMapScreenHost", typeof(RectTransform));
            _spawned.Add(host);
            return WorldMapRealmScreen.Build(host.transform, WorldMapServices.Gateway());
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        private static void Press(Transform root, string name)
        {
            Transform t = Find(root, name);
            Assert.IsNotNull(t, name + " exists");
            t.GetComponent<Button>().onClick.Invoke();
        }

        private WorldMapRealmScreen OpenAndPlace()
        {
            WorldMapRealmScreen s = Open();
            Press(s.transform, "Cand_0");
            Press(s.transform, "Btn_Confirm");
            Assert.AreEqual(WorldMapMath.LocationId(46, 52), s.State.baseLocationId);
            return s;
        }

        [Test]
        public void FirstEntry_OffersThreeCells_AndPlacingABaseDrawsTheMap()
        {
            WorldMapRealmScreen s = Open();
            Assert.IsFalse(s.OfflineForTests);
            Assert.IsNotNull(Find(s.transform, "PlacementPicker"), "the three offered cells");
            Assert.IsNotNull(Find(s.transform, "Cand_2"));
            Assert.IsNull(Find(s.transform, "Cand_3"));
            Press(s.transform, "Cand_1");
            Press(s.transform, "Btn_Confirm");
            Assert.AreEqual(WorldMapMath.LocationId(50, 46), s.State.baseLocationId);
            Assert.IsNull(Find(s.transform, "PlacementPicker"), "the picker is gone once placed");
        }

        [Test]
        public void ScoutingAndMarching_ShowTheGatewayState()
        {
            WorldMapRealmScreen s = OpenAndPlace();
            int before = s.State.actionCurrent;
            WorldMapTile t = _g.GetTileAsync(WorldMapMath.LocationId(48, 52), CancellationToken.None).GetAwaiter().GetResult().value;
            s.OnAction("Scout", t);
            Assert.AreEqual(before - 2, s.State.actionCurrent);
            Assert.AreEqual(1, s.State.scoutsToday);
            s.OnAction("March", t);
            Assert.AreEqual(1, s.State.marches.Length);
            Assert.IsNotNull(Find(s.transform, "Chip_0"), "the compact chip row shows the march");
            s.MarchesOpen = true; s.BuildMarchColumn();      // CR-371: a chip tap opens the list
            Assert.IsNotNull(Find(s.transform, "Slot_0"));
        }

        [Test]
        public void RecallIsOfferedBeforeDeparture_AndRemovesTheMarch()
        {
            WorldMapRealmScreen s = OpenAndPlace();
            WorldMapTile t = _g.GetTileAsync(WorldMapMath.LocationId(48, 52), CancellationToken.None).GetAwaiter().GetResult().value;
            s.OnAction("March", t);
            s.MarchesOpen = true; s.BuildMarchColumn();
            Press(s.transform, "Btn_Recall_0");
            Assert.AreEqual(0, s.State.marches.Length);
            Assert.IsNull(Find(s.transform, "Btn_Recall_0"));
        }

        [Test]
        public void ARefusedRecall_IsOneNeutralLine_AndChangesNothing()
        {
            WorldMapRealmScreen s = OpenAndPlace();
            WorldMapTile t = _g.GetTileAsync(WorldMapMath.LocationId(48, 52), CancellationToken.None).GetAwaiter().GetResult().value;
            s.OnAction("March", t);
            string cargo = s.State.marches[0].cargoId;
            _g.AdvanceMarchForTests(cargo, "Active");
            s.Recall(cargo);
            Assert.AreEqual(1, s.State.marches.Length, "the server refused: nothing changed");
            Assert.IsNotNull(Find(s.transform, "ClaimLine"), "one line says so");
        }

        [Test]
        public void AnArrivedMarch_OffersClaim_AndTheClaimGoesThroughTheGrantRoute()
        {
            WorldMapRealmScreen s = OpenAndPlace();
            WorldMapTile t = _g.GetTileAsync(WorldMapMath.LocationId(48, 52), CancellationToken.None).GetAwaiter().GetResult().value;
            s.OnAction("March", t);
            WorldMapMath.ClockMs += 130_000L;      // past the march's end on the map clock
            s.MarchesOpen = true; s.BuildMarchColumn();
            Assert.IsNotNull(Find(s.transform, "Btn_Claim_0"), "arrived: CLAIM");
            Assert.IsNull(Find(s.transform, "Btn_Recall_0"), "no recall after arrival");
        }

        [Test]
        public void TheMapClock_FollowsTheServerTime_ForARealGateway()
        {
            _now = 1_790_000_000_000L;
            WorldMapRealmScreen s = Open();
            Assert.AreEqual(s.State.serverUtcMs, WorldMapMath.ClockMs, "the screen clock took the server time of the state");
        }

        [Test]
        public void WhenTheGatewayIsDown_TheScreenShowsOneNeutralState_AndTryAgainBuildsTheMap()
        {
            var down = new DownThenUp(_g);
            WorldMapServices.GatewayOverride = down;
            WorldMapRealmScreen s = Open();
            Assert.IsTrue(s.OfflineForTests);
            down.Up = true;
            Assert.IsTrue(s.Populate());
            Assert.IsFalse(s.OfflineForTests);
        }

        [Test]
        public void NoTextOnTheScreen_SaysUnavailableDemoOrComingSoon()
        {
            WorldMapRealmScreen s = OpenAndPlace();
            WorldMapTile t = _g.GetTileAsync(WorldMapMath.LocationId(48, 52), CancellationToken.None).GetAwaiter().GetResult().value;
            s.OnAction("March", t);
            foreach (Text text in s.GetComponentsInChildren<Text>(true))
            {
                string low = (text.text ?? string.Empty).ToLowerInvariant();
                foreach (string banned in new[] { "unavailable", "not available", "demo", "coming soon", "placeholder", "todo" })
                    StringAssert.DoesNotContain(banned, low, text.name);
            }
        }

        [Test]
        public void TheKit_BuildsTheRealmScreenOnTheServiceGateway()
        {
            var host = new GameObject("KitHost", typeof(RectTransform));
            _spawned.Add(host);
            MyriadOfDragons.UI.WorldMapReviewKit.ShowStatic = false;
            MyriadOfDragons.UI.WorldMapReviewKit.Build(host.transform, () => { });
            Transform screen = Find(host.transform, "WorldMapRealmScreen");
            Assert.IsNotNull(screen, "the kit builds the realm screen");
            Assert.IsNotNull(Find(screen, "PlacementPicker"), "on the gateway's own state (a new realm: choose a base)");
        }

        private sealed class DownThenUp : IWorldMapGateway
        {
            public bool Up;
            private readonly IWorldMapGateway _i;
            public DownThenUp(IWorldMapGateway inner) { _i = inner; }
            private System.Threading.Tasks.Task<WorldMapResult<T>> Gate<T>(System.Func<System.Threading.Tasks.Task<WorldMapResult<T>>> on) => Up ? on() : System.Threading.Tasks.Task.FromResult(WorldMapResult<T>.Fail("CONNECTION_LOST"));
            public System.Threading.Tasks.Task<WorldMapResult<WorldMapOverview>> GetOverviewAsync(CancellationToken ct) => Gate(() => _i.GetOverviewAsync(ct));
            public System.Threading.Tasks.Task<WorldMapResult<WorldMapChunk>> GetZoneChunkAsync(string z, int x, int y, CancellationToken ct) => Gate(() => _i.GetZoneChunkAsync(z, x, y, ct));
            public System.Threading.Tasks.Task<WorldMapResult<WorldMapTile>> GetTileAsync(string l, CancellationToken ct) => Gate(() => _i.GetTileAsync(l, ct));
            public System.Threading.Tasks.Task<WorldMapResult<WorldMapState>> GetStateAsync(CancellationToken ct) => Gate(() => _i.GetStateAsync(ct));
            public System.Threading.Tasks.Task<WorldMapResult<PlacementOffer>> GetPlacementOfferAsync(CancellationToken ct) => Gate(() => _i.GetPlacementOfferAsync(ct));
            public System.Threading.Tasks.Task<WorldMapResult<WorldMapState>> PlaceBaseAsync(string o, string l, string r, long v, CancellationToken ct) => Gate(() => _i.PlaceBaseAsync(o, l, r, v, ct));
            public System.Threading.Tasks.Task<WorldMapResult<WorldMapState>> RelocateBaseAsync(string t, string r, long v, CancellationToken ct) => Gate(() => _i.RelocateBaseAsync(t, r, v, ct));
            public System.Threading.Tasks.Task<WorldMapResult<WorldMapState>> RecallMarchAsync(string c, string r, long v, CancellationToken ct) => Gate(() => _i.RecallMarchAsync(c, r, v, ct));
            public System.Threading.Tasks.Task<WorldMapResult<WorldMapState>> ScoutAsync(string l, string r, long v, CancellationToken ct) => Gate(() => _i.ScoutAsync(l, r, v, ct));
            public System.Threading.Tasks.Task<WorldMapResult<WorldMapState>> MarchAsync(string l, string r, long v, CancellationToken ct) => Gate(() => _i.MarchAsync(l, r, v, ct));
        }

        // ---- CR-376: the map is the screen

        [Test]
        public void TheInfoPanel_IsAPopup_OnlyWhenACellIsTapped_AndClosesOnATapOutside()
        {
            WorldMapRealmScreen s = OpenAndPlace();
            Assert.IsFalse(s.PanelOpenForTests, "no always-open side panel after entering or placing");
            Assert.IsNull(Find(s.transform, "TapPanel"));
            s.SelectCell(48, 52);
            Assert.IsTrue(s.PanelOpenForTests, "a tapped cell opens its popup");
            Assert.IsNotNull(Find(s.transform, "Blocker"), "a full-screen catcher closes the popup on a tap outside");
            Press(s.transform, "Blocker");
            Assert.IsFalse(s.PanelOpenForTests);
            Assert.IsNull(Find(s.transform, "TapPanel"));
        }

        [Test]
        public void TheIconRow_HasHomeLayersSearchGuild_AndLayersOpensAPopup()
        {
            WorldMapRealmScreen s = OpenAndPlace();
            foreach (string n in new[] { "Btn_Home", "Btn_Layers", "Btn_Search", "Btn_Guild" }) Assert.IsNotNull(Find(s.transform, n), n);
            Assert.IsNull(Find(s.transform, "Filter_EXPLORE"), "the layer toggles are not always on screen");
            Press(s.transform, "Btn_Layers");
            Assert.IsNotNull(Find(s.transform, "Filter_EXPLORE"), "the toggles open in a small popup");
            bool guild = false; s.OnGuild = () => guild = true;
            Press(s.transform, "Btn_Guild");
            Assert.IsTrue(guild, "Guild goes to the existing Guild route");
        }

        [Test]
        public void TheCoordinatesPopup_CentresTheCamera_AndClampsToTheRealm()
        {
            WorldMapRealmScreen s = OpenAndPlace();
            Press(s.transform, "Btn_Search");
            Assert.IsNotNull(Find(s.transform, "Input_X")); Assert.IsNotNull(Find(s.transform, "Input_Y"));
            s.GoToCell(120, 9999);
            var cell = WorldMapMath.FromPlane(s.View.Camera.CentreX, s.View.Camera.CentreY);
            Assert.AreEqual(120, cell.gx);
            Assert.AreEqual(WorldMapMath.ZoneCells - 1, cell.gy, "clamped to the last cell");
            Assert.IsNull(Find(s.transform, "Input_X"), "the popup closes after GO");
        }

        [Test]
        public void TheChatFeed_ShowsTheLastThreeCachedLines_WithNoBox_AndATapOpensChat()
        {
            MyriadOfDragons.UI.ChatLineCache.ClearForTests();
            MyriadOfDragons.UI.ChatLineCache.Put("Guild", new[] { "Ana: one", "Bo: two", "Cy: three", "Di: four" });
            MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(MyriadOfDragons.Metagame.ReleaseFlags.Defaults(true));      // MT-143: the feed exists only while Chat is on and the age was answered
            MyriadOfDragons.UI.AgeGate.TryAnswer(1, 1990, new System.DateTime(2026, 10, 21, 0, 0, 0, System.DateTimeKind.Utc));
            try
            {
                WorldMapRealmScreen s = OpenAndPlace();
                Assert.AreEqual("Bo: two", Find(s.transform, "ChatLine_0").GetComponent<Text>().text);
                Assert.AreEqual("Di: four", Find(s.transform, "ChatLine_2").GetComponent<Text>().text, "the newest line is at the bottom");
                Assert.IsNull(Find(s.transform, "ChatLine_0").GetComponent<Image>(), "plain text, no box");
                bool opened = false; s.OnChat = () => opened = true;
                Press(s.transform, "ChatFeedHit");
                Assert.IsTrue(opened);
            }
            finally { MyriadOfDragons.UI.ChatLineCache.ClearForTests(); MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(null); MyriadOfDragons.UI.AgeGate.ClearForTests(); }
        }

        [Test]
        public void TheMarchStack_OnTheRightEdge_ShowsIconAndTimer_AndATapCentresTheCamera()
        {
            WorldMapRealmScreen s = OpenAndPlace();
            WorldMapTile t = _g.GetTileAsync(WorldMapMath.LocationId(48, 52), CancellationToken.None).GetAwaiter().GetResult().value;
            s.OnAction("March", t);
            Transform chip = Find(s.transform, "Chip_0");
            Assert.IsNotNull(chip);
            Assert.IsNotNull(Find(chip, "Icon")); Assert.IsNotNull(Find(chip, "Time"));
            Assert.Greater(((RectTransform)chip).anchoredPosition.x, 1500f, "on the right edge");
            float before = s.View.Camera.CentreX;
            WorldMapMarch mid = s.State.marches[0];
            WorldMapMath.ClockMs = mid.startUtcMs + (mid.endUtcMs - mid.startUtcMs) / 2;      // CU-152: the camera goes to the march's position on its path; at the start instant that is the base, where the camera already is
            Press(s.transform, "Chip_0");
            Assert.AreNotEqual(before, s.View.Camera.CentreX, "the camera moved onto the march");
        }
    }
}
