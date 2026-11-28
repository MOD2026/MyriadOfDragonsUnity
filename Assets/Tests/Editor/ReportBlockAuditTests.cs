using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.Social;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-86 item 3: the report and block audit, by test. Every message from another player offers Report (which opens the modal with its block switch); a blocked player's messages are gone; the block list is reachable from Settings and UNBLOCK works. Compile-checked only; NOT RUN (Unity freeze).</summary>
    public class ReportBlockAuditTests
    {
        private sealed class Gateway : IChatSocialGateway
        {
            public Task<PostChatMessageGatewayResult> PostMessageAsync(string channelId, string text, CancellationToken ct) => Task.FromResult(new PostChatMessageGatewayResult { success = true, messageId = "x" });
            public Task<FetchChatHistoryGatewayResult> FetchChannelHistoryAsync(string channelId, int limit, CancellationToken ct) =>
                Task.FromResult(new FetchChatHistoryGatewayResult
                {
                    success = true,
                    messages = new List<ChatMessageDto>
                    {
                        new ChatMessageDto { id = "m1", senderAccountId = "acct-alpha-0001", senderAlias = "Alpha", text = "first words", sentUtcMs = 2 },
                        new ChatMessageDto { id = "m2", senderAccountId = "acct-bravo-0002", senderAlias = "Bravo", text = "second words", sentUtcMs = 1 },
                    }
                });
        }

        private GameObject _go;
        private string _dir, _blockFile;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDReportBlock_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            _blockFile = Path.Combine(_dir, "blocked_test.json");
            BlockedPlayers.UsePathForTests(_blockFile);
            ReviewBuild.SetOverrideForTests(true);
            ReleaseFlags.SetSnapshotForTests(ReleaseFlags.Defaults(true));
            PlayerPrefs.DeleteKey("mod.chat.filter");
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>()) if (c != null) Object.DestroyImmediate(c.gameObject);
            BlockedPlayers.ResetForTests();
            ReviewBuild.SetOverrideForTests(null);
            ReleaseFlags.SetSnapshotForTests(null);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private ChatSocialPresenter OpenChat()
        {
            _go = new GameObject("ReportBlockChatHost");
            var chat = _go.AddComponent<ChatSocialPresenter>();
            chat.Initialize(() => { }, new Gateway());
            return chat;
        }

        private static Transform Layer(ChatSocialPresenter chat) => chat.CanvasObjectForTests.transform.Find("ChatReviewLayer");

        [Test]
        public void EveryMessageFromAnotherPlayer_OffersReport()
        {
            ChatSocialPresenter chat = OpenChat();
            Transform messages = Layer(chat).Find("ReviewMessages");
            Assert.IsNotNull(messages);
            Assert.IsNotNull(messages.Find("MessageRow_0/Btn_Report"));
            Assert.IsNotNull(messages.Find("MessageRow_1/Btn_Report"));
        }

        [Test]
        public void Report_OpensTheModal_WhichCarriesTheBlockSwitch()
        {
            ChatSocialPresenter chat = OpenChat();
            Layer(chat).Find("ReviewMessages/MessageRow_0/Btn_Report").GetComponent<Button>().onClick.Invoke();
            GameObject modal = GameObject.Find("ReportBlockCanvas");
            Assert.IsNotNull(modal, "the report and block modal is up");
            Assert.IsNotNull(modal.transform.Find("BlockToggle"), "block is offered next to report");
        }

        [Test]
        public void ABlockedPlayersMessages_Disappear()
        {
            BlockedPlayers.Add("acct-alpha-0001");
            ChatSocialPresenter chat = OpenChat();
            Transform messages = Layer(chat).Find("ReviewMessages");
            Assert.IsNotNull(messages.Find("MessageRow_0"), "the other player's message is still there");
            Assert.IsNull(messages.Find("MessageRow_1"), "only one message remains");
            foreach (Text t in messages.GetComponentsInChildren<Text>(true)) StringAssert.DoesNotContain("first words", t.text);
        }

        [Test]
        public void UnblockingBringsTheMessagesBack()
        {
            BlockedPlayers.Add("acct-alpha-0001");
            BlockedPlayers.Remove("acct-alpha-0001");
            ChatSocialPresenter chat = OpenChat();
            Assert.IsNotNull(Layer(chat).Find("ReviewMessages/MessageRow_1"));
        }

        private SettingsPresenter OpenSettingsAccount()
        {
            _go = new GameObject("BlockListSettingsHost");
            var settings = _go.AddComponent<SettingsPresenter>();
            settings.Initialize(onBackToHome: null);
            settings.SelectSectionForTests(4);
            return settings;
        }

        [Test]
        public void TheBlockList_IsReachableFromSettingsAccount_AndListsTheBlockedPlayer()
        {
            BlockedPlayers.Add("acct-alpha-0001");
            SettingsPresenter settings = OpenSettingsAccount();
            Button open = settings.CanvasObjectForTests.transform.Find("SettingsBody/LogoutRow/Btn_BlockedPlayers").GetComponent<Button>();
            open.onClick.Invoke();
            GameObject popup = settings.BlockedPopupForTests;
            Assert.IsNotNull(popup);
            StringAssert.Contains(BlockedPlayersPopup.ShortId("acct-alpha-0001"), popup.transform.Find("Panel/Name_0").GetComponent<Text>().text);
            Assert.IsNotNull(popup.transform.Find("Panel/Btn_Unblock_0"));
        }

        [Test]
        public void Unblock_RemovesThePlayer_AndTheListEmpties()
        {
            BlockedPlayers.Add("acct-alpha-0001");
            SettingsPresenter settings = OpenSettingsAccount();
            settings.CanvasObjectForTests.transform.Find("SettingsBody/LogoutRow/Btn_BlockedPlayers").GetComponent<Button>().onClick.Invoke();
            GameObject popup = settings.BlockedPopupForTests;

            popup.transform.Find("Panel/Btn_Unblock_0").GetComponent<Button>().onClick.Invoke();

            Assert.IsFalse(BlockedPlayers.IsBlocked("acct-alpha-0001"));
            Assert.IsNotNull(popup.transform.Find("Panel/Empty"), "nobody is blocked now");
        }

        [Test]
        public void AnEmptyBlockList_SaysSo_AndCloseDismisses()
        {
            SettingsPresenter settings = OpenSettingsAccount();
            settings.CanvasObjectForTests.transform.Find("SettingsBody/LogoutRow/Btn_BlockedPlayers").GetComponent<Button>().onClick.Invoke();
            GameObject popup = settings.BlockedPopupForTests;
            Assert.IsNotNull(popup.transform.Find("Panel/Empty"));
            popup.transform.Find("Panel/Btn_Close").GetComponent<Button>().onClick.Invoke();
            Assert.IsNull(settings.BlockedPopupForTests);
        }

        [Test]
        public void AFailedUnblock_KeepsThePlayerBlocked_AndSaysToTryAgain()
        {
            BlockedPlayers.Add("acct-alpha-0001");
            var parent = new GameObject("PopupHost", typeof(RectTransform));
            try
            {
                GameObject popup = BlockedPlayersPopup.Build(parent.transform, null, id => Task.FromResult(false));
                popup.transform.Find("Panel/Btn_Unblock_0").GetComponent<Button>().onClick.Invoke();
                Assert.IsTrue(BlockedPlayers.IsBlocked("acct-alpha-0001"));
                StringAssert.Contains("Try again", popup.transform.Find("Panel/Status").GetComponent<Text>().text);
            }
            finally { Object.DestroyImmediate(parent); }
        }
    }
}
