using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Beta-wide cohesion handoff profiles. Each measured table is in that profile's own pixels (top-left origin), so a
    /// rect is placed as fractions of the profile size: 1920x1080, 1280x720 and 960x540 share one canvas that scales
    /// uniformly, and intermediate screens snap to the nearest profile (the handoff keeps the safe-area inset and never
    /// shrinks an interactive row below 56 px).
    /// </summary>
    public static class CohesionProfile
    {
        public static readonly Vector2[] Sizes = { new Vector2(1920f, 1080f), new Vector2(1280f, 720f), new Vector2(960f, 540f) };
        private static readonly float[] Scales = { 1f, 2f / 3f, 0.5f };

        /// <summary>0 = 1920x1080, 1 = 1280x720, 2 = 960x540 for the current (or test-forced) screen scale.</summary>
        public static int Current()
        {
            float s = ScreenInputGuard.CurrentScale();
            int best = 0;
            for (int i = 1; i < Scales.Length; i++)
                if (Mathf.Abs(s - Scales[i]) < Mathf.Abs(s - Scales[best])) best = i;
            return best;
        }

        /// <summary>Profile rect (its own pixels, top-left origin) as normalised (left, bottom, right, top) canvas anchors.</summary>
        public static void ToAnchors(Rect r, int profile, out Vector2 min, out Vector2 max)
        {
            Vector2 size = Sizes[profile];
            min = new Vector2(r.xMin / size.x, 1f - r.yMax / size.y);
            max = new Vector2(r.xMax / size.x, 1f - r.yMin / size.y);
        }

        /// <summary>Anchors for <paramref name="r"/> relative to a parent that itself occupies <paramref name="parent"/> (same units).</summary>
        public static void ToAnchorsIn(Rect r, Rect parent, out Vector2 min, out Vector2 max)
        {
            min = new Vector2((r.xMin - parent.xMin) / parent.width, 1f - (r.yMax - parent.yMin) / parent.height);
            max = new Vector2((r.xMax - parent.xMin) / parent.width, 1f - (r.yMin - parent.yMin) / parent.height);
        }

        public static void Place(RectTransform rt, Vector2 min, Vector2 max)
        {
            if (rt == null) return;
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
