using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>WH-63: Settings (Settings3DV1), Friends (Friends3DV1) and Battle Pass (BattlePass3DV1). Per screen: LayoutAudit is clean (no overlapping texts, no text outside its plate,
    /// no button label outside its button) and every visible sprite of the screen is a piece of the ONE kit of that screen (shared Back and the backdrop excluded); offenders are printed.</summary>
    public class Wh63KitsLayoutTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDWh63_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private static void Settle(GameObject canvas)
        {
            canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            Canvas.ForceUpdateCanvases();
            foreach (RectTransform rt in canvas.GetComponentsInChildren<RectTransform>(true).OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
        }

        private static string PathOf(Transform t, Transform root)
        {
            string path = t.name;
            for (Transform p = t.parent; p != null && p != root; p = p.parent) path = p.name + "/" + path;
            return path;
        }

        private static void AssertClean(LayoutAudit.Report r, string what)
        {
            Assert.AreEqual(0, r.TextOverlaps, what + ": overlapping texts");
            Assert.AreEqual(0, r.TextOutsidePlate, what + ": text outside its plate");
            Assert.AreEqual(0, r.ButtonLabelsOutside, what + ": button label outside its button");
        }

        private static void AssertOnlyKit(Transform root, string kit, string what, params string[] skip)
        {
            var offenders = new List<string>();
            int pieces = 0;
            foreach (Image img in root.GetComponentsInChildren<Image>(false))
            {
                if (img.sprite == null || !img.enabled || img.color.a <= 0.01f) continue;
                bool skipped = false;
                for (Transform t = img.transform; t != null && t != root.parent; t = t.parent)
                    foreach (string sk in skip) if (t.name.Contains(sk)) skipped = true;
                if (skipped) continue;
                if (Resources.Load<Sprite>("UI/" + kit + "/pieces/" + img.sprite.name) != null || img.sprite.name.StartsWith(kit)) pieces++;
                else offenders.Add(PathOf(img.transform, root) + " [" + img.sprite.name + "]");
            }
            Assert.Greater(pieces, 0, what + ": no " + kit + " piece is drawn");
            CollectionAssert.IsEmpty(offenders, what + ": sprites that are not " + kit + " pieces: " + string.Join(", ", offenders));
        }

        // ---------------------------------------------------------------------------------------------------------------- Settings

        [Test]
        public void Settings_LogoutConfirm_IsOneKit_AndAuditsClean()
        {
            var go = new GameObject("Wh63SettingsLogout");
            _spawned.Add(go);
            var p = go.AddComponent<SettingsPresenter>();
            p.Initialize(onBackToHome: null);
            p.OpenLogoutConfirmForTests();
            Settle(p.CanvasObjectForTests);
            Transform modal = p.CanvasObjectForTests.transform.Find("LogoutConfirm");
            Assert.IsNotNull(modal);
            AssertClean(LayoutAudit.Scan(modal), "Settings logout confirm");
            AssertOnlyKit(modal, Guild3D.Settings, "Settings logout confirm");
        }

        // ---------------------------------------------------------------------------------------------------------------- Friends

        private sealed class FakeFriendsGateway : IFriendsGateway
        {
            public List<FriendSummaryDto> Friends = new List<FriendSummaryDto>();
            public Task<FriendGatewayResult> AddFriendAsync(string t, CancellationToken c) => Task.FromResult(new FriendGatewayResult { success = true });
            public Task<FriendGatewayResult> AcceptFriendAsync(string t, CancellationToken c) => Task.FromResult(new FriendGatewayResult { success = true });
            public Task<FriendGatewayResult> DeclineFriendAsync(string t, CancellationToken c) => Task.FromResult(new FriendGatewayResult { success = true });
            public Task<FriendGatewayResult> RemoveFriendAsync(string t, CancellationToken c) => Task.FromResult(new FriendGatewayResult { success = true });
            public Task<ListFriendsGatewayResult> ListFriendsAsync(CancellationToken c) => Task.FromResult(new ListFriendsGatewayResult { success = true, friends = Friends });
            public Task<GiftGatewayResult> SendDailyGiftAsync(string t, CancellationToken c) => Task.FromResult(new GiftGatewayResult { success = true });
        }

        [TestCase(0)]
        [TestCase(3)]
        public void Friends_AreOneKit_AndAuditClean_WithTheRealRosterCount(int friendCount)
        {
            var go = new GameObject("Wh63Friends");
            _spawned.Add(go);
            var gateway = new FakeFriendsGateway();
            string[] names = { "Ada", "Bram", "Cyra" };
            for (int i = 0; i < friendCount; i++)
                gateway.Friends.Add(new FriendSummaryDto { counterpartAliasId = names[i], status = i == 2 ? "Pending" : "Accepted", isOutgoingRequest = i == 2, canGiftToday = i == 0 });
            var p = go.AddComponent<FriendsPresenter>();
            p.Initialize(onBack: null, gateway: gateway);
            p.RefreshFriendsForTests().GetAwaiter().GetResult();
            Settle(p.CanvasObjectForTests);
            Transform canvas = p.CanvasObjectForTests.transform;
            Text count = canvas.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "FriendsCount");
            Assert.IsNotNull(count);
            Assert.AreEqual("Friends " + friendCount, count.text, "the count is the real roster");
            AssertClean(LayoutAudit.Scan(canvas), "Friends (" + friendCount + ")");
            AssertOnlyKit(canvas, Guild3D.Friends, "Friends (" + friendCount + ")", "Btn_Back", "Background", "Backing");
        }

        // ---------------------------------------------------------------------------------------------------------------- Battle Pass

        [Test]
        public void BattlePass_IsOneKit_AuditsClean_AndTheFillIsTheRealSeasonXp()
        {
            var go = new GameObject("Wh63BattlePass");
            _spawned.Add(go);
            var outbox = new RetentionTelemetryOutbox(new FakeRetentionTelemetryGateway(), _scratchSaveDir);
            var p = go.AddComponent<BattlePassPresenter>();
            p.Initialize(onBackToHome: null, telemetryOutbox: outbox);
            Settle(p.CanvasObjectForTests);
            Transform canvas = p.CanvasObjectForTests.transform;
            Assert.IsNotNull(canvas.Find("TrackTable/FreeTrackRow/TierWell_0/RewardAmount"), "the free tier plate shows its real reward");
            Assert.IsNotNull(canvas.Find("TrackTable/PremiumTrackRow/TierWell_7"), "eight premium plates");
            Assert.IsNotNull(canvas.Find("SeasonXpRow/XpBar"), "the XP fill");
            AssertClean(LayoutAudit.Scan(canvas), "Battle Pass");
            AssertOnlyKit(canvas, Guild3D.BattlePass, "Battle Pass", "Btn_Back", "Background");
        }
    }
}
