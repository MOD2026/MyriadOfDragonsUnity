using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>P0 playability: the Campaign never lands the player on a Gate-blocked chapter, and an existing save can replay
    /// the tutorial from Settings without any progress reset.</summary>
    public class PlayableFrontierAndReplayTutorialTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDFrontier_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            GameObject s = GameObject.Find("SettingsCanvas"); if (s != null) Object.DestroyImmediate(s);
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void GateBlockedChapter2Frontier_DoesNotBecomeTheLandingChapter_UntilGateL3()
        {
            var profile = new PlayerProfile { gateLevel = 1, unlockedStageIds = new List<string> { "1-1", "1-2", "2-1" } };
            Assert.AreEqual(1, CampaignMapPresenter.ResolveDisplayChapterForTests(profile),
                "Chapter 2 is Gate-blocked: the map opens on the latest playable Chapter 1 stage.");

            profile.gateLevel = 0; // stale/zero Gate data
            Assert.AreEqual(1, CampaignMapPresenter.ResolveDisplayChapterForTests(profile), "Stage 1-1 is the floor for a stale profile.");

            profile.gateLevel = 3; // the unchanged Gate L3 requirement
            Assert.AreEqual(2, CampaignMapPresenter.ResolveDisplayChapterForTests(profile), "Gate L3 opens Chapter 2 exactly as before.");
        }

        [Test]
        public void GateBlockedFrontier_MapShowsPlayableChapter1_WithItsClearedStagesLaunchable()
        {
            SaveSystem.CurrentProfile.gateLevel = 1;
            SaveSystem.CurrentProfile.unlockedStageIds = new List<string> { "1-1", "1-2", "1-3", "2-1" };
            var go = new GameObject("FrontierCampaign");
            _spawned.Add(go);
            var campaign = go.AddComponent<CampaignMapPresenter>();
            campaign.Initialize(onBackToHome: null, onLaunchBattle: _ => CampaignLaunchOutcome.Launched);

            Transform canvas = GameObject.Find("CampaignMapCanvas").transform;
            var nodes = canvas.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToList();
            foreach (string playable in new[] { "StageNode_1-1", "StageNode_1-2", "StageNode_1-3" })
                Assert.Contains(playable, nodes, "Previously cleared/unlocked playable stages stay reachable.");
            Assert.IsFalse(nodes.Contains("StageNode_2-1"), "The Gate-blocked Chapter 2 stage is not the landing page.");
            Assert.IsFalse(CampaignMapPresenter.IsStageBlockedByGateForTests(CampaignMapPresenter.GetStageForTests("1-3")));
        }

        [Test]
        public void Settings_ReplayTutorial_RestartsTheTutorialWithoutTouchingProgress()
        {
            var profile = SaveSystem.CurrentProfile;
            profile.totalMatches = 5;
            profile.unlockedStageIds = new List<string> { "1-1", "1-2" };
            profile.claimedStageRewardIds = new List<string> { "1-1" };
            int goldBefore = profile.gold;

            var go = new GameObject("ReplayHome");
            _spawned.Add(go);
            var home = go.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            home.OpenSettingsForTests();

            GameObject settings = GameObject.Find("SettingsCanvas");
            Assert.IsNotNull(settings, "Settings opens.");
            Button replay = settings.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Btn_ReplayTutorial");
            Assert.IsNotNull(replay, "Settings offers REPLAY TUTORIAL for an existing save.");
            Assert.IsTrue(replay.interactable);

            // Home no longer routes Story completion into Campaign; a consumer of TutorialStoryCompleted (FR in production) decides.
            home.TutorialStoryCompleted += home.EnterCampaignOnboardingForTests;
            replay.onClick.Invoke();
            Assert.IsNull(GameObject.Find("SettingsCanvas"), "Settings closes.");
            // MS-CC11-004: the Story hands off to real Campaign Stage 1-1, never directly to
            // GameBootstrap's offline scripted tutorial battle.
            Assert.IsTrue(home.CampaignOnboardingActiveForTests, "The tutorial restarts into real Campaign onboarding.");
            Assert.IsNotNull(GameObject.Find("CampaignMapCanvas"), "The Story hands off to the real Campaign map.");

            PlayerProfile after = SaveSystem.CurrentProfile;
            CollectionAssert.AreEqual(new[] { "1-1", "1-2" }, after.unlockedStageIds, "Progress is not reset.");
            CollectionAssert.AreEqual(new[] { "1-1" }, after.claimedStageRewardIds);
            Assert.AreEqual(5, after.totalMatches);
            Assert.AreEqual(goldBefore, after.gold);
        }
    }
}
