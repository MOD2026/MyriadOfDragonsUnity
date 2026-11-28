using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Permit Week Key: once this week's permit is claimed the CLAIM control is gated and dimmed
    /// (label, status copy, Refresh and Back untouched), art never takes taps and never overlaps a
    /// control, and a status/claim started for an earlier screen can never write into - or release
    /// the busy flag of - the screen that replaced it.
    /// </summary>
    public class PermitWeekKeyStateLifecycleTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDPermitState_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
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
            if (Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private PermitWeekKeyPresenter Open(IPermitWeekKeyGateway gateway, Action onBack = null)
        {
            var go = new GameObject("PermitStateHarness");
            _spawned.Add(go);
            var presenter = go.AddComponent<PermitWeekKeyPresenter>();
            presenter.Initialize(onBack, gateway);
            return presenter;
        }

        private static IEnumerator Pump(Func<bool> until, int frames = 60)
        {
            for (int i = 0; i < frames && !until(); i++) yield return null;
        }

        private static int Count(Transform canvas, string name) => canvas.Cast<Transform>().Count(t => t.name == name);

        private static Button Control(PermitWeekKeyPresenter p, string path) =>
            p.CanvasObjectForTests.transform.Find(path).GetComponent<Button>();

        // ------------------------------------------------------------ claimed state

        [UnityTest]
        public IEnumerator Unclaimed_ClaimIsLiveAndUndimmed()
        {
            PermitWeekKeyPresenter p = Open(new StubGateway { Status = new PermitStatusResult { currentWeekKey = "W1", claimedThisWeek = false } });
            yield return Pump(() => p.StatusTextForTests != null && p.StatusTextForTests.Contains("unclaimed"));
            Assert.IsTrue(p.ClaimInteractableForTests);
            Assert.IsFalse(p.ClaimDimmedForTests);
        }

        [UnityTest]
        public IEnumerator AlreadyClaimedThisWeek_GatesAndDimsClaim_KeepsCopyRefreshAndBack()
        {
            bool wentBack = false;
            PermitWeekKeyPresenter p = Open(
                new StubGateway { Status = new PermitStatusResult { currentWeekKey = "W1", claimedThisWeek = true, balance = 3 } },
                () => wentBack = true);
            yield return Pump(() => p.StatusTextForTests != null && p.StatusTextForTests.Contains("· claimed"));

            Assert.IsFalse(p.ClaimInteractableForTests, "nothing left to claim this week");
            Assert.IsTrue(p.ClaimDimmedForTests, "and it must not look tappable");
            Assert.AreEqual("CLAIM WEEKLY", Control(p, "PermitPanel/Btn_ClaimWeekly").GetComponentInChildren<Text>().text, "copy unchanged");
            Assert.IsTrue(Control(p, "PermitPanel/Btn_RefreshStatus").interactable);
            Control(p, "PermitWeekKeyHeader/Btn_Back").onClick.Invoke();
            Assert.IsTrue(wentBack);
        }

        [UnityTest]
        public IEnumerator SuccessfulClaim_GatesAndDimsClaim_AndStatusReportsIt()
        {
            var gw = new StubGateway
            {
                Status = new PermitStatusResult { currentWeekKey = "W1", claimedThisWeek = false },
                Claim = new PermitClaimResult { success = true, granted = 4, balance = 7, weekKey = "W1" },
            };
            PermitWeekKeyPresenter p = Open(gw);
            yield return Pump(() => p.ClaimInteractableForTests && !p.BusyForTests);

            Task<PermitClaimResult> claim = p.ClaimWeeklyForTests();
            yield return Pump(() => claim.IsCompleted && !p.ClaimInteractableForTests);
            Assert.IsFalse(p.ClaimInteractableForTests);
            Assert.IsTrue(p.ClaimDimmedForTests);
            StringAssert.Contains("Granted 4", p.StatusTextForTests);
        }

        [UnityTest]
        public IEnumerator AlreadyClaimedReply_GatesAndDimsClaim()
        {
            var gw = new StubGateway
            {
                Status = new PermitStatusResult { currentWeekKey = "W1", claimedThisWeek = false },
                Claim = new PermitClaimResult { alreadyClaimed = true, balance = 7, weekKey = "W1" },
            };
            PermitWeekKeyPresenter p = Open(gw);
            yield return Pump(() => p.ClaimInteractableForTests && !p.BusyForTests);

            Task<PermitClaimResult> claim = p.ClaimWeeklyForTests();
            yield return Pump(() => claim.IsCompleted && !p.ClaimInteractableForTests);
            Assert.IsFalse(p.ClaimInteractableForTests);
            Assert.IsTrue(p.ClaimDimmedForTests);
            StringAssert.Contains("Already claimed", p.StatusTextForTests);
        }

        [UnityTest]
        public IEnumerator Details_NeverShowsDeveloperDiagnostics_OnStatusClaimOrError()
        {
            var gw = new StubGateway
            {
                Status = new PermitStatusResult { currentWeekKey = "W1", claimedThisWeek = false, balance = 3, weeklyRate = 2, hoardCap = 8 },
                Claim = new PermitClaimResult { success = true, granted = 4, balance = 7, weekKey = "W1" },
            };
            PermitWeekKeyPresenter p = Open(gw);
            yield return Pump(() => p.ClaimInteractableForTests && !p.BusyForTests);
            Text details = p.CanvasObjectForTests.transform.Find("PermitPanel/Details").GetComponent<Text>();
            Assert.AreEqual(PermitWeekKeyPresenter.ApprovedDetailsCopy, details.text, "Status shows the approved copy, not a field dump.");

            Task<PermitClaimResult> claim = p.ClaimWeeklyForTests();
            yield return Pump(() => claim.IsCompleted && !p.ClaimInteractableForTests);
            Assert.AreEqual(PermitWeekKeyPresenter.ApprovedDetailsCopy, details.text);
            foreach (string dev in new[] { "activityId", "errorCode", "weeklyRate", "currentWeekKey", "claimedThisWeek", "ClaimWeekly", "success=" })
            {
                StringAssert.DoesNotContain(dev, details.text);
                StringAssert.DoesNotContain(dev, p.StatusTextForTests);
            }
        }

        [UnityTest]
        public IEnumerator StatusError_LeavesClaimLive_SoTheFailureCanBeRetried()
        {
            PermitWeekKeyPresenter p = Open(new StubGateway { Status = new PermitStatusResult { errorCode = "UNAVAILABLE" } });
            yield return Pump(() => p.StatusTextForTests != null && p.StatusTextForTests.Contains("Status error"));
            StringAssert.DoesNotContain("UNAVAILABLE", p.StatusTextForTests, "Error codes are developer diagnostics, not player copy.");
            Assert.IsTrue(p.ClaimInteractableForTests);
            Assert.IsFalse(p.ClaimDimmedForTests);
        }

        // ------------------------------------------------------------ raycast + geometry

        [Test]
        public void Art_IsNonRaycast_BoundOnce_AndSitsBelowEveryControl()
        {
            PermitWeekKeyPresenter p = Open(new StubGateway());
            Transform canvas = p.CanvasObjectForTests.transform;

            foreach (string art in new[] { "BackgroundBacking", "Background", RuntimeBackdropLibrary.BackdropLayerName })
            {
                Assert.AreEqual(1, Count(canvas, art), art + " exists exactly once");
                Assert.IsFalse(canvas.Find(art).GetComponent<Image>().raycastTarget, art + " never takes taps");
            }
            Assert.IsFalse(canvas.Find("PermitPanel/PermitStateIcon").GetComponent<Image>().raycastTarget);

            Assert.AreEqual(0, Count(canvas, RuntimeBackdropLibrary.AtmosphereLayerName), "no grey atmosphere layer");
            int lastArt = new[] { "BackgroundBacking", "Background", RuntimeBackdropLibrary.BackdropLayerName }
                .Max(n => canvas.Find(n).GetSiblingIndex());
            Assert.Greater(canvas.Find("PermitWeekKeyHeader").GetSiblingIndex(), lastArt);
            Assert.Greater(canvas.Find("PermitPanel").GetSiblingIndex(), lastArt);
        }

        [Test]
        public void Controls_DoNotOverlapEachOtherOrTheStateIcon_AndStayInsideThePanel()
        {
            PermitWeekKeyPresenter p = Open(new StubGateway());
            Canvas.ForceUpdateCanvases();
            Transform canvas = p.CanvasObjectForTests.transform;
            Rect panel = World(canvas.Find("PermitPanel").GetComponent<RectTransform>());
            Rect refresh = World(canvas.Find("PermitPanel/Btn_RefreshStatus").GetComponent<RectTransform>());
            Rect claim = World(canvas.Find("PermitPanel/Btn_ClaimWeekly").GetComponent<RectTransform>());
            Rect icon = World(canvas.Find("PermitPanel/PermitStateIcon").GetComponent<RectTransform>());
            Rect back = World(canvas.Find("PermitWeekKeyHeader/Btn_Back").GetComponent<RectTransform>());

            Assert.IsFalse(refresh.Overlaps(claim), "the two actions never overlap");
            Assert.IsFalse(icon.Overlaps(refresh) || icon.Overlaps(claim), "decorative state icon never covers a control");
            Assert.IsTrue(Contains(panel, refresh) && Contains(panel, claim) && Contains(panel, icon));
            Assert.IsFalse(back.Overlaps(claim) || back.Overlaps(refresh));
        }

        private static Rect World(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            float x0 = c.Min(v => v.x), x1 = c.Max(v => v.x), y0 = c.Min(v => v.y), y1 = c.Max(v => v.y);
            return new Rect(x0, y0, x1 - x0, y1 - y0);
        }

        private static bool Contains(Rect outer, Rect inner) =>
            inner.xMin >= outer.xMin - 0.01f && inner.xMax <= outer.xMax + 0.01f
            && inner.yMin >= outer.yMin - 0.01f && inner.yMax <= outer.yMax + 0.01f;

        // ------------------------------------------------------------ lifecycle

        [Test]
        public void Reopen_LeavesOneCanvas_AndTeardownLeavesNone()
        {
            PermitWeekKeyPresenter p = Open(new StubGateway());
            p.Initialize(null, new StubGateway());
            p.Initialize(null, new StubGateway());
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == PermitWeekKeyPresenter.CanvasName));

            p.TeardownUI();
            p.TeardownUI(); // idempotent
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == PermitWeekKeyPresenter.CanvasName));
            Assert.IsFalse(p.ClaimInteractableForTests, "no stale control after teardown");
        }

        [UnityTest]
        public IEnumerator StaleStatusFromAnEarlierScreen_NeverWritesIntoTheReopenedOne()
        {
            var stale = new StubGateway { Hold = new TaskCompletionSource<PermitStatusResult>() };
            PermitWeekKeyPresenter p = Open(stale);
            Assert.IsTrue(p.BusyForTests, "first screen is waiting on its status");

            var fresh = new StubGateway { Status = new PermitStatusResult { currentWeekKey = "W2", claimedThisWeek = false, balance = 9 } };
            p.Initialize(null, fresh);
            yield return Pump(() => p.StatusTextForTests != null && p.StatusTextForTests.Contains("W2"));
            string before = p.StatusTextForTests;
            StringAssert.Contains("W2", before, "the reopened screen loaded its own status");
            Assert.IsFalse(p.BusyForTests);

            // The earlier screen's status finally arrives - claimed. It must be ignored entirely.
            stale.Hold.SetResult(new PermitStatusResult { currentWeekKey = "W1", claimedThisWeek = true });
            yield return null;
            yield return null;
            Assert.AreEqual(before, p.StatusTextForTests, "stale result never overwrites the new status");
            Assert.IsTrue(p.ClaimInteractableForTests, "nor does it gate the new screen's claim");
            Assert.IsFalse(p.BusyForTests, "nor does it flip the busy flag");
        }

        [UnityTest]
        public IEnumerator StatusArrivingAfterTeardown_IsInert()
        {
            var hold = new StubGateway { Hold = new TaskCompletionSource<PermitStatusResult>() };
            PermitWeekKeyPresenter p = Open(hold);
            p.TeardownUI();

            hold.Hold.SetResult(new PermitStatusResult { currentWeekKey = "W1", claimedThisWeek = true });
            yield return null;
            yield return null;
            Assert.IsNull(p.CanvasObjectForTests);
            Assert.IsFalse(p.ClaimInteractableForTests);
        }

        private sealed class StubGateway : IPermitWeekKeyGateway
        {
            public PermitStatusResult Status = new PermitStatusResult { currentWeekKey = "W0" };
            public PermitClaimResult Claim = new PermitClaimResult { success = true, weekKey = "W0" };
            public TaskCompletionSource<PermitStatusResult> Hold;

            public Task<PermitStatusResult> GetStatusAsync(string activityId, CancellationToken cancellationToken) =>
                Hold != null ? Hold.Task : Task.FromResult(Status);

            public Task<PermitClaimResult> ClaimWeeklyAsync(string activityId, CancellationToken cancellationToken) =>
                Task.FromResult(Claim);
        }
    }
}
