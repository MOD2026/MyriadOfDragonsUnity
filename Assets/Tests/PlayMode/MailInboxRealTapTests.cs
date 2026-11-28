using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.TestTools;

namespace MyriadOfDragons.Tests
{
    /// <summary>MS-CC11-053: real Button.onClick/Back-path coverage for MailInboxPresenter wired to
    /// the approved beta Mail client (FetchMailInbox/FetchMailDetail/MarkMailRead - BE c2e7831b).
    /// A fake IMailGateway stands in for the real deployed one, same pattern as every other
    /// Cc10FrontierClient test this session; the presenter's own production entry
    /// (MailInboxPresenter.Initialize) is exercised unchanged.</summary>
    public sealed class MailInboxRealTapTests
    {
        private sealed class FakeGateway : IMailGateway
        {
            public Func<string, Dictionary<string, object>, object> Handler;
            public readonly List<string> Calls = new List<string>();

            public async Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct)
                where T : MailResult
            {
                Calls.Add(endpoint);
                // A real network call never resolves on the same synchronous frame as the tap that
                // triggered it - a genuine yield here is what lets a real fast double-tap test
                // actually land its second tap while the first is still in flight, instead of the
                // first one running start-to-finish before the second Invoke() even happens.
                await Task.Yield();
                object r = Handler(endpoint, request);
                if (r is Exception ex) throw ex;
                return (T)r;
            }
        }

        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private async Task<(MailInboxPresenter presenter, MailClient client, FakeGateway gateway)> Open(
            Func<string, Dictionary<string, object>, object> handler)
        {
            var gw = new FakeGateway { Handler = handler };
            var client = new MailClient(gw);
            var go = new GameObject("MailRealTapHost");
            _spawned.Add(go);
            var presenter = go.AddComponent<MailInboxPresenter>();
            presenter.Initialize(onBack: () => { }, clientOrNull: client);
            // Initialize's own real refresh is fire-and-forget (matching every other real
            // production Open entry point in this project); await one explicit, real refresh here
            // so the test's own assertions see the settled state, not a mid-flight one.
            await client.RefreshInboxAsync();
            return (presenter, client, gw);
        }

        private static MailSummaryDto Msg(string id, string subject, bool read = false) => new MailSummaryDto
        { messageId = id, kind = "System", subject = subject, createdUtcMs = 1_000_000, expiresUtcMs = 2_000_000, read = read };

        // ---- FetchMailInbox, unread count, empty/offline/loading states ---------------------

        [Test]
        public async Task RealInbox_RendersRealSubjects_AndTheRealUnreadCount()
        {
            var (p, _, _) = await Open((e, r) => e == MailEndpoints.FetchMailInbox
                ? new FetchMailInboxResult { success = true, messages = new[] { Msg("m1", "Welcome"), Msg("m2", "Update", read: true) }, unreadCount = 1 }
                : new MailResult { success = true });

            StringAssert.Contains("1 unread", p.StatusTextForTests, "The real, server-reported unread count is shown - never counted locally.");
            Transform canvas = p.CanvasObjectForTests.transform;
            StringAssert.Contains("Welcome", canvas.Find("MessageList/MailRow_0/Subject").GetComponent<Text>().text);
            StringAssert.Contains("Update", canvas.Find("MessageList/MailRow_1/Subject").GetComponent<Text>().text);
        }

        [Test]
        public async Task RealInbox_Empty_ShowsEmptyState_NeverAFabricatedMessage()
        {
            var (p, client, _) = await Open((e, r) => e == MailEndpoints.FetchMailInbox
                ? new FetchMailInboxResult { success = true, messages = Array.Empty<MailSummaryDto>(), unreadCount = 0 }
                : new MailResult { success = true });

            Transform canvas = p.CanvasObjectForTests.transform;
            StringAssert.Contains("Empty inbox", canvas.Find("MessageList/MailRow_0/Subject").GetComponent<Text>().text);
            Assert.AreEqual(MailInboxOpenValues.PlayerStatus, p.StatusTextForTests);
        }

