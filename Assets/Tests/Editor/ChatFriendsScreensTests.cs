using System.IO;
using System.Linq;
using System.Threading;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Metagame.DemoData;
using MyriadOfDragons.Social;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Chat and Friends on their gateways (the review build's fakes): lists come from the gateway, blocked players are left out, an empty list shows the shared empty state, and no placeholder wording reaches the player.
    /// Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class ChatFriendsScreensTests
    {
        private GameObject _host;
        private string _blockedFile;

        [SetUp]
        public void SetUp()
        {
            _blockedFile = Path.Combine(Path.GetTempPath(), "blocked_chatfriends_" + System.Guid.NewGuid().ToString("N") + ".json");
            BlockedPlayers.UsePathForTests(_blockedFile);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
            if (_host != null) Object.DestroyImmediate(_host);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            BlockedPlayers.ResetForTests();
            if (File.Exists(_blockedFile)) File.Delete(_blockedFile);
        }

        private ChatSocialPresenter Chat()
        {
            _host = new GameObject("ChatHost");
            var c = _host.AddComponent<ChatSocialPresenter>();
            c.Initialize(() => { }, new DemoChatSocialGateway());
            return c;
        }

        private static int MessageRows(ChatSocialPresenter c)
        {
            Transform region = c.CanvasObjectForTests.transform.Find("ChatReviewLayer/ReviewMessages");
            if (region == null) return -1;
            int n = 0;
            foreach (Transform t in region.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("MessageRow_") && t.gameObject.activeInHierarchy) n++;      // rows sit under MessageContent, below day separators
            return n;
        }

        [Test]
        public void TheChatMessages_ComeFromTheGateway_AndABlockedSenderIsLeftOut()
        {
            ChatSocialPresenter c = Chat();
            int before = MessageRows(c);
            Assert.Greater(before, 0, "the World channel shows its messages");
            BlockedPlayers.Add(DemoChatSocialGateway.DemoSenderPrefix + "1");
            c.SelectReviewChannelForTests(0);
            Assert.Less(MessageRows(c), before, "the blocked sender's messages are not drawn");
        }

        [Test]
        public void AChannelWithNoMessages_ShowsTheEmptyState_NotARowOfInventedLines()
        {
            ChatSocialPresenter c = Chat();
            c.SelectReviewChannelForTests(2);      // Party: the closed-test seed has lines, so hide them all with a language no seeded line uses
            ChatLanguageFilter.Code = "zz";
            try { c.SelectReviewChannelForTests(2); Assert.AreEqual(0, MessageRows(c)); }
            finally { ChatLanguageFilter.Code = string.Empty; }
            Transform region = c.CanvasObjectForTests.transform.Find("ChatReviewLayer/ReviewMessages");
            Assert.Greater(region.childCount, 0, "the shared empty state is drawn");
        }

        [Test]
        public void NoPlaceholderWording_InTheFriendsNames_OrTheChatLines()
        {
            foreach (string n in DemoFriendsGateway.Names) StringAssert.DoesNotContain("demo", n.ToLowerInvariant());
            var chat = new DemoChatSocialGateway();
            foreach (string channel in new[] { "global", "guild", "trading", "event", "system" })
            {
                var r = chat.FetchChannelHistoryAsync(channel, 50, CancellationToken.None).GetAwaiter().GetResult();
                foreach (ChatMessageDto m in r.messages) StringAssert.DoesNotContain("demo", m.text.ToLowerInvariant(), channel);
            }
        }

        [Test]
        public void TheSenderNames_ComeFromTheGateway_NotAGeneratedRiderNumber()
        {
            var chat = new DemoChatSocialGateway();
            var r = chat.FetchChannelHistoryAsync("global", 50, CancellationToken.None).GetAwaiter().GetResult();
            var names = r.messages.Select(ChatSocialPresenter.AliasOf).Distinct().ToList();
            Assert.Greater(names.Count, 2, "the senders are varied");
            foreach (string n in names) StringAssert.DoesNotContain("Rider", n);
            Assert.AreEqual("Rider ", ChatSocialPresenter.AliasOf(new ChatMessageDto { senderAccountId = "x" }).Substring(0, 6), "an id with no name keeps the neutral marker");
        }

        [Test]
        public void TheFriendsList_ComesFromTheGateway_AndANewPlayerHasNone()
        {
            var full = new DemoFriendsGateway().ListFriendsAsync(CancellationToken.None).GetAwaiter().GetResult();
            Assert.Greater(full.friends.Count, 0);
            Assert.Greater(full.friends.Count(f => f.status == "Accepted"), 0);
            Assert.Greater(full.friends.Count(f => f.status == "Pending"), 0);
            var none = new DemoFriendsGateway(true).ListFriendsAsync(CancellationToken.None).GetAwaiter().GetResult();
            Assert.AreEqual(0, none.friends.Count);
        }

        [Test]
        public void ABlockedFriend_IsLeftOutOfTheFriendsList()
        {
            BlockedPlayers.Add(DemoFriendsGateway.Names[1]);
            var all = new DemoFriendsGateway().ListFriendsAsync(CancellationToken.None).GetAwaiter().GetResult().friends;
            var visible = BlockedPlayers.Visible(all, f => f.counterpartAliasId);
            Assert.Less(visible.Count, all.Count);
            Assert.IsFalse(visible.Any(f => f.counterpartAliasId == DemoFriendsGateway.Names[1]));
        }
    }
}
