using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Realm;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using MyriadOfDragons.WorldMap;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-143 (CR request): with the shipped closed-test flags (Assets/Resources/Config/release_flags.json, every network flag false) no screen draws or opens a Mail, Chat, Friends, Guild, Cloud save, Restore purchases,
    /// Report / Block or World Map chat entry: no label, no hit area, no empty panel. Each test builds the real screen with the shipped JSON through ReleaseFlags.SetSnapshotForTests and fails if an entry point reappears.</summary>
    public class ClosedTestEntryPointTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        // exact on-screen labels (compared trimmed, case-insensitive) that must not exist on a closed-test screen
        private static readonly string[] ForbiddenLabels =
        {
            "MAIL", "CHAT", "FRIENDS", "GUILD", "GUILD HALL", "WORLD MAP", "CLOUD SAVE", "SYNC NOW", "RESTORE PURCHASES", "BLOCKED PLAYERS", "REPORT", "BLOCK",
            "LINK ACCOUNT", "CHAT LANGUAGE", "COMING SOON"
        };

        private static ReleaseFlags.Snapshot Shipped()
        {
            var asset = Resources.Load<TextAsset>(ReleaseFlags.ConfigResource);
            Assert.IsNotNull(asset);
            return ReleaseFlags.Parse(asset.text);
        }

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDClosedTestEntry_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            StringTable.Clear();
            ReleaseFlags.SetSnapshotForTests(Shipped());
            AgeGate.TryAnswer(1, 1990, new System.DateTime(2026, 10, 21, 0, 0, 0, System.DateTimeKind.Utc));      // an adult: so an absent entry point is the flags' doing, not the age gate's
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>()) if (c != null) Object.DestroyImmediate(c.gameObject);
            ReleaseFlags.SetSnapshotForTests(null);
            AgeGate.ClearForTests();
            WorldMapServices.ResetForTests();
            StringTable.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_dir != null && Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static bool Has(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).Any(t => t.name == name);

        private static void AssertNoForbiddenLabel(Transform root, string where)
        {
            foreach (Text t in root.GetComponentsInChildren<Text>(true))
            {
                string s = t.text != null ? t.text.Trim() : string.Empty;
                foreach (string bad in ForbiddenLabels)
                    Assert.AreNotEqual(bad, s.ToUpperInvariant(), where + ": the label '" + s + "' (" + t.name + ") is a network entry point");
            }
        }

        private static void AssertNoSocialCanvas()
        {
            foreach (string canvas in new[] { MailInboxPresenter.CanvasName, FriendsPresenter.CanvasName, ChatSocialPresenter.CanvasName, GuildHallEntryPresenter.CanvasName, "GuildSocialActionsCanvas", "GuildExpeditionCanvas" })
                Assert.IsNull(GameObject.Find(canvas), canvas + " must not open");
        }

        [Test]
        public void TheShippedFlags_AreTheOnesThisFixtureTests()
        {
            Assert.IsFalse(ReleaseFlags.SocialAndNetworkEnabled);
            foreach (ReleaseFlags.Module m in System.Enum.GetValues(typeof(ReleaseFlags.Module))) Assert.IsFalse(ReleaseFlags.ModuleEnabled(m), m.ToString());
            Assert.IsFalse(ReleaseFlags.StoreIapAvailable);
        }

        // (a) + (c) Home: the rails, the hidden hits, the chat ticker, the Social drawer
        [Test]
        public void Home_HasNoMailChatFriendsGuildOrWorldMapEntry()
        {
            var go = new GameObject("ClosedTestHomeHarness");
            _spawned.Add(go);
            var home = go.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            Transform canvas = home.HomeCanvasObjectForTests.transform;

            foreach (string name in new[] { "HomeRail_Chat", "HomeRail_Guild", "HomeRail_WorldMap", "ChatTickerHit", "ChatTicker_0", "ChatTicker_1", "ChatTicker_2" })
                Assert.IsFalse(Has(canvas, name), name + " must not exist on Home");
            AssertNoForbiddenLabel(canvas, "Home");

            home.OpenSocialDrawerForTests();      // the drawer's own gate: nothing opens
            home.OpenMailInboxForTests();
            home.OpenFriendsForTests();
            AssertNoSocialCanvas();
            Assert.IsNull(go.GetComponent<MailInboxPresenter>());
            Assert.IsNull(go.GetComponent<FriendsPresenter>());
            Assert.IsNull(go.GetComponent<ChatSocialPresenter>());
        }

        [Test]
        public void HomeChrome_DrawsNoChatRailWorldMapRailOrChatTicker()
        {
            var go = new GameObject("ClosedTestChromeHarness");
            _spawned.Add(go);
            go.AddComponent<HomePagePresenter>().BuildHomePageUIForTests();      // the route owner, built with the shipped flags: it registers no Chat or World Map hit
            var canvasGo = new GameObject("ClosedTestChromeCanvas", typeof(RectTransform));
            _spawned.Add(canvasGo);
            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EmpireHomeChrome chrome = EmpireHomeChrome.Build(canvasGo.transform, f, f, null);
            Transform root = chrome.Root.transform;

            foreach (string name in new[] { "Rail_CHAT_Bubble", "Rail_WORLD MAP_Icon", "RailHit_CHAT", "Label_CHAT", "RailHit_WORLD MAP", "Label_WORLD MAP", "ChatTickerHit", "ChatTicker_0", "ChatTicker_1", "ChatTicker_2" })
                Assert.IsFalse(Has(root, name), name + " must not exist in the Home chrome");
            Assert.IsTrue(Has(root, "RailHit_QUESTS") && Has(root, "Label_QUESTS") && Has(root, "RailHit_SHOP") && Has(root, "Label_SHOP"), "the rails that remain are still drawn");      // CU-152: RoundButton draws only "<name>_Icon"; the label and the hit area carry the rail names
            AssertNoForbiddenLabel(root, "Home chrome");
        }

        // (d) World Map: the GUILD button and the chat text (the screen itself is reached only through a rail that is off; this proves the screen is clean even if it is reached)
        [Test]
        public void WorldMap_HasNoGuildButtonAndNoChatFeed_WithGuildAndChatOff()
        {
            ReleaseFlags.Snapshot s = Shipped();
            s.social_network = true; s.world_map = true; s.realm = true;      // the map itself on; Guild and Chat stay at the shipped false
            ReleaseFlags.SetSnapshotForTests(s);
            Assert.IsTrue(ReleaseFlags.ModuleEnabled(ReleaseFlags.Module.WorldMap));
            Assert.IsFalse(ReleaseFlags.ModuleEnabled(ReleaseFlags.Module.Guild));
            Assert.IsFalse(ReleaseFlags.ModuleEnabled(ReleaseFlags.Module.Chat));
            ChatLineCache.ClearForTests();
            ChatLineCache.Put("Guild", new[] { "Ana: one", "Bo: two", "Cy: three" });
            try
            {
                WorldMapServices.GatewayOverride = new LocalWorldMapGateway(() => 1_800_000_000_000L);
                var host = new GameObject("ClosedTestWorldMapHost", typeof(RectTransform));
                _spawned.Add(host);
                WorldMapRealmScreen screen = WorldMapRealmScreen.Build(host.transform, WorldMapServices.Gateway());
                // CU-152: pressing Cand_0 rebuilds the picker, so look each button up fresh and press the first match (the older loop touched destroyed Buttons)
                screen.GetComponentsInChildren<Button>(true).First(b => b.name == "Cand_0").onClick.Invoke();
                screen.GetComponentsInChildren<Button>(true).First(b => b.name == "Btn_Confirm").onClick.Invoke();

                foreach (Transform t in screen.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Btn_Guild") Assert.IsFalse(t.gameObject.activeInHierarchy, "the GUILD button is hidden");
                foreach (string name in new[] { "ChatFeedHit", "ChatFeedPlate", "ChatLine_0", "ChatLine_1", "ChatLine_2" })
                    Assert.IsFalse(Has(screen.transform, name), name + " must not exist on the World Map");
                foreach (Text t in screen.GetComponentsInChildren<Text>(false))
                {
                    Assert.AreNotEqual("GUILD", t.text.Trim().ToUpperInvariant(), "an active GUILD label");
                    Assert.IsFalse(t.text.Contains("Ana: one"), "no cached chat line");
                }
            }
            finally { ChatLineCache.ClearForTests(); }
        }

        // (b) Settings: every section, the Account rows
        [Test]
        public void Settings_HasNoCloudSaveRestoreBlockReportOrChatRow_InAnySection()
        {
            var go = new GameObject("ClosedTestSettingsHost");
            _spawned.Add(go);
            var p = go.AddComponent<SettingsPresenter>();
            p.Initialize(onBackToHome: null);
            Transform canvas = p.CanvasObjectForTests.transform;

            foreach (string name in new[] { "CloudSaveCaption", "CloudSaveStatus", "Btn_RestorePurchases", "Btn_BlockedPlayers", "Btn_ChatLanguage", "ChatLanguageCaption", "ChatLanguageSub", "Btn_RequestDataDeletion", "Btn_DeleteAccount" })
                Assert.IsFalse(Has(canvas, name), name + " must not exist in Settings");
            AssertNoForbiddenLabel(canvas, "Settings");

            Text pill = canvas.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.transform.parent != null && t.transform.parent.name == "LinkedPill");
            if (pill != null) Assert.AreEqual("GUEST", pill.text.Trim().ToUpperInvariant(), "no LINK ACCOUNT: nothing can be linked while the network is off");
            Assert.IsFalse(CloudSaveServices.Available);
            Assert.IsFalse(MyriadOfDragons.Purchasing.PurchaseServices.StoreAvailable);
        }

        // (e) Empire: the Guild Hall building and its activity marker open nothing
        [Test]
        public void Empire_GuildHall_OpensNothing_AndHasNoActivityMarker()
        {
            var go = new GameObject("ClosedTestEmpireHost");
            _spawned.Add(go);
            var empire = go.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);
            empire.OpenGuildHallEntryForTests();

            Assert.IsNull(go.GetComponent<GuildHallEntryPresenter>(), "no Guild Hall presenter is created");
            AssertNoSocialCanvas();
            Assert.IsFalse(empire.CanvasObjectForTests.GetComponentsInChildren<Transform>(true).Any(t => t.name.StartsWith("ActivityMarker_")), "no activity marker on the terrain");
            AssertNoForbiddenLabel(empire.CanvasObjectForTests.transform, "Empire");
        }

        // the Quests rail: the Daily Login popup names both parts
        [Test]
        public void DailyLoginPopup_HasAHeadingForTheLoginAndOneForTheQuests()
        {
            bool prior = DailyLoginQuestsPresenter.PopupLayout;
            DailyLoginQuestsPresenter.PopupLayout = true;
            try
            {
                var go = new GameObject("ClosedTestQuestsHost");
                _spawned.Add(go);
                go.AddComponent<DailyLoginQuestsPresenter>().Initialize(() => { }, null, null, null);
                Text title = null, quests = null;
                foreach (Canvas c in Object.FindObjectsOfType<Canvas>())
                    foreach (Text t in c.GetComponentsInChildren<Text>(true))
                    {
                        if (t.name == "Title" && t.transform.parent != null && t.transform.parent.name == "DailyLoginHeader") title = t;
                        if (t.name == "QuestsHeading") quests = t;
                    }
                Assert.IsNotNull(title);
                Assert.AreEqual("DAILY LOGIN", title.text.Trim().ToUpperInvariant());
                Assert.IsNotNull(quests, "the quest list has its own heading");
                Assert.AreEqual("DAILY QUESTS", quests.text.Trim().ToUpperInvariant());
                Transform root = title.transform.root;
                Transform firstQuest = root.GetComponentsInChildren<Transform>(true).First(t => t.name == "QuestTitle_0");
                Assert.Less(((RectTransform)quests.transform).anchoredPosition.y * -1f, ((RectTransform)firstQuest).anchoredPosition.y * -1f, "the heading sits above the first quest row");
            }
            finally { DailyLoginQuestsPresenter.PopupLayout = prior; }
        }
    }
}
