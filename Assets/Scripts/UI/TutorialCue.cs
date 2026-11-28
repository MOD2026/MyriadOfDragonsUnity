using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-111: the plain maths of the tutorial drag cue and the short hint (no Unity objects beyond Vector2).</summary>
    public static class TutorialCueMath
    {
        public const float HintSeconds = 4f, HintFadeSeconds = 0.4f, TapPulseSeconds = 1.2f, TapRingMinAlpha = 0.35f, TapRingMaxAlpha = 0.85f;

        /// <summary>CR-1988 (P2264b): the tap cue is a soft ring on the thing to tap (the card, then the lane), no moving ghost. Its alpha pulses between the min and the max once per <see cref="TapPulseSeconds"/>; under Reduced Motion it is a steady, readable ring.</summary>
        public static float TapRingAlpha(float time, bool reducedMotion)
        {
            if (reducedMotion) return 0.7f;
            float wave = 0.5f - 0.5f * Mathf.Cos(Mathf.Repeat(time, TapPulseSeconds) / TapPulseSeconds * 2f * Mathf.PI);
            return Mathf.Lerp(TapRingMinAlpha, TapRingMaxAlpha, wave);
        }

        /// <summary>The ring is 20 px larger than its target on each side.</summary>
        public static Vector2 TapRingSize(Vector2 targetSizePx) => targetSizePx + new Vector2(40f, 40f);

        /// <summary>A hint's alpha: fully shown for <see cref="HintSeconds"/>, then fades out over <see cref="HintFadeSeconds"/>; 0 afterwards (it never comes back for this step).</summary>
        public static float HintAlpha(float age) => age < HintSeconds ? 1f : Mathf.Clamp01(1f - (age - HintSeconds) / HintFadeSeconds);
    }

    /// <summary>
    /// CR-111 / CR-1988 (P2264b): the tap cue of the interactive tutorial: a soft ring on the card to tap, then on the lane to tap (no moving ghost); and ONE short hint line that fades after 4 s. Created by GameBootstrap
    /// under the arena canvas; it never takes input (every raycast target is off) and never decides a rule: the tutorial allow-lists and the existing select / place routes stay in charge. Reduced Motion: a static ghost and a steady ring.
    /// </summary>
    public sealed class TutorialCueDriver : MonoBehaviour
    {
        private Image _ring; private Text _hint;
        private bool _tap; private float _hintAge = 99f; private string _hintStep;

        public static TutorialCueDriver Create(Transform parent, Font font)
        {
            var go = new GameObject("TutorialCue", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var d = go.AddComponent<TutorialCueDriver>();
            d._ring = Img(go.transform, "CueRing", CombatFx.Ring(), new Vector2(0f, 0f)); d._ring.color = new Color(1f, 0.85f, 0.4f, 0f);
            var hg = new GameObject("TutorialHint", typeof(RectTransform), typeof(Text));
            hg.transform.SetParent(go.transform, false);
            var hr = (RectTransform)hg.transform; hr.anchorMin = hr.anchorMax = new Vector2(0f, 1f); hr.pivot = new Vector2(0.5f, 0.5f); hr.sizeDelta = new Vector2(760f, 46f); hr.anchoredPosition = new Vector2(960f, -146f);
            d._hint = hg.GetComponent<Text>(); d._hint.font = font; d._hint.fontSize = 32; d._hint.fontStyle = FontStyle.Bold; d._hint.alignment = TextAnchor.MiddleCenter; d._hint.raycastTarget = false; d._hint.color = new Color(0.99f, 0.93f, 0.7f);
            var ol = hg.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.95f); ol.effectDistance = new Vector2(2f, -2f);
            d._ring.gameObject.SetActive(false); d._hint.gameObject.SetActive(false);
            return d;
        }

        private static Image Img(Transform parent, string name, Sprite s, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = size;
            Image im = go.GetComponent<Image>(); im.sprite = s; im.raycastTarget = false; return im;
        }

        /// <summary>Points the cue at a step. <paramref name="stepKey"/> restarts the hint's timer only when it changes. <paramref name="targetCenterPx"/> and <paramref name="targetSizePx"/> are canvas px (top-left origin) of the thing to tap now: the ring sits on it.</summary>
        public void ShowTap(string stepKey, string hint, Vector2 targetCenterPx, Vector2 targetSizePx)
        {
            if (_hintStep != stepKey) { _hintStep = stepKey; _hintAge = 0f; }
            _hint.text = hint ?? string.Empty;
            _hint.gameObject.SetActive(!string.IsNullOrEmpty(hint));
            _tap = targetSizePx.x > 0f && targetSizePx.y > 0f;
            _ring.gameObject.SetActive(_tap);
            if (_tap) { _ring.rectTransform.sizeDelta = TutorialCueMath.TapRingSize(targetSizePx); _ring.rectTransform.anchoredPosition = new Vector2(targetCenterPx.x, -targetCenterPx.y); }
            gameObject.SetActive(true);
        }

        /// <summary>Tests: whether the ring is on, and its drawn rect (canvas px, top-left origin) and size.</summary>
        public bool RingActiveForTests => _ring != null && _ring.gameObject.activeSelf;
        public Vector2 RingSizeForTests => _ring != null ? _ring.rectTransform.sizeDelta : Vector2.zero;
        public Vector2 RingCenterForTests => _ring != null ? new Vector2(_ring.rectTransform.anchoredPosition.x, -_ring.rectTransform.anchoredPosition.y) : Vector2.zero;
        public bool GhostPresentForTests => transform.Find("CueGhost") != null;

        public void Hide() { _hintStep = null; gameObject.SetActive(false); }

        private void Update()
        {
            bool reduced = MotionPolicy.ReduceMotion;
            _hintAge += Time.unscaledDeltaTime;
            float ha = TutorialCueMath.HintAlpha(_hintAge);
            _hint.color = new Color(_hint.color.r, _hint.color.g, _hint.color.b, ha);
            if (ha <= 0f) _hint.gameObject.SetActive(false);
            if (!_tap) return;
            _ring.color = new Color(1f, 0.85f, 0.4f, TutorialCueMath.TapRingAlpha(Time.unscaledTime, reduced));
        }
    }
}
