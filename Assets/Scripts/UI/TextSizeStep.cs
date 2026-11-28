using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-864 (P864): Settings > DISPLAY > TEXT SIZE. Three steps: Normal (100 percent), Large (115), Largest (130), default Normal, kept on the device in PlayerPrefs "textSizeStep" (not in the save).
    /// The scale is applied by <see cref="CinzelScreenSkin"/> (the kit screens) to every Text it owns: font size, best-fit range and the 18 px floor all scale (the floor becomes 18 x scale); a text that no longer
    /// fits its plate is brought back by the same width model as <see cref="LocaleFit"/> (never under the scaled floor). Text on a card face (the numerals and names drawn by CardFaceKitV2) is never scaled:
    /// it carries <see cref="NoScale"/>. Independent of Reduced Motion. All the rules here are plain methods (no engine state) so a test can read them.
    /// </summary>
    public static class TextSizeStep
    {
        public const string PrefKey = "textSizeStep";
        public const int Normal = 0, Large = 1, Largest = 2, StepCount = 3;

        /// <summary>Marker: this Text is card art (numerals, names) and keeps its size at every step.</summary>
        public sealed class NoScale : MonoBehaviour { }

        /// <summary>Plain: the scale of a step (an unknown step is Normal).</summary>
        public static float ScaleOf(int step) => step == Large ? 1.15f : step == Largest ? 1.30f : 1f;

        public static int Clamp(int step) => step < Normal || step >= StepCount ? Normal : step;

        /// <summary>Plain: a base size at a step, rounded (never under the base size).</summary>
        public static int Scaled(int basePx, int step) => Mathf.Max(basePx, Mathf.RoundToInt(basePx * ScaleOf(step)));

        /// <summary>Plain: the smallest font a text may be brought to at a step: the 18 px floor times the scale.</summary>
        public static int FloorAt(int step) => Mathf.RoundToInt(LocaleFit.FloorSize * ScaleOf(step));

        /// <summary>Plain: the one-line size at a step: the scaled size, brought down by the width model until the text fits <paramref name="boxWidth"/>, never under <see cref="FloorAt"/> (and never above the scaled size).</summary>
        public static int FitSize(string text, int basePx, int step, float boxWidth)
        {
            int size = Scaled(basePx, step), floor = Mathf.Min(size, FloorAt(step));
            return LocaleFit.FitFontSize(text, size, boxWidth, floor);
        }

        /// <summary>Plain (CR-872): a one-line Truncate text whose box is shorter than a line (about 1.3 x its size) would not be drawn at all; it may overflow downward when its width fits.</summary>
        public static bool NeedsVerticalOverflow(float rectHeight, int size, bool widthFits) => widthFits && rectHeight < size * 1.3f;

        /// <summary>Plain (CR-880, P802): the text is HIDDEN by Truncate: its box is shorter than one line at its smallest size (Unity draws no line that does not fit, so the whole text vanishes). 1.15 x the size is the line height.</summary>
        public static bool HiddenByTruncate(float rectHeight, int smallestSize, bool truncate) => truncate && smallestSize > 0 && rectHeight < smallestSize * 1.15f;

        /// <summary>Plain: true when a text is exempt (a card-art text).</summary>
        public static bool IsExempt(Text t)
        {
            if (t == null) return true;
            if (t.GetComponent<NoScale>() != null) return true;
            string n = t.name; return n == "AtkStat" || n == "HpStat" || n == "Cost";
        }

        private static int _step = -1;

        public static int Current
        {
            get
            {
                if (_step >= 0) return _step;
                int v = Normal;
                try { v = Clamp(PlayerPrefs.GetInt(PrefKey, Normal)); } catch (System.Exception) { }
                return _step = v;
            }
        }

        public static float CurrentScale => ScaleOf(Current);

        public static void Set(int step)
        {
            step = Clamp(step); _step = step;
            try { PlayerPrefs.SetInt(PrefKey, step); PlayerPrefs.Save(); } catch (System.Exception) { }
            Debug.Log("[TEXTSIZE] step=" + step + " scale=" + ScaleOf(step).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        }

        public static void ResetForTests() { _step = -1; }
    }
}
