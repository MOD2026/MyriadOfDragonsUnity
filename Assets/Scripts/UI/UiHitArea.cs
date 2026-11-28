using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-230 row 18: keeps a Button's tap target at least <see cref="MinPx"/> px (1920x1080 reference px) in each direction by growing its Graphic's raycast area (negative raycastPadding), never the art.
    /// Recomputed when the rect changes, so it holds for stretched and fixed buttons alike.</summary>
    [ExecuteAlways]
    public sealed class UiHitArea : MonoBehaviour
    {
        public const float MinPx = 44f;

        /// <summary>CR-516: this button's own minimum (44 by default; <see cref="TouchTarget.Expand(Selectable)"/> raises it to 88).</summary>
        public float Min = MinPx;

        public static Button Ensure(Button button)
        {
            if (button != null && button.GetComponent<UiHitArea>() == null) button.gameObject.AddComponent<UiHitArea>().Apply();
            return button;
        }

        /// <summary>The padding that grows a w x h rect to the minimum (negative = outwards).</summary>
        public static Vector4 PaddingFor(float w, float h) => PaddingFor(w, h, MinPx);

        public static Vector4 PaddingFor(float w, float h, float min)
        {
            float dx = Mathf.Max(0f, min - w) * 0.5f, dy = Mathf.Max(0f, min - h) * 0.5f;
            return new Vector4(-dx, -dy, -dx, -dy);
        }

        /// <summary>CR-776 (P776): the same padding when the rect is drawn at <paramref name="scale"/> canvas px per local unit (a panel built at a scale other than 1): the 88 px minimum is in CANVAS px, so the local minimum is min / scale. A building sheet drawn at 0.98 had an 86.7 px button padded to 88 LOCAL units = 86.2 canvas px.</summary>
        public static Vector4 PaddingFor(float w, float h, float min, Vector2 scale)
        {
            float sx = scale.x > 0.0001f ? scale.x : 1f, sy = scale.y > 0.0001f ? scale.y : 1f;
            float dx = Mathf.Max(0f, min / sx - w) * 0.5f, dy = Mathf.Max(0f, min / sy - h) * 0.5f;
            return new Vector4(-dx, -dy, -dx, -dy);
        }

        /// <summary>Canvas px per local unit of <paramref name="rt"/>: its world scale over the root canvas's (the canvas scaler's factor is not part of it); (1, 1) when there is no canvas.</summary>
        public static Vector2 LocalToCanvasScale(Transform rt)
        {
            if (rt == null) return Vector2.one;
            Canvas c = rt.GetComponentInParent<Canvas>(); if (c == null || c.rootCanvas == null) return Vector2.one;
            Vector3 a = rt.lossyScale, b = c.rootCanvas.transform.lossyScale;
            return new Vector2(b.x > 0.0001f ? a.x / b.x : 1f, b.y > 0.0001f ? a.y / b.y : 1f);
        }

        public void Apply()
        {
            var g = GetComponent<Graphic>();
            var rt = transform as RectTransform;
            if (g == null || rt == null) return;
            Rect r = rt.rect;
            if (Mathf.Approximately(r.width, 0f) || Mathf.Approximately(r.height, 0f)) { g.raycastPadding = Vector4.zero; return; }      // CR-568: a zero-size rect (collapsed or not yet laid out) must not keep an old padding
            // P2483: a rect can be INVERTED (a negative width or height: the board lane rows have their right anchor left of the left one). The size that counts is the absolute one, and on an inverted axis the padding that GROWS the area is positive.
            Vector4 pad = PaddingFor(Mathf.Abs(r.width), Mathf.Abs(r.height), Min, LocalToCanvasScale(rt));
            if (r.width < 0f) { pad.x = -pad.x; pad.z = -pad.z; }
            if (r.height < 0f) { pad.y = -pad.y; pad.w = -pad.w; }
            g.raycastPadding = pad;
        }

        private void OnEnable() => Apply();
        private void OnRectTransformDimensionsChange() => Apply();
    }
}