        [Test]
        public async Task RealInbox_Offline_ShowsOfflineNotice_NeverAStaleInboxPresentedAsCurrent()
        {
            // A real transport failure (not just a malformed/null response) is what actually sets
            // Connection to Offline - MailClient.RefreshInboxAsync's own catch block.
            var (p, client, _) = await Open((e, r) => new InvalidOperationException("no network"));

            Assert.AreEqual(Cc10Connection.Offline, client.Connection);
            Assert.AreEqual(MailCopy.Offline, p.StatusTextForTests);
        }

        // ---- Real Button.onClick: row tap -> FetchMailDetail -> MarkMailRead ------------------

        [Test]
        public async Task RealTapOnAnUnreadRow_FetchesTheRealDetail_AndMarksItReadExactlyOnce()
        {
            int markCalls = 0;
            var (p, client, gw) = await Open((e, r) =>
            {
                if (e == MailEndpoints.FetchMailInbox)
                    return new FetchMailInboxResult { success = true, messages = new[] { Msg("m1", "Welcome") }, unreadCount = 1 };
                if (e == MailEndpoints.FetchMailDetail)
                    return new FetchMailDetailResult { success = true, message = new MailDetailDto { messageId = "m1", subject = "Welcome", body = "Hello there." } };
                if (e == MailEndpoints.MarkMailRead)
                {
                    markCalls++;
                    return new MarkMailReadResult { success = true, messageId = "m1", alreadyRead = false };
                }
                return new MailResult { success = true };
            });

            Button row0 = p.CanvasObjectForTests.transform.Find("MessageList/MailRow_0").GetComponent<Button>();
            Assert.IsTrue(row0.interactable, "A real message makes its real row interactable.");
            row0.onClick.Invoke();
            await Task.Delay(30);

            StringAssert.Contains("Hello there.", p.DetailBodyTextForTests, "A real tap fetches and shows the real message body.");
            Assert.AreEqual(1, markCalls, "The real Mark Read command was sent exactly once for a real unread message.");
            Assert.IsTrue(gw.Calls.Contains(MailEndpoints.FetchMailDetail));
        }

