using System.Collections;
using System.IO;
using System.Linq;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using MyriadOfDragons.Story;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Startup Continue routing for fresh, resumed and completed players. A fresh/incomplete player enters the approved
    /// opening Story through the one StoryGameplayHandoffAdapter; resumed/completed players bypass the one-shot opening.</summary>
    public sealed class StartupStoryRoutingPlayModeTests
    {
        private string _dir;
        private GameObject _host;
        private GameObject _eventSystem;
        private bool _reduceBefore;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDStartupStory_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            StoryOverlayPresenter.ResetTestHooks();
            _reduceBefore = MotionPolicy.ReduceMotion;
            MotionPolicy.ReduceMotion = true;
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceBefore;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                if (go != null && go.name == "StoryOverlayHost") Object.Destroy(go);
            if (GameBootstrap.Instance != null) GameBootstrap.Instance.ReturnToCityForTests();
            if (_host != null) Object.Destroy(_host);
            if (_eventSystem != null) Object.Destroy(_eventSystem);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private IEnumerator Continue(System.Action<PlayerProfile> seed)
        {
            if (EventSystem.current == null) _eventSystem = new GameObject("StartupStoryES", typeof(EventSystem));
            SaveManager.Load();
            seed?.Invoke(SaveManager.SaveData);
            _host = new GameObject("StartupStoryHost");
            _host.AddComponent<StartupSoftLandingPresenter>().PressContinueForTests();
            for (int i = 0; i < 6; i++) yield return null;
        }

        private static bool StoryOpen() => Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Any(g => g.name == "StoryOverlayHost");

        [UnityTest]
        public IEnumerator Fresh_Continue_OpensTheOpeningStory_ThroughOneAdapter_AndCompletionEventFiresOnce()
        {
            yield return Continue(p => { p.totalMatches = 0; });
            var home = _host.GetComponent<HomePagePresenter>();
            Assert.IsNotNull(home, "Continue builds Home.");
            Assert.IsTrue(StoryOpen(), "A fresh player enters the approved opening Story.");
            Assert.AreEqual(1, _host.GetComponents<StoryGameplayHandoffAdapter>().Length, "Exactly one handoff adapter.");
            Assert.AreSame(home.StoryHandoffAdapter, _host.GetComponent<StoryGameplayHandoffAdapter>());

            int completed = 0;
            home.TutorialStoryCompleted += () => completed++;
            Assert.AreEqual(0, completed, "Not completed before the Story ends.");

            GameObject.Find("StoryOverlayHost").transform.Find("StoryCanvas/Btn_Skip").GetComponent<Button>().onClick.Invoke();
            float waited = 0f;
            while (completed == 0 && waited < 5f) { waited += Time.unscaledDeltaTime; yield return null; }
            yield return null;
            home.StoryHandoffAdapter.Skip(); // a late duplicate signal must not re-fire

            Assert.AreEqual(1, completed, "The completed Story event is raised exactly once for FR to consume.");
            Assert.IsNull(GameObject.Find("CampaignMapCanvas"), "Home no longer routes Story completion into Campaign Stage 1-1; the consumer decides.");
            Assert.IsFalse(home.CampaignOnboardingActiveForTests);
        }

        [UnityTest]
        public IEnumerator Completed_Continue_BypassesTheOpening_AndShowsHome()
        {
            yield return Continue(p => { p.totalMatches = 3; });
            var home = _host.GetComponent<HomePagePresenter>();
            Assert.IsNotNull(home);
            Assert.IsFalse(StoryOpen(), "A completed player never replays the one-shot opening.");
            Assert.IsNull(home.StoryHandoffAdapter, "No adapter is created for a completed route.");
            Assert.IsNotNull(home.HomeCanvasObjectForTests, "Home is built (a Daily Login popup may sit on top for a returning player).");
        }

        [UnityTest]
        public IEnumerator Resumed_ProfileWithClaimedStageReward_BypassesTheOpening_EvenIfTheMatchCounterIsStale()
        {
            yield return Continue(p =>
            {
                p.totalMatches = 0; // counter not yet synced after a reconnect
                p.claimedStageRewardIds = new System.Collections.Generic.List<string> { "1-1" };
            });
            var home = _host.GetComponent<HomePagePresenter>();
            Assert.IsNotNull(home);
            Assert.IsFalse(StoryOpen(), "Existing progress means the opening was already played.");
            Assert.IsNull(home.StoryHandoffAdapter);
        }
    }
}
