using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-604: the ONE way a caption goes on a plate. The label gets an explicit rect inside the plate's inner window (fractions of the plate, top-left origin), a single line that best-fits down to a floor, and
    /// never a measured "field" lookup that can collapse to nothing (the filter chips, requirement pills and permit pill printed blank or on top of each other that way).
    /// </summary>
    public static class PlateLabel
    {
        /// <summary>Adds a Text filling the inner window x0..x1, y0..y1 (fractions of <paramref name="plate"/>, y down). Single line, best-fit between <paramref name="minSize"/> and <paramref name="size"/>.</summary>
        public static Text Add(Transform plate, string name, string text, int size, Color color, TextAnchor anchor, float x0, float y0, float x1, float y1, bool bold = true, int minSize = 16)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(plate, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(x0, 1f - y1); rt.anchorMax = new Vector2(x1, 1f - y0);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            Text t = go.GetComponent<Text>();
            t.font = (bold ? HomeArtBoundLayout.CinzelBold() : HomeArtBoundLayout.CinzelRegular()) ?? HomeArtBoundLayout.CinzelBold();
            t.text = text ?? string.Empty; t.fontSize = size; t.alignment = anchor; t.color = color;
            Fit(t, size, minSize);
            t.raycastTarget = false;
            return t;
        }

        /// <summary>One line, best-fit size..minSize, never wraps and never cut off vertically.</summary>
        public static void Fit(Text t, int size, int minSize = 16)
        {
            if (t == null) return;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Min(minSize, size); t.resizeTextMaxSize = size;
        }

        /// <summary>Re-places an existing label inside the plate's inner window (fractions of its parent, y down).</summary>
        public static void Place(Text t, float x0, float y0, float x1, float y1)
        {
            if (t == null) return;
            RectTransform rt = t.rectTransform;
            rt.anchorMin = new Vector2(x0, 1f - y1); rt.anchorMax = new Vector2(x1, 1f - y0); rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