        [Test]
        public async Task RealTapOnAnAlreadyReadRow_FetchesDetail_NeverCallsMarkReadAgain()
        {
            int markCalls = 0;
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == MailEndpoints.FetchMailInbox)
                    return new FetchMailInboxResult { success = true, messages = new[] { Msg("m1", "Welcome", read: true) }, unreadCount = 0 };
                if (e == MailEndpoints.FetchMailDetail)
                    return new FetchMailDetailResult { success = true, message = new MailDetailDto { messageId = "m1", subject = "Welcome", body = "Hello again." } };
                if (e == MailEndpoints.MarkMailRead) { markCalls++; return new MarkMailReadResult { success = true, messageId = "m1" }; }
                return new MailResult { success = true };
            });

            Button row0 = p.CanvasObjectForTests.transform.Find("MessageList/MailRow_0").GetComponent<Button>();
            row0.onClick.Invoke();
            await Task.Delay(30);

            StringAssert.Contains("Hello again.", p.DetailBodyTextForTests);
            Assert.AreEqual(0, markCalls, "An already-read message is never re-marked - duplicate-read prevention.");
        }

        [Test]
        public async Task RealDoubleTapOnTheSameUnreadRow_MarksItReadOnlyOnce()
        {
            int markCalls = 0;
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == MailEndpoints.FetchMailInbox)
                    return new FetchMailInboxResult { success = true, messages = new[] { Msg("m1", "Welcome") }, unreadCount = 1 };
                if (e == MailEndpoints.FetchMailDetail)
                    return new FetchMailDetailResult { success = true, message = new MailDetailDto { messageId = "m1", subject = "Welcome", body = "Hi." } };
                if (e == MailEndpoints.MarkMailRead) { markCalls++; return new MarkMailReadResult { success = true, messageId = "m1" }; }
                return new MailResult { success = true };
            });

            Button row0 = p.CanvasObjectForTests.transform.Find("MessageList/MailRow_0").GetComponent<Button>();
            row0.onClick.Invoke();
            row0.onClick.Invoke(); // a real, fast double-tap while the first fetch/mark is still in flight
            await Task.Delay(30);

            Assert.AreEqual(1, markCalls, "Duplicate-read prevention: a fast repeat tap on the same in-flight message never sends a second Mark Read.");
        }

        [Test]
        public async Task RealTapOnAnExpiredMessage_ShowsTheRealExpiredState_NeverAFabricatedBody()
        {
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == MailEndpoints.FetchMailInbox)
                    return new FetchMailInboxResult { success = true, messages = new[] { Msg("m1", "Old Notice") }, unreadCount = 1 };
                if (e == MailEndpoints.FetchMailDetail)
                    return new FetchMailDetailResult { success = false, errorCode = MailErrors.MailExpired };
                return new MailResult { success = true };
            });

            Button row0 = p.CanvasObjectForTests.transform.Find("MessageList/MailRow_0").GetComponent<Button>();
            row0.onClick.Invoke();
            await Task.Delay(30);

            Assert.AreEqual(MailCopy.MailExpiredMessage, p.DetailBodyTextForTests);
            Assert.AreEqual(MailCopy.MailExpiredMessage, p.StatusTextForTests);
        }

        [Test]
        public async Task RealTapOnAMessage_ServerError_ShowsTheRealErrorMessage()
        {
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == MailEndpoints.FetchMailInbox)
                    return new FetchMailInboxResult { success = true, messages = new[] { Msg("m1", "Notice") }, unreadCount = 1 };
                if (e == MailEndpoints.FetchMailDetail)
                    return new FetchMailDetailResult { success = false, errorCode = MailErrors.StorageUnavailable };
                return new MailResult { success = true };
            });

            Button row0 = p.CanvasObjectForTests.transform.Find("MessageList/MailRow_0").GetComponent<Button>();
            row0.onClick.Invoke();
            await Task.Delay(30);

            Assert.AreEqual(MailCopy.Generic, p.DetailBodyTextForTests, "An unrecognised real server error code still shows real, non-invented copy.");
        }

        // ---- Real Back path -------------------------------------------------------------------

        [UnityTest]
        public IEnumerator RealTapOnBack_ReturnsHome_ThroughTheRealSocialDrawer()
        {
            var home = new GameObject("MailBackHome");
            _spawned.Add(home);
            var presenter = home.AddComponent<HomePagePresenter>();
            presenter.BuildHomePageUIForTests();
            GameObject homeCanvas = presenter.HomeCanvasObjectForTests;

            presenter.OpenSocialDrawerForTests();
            GameObject drawer = presenter.SocialDrawerObjectForTests;
            Assert.IsNotNull(drawer);
            Button mailTab = drawer.transform.Find("TabBar/Dest_MAIL")?.GetComponent<Button>();
            Assert.IsNotNull(mailTab);
            mailTab.onClick.Invoke();
            yield return null;

            GameObject mailCanvas = GameObject.Find(MailInboxPresenter.CanvasName);
            Assert.IsNotNull(mailCanvas, "The real Mail tab opens the real inbox.");
            Button back = mailCanvas.transform.Find("MailInboxHeader/Btn_Back")?.GetComponent<Button>();
            Assert.IsNotNull(back);

            back.onClick.Invoke();
            yield return null;

            Assert.IsTrue(homeCanvas.activeSelf, "A real tap on the real Back control returns to real Home.");
            Assert.IsNull(GameObject.Find(MailInboxPresenter.CanvasName));
        }
    }
}
