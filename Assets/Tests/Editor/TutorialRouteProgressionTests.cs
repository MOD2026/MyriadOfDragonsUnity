using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Data;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    public class TutorialRouteProgressionTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsTutorialRoute_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            ReleaseFlags.SetTutorialEncountersV2ForTests(true);
        }

        [TearDown]
        public void TearDown()
        {
            ReleaseFlags.SetTutorialEncountersV2ForTests(null);
            foreach (GameObject go in _spawned)
                if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir))
                Directory.Delete(_scratchSaveDir, true);
        }

        private HomePagePresenter BuildHomeForRoute(string stageId)
        {
            GameObject databaseObject = new GameObject("TutorialRoute_CardDatabase");
            _spawned.Add(databaseObject);
            CardDatabase database = databaseObject.AddComponent<CardDatabase>();
            database.Initialize();

            GameObject bootstrapObject = new GameObject("TutorialRoute_GameBootstrap");
            _spawned.Add(bootstrapObject);
            GameBootstrap bootstrap = bootstrapObject.AddComponent<GameBootstrap>();
            bootstrap.Initialize();
            bootstrap.SetPendingCampaignStageForNextMatch(CampaignMapPresenter.GetStageForTests(stageId));
            bootstrap.StartApprovedTutorialBattle(false, stageId);

            GameObject homeObject = new GameObject("TutorialRoute_HomePagePresenter");
            _spawned.Add(homeObject);
            HomePagePresenter home = homeObject.AddComponent<HomePagePresenter>();
            home.BindBattleControllerForTests(bootstrap.Battle);
            home.BindGameBootstrapForTests(bootstrap);
            return home;
        }

        private static void Complete(HomePagePresenter home, bool victory)
        {
            home.NotifyMatchCompletedForTests(new MatchResult(victory, 3, 10, 30, 0, 30, string.Empty));
        }

        [Test]
        public void RouteWin_CreditsItsStageAndUnlocksTheNextRouteStage()
        {
            HomePagePresenter home = BuildHomeForRoute("1-1");
            Complete(home, true);
            PlayerProfile profile = SaveManager.SaveData;
            CollectionAssert.Contains(profile.claimedStageRewardIds, "1-1");
            CollectionAssert.Contains(profile.unlockedStageIds, "1-2");
        }

        [Test]
        public void FinalRouteWin_UnlocksNormalStageOneFourAfterTheRouteEnds()
        {
            HomePagePresenter home = BuildHomeForRoute("1-3");
            Complete(home, true);
            PlayerProfile profile = SaveManager.SaveData;
            CollectionAssert.Contains(profile.claimedStageRewardIds, "1-3");
            CollectionAssert.Contains(profile.unlockedStageIds, "1-4");
        }

        [Test]
        public void RouteDefeat_CreditsNothingAndUnlocksNothing()
        {
            HomePagePresenter home = BuildHomeForRoute("1-1");
            Complete(home, false);
            PlayerProfile profile = SaveManager.SaveData;
            CollectionAssert.DoesNotContain(profile.claimedStageRewardIds, "1-1");
            CollectionAssert.DoesNotContain(profile.unlockedStageIds, "1-2");
        }

        [Test]
        public void FlagOff_TutorialMatchKeepsTheExistingEarlyReturn()
        {
            ReleaseFlags.SetTutorialEncountersV2ForTests(false);
            HomePagePresenter home = BuildHomeForRoute("1-1");
            Complete(home, true);
            PlayerProfile profile = SaveManager.SaveData;
            CollectionAssert.DoesNotContain(profile.claimedStageRewardIds, "1-1");
            CollectionAssert.DoesNotContain(profile.unlockedStageIds, "1-2");
        }
    }
}
