using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-532 (CR-525): a wallet number that counts to its new value when it changes (and shows the first value at once). Snaps under Reduced Motion and while another effect owns the number (the claim moment). No allocation per frame: the text is rewritten only when the shown integer changes.</summary>
    public sealed class EmpireCountTween : MonoBehaviour
    {
        public const float Seconds = 0.6f;
        private Text _text; private int _from, _to, _shown; private float _t0; private bool _init, _run;

        /// <summary>Shows <paramref name="value"/> on <paramref name="text"/>: the first call and a <paramref name="snap"/> call set it at once; a later change counts from the number on screen.</summary>
        public static void Set(Text text, int value, bool snap = false)
        {
            if (text == null) return;
            EmpireCountTween c = text.GetComponent<EmpireCountTween>();
            if (c == null) c = text.gameObject.AddComponent<EmpireCountTween>();
            c.Apply(text, value, snap);
        }

        private void Apply(Text text, int value, bool snap)
        {
            _text = text;
            if (!_init || snap || !Application.isPlaying || MotionPolicy.ReduceMotion) { _init = true; _run = false; _from = _to = _shown = value; _text.text = WalletFormat.Number(value); return; }
            if (value == _to) return;
            _from = _shown; _to = value; _t0 = Time.unscaledTime; _run = true;
        }

        private void Update()
        {
            if (!_run || _text == null) return;
            float k = Mathf.Clamp01((Time.unscaledTime - _t0) / Seconds); k = 1f - (1f - k) * (1f - k) * (1f - k);
            int v = _from + Mathf.RoundToInt((_to - _from) * k);
            if (v != _shown) { _shown = v; _text.text = WalletFormat.Number(v); }
            if (k >= 1f) { _run = false; _shown = _to; _text.text = WalletFormat.Number(_to); }
        }
    }

    /// <summary>CR-532 (CR-525): a short hop on a 3D building (a tap, a finished project): it lifts <c>lift</c> world units and settles over <see cref="Seconds"/>. A hop (not a scale) so a model whose pivot is not at its base never slides sideways. The base position is restored exactly; nothing happens under Reduced Motion.</summary>
    public sealed class EmpireBuildingPunch : MonoBehaviour
    {
        public const float Seconds = 0.32f;
        private Vector3 _base; private float _lift, _t0; private bool _run;

        public static void Play(Transform target, float lift)
        {
            if (target == null || !Application.isPlaying || MotionPolicy.ReduceMotion) return;
            EmpireBuildingPunch p = target.GetComponent<EmpireBuildingPunch>();
            if (p == null) p = target.gameObject.AddComponent<EmpireBuildingPunch>();
            else if (p._run) target.position = p._base;      // a second tap restarts from the true position
            p._base = target.position; p._lift = Mathf.Max(0f, lift); p._t0 = Time.unscaledTime; p._run = true;
        }

        private void Update()
        {
            if (!_run) return;
            float k = Mathf.Clamp01((Time.unscaledTime - _t0) / Seconds);
            transform.position = _base + Vector3.up * (_lift * Mathf.Sin(k * Mathf.PI));
            if (k >= 1f) { transform.position = _base; _run = false; }
        }
    }

    /// <summary>CR-532 (CR-525): the Empire entry rise-and-settle: the screen content starts a little low and slightly small, rises past its place and settles (about 0.4 s). Plain coroutine, no per-frame allocation; instant under Reduced Motion.</summary>
    public static class EmpireEntryMotion
    {
        public const float Seconds = 0.4f, RisePx = 16f, StartScale = 0.985f;

        /// <summary>The offset (px) and scale at normalised time <paramref name="k"/> (0..1): ease-out with a small overshoot, exactly (0, 1) at the end.</summary>
        public static void Pose(float k, out float offsetY, out float scale)
        {
            k = Mathf.Clamp01(k);
            float inv = k - 1f, e = 1f + 2.2f * inv * inv * inv + 1.2f * inv * inv;      // the same easing PopIn uses
            offsetY = -RisePx * (1f - e); scale = StartScale + (1f - StartScale) * e;
            if (k >= 1f) { offsetY = 0f; scale = 1f; }
        }

        public static IEnumerator Run(RectTransform content)
        {
            if (content == null || MotionPolicy.ReduceMotion) yield break;
            Vector2 basePos = content.anchoredPosition; Vector3 baseScale = content.localScale;
            float t = 0f;
            while (t < Seconds && content != null)
            {
                t += Time.unscaledDeltaTime;
                Pose(t / Seconds, out float dy, out float sc);
                content.anchoredPosition = basePos + new Vector2(0f, dy); content.localScale = baseScale * sc;
                yield return null;
            }
            if (content != null) { content.anchoredPosition = basePos; content.localScale = baseScale; }
        }
    }
}
