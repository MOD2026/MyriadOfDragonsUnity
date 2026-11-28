using System;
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
    /// <summary>Guild Expedition teardown/rebuild bookkeeping in EditMode: one canvas, none after teardown,
    /// references cleared, idempotent, decorative art non-raycast, Back callback fires once. The Play Mode
    /// same-frame guarantees live in GuildExpeditionCanvasLifecyclePlayModeTests.</summary>
    public class GuildExpeditionLifecycleTests
    {
        private string _scratchSaveDir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDGuildExpLife_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            _host = new GameObject("GuildExpLifeHost");
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private GuildExpeditionPresenter Open(Action onBack = null)
        {
            var presenter = _host.GetComponent<GuildExpeditionPresenter>() ?? _host.AddComponent<GuildExpeditionPresenter>();
            presenter.Initialize(onBack, new NullGateway());
            return presenter;
        }

        private static int CanvasCount() =>
            UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == GuildExpeditionPresenter.CanvasName);

        [Test]
        public void Rebuild_AndReopen_NeverDuplicateTheCanvasOrItsBackdrop()
        {
            GuildExpeditionPresenter p = Open();
            Open();
            Open();
            Assert.AreEqual(1, CanvasCount());
            Transform canvas = p.CanvasObjectForTests.transform;
            Assert.AreEqual(1, canvas.Cast<Transform>().Count(t => t.name == "Background"));
            Assert.AreEqual(1, canvas.Cast<Transform>().Count(t => t.name == "BackgroundBacking"));
        }

        [Test]
        public void Teardown_ClearsEveryScreenReference_AndIsIdempotent()
        {
            GuildExpeditionPresenter p = Open();
            Assert.IsTrue(p.HoldsScreenReferencesForTests);
            Assert.IsNotNull(p.StatusTextForTests);

            p.TeardownUI();
            p.TeardownUI();
            Assert.AreEqual(0, CanvasCount());
            Assert.IsNull(p.CanvasObjectForTests);
            Assert.IsNull(p.StatusTextForTests, "no reference into a torn-down canvas");
            Assert.IsFalse(p.HoldsScreenReferencesForTests);
        }

        [Test]
        public void TeardownThenReopen_BuildsAFreshLiveScreen()
        {
            GuildExpeditionPresenter p = Open();
            p.TeardownUI();
            p = Open();
            Assert.AreEqual(1, CanvasCount());
            Assert.IsTrue(p.HoldsScreenReferencesForTests);
            Assert.IsNotNull(p.CanvasObjectForTests.transform.Find("GuildExpeditionHeader/Btn_Back"));
        }

        [Test]
        public void DecorativeArt_IsNonRaycast_AndControlsSitAboveIt()
        {
            GuildExpeditionPresenter p = Open();
            Transform canvas = p.CanvasObjectForTests.transform;
            Assert.IsFalse(canvas.Find("BackgroundBacking").GetComponent<Image>().raycastTarget);
            Assert.IsFalse(canvas.Find("Background").GetComponent<Image>().raycastTarget, "the shell art never takes taps");
            Image headerPlate = canvas.Find("GuildExpeditionHeader").GetComponent<Image>();      // WH-65: the header is a pure container now, so there may be no plate at all
            Assert.IsTrue(headerPlate == null || !headerPlate.raycastTarget);

            int artTop = Math.Max(canvas.Find("BackgroundBacking").GetSiblingIndex(), canvas.Find("Background").GetSiblingIndex());
            Assert.Greater(canvas.Find("ExpeditionPanel").GetSiblingIndex(), artTop);
            Assert.AreEqual(canvas.childCount - 1, canvas.Find("GuildExpeditionHeader").GetSiblingIndex(), "header (with Back) stays last");
        }

        [Test]
        public void Back_RunsTheCallbackOnce_AndClosesTheCanvas()
        {
            int calls = 0;
            GuildExpeditionPresenter p = Open(() => calls++);
            Task back = p.PressBackForTests();
            Assert.IsTrue(back.IsCompleted, "EditMode snaps the fade");
            Assert.AreEqual(1, calls);
            Assert.AreEqual(0, CanvasCount());
            Assert.IsFalse(p.HoldsScreenReferencesForTests);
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
}
