using UnityEngine;

namespace MyriadOfDragons.UI
{
    public enum CurrencyKind { Gold, Gems, Materials, Stamina }

    /// <summary>MS-51 (D90): KIT_CURRENCY_ICONS_V1, the one set of currency icons (imported unchanged under Resources/UI/CurrencyIcons). The 32 px piece is used at 32 px and
    /// below, the 64 px piece above that (up to 64). A missing piece returns null so a caller can draw nothing.</summary>
    public static class CurrencyIcons
    {
        public const string Root = "UI/CurrencyIcons/";

        public static Sprite Get(CurrencyKind kind, float pixelSize) =>
            Resources.Load<Sprite>(Root + "CI_" + kind + "_" + (pixelSize <= 32f ? 32 : 64));

        /// <summary>The icon for a wallet label ("Gold", "Gems", "Stamina", "Materials"), else null.</summary>
        public static Sprite ForLabel(string label, float pixelSize)
        {
            switch (label)
            {
                case "Gold": return Get(CurrencyKind.Gold, pixelSize);
                case "Gems": return Get(CurrencyKind.Gems, pixelSize);
                case "Stamina": return Get(CurrencyKind.Stamina, pixelSize);
                case "Materials": return Get(CurrencyKind.Materials, pixelSize);
                default: return null;
            }
        }
    }
}
