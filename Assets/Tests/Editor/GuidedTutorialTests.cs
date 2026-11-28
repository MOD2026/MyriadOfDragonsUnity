using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.UI;
using MyriadOfDragons.UI.GuidedTutorial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>The guided-tutorial framework: intended-action gating, validate-before-advance, immediate feedback, Skip / Continue / replay,
    /// dimming that leaves the target uncovered, and Reduced Motion. Framework only - no screen is wired to it yet.</summary>
    public class GuidedTutorialTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private bool _reduceBefore;

        [SetUp]
        public void SetUp()
        {
            _reduceBefore = MotionPolicy.ReduceMotion;
            MotionPolicy.ReduceMotion = false;
            TutorialAnchors.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceBefore;
            TutorialAnchors.Clear();
            GameObject c = GameObject.Find(GuidedTutorialOverlay.CanvasName); if (c != null) Object.DestroyImmediate(c);
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private Button MakeTarget(string name, string anchorId, Vector2 anchorMin, Vector2 anchorMax)
        {
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("TutTargetCanvas_" + name, new Vector2(1920f, 1080f));
            _spawned.Add(canvas.gameObject);
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(canvas.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            TutorialAnchors.Register(anchorId, rt);
            return go.GetComponent<Button>();
        }

        private static GuidedTutorialStep Act(string id, string anchor, System.Func<bool> validate = null) =>
            new GuidedTutorialStep { Id = id, AnchorId = anchor, Prompt = "Tap " + id, Validate = validate };

        // ------------------------------------------------------------ flow logic

        [Test]
        public void OnlyTheIntendedControlAdvances_AWrongControlIsRefusedWithFeedback()
        {
            var flow = new GuidedTutorialFlow(new[] { Act("campaign", "Home.Campaign"), Act("stage", "Campaign.Stage1_1") });
            var feedback = new List<(bool ok, string msg)>();
            flow.Feedback += (s, ok, m) => feedback.Add((ok, m));
            flow.Start();

            Assert.IsFalse(flow.NotifyAction("Campaign.Stage1_1"), "The next step's control is not accepted early.");
            Assert.IsFalse(flow.NotifyAction("Home.Shop"));
            Assert.AreEqual(0, flow.Index);
            Assert.AreEqual(2, feedback.Count);
            Assert.IsTrue(feedback.All(f => !f.ok && f.msg == "Tap the highlighted control."));

            Assert.IsTrue(flow.NotifyAction("Home.Campaign"));
            Assert.AreEqual(1, flow.Index);
            Assert.IsTrue(feedback.Last().ok, "Success feedback fires immediately on the accepted action.");
        }

        [Test]
        public void ASuccessCheckRunsBeforeAdvancing_AFailedCheckKeepsTheStepAndSaysSo()
        {
            bool done = false;
            var flow = new GuidedTutorialFlow(new[] { Act("deck", "DeckBuilder.Confirm", () => done), Act("battle", "Formation.Start") });
            string last = null;
            flow.Feedback += (s, ok, m) => last = m;
            flow.Start();

            Assert.IsFalse(flow.NotifyAction("DeckBuilder.Confirm"), "The right control but the outcome is not there yet.");
            Assert.AreEqual(0, flow.Index);
            Assert.AreEqual(flow.Current.FailureFeedback, last);

            done = true;
            Assert.IsTrue(flow.NotifyAction("DeckBuilder.Confirm"));
            Assert.AreEqual(1, flow.Index);
            Assert.AreEqual("Nice!", last);
        }

        [Test]
        public void InfoStepsAdvanceOnlyThroughContinue_ActionStepsIgnoreContinue()
        {
            var flow = new GuidedTutorialFlow(new[]
            {
                new GuidedTutorialStep { Id = "intro", Kind = TutorialStepKind.Info, Prompt = "Welcome" },
                Act("go", "Home.Campaign"),
            });
            flow.Start();
            Assert.IsFalse(flow.NotifyAction("Home.Campaign"), "An Info step is not advanced by a control tap.");
            Assert.IsTrue(flow.Continue());
            Assert.AreEqual(1, flow.Index);
            Assert.IsFalse(flow.Continue(), "Continue does nothing on an Action step.");
            Assert.AreEqual(1, flow.Index);
        }

        [Test]
        public void SkipEndsTheRun_AndReplayRestartsFromStepOneFromAnyEndState()
        {
            var flow = new GuidedTutorialFlow(new[] { Act("a", "A"), Act("b", "B") });
            int skipped = 0, completed = 0;
            flow.Skipped += () => skipped++;
            flow.Completed += () => completed++;

            flow.Start();
            flow.Skip();
            Assert.AreEqual(TutorialFlowState.Skipped, flow.State);
            Assert.AreEqual(1, skipped);
            Assert.IsFalse(flow.NotifyAction("A"), "Nothing is accepted after Skip.");

            flow.Restart();
            Assert.AreEqual(TutorialFlowState.Running, flow.State);
            Assert.AreEqual(0, flow.Index);
            Assert.IsTrue(flow.NotifyAction("A"));
            Assert.IsTrue(flow.NotifyAction("B"));
            Assert.AreEqual(TutorialFlowState.Completed, flow.State);
            Assert.AreEqual(1, completed);

            flow.Restart();
            Assert.AreEqual(TutorialFlowState.Running, flow.State);
            Assert.AreEqual(0, flow.Index, "Replay works after a completed run too.");
        }

        [Test]
        public void Anchors_ResolveOnlyLiveActiveControls()
        {
            Button b = MakeTarget("Live", "Live.Anchor", new Vector2(0.4f, 0.4f), new Vector2(0.6f, 0.5f));
            Assert.IsTrue(TutorialAnchors.TryGet("Live.Anchor", out RectTransform rt));
            Assert.AreSame(b.transform, rt);
            b.gameObject.SetActive(false);
            Assert.IsFalse(TutorialAnchors.TryGet("Live.Anchor", out _), "A hidden control is not a target.");
            Object.DestroyImmediate(b.gameObject);
            Assert.IsFalse(TutorialAnchors.TryGet("Live.Anchor", out _), "A destroyed control is not a target.");
            Assert.IsFalse(TutorialAnchors.TryGet("Never.Registered", out _));
        }

        // ------------------------------------------------------------ overlay

        [Test]
        public void DimRects_SurroundTheTargetWithoutCoveringIt()
        {
            var hole = Rect.MinMaxRect(0.40f, 0.40f, 0.60f, 0.50f);
            Rect[] dims = GuidedTutorialOverlay.ComputeDimRects(hole);
            foreach (Rect d in dims) Assert.IsFalse(d.Overlaps(hole), "No dim rect overlaps the target.");
            float area = dims.Sum(d => d.width * d.height);
            Assert.AreEqual(1f - hole.width * hole.height, area, 1e-4f, "Everything else is dimmed, exactly once.");

            Rect[] noHole = GuidedTutorialOverlay.ComputeDimRects(null);
            Assert.AreEqual(1f, noHole.Sum(d => d.width * d.height), 1e-4f, "With no target the whole screen is dimmed.");
        }

        [Test]
        public void Overlay_HighlightsTheRealTarget_ShowsAnchoredGuidance_AndOnlyTheTargetsOwnClickAdvances()
        {
            Button target = MakeTarget("Stage", "Campaign.Stage1_1", new Vector2(0.42f, 0.40f), new Vector2(0.58f, 0.48f));
            Button other = MakeTarget("Other", "Home.Shop", new Vector2(0.05f, 0.05f), new Vector2(0.2f, 0.12f));
            bool launched = false;
            var flow = new GuidedTutorialFlow(new[]
            {
                new GuidedTutorialStep { Id = "stage", AnchorId = "Campaign.Stage1_1", Prompt = "Open Stage 1-1", Validate = () => launched },
                Act("done", "Home.Shop"),
            });
            GameObject host = new GameObject("TutHost"); _spawned.Add(host);
            GuidedTutorialOverlay overlay = GuidedTutorialOverlay.Begin(host, flow);

            Assert.IsTrue(overlay.HasHoleForTests);
            Assert.AreEqual("Open Stage 1-1", overlay.PromptTextForTests.text, "The prompt is attached to the control, not a separate narration panel.");
            Assert.IsTrue(overlay.PointerForTests.gameObject.activeSelf && overlay.PulseForTests.gameObject.activeSelf, "Anchored pointer and pulse ring.");
            Assert.IsTrue(overlay.DimsForTests.All(d => d.raycastTarget), "Everything outside the hole blocks input.");
            Assert.IsFalse(overlay.PulseForTests.GetComponent<Image>().raycastTarget, "The ring never takes the tap.");
            Rect hole = overlay.HoleForTests;
            foreach (Image d in overlay.DimsForTests)
            {
                var r = d.rectTransform;
                Assert.IsFalse(Rect.MinMaxRect(r.anchorMin.x, r.anchorMin.y, r.anchorMax.x, r.anchorMax.y).Overlaps(hole), d.name + " leaves the target uncovered.");
            }

            other.onClick.Invoke();   // the player's wrong control (its own handler runs; the tutorial must not advance)
            Assert.AreEqual(0, flow.Index);

            target.onClick.Invoke();  // right control, but the launch has not happened: validation refuses
            Assert.AreEqual(0, flow.Index);
            StringAssert.Contains("try again", overlay.FeedbackTextForTests.text);

            launched = true;
            target.onClick.Invoke();  // right control and the outcome exists: advance, with immediate feedback
            Assert.AreEqual(1, flow.Index);
            Assert.AreEqual("Nice!", overlay.FeedbackTextForTests.text, "Immediate feedback survives the step change.");
            Assert.AreEqual("Tap done", overlay.PromptTextForTests.text, "Now pointing at the next real control.");
        }

        [Test]
        public void SkipAndContinueAreReachable_AndReplayRebuildsTheOverlayAfterASkip()
        {
            MakeTarget("Stage", "Campaign.Stage1_1", new Vector2(0.42f, 0.40f), new Vector2(0.58f, 0.48f));
            var flow = new GuidedTutorialFlow(new[]
            {
                new GuidedTutorialStep { Id = "intro", Kind = TutorialStepKind.Info, Prompt = "Welcome, commander" },
                Act("stage", "Campaign.Stage1_1"),
            });
            GameObject host = new GameObject("TutHost2"); _spawned.Add(host);
            GuidedTutorialOverlay overlay = GuidedTutorialOverlay.Begin(host, flow);

            Assert.IsFalse(overlay.HasHoleForTests, "An anchorless Info step highlights nothing.");
            Assert.IsTrue(overlay.ContinueButtonForTests.gameObject.activeSelf, "Continue is offered on an Info step.");
            Assert.IsTrue(overlay.SkipButtonForTests.gameObject.activeSelf && overlay.SkipButtonForTests.interactable, "Skip is always reachable.");
            Assert.IsTrue(overlay.SkipButtonForTests.targetGraphic.raycastTarget);

            overlay.ContinueButtonForTests.onClick.Invoke();
            Assert.AreEqual(1, flow.Index);
            Assert.IsFalse(overlay.ContinueButtonForTests.gameObject.activeSelf, "No Continue on an Action step.");

            overlay.SkipButtonForTests.onClick.Invoke();
            Assert.AreEqual(TutorialFlowState.Skipped, flow.State);
            Assert.IsNull(GameObject.Find(GuidedTutorialOverlay.CanvasName), "Skip removes the overlay and its dimming.");

            overlay.Replay();
            Assert.IsNotNull(GameObject.Find(GuidedTutorialOverlay.CanvasName), "Replay brings the overlay back.");
            Assert.AreEqual(0, flow.Index);
            Assert.AreEqual("Welcome, commander", overlay.PromptTextForTests.text);
        }

        [Test]
        public void ReducedMotion_KeepsTheRingAndPointerStatic_ButStillShowsThem()
        {
            Button target = MakeTarget("Stage", "Campaign.Stage1_1", new Vector2(0.42f, 0.40f), new Vector2(0.58f, 0.48f));
            var flow = new GuidedTutorialFlow(new[] { Act("stage", "Campaign.Stage1_1") });
            GameObject host = new GameObject("TutHost3"); _spawned.Add(host);

            MotionPolicy.ReduceMotion = true;
            GuidedTutorialOverlay overlay = GuidedTutorialOverlay.Begin(host, flow);
            Assert.IsFalse(overlay.AnimatesForTests, "No pulse or bob under Reduced Motion.");
            Assert.AreEqual(Vector3.one, overlay.PulseForTests.localScale, "The ring is drawn at rest.");
            Assert.IsTrue(overlay.PulseForTests.gameObject.activeSelf && overlay.PointerForTests.gameObject.activeSelf, "Guidance is still shown.");
            Assert.IsTrue(target != null);
        }

        // ------------------------------------------------------------ final-step feedback

        [Test]
        public void TheFinalStep_ShowsItsSuccessFeedbackBeforeTheOverlayCloses_WithNothingDimmedOrBlocked()
        {
            Button last = MakeTarget("Result", "Battle.ResultContinue", new Vector2(0.40f, 0.10f), new Vector2(0.60f, 0.18f));
            var flow = new GuidedTutorialFlow(new[]
            {
                new GuidedTutorialStep { Id = "result", AnchorId = "Battle.ResultContinue", Prompt = "Tap to continue", SuccessFeedback = TutorialRoute.FinalSuccessFeedback },
            });
            GameObject host = new GameObject("TutFinal"); _spawned.Add(host);
            GuidedTutorialOverlay overlay = GuidedTutorialOverlay.Begin(host, flow);

            last.onClick.Invoke();

            Assert.AreEqual(TutorialFlowState.Completed, flow.State);
            Assert.IsNotNull(GameObject.Find(GuidedTutorialOverlay.CanvasName), "The overlay is still up so the feedback can be read.");
            Assert.IsTrue(overlay.ClosingForTests);
            Assert.AreEqual(TutorialRoute.FinalSuccessFeedback, overlay.FeedbackTextForTests.text, "The final success is visible.");
            Assert.IsTrue(overlay.DimsForTests.All(d => !d.gameObject.activeSelf), "No dimming remains.");
            Assert.IsFalse(overlay.PointerForTests.gameObject.activeSelf || overlay.PulseForTests.gameObject.activeSelf, "No guidance remains.");
            Assert.IsFalse(overlay.SkipButtonForTests.gameObject.activeSelf, "Nothing on the overlay can intercept a tap any more.");
            Assert.IsFalse(overlay.FeedbackTextForTests.raycastTarget);

            overlay.CloseNow();
            Assert.IsNull(GameObject.Find(GuidedTutorialOverlay.CanvasName), "It then closes.");
        }

        [Test]
        public void AFinalInfoStepWithNoFeedbackOfItsOwn_StillShowsACompletionLine()
        {
            var flow = new GuidedTutorialFlow(new[] { new GuidedTutorialStep { Id = "outro", Kind = TutorialStepKind.Info, Prompt = "All set" } });
            GameObject host = new GameObject("TutFinal2"); _spawned.Add(host);
            GuidedTutorialOverlay overlay = GuidedTutorialOverlay.Begin(host, flow);

            overlay.ContinueButtonForTests.onClick.Invoke();

            Assert.AreEqual(GuidedTutorialOverlay.CompletionFallbackFeedback, overlay.FeedbackTextForTests.text);
            Assert.IsTrue(overlay.ClosingForTests);
        }

        [Test]
        public void ReplayWhileTheFinalFeedbackIsShowing_RestartsCleanly_AndReducedMotionStillShowsTheFeedback()
        {
            MotionPolicy.ReduceMotion = true;
            Button b = MakeTarget("Only", "Only.Anchor", new Vector2(0.4f, 0.4f), new Vector2(0.6f, 0.5f));
            var flow = new GuidedTutorialFlow(new[] { Act("only", "Only.Anchor") });
            GameObject host = new GameObject("TutFinal3"); _spawned.Add(host);
            GuidedTutorialOverlay overlay = GuidedTutorialOverlay.Begin(host, flow);

            b.onClick.Invoke();
            Assert.IsTrue(overlay.ClosingForTests);
            Assert.AreEqual("Nice!", overlay.FeedbackTextForTests.text, "Reduced Motion changes motion, never the feedback.");

            overlay.Replay();
            Assert.IsFalse(overlay.ClosingForTests);
            Assert.AreEqual(TutorialFlowState.Running, flow.State);
            Assert.AreEqual(0, flow.Index);
            Assert.IsTrue(overlay.HasHoleForTests);
            Assert.AreEqual("Tap only", overlay.PromptTextForTests.text);
            Assert.AreEqual(string.Empty, overlay.FeedbackTextForTests.text);
        }

        // ------------------------------------------------------------ route + adapter hooks

        [Test]
        public void TheRoute_FollowsTheApprovedOrder_AndEachValidatorGatesItsStep()
        {
            bool story = false, stage = false, card = false, result = false;
            var v = new TutorialRouteValidators { StoryOpened = () => story, StageSelected = () => stage, CardPlaced = () => card, ResultOpened = () => result };
            GuidedTutorialFlow flow = TutorialRoute.Build(v, false);      // CR-515: the route's default passes over every step whose control is missing; a test with no screens must not skip
            flow.Start();

            Assert.AreEqual(TutorialAnchorIds.EmpireStory, flow.Current.AnchorId);
            Assert.IsFalse(flow.NotifyAction(TutorialAnchorIds.EmpireStory), "Tapped, but Story did not open: no advance.");
            story = true; Assert.IsTrue(flow.NotifyAction(TutorialAnchorIds.EmpireStory));

            // The route has grown since this test was written (the PLAY step CR-578, the battle steps WH-322): walk it as it is, gate the four validated steps, and assert their ORDER by relationship.
            var visitedAnchors = new List<string>();
            int walkGuard = 0;
            while (flow.State == TutorialFlowState.Running && walkGuard++ < 30)
            {
                string currentAnchor = flow.Current.AnchorId; visitedAnchors.Add(currentAnchor);
                bool gatedByValidator = currentAnchor == TutorialAnchorIds.CampaignStage1_1 || currentAnchor == TutorialAnchorIds.FormationHand || currentAnchor == TutorialAnchorIds.BattleResultContinue;
                if (gatedByValidator) Assert.IsFalse(flow.NotifyAction(currentAnchor), currentAnchor + ": the validator is still false, so the tap does not advance");
                if (currentAnchor == TutorialAnchorIds.CampaignStage1_1) stage = true;
                if (currentAnchor == TutorialAnchorIds.FormationHand) card = true;
                if (currentAnchor == TutorialAnchorIds.BattleResultContinue) result = true;
                Assert.IsTrue(flow.NotifyAction(currentAnchor), currentAnchor + " advances once its validator holds");
            }
            Assert.AreEqual(TutorialFlowState.Completed, flow.State);
            Assert.Less(visitedAnchors.IndexOf(TutorialAnchorIds.CampaignStage1_1), visitedAnchors.IndexOf(TutorialAnchorIds.FormationHand), "the stage comes before the formation");
            Assert.Less(visitedAnchors.IndexOf(TutorialAnchorIds.FormationHand), visitedAnchors.IndexOf(TutorialAnchorIds.FormationLaneLegend), "the legend after the first card");
            Assert.Less(visitedAnchors.IndexOf(TutorialAnchorIds.FormationLaneLegend), visitedAnchors.IndexOf(TutorialAnchorIds.BattleEnergy), "the battle controls after the formation");
            Assert.Less(visitedAnchors.IndexOf(TutorialAnchorIds.BattleEnergy), visitedAnchors.IndexOf(TutorialAnchorIds.BattleResultContinue), "the result after the battle controls");
        }

        [Test]
        public void EmptyBattleActionDoesNotAdvanceFormationStep()
        {
            bool placed = false;
            GuidedTutorialFlow flow = TutorialRoute.Build(new TutorialRouteValidators { CardPlaced = () => placed }, false);      // CR-515: no skipping of missing controls in a test with no screens
            flow.Start();
            flow.NotifyAction(TutorialAnchorIds.EmpireStory);
            flow.NotifyAction(TutorialAnchorIds.CampaignStage1_1);
            flow.NotifyAction(TutorialAnchorIds.CampaignLaunch);      // CR-578: the PLAY step comes before the formation
            Assert.AreEqual(TutorialAnchorIds.FormationHand, flow.Current.AnchorId);
            Assert.IsFalse(flow.NotifyAction(TutorialAnchorIds.FormationStartBattle));
            Assert.AreEqual(TutorialAnchorIds.FormationHand, flow.Current.AnchorId);
        }

        [Test]
        public void TheFinalRouteStepCarriesTheCompletionFeedback_AndItsProgressionCheckGatesIt()
        {
            bool result = false;
            GuidedTutorialFlow flow = TutorialRoute.Build(new TutorialRouteValidators { ResultOpened = () => result, CardPlaced = () => true }, false);
            flow.Start();
            // up to the result step: the steps before it carry no validator in this test (their tap is the proof), the result step is gated by ResultOpened
            int approachGuard = 0;
            while (flow.State == TutorialFlowState.Running && flow.Current.AnchorId != TutorialAnchorIds.BattleResultContinue && approachGuard++ < 30) flow.NotifyAction(flow.Current.AnchorId);
            Assert.AreEqual(TutorialAnchorIds.BattleResultContinue, flow.Current.AnchorId, "the walk reached the result step");
            string msg = null;
            flow.Feedback += (s, ok, m) => msg = m;

            Assert.IsFalse(flow.NotifyAction(TutorialAnchorIds.BattleResultContinue), "No result yet: it does not advance.");
            result = true;
            Assert.IsTrue(flow.NotifyAction(TutorialAnchorIds.BattleResultContinue));
            Assert.AreEqual(TutorialAnchorIds.BattleCampaignMap, flow.Current.AnchorId, "the last step is the result actions");
            Assert.IsTrue(flow.NotifyAction(TutorialAnchorIds.BattleCampaignMap));
            Assert.AreEqual(TutorialFlowState.Completed, flow.State);
            Assert.AreEqual(TutorialRoute.FinalSuccessFeedback, msg, "the last step carries the completion feedback");
        }

        [Test]
        public void AnchorScope_BindsByExistingNames_AndDisposeRemovesOnlyItsOwnAnchors()
        {
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("TutAdapterCanvas", new Vector2(1920f, 1080f));
            _spawned.Add(canvas.gameObject);
            foreach (string n in new[] { "StageNode_1-1", "Btn_Launch", "Btn_Confirm" })
                new GameObject(n, typeof(RectTransform), typeof(Image), typeof(Button)).transform.SetParent(canvas.transform, false);

            TutorialAnchorScope campaign = TutorialAdapters.BindCampaign(canvas.transform);
            TutorialAnchorScope deck = TutorialAdapters.BindDeckBuilder(canvas.transform);
            Assert.IsTrue(TutorialAnchors.TryGet(TutorialAnchorIds.CampaignStage1_1, out _));
            Assert.IsTrue(TutorialAnchors.TryGet(TutorialAnchorIds.CampaignLaunch, out _));
            Assert.IsTrue(TutorialAnchors.TryGet(TutorialAnchorIds.DeckBuilderConfirm, out _));

            campaign.Dispose();
            Assert.IsFalse(TutorialAnchors.TryGet(TutorialAnchorIds.CampaignLaunch, out _), "A torn-down screen leaves no stale anchor.");
            Assert.IsTrue(TutorialAnchors.TryGet(TutorialAnchorIds.DeckBuilderConfirm, out _), "Another screen's anchors are untouched.");
            deck.Dispose();
            Assert.IsFalse(TutorialAnchors.TryGet(TutorialAnchorIds.DeckBuilderConfirm, out _));
        }

        [Test]
        public void ExplicitHooks_RegisterTheControlsAnOwnerPasses_AndAnAbsentControlBindsNothing()
        {
            Button auto = MakeTarget("Auto", "unused.a", new Vector2(0.1f, 0.1f), new Vector2(0.2f, 0.15f));
            Button start = MakeTarget("Start", "unused.b", new Vector2(0.3f, 0.1f), new Vector2(0.4f, 0.15f));
            using (TutorialAdapters.BindFormation(auto, start))
            {
                Assert.IsTrue(TutorialAnchors.TryGet(TutorialAnchorIds.FormationAutoFormation, out RectTransform a));
                Assert.AreSame(auto.transform, a);
                Assert.IsTrue(TutorialAnchors.TryGet(TutorialAnchorIds.FormationStartBattle, out _));
            }
            Assert.IsFalse(TutorialAnchors.TryGet(TutorialAnchorIds.FormationStartBattle, out _));

            using (TutorialAdapters.BindHome(null)) { Assert.IsFalse(TutorialAnchors.TryGet(TutorialAnchorIds.HomeStartTutorial, out _)); }
            var canvas = UISharedFoundation.CreateScreenCanvas("TutEmptyCanvas", new Vector2(1920f, 1080f));
            _spawned.Add(canvas.gameObject);
            using (TutorialAdapters.BindCampaign(canvas.transform)) { Assert.IsFalse(TutorialAnchors.TryGet(TutorialAnchorIds.CampaignLaunch, out _)); }
        }
    }
}
