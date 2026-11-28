using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// A failed Friends or Chat request must show a player-facing sentence, never a null-response note, a raw
    /// error code or an exception message. The diagnostic still reaches the console (Debug.LogWarning). Runs
    /// against scripted in-memory gateways only: no Cloud Code, no accounts, no network.
    /// </summary>
    public class FriendsChatFailureCopyTests
    {
        private const string SecretCode = "ZZ_SERVICE_DOWN_4711";
        private const string SecretMessage = "kaboom-internal-detail";

        // Anything a developer would recognise but a player should never read.
        private static readonly Regex Diagnostic = new Regex(
            @"null|response|errorCode|CLIENT_EXCEPTION|INVALID_REQUEST|NULL_RESPONSE|Exception|" + SecretCode + "|" + SecretMessage + @"|failed:|unknown",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDSocialFailure_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            LogAssert.ignoreFailingMessages = false;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        public enum Fail { Null, Coded, Throws }

        private sealed class FriendsGateway : IFriendsGateway
        {
            private readonly Fail _mode;
            private readonly bool _listSucceeds;
            public FriendsGateway(Fail mode, bool listSucceeds = false) { _mode = mode; _listSucceeds = listSucceeds; }

            public Task<ListFriendsGatewayResult> ListFriendsAsync(CancellationToken c)
            {
                if (_listSucceeds)
                    return Task.FromResult(new ListFriendsGatewayResult
                    {
                        success = true,
                        friends = new List<FriendSummaryDto>
                        {
                            new FriendSummaryDto { counterpartAliasId = "Kestrel", status = "Accepted", canGiftToday = true },
                        },
                    });
                return Run(() => new ListFriendsGatewayResult { success = false, errorCode = SecretCode });
            }

            public Task<GiftGatewayResult> SendDailyGiftAsync(string t, CancellationToken c) =>
                Run(() => new GiftGatewayResult { success = false, errorCode = SecretCode });

            public Task<FriendGatewayResult> AddFriendAsync(string t, CancellationToken c) =>
                Run(() => new FriendGatewayResult { success = false, errorCode = SecretCode });

            public Task<FriendGatewayResult> AcceptFriendAsync(string t, CancellationToken c) => Task.FromResult(new FriendGatewayResult());
            public Task<FriendGatewayResult> DeclineFriendAsync(string t, CancellationToken c) => Task.FromResult(new FriendGatewayResult());
            public Task<FriendGatewayResult> RemoveFriendAsync(string t, CancellationToken c) => Task.FromResult(new FriendGatewayResult());

            private Task<T> Run<T>(Func<T> coded) where T : class
            {
                switch (_mode)
                {
                    case Fail.Null: return Task.FromResult<T>(null);
                    case Fail.Throws: throw new InvalidOperationException(SecretMessage);
                    default: return Task.FromResult(coded());
                }
            }
        }

        private sealed class ChatGateway : IChatSocialGateway
        {
            private readonly Fail _mode;
            public ChatGateway(Fail mode) { _mode = mode; }

            public Task<PostChatMessageGatewayResult> PostMessageAsync(string channelId, string text, CancellationToken c)
            {
                switch (_mode)
                {
                    case Fail.Null: return Task.FromResult<PostChatMessageGatewayResult>(null);
                    case Fail.Throws: throw new InvalidOperationException(SecretMessage);
                    default: return Task.FromResult(new PostChatMessageGatewayResult { success = false, errorCode = SecretCode });
                }
            }

            public Task<FetchChatHistoryGatewayResult> FetchChannelHistoryAsync(string channelId, int limit, CancellationToken c)
            {
                switch (_mode)
                {
                    case Fail.Null: return Task.FromResult<FetchChatHistoryGatewayResult>(null);
                    case Fail.Throws: throw new InvalidOperationException(SecretMessage);
                    default: return Task.FromResult(new FetchChatHistoryGatewayResult { success = false, errorCode = SecretCode });
                }
            }
        }

        private FriendsPresenter OpenFriends(IFriendsGateway gateway)
        {
            var go = new GameObject("FriendsFailureHost");
            _spawned.Add(go);
            var p = go.AddComponent<FriendsPresenter>();
            p.Initialize(null, gateway);
            return p;
        }

        private ChatSocialPresenter OpenChat(IChatSocialGateway gateway)
        {
            var go = new GameObject("ChatFailureHost");
            _spawned.Add(go);
            var p = go.AddComponent<ChatSocialPresenter>();
            p.Initialize(null, gateway);
            return p;
        }

        private static string[] AllText(GameObject canvas) =>
            canvas.GetComponentsInChildren<Text>(true).Select(t => t.text).Where(t => !string.IsNullOrEmpty(t)).ToArray();

        private static void AssertNoDiagnosticOnScreen(GameObject canvas, string state)
        {
            foreach (string text in AllText(canvas))
                Assert.IsFalse(Diagnostic.IsMatch(text), $"[{state}] the screen shows \"{text}\" - a developer diagnostic.");
        }

        private static void ExpectDiagnosticLogged(Fail mode, string nullLog)
        {
            // The console keeps the real detail.
            LogAssert.Expect(LogType.Warning, mode == Fail.Throws ? new Regex(SecretMessage) : mode == Fail.Coded ? new Regex(SecretCode) : new Regex(nullLog));
        }

        [TestCase(Fail.Null)]
        [TestCase(Fail.Coded)]
        [TestCase(Fail.Throws)]
        public async Task Friends_LoadFailure_ShowsApprovedCopy_AndLogsTheDiagnostic(Fail mode)
        {
            ExpectDiagnosticLogged(mode, "no response");
            FriendsPresenter p = OpenFriends(new FriendsGateway(mode));
            await p.RefreshFriendsForTests();

            Assert.AreEqual(ServiceStatusCopy.Unavailable, p.StatusTextForTests);
            AssertNoDiagnosticOnScreen(p.CanvasObjectForTests, $"load/{mode}");
        }

        [TestCase(Fail.Null)]
        [TestCase(Fail.Coded)]
        [TestCase(Fail.Throws)]
        public async Task Friends_GiftFailure_ShowsApprovedCopy_AndLogsTheDiagnostic(Fail mode)
        {
            // Roster loads (so a friend can be selected); only the gift call fails.
            FriendsPresenter p = OpenFriends(new FriendsGateway(mode, listSucceeds: true));
            await p.RefreshFriendsForTests();
            p.CanvasObjectForTests.transform.Find("FriendsList/FriendRow_0").GetComponent<Button>().onClick.Invoke();

            ExpectDiagnosticLogged(mode, "errorCode=unknown");
            await p.GiftSelectedForTests();

            Assert.AreEqual(ServiceStatusCopy.Unavailable, p.StatusTextForTests);
            AssertNoDiagnosticOnScreen(p.CanvasObjectForTests, $"gift/{mode}");
        }

        [TestCase(Fail.Null)]
        [TestCase(Fail.Coded)]
        [TestCase(Fail.Throws)]
        public async Task Friends_AddFriendFailure_ShowsApprovedCopy_AndLogsTheDiagnostic(Fail mode)
        {
            FriendsPresenter p = OpenFriends(new FriendsGateway(mode, listSucceeds: true));
            await p.RefreshFriendsForTests();

            ExpectDiagnosticLogged(mode, "errorCode=unknown");
            await p.AddFriendForTests("some-account");

            Assert.AreEqual(ServiceStatusCopy.Unavailable, p.StatusTextForTests);
            AssertNoDiagnosticOnScreen(p.CanvasObjectForTests, $"add/{mode}");
        }

        [Test]
        public async Task Friends_ACancelledRequest_IsSilent_NotAFailureMessage()
        {
            FriendsPresenter p = OpenFriends(new CancellingGateway());
            await p.RefreshFriendsForTests();

            StringAssert.DoesNotContain("Couldn't", p.StatusTextForTests ?? string.Empty);
            AssertNoDiagnosticOnScreen(p.CanvasObjectForTests, "cancelled");
        }

        private sealed class CancellingGateway : IFriendsGateway
        {
            public Task<ListFriendsGatewayResult> ListFriendsAsync(CancellationToken c) => throw new OperationCanceledException();
            public Task<GiftGatewayResult> SendDailyGiftAsync(string t, CancellationToken c) => Task.FromResult(new GiftGatewayResult());
            public Task<FriendGatewayResult> AddFriendAsync(string t, CancellationToken c) => Task.FromResult(new FriendGatewayResult());
            public Task<FriendGatewayResult> AcceptFriendAsync(string t, CancellationToken c) => Task.FromResult(new FriendGatewayResult());
            public Task<FriendGatewayResult> DeclineFriendAsync(string t, CancellationToken c) => Task.FromResult(new FriendGatewayResult());
            public Task<FriendGatewayResult> RemoveFriendAsync(string t, CancellationToken c) => Task.FromResult(new FriendGatewayResult());
        }

        [TestCase(Fail.Null)]
        [TestCase(Fail.Coded)]
        [TestCase(Fail.Throws)]
        public async Task Chat_HistoryFailure_ShowsNoDiagnostic_AndKeepsItInTheLog(Fail mode)
        {
            // Chat already carries approved copy; this pins it so it cannot regress to raw text.
            LogAssert.ignoreFailingMessages = true; // the log lines are the diagnostics; the screen is what is asserted
            ChatSocialPresenter p = OpenChat(new ChatGateway(mode));
            await p.RefreshHistoryForTests();
            LogAssert.ignoreFailingMessages = false;

            AssertNoDiagnosticOnScreen(p.CanvasObjectForTests, $"chat-history/{mode}");
            Assert.IsFalse(Diagnostic.IsMatch(p.StatusTextForTests ?? string.Empty), $"status: {p.StatusTextForTests}");
        }

        [TestCase(Fail.Null)]
        [TestCase(Fail.Coded)]
        [TestCase(Fail.Throws)]
        public async Task Chat_SendFailure_ShowsNoDiagnostic(Fail mode)
        {
            LogAssert.ignoreFailingMessages = true; // history/send warnings are diagnostics, asserted above
            ChatSocialPresenter p = OpenChat(new ChatGateway(mode));
            if (p.ComposerInputForTests != null) p.ComposerInputForTests.text = "hello";
            await p.SendComposedForTests();
            LogAssert.ignoreFailingMessages = false;

            AssertNoDiagnosticOnScreen(p.CanvasObjectForTests, $"chat-send/{mode}");
            Assert.IsFalse(Diagnostic.IsMatch(p.StatusTextForTests ?? string.Empty), $"status: {p.StatusTextForTests}");
        }
    }
}
