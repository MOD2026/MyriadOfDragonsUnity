using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>MT-77: the one place that decides how every canvas fits the window. Every root canvas scales with the screen from a 1920x1080 reference and matches so the whole 1920x1080 frame is always inside the screen: a screen wider than 16:9 (16:10 is narrower, 20:9 phones are wider) matches height, a narrower one matches width,
    /// so nothing the layouts place inside the reference frame is ever cropped. The leftover width or height is the canvas's extra room, which the stretched backdrops fill. A <see cref="CanvasFitDriver"/> keeps all canvases right when the window is resized or the first frame is built before the final size is known.</summary>
    public static class CanvasFit
    {
        public const float RefW = 1920f, RefH = 1080f;

        /// <summary>The scale from reference px to screen px that keeps the whole reference frame inside the screen.</summary>
        public static float FitScale(float screenW, float screenH) => Mathf.Min(screenW / RefW, screenH / RefH);

        /// <summary>The canvas size in reference px for a screen: at least 1920x1080, with the extra room on the axis the aspect does not match.</summary>
        public static Vector2 CanvasSize(float screenW, float screenH)
        {
            if (screenW <= 0f || screenH <= 0f) return new Vector2(RefW, RefH);
            float s = FitScale(screenW, screenH);
            return new Vector2(screenW / s, screenH / s);
        }

        /// <summary>Extra width (wider screens) and extra height (narrower ones) in reference px.</summary>
        public static Vector2 ExtraRoom(float screenW, float screenH)
        {
            Vector2 c = CanvasSize(screenW, screenH);
            return new Vector2(c.x - RefW, c.y - RefH);
        }

        /// <summary>1 (match height) on a screen wider than 16:9, 0 (match width) on a narrower one, 0.5 at exactly 16:9: the whole frame fits.</summary>
        public static float Match(float screenW, float screenH) => UISharedFoundation.ResolveMatchWidthOrHeight(screenW, screenH, RefW, RefH);

        /// <summary>The safe area (a notch, rounded corners, a gesture bar) as insets in reference px: left, top, right, bottom of the canvas.</summary>
        public static Vector4 SafeInsets(Rect safeArea, float screenW, float screenH)
        {
            if (screenW <= 0f || screenH <= 0f) return Vector4.zero;
            float s = FitScale(screenW, screenH);
            float cap = RefW * 0.1f;
            return new Vector4(
                Mathf.Clamp(safeArea.xMin / s, 0f, cap),
                Mathf.Clamp((screenH - safeArea.yMax) / s, 0f, cap),
                Mathf.Clamp((screenW - safeArea.xMax) / s, 0f, cap),
                Mathf.Clamp(safeArea.yMin / s, 0f, cap));
        }

        /// <summary>The device's safe insets in reference px (zero in the editor and on a screen without cut-outs).</summary>
        public static Vector4 SafeInsetsNow() => Application.isPlaying ? SafeInsets(Screen.safeArea, Screen.width, Screen.height) : Vector4.zero;

        public static Vector4 SafeInsetsForTests(float screenW, float screenH, Rect safeArea) => SafeInsets(safeArea, screenW, screenH);

        /// <summary>Puts a scaler on the policy. Every canvas builder calls this (or goes through <see cref="UISharedFoundation.CreateScreenCanvas"/>).</summary>
        public static void Configure(CanvasScaler scaler)
        {
            if (scaler == null) return;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(RefW, RefH);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = UISharedFoundation.ResolveEditorSafeMatchWidthOrHeight(RefW, RefH);
            EnsureDriver();
        }

        /// <summary>True for a scaler the driver manages: a root canvas on the 1920x1080 reference, not opted out.</summary>
        public static bool IsManaged(CanvasScaler scaler)
        {
            if (scaler == null || scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) return false;
            if (Mathf.Abs(scaler.referenceResolution.x - RefW) > 0.5f || Mathf.Abs(scaler.referenceResolution.y - RefH) > 0.5f) return false;
            Canvas c = scaler.GetComponent<Canvas>();
            return c != null && c.isRootCanvas && scaler.GetComponent<CanvasFitOptOut>() == null;
        }

        private static CanvasFitDriver _driver;

        public static void EnsureDriver()
        {
            if (!Application.isPlaying || _driver != null) return;
            var go = new GameObject("CanvasFitDriver") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(go);
            _driver = go.AddComponent<CanvasFitDriver>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot() => EnsureDriver();

        /// <summary>Re-applies the match to every managed scaler for the current screen. Returns how many it changed.</summary>
        public static int ApplyAll(float screenW, float screenH)
        {
            int n = 0;
            float match = Match(screenW, screenH);
            foreach (CanvasScaler s in Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!IsManaged(s)) continue;
                if (s.screenMatchMode != CanvasScaler.ScreenMatchMode.MatchWidthOrHeight) s.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                if (!Mathf.Approximately(s.matchWidthOrHeight, match)) { s.matchWidthOrHeight = match; n++; }
            }
            return n;
        }
    }

    /// <summary>Applies the device safe-area inset to direct interactive canvas children while
    /// leaving full-screen backdrop children edge-to-edge.</summary>
    public sealed class CanvasFitSafeArea : MonoBehaviour
    {
        private readonly System.Collections.Generic.Dictionary<RectTransform, Vector4> _applied = new System.Collections.Generic.Dictionary<RectTransform, Vector4>();
        private RectTransform _canvasRect;
        private bool _logged;

        /// <summary>CR-911 (P911): every frame, each direct child that is not a backdrop is moved in by <see cref="CanvasFrameInsets"/> (the 1920 x 1080 frame centred on any aspect, the device safe area, 24 px minimum on a
        /// landscape phone): a stretched child by its offsets, a point-anchored child by its position. The applied inset is remembered per child, so a child built later (a modal) is inset too and a change of window or
        /// rotation moves it by the difference only. Logs [SAFEAREA] aspect=A insetL=N insetR=N once per canvas.</summary>
        private void LateUpdate()
        {
            if (_canvasRect == null) _canvasRect = transform as RectTransform;
            if (_canvasRect == null) return;
            Vector2 size = _canvasRect.rect.size;
            if (size.x <= 0f || size.y <= 0f) return;
            Vector4 inset = CanvasFrameInsets.For(size.x, size.y, CanvasFit.SafeInsetsNow(), Application.isMobilePlatform);
            bool any = false;
            foreach (Transform childTransform in transform)
            {
                RectTransform child = childTransform as RectTransform;
                if (child == null || IsBackdrop(child)) continue;
                Vector4 delta = inset;
                if (_applied.TryGetValue(child, out Vector4 prev)) { if (prev == inset) continue; delta = inset - prev; }
                _applied[child] = inset; any = true;
                // x: left = delta.x, right = delta.z; y: bottom = delta.w, top = delta.y
                if (Mathf.Approximately(child.anchorMin.x, child.anchorMax.x)) { Vector2 p = child.anchoredPosition; p.x += CanvasFrameInsets.AnchorShift(child.anchorMin.x, delta.x, delta.z); child.anchoredPosition = p; }
                else { Vector2 mn = child.offsetMin, mx = child.offsetMax; mn.x += delta.x; mx.x -= delta.z; child.offsetMin = mn; child.offsetMax = mx; }
                if (Mathf.Approximately(child.anchorMin.y, child.anchorMax.y)) { Vector2 p = child.anchoredPosition; p.y += CanvasFrameInsets.AnchorShift(child.anchorMin.y, delta.w, delta.y); child.anchoredPosition = p; }
                else { Vector2 mn = child.offsetMin, mx = child.offsetMax; mn.y += delta.w; mx.y -= delta.y; child.offsetMin = mn; child.offsetMax = mx; }
            }
            if (any && !_logged)
            {
                _logged = true;
                Debug.Log("[SAFEAREA] aspect=" + CanvasFrameInsets.AspectLabel(Screen.width, Screen.height) + " insetL=" + Mathf.RoundToInt(inset.x) + " insetR=" + Mathf.RoundToInt(inset.z) + " insetT=" + Mathf.RoundToInt(inset.y) + " insetB=" + Mathf.RoundToInt(inset.w) + " canvas=" + name);
            }
            if (_applied.Count > 400)      // forget the destroyed children (their ids are never seen again)
            {
                var dead = new System.Collections.Generic.List<RectTransform>(); foreach (RectTransform k in _applied.Keys) if (k == null) dead.Add(k);
                foreach (RectTransform k in dead) _applied.Remove(k);
            }
        }

        private static bool IsBackdrop(RectTransform child)
        {
            if (IsBackdrop(child.name)) return true;
            if (child.GetComponent<BackdropCoverFit>() != null || child.GetComponent<SafeAreaOptOut>() != null) return true;
            return false;
        }

        private static bool IsBackdrop(string name)
        {
            return name.IndexOf("background", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("backdrop", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("scene", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    /// <summary>CR-911: a direct child of a canvas that carries this keeps its place (a full-bleed world view, a backdrop built without the usual name).</summary>
    public sealed class SafeAreaOptOut : MonoBehaviour { }

    /// <summary>MT-77: a canvas with its own fit rule (the battle canvas) carries this so <see cref="CanvasFitDriver"/> leaves its scaler alone.</summary>
    public sealed class CanvasFitOptOut : MonoBehaviour { }

    /// <summary>MT-77: watches the window and applies <see cref="CanvasFit"/> to every canvas when its size changes, and a few times after start, so a canvas built before the player window had its final size is corrected.</summary>
    public sealed class CanvasFitDriver : MonoBehaviour
    {
        private int _w = -1, _h = -1;
        private float _nextSweep;

        private void Update()
        {
            if (Screen.width != _w || Screen.height != _h || Time.unscaledTime >= _nextSweep)
            {
                bool resized = Screen.width != _w || Screen.height != _h;
                _w = Screen.width; _h = Screen.height;
                _nextSweep = Time.unscaledTime + (resized ? 0.25f : 2f);      // a newly built canvas is corrected within two seconds even without a resize
                CanvasFit.ApplyAll(_w, _h);
                if (_h > 0 && Mathf.Abs(_w / (float)_h - 16f / 9f) > 0.01f) BackdropCoverFit.ApplyAll();      // MT-78: only off 16:9, where cover and stretch differ
            }
        }
    }
}
