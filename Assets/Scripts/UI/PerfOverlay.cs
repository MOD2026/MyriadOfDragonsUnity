using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-379: counts taps for the hidden switch: FIVE taps, each within 2 seconds of the one before. Pure (the clock is passed in).</summary>
    public sealed class TapCounter
    {
        public const int Needed = 5; public const float GapSeconds = 2f;
        private int _taps; private float _last = -100f;
        /// <returns>true on the tap that completes the sequence (and the count starts again).</returns>
        public bool Tap(float now)
        {
            if (now - _last > GapSeconds) _taps = 0;
            _last = now;
            if (++_taps < Needed) return false;
            _taps = 0; return true;
        }
    }

    /// <summary>
    /// CR-379: the hidden performance overlay for a real phone: frames per second, the device tier and how many animated figure meshes are live. Local only: no network, nothing written, no identifiers.
    /// Opened by five taps on the version line in Settings (<see cref="PerfOverlayTap"/>); the same five taps close it.
    /// </summary>
    public sealed class PerfOverlay : MonoBehaviour
    {
        public const string Name = "PerfOverlay";
        private static PerfOverlay _instance;
        public static bool IsOn => _instance != null;

        private Text _text; private float _acc, _fps; private int _frames;

        public static string Format(float fps, DeviceTier tier, int animatedMeshes) => "FPS " + Mathf.RoundToInt(fps) + "   Tier " + tier + "   Animated meshes " + animatedMeshes;

        public static void Toggle()
        {
            if (_instance != null)
            {
                GameObject old = _instance.gameObject; _instance = null;
                if (Application.isPlaying) Destroy(old); else DestroyImmediate(old);
                return;
            }
            var go = new GameObject(Name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(PerfOverlay));
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 5000;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 0.5f;
            var tg = new GameObject("Text", typeof(RectTransform), typeof(Text)); tg.transform.SetParent(go.transform, false);
            var rt = (RectTransform)tg.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = new Vector2(24f, -24f); rt.sizeDelta = new Vector2(900f, 40f);
            Text t = tg.GetComponent<Text>(); t.font = MyriadOfDragons.UI.BodyFont.Regular(); t.fontSize = 28; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleLeft;
            t.color = new Color(0.55f, 1f, 0.55f); t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var sh = tg.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.95f); sh.effectDistance = new Vector2(2f, -2f);
            var p = go.GetComponent<PerfOverlay>(); p._text = t; p.Refresh();
            if (Application.isPlaying) DontDestroyOnLoad(go);
            _instance = p;
        }

        public string TextForTests => _text != null ? _text.text : null;

        private void Refresh() { if (_text != null) _text.text = Format(_fps, DeviceTiers.Current, FigureMotionRig.ActiveCount) + HomePerfStats.Suffix(); }      // CR-409: + the 3D Home counters (triangles, shadow casters, LOD1) while the world is up

        private void Update()
        {
            _frames++; _acc += Time.unscaledDeltaTime;
            if (_acc < 0.5f) return;
            _fps = _frames / _acc; _frames = 0; _acc = 0f; Refresh();
        }

        private void OnDestroy() { if (_instance == this) _instance = null; }
    }

    /// <summary>Put on a Text (the version line): five quick taps toggle the <see cref="PerfOverlay"/>.</summary>
    public sealed class PerfOverlayTap : MonoBehaviour, IPointerClickHandler
    {
        private readonly TapCounter _counter = new TapCounter();
        public static void Attach(Text t)
        {
            if (t == null) return;
            t.raycastTarget = true;
            if (t.GetComponent<PerfOverlayTap>() == null) t.gameObject.AddComponent<PerfOverlayTap>();
        }
        public void OnPointerClick(PointerEventData e) { if (_counter.Tap(Time.unscaledTime)) PerfOverlay.Toggle(); }
    }
}
