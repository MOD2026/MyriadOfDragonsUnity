using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-1988 (P2114): pins VS's finding (P2106). A SAVED Deck-builder lineup (FormationSession, persisted in persistentDataPath/formation_session.json) is pre-placed at match start (GameBootstrap.ApplySessionLineup); then the AUTO formation is not offered (ShouldOfferAutoFormation is false while any player lane is occupied), so a
    /// one-unit lineup means a one-unit squad. The pure AutoFormation.Deploy, by contrast, tops up whatever room is left. Written, NOT run.
    /// </summary>
    public class FormationSessionLineupTests : CampaignFullDepthTestBase
    {
        private string _dir; private GameObject _dbGo;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MyriadFormationSession_" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir); SaveSystem.ResetCurrentProfileForTests();
            _dbGo = new GameObject("FormationSession_CardDatabase"); _dbGo.AddComponent<CardDatabase>().Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            if (_dbGo != null) Object.DestroyImmediate(_dbGo);
            PlayerBattleState.ClearShuffleSeedForTests(); SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (_dir != null && Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static void SaveOneUnitLineup(string cardId)
        {
            var preview = new FormationPreview(); preview.Place(CardDatabase.Instance.GetCard(cardId), Lane.Front);
            FormationSession.Capture(preview);      // sets the session and writes persistentDataPath/formation_session.json (the test isolation removes the file afterwards)
        }

        private (GameBootstrap boot, GameObject bootGo, GameObject homeGo) StartStage(string stageId)
        {
            var all = CampaignMapPresenter.GetAllStagesForTests().Where(s => s != null && s.stageId != null).Select(s => s.stageId).ToList();
            var profile = new PlayerProfile { cardCollection = new List<string>(StageWinRule.Starter), activeDeckCardIds = new List<string>(StageWinRule.Starter), stamina = 100, unlockedStageIds = all };
            GateTestSupport.EnsureGateAllowsChapter(profile, 1);
            SaveSystem.Save(profile); SaveSystem.ResetCurrentProfileForTests();
            PlayerBattleState.SetShuffleSeedForTests(1000);
            var bootGo = new GameObject("FormationSession_Boot"); GameBootstrap boot = bootGo.AddComponent<GameBootstrap>(); boot.Initialize(); boot.SetBattleCanvasVisible(false);
            var homeGo = new GameObject("FormationSession_Home"); HomePagePresenter home = homeGo.AddComponent<HomePagePresenter>();
            home.BindBattleControllerForTests(boot.Battle); home.BindGameBootstrapForTests(boot);
            CampaignStageData stage = CampaignMapPresenter.GetAllStagesForTests().First(s => s.stageId == stageId);
            Assert.AreEqual(CampaignLaunchOutcome.Launched, home.LaunchCampaignStageForTests(stage));
            return (boot, bootGo, homeGo);
        }

        private static int PlayerUnits(GameBootstrap b) => b.Battle.PlayerState.Lanes.Values.Sum(l => l.Cards.Count);

        [Test]
        public void ASavedOneUnitLineup_IsPrePlaced_AutoFormationDoesNothing_AndTheMatchStillStarts()
        {
            SaveOneUnitLineup("warrior"); Assert.IsTrue(FormationSession.HasAny);
            var (boot, bootGo, homeGo) = StartStage("1-1");
            try
            {
                Assert.AreEqual(1, PlayerUnits(boot), "the saved lineup is pre-placed: one unit");
                boot.AutoFormationForTests();
                Assert.AreEqual(1, PlayerUnits(boot), "the AUTO formation is not offered while a lane is occupied: it adds nothing");
                boot.StartBattleForTests();
                Assert.AreEqual(BattlePhase.Combat, boot.Battle.Phase, "the match still starts");
                Assert.AreEqual(1, PlayerUnits(boot), "and the squad fights with ONE unit");
            }
            finally { Object.DestroyImmediate(bootGo); Object.DestroyImmediate(homeGo); }
        }

        [Test]
        public void WithNoSavedLineup_AutoFormationFillsTheBoard()
        {
            Assert.IsFalse(FormationSession.HasAny, "the isolation removed every saved lineup");
            var (boot, bootGo, homeGo) = StartStage("1-1");
            try
            {
                Assert.AreEqual(0, PlayerUnits(boot), "nothing is pre-placed");
                boot.AutoFormationForTests(); Assert.Greater(PlayerUnits(boot), 1, "the AUTO formation deploys a squad");
            }
            finally { Object.DestroyImmediate(bootGo); Object.DestroyImmediate(homeGo); }
        }

        [Test]
        public void ThePureAutoFormationDeploy_TopsUpAPartiallyFilledBoard_TheGateIsInTheBootstrapNotInTheRule()
        {
            var go = new GameObject("PartialLineupCtl") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                BattleController c = go.AddComponent<BattleController>(); var eco = new BattleController.MatchEconomy(60, 60, 5000);
                List<Card> deck = StageWinRule.Starter.Select(id => CardDatabase.Instance.GetCard(id)).ToList();
                c.StartMatch(deck, deck.Select(x => x).ToList(), eco, eco, 1, null, null, null, 7, 7); c.DealFormationHand(c.PlayerState);
                Card first = c.PlayerState.Hand.First(h => h.Id == "warrior"); Assert.IsTrue(c.TryPlayCard(c.PlayerState, first, Lane.Front));
                AutoFormation.Deploy(c, c.PlayerState);
                Assert.Greater(c.PlayerState.Lanes.Values.Sum(l => l.Cards.Count), 1, "Deploy fills the remaining room by its rule");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test] public void TheIsolation_StartsEveryTestWithoutASavedLineup_AndTheFileLivesInPersistentDataPath() { Assert.IsFalse(FormationSession.HasAny); Assert.IsFalse(FormationSessionIsolation.FileExists()); StringAssert.EndsWith("formation_session.json", FormationSessionIsolation.Path); StringAssert.StartsWith(Application.persistentDataPath.Replace('\\', '/'), FormationSessionIsolation.Path.Replace('\\', '/')); }
    }
}
