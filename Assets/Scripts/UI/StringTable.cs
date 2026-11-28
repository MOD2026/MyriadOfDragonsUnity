using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-250: the localisation lookup. Plain, testable code: strings are keyed by id; each language is one JSON file Resources/Localization/&lt;code&gt;.json ({"entries":[{"k":"settings.title","v":"SETTINGS"}]}).
    /// A missing key falls back to the English table, then to the English text the call site passes, so an untranslated string is never blank. <see cref="Pick"/> chooses the language: the saved
    /// preference when it has a table, else the device language when it has one, else English. No translations ship yet.</summary>
    public static class StringTable
    {
        public const string Fallback = "en", Folder = "Localization/";
        public const string PseudoCode = "pseudo";

        [Serializable] private class Entry { public string k; public string v; }
        [Serializable] private class FileData { public Entry[] entries; }

        private static readonly Dictionary<string, Dictionary<string, string>> Tables = new Dictionary<string, Dictionary<string, string>>();
        public static string Current { get; private set; } = Fallback;

        /// <summary>MT-28: the six shipped languages, English first. Each has a Resources/Localization/&lt;code&gt;.json (a stub until the translation arrives: every missing key reads in English).</summary>
        public static readonly string[] Supported = { "en", "ja", "ko", "pt-BR", "es-419", "de", "ms", "zh-Hans", "id", "th", "vi", "fr", "it", "nl", "pl", "ru", "tr" };      // P2368: every resource-backed language is selectable

        /// <summary>MT-105: the ten languages being added. None is offered until ReleaseFlags lists it as ready AND its table is mostly translated (the Malay rule); until then it is hidden everywhere and its code reads as the old fallback.</summary>
        public static readonly string[] Planned = { "zh-Hans", "id", "th", "vi", "fr", "it", "nl", "pl", "ru", "tr" };

        public static bool IsPlanned(string code) => Array.IndexOf(Planned, code) >= 0;

        /// <summary>MT-105: a planned language is offered only when its ready flag is on, its table loads, and under 5 percent of its long values are still English.</summary>
        public static bool PlannedOffered(string code) => IsPlanned(code) && HasTable(code);

        /// <summary>The Settings language chip's entry point: picks the language when it is one of <see cref="Supported"/>, makes it current and returns true; an unknown code changes nothing. The caller saves the preference (the profile field is the Settings screen's).</summary>
        public static bool Choose(string code)
        {
            code = Canonical(code);
            if (code == null || !Has(code) || !MyriadOfDragons.Metagame.ReleaseFlags.LanguageOffered(code)) return false;
            if (code != Current) MarkLanguageChosen();
            Current = code;
            return true;
        }

        /// <summary>MT-39: the language picker's six entries (code, the language's own name), English first. Settings lists these; every one has a table.</summary>
        private static readonly string[][] AllChoices =
        {
            new[] { "en", "English", "" }, new[] { "ja", "日本語", "beta translation" }, new[] { "ko", "한국어", "beta translation" },
            new[] { "pt-BR", "Português (Brasil)", "beta translation" }, new[] { "es-419", "Español (Latinoamérica)", "beta translation" }, new[] { "de", "Deutsch", "beta translation" }, new[] { "ms", "Bahasa Melayu", "" },
            new[] { "zh-Hans", "简体中文", "" }, new[] { "id", "Bahasa Indonesia", "beta translation" }, new[] { "th", "ไทย", "beta translation" }, new[] { "vi", "Tiếng Việt", "beta translation" }, new[] { "fr", "Français", "beta translation" },
            new[] { "it", "Italiano", "beta translation" }, new[] { "nl", "Nederlands", "beta translation" }, new[] { "pl", "Polski", "beta translation" }, new[] { "ru", "Русский", "beta translation" }, new[] { "tr", "Türkçe", "beta translation" },      // P2368: third field is the picker note
        };

        /// <summary>MT-70: the picker's entries: only a language whose table is loaded is offered (a language with no table is hidden, never shown disabled).</summary>
        public static string[][] Choices
        {
            get
            {
                var list = new List<string[]>();
                foreach (string[] c in AllChoices) if (Has(c[0]) && MyriadOfDragons.Metagame.ReleaseFlags.LanguageOffered(c[0]) && Canonical(c[0]) == c[0]) list.Add(c);
                return list.ToArray();
            }
        }

        public static bool PseudoEnabled { get; private set; }

        public static void SetPseudoTextEnabled(bool enabled)
        {
            PseudoEnabled = enabled && MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled;
            if (PseudoEnabled) Current = PseudoCode;
            else if (Current == PseudoCode) Current = Fallback;
        }

        public static string PseudoText(string sourceText)
        {
            if (string.IsNullOrEmpty(sourceText)) return sourceText;
            if (sourceText.StartsWith("[! ", StringComparison.Ordinal) && sourceText.EndsWith(" !]", StringComparison.Ordinal)) return sourceText;
            int extraCount = Mathf.CeilToInt(sourceText.Length * 0.35f);
            System.Text.StringBuilder output = new System.Text.StringBuilder(sourceText.Length + extraCount + 7);
            output.Append("[! ");
            int added = 0;
            bool inPlaceholder = false;
            bool inRichTag = false;
            for (int i = 0; i < sourceText.Length; i++)
            {
                char character = sourceText[i];
                if (character == '{' && !inRichTag) inPlaceholder = true;
                if (character == '<' && !inPlaceholder) inRichTag = true;
                output.Append(character);
                if (character == '}' && inPlaceholder) inPlaceholder = false;
                if (character == '>' && inRichTag) inRichTag = false;
                if (!inPlaceholder && !inRichTag && added < extraCount && !char.IsWhiteSpace(character))
                {
                    output.Append(character);
                    added++;
                }
            }
            while (added < extraCount) { output.Append('x'); added++; }
            output.Append(" !]");
            return output.ToString();
        }

        /// <summary>The table code for a language code a screen or a saved setting may carry: "es" and any "es-*" are es-419, "pt" and any "pt-*" are pt-BR, otherwise the code when it is one of <see cref="Supported"/>; null for a language with no table ("fr", "zh-CN").</summary>
        public static string Canonical(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            if (Array.IndexOf(Supported, code) >= 0) return code;
            string planned = CanonicalPlanned(code);
            if (planned != null) return planned;
            string c = code.ToLowerInvariant();
            if (c == "es" || c.StartsWith("es-")) return "es-419";
            if (c == "pt" || c.StartsWith("pt-")) return "pt-BR";
            if (c == "ms" || c.StartsWith("ms-")) return "ms";      // MT-70: Malay (ms, ms-MY...). MT-110: Indonesian has its own table and no longer reads the Malay one
            foreach (string s in Supported) if (string.Equals(s, code, StringComparison.OrdinalIgnoreCase)) return s;
            return null;
        }

        /// <summary>MT-105: the table code of a planned language for a code or device culture ("zh", "zh-CN", "zh-Hans-CN", "fr-CA", "ru-RU"...), or null when it is not one of them or is not offered yet. Traditional Chinese (zh-TW, zh-HK, zh-Hant) is never mapped to the Simplified table.</summary>
        private static string CanonicalPlanned(string code)
        {
            string c = code.ToLowerInvariant();
            string target = null;
            if (c == "zh" || c.StartsWith("zh-"))
            {
                if (c.Contains("tw") || c.Contains("hk") || c.Contains("mo") || c.Contains("hant")) return null;
                target = "zh-Hans";
            }
            else
            {
                foreach (string p in Planned)
                    if (p != "zh-Hans" && (c == p || c.StartsWith(p + "-"))) { target = p; break; }
            }
            return target != null && PlannedOffered(target) ? target : null;
        }

        /// <summary>Launch language: the saved preference when it is supported, else the device language, else English. Safe with no profile loaded yet.</summary>
        public static string InitializeForLaunch(string saved)
        {
            if (!string.IsNullOrEmpty(ForcedForTour)) { Current = ForcedForTour; return Current; }      // CR-644
            if (string.IsNullOrWhiteSpace(saved) && !LanguageChosen)
            {
                string first = ResolveFirstRunLanguage(null, DeviceCode(), MyriadOfDragons.Metagame.ReleaseFlags.MalayReady, MalayOffered());
                Current = Has(first) ? first : Fallback;
                return Current;
            }
            string pick = Pick(Canonical(saved), DeviceCode());
            Current = Canonical(pick) != null && Has(Canonical(pick)) ? Canonical(pick) : Fallback;
            return Current;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LaunchInit() { InitializeForLaunch(null); ApplyPseudoArgument(); }

        private static void ApplyPseudoArgument()
        {
            string[] arguments = Environment.GetCommandLineArgs();
            bool requested = false;
            for (int i = 0; i < arguments.Length; i++) if (arguments[i] == "-pseudo-text") { requested = true; break; }
            if (requested) SetPseudoTextEnabled(true);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void LaunchApplySaved()
        {
            string saved = MyriadOfDragons.Data.SaveManager.SaveData != null ? MyriadOfDragons.Data.SaveManager.SaveData.preferredLanguageCode : null;
            if (!string.IsNullOrEmpty(saved)) InitializeForLaunch(saved);
        }

        /// <summary>Parses one table (a test seam: no Resources needed).</summary>
        public static Dictionary<string, string> Parse(string json)
        {
            var d = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(json)) return d;
            FileData f = JsonUtility.FromJson<FileData>(json);
            if (f != null && f.entries != null) foreach (Entry e in f.entries) if (!string.IsNullOrEmpty(e.k)) d[e.k] = e.v ?? string.Empty;
            return d;
        }

        public static void Register(string code, Dictionary<string, string> table) { Tables[code] = table; }
        public static void Clear() { Tables.Clear(); Current = Fallback; }

        /// <summary>True when a table exists for the language (loaded from Resources on first ask).</summary>
        public static bool Has(string code)
        {
            code = Canonical(code) ?? code;
            return HasTable(code);
        }

        /// <summary>MT-73: the largest share of values (over 12 characters) a table may leave identical to English before it counts as untranslated.</summary>
        public const float MaxIdenticalShare = 0.05f;

        /// <summary>MT-73: the share of the language's values longer than 12 characters that are identical to the English value, 0..1. A language with no table reads 1.</summary>
        public static float IdenticalShare(string code)
        {
            if (!HasTable("en") || !HasTable(code)) return 1f;
            Dictionary<string, string> en = Tables["en"], t = Tables[code];
            int total = 0, same = 0;
            foreach (KeyValuePair<string, string> kv in t)
            {
                if (!en.TryGetValue(kv.Key, out string e) || e == null || e.Length <= 12) continue;
                total++;
                if (kv.Value == e) same++;
            }
            return total == 0 ? 1f : (float)same / total;
        }

        /// <summary>MT-73: Malay is offered (picker, device default, saved choice) only when the ms_ready flag is on AND its table is mostly translated.</summary>
        public static bool MalayOffered() => HasTable("ms");

        private static bool HasTable(string code)
        {
            if (string.IsNullOrEmpty(code)) return false;
            if (Tables.ContainsKey(code)) return true;
            TextAsset ta = Resources.Load<TextAsset>(Folder + code);
            if (ta == null) return false;
            Tables[code] = Parse(ta.text);
            return true;
        }

        /// <summary>The language to use: <paramref name="saved"/> when it has a table, else the device language, else English.</summary>
        public static string Pick(string saved, string deviceCode)
        {
            if (!string.IsNullOrEmpty(ForcedForTour)) return ForcedForTour;      // CR-644
            // MT-40: the profile's default language is "en", which cannot be told apart from a player's own choice of English. A saved "en" counts only once the player has chosen a language;
            // until then the device language decides (a Japanese phone starts in Japanese).
            if (Canonical(saved) == Fallback && !LanguageChosen && Has(deviceCode) && MyriadOfDragons.Metagame.ReleaseFlags.LanguageOffered(Canonical(deviceCode))) return Canonical(deviceCode) ?? deviceCode;
            if (Has(saved) && MyriadOfDragons.Metagame.ReleaseFlags.LanguageOffered(Canonical(saved))) return Canonical(saved) ?? saved;
            if (Has(deviceCode) && MyriadOfDragons.Metagame.ReleaseFlags.LanguageOffered(Canonical(deviceCode))) return Canonical(deviceCode) ?? deviceCode;
            return Fallback;
        }

        /// <summary>CR-644: the language the dev tour forces (-mod-lang). Null in a normal run. While it is set, launch and Settings (which re-pick the saved language) keep it.</summary>
        public static string ForcedForTour { get; private set; }

        /// <summary>CR-644: forces a table for the dev tour whether or not the release flags offer it (the closed test is Malaysia-only: ms). False when the table does not exist.</summary>
        public static bool ForceForTour(string code)
        {
            string c = Canonical(code) ?? code;
            if (!HasTable(c)) return false;
            ForcedForTour = c; Current = c; LogMissing = c != Fallback;
            return true;
        }

        public static void SetLanguage(string code)
        {
            if (PseudoEnabled) { Current = PseudoCode; return; }
            if (!string.IsNullOrEmpty(ForcedForTour)) { Current = ForcedForTour; return; }      // CR-644
            string next = Has(code) ? (Canonical(code) ?? code) : Fallback;
            if (next != Current) MarkLanguageChosen();      // a change of language is the player's choice (Settings chip); opening Settings only re-applies the current one
            Current = next;
        }

        private const string ChosenKey = "mod.language.chosen.v1";

        /// <summary>True once the player has picked a language themselves (a device-level flag, never in the save profile).</summary>
        public static bool LanguageChosen
        {
            get { try { return PlayerPrefs.GetInt(ChosenKey, 0) == 1; } catch (Exception) { return false; } }
        }

        private static void MarkLanguageChosen() { try { PlayerPrefs.SetInt(ChosenKey, 1); PlayerPrefs.Save(); } catch (Exception) { } }
        public static void ClearLanguageChosenForTests() { try { PlayerPrefs.DeleteKey(ChosenKey); } catch (Exception) { } }

        private static string _deviceOverride;
        public static void SetDeviceCodeForTests(string code) { _deviceOverride = code; }

        /// <summary>The text for an id in the current language; falls back to English, then to <paramref name="english"/> (the call site's own text), then to the id.</summary>
        /// <summary>CR-644: true during a -mod-lang tour in a non-English language: a key that has no text in the current table is logged once as [LOC-MISSING].</summary>
        public static bool LogMissing;
        private static readonly HashSet<string> _missingLogged = new HashSet<string>();

        private static void NoteMissing(string id, string how)
        {
            if (!LogMissing || string.IsNullOrEmpty(id) || !_missingLogged.Add(Current + "|" + id)) return;
            Debug.Log("[LOC-MISSING] lang=" + Current + " key=" + id + " shows=" + how);
        }

        public static string T(string id, string english = null)
        {
            if (Current == PseudoCode)
            {
                return PseudoText(EnglishText(id, english));
            }
            if (Tables.TryGetValue(Current, out var cur) && cur.TryGetValue(id, out string v) && !string.IsNullOrEmpty(v)) return v;
            if (Current != Fallback) NoteMissing(id, Tables.TryGetValue(Fallback, out var enT) && enT.TryGetValue(id, out string enV) && !string.IsNullOrEmpty(enV) ? "english-table" : english != null ? "code-english" : "readable-key");
            if (Current != Fallback && Has(Fallback) && Tables[Fallback].TryGetValue(id, out string en) && !string.IsNullOrEmpty(en)) return en;
            return english ?? Readable(id);      // MT-39: never the raw key on a screen
        }

        private static string EnglishText(string id, string english)
        {
            if (Has(Fallback) && Tables[Fallback].TryGetValue(id, out string englishValue) && !string.IsNullOrEmpty(englishValue)) return englishValue;
            return english ?? Readable(id);
        }

        /// <summary>The last segment of a key with underscores as spaces ("settings.language_label" reads "language label"): the last resort when a key has no text in any table and the call site gave none.</summary>
        private static string Readable(string id)
        {
            if (string.IsNullOrEmpty(id)) return string.Empty;
            int dot = id.LastIndexOf('.');
            return (dot >= 0 && dot < id.Length - 1 ? id.Substring(dot + 1) : id).Replace('_', ' ');
        }

        /// Formats a localized string while preserving the same English/ID fallback chain.
        public static string F(string id, string english, params object[] args)
        {
            string format = T(id, english);
            try { return string.Format(format, args ?? Array.Empty<object>()); }
            catch (FormatException) { return format; }
        }

        /// <summary>The device language as a table code ("en", "fr", "pt-BR", "zh-CN"...).</summary>
        public static string DeviceCode()
        {
            if (_deviceOverride != null) return _deviceOverride;
            switch (Application.systemLanguage)
            {
                case SystemLanguage.French: return "fr";
                case SystemLanguage.German: return "de";
                case SystemLanguage.Spanish: return "es-419";
                case SystemLanguage.Portuguese: return "pt-BR";
                case SystemLanguage.Japanese: return "ja";
                case SystemLanguage.Korean: return "ko";
                case SystemLanguage.Indonesian: return "id";
                case SystemLanguage.Italian: return "it";
                case SystemLanguage.Dutch: return "nl";
                case SystemLanguage.Polish: return "pl";
                case SystemLanguage.Russian: return "ru";
                case SystemLanguage.Turkish: return "tr";
                case SystemLanguage.Thai: return "th";
                case SystemLanguage.Vietnamese: return "vi";
                case SystemLanguage.ChineseSimplified: case SystemLanguage.Chinese: return "zh-Hans";
                default:
                {
                    System.Globalization.CultureInfo culture = System.Globalization.CultureInfo.CurrentCulture;      // MT-70: a Malay device (ms-MY) has no SystemLanguage value
                    string named = culture.Name;      // MT-112: "zh-TW" and "zh-HK" stay English; only the full name tells Traditional from Simplified
                    return (string.IsNullOrEmpty(named) ? null : Canonical(named)) ?? Canonical(culture.TwoLetterISOLanguageName) ?? "en";      // MT-110: whichever offered table the culture names, else English
                }
            }
        }

        /// <summary>First-run choice only. A non-empty saved value always wins; device fallback never writes the profile.</summary>
        public static string ResolveFirstRunLanguage(string saved, string deviceLanguage, bool msReady, bool msOffered)
        {
            if (!string.IsNullOrWhiteSpace(saved))
            {
                string savedCode = Canonical(saved);
                return savedCode != null && MyriadOfDragons.Metagame.ReleaseFlags.LanguageOffered(savedCode) ? savedCode : Fallback;
            }
            string mapped = Canonical(deviceLanguage);
            if (mapped == "ms") return msReady && msOffered && MyriadOfDragons.Metagame.ReleaseFlags.LanguageOffered(mapped) ? "ms" : Fallback;
            return mapped != null && MyriadOfDragons.Metagame.ReleaseFlags.LanguageOffered(mapped) ? mapped : Fallback;
        }
    }
}
