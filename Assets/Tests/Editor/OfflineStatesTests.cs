using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Metagame.DemoData;
using MyriadOfDragons.Realm;
using MyriadOfDragons.UI;
using MyriadOfDragons.WorldMap;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-31 job 2: every network-dependent screen shows one neutral retry state when its gateway cannot be reached (no "unavailable", no demo wording) and draws the real screen again when TRY AGAIN finds the gateway back.
    /// Each test flips a fake gateway offline then online. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class OfflineStatesTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _blockedFile;

        [SetUp]
        public void SetUp()
        {
            _blockedFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "blocked_offline_" + System.Guid.NewGuid().ToString("N") + ".json");
            MyriadOfDragons.Social.BlockedPlayers.UsePathForTests(_blockedFile);
            RealmRequestIds.ClearForTests();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject g in _spawned) if (g != null) Object.DestroyImmediate(g);
            _spawned.Clear();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            MyriadOfDragons.Social.BlockedPlayers.ResetForTests();
            if (System.IO.File.Exists(_blockedFile)) System.IO.File.Delete(_blockedFile);
        }

        private GameObject Host(string name) { var g = new GameObject(name); _spawned.Add(g); return g; }

        private static Transform Deep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { Transform f = Deep(c, name); if (f != null) return f; }
            return null;
        }

        // ---------- the copy ----------

        [Test]
        public void TheOfflineCopy_NeverSaysUnavailableDemoOrFake()
        {
            foreach (string s in new[] { OfflineRetryState.Title, OfflineRetryState.Body, OfflineRetryState.Line, OfflineRetryState.Retry, ServiceStatusCopy.Unavailable, CloudSaveCopy.OutcomeCopy(MyriadOfDragons.Account.SyncOutcome.Unavailable), CloudSaveCopy.OutcomeCopy(MyriadOfDragons.Account.SyncOutcome.Offline), MailCopy.Offline, MailCopy.ConnectionLost, MailCopy.Generic, RealmCopy.Neutral, ShopGemsKit.StateCopy(ShopGemsKit.PurchaseState.Failed) })
                Assert.IsTrue(OfflineRetryState.IsClean(s), "\"" + s + "\"");
        }

        // ---------- Guild ----------

        [Test]
        public void Guild_ShowsTheRetryState_WhenOffline_AndTheHallWhenTheGatewayReturns()
        {
            var world = GuildServices.SeedReviewWorld(new FakeGuildWorld());
            var gw = new FakeGuildGateway(world, GuildServices.ReviewAccount) { Fail = RealmCode.Offline };
            var p = Host("GuildOffline").AddComponent<GuildSocialActionsPresenter>();
            p.Initialize(null, gw, new MyriadOfDragons.Save.PlayerProfile(), new MemoryDonationReceiptStore());
            Assert.IsTrue(p.OfflineForTests);
            Transform root = p.CanvasObjectForTests.transform;
            Assert.IsNotNull(root.Find("OfflineState"), "the neutral offline state is drawn");
            Assert.IsNull(root.Find("HallStrip"), "no guild is invented offline");
            Assert.IsNull(root.Find("CreatePanel"), "an unreadable guild is not 'no guild'");
            string all = string.Join("|", p.CanvasObjectForTests.GetComponentsInChildren<Text>(true).Select(t => t.text));
            Assert.IsTrue(OfflineRetryState.IsClean(all), all);
            gw.Fail = RealmCode.Success;
            p.RetryForTests();
            Assert.IsFalse(p.OfflineForTests);
            Assert.IsNotNull(p.CanvasObjectForTests.transform.Find("HallStrip"), "the hall is back");
        }

        // ---------- Mail ----------

        private sealed class SwitchMail : IMailGateway
        {
            public bool Online;
            private readonly MockProofMailGateway _inner = new MockProofMailGateway();
            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct) where T : MailResult
                => Online ? _inner.CallAsync<T>(endpoint, request, ct) : Task.FromResult<T>(null);
        }

        [Test]
        public void Mail_ShowsTheRetryState_WhenOffline_AndTheInboxWhenTheGatewayReturns()
        {
            var gateway = new SwitchMail();
            var p = Host("MailOffline").AddComponent<MailInboxPresenter>();
            p.Initialize(null, new MailClient(gateway));
            Transform retry = Deep(p.CanvasObjectForTests.transform, "Btn_Retry");
            Assert.IsNotNull(retry, "TRY AGAIN is offered");
            Assert.IsTrue(retry.gameObject.activeSelf);
            Assert.IsTrue(OfflineRetryState.IsClean(string.Join("|", p.CanvasObjectForTests.GetComponentsInChildren<Text>(true).Select(t => t.text))));
            gateway.Online = true;
            retry.GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(Deep(p.CanvasObjectForTests.transform, "Btn_Retry").gameObject.activeSelf, "the retry plate goes away once the inbox reads");
            StringAssert.Contains("unread", p.StatusTextForTests);
        }

        // ---------- Friends ----------

        private sealed class SwitchFriends : IFriendsGateway
        {
            public bool Online;
            private readonly DemoFriendsGateway _inner = new DemoFriendsGateway();
            public Task<FriendGatewayResult> AddFriendAsync(string t, CancellationToken c) => _inner.AddFriendAsync(t, c);
            public Task<FriendGatewayResult> AcceptFriendAsync(string t, CancellationToken c) => _inner.AcceptFriendAsync(t, c);
            public Task<FriendGatewayResult> DeclineFriendAsync(string t, CancellationToken c) => _inner.DeclineFriendAsync(t, c);
            public Task<FriendGatewayResult> RemoveFriendAsync(string t, CancellationToken c) => _inner.RemoveFriendAsync(t, c);
            public Task<ListFriendsGatewayResult> ListFriendsAsync(CancellationToken c) => Online ? _inner.ListFriendsAsync(c) : Task.FromResult<ListFriendsGatewayResult>(null);
            public Task<GiftGatewayResult> SendDailyGiftAsync(string t, CancellationToken c) => _inner.SendDailyGiftAsync(t, c);
        }

        [Test]
        public void Friends_ShowsTheRetryState_WhenOffline_AndTheListWhenTheGatewayReturns()
        {
            var gateway = new SwitchFriends();
            var p = Host("FriendsOffline").AddComponent<FriendsPresenter>();
            p.Initialize(null, gateway);
            Transform retry = Deep(p.CanvasObjectForTests.transform, "Btn_Retry");
            Assert.IsNotNull(retry, "TRY AGAIN is offered");
            Assert.IsTrue(retry.gameObject.activeSelf);
            Assert.IsTrue(OfflineRetryState.IsClean(ServiceStatusCopy.Unavailable));
            gateway.Online = true;
            retry.GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(Deep(p.CanvasObjectForTests.transform, "Btn_Retry").gameObject.activeSelf, "the retry plate goes away once the list reads");
        }

        // ---------- World Map ----------

        private sealed class SwitchWorld : IWorldMapGateway
        {
            public bool Online;
            private readonly DemoWorldMapGateway _i = new DemoWorldMapGateway();
            private static WorldMapResult<T> Off<T>() => new WorldMapResult<T> { success = false, errorCode = "OFFLINE" };
            private Task<WorldMapResult<T>> Gate<T>(System.Func<Task<WorldMapResult<T>>> on) => Online ? on() : Task.FromResult(Off<T>());
            public Task<WorldMapResult<WorldMapOverview>> GetOverviewAsync(CancellationToken ct) => Gate(() => _i.GetOverviewAsync(ct));
            public Task<WorldMapResult<WorldMapChunk>> GetZoneChunkAsync(string z, int x, int y, CancellationToken ct) => Gate(() => _i.GetZoneChunkAsync(z, x, y, ct));
            public Task<WorldMapResult<WorldMapTile>> GetTileAsync(string l, CancellationToken ct) => Gate(() => _i.GetTileAsync(l, ct));
            public Task<WorldMapResult<WorldMapState>> GetStateAsync(CancellationToken ct) => Gate(() => _i.GetStateAsync(ct));
            public Task<WorldMapResult<PlacementOffer>> GetPlacementOfferAsync(CancellationToken ct) => Gate(() => _i.GetPlacementOfferAsync(ct));
            public Task<WorldMapResult<WorldMapState>> PlaceBaseAsync(string o, string l, string r, long v, CancellationToken ct) => Gate(() => _i.PlaceBaseAsync(o, l, r, v, ct));
            public Task<WorldMapResult<WorldMapState>> RelocateBaseAsync(string t, string r, long v, CancellationToken ct) => Gate(() => _i.RelocateBaseAsync(t, r, v, ct));
            public Task<WorldMapResult<WorldMapState>> RecallMarchAsync(string c, string r, long v, CancellationToken ct) => Gate(() => _i.RecallMarchAsync(c, r, v, ct));
            public Task<WorldMapResult<WorldMapState>> ScoutAsync(string l, string r, long v, CancellationToken ct) => Gate(() => _i.ScoutAsync(l, r, v, ct));
            public Task<WorldMapResult<WorldMapState>> MarchAsync(string l, string r, long v, CancellationToken ct) => Gate(() => _i.MarchAsync(l, r, v, ct));
        }

        [Test]
        public void WorldMap_ShowsTheRetryState_WhenOffline_AndBuildsTheMapWhenTheGatewayReturns()
        {
            var gateway = new SwitchWorld();
            var canvas = Host("WorldMapOfflineCanvas");
            canvas.AddComponent<RectTransform>();
            WorldMapRealmScreen screen = WorldMapRealmScreen.Build(canvas.transform, gateway);
            Assert.IsTrue(screen.OfflineForTests, "no crash, one neutral state");
            Assert.IsNull(screen.State);
            gateway.Online = true;
            Assert.IsTrue(screen.Populate(), "TRY AGAIN builds the map");
            Assert.IsFalse(screen.OfflineForTests);
            Assert.IsNotNull(screen.State);
        }
    }
}
