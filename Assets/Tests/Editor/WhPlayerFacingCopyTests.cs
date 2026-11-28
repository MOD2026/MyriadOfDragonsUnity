using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Player-facing copy in WH presenters (UIUX handoff: runtime text is player copy; ids, raw fields and backend codes
    /// never reach the screen). Guild Expedition statuses/details no longer print backend codes or a field dump; the Mail
    /// detail no longer prints the developer note about the mail backend, and its Claim control - which has nothing to
    /// claim - is gated and dimmed. Behaviour, gateway calls, Save, economy and rewards are unchanged.
    /// </summary>
    public class WhPlayerFacingCopyTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDWhCopy_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
            foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private T Host<T>() where T : Component
        {
            var go = new GameObject(typeof(T).Name + "Host");
            _spawned.Add(go);
            return go.AddComponent<T>();
        }

        private static readonly string[] DeveloperTokens =
            { "success=", "error=", "errorCode", "id=", "week=", "alreadyScored", "alreadyClaimed", "STALE_GENERATION",
              "NO_ATTEMPTS_REMAINING", "UNKNOWN_OBJECTIVE", "INVALID_REQUEST", "CLIENT_EXCEPTION", "null response", "unknown" };

        private static void AssertPlayerCopy(string text, string what)
        {
            Assert.IsNotNull(text, what);
            foreach (string token in DeveloperTokens)
                StringAssert.DoesNotContain(token, text, what + " must not show developer wording: " + token);
        }

        // ------------------------------------------------------------------ Guild Expedition

        private GuildExpeditionPresenter OpenGuild(IGuildExpeditionGateway gateway)
        {
            var p = Host<GuildExpeditionPresenter>();
            p.Initialize(null, gateway);
            return p;
        }

        private static string Details(GuildExpeditionPresenter p) =>
            p.CanvasObjectForTests.GetComponentsInChildren<Text>(true).First(t => t.name == "Details").text;

        [Test]
        public void GuildExpedition_FailedCalls_ShowNoBackendCode_NoExceptionText_NoNullResponseWording()
        {
            foreach (string code in new[] { "STALE_GENERATION", "NO_ATTEMPTS_REMAINING", "UNKNOWN_OBJECTIVE", "INVALID_REQUEST", null })
            {
                GuildExpeditionPresenter p = OpenGuild(new FakeGateway { ErrorCode = code, Fail = true });
                p.ConsumeAttemptForTests();
                Assert.AreEqual("Consume failed.", p.StatusTextForTests);
                p.SubmitSelectedObjectiveForTests();
                Assert.AreEqual("Submit failed.", p.StatusTextForTests);
                p.ClaimSelectedMilestoneForTests();
                Assert.AreEqual("Claim failed.", p.StatusTextForTests);
                AssertPlayerCopy(p.StatusTextForTests, "status for " + (code ?? "null code"));
                AssertPlayerCopy(Details(p), "details for " + (code ?? "null code"));
            }
        }

        [Test]
        public void GuildExpedition_ThrownAndNullResponses_ShowThePlayerWording()
        {
            GuildExpeditionPresenter thrown = OpenGuild(new FakeGateway { Throw = true });
            thrown.ConsumeAttemptForTests();
            Assert.AreEqual("Consume failed.", thrown.StatusTextForTests, "no exception message");
            thrown.SubmitSelectedObjectiveForTests();
            Assert.AreEqual("Submit failed.", thrown.StatusTextForTests);
            thrown.ClaimSelectedMilestoneForTests();
            Assert.AreEqual("Claim failed.", thrown.StatusTextForTests);

            GuildExpeditionPresenter nulls = OpenGuild(new FakeGateway { ReturnNull = true });
            nulls.ConsumeAttemptForTests();
            Assert.AreEqual("Consume failed.", nulls.StatusTextForTests, "no 'null response' wording");
            nulls.SubmitSelectedObjectiveForTests();
            Assert.AreEqual("Submit failed.", nulls.StatusTextForTests);
            nulls.ClaimSelectedMilestoneForTests();
            Assert.AreEqual("Claim failed.", nulls.StatusTextForTests);
        }

        [Test]
        public void GuildExpedition_SuccessfulCalls_ShowSelectionLinesNotAFieldDump_AndKeepTheirStatusLines()
        {
            GuildExpeditionPresenter p = OpenGuild(new FakeGateway());
            p.ConsumeAttemptForTests();
            StringAssert.StartsWith("Attempt consumed.", p.StatusTextForTests);
            AssertPlayerCopy(Details(p), "details after consume");
            StringAssert.Contains(GuildExpeditionPresenter.ObjectiveDetailsUnavailableCopy, Details(p));
            StringAssert.DoesNotContain("PROVISIONAL", Details(p));
            StringAssert.Contains("Selected milestone:", Details(p));

            p.SubmitSelectedObjectiveForTests();
            StringAssert.StartsWith("Scored +", p.StatusTextForTests);
            AssertPlayerCopy(Details(p), "details after submit");

            p.ClaimSelectedMilestoneForTests();
            StringAssert.StartsWith("Claimed", p.StatusTextForTests);
            AssertPlayerCopy(Details(p), "details after claim");
            StringAssert.Contains("Selected milestone:", Details(p), "the selection lines reflect the (advanced) milestone");
        }

        [Test]
        public void GuildExpedition_GatewayCallsAreUnchanged_ByTheCopyChange()
        {
            var gw = new FakeGateway();
            GuildExpeditionPresenter p = OpenGuild(gw);
            p.ConsumeAttemptForTests();
            p.SubmitSelectedObjectiveForTests();
            p.ClaimSelectedMilestoneForTests();
            Assert.AreEqual(1, gw.ConsumeCalls);
            Assert.AreEqual(1, gw.SubmitCalls);
            Assert.AreEqual(1, gw.ClaimCalls);
        }

        // ------------------------------------------------------------------ Mail

        /// <summary>MS-CC11-053: the old developer-note/static-placeholder body and the placeholder
        /// CLAIM control are gone - Mail is wired to the real beta Mail client now (no
        /// attachments/rewards on the approved contract at all, so no CLAIM control exists,
        /// dimmed or otherwise). Detail coverage for the real fetch/mark-read path lives in
        /// MailInboxRealTapTests; this test keeps the real-gateway construction path (Initialize
        /// with no client override) and Back working.</summary>
        [Test]
        public void Mail_NoPlaceholderClaimControl_AndBackStillWorks()
        {
            int backs = 0;
            var p = Host<MailInboxPresenter>();
            p.Initialize(() => backs++);
            Transform canvas = p.CanvasObjectForTests.transform;

            Assert.IsNull(canvas.Find("MessageDetail/Btn_ClaimAttachment"),
                "No attachments/rewards on the approved contract - the old placeholder CLAIM control no longer exists.");

            canvas.GetComponentsInChildren<Button>(true).First(b => b.name == "Btn_Back").onClick.Invoke();
            Assert.AreEqual(1, backs, "Back still works");
        }

        [Test]
        public void Mail_RebuildAndTeardown_LeaveOneCanvas_AndNoStaleClaim()
        {
            var p = Host<MailInboxPresenter>();
            p.Initialize(null);
            p.Initialize(null);
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == MailInboxPresenter.CanvasName));
            p.TeardownUI();
            p.TeardownUI();
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == MailInboxPresenter.CanvasName));
        }

        // ------------------------------------------------------------------ fake

        private sealed class FakeGateway : IGuildExpeditionGateway
        {
            public string ErrorCode;
            public bool Fail, Throw, ReturnNull;
            public int ConsumeCalls, SubmitCalls, ClaimCalls;

            public Task<GuildExpeditionAttemptResult> ConsumeAttemptAsync(CancellationToken ct)
            {
                ConsumeCalls++;
                if (Throw) throw new InvalidOperationException("boom: internal detail");
                if (ReturnNull) return Task.FromResult<GuildExpeditionAttemptResult>(null);
                return Task.FromResult(Fail
                    ? new GuildExpeditionAttemptResult { success = false, errorCode = ErrorCode }
                    : new GuildExpeditionAttemptResult { success = true, remaining = 2 });
            }

            public Task<GuildExpeditionObjectiveResult> SubmitObjectiveResultAsync(string objectiveId, CancellationToken ct)
            {
                SubmitCalls++;
                if (Throw) throw new InvalidOperationException("boom: internal detail");
                if (ReturnNull) return Task.FromResult<GuildExpeditionObjectiveResult>(null);
                return Task.FromResult(Fail
                    ? new GuildExpeditionObjectiveResult { success = false, errorCode = ErrorCode }
                    : new GuildExpeditionObjectiveResult { success = true, pointsAwarded = 40, totalPoints = 40, weekKey = "2026-W39" });
            }

            public Task<GuildExpeditionMilestoneResult> ClaimMilestoneAsync(int threshold, CancellationToken ct)
            {
                ClaimCalls++;
                if (Throw) throw new InvalidOperationException("boom: internal detail");
                if (ReturnNull) return Task.FromResult<GuildExpeditionMilestoneResult>(null);
                return Task.FromResult(Fail
                    ? new GuildExpeditionMilestoneResult { success = false, errorCode = ErrorCode }
                    : new GuildExpeditionMilestoneResult { success = true, threshold = threshold, guildContributionGranted = 25 });
            }
        }
    }
}
