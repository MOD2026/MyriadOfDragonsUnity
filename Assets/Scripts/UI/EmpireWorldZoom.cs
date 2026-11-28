using UnityEngine;
using UnityEngine.EventSystems;

namespace MyriadOfDragons.UI
{
    /// <summary>The two zoom stops of the Empire terrain (D51): DETAIL is the 1:1 view, OVERVIEW fits the whole terrain in the working area.</summary>
    public enum EmpireZoomStop
    {
        Detail,
        Overview,
    }

    /// <summary>
    /// Pure zoom math for the Empire world surface (testable in EditMode; the presenter only supplies timing and input). A "view offset" is the
    /// position of the viewport's top-left corner in zoomed world pixels; the terrain content (pivot and anchor at its centre) is placed from it.
    /// When the zoomed terrain is smaller than the viewport on an axis it is centred on that axis.
    /// </summary>
    public static class EmpireWorldZoom
    {
        public const float DetailScale = 1f;
        /// <summary>Plate text is hidden below this scale: only the medallions stay (OVERVIEW is about 0.27).</summary>
        public const float PlateTextMinScale = 0.6f;
        public const float TweenSeconds = 0.25f;
        /// <summary>CR-56: continuous zoom. The scale is free between OVERVIEW (fit) and this maximum; DETAIL (1:1) is just a convenient point on the way.</summary>
        public const float MaxScale = 1.6f;
        public const float WheelFactor = 1.2f;
        public const float ButtonFactor = 1.5f;

        public static float ClampScale(float scale, Vector2 content, Vector2 view) => Mathf.Clamp(scale, FitScale(content, view), MaxScale);
        /// <summary>Detail to Overview is about 1.3 log units: this speed crosses it in about TweenSeconds.</summary>
        public const float LogUnitsPerSecond = 5.4f;

        public static float FitScale(Vector2 content, Vector2 view) => Mathf.Min(view.x / content.x, view.y / content.y);

        public static float ScaleFor(EmpireZoomStop stop, Vector2 content, Vector2 view) =>
            stop == EmpireZoomStop.Detail ? DetailScale : FitScale(content, view);

        public static EmpireZoomStop NearestStop(float scale, Vector2 content, Vector2 view) =>
            scale > (DetailScale + FitScale(content, view)) * 0.5f ? EmpireZoomStop.Detail : EmpireZoomStop.Overview;

        public static bool PlateTextVisible(float scale) => scale >= PlateTextMinScale;

        /// <summary>Clamps a view offset to the zoomed terrain (hard clamp at both stops); an axis where the terrain is smaller than the view is centred.</summary>
        public static Vector2 ClampOffset(Vector2 offset, float scale, Vector2 content, Vector2 view)
        {
            return new Vector2(ClampAxis(offset.x, content.x * scale, view.x), ClampAxis(offset.y, content.y * scale, view.y));
        }

        private static float ClampAxis(float offset, float zoomedContent, float view)
        {
            if (zoomedContent <= view) return (zoomedContent - view) * 0.5f;
            return Mathf.Clamp(offset, 0f, zoomedContent - view);
        }

        /// <summary>The anchoredPosition of a content rect (anchors and pivot at its centre, uniformly scaled) that puts the view at <paramref name="offset"/>.</summary>
        public static Vector2 AnchoredFromOffset(Vector2 offset, float scale, Vector2 content, Vector2 view) =>
            new Vector2(content.x * 0.5f * scale - offset.x - view.x * 0.5f, -(content.y * 0.5f * scale - offset.y - view.y * 0.5f));

        public static Vector2 OffsetFromAnchored(Vector2 anchored, float scale, Vector2 content, Vector2 view) =>
            new Vector2(content.x * 0.5f * scale - view.x * 0.5f - anchored.x, content.y * 0.5f * scale - view.y * 0.5f + anchored.y);

        /// <summary>The offset at the new scale that keeps the world point at the view's centre where it is.</summary>
        public static Vector2 OffsetKeepingCenter(Vector2 offset, float oldScale, float newScale, Vector2 view)
        {
            Vector2 worldCenter = (offset + view * 0.5f) / oldScale;
            return worldCenter * newScale - view * 0.5f;
        }

        /// <summary>One tween step in log-scale (equal visual speed in both directions); lands exactly on the target.</summary>
        public static float Step(float current, float target, float deltaTime)
        {
            if (Mathf.Approximately(current, target)) return target;
            float lc = Mathf.Log(current), lt = Mathf.Log(target);
            float next = Mathf.MoveTowards(lc, lt, LogUnitsPerSecond * deltaTime);
            return Mathf.Approximately(next, lt) ? target : Mathf.Exp(next);
        }
    }

    /// <summary>Mouse-wheel and double-click input on the terrain surface: wheel up zooms in (DETAIL), wheel down zooms out (OVERVIEW); a double tap toggles.</summary>
    public sealed class EmpireWorldZoomInput : MonoBehaviour, IScrollHandler, IPointerClickHandler
    {
        public System.Action<int> OnWheel;   // +1 in, -1 out
        public System.Action OnDoubleTap;

        public void OnScroll(PointerEventData eventData)
        {
            if (Mathf.Abs(eventData.scrollDelta.y) < 0.01f) return;
            OnWheel?.Invoke(eventData.scrollDelta.y > 0f ? 1 : -1);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.clickCount >= 2 && !eventData.dragging) OnDoubleTap?.Invoke();
        }
    }
}
