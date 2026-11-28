using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using MyriadOfDragons.Account;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-31 job 1: a clean install walks the first-run flow with no dead end. The REAL order in the code is: Consent (region-aware, before the Landing in a real build) > Landing (terms line, Continue) > Welcome (only when a provider is offered; Play as guest is always one tap)
    /// > Create Account, which is where the date of birth is asked and only for a player who chooses a provider (owner decision 2026-10-13: a guest is never asked) > Home > the tutorial story (first run). Driven with fakes; every screen reached is listed and each must offer at least one enabled button.
    /// Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class FirstRunFlowTests
    {
        private sealed class FakeClient : IAccountAuthClient
        {
            public int Links;
            public Task LinkAsync(AccountProvider p, string token, bool force) { Links++; return Task.CompletedTask; }
            public Task SignInAsync(AccountProvider p, string token) => Task.CompletedTask;
            public Task UnlinkAsync(AccountProvider p) => Task.CompletedTask;
            public Task DeleteAccountAsync() => Task.CompletedTask;
        }

        private sealed class FakeTokens : IProviderTokenSource
        {
            public Task<ProviderToken> GetTokenAsync(AccountProvider p) => Task.FromResult(ProviderToken.Ok("tok"));
        }

        private readonly List<string> _reached = new List<string>();
        private GameObject _host;
        private string _dir, _consentPath;

        [SetUp]
        public void SetUp()
        {
            _reached.Clear();
            _dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsFirstRun_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _consentPath = Path.Combine(_dir, "consent.json");
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            ConsentStore.OverridePathForTests(_consentPath);
            StartupConsent.ClearForTests();
            AgeGate.ClearForTests();
            LoginFlow.ClearGuestChosenForTests();
            _host = new GameObject("FirstRunHost");
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            foreach (string name in new[] { ConsentPresenter.CanvasName, StartupSoftLandingPresenter.CanvasName, LoginWelcomePresenter.CanvasName, LoginCreateAccountPresenter.CanvasName, LoginRestrictedPresenter.CanvasName })
            { GameObject g = GameObject.Find(name); if (g != null) UnityEngine.Object.DestroyImmediate(g); }
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            ConsentStore.OverridePathForTests(null);
            StartupConsent.ClearForTests();
            AgeGate.ClearForTests();
            LoginFlow.ClearGuestChosenForTests();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static bool AutoStartRequested(HomePagePresenter home)
        {
            var f = typeof(HomePagePresenter).GetField("_autoStartTutorialWhenReady", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            return f != null && (bool)f.GetValue(home);
        }

        private static Transform Deep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { Transform f = Deep(c, name); if (f != null) return f; }
            return null;
        }

        /// <summary>Records the screen and checks it can be left: at least one enabled button.</summary>
        private void Reach(string label, string canvasName)
        {
            GameObject c = GameObject.Find(canvasName);
            Assert.IsNotNull(c, label + ": the screen is up");
            int enabled = 0;
            foreach (Button b in c.GetComponentsInChildren<Button>(true)) if (b.isActiveAndEnabled && b.interactable) enabled++;
            Assert.Greater(enabled, 0, label + " has a way forward (no dead end)");
            _reached.Add(label);
        }

        private static void Press(string canvasName, string button)
        {
            GameObject c = GameObject.Find(canvasName);
            Assert.IsNotNull(c, canvasName);
            Transform b = Deep(c.transform, button);
            Assert.IsNotNull(b, canvasName + "/" + button);
            b.GetComponent<Button>().onClick.Invoke();
        }

        private bool ConsentThenLanding(out StartupSoftLandingPresenter landing)
        {
            Assert.IsTrue(ConsentGate.NeedsPromptNow, "a clean install has not answered the privacy choices");
            bool done = false;
            ConsentPresenter.Show(_host, () => done = true, false, "DE");      // an opt-in region
            Reach("Consent", ConsentPresenter.CanvasName);
            Press(ConsentPresenter.CanvasName, "Btn_Accept");
            Assert.IsTrue(done, "ACCEPT hands on to the Landing");
            Assert.IsFalse(ConsentGate.NeedsPromptNow, "the answer is saved");
            landing = _host.AddComponent<StartupSoftLandingPresenter>();
            landing.Initialize();
            Reach("Landing", StartupSoftLandingPresenter.CanvasName);
            Assert.IsNotNull(Deep(GameObject.Find(StartupSoftLandingPresenter.CanvasName).transform, "Btn_Continue"), "Continue is on the Landing");
            return done;
        }

        private LoginFlowController Welcome(Action onDone)
        {
            var offered = AccountProviderPolicy.Offered(AccountPlatform.Android, new ProviderAvailability { google = true });
            var c = LoginFlowController.Begin(_host, offered, new FakeClient(), new FakeTokens(), onDone);
            Reach("Welcome", LoginWelcomePresenter.CanvasName);
            return c;
        }

        [Test]
        public void ACleanInstall_AsAGuest_WalksConsentLandingWelcomeHomeAndTheTutorial_WithNoDeadEnd()
        {
            ConsentThenLanding(out StartupSoftLandingPresenter landing);
            bool welcomeDone = false;
            Welcome(() => welcomeDone = true);
            Press(LoginWelcomePresenter.CanvasName, "Btn_PlayAsGuest");
            Assert.IsTrue(welcomeDone, "Play as guest finishes the Welcome at once");
            Assert.IsFalse(AgeGate.HasAnswered, "a guest is never asked for a date of birth");
            landing.PressContinueForTests();
            HomePagePresenter home = _host.GetComponent<HomePagePresenter>();
            Assert.IsNotNull(home, "Home is built");
            _reached.Add("Home");
            Assert.IsTrue(AutoStartRequested(home), "Continue asks Home to start the tutorial as soon as it is up (Home's Start() runs it; EditMode cannot run Start)");
            home.StartTutorialForTests();      // what Start() does for a first run
            // in EditMode the overlay can finish the opening story in the same call, so "pending" is not a stable signal: the played sequence id is
            Assert.AreEqual(HomePagePresenter.TutorialOpeningStoryId, MyriadOfDragons.Story.StoryOverlayPresenter.LastPlayedSequenceIdForTests, "a first run goes straight into the tutorial story");
            Assert.AreEqual(HomePagePresenter.TutorialOpeningStoryId, MyriadOfDragons.Story.StoryOverlayPresenter.LastPlayedSequenceIdForTests, "the opening story is the first tutorial step");
            _reached.Add("Tutorial");
            CollectionAssert.AreEqual(new[] { "Consent", "Landing", "Welcome", "Home", "Tutorial" }, _reached, "the screens reached, in order");
        }

        [Test]
        public void ChoosingAProvider_AsksTheDateOfBirthOnCreateAccount_ThenContinuesToHome()
        {
            ConsentThenLanding(out StartupSoftLandingPresenter landing);
            bool done = false;
            Welcome(() => done = true);
            Press(LoginWelcomePresenter.CanvasName, "Btn_" + AccountProvider.Google);
            Reach("Age (Create Account)", LoginCreateAccountPresenter.CanvasName);
            GameObject create = GameObject.Find(LoginCreateAccountPresenter.CanvasName);
            Deep(create.transform, "MonthField").GetComponent<InputField>().text = "06";
            Deep(create.transform, "YearField").GetComponent<InputField>().text = "1990";
            Press(LoginCreateAccountPresenter.CanvasName, "TermsCheck");      // the Create Account screen now needs the terms ticked before the button works
            Press(LoginCreateAccountPresenter.CanvasName, "Btn_CreateAccount");
            Assert.IsTrue(AgeGate.HasAnswered, "the date of birth is recorded");
            Assert.IsFalse(AgeGate.IsUnder13);
            Assert.IsTrue(done, "an adult's provider link finishes the flow");
            landing.PressContinueForTests();
            Assert.IsNotNull(_host.GetComponent<HomePagePresenter>());
            _reached.Add("Home");
            CollectionAssert.AreEqual(new[] { "Consent", "Landing", "Welcome", "Age (Create Account)", "Home" }, _reached);
        }

        [Test]
        public void AnUnder13Date_ShowsTheRestrictedScreen_WhichStillLeadsOn_AsAGuest()
        {
            ConsentThenLanding(out StartupSoftLandingPresenter landing);
            bool done = false;
            Welcome(() => done = true);
            Press(LoginWelcomePresenter.CanvasName, "Btn_" + AccountProvider.Google);
            GameObject create = GameObject.Find(LoginCreateAccountPresenter.CanvasName);
            DateTime now = AgeGate.TrustedNowUtc();
            Deep(create.transform, "MonthField").GetComponent<InputField>().text = now.Month.ToString("00");
            Deep(create.transform, "YearField").GetComponent<InputField>().text = (now.Year - 8).ToString();
            Press(LoginCreateAccountPresenter.CanvasName, "TermsCheck");      // the Create Account screen now needs the terms ticked before the button works
            Press(LoginCreateAccountPresenter.CanvasName, "Btn_CreateAccount");
            Reach("Restricted", LoginRestrictedPresenter.CanvasName);
            Press(LoginRestrictedPresenter.CanvasName, "Btn_Ok");
            Assert.IsTrue(done, "OK continues as a guest: no dead end");
            landing.PressContinueForTests();
            Assert.IsNotNull(_host.GetComponent<HomePagePresenter>());
        }

        [Test]
        public void DecliningThePrivacyChoices_StillReachesTheLanding()
        {
            bool done = false;
            ConsentPresenter.Show(_host, () => done = true, false, "DE");
            Press(ConsentPresenter.CanvasName, "Btn_Decline");
            Assert.IsTrue(done);
            var landing = _host.AddComponent<StartupSoftLandingPresenter>();
            landing.Initialize();
            Reach("Landing", StartupSoftLandingPresenter.CanvasName);
            ConsentChoices saved = ConsentStore.Load();
            Assert.IsFalse(saved.analytics || saved.crash, "DECLINE is respected");
        }
    
        [Test]
        public void AGuest_IsNotShownTheWelcomeScreenAgainOnEveryLaunch()
        {
            var offered = AccountProviderPolicy.Offered(AccountPlatform.Android, new ProviderAvailability { google = true });
            Assert.IsTrue(LoginFlow.ShouldShowWelcome(offered, false, false, true, LoginFlow.GuestChosen), "a first run shows the Welcome");
            ConsentThenLanding(out StartupSoftLandingPresenter landing);
            Welcome(() => { });
            Press(LoginWelcomePresenter.CanvasName, "Btn_PlayAsGuest");
            Assert.IsTrue(LoginFlow.GuestChosen, "Play as guest is remembered");
            Assert.IsFalse(LoginFlow.ShouldShowWelcome(offered, false, false, true, LoginFlow.GuestChosen), "the next launch goes straight on");
            Assert.IsTrue(LoginFlow.ShouldShowWelcome(offered, false, false, true, false), "a player who never chose guest still sees it");
        }

        [Test]
        public void TheOpeningStory_StartsOnceForAFreshPlayer_AndNeverAgainOnceSeen()
        {
            System.Reflection.MethodInfo incomplete = typeof(HomePagePresenter).GetMethod("IsOnboardingIncomplete", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(incomplete);
            Assert.IsTrue((bool)incomplete.Invoke(null, null), "a fresh profile has not seen the opening story");
            MyriadOfDragons.Data.SaveManager.SaveData.MarkChapterSeen(HomePagePresenter.TutorialOpeningStoryId);
            Assert.IsFalse((bool)incomplete.Invoke(null, null), "once seen (finished or skipped) it is never started again");
        }
    }
}
