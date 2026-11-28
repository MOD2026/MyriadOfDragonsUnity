using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Measured-geometry contract (UIUX handoff 2026-09-21): art, wells and text never take taps - only presenter-owned
    /// controls do - and every control lies inside the 1920x1080 safe area (48,32)-(1872,1048). A modal "Dimmer" is the one
    /// intentional full-screen blocker and is left alone. Pure post-build pass: no layout, copy, callback or state changes
    /// beyond nudging an out-of-bounds control inward.
    /// </summary>
    public static class ScreenInputGuard
    {
        public static readonly Rect SafeArea = Rect.MinMaxRect(48f, 32f, 1872f, 1048f);

        /// <summary>Raycast ownership only. For screens whose controls are placed by measured rects at build time (a
        /// layout-stale nudge would fight them).</summary>
        public static void ApplyRaycastOwnership(GameObject canvas, params string[] keepRaycastNames) =>
            Apply(canvas, false, keepRaycastNames);

        public static void Apply(GameObject canvas, params string[] keepRaycastNames) => Apply(canvas, true, keepRaycastNames);

        private static void Apply(GameObject canvas, bool clamp, string[] keepRaycastNames)
        {
            if (canvas == null) return;
            foreach (Graphic g in canvas.GetComponentsInChildren<Graphic>(true))
            {
                if (!g.raycastTarget || g.name == "Dimmer" || System.Array.IndexOf(keepRaycastNames, g.name) >= 0) continue;
                if (g.GetComponentInParent<Selectable>(true) != null) continue;      // BTNFIX: includeInactive. Without it a button inside a section that is hidden while this pass runs (the Shop permit block, the Avatar Deck tab) lost its raycast graphic and stayed dead when the section was shown later
                g.raycastTarget = false;
            }
            EnforceMinTouch(canvas);
            if (clamp) ClampControlsToSafeArea(canvas);
        }

        public const float MinTouchPx = 56f;

        /// <summary>Real-pixel scale of the 1920x1080 reference at the current (or test-overridden) screen size.</summary>
        public static float CurrentScale()
        {
            Vector2 o = PackOpenGeometry.ScreenSizeOverrideForTests;
            // Edit Mode has no meaningful device screen: it is the 1920x1080 reference unless a profile is forced.
            bool device = o.x <= 0f && Application.isPlaying;
            float w = o.x > 0f ? o.x : (device && Screen.width > 0 ? Screen.width : 1920f);
            float h = o.x > 0f ? o.y : (device && Screen.height > 0 ? Screen.height : 1080f);
            return Mathf.Max(0.01f, Mathf.Min(w / 1920f, h / 1080f));
        }

        /// <summary>
        /// Grows any control whose height (or width) is explicitly sized - a non-stretched axis, so the value is exact
        /// without a layout pass - to the 56 px minimum touch size at the current screen scale, keeping its centre.
        /// Stretched axes derive from their parent and are measured, not changed, by the tests.
        /// </summary>
        public static void EnforceMinTouch(GameObject canvas)
        {
            float minRef = MinTouchPx / CurrentScale();
            foreach (Selectable s in canvas.GetComponentsInChildren<Selectable>(true))
            {
                var rt = s.transform as RectTransform;
                if (rt == null) continue;
                Vector2 size = rt.sizeDelta, pos = rt.anchoredPosition;
                if (rt.anchorMin.y == rt.anchorMax.y && size.y > 0.5f && size.y < minRef - 0.01f)
                {
                    pos.y -= (minRef - size.y) * (0.5f - rt.pivot.y);
                    size.y = minRef;
                }
                if (rt.anchorMin.x == rt.anchorMax.x && size.x > 0.5f && size.x < minRef - 0.01f)
                {
                    pos.x -= (minRef - size.x) * (0.5f - rt.pivot.x);
                    size.x = minRef;
                }
                rt.sizeDelta = size;
                rt.anchoredPosition = pos;
            }
        }

        private static bool InHeader(Transform t)
        {
            for (Transform p = t.parent; p != null; p = p.parent)
                if (p.name.EndsWith("Header") || p.name == "HeaderBar") return true;
            return false;
        }

        public static void ClampControlsToSafeArea(GameObject canvas)
        {
            var root = canvas.transform as RectTransform;
            if (root == null) return;
            // Measuring needs a laid-out canvas (the canvas scaler must have sized it).
            Canvas.ForceUpdateCanvases();
            MeasureAndNudge(canvas, root);
        }

        private static void MeasureAndNudge(GameObject canvas, RectTransform root)
        {
            var c = new Vector3[4];
            root.GetWorldCorners(c);
            float w = c[2].x - c[0].x, h = c[2].y - c[0].y;
            if (w <= 0f || h <= 0f) return;
            float sx = w / 1920f, sy = h / 1080f;
            foreach (Selectable s in canvas.GetComponentsInChildren<Selectable>(false))
            {
                var rt = s.transform as RectTransform;
                if (rt == null || !s.gameObject.activeInHierarchy) continue;
                var r = new Vector3[4];
                rt.GetWorldCorners(r);
                float x0 = (r[0].x - c[0].x) / sx, x1 = (r[2].x - c[0].x) / sx;
                float y0 = (1f - (r[2].y - c[0].y) / h) * 1080f, y1 = (1f - (r[0].y - c[0].y) / h) * 1080f;
                if (x1 - x0 < 1f || y1 - y0 < 1f) continue;
                float dx = 0f, dy = 0f;
                if (x0 < SafeArea.xMin) dx = SafeArea.xMin - x0; else if (x1 > SafeArea.xMax) dx = SafeArea.xMax - x1;
                if (y0 < SafeArea.yMin) dy = SafeArea.yMin - y0; else if (y1 > SafeArea.yMax) dy = SafeArea.yMax - y1;
                // A control inside a full-width header bar is nudged sideways only: moving it vertically would hang it below its bar.
                if (InHeader(rt)) dy = 0f;
                if (dx == 0f && dy == 0f) continue;
                rt.position += new Vector3(dx * sx, -dy * sy, 0f);
            }
        }
    }
}
