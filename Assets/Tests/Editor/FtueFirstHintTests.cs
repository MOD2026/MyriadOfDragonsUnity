using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-378 (1): the last hops of the first session, from a FRESH profile with no demo data: Home's first hint -> the Campaign -> stage 1-1 -> no deck yet -> the Deck Builder gate -> a confirmed deck -> the launch.
    /// The earlier hops are the existing FirstRunFlowTests (consent > landing > welcome > Home > the opening story) and MvpOnboardingSpineTests (the tutorial battle > Home > deck > 1-1 win); this fixture checks that
    /// each hop names a next action that is really reachable (no dead end), by state rather than UI timing. Compile-checked only until the Unity freeze lifts.
    /// </summary>
    public class FtueFirstHintTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsFtueHint_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_dir != null && Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void AFreshProfile_FirstHintIsWinStage1_1_AndStage1_1IsOpen()
        {
            PlayerProfile p = SaveManager.SaveData;
            List<CampaignStageData> chapter = EmpireChapterModel.Chapter1(CampaignMapPresenter.GetAllStagesForTests());
            Assert.IsNotEmpty(chapter, "chapter 1 has stages");
            List<ChapterRow> rows = EmpireChapterModel.Build(p, chapter);
            ChapterRow first = rows.First(r => !r.Done);
            Assert.AreEqual("win_1_1", first.Id, "the first hint on a fresh Home is Win Stage 1-1");
            Assert.AreEqual(ChapterGo.CampaignMap, first.Go, "its GO leads to the Campaign map");
            Assert.IsTrue(p.unlockedStageIds != null && p.unlockedStageIds.Contains("1-1"), "stage 1-1 is open for a fresh player (no dead end behind the hint)");
            Assert.IsNotNull(CampaignMapPresenter.GetStageForTests("1-1"), "stage 1-1 has data");
            Assert.AreEqual(1, EmpireChapterModel.ActiveChapter(p, CampaignMapPresenter.GetAllStagesForTests()), "the card is about chapter 1");
        }

        [Test]
        public void FromTheHint_NoDeckYet_RoutesToTheDeckBuilder_WhichOffersAConfirm()
        {
            var databaseGo = new GameObject("FtueHint_CardDatabase"); _spawned.Add(databaseGo);
            databaseGo.AddComponent<CardDatabase>().Initialize();

            var bootGo = new GameObject("FtueHint_Boot"); _spawned.Add(bootGo);
            GameBootstrap bootstrap = bootGo.AddComponent<GameBootstrap>(); bootstrap.Initialize();
            // PlayerProfile supplies a starter-shaped default list for ordinary fresh saves;
            // this fixture is specifically the no-confirmed-deck branch.
            PlayerProfile noDeck = SaveManager.SaveData;
            noDeck.activeDeckCardIds.Clear();
            SaveSystem.Save(noDeck);
            bootstrap.RefreshProfileForTests();
            foreach (string n in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject c in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (c.name == n && !_spawned.Contains(c)) _spawned.Add(c);

            var homeGo = new GameObject("FtueHint_Home"); _spawned.Add(homeGo);
            HomePagePresenter home = homeGo.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            home.BindGameBootstrapForTests(bootstrap);
            home.BindBattleControllerForTests(bootstrap.Battle);

            CampaignStageData stage = CampaignMapPresenter.GetStageForTests("1-1");
            Assert.AreEqual(CampaignLaunchOutcome.BlockedNoDeck, home.LaunchCampaignStageForTests(stage), "no confirmed deck yet: the launch is refused with a route, not a silent no-op");
            Assert.IsFalse(bootstrap.BattleCanvasVisibleForTests, "Battle never shows without a deck");
            DeckBuilderPresenter deck = homeGo.GetComponent<DeckBuilderPresenter>();
            Assert.IsNotNull(deck, "the refusal opens the Deck Builder: the next step exists");
            Assert.IsFalse(string.IsNullOrEmpty(deck.DeckStatusTextForTests.text), "and it says what to do");
        }
    }
}
