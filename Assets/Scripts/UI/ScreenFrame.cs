using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-602: the ONE shared frame every full screen is meant to sit in, for the 1920 x 1080 landscape canvas (top-left origin, y down, canvas pixels). It is plain numbers and pure helpers: no screen uses it yet (WH conforms the
    /// screens later, from the numbers the tour's [ALIGN] lines print); <see cref="ModTourAlign"/> measures the real screens against it.
    /// Safe area: 64 px left and right, 40 px top, 48 px bottom. Header: Back at (48, 32, 160 x 96), the title centred on the line y 40..100, the wallet right-aligned ending at x 1856; the content area is the safe area below
    /// a 120 px header. Grid: 12 columns with 24 px gutters across the safe width.
    /// </summary>
    public static class ScreenFrame
    {
        public const float Width = 1920f, Height = 1080f;
        public const float SafeLeft = 64f, SafeRight = 64f, SafeTop = 40f, SafeBottom = 48f;
        public const float HeaderHeight = 120f;
        public const int Columns = 12;
        public const float Gutter = 24f;
        /// <summary>The distance the tour allows between a header element and its frame position.</summary>
        public const float HeaderTolerance = 8f;
        /// <summary>Sibling plates closer than this (and not overlapping) are reported as crowded.</summary>
        public const float MinGap = 12f;
        /// <summary>A control hidden under a later-drawn plate by more than this share of its area is reported as covered.</summary>
        public const float CoverLimit = 0.30f;

        public static readonly Rect SafeArea = new Rect(SafeLeft, SafeTop, Width - SafeLeft - SafeRight, Height - SafeTop - SafeBottom);      // (64, 40, 1792, 992)
        public static readonly Rect BackRect = new Rect(48f, 32f, 160f, 96f);      // CR-603: what 18 of the 25 real screens already use (UiBackButton)
        /// <summary>The title sits centred on this band (y 40..100), horizontally centred on the screen.</summary>
        public const float TitleBandTop = 40f, TitleBandBottom = 100f;
        public static float TitleCenterY => (TitleBandTop + TitleBandBottom) * 0.5f;      // 70
        public static float TitleCenterX => Width * 0.5f;
        /// <summary>The wallet strip is right-aligned: its right edge is this x.</summary>
        public const float WalletRight = Width - SafeRight;      // 1856
        public const float WalletTop = 40f, WalletHeight = 60f;
        /// <summary>The safe area minus the header: where a screen's own content lives.</summary>
        public static readonly Rect ContentArea = new Rect(SafeLeft, SafeTop + HeaderHeight, Width - SafeLeft - SafeRight, Height - SafeTop - SafeBottom - HeaderHeight);      // (64, 160, 1792, 872)

        /// <summary>Width of one grid column: (1792 - 11 x 24) / 12.</summary>
        public static float ColumnWidth => (SafeArea.width - (Columns - 1) * Gutter) / Columns;

        /// <summary>The content-height rect of <paramref name="span"/> columns starting at column <paramref name="start"/> (0-based), gutters included between the spanned columns.</summary>
        public static Rect Column(int start, int span)
        {
            start = Mathf.Clamp(start, 0, Columns - 1);
            span = Mathf.Clamp(span, 1, Columns - start);
            float x = SafeLeft + start * (ColumnWidth + Gutter);
            float w = span * ColumnWidth + (span - 1) * Gutter;
            return new Rect(x, ContentArea.y, w, ContentArea.height);
        }

        // ---------------------------------------------------------------- pure checks the tour uses (and tests can)
        public static bool BackMatches(Rect r) => Mathf.Abs(r.x - BackRect.x) <= HeaderTolerance && Mathf.Abs(r.y - BackRect.y) <= HeaderTolerance && Mathf.Abs(r.width - BackRect.width) <= HeaderTolerance * 2f && Mathf.Abs(r.height - BackRect.height) <= HeaderTolerance * 2f;
        public static bool WalletMatches(Rect r) => Mathf.Abs(r.xMax - WalletRight) <= HeaderTolerance && Mathf.Abs(r.y - WalletTop) <= HeaderTolerance;
        public static bool TitleMatches(Vector2 center) => Mathf.Abs(center.y - TitleCenterY) <= HeaderTolerance * 2f && Mathf.Abs(center.x - TitleCenterX) <= HeaderTolerance * 4f;
        public static bool InsideSafe(Rect r, float slack = 2f) => r.xMin >= SafeArea.xMin - slack && r.yMin >= SafeArea.yMin - slack && r.xMax <= SafeArea.xMax + slack && r.yMax <= SafeArea.yMax + slack;
        public static bool IsFullBleed(Rect r) => r.width >= Width * 0.9f && r.height >= Height * 0.9f;

        /// <summary>The empty space between two rects along the axis they face each other on: negative when they overlap on both axes, null-equivalent (float.NaN) when they do not face each other (no shared row or column).</summary>
        public static float GapBetween(Rect a, Rect b)
        {
            float gx = Mathf.Max(a.xMin - b.xMax, b.xMin - a.xMax), gy = Mathf.Max(a.yMin - b.yMax, b.yMin - a.yMax);
            if (gx < 0f && gy < 0f) return -1f;      // overlapping (a layered piece, not a spacing question)
            float sharedY = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin), sharedX = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            if (gx >= 0f && sharedY > 0.5f * Mathf.Min(a.height, b.height)) return gx;      // side by side in a row
            if (gy >= 0f && sharedX > 0.5f * Mathf.Min(a.width, b.width)) return gy;      // stacked in a column
            return float.NaN;
        }

        /// <summary>The share (0..1) of <paramref name="under"/>'s area that <paramref name="over"/> covers.</summary>
        public static float CoverFraction(Rect under, Rect over)
        {
            float w = Mathf.Min(under.xMax, over.xMax) - Mathf.Max(under.xMin, over.xMin), h = Mathf.Min(under.yMax, over.yMax) - Mathf.Max(under.yMin, over.yMin);
            if (w <= 0f || h <= 0f) return 0f;
            float area = under.width * under.height;
            return area > 0f ? Mathf.Clamp01(w * h / area) : 0f;
        }
    }
}
