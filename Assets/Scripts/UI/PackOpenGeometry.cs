using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// UI_BETA_WIDE_COHESION_HANDOFF Pack Open bounds, in 1920x1080 reference units (top-left origin). The canvas scales
    /// uniformly with the screen, so 1280x720 is the 1920 layout scaled; the only per-profile differences are the 56 px
    /// minimum touch height (clamped in real pixels, so it grows in reference units on small screens) and, at 960x540,
    /// the shorter reveal well that keeps a readable action row.
    /// </summary>
    public readonly struct PackOpenGeometry
    {
        public const float MinTouchPx = 56f;
        public readonly Rect Header, RevealWell, StateBand, PrimaryAction, CloseBack;

        private PackOpenGeometry(Rect header, Rect well, Rect band, Rect action, Rect close)
        { Header = header; RevealWell = well; StateBand = band; PrimaryAction = action; CloseBack = close; }

        public static PackOpenGeometry For(float screenWidth, float screenHeight)
        {
            float scale = Mathf.Max(0.01f, Mathf.Min(screenWidth / 1920f, screenHeight / 1080f));
            float minRef = MinTouchPx / scale;
            // At full size the handoff's 88 unit rows; on narrower profiles they clamp to exactly the 56 px minimum.
            float rowH = scale >= 0.999f ? 88f : minRef;
            float headerH = scale >= 0.999f ? 96f : (scale >= 0.6f ? 108f : 112f);
            var header = new Rect(48f, 32f, 1824f, headerH);
            var action = new Rect(720f, 824f, 480f, rowH);
            var close = new Rect(72f, Mathf.Min(920f, 1048f - rowH), 320f, rowH);
            // 960x540 shortens the well (256x320 px) so a readable action row keeps its safe bottom inset.
            var well = new Rect(704f, 144f, 512f, rowH > 100f ? 640f : 768f);
            var band = new Rect(520f, 176f, 880f, 176f);
            return new PackOpenGeometry(header, well, band, action, close);
        }

        /// <summary>Screen size used for layout; tests override it to exercise other profiles.</summary>
        public static Vector2 ScreenSizeOverrideForTests;
        public static PackOpenGeometry ForCurrentScreen() =>
            ScreenSizeOverrideForTests.x > 0f
                ? For(ScreenSizeOverrideForTests.x, ScreenSizeOverrideForTests.y)
                : (Application.isPlaying ? For(Screen.width > 0 ? Screen.width : 1920f, Screen.height > 0 ? Screen.height : 1080f) : For(1920f, 1080f));

        /// <summary>Places a child of the centred modal panel at a canvas-space rect.</summary>
        public static void Place(RectTransform child, RectTransform panel, Rect canvasRect)
        {
            if (child == null || panel == null) return;
            bool fullScreenPanel = panel.anchorMin == Vector2.zero && panel.anchorMax == Vector2.one;
            if (fullScreenPanel)
            {
                // With the approved full-screen frame the panel IS the canvas, so the rect is expressed as canvas fractions
                // (identical to the reference at 16:9 and proportionally correct at any other aspect).
                child.anchorMin = new Vector2(canvasRect.xMin / 1920f, 1f - canvasRect.yMax / 1080f);
                child.anchorMax = new Vector2(canvasRect.xMax / 1920f, 1f - canvasRect.yMin / 1080f);
                child.offsetMin = child.offsetMax = Vector2.zero;
                return;
            }
            // Framed-less fallback: a centred panel; the canvas scales by height, so place from the horizontal centre.
            float panelTop = 1080f * (1f - panel.anchorMax.y) - panel.offsetMax.y;
            child.anchorMin = child.anchorMax = new Vector2(0.5f, 1f);
            child.pivot = new Vector2(0.5f, 1f);
            child.sizeDelta = canvasRect.size;
            child.anchoredPosition = new Vector2(canvasRect.center.x - 960f, -(canvasRect.yMin - panelTop));
        }
    }
}
