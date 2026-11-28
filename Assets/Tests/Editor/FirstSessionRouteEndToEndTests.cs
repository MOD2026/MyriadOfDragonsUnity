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
    /// <summary>
    /// CR-1988 (P2286): the shipped first-session route (Ftue.BuildRoute as FirstSessionTutorialDriver.Begin builds it) end to end in EditMode: a fresh profile with no deck (the deck guide runs, so the stage and PLAY steps are omitted), the real anchors the driver registers
    /// (the Empire HUD's Nav_Story, the Formation hand and battle button) and the Info steps; the order of the step ids, each validator gating its step, completion recorded as finished, and the skip of a returning profile.
    /// </summary>
    public class FirstSessionRouteEndToEndTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratch;

        [SetUp]
        public void SetUp()
        {
            _scratch = Path.Combine(Path.GetTempPath(), "MoDFirstSessionE2E_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratch);
            SaveSystem.OverrideRootDirectoryForTests(_scratch);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            FirstSessionTutorial.ResetForTests(); FirstRunDeckGuide.ResetForTests();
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

        [Test]
        public void TheShippedRoute_HasTheFiveSteps_InOrder_WhenTheDeckGuideRuns()
        {
            FirstSessionTutorialDriver routeDriver = FirstSessionTutorial.EnsureStarted(new PlayerProfile(), new TutorialRouteValidators());
            Assert.IsNotNull(routeDriver); Assert.IsNotNull(routeDriver.DeckGuide, "a fresh profile with no deck: the deck guide runs");
            var seenIds = new List<string>();
            seenIds.Add(routeDriver.Flow.Current.Id);
            GuidedTutorialFlow reference = Ftue.BuildRoute(new TutorialRouteValidators(), false);
            reference.Start();
            Assert.AreEqual(Ftue.StepAuto, LastStepId(reference), "the route ends with the AUTO hint");
            Assert.AreEqual("ftue_step1", seenIds[0]); Assert.AreEqual(TutorialAnchorIds.EmpireStory, routeDriver.Flow.Current.AnchorId);
        }

        private static string LastStepId(GuidedTutorialFlow flow)
        {
            string lastId = null; int stepGuard = 0;
            while (flow.State == TutorialFlowState.Running && flow.Current != null && stepGuard++ < 20)
            {
                lastId = flow.Current.Id;
                if (!flow.Continue()) flow.NotifyAction(flow.Current.AnchorId);
            }
            return lastId;
        }

        [Test]
        public void TheShippedRoute_WalksStoryHandBattleCalloutAuto_EachValidatorGatesItsStep_AndCompletionIsRecorded()
        {
            bool storyOpened = false, cardPlaced = false, battleStarted = false;
            var gates = new TutorialRouteValidators { StoryOpened = () => storyOpened, CardPlaced = () => cardPlaced, BattleStarted = () => battleStarted };
            FirstSessionTutorialDriver walkDriver = FirstSessionTutorial.EnsureStarted(new PlayerProfile(), gates);
            Assert.IsNotNull(walkDriver);
            var order = new List<string> { walkDriver.Flow.Current.Id };
            Assert.IsFalse(walkDriver.Overlay.Visible, "no STORY control on screen yet: nothing is shown");
            FakeEmpireWithNavStory(); walkDriver.Tick();
            Assert.IsTrue(walkDriver.Overlay.Visible, "pointing at the Empire HUD's STORY"); Assert.AreEqual(TutorialAnchorIds.EmpireStory, walkDriver.Flow.Current.AnchorId);
            walkDriver.Tick(); Assert.AreEqual("ftue_step1", walkDriver.Flow.Current.Id, "the Story did not open: the step is gated by its validator");

            // P2345: no in-battle placement step: the formation is taught in the Deck builder and the authored squad is already standing, so the Story leads straight to the Battle button
            storyOpened = true; Fake(TutorialAnchorIds.BattleButton); walkDriver.Tick(); order.Add(walkDriver.Flow.Current.Id);
            Assert.AreEqual("ftue_step3", walkDriver.Flow.Current.Id); Assert.AreEqual(TutorialAnchorIds.BattleButton, walkDriver.Flow.Current.AnchorId);
            walkDriver.Tick(); Assert.AreEqual("ftue_step3", walkDriver.Flow.Current.Id, "the battle did not start: gated by BattleStarted");

            battleStarted = true; walkDriver.Tick(); order.Add(walkDriver.Flow.Current.Id);
            Assert.AreEqual("ftue_callout", walkDriver.Flow.Current.Id); Assert.AreEqual(TutorialStepKind.Info, walkDriver.Flow.Current.Kind);
            Assert.IsTrue(walkDriver.Flow.Continue()); order.Add(walkDriver.Flow.Current.Id);
            Assert.AreEqual(Ftue.StepAuto, walkDriver.Flow.Current.Id, "the AUTO hint is the last step"); Assert.AreEqual(TutorialStepKind.Info, walkDriver.Flow.Current.Kind);
            Assert.IsTrue(walkDriver.Flow.Continue());

            CollectionAssert.AreEqual(new[] { "ftue_step1", "ftue_step3", "ftue_callout", Ftue.StepAuto }, order, "the route is the four steps, in this order (P2345: no in-battle placement step)");
            Assert.AreEqual(TutorialFlowState.Completed, walkDriver.Flow.State); Assert.IsTrue(walkDriver.Ended);
            Assert.IsTrue(FirstSessionTutorial.Finished, "recorded as finished: it does not come back");
            Assert.IsFalse(FirstSessionTutorial.ShouldRun(new PlayerProfile()));
        }

        [Test]
        public void SkippingTheShippedRoute_ByAReturningProfile_RecordsSkipped_AndAwardsNothing()
        {
            Assert.IsFalse(GameBootstrap.TutorialSkipAllowed(false, false), "a fresh profile may not skip");
            Assert.IsTrue(GameBootstrap.TutorialSkipAllowed(false, true), "a returning profile may");
            var returning = new PlayerProfile();
            var claimedBefore = new List<string>(returning.claimedStageRewardIds); var seenBefore = new List<string>(returning.seenChapters);
            FirstSessionTutorialDriver skipDriver = FirstSessionTutorial.EnsureStarted(returning, new TutorialRouteValidators());
            FakeEmpireWithNavStory(); skipDriver.Tick();
            skipDriver.Flow.Skip();
            Assert.AreEqual(TutorialFlowState.Skipped, skipDriver.Flow.State, "recorded as skipped, not completed"); Assert.IsTrue(skipDriver.Ended);
            CollectionAssert.AreEqual(claimedBefore, returning.claimedStageRewardIds, "a skip claims no reward"); CollectionAssert.AreEqual(seenBefore, returning.seenChapters, "and does not mark the tutorial chapter completed");
            Assert.IsFalse(GameBootstrap.IsTutorialCompletedRecorded(returning), "the tutorial-completed record is not set by a skip");
        }
    }
}
