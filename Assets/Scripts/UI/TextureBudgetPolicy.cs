using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// MT-119 / CR-513: the texture size rules of the import postprocessor (Assets/Editor/CardArtImportSettings.cs) as plain, testable methods: which art is HERO art (never right-sized below its native size), which is FULL-SCREEN hero art that
    /// must stay sharp on a 1920 wide screen (the battle board plate), and the cap a texture is right-sized to. The postprocessor only asks.
    /// </summary>
    public static class TextureBudgetPolicy
    {
        public const string BattlePlateFolder = "/Resources/UI/BattlePlate/";

        /// <summary>Hero art keeps ASTC 6x6 and its own size: standees, portraits, card tiles, 3D card art, the card face kits and the card art itself.</summary>
        public static bool IsHeroArt(string path)
        {
            return path.Contains("/Resources/UI/Standees/") || path.Contains("/Resources/UI/Portraits/") || path.Contains("/Resources/UI/CardTiles/")
                || path.Contains("/Resources/UI/Cards3DV1/") || path.Contains("/Resources/UI/CardFaceKit") || path.Contains("/Resources/CardArt/");
        }

        /// <summary>CR-513: a full-screen picture that IS the screen (the battle board plate, 1920x1080 drawn edge to edge) is never capped below the 1920 wide it is drawn at: 2048 on the long side.</summary>
        public static bool IsFullScreenHeroArt(string path) { return path.Contains(BattlePlateFolder) || path.Contains(AvatarHeroBackdrop) || path.Contains(ShopPlatesFolder) || path.Contains(Guild4DBackdropsFolder) || path.Contains(Missions4DFolder) || path.Contains(VeinRelayBackdrop); }      // GUI-6: the three Shop clean plates are full-screen pictures drawn edge to edge

        /// <summary>MT-192: the Avatar screen's hero-only backdrop is the one non-plate full-screen picture kept at its full 1920 width and 100 ppu (about +0.35 MB in the Android build). The Shop and Guild Hall backdrops and overlays stay capped. If a measured build breaches the size gate, remove this exemption first.</summary>
        public const string ShopPlatesFolder = "/Resources/UI/Shop4DV1/plates/";
        public const string Guild4DBackdropsFolder = "/Resources/UI/Guild4DV1/backdrops/";      // the Guild Landing / Store / Members-Offices scene plates, full-screen, edge to edge
        public const string VeinRelayBackdrop = "/Resources/UI/VeinRelay3DV1/pieces/Backdrop_Hall_Clean";      // R4: the Vein Relay hall plate is the whole screen (1672 x 941 source, drawn at 1920 wide): capped at 256 it was visibly pixelated
        public const string Missions4DFolder = "/Resources/UI/Missions4DV1/";      // the Missions Tavern clean plate, full-screen, edge to edge
        public const string AvatarHeroBackdrop = "/Resources/UI/Avatar/Runtime/Avatar_HeroOnly_Backdrop_1920x1080";

        /// <summary>The importer cap after the MT-119 right-sizing: <paramref name="current"/> is lowered to the folder's cap (or, for any other near full-screen non-hero UI texture of 1536x864 or more, to 1024), never raised; full-screen hero art keeps what it has.</summary>
        public static int RightSizedCap(string path, int sourceWidth, int sourceHeight, int current)
        {
            if (IsFullScreenHeroArt(path)) return current;
            int cap = 0;
            if (path.Contains("/Resources/UI/Empire/BuildingsV2/")) cap = 512;      // CC13 2026-11-06 (MT-207 rank 4): fallback building sprites are shown at a few hundred pixels
            else if (path.Contains("/Resources/UI/Portraits/")) cap = 1024;
            else if (path.Contains("/Resources/UI/Cards3DV1/") || path.Contains("/Resources/UI/Story3DV1/")) cap = 1024;
            else if (path.Contains("/Resources/UI/VFX/Sheets/")) cap = 1024;      // MT-207: effect sheets are capped before the thin-strip exemption.
            else if (path.Contains("/Resources/UI/Effects/") || path.Contains("/Resources/UI/Empire/")) cap = 1024;
            if (cap == 0)
            {
                if (!path.Contains("/Resources/UI/") || IsHeroArt(path) || path.Contains("/Resources/UI/Standees/")) return current;
                if (sourceWidth < 1536 || sourceHeight < 864) return current;
                cap = 1024;
            }
            if (path.Contains("/Resources/UI/VFX/Sheets/")) return current > cap ? cap : current;
            if (sourceWidth > 3 * sourceHeight || sourceHeight > 3 * sourceWidth) return current;      // a thin strip is drawn at its own size and keeps its cap
            return current > cap ? cap : current;
        }
    }
}
