using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Social;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-45 step 1: the community rules are accepted once per account before the first chat post. Declining leaves chat read-only (the post never reaches the gateway); accepting posts; the answer is per account and survives a restart; a new rules version asks again.
    /// Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class CommunityRulesGateTests
    {
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsRules_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            CommunityRulesGate.OverridePathForTests(Path.Combine(_dir, "a.json"));
            CommunityRulesGate.EnforceForTests(true);
        }

        [TearDown]
        public void TearDown()
        {
            CommunityRulesGate.EnforceForTests(null);
            CommunityRulesGate.OverridePathForTests(null);
            GameObject c = GameObject.Find(CommunityRulesModal.CanvasName); if (c != null) UnityEngine.Object.DestroyImmediate(c);
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void ANewAccount_HasNotAccepted_SoChatAndMailAreClosed_UntilItAccepts()
        {
            Assert.IsFalse(CommunityRulesGate.Accepted);
            Assert.IsFalse(CommunityRulesGate.CanPost);
            Assert.IsFalse(CommunityRulesGate.CanSendMail);
            CommunityRulesGate.Accept();
            Assert.IsTrue(CommunityRulesGate.Accepted);
            Assert.IsTrue(CommunityRulesGate.CanPost);
            Assert.IsTrue(CommunityRulesGate.CanSendMail);
        }

        [Test]
        public void Declining_StoresNothing_AndTheAccountStaysReadOnly()
        {
            CommunityRulesGate.Decline();
            Assert.IsFalse(CommunityRulesGate.Accepted);
            Assert.IsFalse(CommunityRulesGate.CanPost);
        }

        [Test]
        public void TheAnswer_IsPerAccount_SurvivesARestart_AndANewVersionAsksAgain()
        {
            CommunityRulesGate.Accept();
            Assert.IsTrue(CommunityRulesGate.Accepted, "read back from the file");
            CommunityRulesGate.OverridePathForTests(Path.Combine(_dir, "b.json"));      // another account's folder
            Assert.IsFalse(CommunityRulesGate.Accepted, "the other account has not accepted");
            CommunityRulesGate.OverridePathForTests(Path.Combine(_dir, "a.json"));
            File.WriteAllText(Path.Combine(_dir, "a.json"), "{\"acceptedVersion\":0}");      // an older rules version
            Assert.IsFalse(CommunityRulesGate.Accepted);
        }

        [Test]
        public void WithTheGateNotEnforced_EditModeKeepsPosting()
        {
            CommunityRulesGate.EnforceForTests(false);
            Assert.IsTrue(CommunityRulesGate.CanPost);
        }

        private sealed class CountingChat : IChatSocialGateway
        {
            public int Posts;
            public Task<PostChatMessageGatewayResult> PostMessageAsync(string channelId, string text, CancellationToken ct) { Posts++; return Task.FromResult(new PostChatMessageGatewayResult { success = true, messageId = "m" + Posts }); }
            public Task<FetchChatHistoryGatewayResult> FetchChannelHistoryAsync(string channelId, int limit, CancellationToken ct) => Task.FromResult(new FetchChatHistoryGatewayResult { success = true, messages = new List<ChatMessageDto>() });
        }

        private static Transform Deep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { Transform f = Deep(c, name); if (f != null) return f; }
            return null;
        }

        [Test]
        public void TheFirstPost_ShowsTheRules_NothingIsSentOnADecline_AndAfterAgreeingThePostGoesThrough()
        {
            var gw = new CountingChat();
            var host = new GameObject("RulesChatHost");
            try
            {
                var chat = host.AddComponent<ChatSocialPresenter>();
                chat.Initialize(() => { }, gw);
                chat.ComposerInputForTests.text = "Hello riders";
                var declined = chat.SendComposedForTests().GetAwaiter().GetResult();
                Assert.AreEqual(0, gw.Posts, "the post never reached the gateway");
                Assert.AreEqual("RULES_NOT_ACCEPTED", declined.errorCode);
                Assert.AreEqual(CommunityRulesModal.ReadOnlyCopy, chat.StatusTextForTests);
                GameObject modal = GameObject.Find(CommunityRulesModal.CanvasName);
                Assert.IsNotNull(modal, "the rules are shown");
                Deep(modal.transform, "Btn_Decline").GetComponent<Button>().onClick.Invoke();
                Assert.AreEqual(0, gw.Posts);
                chat.SendComposedForTests().GetAwaiter().GetResult();
                Assert.AreEqual(0, gw.Posts, "still read-only after declining");
                modal = GameObject.Find(CommunityRulesModal.CanvasName);
                Deep(modal.transform, "Btn_Agree").GetComponent<Button>().onClick.Invoke();
                Assert.IsTrue(CommunityRulesGate.Accepted);
                chat.ComposerInputForTests.text = "Hello riders";
                chat.SendComposedForTests().GetAwaiter().GetResult();
                Assert.AreEqual(1, gw.Posts, "after agreeing the post is sent");
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test]
        public void TheRules_AreInAllSixLanguages_AndNeverEmpty()
        {
            foreach (string lang in StringTable.Supported)
            {
                var t = StringTable.Parse(Resources.Load<TextAsset>("Localization/" + lang).text);
                foreach (string key in new[] { "communityrules.title", "communityrules.rules", "communityrules.agree", "communityrules.decline", "communityrules.read_only" })
                    Assert.IsFalse(string.IsNullOrWhiteSpace(t.ContainsKey(key) ? t[key] : null), lang + " " + key);
            }
        }
    }
}
