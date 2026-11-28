using System;
using System.Collections;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Small shared entry/exit runner for non-Battle presentation surfaces. It owns only a
    /// CanvasGroup and never changes navigation, gameplay, or control callbacks. Reduced Motion
    /// and EditMode both resolve immediately so an animation can never leave a screen hidden or
    /// delay a handoff that the caller already accepted.
    /// </summary>
    public sealed class PresentationTransitionRunner : MonoBehaviour
    {
        public const float DefaultEntryDurationSeconds = 0.24f;
        public const float DefaultExitDurationSeconds = 0.18f;
        public const float MaxParallaxPixels = 36f;
        public const float MaxParallaxScaleDelta = 0.015f;

        private CanvasGroup _group;
        private Coroutine _routine;
        private Action _completion;
        private int _transitionVersion;
        private RectTransform[] _parallaxTargets;
        private Vector2[] _basePositions;
        private Vector3[] _baseScales;

        public bool IsRunningForTests => _routine != null;

        public void Initialize(CanvasGroup group, float durationSeconds = DefaultEntryDurationSeconds)
        {
            Initialize(group, null, durationSeconds);
        }

        /// <summary>Reveals an existing surface with a bounded layered settle. The targets are
        /// caller-owned visuals; this runner never creates an overlay or changes input state on
        /// a child. Null/destroyed targets are ignored so teardown can safely race a callback.</summary>
        public void Initialize(CanvasGroup group, RectTransform[] parallaxTargets,
            float durationSeconds = DefaultEntryDurationSeconds)
        {
            InvalidateTransition();
            int transitionVersion = _transitionVersion;
            _group = group;
            RestoreParallaxTargetsToBase();
            CaptureParallaxTargets(parallaxTargets);
            if (_group == null) return;

            _group.interactable = true;
            _group.blocksRaycasts = true;
            ApplyParallax(0f, entering: true);
            if (!MotionPolicy.ShouldPlayDecorativeMotion(Application.isPlaying))
            {
                _group.alpha = 1f;
                ApplyParallax(1f, entering: true);
                return;
            }

            _group.alpha = 0f;
            _routine = StartCoroutine(AnimateTo(1f, Mathf.Max(0f, durationSeconds), null,
                entering: true, transitionVersion: transitionVersion));
        }

        public void AnimateOutAndComplete(Action completed, float durationSeconds = DefaultExitDurationSeconds)
        {
            AnimateOutAndComplete(completed, _parallaxTargets, durationSeconds);
        }

        /// <summary>Fades and settles an existing Story surface out, then invokes the accepted
        /// handoff. Reduced Motion and EditMode invoke the callback immediately.</summary>
        public void AnimateOutAndComplete(Action completed, RectTransform[] parallaxTargets,
            float durationSeconds = DefaultExitDurationSeconds)
        {
            InvalidateTransition();
            int transitionVersion = _transitionVersion;
            _completion = completed;
            RestoreParallaxTargetsToBase();
            CaptureParallaxTargets(parallaxTargets);
            if (_group == null)
            {
                CompletePending(transitionVersion);
                return;
            }

            // Keep the outgoing surface modal until its callback performs the real handoff.
            _group.interactable = false;
            _group.blocksRaycasts = true;
            ApplyParallax(0f, entering: false);
            if (!MotionPolicy.ShouldPlayDecorativeMotion(Application.isPlaying))
            {
                _group.alpha = 0f;
                ApplyParallax(1f, entering: false);
                CompletePending(transitionVersion);
                return;
            }

            _routine = StartCoroutine(AnimateTo(0f, Mathf.Max(0f, durationSeconds),
                () => CompletePending(transitionVersion), entering: false,
                transitionVersion: transitionVersion));
        }

        public void CancelAndReveal()
        {
            InvalidateTransition();
            if (_group == null) return;
            _group.alpha = 1f;
            _group.interactable = true;
            _group.blocksRaycasts = true;
            ApplyParallax(1f, entering: true);
        }

        /// <summary>Cancels an interrupted outgoing surface without resurrecting it. Teardown
        /// and return-to-city use this path because revealing the old Story surface after the
        /// destination has taken ownership would leave stale input in front of the destination.</summary>
        public void CancelAndHide()
        {
            InvalidateTransition();
            if (_group == null) return;
            _group.alpha = 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;
            ApplyParallax(1f, entering: true);
        }

        private IEnumerator AnimateTo(float target, float durationSeconds, Action completed, bool entering,
            int transitionVersion)
        {
            float start = _group != null ? _group.alpha : target;
            if (durationSeconds <= 0f)
            {
                if (_group != null) _group.alpha = target;
                ApplyParallax(1f, entering);
            }
            else
            {
                float elapsed = 0f;
                while (_group != null && transitionVersion == _transitionVersion && elapsed < durationSeconds)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float progress = Mathf.Clamp01(elapsed / durationSeconds);
                    _group.alpha = Mathf.Lerp(start, target, progress);
                    ApplyParallax(progress, entering);
                    yield return null;
                }

            }

            if (transitionVersion != _transitionVersion || _group == null)
                yield break;

            _group.alpha = target;
            ApplyParallax(1f, entering);
            _routine = null;
            completed?.Invoke();
        }

        private void CompletePending(int transitionVersion)
        {
            if (transitionVersion != _transitionVersion) return;
            Action completed = _completion;
            _completion = null;
            completed?.Invoke();
        }

        private void CancelRoutine()
        {
            if (_routine == null) return;
            StopCoroutine(_routine);
            _routine = null;
        }

        private void InvalidateTransition()
        {
            _transitionVersion++;
            CancelRoutine();
            _completion = null;
        }

        private void CaptureParallaxTargets(RectTransform[] targets)
        {
            _parallaxTargets = targets ?? Array.Empty<RectTransform>();
            _basePositions = new Vector2[_parallaxTargets.Length];
            _baseScales = new Vector3[_parallaxTargets.Length];
            for (int i = 0; i < _parallaxTargets.Length; i++)
            {
                RectTransform target = _parallaxTargets[i];
                if (target == null) continue;
                _basePositions[i] = target.anchoredPosition;
                _baseScales[i] = target.localScale;
            }
        }

        private void RestoreParallaxTargetsToBase()
        {
            if (_parallaxTargets == null) return;
            for (int i = 0; i < _parallaxTargets.Length; i++)
            {
                RectTransform target = _parallaxTargets[i];
                if (target == null) continue;
                target.anchoredPosition = _basePositions[i];
                target.localScale = _baseScales[i];
            }
        }

        private void ApplyParallax(float progress, bool entering)
        {
            if (_parallaxTargets == null) return;
            progress = Mathf.Clamp01(progress);
            for (int i = 0; i < _parallaxTargets.Length; i++)
            {
                RectTransform target = _parallaxTargets[i];
                if (target == null) continue;

                float weight = (i + 1f) / Mathf.Max(1, _parallaxTargets.Length);
                float offset = MaxParallaxPixels * weight;
                Vector2 displaced = _basePositions[i] + new Vector2(
                    (entering ? 1f : -1f) * offset * (1f - progress), 0f);
                target.anchoredPosition = displaced;
                float scaleDelta = MaxParallaxScaleDelta * weight * (1f - progress);
                float scale = entering ? 1f - scaleDelta : 1f + scaleDelta;
                target.localScale = _baseScales[i] * scale;
            }
        }

        private void OnDestroy()
        {
            InvalidateTransition();
            ApplyParallax(1f, entering: true);
            _group = null;
            _parallaxTargets = null;
            _basePositions = null;
            _baseScales = null;
        }

        /// <summary>Animates an already-visible destination after Return to City. In EditMode or
        /// Reduced Motion this is a no-op visually, preserving the existing immediate handoff.</summary>
        public static void RevealCanvas(GameObject canvasObject, RectTransform[] parallaxTargets = null)
        {
            if (canvasObject == null) return;
            CanvasGroup group = canvasObject.GetComponent<CanvasGroup>();
            if (group == null) group = canvasObject.AddComponent<CanvasGroup>();
            PresentationTransitionRunner runner = canvasObject.GetComponent<PresentationTransitionRunner>();
            if (runner == null) runner = canvasObject.AddComponent<PresentationTransitionRunner>();
            runner.Initialize(group, parallaxTargets);
        }
    }
}
