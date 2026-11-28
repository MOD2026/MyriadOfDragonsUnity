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
    /// <summary>MT-82 item 3: the language chips on the Chat screen switch the channel filter. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class ChatLanguageFilterTests
    {
        private sealed class Gateway : IChatSocialGateway
        {
            public readonly List<string> Posted = new List<string>();
            public Task<PostChatMessageGatewayResult> PostMessageAsync(string channelId, string text, CancellationToken ct) { Posted.Add(channelId + ":" + text); return Task.FromResult(new PostChatMessageGatewayResult { success = true, messageId = "m" + Posted.Count }); }
            public Task<FetchChatHistoryGatewayResult> FetchChannelHistoryAsync(string channelId, int limit, CancellationToken ct) =>
                Task.FromResult(new FetchChatHistoryGatewayResult
                {
                    success = true,
                    messages = new List<ChatMessageDto>
                    {
                        new ChatMessageDto { id = "1", senderAccountId = "a", senderAlias = "Ann", text = "hello", sentUtcMs = 3, lang = "en" },
                        new ChatMessageDto { id = "2", senderAccountId = "b", senderAlias = "Bo", text = "konnichiwa", sentUtcMs = 2, lang = "ja" },
                        new ChatMessageDto { id = "3", senderAccountId = "c", senderAlias = "Cy", text = "no language", sentUtcMs = 1 },
                    }
                });
        }

        private GameObject _go;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            PlayerPrefs.DeleteKey("mod.chat.filter");
            _dir = Path.Combine(Path.GetTempPath(), "MoDChatLang_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            ReviewBuild.SetOverrideForTests(true);
        }

        [TearDown]
        public void TearDown()
        {
            PlayerPrefs.DeleteKey("mod.chat.filter");
            ReviewBuild.SetOverrideForTests(null);
            if (_go != null) Object.DestroyImmediate(_go);
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>()) if (c != null) Object.DestroyImmediate(c.gameObject);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static List<ChatMessageDto> Sample() => new List<ChatMessageDto>
        {
            new ChatMessageDto { id = "1", text = "a", lang = "en" },
            new ChatMessageDto { id = "2", text = "b", lang = "ja" },
            new ChatMessageDto { id = "3", text = "c", lang = "pt-BR" },
            new ChatMessageDto { id = "4", text = "d" },
        };

        [Test]
        public void NoFilter_ShowsEveryMessage()
        {
            Assert.AreEqual(4, ChatLanguageFilter.Apply(Sample(), string.Empty).Count);
        }

        [Test]
        public void AFilter_KeepsThatLanguage_AndTheMessagesWithNoLanguage()
        {
            CollectionAssert.AreEqual(new[] { "2", "4" }, ChatLanguageFilter.Apply(Sample(), "ja").Select(m => m.id).ToArray());
            CollectionAssert.AreEqual(new[] { "3", "4" }, ChatLanguageFilter.Apply(Sample(), "pt-BR").Select(m => m.id).ToArray());
            CollectionAssert.AreEqual(new[] { "1", "4" }, ChatLanguageFilter.Apply(Sample(), "en").Select(m => m.id).ToArray());
        }

        [Test]
        public void TheFilterCode_IsKeptOnTheDevice()
        {
            ChatLanguageFilter.Code = "ko";
            Assert.AreEqual("ko", ChatLanguageFilter.Code);
            ChatLanguageFilter.Code = string.Empty;
            Assert.AreEqual(string.Empty, ChatLanguageFilter.Code);
        }

        [Test]
        public void TheChips_AreAllPlusOneEachOfferedLanguage_AndAChipSwitchesTheFilter()
        {
            _go = new GameObject("ChatLangHost");
            var chat = _go.AddComponent<ChatSocialPresenter>();
            chat.Initialize(() => { }, new Gateway());
            Transform root = chat.CanvasObjectForTests.transform.Find("ChatReviewLayer");
            Assert.IsNotNull(root, "the review layer is up");
            Assert.IsNotNull(root.Find("Btn_ChatLang_all"));
            foreach (string[] c in StringTable.Choices) Assert.IsNotNull(root.Find("Btn_ChatLang_" + c[0]), c[0]);

            root.Find("Btn_ChatLang_ja").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual("ja", ChatLanguageFilter.Code);
            Transform rebuilt = chat.CanvasObjectForTests.transform.Find("ChatReviewLayer");
            Assert.IsNotNull(rebuilt.Find("Btn_ChatLang_all"), "the channel redraws with the chips");

            rebuilt.Find("Btn_ChatLang_all").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(string.Empty, ChatLanguageFilter.Code);
        }

        [Test]
        public void TheSendButton_IsNotDead_ItHasAComposerToSendFrom()
        {
            _go = new GameObject("ChatSendHost");
            var chat = _go.AddComponent<ChatSocialPresenter>();
            chat.Initialize(() => { }, new Gateway());
            Transform root = chat.CanvasObjectForTests.transform.Find("ChatReviewLayer");
            Assert.IsNotNull(root.Find("ReviewComposerInput"), "a real input on the bar");
            Assert.IsNotNull(root.Find("Btn_Send").GetComponent<Button>());
            Assert.AreSame(root.Find("ReviewComposerInput").GetComponent<InputField>(), chat.ComposerInputForTests);
        }
    }
}
