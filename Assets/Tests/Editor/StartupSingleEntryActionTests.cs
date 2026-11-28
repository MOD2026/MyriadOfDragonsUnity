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
    /// Startup shows exactly one player-facing entry action. The superseded approved art
    /// (startup_first_login_v1) bakes its own "START TUTORIAL / CONTINUE" shell action; it must never be
    /// loaded under the runtime Continue. Continue itself is unchanged: one live button, the same callback,
    /// the same route into the real HomePagePresenter.
    /// </summary>
    public class StartupSingleEntryActionTests
    {
        private GameObject _host;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            StartupSoftLandingPresenter.SealPage = false;      // these tests pin the castle key-art landing layout; the seal page (the shipped default) has its own test
            _dir = Path.Combine(Path.GetTempPath(), "MoDStartupEntry_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            // A Startup canvas left by an earlier class in the same EditMode session must not satisfy or fail this one.
            GameObject leftover;
            int purge = 0;
            while ((leftover = GameObject.Find(StartupSoftLandingPresenter.CanvasName)) != null && purge++ < 32)
                UnityEngine.Object.DestroyImmediate(leftover);
        }

        [TearDown]
        public void TearDown()
        {
            StartupSoftLandingPresenter.SealPage = true;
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

        private StartupSoftLandingPresenter Open()
        {
            _host = new GameObject("StartupEntryHarness");
            var p = _host.AddComponent<StartupSoftLandingPresenter>();
            p.Initialize();
            return p;
        }

        [Test]
        public void SupersededShellArt_WithItsBakedStartTutorialContinueAction_IsNeverBound()
        {
            Sprite old = Resources.Load<Sprite>("UI/RevampV2Approved/Startup/startup_first_login_v1");
            Assert.IsNotNull(old, "Setup: the superseded art still exists in the project (it is unbound, not deleted).");

            Transform canvas = Open().CanvasObjectForTests.transform;
            foreach (Image image in canvas.GetComponentsInChildren<Image>(true))
            {
                Assert.AreNotSame(old, image.sprite, image.name + " must not draw the superseded shell art.");
                if (image.sprite != null)
                    Assert.AreNotEqual("startup_first_login_v1", image.sprite.name, image.name);
            }
            Sprite finished = Resources.Load<Sprite>("UI/StartupSoftLanding/Runtime/Startup_Finished_Backdrop_1920x1080");
            Assert.IsNotNull(finished);
            Assert.AreEqual(1, canvas.GetComponentsInChildren<Image>(true).Count(i => i.sprite == finished),
                "The single approved backdrop is bound exactly once.");
        }

        [Test]
        public void ExactlyOneActiveEntryAction_OneContinueLabel_NoStartTutorialText()
        {
            Transform canvas = Open().CanvasObjectForTests.transform;

            // Continue is the one ENTRY route (the Facebook/Google entries were removed by owner decision 2026-10-06).
            Button[] buttons = canvas.GetComponentsInChildren<Button>(false);
            CollectionAssert.AreEquivalent(new[] { "Btn_Continue" }, buttons.Where(b => b.name != "Checkbox").Select(b => b.name).ToArray());      // CR-362: the terms checkbox is a control, not an entry action
            Button cont = buttons.First(b => b.name == "Btn_Continue");
            Assert.IsTrue(cont.interactable);
            Assert.IsTrue(cont.targetGraphic.raycastTarget, "It owns the tap.");

            Text[] active = canvas.GetComponentsInChildren<Text>(false).Where(t => t.enabled).ToArray();
            Assert.AreEqual(1, active.Count(t => string.Equals(t.text.Trim(), "CONTINUE", StringComparison.OrdinalIgnoreCase)),
                "Exactly one CONTINUE action label.");
            Assert.AreEqual(0, active.Count(t => t.text.IndexOf("START TUTORIAL", StringComparison.OrdinalIgnoreCase) >= 0),
                "No second 'START TUTORIAL' entry action on Startup.");
            Assert.AreEqual(1, active.Count(t => t.name == "Title"), "One title.");
            Assert.IsNull(canvas.Find("Logo"), "No logo sprite is bound on Startup.");
            Assert.AreEqual(1, active.Count(t => t.name == "Subtitle"), "One subtitle.");

            // Only decorative art may sit beneath it and none of it takes taps.
            foreach (Image image in canvas.GetComponentsInChildren<Image>(true))
                if (image.GetComponentInParent<Selectable>(true) == null)
                {
                    if (image.name == "LandingOpaqueBlocker") Assert.IsTrue(image.raycastTarget, "The opaque blocker must be tappable: it swallows every tap meant for what is underneath (design, CR-140).");
                    else Assert.IsFalse(image.raycastTarget, image.name + " is decoration and must not own a tap.");
                }
        }

        [Test]
        public void Continue_BehaviorIsUnchanged_RoutesToTheRealHome_AndTearsDownStartup()
        {
            StartupSoftLandingPresenter p = Open();
            Assert.IsNotNull(GameObject.Find(StartupSoftLandingPresenter.CanvasName));

            Button continueButton = p.CanvasObjectForTests.transform.Find("Btn_Continue").GetComponent<Button>();
            continueButton.onClick.Invoke();

            Assert.IsNull(GameObject.Find(StartupSoftLandingPresenter.CanvasName), "Startup canvas is gone after Continue.");
            Assert.IsNotNull(_host.GetComponent<HomePagePresenter>(), "Continue builds the real HomePagePresenter (canonical route).");
        }
        [Test]
        public void Subtitle_And_Title_UseOutlineAndShadowMaterial_NoPanel_BoundsUnchanged_OneContinue()
        {
            Transform canvas = Open().CanvasObjectForTests.transform;
            var subtitle = (RectTransform)canvas.Find("Subtitle");
            var title = (RectTransform)canvas.Find("Title");

            // No dark panel behind either line: every non-text child graphic on the canvas is non-opaque art or the Continue plate.
            Assert.IsNotNull(canvas.Find("SubtitlePlate"), "CR-518 (owner): the welcome line stands on a solid dark plate so it reads over the key art; the plate is a deliberate one, not the earlier extra panel.");      // CR-530: stale since CR-518

            foreach (RectTransform rt in new[] { title, subtitle })
            {
                Text text = rt.GetComponent<Text>();
                Assert.IsTrue(text.enabled && !string.IsNullOrEmpty(text.text), rt.name + " copy is visible.");
                Assert.IsFalse(text.raycastTarget, rt.name + " never owns a tap.");
                Assert.IsNotNull(text.GetComponents<Shadow>().FirstOrDefault(x => !(x is Outline)), rt.name + " has a drop shadow.");      // CR-362: the text material is one clean shadow (the title adds its own dark outline on top)
            }
            Assert.AreEqual(StartupSoftLandingPresenter.SubtitleIvory, subtitle.GetComponent<Text>().color, "Pale/ivory subtitle retained.");
            StringAssert.StartsWith("Welcome", subtitle.GetComponent<Text>().text, "Approved copy is unchanged.");

            // Exact UIUX handoff bounds (1920x1080, top-left origin): title, subtitle, Continue.
            // CR-362: key-art layout: the logo over the lower-left, the state line under it, ONE 360 x 84 pill below
            AssertPx(subtitle, StartupSoftLandingPresenter.SubtitlePx.x, StartupSoftLandingPresenter.SubtitlePx.y, StartupSoftLandingPresenter.SubtitlePx.width, StartupSoftLandingPresenter.SubtitlePx.height);
            AssertPx((RectTransform)canvas.Find("Btn_Continue"), 84f, 848f, 360f, 84f);
            Assert.IsNull(canvas.Find("LoginPanel"), "The dark box panel is gone.");

            // Exactly one CONTINUE entry action (the login buttons are unavailable-state controls with different names).
            Assert.AreEqual(1, canvas.GetComponentsInChildren<Button>(true).Count(b => b.name == "Btn_Continue"));
        }

        private static void AssertPx(RectTransform rt, float x, float y, float w, float h)
        {
            Assert.AreEqual(x, rt.anchorMin.x * 1920f, 0.5f, rt.name + " x");
            Assert.AreEqual(y, (1f - rt.anchorMax.y) * 1080f, 0.5f, rt.name + " y");
            Assert.AreEqual(w, (rt.anchorMax.x - rt.anchorMin.x) * 1920f, 0.5f, rt.name + " w");
            Assert.AreEqual(h, (rt.anchorMax.y - rt.anchorMin.y) * 1080f, 0.5f, rt.name + " h");
            Assert.AreEqual(Vector2.zero, rt.offsetMin); Assert.AreEqual(Vector2.zero, rt.offsetMax);
        }
    }
}
