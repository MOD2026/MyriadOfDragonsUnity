using System.Collections;
using System.IO;
using MyriadOfDragons.Save;
using MyriadOfDragons.Story;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace MyriadOfDragons.Tests.PlayMode
{
    /// <summary>Startup -> Continue routing: a fresh player (onboarding incomplete) goes straight to the tutorial Story with no
    /// other menu to find; a returning player lands on Home with no Story.</summary>
    public sealed class StartupContinueRoutingPlayModeTests
    {
        private string _saveDir;
        private GameObject _host;
        private GameObject _eventSystem;
        private bool _reduceMotionBefore;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "MoDStartupRoute_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveDir);
            SaveSystem.OverrideRootDirectoryForTests(_saveDir);
            SaveSystem.ResetCurrentProfileForTests();
            StoryOverlayPresenter.ResetTestHooks();
            _reduceMotionBefore = MotionPolicy.ReduceMotion;
            MotionPolicy.ReduceMotion = true;
            if (EventSystem.current == null) _eventSystem = new GameObject("StartupRouteEventSystem", typeof(EventSystem));
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceMotionBefore;
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                if (go != null && go.name == "StoryOverlayHost") Object.Destroy(go);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (GameBootstrap.Instance != null) GameBootstrap.Instance.ReturnToCityForTests();
            if (_host != null) Object.Destroy(_host);
            if (_eventSystem != null) Object.Destroy(_eventSystem);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
        }

        private IEnumerator ContinueFromStartup()
        {
            int waited = 0;
            while (GameBootstrap.Instance == null && waited++ < 240) yield return null;
            Assert.IsNotNull(GameBootstrap.Instance, "Setup: GameBootstrap auto-boots in Play Mode.");
            GameBootstrap.Instance.RefreshProfileForTests();
            // Earlier test classes in the same Play Mode session can leave Story hosts queued for deferred destruction;
            // GameObject.Find would then pick a stale one. Start from none.
            foreach (GameObject stale in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                if (stale != null && stale.name == "StoryOverlayHost") Object.DestroyImmediate(stale);
            _host = new GameObject("StartupRouteHost");
            var startup = _host.AddComponent<StartupSoftLandingPresenter>();
            yield return null;
            startup.PressContinueForTests();
            yield return null;
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator FreshPlayer_Continue_GoesStraightToTheTutorialStory()
        {
            Assert.IsTrue(SaveSystem.Save(new PlayerProfile()));
            SaveSystem.ResetCurrentProfileForTests();

            yield return ContinueFromStartup();

            GameObject story = GameObject.Find("StoryOverlayHost");
            Assert.IsNotNull(story, "Continue starts the tutorial Story for a fresh player, with no menu to discover.");
            Assert.AreEqual(HomePagePresenter.TutorialOpeningStoryId, StoryOverlayPresenter.LastPlayedSequenceIdForTests);

            // Story -> (skip) -> the approved tutorial battle (opening video -> Titan-Vein -> Formation).
            var storyPresenter = story.GetComponent<StoryOverlayPresenter>();
            var home = _host.GetComponent<HomePagePresenter>();
            storyPresenter.SkipForTests();
            int frames = 0;
            while (!(GameBootstrap.Instance != null && GameBootstrap.Instance.IsTutorialMatch) && frames++ < 60) yield return null;
            Assert.IsTrue(GameBootstrap.Instance != null && GameBootstrap.Instance.IsTutorialMatch, "Story completion starts the approved tutorial battle (waited " + frames + " frames).");
            Assert.IsNull(_host.GetComponent<CampaignMapPresenter>(), "The Story handoff does not open the Campaign map.");
        }

        [UnityTest]
        public IEnumerator ReturningPlayer_Continue_LandsOnHome_WithNoStory()
        {
            // Already claimed today, so the login Daily Login prompt has nothing to offer and Continue lands on Home.
            Assert.IsTrue(SaveSystem.Save(new PlayerProfile { totalMatches = 3, lastLoginClaimUtcDate = MyriadOfDragons.Season.DailyLoginQuestsService.UtcDayKey(System.DateTime.UtcNow) }));
            SaveSystem.ResetCurrentProfileForTests();

            yield return ContinueFromStartup();

            Assert.IsNull(GameObject.Find("StoryOverlayHost"), "A returning player is not forced through the tutorial.");
            GameObject homeCanvas = GameObject.Find("HomePageCanvas");
            Assert.IsNotNull(homeCanvas, "Continue lands on Home.");
            Assert.IsTrue(homeCanvas.activeInHierarchy);
        }
    }
}
