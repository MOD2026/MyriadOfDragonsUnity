using System.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>VS-UI-SOFT-LANDING-STARTUP-001. Covers the startup soft-landing screen: which
    /// copy each real save-file state produces, that Continue always routes into the real,
    /// unmodified HomePagePresenter (existing users still reach Home; new users reach the same
    /// route, which carries Home's own existing first-run state), and that the five Home
    /// destinations and their callbacks are untouched.</summary>
    public class StartupSoftLandingPresenterTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            StartupSoftLandingPresenter.SealPage = false;      // these tests pin the castle key-art landing layout; the seal page (the shipped default) has its own test
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDStartupSoftLanding_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            StartupSoftLandingPresenter.SealPage = true;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
            // "StartupSoftLandingCanvas" is not in CampaignMapPresenter's shared stale-canvas
            // list (that file is Metagame-owned, not touched here) - a test that builds and
            // inspects without ever pressing Continue (Background_BindsTheExactApprovedStartupAsset)
            // can otherwise leave a root-level canvas that a later test's GameObject.Find picks up,
            // even though the host that owned it was already destroyed. Belt-and-suspenders sweep,
            // same idiom as CleanupStaleMetagameCanvases.
            GameObject stale;
            int guard = 0;
            while ((stale = GameObject.Find(StartupSoftLandingPresenter.CanvasName)) != null)
            {
                UnityEngine.Object.DestroyImmediate(stale);
                if (++guard > 32) break;
            }
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private StartupSoftLandingPresenter Build()
        {
            var go = new GameObject("StartupSoftLandingHost");
            _spawned.Add(go);
            var presenter = go.AddComponent<StartupSoftLandingPresenter>();
            presenter.Initialize();
            return presenter;
        }

        [Test]
        public void NoSaveFileYet_ReadAsFirstRun_AndShowsFirstRunCopy()
        {
            Assert.IsFalse(SaveSystem.Exists, "Test setup should start with no save file on disk.");
            StartupSoftLandingPresenter presenter = Build();

            Assert.IsTrue(presenter.IsFirstRunForTests);
            Text subtitle = presenter.CanvasObjectForTests.transform.Find("Subtitle").GetComponent<Text>();
            StringAssert.Contains("Welcome.", subtitle.text);
            StringAssert.DoesNotContain("back", subtitle.text);
        }

        [Test]
        public void ReducedMotion_StartupReveal_IsAlreadyVisibleAndStatic()
        {
            MotionPolicy.ReduceMotion = true;
            StartupSoftLandingPresenter presenter = Build();
            CanvasGroup group = presenter.CanvasObjectForTests.GetComponent<CanvasGroup>();

            Assert.AreEqual(1f, group.alpha);
            Assert.AreEqual(Vector3.one, presenter.CanvasObjectForTests.transform.localScale);
        }

        [Test]
        public void ExistingSaveFile_ReadAsReturning_AndShowsReturningCopy()
        {
            SaveSystem.Save(new PlayerProfile { gold = 500 });
            SaveSystem.ResetCurrentProfileForTests();
            Assert.IsTrue(SaveSystem.Exists, "Test setup should have written a save file to disk.");

            StartupSoftLandingPresenter presenter = Build();

            Assert.IsFalse(presenter.IsFirstRunForTests);
            Text subtitle = presenter.CanvasObjectForTests.transform.Find("Subtitle").GetComponent<Text>();
            StringAssert.Contains("Welcome back.", subtitle.text);
        }

        [Test]
        public void Background_BindsTheExactApprovedStartupAsset()
        {
            StartupSoftLandingPresenter presenter = Build();
            Transform backingTransform = presenter.CanvasObjectForTests.transform.Find("Background");
            Assert.IsNotNull(backingTransform, "Setup: expected the Startup backing GameObject to exist.");
            Image backingImage = backingTransform.GetComponent<Image>();
            Assert.IsNotNull(backingImage, "Backing must have an Image component.");

            Assert.IsFalse(backingImage.raycastTarget,
                "The full-screen Startup backdrop must never intercept the Continue tap.");

            // docs/REVAMP_V2_APPROVAL_REGISTRY.md's exact approved Startup asset - must not
            // silently fall back to a flat colour or substitute a different screen's art (Home's
            // home_v2 was wrongly substituted here previously).
            Assert.IsNotNull(backingImage.sprite,
                "Startup Backing Image.sprite is null - flat colour fallback, not the approved asset.");

            const string approvedAssetPath = "UI/RevampV2Approved/Startup/startup_first_login_v1";
            Sprite expected = Resources.Load<Sprite>(approvedAssetPath);
            Assert.IsNotNull(expected,
                $"Startup backdrop failed to Resources.Load '{approvedAssetPath}' - import/path broken.");
            Assert.AreSame(Resources.Load<Sprite>(MyriadOfDragons.UI.RuntimeBackdropLibrary.MasterPath("StartupSoftLanding", "Startup")), backingImage.sprite,
                $"Startup must render the finished Runtime backdrop ('{approvedAssetPath}' stays the imported fallback).");
        }

        [Test]
        public void Continue_TearsDownStartupCanvas_AndBuildsRealHomePagePresenter()
        {
            StartupSoftLandingPresenter presenter = Build();
            GameObject host = presenter.gameObject;
            Assert.IsNotNull(presenter.CanvasObjectForTests);

            presenter.PressContinueForTests();

            Assert.IsNull(GameObject.Find(StartupSoftLandingPresenter.CanvasName),
                "Startup canvas must not remain after Continue.");
            var home = host.GetComponent<HomePagePresenter>();
            Assert.IsNotNull(home, "Continue must construct the real HomePagePresenter, not a stand-in.");
        }

        /// <summary>The loading sigil covers the existing Continue hop and is gone once Home exists; it is not a timed delay
        /// (EditMode completes the whole transition synchronously, so any fixed wait would show up as a leftover overlay).</summary>
        // ------------------------------------------------------------ Login choices and consent

        [Test]
        public void NoFacebookOrGoogleEntry_OneContinuePlaysAsAGuest()
        {
            // Owner decision 2026-10-06: the provider "coming soon" buttons are gone; a single Continue plays as a guest.
            MyriadOfDragons.UI.StartupConsent.ClearForTests();
            StartupSoftLandingPresenter presenter = Build();
            Transform canvas = presenter.CanvasObjectForTests.transform;

            Assert.IsNull(canvas.Find("Btn_LoginFacebook"), "no Facebook entry");
            Assert.IsNull(canvas.Find("Btn_LoginGoogle"), "no Google entry");
            Assert.IsNull(canvas.Find("LoginStatus"), "no provider status line");
            Assert.AreEqual(1, canvas.GetComponentsInChildren<Button>(true).Count(bt => bt.name != "Checkbox"), "one entry action (the consent checkbox is not an entry)");
            Assert.IsNotNull(canvas.Find("Btn_Continue"));
        }

        [Test]
        public void TermsPrivacy_IsAPersistedAcknowledgement_NotACheckbox_AndContinueRecordsIt()
        {
            MyriadOfDragons.UI.StartupConsent.ClearForTests();
            try
            {
                StartupSoftLandingPresenter first = Build();
                Transform canvas = first.CanvasObjectForTests.transform;
                Assert.IsNull(canvas.Find("Toggle_Consent"), "No checkbox to tick.");
                Assert.AreEqual(0, canvas.GetComponentsInChildren<Toggle>(true).Length);
                Assert.AreEqual(StartupSoftLandingPresenter.DisclaimerCopy, first.DisclaimerTextForTests.text);
                StringAssert.Contains("Terms of Service", first.DisclaimerTextForTests.text);
                StringAssert.Contains("Privacy Policy", first.DisclaimerTextForTests.text);
                Assert.IsFalse(MyriadOfDragons.UI.StartupConsent.Given, "Not recorded until the player continues.");

                first.PressContinueForTests();
                Assert.IsTrue(MyriadOfDragons.UI.StartupConsent.Given, "Continuing acknowledges it.");
                Assert.AreEqual(1, PlayerPrefs.GetInt(MyriadOfDragons.UI.StartupConsent.PrefKey, 0), "Persisted in PlayerPrefs.");

                StartupSoftLandingPresenter again = Build();
                Assert.AreEqual(StartupSoftLandingPresenter.DisclaimerAcknowledgedCopy, again.DisclaimerTextForTests.text,
                    "Later launches state that it was accepted; nothing is asked again.");
                Assert.AreEqual(0, again.CanvasObjectForTests.GetComponentsInChildren<Toggle>(true).Length);
            }
            finally { MyriadOfDragons.UI.StartupConsent.ClearForTests(); }
        }

        [Test]
        public void Continue_IsNeverGatedByTheDisclaimer_AndTheControlsAreTextOwned_WithNoIconMarks()
        {
            MyriadOfDragons.UI.StartupConsent.ClearForTests();
            try
            {
                StartupSoftLandingPresenter presenter = Build();
                Transform canvas = presenter.CanvasObjectForTests.transform;
                foreach (string btn in new[] { "Btn_Continue" })
                {
                    Transform b = canvas.Find(btn);
                    Assert.IsNotNull(b, btn + " exists.");
                    Assert.IsFalse(string.IsNullOrEmpty(canvas.Find("Text").GetComponent<Text>().text), btn + " is labelled by its own text (CR-362: the label is a canvas-level sibling).");
                    Assert.IsTrue(b.GetComponentsInChildren<Transform>(true).All(t => !t.name.StartsWith("Icon_") && t.name != "Glyph"),
                        btn + " carries no invented provider/guest icon mark.");
                }

                GameObject host = presenter.gameObject;
                presenter.PressContinueForTests();
                Assert.IsNotNull(host.GetComponent<HomePagePresenter>(), "Startup -> Continue is unchanged.");
            }
            finally { MyriadOfDragons.UI.StartupConsent.ClearForTests(); }
        }

        [Test]
        public void NoStandaloneLogoIsBoundOrShipped_AndTheLoginControlsDoNotOverlapEachOtherOrContinue()
        {
            MyriadOfDragons.UI.StartupConsent.ClearForTests();
            Transform canvas = Build().CanvasObjectForTests.transform;
            Assert.IsNull(canvas.Find("Logo"), "The extracted standalone logo is exploration-only and never bound.");
            Assert.IsNull(Resources.Load<Sprite>("UI/StartupSoftLanding/Runtime/Startup_Logo_v1"), "and is not in the runtime set.");

            string[] names = { "Title", "Subtitle", "Disclaimer", "Btn_Continue" };      // CR-362: the provider buttons are gone
            var rects = new System.Collections.Generic.List<Rect>();
            foreach (string n in names)
            {
                RectTransform rt = (RectTransform)canvas.Find(n);
                rects.Add(Rect.MinMaxRect(rt.anchorMin.x, rt.anchorMin.y, rt.anchorMax.x, rt.anchorMax.y));
            }
            for (int i = 0; i < rects.Count; i++)
                for (int j = i + 1; j < rects.Count; j++)
                    Assert.IsFalse(rects[i].Overlaps(rects[j]), names[i] + " overlaps " + names[j]);
        }

        private static Rect FractionRect(Transform t)
        {
            RectTransform rt = (RectTransform)t;
            return Rect.MinMaxRect(rt.anchorMin.x * 1920f, (1f - rt.anchorMax.y) * 1080f, rt.anchorMax.x * 1920f, (1f - rt.anchorMin.y) * 1080f);
        }

        /// <summary>CR-518: the welcome line and the terms block stand on solid plates that hold every text of the block, the type is at least 24 px, and nothing overlaps the title, CONTINUE, the other plate or the screen edge (1920x1080).</summary>
        [Test]
        public void TheWelcomeAndTermsLines_StandOnPlates_AtLeast24Px_AndNothingOverlaps()
        {
            MyriadOfDragons.UI.StartupConsent.ClearForTests();
            Transform canvas = Build().CanvasObjectForTests.transform;
            Rect subtitlePlate = FractionRect(canvas.Find("SubtitlePlate")), termsPlate = FractionRect(canvas.Find("TermsPlate"));
            Assert.IsTrue(canvas.Find("SubtitlePlate").GetComponent<Image>().color.a > 0.99f && canvas.Find("SubtitlePlate").GetComponent<Image>().sprite != null, "a solid plate sprite");
            Rect subtitle = FractionRect(canvas.Find("Subtitle")), disclaimer = FractionRect(canvas.Find("Disclaimer")), guest = FractionRect(canvas.Find("GuestProgressNote")), checkbox = FractionRect(canvas.Find("Checkbox"));
            Rect title = FractionRect(canvas.Find("Title")), cont = FractionRect(canvas.Find("Btn_Continue"));
            foreach (Rect r in new[] { subtitle }) Assert.IsTrue(subtitlePlate.Contains(r.min) && subtitlePlate.Contains(r.max), "the welcome line is inside its plate");
            foreach (Rect r in new[] { disclaimer, guest, checkbox }) Assert.IsTrue(termsPlate.Contains(r.min) && termsPlate.Contains(r.max), "every terms line is inside the terms plate");
            Assert.GreaterOrEqual(canvas.Find("Subtitle").GetComponent<Text>().resizeTextMinSize, 24, "the welcome type is 24 px or more");
            Assert.GreaterOrEqual(canvas.Find("Disclaimer").GetComponent<Text>().resizeTextMinSize, 24, "the terms type is 24 px or more");
            Assert.GreaterOrEqual(canvas.Find("GuestProgressNote").GetComponent<Text>().fontSize, 24);
            foreach (Rect plate in new[] { subtitlePlate, termsPlate })
            {
                Assert.IsFalse(plate.Overlaps(title), "a plate never covers the title");
                Assert.IsFalse(plate.Overlaps(cont), "a plate never covers CONTINUE");
                Assert.IsTrue(new Rect(0f, 0f, 1920f, 1080f).Contains(plate.min) && new Rect(0f, 0f, 1920f, 1080f).Contains(plate.max), "inside the screen");
            }
            Assert.IsFalse(subtitlePlate.Overlaps(termsPlate));
            Assert.IsFalse(title.Overlaps(cont));
            Assert.LessOrEqual(termsPlate.yMax, 1048f, "above the bottom safe edge");
        }

        [Test]
        public void Continue_ShowsTheLoadingSigil_AndClearsItOnceHomeExists_WithNoFixedDelay()
        {
            StartupSoftLandingPresenter presenter = Build();
            GameObject host = presenter.gameObject;
            Assert.IsNull(presenter.LoadingOverlayForTests);

            presenter.PressContinueForTests();

            Assert.IsNotNull(host.GetComponent<HomePagePresenter>(), "Home is constructed by the time Continue returns.");
            Assert.IsNull(GameObject.Find("LoadingSigilOverlayHost"), "The sigil is gone as soon as Home is constructed.");
        }

        [Test]
        public void Continue_ForBothFirstRunAndReturning_ReachesHomeWithAllFiveDestinationsAndCallbacks()
        {
            foreach (bool preSeedSave in new[] { false, true })
            {
                SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
                SaveSystem.ResetCurrentProfileForTests();
                if (preSeedSave)
                {
                    SaveSystem.Save(new PlayerProfile { gold = 500 });
                    SaveSystem.ResetCurrentProfileForTests();
                }

                var go = new GameObject("StartupSoftLandingHost_" + preSeedSave);
                _spawned.Add(go);
                var presenter = go.AddComponent<StartupSoftLandingPresenter>();
                presenter.Initialize();
                presenter.PressContinueForTests();

                var home = go.GetComponent<HomePagePresenter>();
                home.BuildHomePageUIForTests();
                GameObject canvasObj = home.HomeCanvasObjectForTests;
                Assert.IsNotNull(canvasObj, "preSeedSave=" + preSeedSave);

                Transform panelRoot = canvasObj.transform.Find("ContentPanel");
                Assert.IsNotNull(panelRoot, "ContentPanel missing, preSeedSave=" + preSeedSave);
                Assert.IsNull(panelRoot.Find("DestinationBar"), "the duplicate dock is gone, preSeedSave=" + preSeedSave);
                var controls = new List<string>();
                foreach (Button btn in canvasObj.GetComponentsInChildren<Button>(true)) controls.Add(btn.name);
                foreach (string required in new[] { "HomeRail_Shop", "HomeRail_Quests", "HomeRail_Menu", "HomeRail_Spells", "HomeEvents", "IdentityRoot", "Pillar_0_STORY", "Pillar_1_CARDS", "Pillar_3_ACTIVITIES" })      // CR-364: the Clean v2 rail / nav names)
                    CollectionAssert.Contains(controls, required, "preSeedSave=" + preSeedSave);
                Assert.IsNull(canvasObj.transform.Find("ContentPanel/HomeFeedCanvas"), "no feed after Continue, preSeedSave=" + preSeedSave);

                CampaignMapPresenter.CleanupStaleMetagameCanvases();
            }
        }
    }
}
