using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// AE-owned visual seam for the existing Chapter 1 Formation/Combat controls. The owner
    /// binds the real rows, cards, Start Battle control, objective group and Result Continue
    /// control, then notifies this adapter after the real callback has been accepted. It never
    /// creates an input surface, changes a Button callback, or decides gameplay state.
    /// </summary>
    public sealed class TutorialPresentationMotionAdapter : MonoBehaviour
    {
        public const float FocusScale = 1.04f;
        public const float FocusOffsetPixels = 6f;
        public const float FocusDurationSeconds = 0.16f;
        public const float HandoffDurationSeconds = 0.14f;
        public const float CardLiftDurationSeconds = 0.18f;
        public const float PlacementSnapDurationSeconds = 0.22f;
        public const float SpellPulseDurationSeconds = 0.24f;
        public const float InvalidTargetDurationSeconds = 0.28f;
        public const float ResultRevealDurationSeconds = 0.30f;
        public const float RewardEmphasisDurationSeconds = 0.36f;
        public const float CampaignUnlockDurationSeconds = 0.42f;

        public static float ResolveDuration(float seconds, bool reducedMotion) =>
            reducedMotion ? 0f : Mathf.Max(0f, seconds);

        public static float EvaluatePulse(float normalizedTime, float peakScale)
        {
            float t = Mathf.Clamp01(normalizedTime);
            return 1f + (peakScale - 1f) * Mathf.Sin(t * Mathf.PI);
        }

        private sealed class FocusVisual
        {
            public RectTransform Rect;
            public Graphic Graphic;
            public Vector2 BasePosition;
            public Vector3 BaseScale;
            public Color BaseColor;
        }

        private readonly Dictionary<TutorialPresentationFocus, FocusVisual> _visuals =
            new Dictionary<TutorialPresentationFocus, FocusVisual>();
        private readonly TutorialPresentationLifecycleGate _lifecycle =
            new TutorialPresentationLifecycleGate();

        private CanvasGroup _combatObjective;
        private float _combatObjectiveBaseAlpha;
        private Coroutine _routine;
        private int _generation;
        private bool _initialized;
        private readonly Dictionary<Graphic, Color> _highlightedTargets = new Dictionary<Graphic, Color>();
        private readonly Dictionary<RectTransform, Vector3> _transientScaleBases =
            new Dictionary<RectTransform, Vector3>();

        public bool IsRunningForTests => _routine != null;
        public int GenerationForTests => _generation;

        /// <summary>Bind already-built controls. A row/card remains the real interactive object;
        /// this adapter only changes its bounded visual emphasis.</summary>
        public void Initialize(RectTransform frontRow, RectTransform middleRow, RectTransform backRow,
            RectTransform startBattle, CanvasGroup combatObjective, RectTransform resultContinue)
        {
            Teardown();
            Register(TutorialPresentationFocus.Front, frontRow);
            Register(TutorialPresentationFocus.Middle, middleRow);
            Register(TutorialPresentationFocus.Back, backRow);
            Register(TutorialPresentationFocus.StartBattle, startBattle);
            Register(TutorialPresentationFocus.ResultContinue, resultContinue);

            _combatObjective = combatObjective;
            _combatObjectiveBaseAlpha = combatObjective != null ? combatObjective.alpha : 1f;
            if (_combatObjective != null)
            {
                _combatObjective.alpha = _combatObjectiveBaseAlpha;
                _combatObjective.interactable = false;
                _combatObjective.blocksRaycasts = false;
            }

            _initialized = true;
            RestoreVisuals();
        }

        /// <summary>Focuses the approved Front/Middle/Back row and, when supplied, the real
        /// card currently awaiting selection. No camera or parent canvas is moved.</summary>
        public void FocusFormation(TutorialPresentationFocus lane, RectTransform focusedCard = null)
        {
            if (!_initialized) return;
            CancelVisualRoutine();
            RestoreVisuals();

            var targets = new List<FocusVisual>();
            if (_visuals.TryGetValue(lane, out FocusVisual row)) targets.Add(row);
            if (focusedCard != null) targets.Add(CaptureTransient(focusedCard));

            int generation = ++_generation;
            if (!MotionPolicy.ShouldPlayDecorativeMotion(Application.isPlaying) || !isActiveAndEnabled)
            {
                ApplyFocus(targets, 1f);
                return;
            }

            _routine = StartCoroutine(AnimateFocus(targets, generation));
        }

        /// <summary>Shows the existing compact Combat objective without making its guidance
        /// group an input blocker.</summary>
        public void ShowCombatObjective()
        {
            if (_combatObjective == null) return;
            _combatObjective.interactable = false;
            _combatObjective.blocksRaycasts = false;
            if (!MotionPolicy.ShouldPlayDecorativeMotion(Application.isPlaying) || !isActiveAndEnabled)
            {
                _combatObjective.alpha = 1f;
                return;
            }

            int generation = ++_generation;
            CancelVisualRoutine();
            _routine = StartCoroutine(FadeObjective(1f, generation));
        }

        /// <summary>Call only after the real Formation confirmation callback. The adapter then
        /// animates the existing handoff and invokes the caller's continuation exactly once.</summary>
        public void NotifyFormationToCombatAccepted(Action completed)
        {
            RunHandoff(completed);
        }

        /// <summary>Call only after the real Result/Continue callback. No result or navigation
        /// state is owned here.</summary>
        public void NotifyCombatToResultAccepted(Action completed)
        {
            RunHandoff(completed);
        }

        public void Cancel()
        {
            CancelVisualRoutine();
            _generation++;
            _lifecycle.Cancel();
            RestoreVisuals();
            RestoreHighlights();
            RestoreTransientScales();
            if (_combatObjective != null) _combatObjective.blocksRaycasts = false;
        }

        public void Teardown()
        {
            Cancel();
            _visuals.Clear();
            _combatObjective = null;
            _initialized = false;
        }

        /// <summary>Presentation-only first placement beat. The gameplay callback must already
        /// have succeeded before this is called; this method never selects, deploys, or spends.</summary>
        public void PlayCardLiftAndPlacement(RectTransform card, RectTransform placement, Action completed = null)
        {
            CancelVisualRoutine();
            RestoreHighlights();
            RestoreTransientScales();
            int generation = ++_generation;
            if (!MotionPolicy.ShouldPlayDecorativeMotion(Application.isPlaying) || !isActiveAndEnabled)
            {
                ApplyStaticEmphasis(card, 1.06f);
                ApplyStaticEmphasis(placement, 1.04f);
                completed?.Invoke();
                return;
            }

            _routine = StartCoroutine(RunPlacementBeat(card, placement, generation, completed));
        }

        /// <summary>Pulses the existing spell control and highlights only the supplied valid
        /// target child. No proxy, listener, or target list is created here.</summary>
        public void PulseSpellControl(RectTransform spellControl, Graphic validTargetChild, Action completed = null)
        {
            CancelVisualRoutine();
            RestoreHighlights();
            if (validTargetChild != null)
            {
                Color original = validTargetChild.color;
                _highlightedTargets[validTargetChild] = original;
                validTargetChild.color = Color.Lerp(original, Color.white, 0.25f);
            }
            RestoreTransientScales();

            int generation = ++_generation;
            if (!MotionPolicy.ShouldPlayDecorativeMotion(Application.isPlaying) || !isActiveAndEnabled)
            {
                ApplyStaticEmphasis(spellControl, 1.05f);
                completed?.Invoke();
                return;
            }

            _routine = StartCoroutine(RunPulse(spellControl, generation, completed));
        }

        /// <summary>Shows invalid-target feedback on an existing graphic. It is deliberately
        /// neutral about copy and does not alter the controller's rejection path.</summary>
        public void ShowInvalidTargetFeedback(Graphic feedbackGraphic, Action completed = null)
        {
            CancelVisualRoutine();
            RestoreHighlights();
            RestoreTransientScales();
            if (feedbackGraphic == null) { completed?.Invoke(); return; }

            Color original = feedbackGraphic.color;
            Color invalid = new Color(0.95f, 0.32f, 0.28f, original.a);
            int generation = ++_generation;
            if (!MotionPolicy.ShouldPlayDecorativeMotion(Application.isPlaying) || !isActiveAndEnabled)
            {
                feedbackGraphic.color = invalid;
                completed?.Invoke();
                return;
            }

            _routine = StartCoroutine(RunColorBeat(feedbackGraphic, original, invalid,
                InvalidTargetDurationSeconds, generation, completed));
        }

        /// <summary>Reveals the already-configured result panel and emphasizes an existing
        /// reward/result graphic. It owns no reward data and never calls Save.</summary>
        public void RevealResultAndEmphasizeReward(CanvasGroup resultPanel, Graphic rewardGraphic,
            Action completed = null)
        {
            CancelVisualRoutine();
            RestoreHighlights();
            RestoreTransientScales();
            int generation = ++_generation;
            if (!MotionPolicy.ShouldPlayDecorativeMotion(Application.isPlaying) || !isActiveAndEnabled)
            {
                if (resultPanel != null) resultPanel.alpha = 1f;
                if (rewardGraphic != null) ApplyStaticEmphasis(rewardGraphic.rectTransform, 1.04f);
                completed?.Invoke();
                return;
            }

            _routine = StartCoroutine(RunResultBeat(resultPanel, rewardGraphic, generation, completed));
        }

        /// <summary>Emphasizes an already-unlocked campaign node. The caller decides whether
        /// the node is unlocked; this method is presentation-only and idempotent per call.</summary>
        public void EmphasizeCampaignNodeUnlock(RectTransform node, Action completed = null)
        {
            CancelVisualRoutine();
            RestoreTransientScales();
            int generation = ++_generation;
            if (!MotionPolicy.ShouldPlayDecorativeMotion(Application.isPlaying) || !isActiveAndEnabled)
            {
                ApplyStaticEmphasis(node, 1.05f);
                completed?.Invoke();
                return;
            }

            _routine = StartCoroutine(RunPulse(node, generation, completed,
                CampaignUnlockDurationSeconds, 1.08f));
        }

        private void Register(TutorialPresentationFocus focus, RectTransform rect)
        {
            if (rect == null) return;
            Graphic graphic = rect.GetComponent<Graphic>();
            _visuals[focus] = new FocusVisual
            {
                Rect = rect,
                Graphic = graphic,
                BasePosition = rect.anchoredPosition,
                BaseScale = rect.localScale,
                BaseColor = graphic != null ? graphic.color : Color.white,
            };
        }

        private FocusVisual CaptureTransient(RectTransform rect)
        {
            Graphic graphic = rect.GetComponent<Graphic>();
            return new FocusVisual
            {
                Rect = rect,
                Graphic = graphic,
                BasePosition = rect.anchoredPosition,
                BaseScale = rect.localScale,
                BaseColor = graphic != null ? graphic.color : Color.white,
            };
        }

        private IEnumerator AnimateFocus(List<FocusVisual> targets, int generation)
        {
            float elapsed = 0f;
            while (elapsed < FocusDurationSeconds && generation == _generation)
            {
                elapsed += Time.unscaledDeltaTime;
                ApplyFocus(targets, Mathf.Clamp01(elapsed / FocusDurationSeconds));
                yield return null;
            }

            if (generation == _generation) ApplyFocus(targets, 1f);
            _routine = null;
        }

        private IEnumerator FadeObjective(float target, int generation)
        {
            float start = _combatObjective != null ? _combatObjective.alpha : target;
            float elapsed = 0f;
            while (_combatObjective != null && elapsed < HandoffDurationSeconds && generation == _generation)
            {
                elapsed += Time.unscaledDeltaTime;
                _combatObjective.alpha = Mathf.Lerp(start, target,
                    Mathf.Clamp01(elapsed / HandoffDurationSeconds));
                yield return null;
            }

            if (_combatObjective != null && generation == _generation) _combatObjective.alpha = target;
            _routine = null;
        }

        private void RunHandoff(Action completed)
        {
            CancelVisualRoutine();
            int token = _lifecycle.Begin();
            if (!MotionPolicy.ShouldPlayDecorativeMotion(Application.isPlaying) || !isActiveAndEnabled)
            {
                TryComplete(token, completed);
                return;
            }

            int generation = ++_generation;
            _routine = StartCoroutine(CompleteAfterHandoff(token, generation, completed));
        }

        private IEnumerator CompleteAfterHandoff(int token, int generation, Action completed)
        {
            yield return new WaitForSecondsRealtime(HandoffDurationSeconds);
            _routine = null;
            if (generation == _generation) TryComplete(token, completed);
        }

        private void TryComplete(int token, Action completed)
        {
            if (_lifecycle.TryComplete(token)) completed?.Invoke();
        }

        private void ApplyFocus(List<FocusVisual> targets, float progress)
        {
            foreach (FocusVisual visual in targets)
            {
                if (visual == null || visual.Rect == null) continue;
                float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress));
                visual.Rect.anchoredPosition = visual.BasePosition +
                    new Vector2(FocusOffsetPixels * eased, 0f);
                visual.Rect.localScale = visual.BaseScale * Mathf.Lerp(1f, FocusScale, eased);
                if (visual.Graphic != null)
                    visual.Graphic.color = Color.Lerp(visual.BaseColor, Color.white, 0.18f * eased);
            }
        }

        private void RestoreVisuals()
        {
            foreach (FocusVisual visual in _visuals.Values)
            {
                if (visual == null || visual.Rect == null) continue;
                visual.Rect.anchoredPosition = visual.BasePosition;
                visual.Rect.localScale = visual.BaseScale;
                if (visual.Graphic != null) visual.Graphic.color = visual.BaseColor;
            }

            if (_combatObjective != null) _combatObjective.alpha = _combatObjectiveBaseAlpha;
        }

        private void RestoreHighlights()
        {
            foreach (KeyValuePair<Graphic, Color> pair in _highlightedTargets)
                if (pair.Key != null) pair.Key.color = pair.Value;
            _highlightedTargets.Clear();
        }

        private void RestoreTransientScales()
        {
            foreach (KeyValuePair<RectTransform, Vector3> pair in _transientScaleBases)
                if (pair.Key != null) pair.Key.localScale = pair.Value;
            _transientScaleBases.Clear();
        }

        private void ApplyStaticEmphasis(Component target, float scale)
        {
            if (target is RectTransform rect)
            {
                if (!_transientScaleBases.ContainsKey(rect)) _transientScaleBases[rect] = rect.localScale;
                rect.localScale = _transientScaleBases[rect] * scale;
            }
        }

        private IEnumerator RunPlacementBeat(RectTransform card, RectTransform placement,
            int generation, Action completed)
        {
            float elapsed = 0f;
            while (elapsed < PlacementSnapDurationSeconds && generation == _generation)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / PlacementSnapDurationSeconds);
                if (card != null) card.localScale = Vector3.one * EvaluatePulse(t, 1.08f);
                if (placement != null) placement.localScale = Vector3.one * EvaluatePulse(t, 1.05f);
                yield return null;
            }
            RestoreVisuals();
            RestoreTransientScales();
            completed?.Invoke();
            _routine = null;
        }

        private IEnumerator RunPulse(RectTransform target, int generation, Action completed,
            float duration = SpellPulseDurationSeconds, float peak = 1.06f)
        {
            float elapsed = 0f;
            while (elapsed < duration && generation == _generation)
            {
                elapsed += Time.unscaledDeltaTime;
                if (target != null) target.localScale = Vector3.one * EvaluatePulse(elapsed / duration, peak);
                yield return null;
            }
            if (target != null) target.localScale = Vector3.one;
            RestoreTransientScales();
            completed?.Invoke();
            _routine = null;
        }

        private IEnumerator RunColorBeat(Graphic graphic, Color original, Color invalid,
            float duration, int generation, Action completed)
        {
            float elapsed = 0f;
            while (elapsed < duration && generation == _generation)
            {
                elapsed += Time.unscaledDeltaTime;
                graphic.color = Color.Lerp(invalid, original, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
            if (graphic != null) graphic.color = original;
            completed?.Invoke();
            _routine = null;
        }

        private IEnumerator RunResultBeat(CanvasGroup panel, Graphic reward, int generation, Action completed)
        {
            float elapsed = 0f;
            while (elapsed < ResultRevealDurationSeconds && generation == _generation)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / ResultRevealDurationSeconds);
                if (panel != null) panel.alpha = t;
                if (reward != null) reward.rectTransform.localScale = Vector3.one * EvaluatePulse(t, 1.06f);
                yield return null;
            }
            if (panel != null) panel.alpha = 1f;
            if (reward != null) reward.rectTransform.localScale = Vector3.one;
            RestoreTransientScales();
            completed?.Invoke();
            _routine = null;
        }

        private void CancelVisualRoutine()
        {
            if (_routine == null) return;
            StopCoroutine(_routine);
            _routine = null;
        }

        private void OnDestroy()
        {
            Teardown();
        }
    }

    public enum TutorialPresentationFocus
    {
        Front,
        Middle,
        Back,
        StartBattle,
        ResultContinue,
    }

    /// <summary>Plain lifecycle gate used by the adapter so a callback can only complete the
    /// generation that accepted it. This is intentionally independent of gameplay state.</summary>
    public sealed class TutorialPresentationLifecycleGate
    {
        private int _nextToken;
        private int _activeToken;
        private bool _completed;

        public int Begin()
        {
            _activeToken = ++_nextToken;
            _completed = false;
            return _activeToken;
        }

        public bool TryComplete(int token)
        {
            if (_completed || token == 0 || token != _activeToken) return false;
            _completed = true;
            return true;
        }

        public void Cancel()
        {
            _activeToken = 0;
            _completed = true;
        }
    }
}
