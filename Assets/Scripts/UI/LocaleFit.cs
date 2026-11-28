using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-503 (P503): the Malay (and any longer-than-English) overflow net. <see cref="EstimateWidth"/> is a plain, engine-free width model of the Cinzel face (used by tests and the key audit);
    /// <see cref="FitFontSize"/> is the font size at which a string fits a box (never under <see cref="FloorSize"/>); <see cref="Apply"/> is what CinzelScreenSkin runs on a live Text when the language is not English.
    /// </summary>
    /// <summary>CR-586 (P586): runs <see cref="LocaleFit.Apply"/> over a screen that has no CinzelScreenSkin (the Empire canvas, the realm map) every half second when the language is not English; a text is looked at again only when its string changes.</summary>
    public sealed class LocaleFitScan : MonoBehaviour
    {
        private readonly System.Collections.Generic.Dictionary<Text, string> _seen = new System.Collections.Generic.Dictionary<Text, string>();
        private readonly TextSizeScaler _scaler = new TextSizeScaler();      // CR-872: the TEXT SIZE step on screens that have no CinzelScreenSkin
        private float _next;
        private int _loggedStep = -1, _loggedFitted = -1, _loggedShrunk = -1;
        public string ScreenName = "Screen";
        /// <summary>CR-889: the Battle canvas: only the hidden-text net runs (no long-language fit, no TEXT SIZE scaling), once a second.</summary>
        public bool NetOnly;

        public static LocaleFitScan Attach(GameObject root) => Attach(root, null);

        /// <param name="screen">The name used in the [TEXTSIZE] log ("Home", "WorldMap").</param>
        public static LocaleFitScan Attach(GameObject root, string screen)
        {
            if (root == null) return null;
            LocaleFitScan scan = root.GetComponent<LocaleFitScan>();
            if (scan == null) scan = root.AddComponent<LocaleFitScan>();
            if (!string.IsNullOrEmpty(screen)) scan.ScreenName = screen;
            return scan;
        }

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + (NetOnly ? 1f : 0.5f);
            _scaler.NetOnly = NetOnly;
            // the long-language net first (it sets its own minimum), then the TEXT SIZE step on top of what the screen and the net asked for
            if (!NetOnly && StringTable.Current != "en")
            {
                if (_seen.Count > 1500) _seen.Clear();      // screens rebuild their texts: do not keep the destroyed ones
                foreach (Text t in GetComponentsInChildren<Text>(false))
                {
                    if (t == null) continue;
                    if (_seen.TryGetValue(t, out string last) && last == t.text) continue;
                    _seen[t] = t.text; LocaleFit.Apply(t);
                }
            }
            int step = NetOnly ? TextSizeStep.Normal : TextSizeStep.Current;
            if (step != TextSizeStep.Normal || _scaler.HasRecords || NetOnly)
            {
                _scaler.Apply(transform);
                if (NetOnly) { if (_scaler.Rescued != _loggedShrunk) { _loggedShrunk = _scaler.Rescued; if (_scaler.Rescued > 0) Debug.Log("[TEXTSIZE] screen=" + ScreenName + " rescued=" + _scaler.Rescued); } }
                else if (step != _loggedStep || _scaler.Fitted != _loggedFitted || _scaler.Shrunk != _loggedShrunk)
                {
                    _loggedStep = step; _loggedFitted = _scaler.Fitted; _loggedShrunk = _scaler.Shrunk;
                    Debug.Log("[TEXTSIZE] screen=" + ScreenName + " step=" + step + " fitted=" + _scaler.Fitted + " shrunk=" + _scaler.Shrunk);
                }
            }
            if (GetComponentInParent<CinzelScreenSkin>() == null) foreach (Text nt in GetComponentsInChildren<Text>(true)) NumberFont.Apply(nt);      // CR-1164: number texts on canvases without the skin (Home, the realm map, the Battle)
        }
    }

    /// <summary>
    /// CR-955 (P955): a fixed-size one-line label that must fit its box by its MEASURED width (Text.preferredWidth), not by the estimate: whenever its text, face or box width changes (and the TEXT SIZE step is Normal), it takes the
    /// largest size from <see cref="MaxSize"/> down to 18 px that fits, and when 18 px still does not fit and <see cref="AllowWrap"/> is set it wraps onto two lines (vertical Overflow). Only runs on a change: the check is a few
    /// comparisons per frame.
    /// </summary>
    public sealed class OneLineFit : MonoBehaviour
    {
        public int MaxSize = 22;
        public bool AllowWrap;
        private Text _t; private string _lastText; private Font _lastFont; private float _lastWidth = -1f;

        private void LateUpdate()
        {
            if (_t == null) _t = GetComponent<Text>();
            if (_t == null || TextSizeStep.Current != TextSizeStep.Normal) return;
            float w = _t.rectTransform.rect.width;
            if (w < 24f || string.IsNullOrEmpty(_t.text)) return;
            if (ReferenceEquals(_t.text, _lastText) && _t.font == _lastFont && Mathf.Approximately(w, _lastWidth)) return;
            _lastText = _t.text; _lastFont = _t.font; _lastWidth = w;
            _t.horizontalOverflow = HorizontalWrapMode.Overflow; _t.verticalOverflow = VerticalWrapMode.Overflow;
            int size = LocaleFit.ChooseSize(sz => { _t.fontSize = sz; return _t.preferredWidth; }, MaxSize, LocaleFit.FloorSize, w, AllowWrap, out bool wrap);
            _t.fontSize = size;
            if (wrap) _t.horizontalOverflow = HorizontalWrapMode.Wrap;
        }
    }

    public static class LocaleFit
    {
        public const int FloorSize = 18;

        /// <summary>Marker: this Text was fitted by the net; the skin's 22 px best-fit floor must not lift its 18 px minimum again.</summary>
        public sealed class Fitted : MonoBehaviour { }

        /// <summary>Estimated one-line width in px of <paramref name="text"/> at <paramref name="fontSize"/> (Cinzel: capitals 0.72 em, lower case 0.52, digits 0.58, narrow marks 0.30, space 0.28).</summary>
        public static float EstimateWidth(string text, int fontSize)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            float em = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                em += char.IsUpper(c) ? 0.72f : c == ' ' ? 0.28f : char.IsDigit(c) ? 0.58f : (c == 'i' || c == 'l' || c == '.' || c == ',' || c == ':' || c == ';' || c == '\'' || c == '!' || c == '|') ? 0.30f : 0.52f;
            }
            return em * fontSize;
        }

        public static bool Overflows(string text, int fontSize, float boxWidth) => EstimateWidth(text, fontSize) > boxWidth;

        /// <summary>CR-928: Cinzel Bold capitals are about 17 percent wider than the regular face the width model describes (measured on the tour: "BROKEN CAUSEWAY" 271 px at 22 against 237 estimated).</summary>
        public const float BoldFactor = 1.17f;

        /// <summary>Plain (CR-928): like <see cref="FitFontSize"/> for a bold text: the box is divided by <see cref="BoldFactor"/>.</summary>
        public static int FitFontSizeBold(string text, int fontSize, float boxWidth, int minSize = FloorSize) => FitFontSize(text, fontSize, boxWidth / BoldFactor, minSize);

        /// <summary>Plain (CR-928): true when the text does not fit one line even at the 18 px floor (the caller then wraps it to two lines).</summary>
        public static bool NeedsTwoLines(string text, float boxWidth, bool bold) => EstimateWidth(text, FloorSize) * (bold ? BoldFactor : 1f) > boxWidth;

        /// <summary>CR-928: a fixed-size one-line label: sized by the width model, kept off the skin's 22 px lift (SmallTextFloor 18), and, when 18 px still does not fit, wrapped to two lines that overflow the box vertically (plates are taller than one line).</summary>
        public static void FitLine(Text t, int maxSize, float boxWidth, bool bold, bool allowWrap)
        {
            if (t == null) return;
            if (t.GetComponent<CinzelScreenSkin.SmallTextFloor>() == null) t.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = FloorSize;
            t.resizeTextForBestFit = false;
            t.fontSize = bold ? FitFontSizeBold(t.text, maxSize, boxWidth, FloorSize) : FitFontSize(t.text, maxSize, boxWidth, FloorSize);
            bool wrap = allowWrap && NeedsTwoLines(t.text, boxWidth, bold);
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            if (wrap) t.fontSize = FloorSize;
            // CR-955: the width model is only an estimate (and the skin may swap the face after the build): the MEASURED width decides, as soon as the text is drawn (OneLineFit)
            OneLineFit fit = t.GetComponent<OneLineFit>(); if (fit == null) fit = t.gameObject.AddComponent<OneLineFit>();
            fit.MaxSize = maxSize; fit.AllowWrap = allowWrap;
        }

        /// <summary>Plain (CR-955): the largest size from <paramref name="max"/> down to <paramref name="floor"/> at which <paramref name="widthAt"/> (the measured one-line width at a size) fits <paramref name="boxWidth"/>; when even the floor does not fit and <paramref name="allowWrap"/> is set, the floor size with <paramref name="wrap"/> true (two lines).</summary>
        public static int ChooseSize(System.Func<int, float> widthAt, int max, int floor, float boxWidth, bool allowWrap, out bool wrap)
        {
            wrap = false;
            for (int s = max; s >= floor; s--) if (widthAt(s) <= boxWidth) return s;
            wrap = allowWrap;
            return floor;
        }

        /// <summary>The largest size from <paramref name="fontSize"/> down to <paramref name="minSize"/> at which the estimate fits; <paramref name="minSize"/> when none does.</summary>
        public static int FitFontSize(string text, int fontSize, float boxWidth, int minSize = FloorSize)
        {
            for (int s = fontSize; s > minSize; s--) if (!Overflows(text, s, boxWidth)) return s;
            return Mathf.Min(fontSize, minSize);
        }

        /// <summary>Live net: a one-line Text whose measured width is over its box gets best-fit down to 18 px; when 18 still does not fit and the box is two lines tall it wraps. Returns true when it changed the Text.</summary>
        public static bool Apply(Text t)
        {
            if (t != null && t.resizeTextForBestFit && t.GetComponent<Fitted>() == null)
            {
                // CR-509: an existing best-fit text keeps its own range, but its minimum drops to the 18 px floor so a long language can shrink past the skin's 22 px lift
                if (t.GetComponent<CinzelScreenSkin.SmallTextFloor>() == null) { t.gameObject.AddComponent<Fitted>(); if (t.resizeTextMinSize > FloorSize) t.resizeTextMinSize = FloorSize; if (t.resizeTextMaxSize < t.resizeTextMinSize) t.resizeTextMaxSize = t.resizeTextMinSize; return true; }
                return false;
            }
            if (t == null || t.GetComponent<Fitted>() != null || string.IsNullOrEmpty(t.text)) return false;
            if (t.horizontalOverflow != HorizontalWrapMode.Overflow)
            {
                // CR-509 (P509): a wrapping text whose lines no longer fit the box height (Malay is longer) best-fits down to 18 as well
                Rect wr = t.rectTransform.rect; if (wr.width < 24f || wr.height < 12f || t.verticalOverflow != VerticalWrapMode.Truncate) return false;
                float wlift = t.fontSize > 0 && t.fontSize < CinzelScreenSkin.MinFontSize && t.GetComponent<CinzelScreenSkin.SmallTextFloor>() == null ? CinzelScreenSkin.MinFontSize / (float)t.fontSize : 1f;
                if (t.preferredHeight * wlift <= wr.height) return false;
                t.gameObject.AddComponent<Fitted>();
                t.resizeTextForBestFit = true; t.resizeTextMinSize = FloorSize; t.resizeTextMaxSize = t.fontSize;
                return true;
            }
            Rect r = t.rectTransform.rect; if (r.width < 24f) return false;
            float lift = t.fontSize > 0 && t.fontSize < CinzelScreenSkin.MinFontSize && t.GetComponent<CinzelScreenSkin.SmallTextFloor>() == null ? CinzelScreenSkin.MinFontSize / (float)t.fontSize : 1f;      // the skin lifts small text to 22 right after
            if (t.preferredWidth * lift <= r.width) return false;
            t.gameObject.AddComponent<Fitted>();
            t.resizeTextForBestFit = true; t.resizeTextMinSize = FloorSize; t.resizeTextMaxSize = t.fontSize;
            if (EstimateWidth(t.text, FloorSize) > r.width && r.height >= FloorSize * 2.4f)
            {
                // CR-568 (P568): wrapped long text stays best-fit and TRUNCATED by default, so it can never draw outside its box. Vertical Overflow is allowed only when even the 18 px floor needs more height than the box
                // AND the text stands on an opaque plate at least that tall.
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
                float need = LinesAtFloor(t.text, r.width) * FloorSize * 1.2f;
                if (need > r.height && PlateHeightBehind(t) >= need) t.verticalOverflow = VerticalWrapMode.Overflow;
            }
            return true;
        }

        /// <summary>Plain: how many lines <paramref name="text"/> needs at the 18 px floor in a box <paramref name="width"/> px wide (estimate, at least 1).</summary>
        public static int LinesAtFloor(string text, float width) => Mathf.Max(1, Mathf.CeilToInt(EstimateWidth(text, FloorSize) / Mathf.Max(1f, width)));

        /// <summary>The height (in the text's own units) of the nearest opaque plate (an Image with alpha >= 0.9) behind <paramref name="t"/>; 0 when none: an unplated text must not overflow.</summary>
        public static float PlateHeightBehind(Text t)
        {
            if (t == null) return 0f;
            var corners = new Vector3[4]; t.rectTransform.GetWorldCorners(corners); float textWorldH = Vector3.Distance(corners[0], corners[1]);
            float textLocalH = t.rectTransform.rect.height; if (textWorldH <= 0f || textLocalH <= 0f) return 0f;
            for (Transform p = t.transform.parent; p != null; p = p.parent)
            {
                Image plate = p.GetComponent<Image>();
                if (plate == null || !plate.enabled || plate.color.a < 0.9f) continue;
                if (plate.sprite == null && plate.color.a < 0.9f) continue;
                ((RectTransform)p).GetWorldCorners(corners);
                return Vector3.Distance(corners[0], corners[1]) / textWorldH * textLocalH;
            }
            return 0f;
        }
    }
}
