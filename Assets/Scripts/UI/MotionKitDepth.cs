using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>WH-203 depth pass: lightweight, pooled depth components. No allocations occur in Update.</summary>
    public static class MotionKitDepth
    {
        public static float EaseOut(float t) { t = Mathf.Clamp01(t); return 1f - Mathf.Pow(1f - t, 3f); }
        public static float Transition01(float elapsed, float duration = 0.25f) => EaseOut(elapsed / Mathf.Max(0.001f, duration));

        public static GameObject Attach(Transform canvas)
        {
            if (canvas == null) return null;
            Transform old = canvas.Find("WHDepthLayer");
            if (old != null) return old.gameObject;
            var root = new GameObject("WHDepthLayer", typeof(RectTransform));
            root.transform.SetParent(canvas, false);
            var rt = root.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            root.AddComponent<DepthBackdrop>().Canvas = canvas as RectTransform;
            return root;
        }
    }

    public sealed class DepthBackdrop : MonoBehaviour
    {
        public RectTransform Canvas;
        private Image _vignette, _haze, _shadow;
        private Vector2 _shadowBase;

        private void OnEnable()
        {
            if (_vignette != null) return;
            _vignette = Make("Vignette", new Color(0f, 0f, 0f, 0.25f));
            _haze = Make("BottomHaze", new Color(0.18f, 0.25f, 0.35f, 0.10f));
            _shadow = Make("ContactShadow", new Color(0f, 0f, 0f, 0.35f));
            RectTransform haze = _haze.rectTransform; haze.anchorMin = new Vector2(0f, 0f); haze.anchorMax = new Vector2(1f, 0.22f); haze.offsetMin = haze.offsetMax = Vector2.zero;
            RectTransform shadow = _shadow.rectTransform; shadow.anchorMin = shadow.anchorMax = new Vector2(0.5f, 0f); shadow.pivot = new Vector2(0.5f, 0f);
            _shadowBase = new Vector2(220f, 34f); shadow.anchoredPosition = new Vector2(0f, 44f); shadow.sizeDelta = _shadowBase;
            _vignette.transform.SetAsLastSibling();
            _haze.transform.SetAsLastSibling();
            _shadow.transform.SetAsLastSibling();
        }

        private Image Make(string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            var rt = go.GetComponent<RectTransform>(); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var image = go.GetComponent<Image>(); image.color = color; image.raycastTarget = false; return image;
        }

        private void Update()
        {
            bool motion = Application.isPlaying && !MotionPolicy.ReduceMotion;
            if (_vignette != null) _vignette.enabled = true;
            if (_haze != null) _haze.enabled = motion;
            if (_shadow != null) _shadow.enabled = motion;
        }
    }

    public sealed class PanelTransition : MonoBehaviour
    {
        public Vector2 Slide = new Vector2(8f, 0f);
        private RectTransform _rt; private Vector2 _base; private float _elapsed;
        private void OnEnable() { _rt = transform as RectTransform; if (_rt != null) { _base = _rt.anchoredPosition; _elapsed = 0f; _rt.anchoredPosition = _base + Slide; } }
        private void Update()
        {
            if (_rt == null) return;
            if (MotionPolicy.ReduceMotion) { _rt.anchoredPosition = _base; return; }
            _elapsed += Time.unscaledDeltaTime; _rt.anchoredPosition = _base + Vector2.Lerp(Slide, Vector2.zero, MotionKitDepth.Transition01(_elapsed));
        }
    }

    public sealed class SceneCrossfade : MonoBehaviour
    {
        public CanvasGroup Group;
        private float _elapsed;
        private void OnEnable() { if (Group == null) Group = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>(); _elapsed = 0f; Group.alpha = MotionPolicy.ReduceMotion ? 1f : 0f; }
        private void Update() { if (Group == null || MotionPolicy.ReduceMotion) { if (Group != null) Group.alpha = 1f; return; } _elapsed += Time.unscaledDeltaTime; Group.alpha = MotionKitDepth.Transition01(_elapsed, 0.20f); }
    }
}
