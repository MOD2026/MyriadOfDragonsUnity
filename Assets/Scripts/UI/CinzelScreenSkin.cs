using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>MS-24: puts the Cinzel face (HomeArtBoundLayout.CinzelBold / CinzelRegular, with the existing serif fallback) on every legacy Text under a screen
    /// canvas that is still on the plain sans, and keeps every such text at 22 px or more. Runs once when attached and then re-scans a few times a second so
    /// rows built later (lists, modals) are covered too. A text whose characters Cinzel cannot draw (arrows, stars) keeps its original face rather than
    /// showing tofu. Best-fit text keeps its range but with a 22 px floor. Nothing else about a text (string, colour, anchors) is touched.</summary>
    public sealed class CinzelScreenSkin : MonoBehaviour
    {
        public const int MinFontSize = 22;

        /// <summary>Opt-out marker: a text carrying it keeps this smaller floor instead of <see cref="MinFontSize"/> (WH-72: the day-card state word).</summary>
        public sealed class SmallTextFloor : MonoBehaviour { public int Min = 16; }
        private const float ScanIntervalSeconds = 0.25f;

        private readonly Dictionary<Text, Font> _original = new Dictionary<Text, Font>();
        private readonly Dictionary<Text, string> _fitSeen = new Dictionary<Text, string>();
        private float _next;

        public static CinzelScreenSkin Attach(GameObject root)
        {
            if (root == null) return null;
            CinzelScreenSkin skin = root.GetComponent<CinzelScreenSkin>();
            if (skin == null) skin = root.AddComponent<CinzelScreenSkin>();
            skin.Apply();
            return skin;
        }

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + ScanIntervalSeconds;
            Apply();
        }

        private readonly TextSizeScaler _textScaler = new TextSizeScaler();      // CR-872: the TEXT SIZE scaling lives in the shared scaler (the Empire Home and the realm map use it too)

        /// <summary>One pass over the subtree (inactive objects included).</summary>
        public void Apply()
        {
            Font bold = HomeArtBoundLayout.CinzelBold();
            Font regular = HomeArtBoundLayout.CinzelRegular();
            foreach (Text t in GetComponentsInChildren<Text>(true))
            {
                if (t == null) continue;
                // BodyFont is an explicit typography assignment, not a name convention. Preserve it
                // so the global skin cannot turn Source Sans 3 dialogue, campaign, or hub copy into serif text.
                if (t.font == BodyFont.Regular() || t.font == BodyFont.SemiBold() || t.font == BodyFont.Bold() || (_original.ContainsKey(t) && (t.font == _jp || t.font == _kr)))
                {
                    // MT-39: body copy keeps Source Sans for Latin text, but Japanese and Korean text must use the CJK face (Source Sans has no kana, Han or Hangul)
                    Font sf = ScriptFont(t.text);
                    if (sf != null) { if (!_original.ContainsKey(t)) _original[t] = t.font; if (t.font != sf) t.font = sf; }
                    else if (_original.TryGetValue(t, out Font body) && body != null && t.font != body && (t.font == _jp || t.font == _kr)) t.font = body;
                    continue;
                }
                Font target = NumberFont.For(t) ?? (t.fontStyle == FontStyle.Bold || t.fontStyle == FontStyle.BoldAndItalic ? bold : regular);      // CR-1164: a number text takes the number face (Inter); words stay Cinzel
                if (target == null) continue;
                bool drawable = CanDraw(target, t.text);
                if (drawable)
                {
                    if (t.font != target)
                    {
                        if (!_original.ContainsKey(t)) _original[t] = t.font;
                        t.font = target;
                    }
                }
                else if (ScriptFont(t.text) is Font script)
                {
                    if (t.font != script) { if (!_original.ContainsKey(t)) _original[t] = t.font; t.font = script; }      // MT-28: Japanese and Korean text uses its own face
                }
                else if (_original.TryGetValue(t, out Font orig) && orig != null && t.font != orig)
                {
                    t.font = orig; // the text changed to something Cinzel cannot draw
                }

                int floor = t.TryGetComponent(out SmallTextFloor small) ? small.Min : MinFontSize;
                if (StringTable.Current != "en" && Application.isPlaying && (!_fitSeen.TryGetValue(t, out string seen) || seen != t.text)) { _fitSeen[t] = t.text; LocaleFit.Apply(t); }      // CR-503: Malay and other long languages: best-fit down to 18 instead of overflowing the box
                if (t.GetComponent<LocaleFit.Fitted>() != null) { /* fitted by the net: keeps its 18 px minimum */ }
                else if (t.resizeTextForBestFit)
                {
                    if (t.resizeTextMinSize < floor) t.resizeTextMinSize = floor;
                    if (t.resizeTextMaxSize < floor) t.resizeTextMaxSize = floor;
                }
                else if (t.fontSize < floor) t.fontSize = floor;
            }
            _textScaler.Apply(transform);      // CR-864
        }

        private static Font _jp, _kr, _sc, _thai, _inter;

        private static bool IsThai(char c) => c >= 0x0E00 && c <= 0x0E7F;
        private static bool IsCyrillic(char c) => c >= 0x0400 && c <= 0x052F;
        private static bool IsVietnameseLatin(char c) => c >= 0x1EA0 && c <= 0x1EF9 || c == 0x0102 || c == 0x0103 || c == 0x0110 || c == 0x0111 || c == 0x01A0 || c == 0x01A1 || c == 0x01AF || c == 0x01B0;

        /// <summary>The face that draws a Japanese or Korean string (Noto Sans KR draws Hangul and kana; Noto Sans JP draws kana and Han), or null when the string needs neither or no face draws all of it.</summary>
        public static Font ScriptFont(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            bool hangul = false, cjk = false;
            foreach (char c in s) { if (c >= 0xAC00 && c <= 0xD7AF || c >= 0x1100 && c <= 0x11FF) hangul = true; else if (c >= 0x3040 && c <= 0x9FFF) cjk = true; }
            if (!hangul && !cjk)
            {
                // MT-105: Thai has its own face; Cyrillic and Vietnamese Latin are drawn by Inter (Cinzel has neither).
                bool thai = false, cyrillicOrViet = false;
                foreach (char c in s) { if (IsThai(c)) thai = true; else if (IsCyrillic(c) || IsVietnameseLatin(c)) cyrillicOrViet = true; }
                if (thai && MyriadOfDragons.Metagame.ReleaseFlags.LanguageOffered("th")) { if (_thai == null) _thai = Resources.Load<Font>("Fonts/NotoSansThai-Regular"); return _thai != null && CanDraw(_thai, s) ? _thai : null; }
                if (cyrillicOrViet) { if (_inter == null) _inter = Resources.Load<Font>("Fonts/Inter-Regular"); return _inter != null && CanDraw(_inter, s) ? _inter : null; }
                return null;
            }
            // MT-105: with Simplified Chinese chosen, Han text uses Noto Sans SC when it is shipped (the JP face lacks the simplified-only forms).
            if (!hangul && StringTable.Current == "zh-Hans" && MyriadOfDragons.Metagame.ReleaseFlags.LanguageOffered("zh-Hans"))
            {
                if (_sc == null) _sc = Resources.Load<Font>("Fonts/NotoSansSC-Regular");
                if (_sc != null && CanDraw(_sc, s)) return _sc;
            }
            if (hangul && !MyriadOfDragons.Metagame.ReleaseFlags.LanguageOffered("ko")) return null;
            if (!hangul && !MyriadOfDragons.Metagame.ReleaseFlags.LanguageOffered("ja")) return null;
            if (_kr == null && MyriadOfDragons.Metagame.ReleaseFlags.LanguageOffered("ko")) _kr = Resources.Load<Font>("Fonts/NotoSansKR-Regular");
            if (_jp == null && MyriadOfDragons.Metagame.ReleaseFlags.LanguageOffered("ja")) _jp = Resources.Load<Font>("Fonts/NotoSansJP-Regular");
            Font pick = hangul ? _kr : (_jp != null ? _jp : _kr);
            return pick != null && CanDraw(pick, s) ? pick : null;
        }

        private static bool CanDraw(Font font, string s)
        {
            if (string.IsNullOrEmpty(s)) return true;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\n' || c == '\r' || c == '\t' || c == ' ') continue;
                if (c == '<') return false; // rich-text tags or a "<" glyph: leave to the original face
                if (!font.HasCharacter(c)) return false;
            }
            return true;
        }
    }
}
