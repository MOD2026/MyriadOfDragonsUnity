using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// The one place the frozen presentation-scroll interaction values live: direct bounded drag, no inertia, immediate hard
    /// clamp, and a 12 px (1920-wide reference) drag threshold. Presentation only - it moves content inside its viewport and
    /// never adds a route, mechanic, reward, currency, Save field or backend behavior. Reduced Motion changes nothing here:
    /// the interaction is already static (no inertia, no elastic overshoot, no animation).
    /// </summary>
    public static class BoundedScroll
    {
        public const float DragThresholdReferencePx = 12f;
        public const float ReferenceWidth = 1920f;

        /// <summary>The drag threshold in real screen pixels for a screen of the given width (12 px at the 1920 reference).</summary>
        public static int ResolveDragThresholdPx(float screenWidth) =>
            Mathf.Max(1, Mathf.RoundToInt(DragThresholdReferencePx * Mathf.Max(1f, screenWidth) / ReferenceWidth));

        /// <summary>Sets the event system's drag threshold to 12 reference px scaled to the screen.</summary>
        public static void ApplyThreshold(EventSystem es, float screenWidth)
        {
            if (es != null) es.pixelDragThreshold = ResolveDragThresholdPx(screenWidth);
        }

        /// <summary>Applies the frozen values to a ScrollRect: only the requested axes move, clamped hard, no inertia, no elastic.</summary>
        public static ScrollRect Configure(ScrollRect scroll, bool horizontal, bool vertical)
        {
            if (scroll == null) return null;
            scroll.horizontal = horizontal;
            scroll.vertical = vertical;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.elasticity = 0f;
            scroll.decelerationRate = 0f;
            if (scroll.GetComponent<BoundedScrollDragThreshold>() == null)
                scroll.gameObject.AddComponent<BoundedScrollDragThreshold>();
            return scroll;
        }

        /// <summary>A slim, non-interactive scroll cue on the right edge of a vertical list: it appears only while the content is taller
        /// than the viewport (AutoHide), so a cut-off row reads as "more below" instead of a clipping bug. It never takes input.</summary>
        public static void AddVerticalScrollCue(ScrollRect scroll)
        {
            if (scroll == null) return;
            var host = (RectTransform)scroll.transform;
            if (host.Find("ScrollCue") != null) return;
            var track = new GameObject("ScrollCue", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            track.transform.SetParent(host, false);
            var tr = (RectTransform)track.transform;
            tr.anchorMin = new Vector2(1f, 0f); tr.anchorMax = new Vector2(1f, 1f); tr.pivot = new Vector2(1f, 0.5f);
            tr.sizeDelta = new Vector2(8f, 0f); tr.anchoredPosition = new Vector2(-2f, 0f);
            Image trackImg = track.GetComponent<Image>();
            trackImg.color = new Color(1f, 1f, 1f, 0.12f); trackImg.raycastTarget = false;

            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(track.transform, false);
            Image handleImg = handle.GetComponent<Image>();
            handleImg.color = new Color(0.78f, 0.62f, 0.3f, 0.9f); handleImg.raycastTarget = false;
            var hr = (RectTransform)handle.transform;
            hr.sizeDelta = Vector2.zero; hr.offsetMin = Vector2.zero; hr.offsetMax = Vector2.zero; // the Scrollbar drives the anchors; width = the 8 px track

            Scrollbar bar = track.GetComponent<Scrollbar>();
            bar.handleRect = (RectTransform)handle.transform;
            bar.targetGraphic = handleImg;
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.interactable = false;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            scroll.verticalScrollbarSpacing = 0f;
        }

        /// <summary>True when the content is larger than the viewport on that axis (so that axis can actually move).</summary>
        public static bool CanScroll(ScrollRect scroll, bool horizontalAxis)
        {
            if (scroll == null || scroll.content == null) return false;
            RectTransform viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            Vector2 c = scroll.content.rect.size, v = viewport.rect.size;
            return horizontalAxis ? c.x > v.x + 0.5f : c.y > v.y + 0.5f;
        }

        /// <summary>Hard clamp of a content offset along one axis: [-(content - viewport), 0] for a top/left anchored content.</summary>
        public static float ClampOffset(float offset, float contentSize, float viewportSize)
        {
            float range = Mathf.Max(0f, contentSize - viewportSize);
            return Mathf.Clamp(offset, -range, 0f);
        }
    }

    /// <summary>Applies the 12 px reference drag threshold to the EventSystem while a bounded scroll surface is alive. Taps
    /// (movement under the threshold) stay clicks on the card/button under the pointer; beyond it the ScrollRect owns the
    /// gesture and Unity's input module suppresses the click, so a drag never activates add/remove/select.</summary>
    public sealed class BoundedScrollDragThreshold : MonoBehaviour
    {
        private void OnEnable() => Apply();
        private void Start() => Apply();

        private static void Apply() => BoundedScroll.ApplyThreshold(EventSystem.current, Screen.width);
    }
}
