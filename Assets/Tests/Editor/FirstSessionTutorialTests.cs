using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using MyriadOfDragons.UI.GuidedTutorial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-515: the first-session route on the real screens. Each screen registers its anchors and removes them when it closes; a missing control is waited for (or skipped by the plain flow); the route completes from the real state; no overlay for a profile that already won Stage 1-1; the overlay never blocks Back or Settings; SKIP closes the tutorial and nothing else. Written, NOT run.</summary>
    public class FirstSessionTutorialTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratch;

        [SetUp]
        public void SetUp()
        {
            _scratch = Path.Combine(Path.GetTempPath(), "MoDFirstSession_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratch);
            SaveSystem.OverrideRootDirectoryForTests(_scratch);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            FirstSessionTutorial.ResetForTests();
            TutorialAnchors.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            FirstSessionTutorial.ResetForTests();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            GameObject c = GameObject.Find(GuidedTutorialOverlay.CanvasName); if (c != null) Object.DestroyImmediate(c);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            TutorialAnchors.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratch != null && Directory.Exists(_scratch)) Directory.Delete(_scratch, true);
        }

        private RectTransform Fake(string anchorId)
        {
            var go = new GameObject("Fake_" + anchorId, typeof(RectTransform), typeof(Image), typeof(Button)); _spawned.Add(go);
            var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(100f, 50f);
            TutorialAnchors.Register(anchorId, rt);
            return rt;
        }

        /// <summary>
        /// CR-577 (10209f6b5): the first step's STORY anchor is the Empire HUD's "Nav_Story" under an active "EmpireCanvas"; the driver re-registers or removes it on every Tick. A fake anchor registered by hand is removed by that Tick, so a test that wants the step on screen builds the real names.
        /// </summary>
        private RectTransform FakeEmpireWithNavStory()
        {
            var empireGo = new GameObject("EmpireCanvas"); _spawned.Add(empireGo);
            var navGo = new GameObject("Nav_Story", typeof(RectTransform), typeof(Image), typeof(Button)); navGo.transform.SetParent(empireGo.transform, false);
            var navRect = (RectTransform)navGo.transform; navRect.sizeDelta = new Vector2(100f, 50f);
            return navRect;
        }

        private static Button AnchorButton(string id)
        {
            return TutorialAnchors.TryGetRaw(id, out RectTransform rt) && rt != null ? rt.GetComponent<Button>() : null;
        }

        // ---------------------------------------------------------------- who runs it
        [Test]
        public void OnlyAFreshProfile_ThatHasNotWonStage11_AndNotFinishedOrSkipped_GetsTheRoute()
        {
            Assert.IsTrue(FirstSessionTutorial.ShouldRun(new PlayerProfile()));
            Assert.IsFalse(FirstSessionTutorial.ShouldRun(null));
            var claimed = new PlayerProfile(); claimed.claimedStageRewardIds.Add("1-1");
            Assert.IsFalse(FirstSessionTutorial.ShouldRun(claimed), "the Stage 1-1 reward is claimed");
            var unlocked = new PlayerProfile(); unlocked.unlockedStageIds.Add("1-2");
            Assert.IsFalse(FirstSessionTutorial.ShouldRun(unlocked), "Stage 1-2 is unlocked");
            FirstSessionTutorial.MarkFinished();
            Assert.IsFalse(FirstSessionTutorial.ShouldRun(new PlayerProfile()), "finished or skipped once: never again");
        }

        [Test]
        public void AProfileThatAlreadyWonStage11_GetsNoOverlay()
        {
            var won = new PlayerProfile(); won.claimedStageRewardIds.Add("1-1");
            Assert.IsNull(FirstSessionTutorial.EnsureStarted(won, new TutorialRouteValidators()));
            Assert.IsNull(GameObject.Find(GuidedTutorialOverlay.CanvasName), "no overlay canvas");
            Assert.IsNull(FirstSessionTutorial.Current);
        }

        // ---------------------------------------------------------------- the screens register and unregister their anchors
        [Test]
        public void Home_RegistersTheStoryTile_AndTheCampaignMapItsStageNode_AndBothAreGoneAfterClose()
        {
            var go = new GameObject("FirstSession_Home"); _spawned.Add(go);
            var home = go.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            Assert.IsTrue(TutorialAnchors.TryGet(TutorialAnchorIds.EmpireStory, out RectTransform story), "Home registers its STORY tile");
            Assert.NotNull(story.GetComponent<Button>(), "a real button: a tap on it is reported to the flow");

            home.OpenStoryCampaignForTests();
            Assert.IsTrue(TutorialAnchors.TryGet(TutorialAnchorIds.CampaignStage1_1, out _), "the Campaign map registers its Stage 1-1 node");

            CampaignMapPresenter campaign = go.GetComponent<CampaignMapPresenter>(); Assert.NotNull(campaign);
            Object.DestroyImmediate(campaign);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            Assert.IsFalse(TutorialAnchors.TryGet(TutorialAnchorIds.CampaignStage1_1, out _), "the Campaign anchor is gone after the map closes");

            Object.DestroyImmediate(go);
            Assert.IsFalse(TutorialAnchors.TryGet(TutorialAnchorIds.EmpireStory, out _), "the STORY anchor is gone after Home closes");
        }

        [Test]
        public void TheBattleScreen_RegistersItsHandRingsLegendEnergyClashAndButtons_AndTheyAreGoneAfterClose()
        {
            var go = new GameObject("FirstSession_Battle"); _spawned.Add(go);
            GameBootstrap bootstrap = go.AddComponent<GameBootstrap>();
            bootstrap.Initialize();
            foreach (string n in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject c in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (c.name == n && !_spawned.Contains(c)) _spawned.Add(c);
            bootstrap.SetBattleCanvasVisible(true);
            Canvas.ForceUpdateCanvases();
            string[] ids =
            {
                TutorialAnchorIds.FormationHand, TutorialAnchorIds.FormationRings, TutorialAnchorIds.FormationLaneLegend, TutorialAnchorIds.BattleEnergy, TutorialAnchorIds.BattleClashCounter,
                TutorialAnchorIds.FormationAutoFormation, TutorialAnchorIds.FormationStartBattle, TutorialAnchorIds.BattleButton,
            };
            foreach (string id in ids) Assert.IsTrue(TutorialAnchors.TryGetRaw(id, out RectTransform rt) && rt != null, id + " is registered by the battle screen");
            Assert.NotNull(AnchorButton(TutorialAnchorIds.FormationLaneLegend), "the legend anchor reports a tap");

            Object.DestroyImmediate(go);
            foreach (string id in ids) Assert.IsFalse(TutorialAnchors.TryGet(id, out _), id + " is gone after the battle screen closes");
        }

        // ---------------------------------------------------------------- the route: waiting, validators, completion
        [Test]
        public void AControlThatIsNotOnScreenYet_IsWaitedFor_TheOverlayIsHiddenUntilItAppears_AndThePlainFlowSkipsIt()
        {
            var validators = new TutorialRouteValidators();
            GuidedTutorialFlow plain = TutorialRoute.Build(validators, true);
            plain.Start();
            Assert.AreEqual(TutorialFlowState.Completed, plain.State, "the plain flow passes over every step whose control is missing");

            FirstSessionTutorialDriver d = FirstSessionTutorial.EnsureStarted(new PlayerProfile(), validators);
            Assert.NotNull(d);
            Assert.AreEqual(TutorialFlowState.Running, d.Flow.State, "the driver waits instead of skipping");
            Assert.AreEqual(TutorialAnchorIds.EmpireStory, d.Flow.Current.AnchorId);
            Assert.IsFalse(d.Overlay.Visible, "nothing is shown over a screen that does not have the control");
            FakeEmpireWithNavStory(); d.Tick();
            Assert.IsTrue(d.Overlay.Visible, "shown once the control is on screen");
            Assert.IsTrue(d.Overlay.HasHoleForTests, "pointing at it");
        }

        [Test]
        public void TheRoute_CompletesFromTheRealState_AsTheShippedFourStepRoute_AndIsRecordedAsFinished()
        {
            // CR-645 (4b1afdf86): the shipped route is Ftue.BuildRoute. With no deck the FirstRunDeckGuide runs, so the stage and PLAY steps are not in this route: after STORY the next step is the battle button (P2345: no in-battle placement step).
            bool story = false, card = false, battle = false;
            var v = new TutorialRouteValidators { StoryOpened = () => story, CardPlaced = () => card, BattleStarted = () => battle };
            FirstSessionTutorialDriver d = FirstSessionTutorial.EnsureStarted(new PlayerProfile(), v);
            FakeEmpireWithNavStory(); d.Tick();
            Assert.AreEqual(TutorialAnchorIds.EmpireStory, d.Flow.Current.AnchorId, "the Story did not open yet");
            story = true; Fake(TutorialAnchorIds.BattleButton); d.Tick();
            Assert.AreEqual(TutorialAnchorIds.BattleButton, d.Flow.Current.AnchorId, "after STORY: the battle button (the formation is set in the Deck builder, the squad is already standing)");
            battle = true; d.Tick();
            Assert.AreEqual(TutorialFlowState.Running, d.Flow.State, "the two Info steps remain");
            Assert.IsTrue(d.Flow.Continue(), "the simultaneous-clash callout"); Assert.IsTrue(d.Flow.Continue(), "the AUTO hint");
            Assert.AreEqual(TutorialFlowState.Completed, d.Flow.State);
            Assert.IsTrue(FirstSessionTutorial.Finished, "it does not come back");
            Assert.IsFalse(FirstSessionTutorial.ShouldRun(new PlayerProfile()));
        }

        [Test]
        public void TheOverlay_NeverBlocksBackOrSettings_AndSkipOnlyClosesTheTutorial()
        {
            var profile = new PlayerProfile();
            var claimedBefore = new List<string>(profile.claimedStageRewardIds); var unlockedBefore = new List<string>(profile.unlockedStageIds);
            FirstSessionTutorialDriver d = FirstSessionTutorial.EnsureStarted(profile, new TutorialRouteValidators());
            FakeEmpireWithNavStory(); d.Tick();
            Assert.IsFalse(d.Overlay.BlocksInput, "the dimming lets every tap through");
            foreach (Image dim in d.Overlay.DimsForTests) Assert.IsFalse(dim.raycastTarget, dim.name + " does not catch taps");
            Assert.IsTrue(d.Overlay.SkipButtonForTests.gameObject.activeInHierarchy, "SKIP is always reachable");
            d.Flow.Skip();
            Assert.IsTrue(d.Ended); Assert.IsTrue(FirstSessionTutorial.Finished, "skipped once: not offered again");
            CollectionAssert.AreEqual(claimedBefore, profile.claimedStageRewardIds, "SKIP records no win");
            CollectionAssert.AreEqual(unlockedBefore, profile.unlockedStageIds, "SKIP unlocks nothing");
        }
    }
}
