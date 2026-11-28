using System;
using System.IO;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Startup final composition (Runtime_Reexport_Correction_0920): the finished backdrop
    /// replaces the old backing art (one background, not two), the v2 contrast overlay sits above
    /// it and below all copy and controls, art is never a hit target, and title / subtitle /
    /// Continue sit where the supplied composited proof places them without overlapping.
    /// </summary>
    public class StartupContrastOverlayTests
    {
        private GameObject _host;
        private string _dir;
        private bool _savedReduce;

        [SetUp]
        public void SetUp()
        {
            StartupSoftLandingPresenter.SealPage = false;      // these tests pin the castle key-art landing layout; the seal page (the shipped default) has its own test
            _savedReduce = MotionPolicy.ReduceMotion;
            MotionPolicy.ReduceMotion = false;
            _dir = Path.Combine(Path.GetTempPath(), "MoDStartupOverlay_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            StartupSoftLandingPresenter.SealPage = true;
            MotionPolicy.ReduceMotion = _savedReduce;
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            GameObject stale;
            int guard = 0;
            while ((stale = GameObject.Find(StartupSoftLandingPresenter.CanvasName)) != null)
            {
                UnityEngine.Object.DestroyImmediate(stale);
                if (++guard > 32) break;
            }
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private Transform Open()
        {
            _host = new GameObject("StartupOverlayHarness");
            var presenter = _host.AddComponent<StartupSoftLandingPresenter>();
            presenter.Initialize();
            return presenter.CanvasObjectForTests.transform;
        }

        private static Rect NormRect(RectTransform r) =>
            Rect.MinMaxRect(r.anchorMin.x, r.anchorMin.y, r.anchorMax.x, r.anchorMax.y);

        [Test]
        public void FinalAssets_ImportAsSprites_AndTheOldOverlayFolderIsGone()
        {
            Assert.IsNotNull(Resources.Load<Sprite>("UI/StartupSoftLanding/Runtime/Startup_Finished_Backdrop_1920x1080"));
            Assert.IsNotNull(Resources.Load<Sprite>("UI/StartupSoftLanding/Runtime/Startup_Contrast_Overlay_v2_RGBA_1920x1080"));
            Assert.IsNotNull(Resources.Load<Sprite>("UI/StartupSoftLanding/Runtime/Startup_Contrast_Overlay_v2_ReducedMotion_Static_RGBA_1920x1080"));
            Assert.IsNull(Resources.Load<Sprite>("UI/Startup/Runtime/Startup_Contrast_Overlay_v2_RGBA_1920x1080"),
                "The earlier UI/Startup overlay must not be shipped alongside the correction package.");
        }

        [Test]
        public void Layers_OneBackdropOneOverlay_NonRaycast_AboveBackdropBelowControls()
        {
            Transform canvas = Open();
            Transform backing = canvas.Find("Background");
            Transform overlay = canvas.Find(RuntimeBackdropLibrary.AtmosphereLayerName);
            Transform title = canvas.Find("Title");
            Transform subtitle = canvas.Find("Subtitle");
            Transform cont = canvas.Find("Btn_Continue");
            Assert.IsNotNull(backing);
            Assert.IsNotNull(overlay);

            Assert.AreEqual("Startup_Finished_Backdrop_1920x1080", backing.GetComponent<Image>().sprite.name);
            Assert.AreEqual("Startup_Contrast_Overlay_v2_RGBA_1920x1080", overlay.GetComponent<Image>().sprite.name);
            Assert.IsFalse(backing.GetComponent<Image>().raycastTarget);
            Assert.IsFalse(overlay.GetComponent<Image>().raycastTarget);

            int overlays = 0;
            foreach (Transform t in canvas)
                if (t.name == RuntimeBackdropLibrary.AtmosphereLayerName) overlays++;
            Assert.AreEqual(1, overlays, "Exactly one contrast overlay.");

            Assert.AreEqual(backing.GetSiblingIndex() + 1, overlay.GetSiblingIndex());
            Assert.Less(overlay.GetSiblingIndex(), title.GetSiblingIndex());
            Assert.Less(overlay.GetSiblingIndex(), subtitle.GetSiblingIndex());
            Assert.Less(overlay.GetSiblingIndex(), cont.GetSiblingIndex());
            Assert.IsTrue(cont.GetComponent<Image>().raycastTarget, "Continue keeps its hit region.");
            Assert.IsNotNull(cont.GetComponent<Button>());
        }

        [Test]
        public void ReducedMotion_UsesTheStaticOverlay_AndFallsBackToTheMasterBackdrop()
        {
            MotionPolicy.ReduceMotion = true;
            Transform canvas = Open();
            Assert.AreEqual("Startup_Contrast_Overlay_v2_ReducedMotion_Static_RGBA_1920x1080",
                canvas.Find(RuntimeBackdropLibrary.AtmosphereLayerName).GetComponent<Image>().sprite.name);
            Assert.AreEqual("Startup_Finished_Backdrop_1920x1080",
                canvas.Find("Background").GetComponent<Image>().sprite.name);
        }

        [Test]
        public void TitleSubtitleContinue_FollowTheProofPlacement_WithoutOverlap_AndCopyUnchanged()
        {
            Transform canvas = Open();
            Rect title = NormRect((RectTransform)canvas.Find("Title"));
            Rect subtitle = NormRect((RectTransform)canvas.Find("Subtitle"));
            Rect cont = NormRect((RectTransform)canvas.Find("Btn_Continue"));

            Assert.IsFalse(title.Overlaps(subtitle), "Title and subtitle must not overlap.");
            Assert.IsFalse(subtitle.Overlaps(cont), "Subtitle and Continue must not overlap.");
            Assert.IsFalse(title.Overlaps(cont));
            foreach (Rect r in new[] { title, subtitle, cont })
            {
                Assert.GreaterOrEqual(r.xMin, 48f / 1920f, "Inside the documented safe area.");
                Assert.LessOrEqual(r.xMax, 1871f / 1920f);
                Assert.GreaterOrEqual(r.yMin, 1f - 1047f / 1080f);
                Assert.LessOrEqual(r.yMax, 1f - 32f / 1080f);
            }
            Assert.AreEqual("MYRIAD OF DRAGONS", canvas.Find("Title").GetComponent<Text>().text.Replace("\n", " ")); // the presenter breaks the title after OF
            Assert.IsNull(canvas.Find("Logo"), "No logo sprite is bound.");
            Assert.AreEqual("CONTINUE", (canvas.Find("Btn_Continue/Text") ?? canvas.Find("Text")).GetComponent<Text>().text);
        }
    }
}
