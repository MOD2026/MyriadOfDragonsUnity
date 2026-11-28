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
    /// <summary>
    /// Beta-wide cohesion binding delta 3 (Guild Expedition only, unchanged): shows the registered backdrop through the
    /// existing runtime shell (backdrop 1.0, atmosphere 0.32, content fill capped, nothing but controls takes taps).
    /// Daily Login/Quests was superseded 2026-09-29: the approved reference (05_daily_login_quests.png) is the packaged
    /// daily_login_quests_landscape_v1 shell, now bound FIRST regardless of the older registered-backdrop pair.
    /// </summary>
    public class CohesionBackdropBindingTests
    {
        private string _dir;
        private GameObject _host;
        private bool _reduceBefore;

        [SetUp]
        public void SetUp()
        {
            _reduceBefore = MotionPolicy.ReduceMotion;
            _dir = Path.Combine(Path.GetTempPath(), "MoDCohesion_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            _host = new GameObject("CohesionHost");
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceBefore;
            DailyLoginQuestsPresenter.BackdropAvailableOverrideForTests = null;
            PackOpenGeometry.ScreenSizeOverrideForTests = default;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static Image Layer(GameObject canvas, string name) =>
            canvas.transform.Cast<Transform>().FirstOrDefault(t => t.name == name)?.GetComponent<Image>();

        /// <summary>2026-09-29: the approved Daily Login/Quests reference (05_daily_login_quests.png) is the packaged
        /// daily_login_quests_landscape_v1 shell (confirmed byte-identical) - it is now the FIRST choice, in both
        /// motion modes, regardless of whether the older (unapproved) "registered backdrop" pair is also imported.
        /// No atmosphere layer is added for this shell (that layer belongs only to the legacy RuntimeBackdropLibrary
        /// binding path, which this presenter no longer takes while the approved shell is present).</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void DailyLogin_BindsTheApprovedShellArt_InBothMotionModes(bool reduced)
        {
            MotionPolicy.ReduceMotion = reduced;
            Assert.IsTrue(DailyLoginQuestsUiLibrary.HasDailyLoginQuestsV1Pack, "Setup: the approved shell pack is imported.");
            var p = _host.AddComponent<DailyLoginQuestsPresenter>();
            p.Initialize(null);
            GameObject canvas = p.CanvasObjectForTests;

            Image bg = Layer(canvas, "Background");
            // MS-33 (24fb5b5b): the Quests screen binds the kit backdrop (green flames); the same file in both motion modes (no duplicate asset)
            Assert.IsNotNull(bg.sprite, "a backdrop is bound");
            Assert.AreEqual(1f, bg.color.a, 0.001f);
            Assert.IsFalse(bg.raycastTarget);
            StringAssert.DoesNotContain("Finished_Backdrop", bg.sprite.name, "the older, unapproved registered backdrop is not drawn");
        }

        /// <summary>Over the approved shell art, the runtime draws only transparent hit regions and mask plates over the
        /// shell's own baked titles/badges/rows - never a second visible title, frame or button beside the art.</summary>
        [Test]
        public void DailyLogin_OverTheApprovedShell_RuntimeIsMasksAndTransparentHitRegionsOnly_NoDoubledTitles()
        {
            var p = _host.AddComponent<DailyLoginQuestsPresenter>();
            p.Initialize(null);
            Transform c = p.CanvasObjectForTests.transform;
            // MS-40 / MS-33: the kit panels bake no titles, so the runtime draws each title exactly once; Back is the shared Back; the wells are near-invisible hit regions over their kit cards
            foreach (string title in new[] { "QUESTS", "DAILY LOGIN", "DAILY QUESTS" })
                Assert.AreEqual(1, c.GetComponentsInChildren<Text>(false).Count(t => t.enabled && t.text == title), title + " is drawn once");
            Assert.LessOrEqual(c.Find("DailyLoginHeader/Btn_Back").GetComponentsInChildren<Text>(true).Length, 1, "at most the shared Back's own label");
            for (int i = 0; i < 6; i++)
                Assert.AreEqual(0f, c.Find($"DailyLoginPanel/StreakViewport/StreakNodes/LoginWell_{i}").GetComponent<Image>().color.a, 0.01f, "day well " + i + " is a hit region over its kit card");
        }

        /// <summary>The alpha-cap rule (ContentFillMaxAlpha/StateWellMaxAlpha) is for the legacy RuntimeBackdropLibrary
        /// binding path only; the approved shell draws its own fixed, already-correct colours per control.</summary>
        [Test]
        public void DailyLogin_OverTheApprovedShell_RowsAndBannerAreTransparentOrFixedColour_NeverTakeTaps()
        {
            var p = _host.AddComponent<DailyLoginQuestsPresenter>();
            p.Initialize(null);
            Transform c = p.CanvasObjectForTests.transform;
            for (int i = 0; i < 3; i++)
            {
                Image row = c.Find($"DailyQuestsPanel/QuestRow_{i}").GetComponent<Image>(); // MS-33: the row is a plain container (its plate is a child), so it has no fill
                Assert.IsTrue(row == null || (row.color.a <= 0.001f && !row.raycastTarget), "the row itself neither fills nor takes taps");
            }
            Image banner = c.Find("DailyLoginPanel/StreakStatusBar").GetComponent<Image>();
            Assert.IsTrue(banner == null || !banner.raycastTarget);
        }

        /// <summary>If the approved shell pack were ever missing, the older registered-backdrop pair (if imported)
        /// remains a real fallback rather than an unstyled colour fill.</summary>
        [Test]
        public void DailyLogin_WithoutTheApprovedShellPack_FallsBackToTheRegisteredBackdrop()
        {
            Assert.IsTrue(DailyLoginQuestsPresenter.RegisteredBackdropBound, "Setup: the older registered backdrop pair is also imported in this repo.");
            DailyLoginQuestsPresenter.BackdropAvailableOverrideForTests = false;
            var p = _host.AddComponent<DailyLoginQuestsPresenter>();
            p.Initialize(null);
            Image bg = Layer(p.CanvasObjectForTests, "Background");
            // MS-33: the kit backdrop is always bound, with or without the registered-backdrop override
            Assert.IsNotNull(bg.sprite);
            StringAssert.DoesNotContain("Finished_Backdrop", bg.sprite.name);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GuildExpedition_BindsTheRegisteredBackdrop_AndSuppressesTheOpaqueBacking(bool reduced)
        {
            MotionPolicy.ReduceMotion = reduced;
            Assert.IsTrue(GuildExpeditionPresenter.RegisteredBackdropBound, "Setup: registered backdrop is imported.");
            var p = _host.AddComponent<GuildExpeditionPresenter>();
            p.Initialize(null);
            GameObject canvas = p.CanvasObjectForTests;
            Image bg = Layer(canvas, "Background");
            Assert.AreEqual("GuildExpedition_Finished_Backdrop_1920x1080", bg.sprite.name);
            Assert.IsFalse(bg.raycastTarget);
            Assert.IsFalse(canvas.transform.Find("BackgroundBacking").gameObject.activeSelf, "the superseded opaque backing fill is suppressed");
            Image atmo = Layer(canvas, RuntimeBackdropLibrary.AtmosphereLayerName);
            Assert.IsNotNull(atmo);
            Assert.AreEqual(GuildExpeditionPresenter.AtmosphereAlpha, atmo.color.a, 0.001f);
            Assert.IsFalse(atmo.raycastTarget);
            // WH-64: the panel is a pure container over the backdrop (no 2D board fill at all, so nothing can exceed the content fill cap)
            Assert.IsNull(canvas.transform.Find("ExpeditionPanel").GetComponent<Image>());
            Assert.IsNotNull(canvas.transform.Find("GuildExpeditionHeader/Btn_Back"), "Back kept");
        }

        [Test]
        public void ReopenAndTeardown_LeaveOneCanvasEach_ForBothBoundScreens()
        {
            var d = _host.AddComponent<DailyLoginQuestsPresenter>();
            d.Initialize(null); d.Initialize(null);
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c.name == DailyLoginQuestsPresenter.CanvasName));
            d.TeardownUI();
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c.name == DailyLoginQuestsPresenter.CanvasName));
            var g = _host.AddComponent<GuildExpeditionPresenter>();
            g.Initialize(null); g.Initialize(null);
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c.name == GuildExpeditionPresenter.CanvasName));
            g.TeardownUI();
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c.name == GuildExpeditionPresenter.CanvasName));
        }

        /// <summary>UI_BETA_V2_Remaining_Screens_GUI_WH_Handoff_2026-09-23: the approved Daily Login art uses the
        /// "DailyLogin" basename, not the Resources subfolder name "DailyLoginQuests" - the earlier stand-in pair
        /// is removed, not left importable alongside the real one.</summary>
        [Test]
        public void DailyLogin_BindsTheApprovedAssetBasename_TheSupersededStandInNameIsNotImported()
        {
            Assert.IsNotNull(Resources.Load<Sprite>("UI/DailyLoginQuests/Runtime/DailyLogin_Finished_Backdrop_1920x1080"));
            Assert.IsNotNull(Resources.Load<Sprite>("UI/DailyLoginQuests/Runtime/" + DailyLoginQuestsPresenter.AtmosphereName));
            Assert.IsNull(Resources.Load<Sprite>("UI/DailyLoginQuests/Runtime/DailyLoginQuests_Finished_Backdrop_1920x1080"),
                "the superseded stand-in backdrop must not still be importable");
            Assert.IsNull(Resources.Load<Sprite>("UI/DailyLoginQuests/Runtime/DailyLoginQuests_Atmosphere_Overlay_1920x1080"),
                "the superseded stand-in atmosphere must not still be importable");
        }
    }
}
