using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>AD-78 font policy: Source Sans 3 body, with the existing Noto CJK fallback chain. Titles stay on Cinzel Decorative
    /// (HomeArtBoundLayout.CinzelBold). Inter remains the Cyrillic/Vietnamese fallback. The fallback chain lives in the fonts' importer settings (Source Sans 3 -> Noto Sans SC -> JP -> KR ->
    /// Noto Sans Thai), so a legacy Text using these fonts draws Han, kana, Hangul and Thai from the Noto faces automatically. Han characters
    /// resolve to the SC forms first (zh-CN is a supported language); ja and ko still get kana / Hangul from their own faces. If an asset is
    /// missing the OS sans is used so text never goes blank. Licences: see docs/THIRD_PARTY_FONTS_2026-10-12.md.</summary>
    public static class BodyFont
    {
        private static Font _regular, _semiBold, _bold, _osFallback;

        public static Font Regular() => _regular != null ? _regular : (_regular = Resources.Load<Font>("Fonts/SourceSans3-Regular") ?? OsSans());
        public static Font SemiBold() => _semiBold != null ? _semiBold : (_semiBold = Resources.Load<Font>("Fonts/SourceSans3-Semibold") ?? Regular());
        public static Font Bold() => _bold != null ? _bold : (_bold = Resources.Load<Font>("Fonts/SourceSans3-Bold") ?? SemiBold());

        private static Font OsSans() =>
            _osFallback != null ? _osFallback : (_osFallback = Font.CreateDynamicFontFromOSFont(new[] { StringTable.T("bodyfont.segoe_ui", "Segoe UI"), "Arial", StringTable.T("bodyfont.noto_sans", "Noto Sans"), "sans-serif" }, 24));
    }
}
