using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-864 / CR-872 (P872): the TEXT SIZE scaling of one screen's texts, shared by <see cref="CinzelScreenSkin"/> (the kit screens) and <see cref="LocaleFitScan"/> (the Empire Home and the realm map, which have no skin).
    /// It keeps the size each screen asked for per Text (a field the screen changes later becomes the new base), so passes never compound and Normal restores the original. Card art (<see cref="TextSizeStep.IsExempt"/>) is
    /// never touched. Counters: <see cref="Fitted"/> = texts whose size was changed this pass, <see cref="Shrunk"/> = of those, the ones the width model brought under their scaled size.
    /// </summary>
    public sealed class TextSizeScaler
    {
        private struct Rec { public int bSize, bMin, bMax, aSize, aMin, aMax; public bool bBest, aBest; public VerticalWrapMode bVert, aVert; }
        private readonly Dictionary<Text, Rec> _recs = new Dictionary<Text, Rec>();

        public int Fitted { get; private set; }
        public int Shrunk { get; private set; }
        /// <summary>CR-880: texts this pass turned from Truncate to Overflow because their box was shorter than a line.</summary>
        public int Rescued { get; private set; }
        public bool HasRecords => _recs.Count > 0;
        /// <summary>CR-889: only the hidden-text net (no size scaling at any step): the Battle canvas HUD.</summary>
        public bool NetOnly;

        /// <summary>One pass over <paramref name="root"/> (inactive texts included) at the current step.</summary>
        public void Apply(Transform root)
        {
            int step = NetOnly ? TextSizeStep.Normal : TextSizeStep.Current;
            Fitted = 0; Shrunk = 0; Rescued = 0;
            if (root == null) return;      // CR-880: also at Normal: the hidden-text net below runs at every step
            if (_recs.Count > 3000) _recs.Clear();      // screens rebuild their texts: do not keep the destroyed ones
            foreach (Text t in root.GetComponentsInChildren<Text>(true))
            {
                if (t == null) continue;
                if (TextSizeStep.IsExempt(t)) continue;      // CR-1120: card-art texts are never touched (a tile text clips to its rect; the CR-928 rescue turned them into overflow)
                bool known = _recs.TryGetValue(t, out Rec r);
                if (!known) r = new Rec { bSize = t.fontSize, bMin = t.resizeTextMinSize, bMax = t.resizeTextMaxSize, bBest = t.resizeTextForBestFit, bVert = t.verticalOverflow, aSize = t.fontSize, aMin = t.resizeTextMinSize, aMax = t.resizeTextMaxSize, aBest = t.resizeTextForBestFit, aVert = t.verticalOverflow };
                else
                {
                    if (t.fontSize != r.aSize) r.bSize = t.fontSize;
                    if (t.resizeTextMinSize != r.aMin) r.bMin = t.resizeTextMinSize;
                    if (t.resizeTextMaxSize != r.aMax) r.bMax = t.resizeTextMaxSize;
                    if (t.resizeTextForBestFit != r.aBest) r.bBest = t.resizeTextForBestFit;
                    if (t.verticalOverflow != r.aVert) r.bVert = t.verticalOverflow;
                }
                int size = r.bSize, min = r.bMin, max = r.bMax; bool best = r.bBest; VerticalWrapMode vert = r.bVert; bool shrunk = false;
                if (step != TextSizeStep.Normal)
                {
                    int scaled = TextSizeStep.Scaled(r.bSize, step);
                    size = scaled; max = TextSizeStep.Scaled(r.bMax, step); min = Mathf.Min(TextSizeStep.Scaled(r.bMin, step), Mathf.Max(max, size));
                    Rect rc = t.rectTransform.rect;
                    bool oneLine = !string.IsNullOrEmpty(t.text) && t.text.IndexOf('\n') < 0;
                    if (!best && oneLine && rc.width >= 24f)
                    {
                        if (t.horizontalOverflow == HorizontalWrapMode.Overflow) { size = TextSizeStep.FitSize(t.text, r.bSize, step, rc.width); shrunk = size < scaled; }
                        else if (t.horizontalOverflow == HorizontalWrapMode.Wrap && t.verticalOverflow == VerticalWrapMode.Truncate && rc.height >= 12f) { best = true; min = Mathf.Min(size, TextSizeStep.FloorAt(step)); max = size; shrunk = true; }
                    }
                }
                {   // a Truncate text whose box is shorter than one line at its smallest size is not drawn at all: a one-line text overflows downward instead (its width already fits). CR-880 (P802): this is the net for every hidden text, at every step
                    Rect rc2 = t.rectTransform.rect; int smallest = best ? min : size;
                    bool oneLine2 = !string.IsNullOrEmpty(t.text) && t.text.IndexOf('\n') < 0;
                    if (vert == VerticalWrapMode.Truncate && oneLine2 && rc2.height > 0f && TextSizeStep.HiddenByTruncate(rc2.height, smallest, true) && LocaleFit.EstimateWidth(t.text, smallest) <= Mathf.Max(rc2.width, 1f)) { vert = VerticalWrapMode.Overflow; Rescued++; }
                }
                if (t.fontSize != size) t.fontSize = size;
                if (t.resizeTextMaxSize != max) t.resizeTextMaxSize = max;
                if (t.resizeTextMinSize != min) t.resizeTextMinSize = min;
                if (t.resizeTextForBestFit != best) t.resizeTextForBestFit = best;
                if (t.verticalOverflow != vert) t.verticalOverflow = vert;
                if (size != r.bSize || max != r.bMax || min != r.bMin) { Fitted++; if (shrunk) Shrunk++; }
                r.aSize = t.fontSize; r.aMin = t.resizeTextMinSize; r.aMax = t.resizeTextMaxSize; r.aBest = t.resizeTextForBestFit; r.aVert = t.verticalOverflow;
                _recs[t] = r;
            }
        }
    }
}
