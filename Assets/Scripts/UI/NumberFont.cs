using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-1164 (P1164): numbers must be unmistakable. In Cinzel a "1" reads as "I" and a "0" as "O" at small sizes ("100.3K" read "IOO.3K"). Every text that is a NUMBER (currency, level, cost, odds, timer, HP / ATK, tier) is drawn in
    /// Inter (OFL, lining figures, bundled with Resources/Fonts/OFL_Inter.txt); words stay in Cinzel. Chosen after a side-by-side of Cinzel, Marcellus, Forum and Inter: Marcellus draws 1 as a plain stroke (the same as I) and 0 as a ring
    /// (the same as O), Forum is too thin at 18 px, Inter has a flagged 1 and a narrower 0. A mixed string ("TIER 1", "LEVEL 28") keeps Cinzel: one Text has one face and legacy Text has no per-run font.
    /// </summary>
    public static class NumberFont
    {
        /// <summary>Plain: true when the whole text is a number: digits with . , : / % + - x * spaces, and K / M / B after a digit (100.3K, 1.2M).</summary>
        public static bool IsNumber(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            bool digit = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c >= '0' && c <= '9') { digit = true; continue; }
                if (c == '.' || c == ',' || c == ':' || c == '/' || c == '%' || c == '+' || c == '-' || c == 'x' || c == '×' || c == '*' || c == ' ' || c == '\u2013' || c == '\u2212') continue;
                if ((c == 'K' || c == 'M' || c == 'B' || c == 'k') && i > 0 && (char.IsDigit(s[i - 1]) || s[i - 1] == '.') && (i + 1 == s.Length || s[i + 1] == ' ' || s[i + 1] == '/')) continue;
                return false;
            }
            return digit;
        }

        private static Font _regular, _medium;
        private static bool _loaded;

        public static Font Face(bool bold)
        {
            if (!_loaded) { _regular = Resources.Load<Font>("Fonts/Inter-Regular"); _medium = Resources.Load<Font>("Fonts/Inter-Medium"); _loaded = true; }
            return bold ? (_medium != null ? _medium : _regular) : _regular;
        }

        /// <summary>The number face for a text, or null when the text is not a number (or the font is missing).</summary>
        public static Font For(Text t)
        {
            if (t == null || !IsNumber(t.text)) return null;
            return Face(t.fontStyle == FontStyle.Bold || t.fontStyle == FontStyle.BoldAndItalic);
        }

        /// <summary>Marker: remembers the face a number text had before it was switched, so it can go back when its text turns into words.</summary>
        public sealed class Swapped : MonoBehaviour { public Font Original; }

        /// <summary>For canvases without CinzelScreenSkin (Home, the realm map, the Battle): a number text takes the number face; a text that stopped being a number gets its old face back.</summary>
        public static void Apply(Text t)
        {
            if (t == null) return;
            Font f = For(t); Swapped sw = t.GetComponent<Swapped>();
            if (f != null)
            {
                if (t.font == f) return;
                if (sw == null) { sw = t.gameObject.AddComponent<Swapped>(); sw.Original = t.font; }
                t.font = f;
            }
            else if (sw != null) { if (sw.Original != null && t.font != sw.Original) t.font = sw.Original; Object.Destroy(sw); }
        }

        public static void ResetForTests() { _regular = _medium = null; _loaded = false; }
    }
    /// <summary>
    /// CR-1189 / CR-1190: the number face reached only the screens that carry CinzelScreenSkin or LocaleFitScan; Shop, Deck, Cards, Formation, the wallet strip and every canvas built on its own were missed. This driver (one object
    /// for the whole session) gives pure number texts the number face on every canvas WITHOUT scanning every canvas every time: it compares each active root canvas's <c>transform.hierarchyCount</c> (O(1)) and enumerates a canvas
    /// only when that count changed (new or removed objects); each Text found is registered once with a dirty-vertices callback, so a text that later turns into a number (a wallet value "0" becoming "100.3K") is handled
    /// when it changes, not by polling. A scan logs its real cost: <c>[NUMFONT] canvas=Name texts=N new=M ms=X</c>.
    /// </summary>
    public sealed class NumberFontDriver : MonoBehaviour
    {
        private float _next;
        private readonly System.Collections.Generic.List<Text> _buf = new System.Collections.Generic.List<Text>(512);
        private readonly System.Collections.Generic.Dictionary<Canvas, int> _counts = new System.Collections.Generic.Dictionary<Canvas, int>();
        private readonly System.Collections.Generic.HashSet<Text> _known = new System.Collections.Generic.HashSet<Text>();
        private int _sweep;

        /// <summary>How many canvas enumerations ran (a test reads it: an unchanged hierarchy adds none).</summary>
        public int Scans { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!Application.isPlaying || FindFirstObjectByType<NumberFontDriver>() != null) return;
            var go = new GameObject("NumberFontDriver") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go); go.AddComponent<NumberFontDriver>();
        }

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) ScanCanvas(c);
            if (++_sweep % 120 == 0) { _known.RemoveWhere(t => t == null); var gone = new System.Collections.Generic.List<Canvas>(); foreach (var k in _counts.Keys) if (k == null) gone.Add(k); foreach (var k in gone) _counts.Remove(k); }
        }

        /// <summary>One canvas: nothing unless its hierarchy size changed since the last look.</summary>
        public void ScanCanvas(Canvas c)
        {
            if (c == null || !c.isRootCanvas || !c.isActiveAndEnabled) return;
            int count = c.transform.hierarchyCount;
            if (_counts.TryGetValue(c, out int last) && last == count) return;
            _counts[c] = count; Scans++;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            c.GetComponentsInChildren(true, _buf);
            int fresh = 0;
            for (int i = 0; i < _buf.Count; i++)
            {
                Text t = _buf[i];
                if (_known.Add(t)) { fresh++; Text captured = t; t.RegisterDirtyVerticesCallback(() => NumberFont.Apply(captured)); }
                NumberFont.Apply(t);
            }
            int total = _buf.Count; _buf.Clear();
            if (fresh > 0 && Application.isPlaying) Debug.Log("[NUMFONT] canvas=" + c.name + " texts=" + total + " new=" + fresh + " ms=" + ((System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
