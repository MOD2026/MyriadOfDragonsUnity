using System;
using System.Collections;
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
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Guild Expedition, Play Mode: Destroy() is deferred to the end of the frame, so a rebuild/teardown
    /// must hide the outgoing canvas at once (one live canvas after rebuild, none after teardown, no
    /// stale raycast layer), Back fires once, reopen makes exactly one, and a Back that was mid-fade when
    /// its screen was rebuilt must not tear down or call back for the replacement.
    /// </summary>
    public class GuildExpeditionCanvasLifecyclePlayModeTests
    {
        private string _scratchSaveDir;
        private GameObject _host;
        private bool _reduceBefore;

        [SetUp]
        public void SetUp()
        {
            _reduceBefore = MotionPolicy.ReduceMotion;
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDGuildExpPlay_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            _host = new GameObject("GuildExpPlayHost");
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceBefore;
            if (_host != null) UnityEngine.Object.Destroy(_host);
            GameObject leftover = GameObject.Find(GuildExpeditionPresenter.CanvasName);
            if (leftover != null) UnityEngine.Object.Destroy(leftover);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private GuildExpeditionPresenter Open(Action onBack = null)
        {
            var p = _host.GetComponent<GuildExpeditionPresenter>() ?? _host.AddComponent<GuildExpeditionPresenter>();
            p.Initialize(onBack, new NullGateway());
            return p;
        }

        private static Canvas[] Live() =>
            UnityEngine.Object.FindObjectsOfType<Canvas>()
                .Where(c => c != null && c.name == GuildExpeditionPresenter.CanvasName && c.gameObject.activeInHierarchy).ToArray();

        private static int LiveRaycastGraphics() =>
            UnityEngine.Object.FindObjectsOfType<Graphic>()
                .Count(g => g != null && g.raycastTarget && g.gameObject.activeInHierarchy
                            && g.canvas != null && g.canvas.rootCanvas.name == GuildExpeditionPresenter.CanvasName);

        [UnityTest]
        public IEnumerator Rebuild_LeavesExactlyOneLiveCanvas_ThisVeryFrame()
        {
            GuildExpeditionPresenter p = Open();
            GameObject first = p.CanvasObjectForTests;
            int raycastsOne = LiveRaycastGraphics();

            Open();
            Assert.AreEqual(1, Live().Length, "one live canvas immediately, not after the deferred Destroy");
            Assert.AreNotSame(first, p.CanvasObjectForTests);
            Assert.IsFalse(first.activeSelf, "the outgoing canvas is hidden at once");
            Assert.AreEqual(raycastsOne, LiveRaycastGraphics(), "no second set of raycast targets");

            yield return null;
            Assert.IsTrue(first == null);
            Assert.AreEqual(1, Live().Length);
        }

        [UnityTest]
        public IEnumerator Teardown_LeavesZeroLiveCanvases_NoStaleBlocker_AndClearsReferences()
        {
            GuildExpeditionPresenter p = Open();
            Assert.Greater(LiveRaycastGraphics(), 0, "setup: the built screen has live controls");

            p.TeardownUI();
            Assert.AreEqual(0, Live().Length, "zero live canvases the same frame");
            Assert.AreEqual(0, LiveRaycastGraphics(), "no stale raycast blocker");
            Assert.IsFalse(p.HoldsScreenReferencesForTests);
            Assert.IsNull(p.CanvasObjectForTests);

            p.TeardownUI(); // idempotent
            yield return null;
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == GuildExpeditionPresenter.CanvasName));
            Assert.AreEqual(0, LiveRaycastGraphics());
        }

        [UnityTest]
        public IEnumerator Back_FiresOnce_AndLeavesNoLiveCanvas()
        {
            MotionPolicy.ReduceMotion = false;
            int calls = 0;
            bool liveInsideCallback = true;
            GuildExpeditionPresenter p = Open(() =>
            {
                calls++;
                liveInsideCallback = Live().Length > 0;
            });
            yield return p.WaitForOpenTransitionForTests().AsCoroutine();

            Task back = p.PressBackForTests();
            yield return back.AsCoroutine();

            Assert.AreEqual(1, calls, "Back fires exactly once");
            Assert.IsFalse(liveInsideCallback, "the caller sees the screen underneath, not a still-live popup");
            yield return null;
            Assert.AreEqual(0, Live().Length);
            Assert.IsFalse(p.HoldsScreenReferencesForTests);
        }

        [UnityTest]
        public IEnumerator Reopen_AfterTeardown_CreatesExactlyOneCanvas()
        {
            GuildExpeditionPresenter p = Open();
            p.TeardownUI();
            Assert.AreEqual(0, Live().Length);

            p = Open();
            Assert.AreEqual(1, Live().Length, "reopen makes exactly one canvas");
            yield return null;
            Assert.AreEqual(1, Live().Length);
        }

        [UnityTest]
        public IEnumerator BackMidFade_ThenRebuild_NeverClosesOrCallsBackForTheReplacement()
        {
            MotionPolicy.ReduceMotion = false;
            int oldCalls = 0;
            GuildExpeditionPresenter p = Open(() => oldCalls++);
            yield return p.WaitForOpenTransitionForTests().AsCoroutine();

            Task back = p.PressBackForTests(); // starts the fade-out
            int newCalls = 0;
            p = Open(() => newCalls++); // screen rebuilt while that Back is still fading
            yield return back.AsCoroutine();
            yield return null;

            Assert.AreEqual(0, oldCalls, "the stale Back does not fire its callback");
            Assert.AreEqual(0, newCalls, "nor the replacement's");
            Assert.AreEqual(1, Live().Length, "the replacement canvas is still up");
            Assert.IsNotNull(p.CanvasObjectForTests);
        }

        [UnityTest]
        public IEnumerator StaleCompletion_AfterRebuild_NeverChangesTheReplacementsBusyState()
        {
            var oldGateway = new HeldGateway();
            var p = _host.AddComponent<GuildExpeditionPresenter>();
            p.Initialize(null, oldGateway);
            Task<GuildExpeditionAttemptResult> oldRequest = p.ConsumeAttemptForTests();
            Assert.IsTrue(p.BusyForTests, "the first screen has a request in flight");

            var newGateway = new HeldGateway();
            p.Initialize(null, newGateway); // rebuild while the old request is still pending
            Assert.IsFalse(p.BusyForTests, "the replacement starts un-busy");

            Task<GuildExpeditionAttemptResult> newRequest = p.ConsumeAttemptForTests();
            Assert.IsTrue(p.BusyForTests, "the replacement's own request is in flight");
            Assert.AreNotEqual("BUSY", newRequest.IsCompleted ? newRequest.Result.errorCode : null, "not blocked by the stale request");

            // The OLD request finally completes: it must not clear the replacement's busy flag,
            // nor write into the replacement's status.
            string statusBefore = p.StatusTextForTests;
            oldGateway.Consume.SetResult(new GuildExpeditionAttemptResult { success = true, remaining = 9 });
            yield return oldRequest.AsCoroutine();
            yield return null;
            Assert.IsTrue(p.BusyForTests, "stale completion left the replacement's busy state unchanged");
            Assert.AreEqual(statusBefore, p.StatusTextForTests, "and did not write into its status");

            // A second tap while the replacement is genuinely busy is still refused.
            Task<GuildExpeditionAttemptResult> refused = p.ConsumeAttemptForTests();
            yield return refused.AsCoroutine();
            Assert.AreEqual("BUSY", refused.Result.errorCode);

            // The replacement's own completion releases it.
            newGateway.Consume.SetResult(new GuildExpeditionAttemptResult { success = true, remaining = 1 });
            yield return newRequest.AsCoroutine();
            yield return null;
            Assert.IsFalse(p.BusyForTests, "the replacement's own completion clears its own flag");
        }

        [UnityTest]
        public IEnumerator SameScreenCompletion_StillClearsBusy_AndAllowsTheNextRequest()
        {
            var gateway = new HeldGateway();
            var p = _host.AddComponent<GuildExpeditionPresenter>();
            p.Initialize(null, gateway);
            Task<GuildExpeditionAttemptResult> request = p.ConsumeAttemptForTests();
            Assert.IsTrue(p.BusyForTests);

            gateway.Consume.SetResult(new GuildExpeditionAttemptResult { success = true, remaining = 2 });
            yield return request.AsCoroutine();
            yield return null;
            Assert.IsFalse(p.BusyForTests, "unchanged behavior for the screen that started the request");
        }

        [UnityTest]
        public IEnumerator StaleCompletion_WithARequestAwareGateway_NeverChangesTheReplacementsBusyStateOrStatus()
        {
            var oldGateway = new HeldRequestGateway();
            var p = _host.AddComponent<GuildExpeditionPresenter>();
            p.Initialize(null, oldGateway);
            Task<GuildExpeditionAttemptResult> oldRequest = p.ConsumeAttemptForTests();
            Assert.IsTrue(p.BusyForTests);
            Assert.IsNotNull(oldGateway.LastOptions.RequestId, "the request-aware path carries a request id");

            var newGateway = new HeldRequestGateway();
            p.Initialize(null, newGateway); // rebuilt against a different request context
            Assert.IsFalse(p.BusyForTests);
            Task<GuildExpeditionAttemptResult> newRequest = p.ConsumeAttemptForTests();
            Assert.IsTrue(p.BusyForTests);
            string statusBefore = p.StatusTextForTests;

            oldGateway.Consume.SetResult(new GuildExpeditionAttemptResult { success = true, remaining = 9 });
            yield return oldRequest.AsCoroutine();
            yield return null;
            Assert.IsTrue(p.BusyForTests, "the stale completion left the replacement's busy state unchanged");
            Assert.AreEqual(statusBefore, p.StatusTextForTests, "and did not write into its status");

            newGateway.Consume.SetResult(new GuildExpeditionAttemptResult { success = true, remaining = 1 });
            yield return newRequest.AsCoroutine();
            yield return null;
            Assert.IsFalse(p.BusyForTests);
        }

        private sealed class HeldRequestGateway : IGuildExpeditionRequestGateway
        {
            public readonly TaskCompletionSource<GuildExpeditionAttemptResult> Consume =
                new TaskCompletionSource<GuildExpeditionAttemptResult>();
            public GuildExpeditionRequestOptions LastOptions;

            public Task<GuildExpeditionAttemptResult> ConsumeAttemptAsync(CancellationToken ct) => Consume.Task;

            public Task<GuildExpeditionAttemptResult> ConsumeAttemptAsync(GuildExpeditionRequestOptions options, CancellationToken ct)
            {
                LastOptions = options;
                return Consume.Task;
            }

            public Task<GuildExpeditionObjectiveResult> SubmitObjectiveResultAsync(string objectiveId, CancellationToken ct) =>
                Task.FromResult(new GuildExpeditionObjectiveResult { success = true });

            public Task<GuildExpeditionObjectiveResult> SubmitObjectiveResultAsync(string objectiveId, GuildExpeditionRequestOptions options, CancellationToken ct) =>
                Task.FromResult(new GuildExpeditionObjectiveResult { success = true });

            public Task<GuildExpeditionMilestoneResult> ClaimMilestoneAsync(int threshold, CancellationToken ct) =>
                Task.FromResult(new GuildExpeditionMilestoneResult { success = true });

            public Task<GuildExpeditionMilestoneResult> ClaimMilestoneAsync(int threshold, GuildExpeditionRequestOptions options, CancellationToken ct) =>
                Task.FromResult(new GuildExpeditionMilestoneResult { success = true });
        }

        private sealed class HeldGateway : IGuildExpeditionGateway
        {
            public readonly TaskCompletionSource<GuildExpeditionAttemptResult> Consume =
                new TaskCompletionSource<GuildExpeditionAttemptResult>();

            public Task<GuildExpeditionAttemptResult> ConsumeAttemptAsync(CancellationToken ct) => Consume.Task;

            public Task<GuildExpeditionObjectiveResult> SubmitObjectiveResultAsync(string objectiveId, CancellationToken ct) =>
                Task.FromResult(new GuildExpeditionObjectiveResult { success = true });

            public Task<GuildExpeditionMilestoneResult> ClaimMilestoneAsync(int threshold, CancellationToken ct) =>
                Task.FromResult(new GuildExpeditionMilestoneResult { success = true });
        }

        private sealed class NullGateway : IGuildExpeditionGateway
        {
            public Task<GuildExpeditionAttemptResult> ConsumeAttemptAsync(CancellationToken ct) =>
                Task.FromResult(new GuildExpeditionAttemptResult { success = true });

            public Task<GuildExpeditionObjectiveResult> SubmitObjectiveResultAsync(string objectiveId, CancellationToken ct) =>
                Task.FromResult(new GuildExpeditionObjectiveResult { success = true });

            public Task<GuildExpeditionMilestoneResult> ClaimMilestoneAsync(int threshold, CancellationToken ct) =>
                Task.FromResult(new GuildExpeditionMilestoneResult { success = true });
        }
    }

    internal static class TaskCoroutineExtensions
    {
        public static IEnumerator AsCoroutine(this Task task)
        {
            while (!task.IsCompleted) yield return null;
        }
    }
}
