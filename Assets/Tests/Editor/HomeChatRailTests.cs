using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-61: the CHAT item on the Home rail, under SHOP: the bubble icon, the unread dot (hidden at zero, from the chat gateway), and the click that opens the Chat tab of the Social drawer.
    /// Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class HomeChatRailTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            ChatUnreadTracker.ResetForTests();
            ReleaseFlags.SetOverrideForTests(true);
            PlayerPrefs.SetString(AgeGate.PrefKey, "ok");      // the age gate was answered: social is allowed
        }

        [TearDown]
        public void TearDown()
        {
            AgeGate.ClearForTests();
            ChatUnreadTracker.ResetForTests();
            ReleaseFlags.SetSnapshotForTests(null);
            ReleaseFlags.SetOverrideForTests(null);
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            GameObject drawer = GameObject.Find("SocialDrawer");
            if (drawer != null) Object.DestroyImmediate(drawer);
        }

        private sealed class FakeChat : IChatSocialGateway
        {
            public long Newest;
            public Task<PostChatMessageGatewayResult> PostMessageAsync(string channelId, string text, CancellationToken ct) => Task.FromResult(new PostChatMessageGatewayResult());
            public Task<FetchChatHistoryGatewayResult> FetchChannelHistoryAsync(string channelId, int limit, CancellationToken ct)
            {
                var r = new FetchChatHistoryGatewayResult { success = true };
                r.messages = Newest > 0 ? new List<ChatMessageDto> { new ChatMessageDto { id = "m1", text = "hello", sentUtcMs = Newest } } : new List<ChatMessageDto>();
                return Task.FromResult(r);
            }
        }

        private HomePagePresenter SpawnHome()
        {
            var go = new GameObject("HomeChatRailHarness");
            _spawned.Add(go);
            var home = go.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            return home;
        }

        [Test]
        public void TheRail_ListsChatUnderShop_WithTheBubbleIconAndAHitRegion()
        {
            HomePagePresenter home = SpawnHome();
            Transform rail = home.HomeCanvasObjectForTests.transform.Find("ActionRail");
            Assert.IsNotNull(rail);
            Transform shop = rail.Find("RailPlate_" + HomeArtBoundLayout.Shop.Name);
            Transform chat = rail.Find("RailPlate_" + HomeArtBoundLayout.Chat.Name);
            Assert.IsNotNull(shop);
            Assert.IsNotNull(chat, "CHAT is on the rail");
            Assert.Greater(chat.GetSiblingIndex(), shop.GetSiblingIndex(), "CHAT comes after SHOP in the stack");
#if MOD_DEMO_DATA
            Transform map = rail.Find("RailPlate_" + HomeArtBoundLayout.WorldMap.Name);
            Assert.IsNotNull(map);
            Assert.Less(map.GetSiblingIndex(), chat.GetSiblingIndex());
#endif
            Assert.AreEqual("Chat", chat.Find("Label").GetComponent<Text>().text, "the label (title case, like the other rail items)");
            RawImage icon = chat.Find("Icon").GetComponent<RawImage>();
            StringAssert.Contains("chat_channel_icons_atlas_v1", icon.texture.name, "the approved bubble icon");
            Assert.AreEqual(HomeArtBoundLayout.ChatIconUv, icon.uvRect);
            Assert.IsNotNull(rail.Find(HomeArtBoundLayout.Chat.Name).GetComponent<Button>(), "a hit region");
            // CHAT sits below the SHOP label and above the baked MENU button
            Rect chatPx = HomeArtBoundLayout.ToCanvas(HomeArtBoundLayout.Chat.Src);
            Rect shopPx = HomeArtBoundLayout.ToCanvas(HomeArtBoundLayout.Shop.Src);
            Rect menuPx = HomeArtBoundLayout.ToCanvas(HomeArtBoundLayout.Menu.Src);
            Assert.GreaterOrEqual(chatPx.yMin, shopPx.yMax - 30f, "under SHOP");
            Assert.LessOrEqual(chatPx.yMax, menuPx.yMin, "clear of MENU");
        }

        [Test]
        public void ChatOpensTheChatTabOfTheSocialDrawer()
        {
            HomePagePresenter home = SpawnHome();
            GameObject homeCanvas = home.HomeCanvasObjectForTests;
            Button button = homeCanvas.transform.Find("ActionRail/" + HomeArtBoundLayout.Chat.Name).GetComponent<Button>();
            Assert.IsTrue(button.interactable);
            button.onClick.Invoke();
            Assert.IsFalse(homeCanvas.activeSelf, "Home steps back");
            GameObject drawer = GameObject.Find("SocialDrawer");
            Assert.IsNotNull(drawer, "the Social drawer opened");
            Assert.IsNotNull(drawer.transform.Find("TabBar"), "on its tab bar (CHAT / MAIL / FRIENDS)");
        }

        [Test]
        public void TheUnreadDot_FollowsTheChatGateway_AndIsHiddenAtZero()
        {
            HomePagePresenter home = SpawnHome();
            var gateway = new FakeChat();
            home.SetHomeChatGatewayForTests(gateway);
            Assert.IsFalse(home.ChatUnreadDotVisibleForTests, "nothing unread: no dot");
            home.RefreshChatUnreadAsync().GetAwaiter().GetResult();
            Assert.IsFalse(home.ChatUnreadDotVisibleForTests, "an empty chat adds no dot");
            gateway.Newest = 5000;
            home.RefreshChatUnreadAsync().GetAwaiter().GetResult();
            Assert.IsTrue(home.ChatUnreadDotVisibleForTests, "a new message shows the dot");
            foreach (string label in ChatSocialOpenValues.ChannelLabels) ChatUnreadTracker.MarkSeen(ChatSocialPresenter.ChannelIdFor(label), 5000);
            home.RefreshChatUnreadAsync().GetAwaiter().GetResult();
            Assert.IsFalse(home.ChatUnreadDotVisibleForTests, "everything seen: hidden again");
        }

        [Test]
        public void ChatIsNotOnTheRail_WhenTheChatGateIsOff()
        {
            ReleaseFlags.Snapshot s = ReleaseFlags.Defaults(true);
            s.chat = false;
            ReleaseFlags.SetSnapshotForTests(s);
            HomePagePresenter home = SpawnHome();
            Transform rail = home.HomeCanvasObjectForTests.transform.Find("ActionRail");
            Assert.IsNull(rail.Find("RailPlate_" + HomeArtBoundLayout.Chat.Name), "no dead button");
            Assert.IsNull(rail.Find(HomeArtBoundLayout.Chat.Name));
            Assert.IsFalse(home.ChatUnreadDotVisibleForTests);
        }

        [Test]
        public void TheUnreadCount_CountsChannelsWithSomethingUnseen()
        {
            Assert.AreEqual(0, ChatUnreadTracker.UnreadCount(new[] { "global", "guild" }));
            ChatUnreadTracker.Observe("global", 10);
            Assert.AreEqual(1, ChatUnreadTracker.UnreadCount(new[] { "global", "guild" }));
            ChatUnreadTracker.MarkSeen("global", 10);
            Assert.AreEqual(0, ChatUnreadTracker.UnreadCount(new[] { "global", "guild" }));
            Assert.AreEqual(0, ChatUnreadTracker.UnreadCount(null));
        }
    }
}
