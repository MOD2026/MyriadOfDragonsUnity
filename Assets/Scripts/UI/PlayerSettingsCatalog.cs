using System;

namespace MyriadOfDragons.UI
{
    /// <summary>Supported player settings values — language list is the day-1 real-time translation surface.</summary>
    public static class PlayerSettingsCatalog
    {
        public const string DefaultLanguageCode = "en";

        public static readonly LanguageOption[] SupportedLanguages =
        {
            new LanguageOption("en", "English"),
            new LanguageOption("es", "Español", "beta translation"),
            new LanguageOption("fr", "Français", "beta translation"),
            new LanguageOption("de", "Deutsch", "beta translation"),
            new LanguageOption("ja", "日本語", "beta translation"),
            new LanguageOption("zh-CN", "中文 (简体)", "beta translation"),
            new LanguageOption("ko", "한국어", "beta translation"),
            new LanguageOption("pt-BR", "Português (Brasil)", "beta translation"),
            new LanguageOption("es-419", "Español (Latinoamérica)", "beta translation"),      // order 4: the codes the picker offers must be saved as chosen, or Spanish (Latin America) and Malay were stored as English
            new LanguageOption("ms", "Bahasa Melayu"),
            new LanguageOption("zh-Hans", "简体中文"),      // MT-109: every language the picker can offer must be saved as itself
            new LanguageOption("id", "Bahasa Indonesia", "beta translation"),
            new LanguageOption("th", "ไทย", "beta translation"),
            new LanguageOption("vi", "Tiếng Việt", "beta translation"),
            new LanguageOption("it", "Italiano", "beta translation"),
            new LanguageOption("nl", "Nederlands", "beta translation"),
            new LanguageOption("pl", "Polski", "beta translation"),
            new LanguageOption("ru", "Русский", "beta translation"),
            new LanguageOption("tr", "Türkçe", "beta translation"),
        };

        public static string NormalizeLanguageCode(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return DefaultLanguageCode;

            string trimmed = code.Trim();
            foreach (LanguageOption option in SupportedLanguages)
            {
                if (string.Equals(option.Code, trimmed, StringComparison.OrdinalIgnoreCase))
                    return option.Code;
            }

            return DefaultLanguageCode;
        }

        public static bool TryGetDisplayName(string code, out string displayName)
        {
            displayName = null;
            if (string.IsNullOrWhiteSpace(code)) return false;

            foreach (LanguageOption option in SupportedLanguages)
            {
                if (string.Equals(option.Code, code.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    displayName = option.DisplayName;
                    return true;
                }
            }

            return false;
        }

        public static string GetNextLanguageCode(string currentCode)
        {
            string normalized = NormalizeLanguageCode(currentCode);
            for (int i = 0; i < SupportedLanguages.Length; i++)
            {
                if (!string.Equals(SupportedLanguages[i].Code, normalized, StringComparison.Ordinal))
                    continue;

                int next = (i + 1) % SupportedLanguages.Length;
                return SupportedLanguages[next].Code;
            }

            return DefaultLanguageCode;
        }

        public readonly struct LanguageOption
        {
            public LanguageOption(string code, string displayName, string note = null)
            {
                Code = code;
                DisplayName = displayName;
                Note = note;
            }

            public string Code { get; }
            public string DisplayName { get; }
            public string Note { get; }
        }
    }
}
