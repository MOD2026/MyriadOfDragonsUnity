using System;
using System.Collections;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Play Mode teardown: Destroy() is deferred to the end of the frame, so a screen that is rebuilt or
    /// closed must hide its old canvas immediately - otherwise two same-named canvases (two backdrops,
    /// two sets of controls, a full-screen raycast dimmer) coexist for a frame. EditMode cannot see this
    /// (DestroyImmediate is synchronous there), so it is pinned here.
    /// </summary>
    public class MetagameCanvasTeardownPlayModeTests
    {
        private string _scratchSaveDir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDCanvasTeardown_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            _host = new GameObject("CanvasTeardownHost");
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) UnityEngine.Object.Destroy(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private static Canvas[] Live(string name) =>
            UnityEngine.Object.FindObjectsOfType<Canvas>()
                .Where(c => c != null && c.name == name && c.gameObject.activeInHierarchy).ToArray();

        private static Button Back(GameObject canvas) =>
            canvas.GetComponentsInChildren<Button>(true).First(b => b.name == "Btn_Back");

        // -------------------------------------------------------------- Guild Hall

        [UnityTest]
        public IEnumerator GuildHall_Rebuild_NeverLeavesTwoLiveCanvasesInTheSameFrame()
        {
            var presenter = _host.AddComponent<GuildHallEntryPresenter>();
            presenter.Initialize(null);
            GameObject first = presenter.CanvasObjectForTests;

            presenter.Initialize(null); // rebuild: the old canvas' Destroy() is only deferred
            Assert.AreEqual(1, Live(GuildHallEntryPresenter.CanvasName).Length, "exactly one live Guild Hall canvas, this very frame");
            Assert.AreNotSame(first, presenter.CanvasObjectForTests);
            Assert.IsFalse(first.activeSelf, "the replaced canvas is hidden immediately (its raycast dimmer with it)");

            yield return null;
            Assert.IsTrue(first == null, "and it is destroyed by the next frame");
            Assert.AreEqual(1, Live(GuildHallEntryPresenter.CanvasName).Length);
        }

        [UnityTest]
        public IEnumerator GuildHall_Back_HidesTheCanvasBeforeTheCallbackRuns_AndRunsItOnce()
        {
            int calls = 0;
            bool liveInsideCallback = true;
            var presenter = _host.AddComponent<GuildHallEntryPresenter>();
            presenter.Initialize(() =>
            {
                calls++;
                liveInsideCallback = Live(GuildHallEntryPresenter.CanvasName).Length > 0;
            });

            Back(presenter.CanvasObjectForTests).onClick.Invoke();
            Assert.AreEqual(1, calls);
            Assert.IsFalse(liveInsideCallback, "the caller sees the screen underneath, not a still-live popup");
            Assert.IsNull(presenter.CanvasObjectForTests);
            yield return null;
            Assert.AreEqual(0, Live(GuildHallEntryPresenter.CanvasName).Length);
        }

        [UnityTest]
        public IEnumerator GuildHall_Teardown_IsIdempotent_AndLeavesNoStaleUi()
        {
            var presenter = _host.AddComponent<GuildHallEntryPresenter>();
            presenter.Initialize(null);
            presenter.TeardownUI();
            presenter.TeardownUI();
            Assert.AreEqual(0, Live(GuildHallEntryPresenter.CanvasName).Length);
            Assert.IsNull(presenter.StatusTextForTests);
            yield return null;
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == GuildHallEntryPresenter.CanvasName));
        }

        // -------------------------------------------------------------- Daily Login / Quests

        [UnityTest]
        public IEnumerator DailyLogin_Rebuild_NeverLeavesTwoLiveCanvasesInTheSameFrame()
        {
            var presenter = _host.AddComponent<DailyLoginQuestsPresenter>();
            presenter.Initialize(onBackToHome: null);
            GameObject first = presenter.CanvasObjectForTests;

            presenter.Initialize(onBackToHome: null);
            Assert.AreEqual(1, Live(DailyLoginQuestsPresenter.CanvasName).Length, "exactly one live Daily Login canvas, this very frame");
            Assert.IsTrue(first == null || !first.activeSelf, "the replaced canvas is gone or hidden");

            yield return null;
            Assert.IsTrue(first == null);
            Assert.AreEqual(1, Live(DailyLoginQuestsPresenter.CanvasName).Length);
        }

        [UnityTest]
        public IEnumerator DailyLogin_Teardown_HidesImmediately_AndIsIdempotent()
        {
            var presenter = _host.AddComponent<DailyLoginQuestsPresenter>();
            presenter.Initialize(onBackToHome: null);
            presenter.TeardownUI();
            presenter.TeardownUI();
            Assert.AreEqual(0, Live(DailyLoginQuestsPresenter.CanvasName).Length, "no live canvas the same frame");
            Assert.IsNull(presenter.CanvasObjectForTests);
            yield return null;
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == DailyLoginQuestsPresenter.CanvasName));
        }
    }
}
