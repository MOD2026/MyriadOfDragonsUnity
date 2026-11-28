using System;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Guild Hall entry and Daily Login/Quests: art never takes taps, only the intended layer
    /// blocks, controls are never covered by later art, and rebuild/teardown leave exactly one (or no)
    /// canvas with no stale references. (The Play Mode same-frame hiding lives in
    /// MetagameCanvasTeardownPlayModeTests.)</summary>
    public class GuildHallDailyLoginCanvasStateTests
    {
        private string _scratchSaveDir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDGuildDailyCanvas_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            _host = new GameObject("GuildDailyCanvasHost");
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

        private static int CanvasCount(string name) =>
            UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == name);

        private static bool IsFullStretch(RectTransform r) => r.anchorMin == Vector2.zero && r.anchorMax == Vector2.one;

        private static Rect World(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            float x0 = c.Min(v => v.x), x1 = c.Max(v => v.x), y0 = c.Min(v => v.y), y1 = c.Max(v => v.y);
            return new Rect(x0, y0, x1 - x0, y1 - y0);
        }

        /// <summary>Sprite/tint art drawn AFTER a button in hierarchy order (so on top of it) that overlaps it
        /// and takes raycasts would intercept the tap.</summary>
        private static string[] RaycastArtOverButtons(GameObject canvas)
        {
            Transform[] order = canvas.GetComponentsInChildren<Transform>(true);
            var index = order.Select((t, i) => (t, i)).ToDictionary(p => p.t, p => p.i);
            var hits = new System.Collections.Generic.List<string>();
            foreach (Button b in canvas.GetComponentsInChildren<Button>(true))
            {
                if (!b.gameObject.activeInHierarchy) continue;
                Rect br = World(b.GetComponent<RectTransform>());
                foreach (Image img in canvas.GetComponentsInChildren<Image>(true))
                {
                    if (!img.raycastTarget || !img.gameObject.activeInHierarchy || img.GetComponent<Button>() != null) continue;
                    if (img.transform.IsChildOf(b.transform) || index[img.transform] <= index[b.transform]) continue;
                    if (World(img.rectTransform).Overlaps(br)) hits.Add(img.name + " over " + b.name);
                }
            }
            return hits.ToArray();
        }

        // ---------------------------------------------------------------- Guild Hall

        [Test]
        public void GuildHall_OnlyTheDimmerBlocks_ArtAndHeaderTakeNoTaps_AndNothingRaycastsOverAControl()
        {
            var presenter = _host.AddComponent<GuildHallEntryPresenter>();
            presenter.Initialize(null);
            Canvas.ForceUpdateCanvases();
            Transform canvas = presenter.CanvasObjectForTests.transform;

            Assert.IsTrue(canvas.Find("Dimmer").GetComponent<Image>().raycastTarget, "the popup dimmer keeps EmpireCanvas from being tapped through");
            Assert.IsFalse(canvas.Find("Background").GetComponent<Image>().raycastTarget);
            Assert.IsFalse(canvas.Find("GuildHallHeader").GetComponent<Image>().raycastTarget);

            string[] fullScreenRaycast = canvas.Cast<Transform>().Select(t => t.GetComponent<Image>())
                .Where(i => i != null && i.raycastTarget && IsFullStretch(i.rectTransform)).Select(i => i.name).ToArray();
            CollectionAssert.AreEqual(new[] { "Dimmer" }, fullScreenRaycast);
            CollectionAssert.IsEmpty(RaycastArtOverButtons(presenter.CanvasObjectForTests));
        }

        [Test]
        public void GuildHall_Controls_DoNotOverlap_AndBackStaysInsideTheHeader()
        {
            var presenter = _host.AddComponent<GuildHallEntryPresenter>();
            presenter.Initialize(null);
            Canvas.ForceUpdateCanvases();
            Transform canvas = presenter.CanvasObjectForTests.transform;
            Rect back = World(canvas.Find("GuildHallHeader/Btn_Back").GetComponent<RectTransform>());
            Rect header = World(canvas.Find("GuildHallHeader").GetComponent<RectTransform>());
            Rect entry = World(canvas.Find("EntryPanel/Btn_EntryAction").GetComponent<RectTransform>());
            Assert.IsFalse(back.Overlaps(entry));
            Assert.IsTrue(back.xMin >= header.xMin && back.xMax <= header.xMax && back.yMax <= header.yMax, "the shared Back sits inside the header horizontally and at its top edge");
        }

        [Test]
        public void GuildHall_RebuildReopenAndTeardown_LeaveOneCanvas_ThenNone_WithNoStaleStatusReference()
        {
            var presenter = _host.AddComponent<GuildHallEntryPresenter>();
            presenter.Initialize(null);
            presenter.Initialize(null);
            presenter.Initialize(null);
            Assert.AreEqual(1, CanvasCount(GuildHallEntryPresenter.CanvasName));
            Assert.AreEqual(1, presenter.CanvasObjectForTests.transform.Cast<Transform>().Count(t => t.name == "Background"), "one backdrop");
            Assert.IsNotNull(presenter.StatusTextForTests);

            presenter.TeardownUI();
            presenter.TeardownUI();
            Assert.AreEqual(0, CanvasCount(GuildHallEntryPresenter.CanvasName));
            Assert.IsNull(presenter.StatusTextForTests, "no reference into a torn-down canvas");
        }

        [Test]
        public void GuildHall_Back_RunsTheCallbackOnce_AndClosesTheCanvas()
        {
            int calls = 0;
            var presenter = _host.AddComponent<GuildHallEntryPresenter>();
            presenter.Initialize(() => calls++);
            presenter.CanvasObjectForTests.GetComponentsInChildren<Button>(true).First(b => b.name == "Btn_Back").onClick.Invoke();
            Assert.AreEqual(1, calls);
            Assert.AreEqual(0, CanvasCount(GuildHallEntryPresenter.CanvasName));
        }

        // ---------------------------------------------------------------- Daily Login / Quests

        [Test]
        public void DailyLogin_RebuildAndTeardown_LeaveOneCanvas_ThenNone_AndNoRaycastArtOverControls()
        {
            var presenter = _host.AddComponent<DailyLoginQuestsPresenter>();
            presenter.Initialize(onBackToHome: null);
            presenter.Initialize(onBackToHome: null);
            Canvas.ForceUpdateCanvases();
            Assert.AreEqual(1, CanvasCount(DailyLoginQuestsPresenter.CanvasName));
            CollectionAssert.IsEmpty(RaycastArtOverButtons(presenter.CanvasObjectForTests));

            presenter.TeardownUI();
            presenter.TeardownUI();
            Assert.AreEqual(0, CanvasCount(DailyLoginQuestsPresenter.CanvasName));
            Assert.IsNull(presenter.CanvasObjectForTests);
        }
    }
}
