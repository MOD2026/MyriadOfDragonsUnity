using System.Collections.Generic;
using System.IO;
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
    public class ChatShellTests
    {
        private readonly System.Collections.Generic.List<GameObject> _spawned =
            new System.Collections.Generic.List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            // MT-87: the Social drawer shows Chat and Friends only where their gates are on and the player has answered the age screen.
            MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(MyriadOfDragons.Metagame.ReleaseFlags.Defaults(true));
            MyriadOfDragons.UI.AgeGate.TryAnswer(1, 1990, new System.DateTime(2026, 10, 21, 0, 0, 0, System.DateTimeKind.Utc));
            _scratchSaveDir = Path.Combine(Path.GetTempPath(),
                "MyriadOfDragonsChatShell_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(null);
            MyriadOfDragons.UI.AgeGate.ClearForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned)
            {
                if (go != null) Object.DestroyImmediate(go);
            }
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir))
                Directory.Delete(_scratchSaveDir, true);
        }

        [Test]
        public void OpenValues_RefuseWhileUnset()
        {
            StringAssert.Contains("OPEN", ChatSocialOpenValues.StatusNote.ToUpperInvariant());
            Assert.AreEqual("[runtime]", ChatSocialOpenValues.RuntimePlaceholder);
        }

        [Test]
        public void Presenter_BuildsArtShell_AndActionsRefuse()
        {
            // Real regression found in tonight's full-suite baseline: with no gateway injected,
            // Initialize defaults to UnityCloudCodeChatSocialGateway (bb74809, "Beta social
            // screens Option B... live-deployed") - a REAL Unity Gaming Services client
            // (auth + CloudCode module calls) that cannot reach a real backend inside an EditMode
            // sandbox. It throws, and the presenter's own correct error path sets the stream to
            // "Load failed." instead of the success-path text this test checks for. A fake
            // gateway (same pattern as Bazaar/GuildExpedition/PermitWeekKey's own shell tests)
            // exercises the real success path deterministically instead of always losing to a
            // real network call it can never win in this environment.
            var go = new GameObject("ChatHarness");
            _spawned.Add(go);
            var presenter = go.AddComponent<ChatSocialPresenter>();
            presenter.Initialize(onBack: null, gateway: new FakeChatSocialGateway());

            GameObject canvas = presenter.CanvasObjectForTests;
            Assert.NotNull(canvas);

            Assert.IsTrue(ChatSocialUiLibrary.HasChatSocialV1Pack);
            Assert.NotNull(canvas.transform.Find(SocialKit.LayerName),
                "The approved Social kit layer is the one visual layer under the runtime content (MS-19).");
            Transform rail = canvas.transform.Find("ChannelRail");
            Assert.NotNull(rail, "Approved Chat geometry restores the channel rail (40,132,290,892).");
            Assert.AreEqual(7, rail.childCount, "One framed row per channel.");
            Assert.NotNull(canvas.transform.Find("ContextPanel"), "Approved Chat geometry restores the context panel (1530,132,350,778).");
            Assert.AreEqual(7, ChatSocialOpenValues.ChannelLabels.Length);

            // Revamp V2: the stream is a real per-message thread, so an empty channel renders the
            // shared empty-state region rather than a placeholder Text blob. The self-identity
            // line moved onto that region's status line - still present, still alias-only.
            Transform state = canvas.transform.Find("StreamState");
            Assert.NotNull(state, "V2 must build a StreamState region for loading/empty/error/DM.");
            Assert.AreEqual(0, presenter.MessageRowCountForTests,
                "An empty channel must build no message rows.");
            StringAssert.Contains("You:",
                state.Find("EmptyState_Status")?.GetComponent<Text>()?.text);

            var refuse = presenter.SendMessageForTests();
            Assert.AreEqual(ChatSocialActionStatus.OpenValuesNotLocked, refuse.Status);

        }

        [Test]
        public void Home_ChatButton_OpensShell_AndBackReturnsHome()
        {
            // Real reachability path since the Home IA rebuild - Chat/Mail/Friends collapse into
            // ONE global Social drawer (register: "ChatSocial / MailInbox / Friends -> ONE
            // global Social drawer... three tabs inside it"), not separate Home buttons. Chat is
            // the drawer's default tab.
            var go = new GameObject("HomeChatReach");
            _spawned.Add(go);
            var home = go.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            GameObject homeCanvas = home.HomeCanvasObjectForTests;

            home.OpenSocialDrawerForTests();
            Assert.NotNull(home.SocialDrawerObjectForTests, "Setup: expected the Social drawer to open.");
            Assert.IsFalse(homeCanvas.activeSelf);
            Assert.NotNull(GameObject.Find(ChatSocialPresenter.CanvasName));

            Button back = GameObject.Find(ChatSocialPresenter.CanvasName).transform
                .Find("ChatSocialHeader/Btn_Back")?.GetComponent<Button>();
            Assert.NotNull(back);
            back.onClick.Invoke();
            Assert.IsTrue(homeCanvas.activeSelf);
            Assert.IsNull(go.GetComponent<ChatSocialPresenter>());
            Assert.IsNull(home.SocialDrawerObjectForTests,
                "The sub-presenter's own Back button must close the whole drawer, not strand it empty.");
        }

        [Test]
        public void Home_SocialMailTab_RaisesContentAndBackClosesDrawer()
        {
            var go = new GameObject("HomeMailReach");
            _spawned.Add(go);
            var home = go.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            GameObject homeCanvas = home.HomeCanvasObjectForTests;

            home.OpenSocialDrawerForTests();
            GameObject drawer = home.SocialDrawerObjectForTests;
            Assert.NotNull(drawer);
            drawer.transform.Find("TabBar/Dest_MAIL").GetComponent<Button>().onClick.Invoke();

            GameObject mailCanvas = GameObject.Find(MailInboxPresenter.CanvasName);
            Assert.NotNull(mailCanvas);
            Assert.AreEqual(21, mailCanvas.GetComponent<Canvas>().sortingOrder,
                "Mail content must sit above the drawer dimmer.");
            Assert.AreEqual(22, drawer.transform.Find("TabBar").GetComponent<Canvas>().sortingOrder);
            // The drawer's separate CLOSE button was removed by 7045de48 ("duplicate CLOSE removed"): no "Btn_CloseDrawer" exists any more, so there
            // is nothing to sort above the content. Closing is the hosted screen's own Back (asserted below), which must stay reachable.
            Assert.IsNull(drawer.transform.Find("Btn_CloseDrawer"), "no separate CLOSE control (removed by 7045de48)");

            mailCanvas.transform.Find("MailInboxHeader/Btn_Back").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(homeCanvas.activeSelf);
            Assert.IsNull(home.SocialDrawerObjectForTests);
            Assert.IsNull(go.GetComponent<MailInboxPresenter>());
        }

        /// <summary>Same pattern as BazaarShellTests' own FakeBazaarGateway - a benign, real
        /// success result returned synchronously (Task.FromResult), so tests exercise the
        /// presenter's success-path logic deterministically instead of the real network-backed
        /// UnityCloudCodeChatSocialGateway, which cannot succeed inside an EditMode sandbox.</summary>
        private sealed class FakeChatSocialGateway : IChatSocialGateway
        {
            public Task<PostChatMessageGatewayResult> PostMessageAsync(string channelId, string text, CancellationToken cancellationToken) =>
                Task.FromResult(new PostChatMessageGatewayResult { success = true, messageId = "M1" });

            public Task<FetchChatHistoryGatewayResult> FetchChannelHistoryAsync(string channelId, int limit, CancellationToken cancellationToken) =>
                Task.FromResult(new FetchChatHistoryGatewayResult { success = true, messages = new List<ChatMessageDto>() });
        }
    }
}
