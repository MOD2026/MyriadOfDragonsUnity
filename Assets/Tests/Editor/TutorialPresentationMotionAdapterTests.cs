using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    public class TutorialPresentationMotionAdapterTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private bool _previousReduceMotion;

        [SetUp]
        public void SetUp()
        {
            _previousReduceMotion = MotionPolicy.ReduceMotion;
            MotionPolicy.ReduceMotion = false;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned)
            {
                if (go != null) Object.DestroyImmediate(go);
            }

            _spawned.Clear();
            MotionPolicy.ReduceMotion = _previousReduceMotion;
        }

        [Test]
        public void EditModeFormationFocus_IsImmediateBoundedAndLeavesInputOwnershipUntouched()
        {
            TutorialPresentationMotionAdapter adapter = Build(out RectTransform front, out _, out _, out _, out _, out Image frontImage, out _);
            Vector2 basePosition = front.anchoredPosition;
            Vector3 baseScale = front.localScale;

            adapter.FocusFormation(TutorialPresentationFocus.Front);

            Assert.AreEqual(basePosition + new Vector2(TutorialPresentationMotionAdapter.FocusOffsetPixels, 0f), front.anchoredPosition);
            Assert.AreEqual(baseScale * TutorialPresentationMotionAdapter.FocusScale, front.localScale);
            Assert.IsTrue(frontImage.raycastTarget, "Focus decoration must not remove the existing row input target.");
            Assert.LessOrEqual(front.anchoredPosition.x - basePosition.x, TutorialPresentationMotionAdapter.FocusOffsetPixels);
            Assert.LessOrEqual(front.localScale.x / baseScale.x, TutorialPresentationMotionAdapter.FocusScale);
            Assert.IsFalse(adapter.IsRunningForTests);
        }

        [Test]
        public void ReducedMotionFocusAndObjective_AreStaticAndImmediate()
        {
            MotionPolicy.ReduceMotion = true;
            TutorialPresentationMotionAdapter adapter = Build(out RectTransform front, out _, out _, out _, out CanvasGroup objective, out _, out _);

            adapter.FocusFormation(TutorialPresentationFocus.Front);
            adapter.ShowCombatObjective();

            Assert.AreEqual(1f, objective.alpha);
            Assert.IsFalse(objective.blocksRaycasts, "The compact objective must never become an input blocker.");
            Assert.IsFalse(adapter.IsRunningForTests);
        }

        [Test]
        public void EditModeHandoffs_InvokeExistingContinuationExactlyOnce()
        {
            TutorialPresentationMotionAdapter adapter = Build(out _, out _, out _, out _, out _, out _, out _);
            int formationToCombat = 0;
            int combatToResult = 0;

            adapter.NotifyFormationToCombatAccepted(() => formationToCombat++);
            adapter.NotifyFormationToCombatAccepted(() => formationToCombat++);
            adapter.NotifyCombatToResultAccepted(() => combatToResult++);

            Assert.AreEqual(2, formationToCombat,
                "Each separately accepted real handoff gets one continuation; the adapter never duplicates a single callback.");
            Assert.AreEqual(1, combatToResult);
        }

        [Test]
        public void Cancel_SuppressesStaleLifecycleToken()
        {
            var gate = new TutorialPresentationLifecycleGate();
            int first = gate.Begin();
            gate.Cancel();
            Assert.IsFalse(gate.TryComplete(first));

            int second = gate.Begin();
            Assert.IsTrue(gate.TryComplete(second));
            Assert.IsFalse(gate.TryComplete(second));
            Assert.IsFalse(gate.TryComplete(first));
        }

        [Test]
        public void Teardown_RestoresBoundControlsAndObjectiveWithoutCreatingAnOverlay()
        {
            TutorialPresentationMotionAdapter adapter = Build(out RectTransform front, out _, out _, out _, out CanvasGroup objective, out _, out _);
            Vector2 basePosition = front.anchoredPosition;
            adapter.FocusFormation(TutorialPresentationFocus.Front);
            adapter.Teardown();

            Assert.AreEqual(basePosition, front.anchoredPosition);
            Assert.AreEqual(1f, objective.alpha);
            Assert.IsNull(GameObject.Find("TutorialPresentationOverlay"));
        }

        [Test]
        public void PlacementSpellInvalidResultAndCampaignBeats_AreImmediateAndPresentationOnlyInEditMode()
        {
            TutorialPresentationMotionAdapter adapter = Build(out RectTransform front, out _, out _,
                out RectTransform startBattle, out CanvasGroup objective, out _, out RectTransform resultContinue);
            var card = new GameObject("TutorialCard", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            var validChild = new GameObject("ValidTargetChild", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var invalidFeedback = new GameObject("InvalidFeedback", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var resultPanel = new GameObject("ResultPanel", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<CanvasGroup>();
            var reward = new GameObject("Reward", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            _spawned.Add(card.gameObject);
            _spawned.Add(validChild.gameObject);
            _spawned.Add(invalidFeedback.gameObject);
            _spawned.Add(resultPanel.gameObject);
            _spawned.Add(reward.gameObject);

            int callbacks = 0;
            adapter.PlayCardLiftAndPlacement(card, front, () => callbacks++);
            Assert.Greater(card.localScale.x, 1f);
            Assert.Greater(front.localScale.x, 1f);
            adapter.PulseSpellControl(startBattle, validChild, () => callbacks++);
            Assert.Greater(startBattle.localScale.x, 1f);
            adapter.ShowInvalidTargetFeedback(invalidFeedback, () => callbacks++);
            Assert.Greater(invalidFeedback.color.r, invalidFeedback.color.g);
            adapter.RevealResultAndEmphasizeReward(resultPanel, reward, () => callbacks++);
            Assert.AreEqual(1f, resultPanel.alpha);
            Assert.Greater(reward.transform.localScale.x, 1f);
            adapter.EmphasizeCampaignNodeUnlock(resultContinue, () => callbacks++);

            Assert.AreEqual(5, callbacks);
            Assert.IsTrue(validChild.raycastTarget, "Target-child highlighting must not remove input ownership.");
            Assert.Greater(resultContinue.localScale.x, 1f);
            Assert.IsFalse(objective.blocksRaycasts);
        }

        [Test]
        public void ReducedMotion_ReplacesEveryTutorialBeatWithImmediateStaticFeedback()
        {
            MotionPolicy.ReduceMotion = true;
            TutorialPresentationMotionAdapter adapter = Build(out RectTransform front, out _, out _,
                out RectTransform startBattle, out _, out _, out RectTransform resultContinue);
            var targetChild = new GameObject("ReducedMotionTargetChild", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var invalidFeedback = new GameObject("ReducedMotionInvalid", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var panel = new GameObject("ReducedMotionResult", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<CanvasGroup>();
            var reward = new GameObject("ReducedMotionReward", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            _spawned.Add(targetChild.gameObject);
            _spawned.Add(invalidFeedback.gameObject);
            _spawned.Add(panel.gameObject);
            _spawned.Add(reward.gameObject);

            int callbacks = 0;
            adapter.PlayCardLiftAndPlacement(front, resultContinue, () => callbacks++);
            adapter.PulseSpellControl(startBattle, targetChild, () => callbacks++);
            adapter.ShowInvalidTargetFeedback(invalidFeedback, () => callbacks++);
            adapter.RevealResultAndEmphasizeReward(panel, reward, () => callbacks++);
            adapter.EmphasizeCampaignNodeUnlock(resultContinue, () => callbacks++);

            Assert.AreEqual(5, callbacks);
            Assert.IsFalse(adapter.IsRunningForTests);
            Assert.AreEqual(1f, panel.alpha);
            Assert.IsTrue(targetChild.raycastTarget);
        }

        private TutorialPresentationMotionAdapter Build(out RectTransform front, out RectTransform middle,
            out RectTransform back, out RectTransform startBattle, out CanvasGroup objective,
            out Image frontImage, out RectTransform resultContinue)
        {
            GameObject host = new GameObject("TutorialPresentationMotionAdapterHost");
            _spawned.Add(host);
            TutorialPresentationMotionAdapter adapter = host.AddComponent<TutorialPresentationMotionAdapter>();

            frontImage = BuildTarget(host.transform, "Front", out front);
            BuildTarget(host.transform, "Middle", out middle);
            BuildTarget(host.transform, "Back", out back);
            BuildTarget(host.transform, "StartBattle", out startBattle);
            GameObject objectiveGo = new GameObject("CombatObjective", typeof(RectTransform), typeof(CanvasGroup));
            objectiveGo.transform.SetParent(host.transform, false);
            objective = objectiveGo.GetComponent<CanvasGroup>();

            BuildTarget(host.transform, "ResultContinue", out resultContinue);
            adapter.Initialize(front, middle, back, startBattle, objective, resultContinue);
            return adapter;
        }

        private Image BuildTarget(Transform parent, string name, out RectTransform rect)
        {
            GameObject target = new GameObject(name, typeof(RectTransform), typeof(Image));
            target.transform.SetParent(parent, false);
            rect = target.GetComponent<RectTransform>();
            Image image = target.GetComponent<Image>();
            image.raycastTarget = true;
            return image;
        }
    }
}
