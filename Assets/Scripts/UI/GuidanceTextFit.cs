using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Keeps one-line battle guidance inside its band (CR-24): text is never drawn below 22 px, so a string that is too wide for its band is SHORTENED
    /// (at a sentence or clause break when one fits, else at a word with an ellipsis), never allowed to run past the screen edge. Pure and testable:
    /// the caller supplies the width measure.
    /// </summary>
    public static class GuidanceTextFit
    {
        /// <summary>Guidance band width in canvas px (560,836,880,36); the safe area is x 48..1872.</summary>
        public const float BandWidth = 880f;

        private static readonly string[] Breaks = { ". ", "; ", " - ", ", " };

        public static string Shorten(string text, Func<string, float> measure, float maxWidth)
        {
            if (string.IsNullOrEmpty(text) || measure == null || measure(text) <= maxWidth) return text;

            // Longest prefix that ends at a sentence / clause break and fits.
            int best = -1; string bestText = null;
            foreach (string brk in Breaks)
            {
                int from = 0;
                while (true)
                {
                    int i = text.IndexOf(brk, from, StringComparison.Ordinal);
                    if (i < 0) break;
                    from = i + 1;
                    string prefix = text.Substring(0, i).TrimEnd();
                    string candidate = brk == ". " ? prefix + "." : prefix;
                    if (candidate.Length > best && measure(candidate) <= maxWidth) { best = candidate.Length; bestText = candidate; }
                }
            }
            if (bestText != null && best >= text.Length / 3) return bestText;

            // Otherwise cut at the last word that fits, with an ellipsis.
            string[] words = text.Split(' ');
            string acc = string.Empty;
            foreach (string w in words)
            {
                string next = acc.Length == 0 ? w : acc + " " + w;
                if (measure(next + "…") > maxWidth) break;
                acc = next;
            }
            return acc.Length == 0 ? text.Substring(0, Mathf.Max(1, text.Length / 2)) + "…" : acc + "…";
        }
    }

    /// <summary>Applies <see cref="GuidanceTextFit"/> to its Text whenever the text changes (the full string stays readable to tests until the first frame).</summary>
    [RequireComponent(typeof(Text))]
    public sealed class GuidanceLineFit : MonoBehaviour
    {
        public float MaxWidth = GuidanceTextFit.BandWidth;
        private string _lastRaw;
        private string _lastShown;

        private void LateUpdate()
        {
            Text t = GetComponent<Text>();
            if (t == null || t.text == _lastShown || t.text == _lastRaw) return;
            _lastRaw = t.text;
            TextGenerationSettings settings = t.GetGenerationSettings(Vector2.zero);
            TextGenerator gen = t.cachedTextGeneratorForLayout;
            float scale = t.pixelsPerUnit <= 0f ? 1f : t.pixelsPerUnit;
            _lastShown = GuidanceTextFit.Shorten(_lastRaw, s => gen.GetPreferredWidth(s, settings) / scale, MaxWidth);
            if (_lastShown != _lastRaw) t.text = _lastShown;
        }
    }
}
