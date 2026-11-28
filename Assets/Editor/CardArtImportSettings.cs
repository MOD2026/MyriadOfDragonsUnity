using UnityEditor;
using UnityEngine;

namespace MyriadOfDragons.EditorTools
{
    /// <summary>
    /// Recreated after a local Assets-folder loss on 2026-08-05 (this file wasn't in the Drive
    /// backup - everything else was restored from there). Automatically imports any texture
    /// under Resources/CardArt, Resources/UI, or Resources/Branding as a UI Sprite, so card art
    /// and UI images don't need a manual per-file Inspector step after import.
    /// </summary>
    public class CardArtImportSettings : AssetPostprocessor
    {
        // Ornate hand-painted frame borders (cropped from the uploaded reference-sheet PNGs,
        // caption removed - see Resources/UI/Frames/NineSlice/) need a pixel spriteBorder so
        // Image.Type.Sliced stretches only the straight edges and leaves the painted corner
        // ornamentation un-squished. 100px is an approximate best-effort measurement (the art
        // isn't perfectly symmetric - hand-painted, not a precision UI kit), not pixel-exact.
        private const string NineSlicePathMarker = "/Resources/UI/Frames/NineSlice/";
        private static readonly Vector4 NineSliceBorder = new Vector4(100, 100, 100, 100);

        // 2026-08-05: the rarity card frames (Common/Rare/Epic/Legendary_Card_Frame) and the
        // lane slot frames (Friendly/Enemy/Empty/etc _Slot) were being rendered with
        // Image.Type.Simple - a flat non-uniform stretch to fit whatever rect they're dropped
        // into, which doesn't match their native aspect ratio and visibly warps the painted
        // corner ornamentation ("the icons are distorted"). A flat 20%-of-dimension border
        // (not individually measured per file - same caveat as NineSliceBorder above) is enough
        // for Image.Type.Sliced to keep those corners undistorted regardless of the target rect.
        private const string CardFramePathSuffix = "_Card_Frame.png";
        private const string SlotPathSuffix = "_Slot.png";

        private void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            bool isManagedArt = path.Contains("/Resources/CardArt/")
                || path.Contains("/Resources/UI/")
                || path.Contains("/Resources/Branding/")
                || path.Contains("/Resources/Cinematics/")
                || path.Contains("/Resources/Story/")
                || path.Contains("/Resources/VFX/");

            if (!isManagedArt) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;

            if (path.Contains(NineSlicePathMarker))
            {
                importer.spriteBorder = NineSliceBorder;
            }
            else if (path.Contains("/Resources/UI/Frames/") && path.EndsWith(CardFramePathSuffix))
            {
                importer.spriteBorder = FractionalBorder(importer, 0.20f);
            }
            else if (path.Contains("/Resources/UI/Slots/") && path.EndsWith(SlotPathSuffix))
            {
                importer.spriteBorder = FractionalBorder(importer, 0.20f);
            }
            else if (path.Contains("/Resources/UI/Bars/"))
            {
                // Horizontal-only 9-slice: these bars were rebuilt (see the build script note in
                // the README) as [ornate left cap | plain middle | arrow right cap], so only the
                // middle should stretch. Vertical borders stay 0 - the bar is a single band
                // top to bottom and slicing it vertically would just blur it.
                importer.GetSourceTextureWidthAndHeight(out int width, out _);
                float cap = width * 0.26f;
                importer.spriteBorder = new Vector4(cap, 0f, cap, 0f);
            }

            if (IsPixelCellSheet(path))
            {
                importer.maxTextureSize = 2048;      // CR-423: code cuts these sheets by literal pixel cells of the SOURCE size; a smaller import breaks the cell rects (Sprite.Create throws)
            }
            else if (path.Contains("/Resources/CardArt/"))
            {
                importer.maxTextureSize = 512;      // MT-119 step 1: card art is shown in a card's art well, at most about 340 px wide (a 600 px tall card); 512 on the long side is about 1:1 there (was 1024)
            }
            else if (path.Contains("/Resources/UI/Icons/"))
            {
                importer.maxTextureSize = 512;
            }
            else if (path.Contains("/Resources/UI/LoadingSigilV1/"))
            {
                importer.maxTextureSize = 256;
            }
            else if (path.Contains("/Resources/UI/EnemyCrestsV1/"))
            {
                importer.maxTextureSize = 512;
            }
            else if (path.Contains("/Resources/UI/EmptyStatesV1/"))
            {
                importer.maxTextureSize = 1024;
            }
            else if (path.Contains("/Resources/UI/StoryBackdrops/") || path.Contains("/Resources/UI/Battle/") || path.Contains("/Resources/UI/Empire/States/") || path.Contains("/Resources/UI/Empire/BuildingDetail/")
                     || path.Contains("/Resources/UI/CC10/") || path.Contains("/Resources/UI/ExpeditionKit/"))
            {
                importer.maxTextureSize = 1024;      // MT-96/MT-106: full-screen backdrops, atmosphere overlays and building shells shown at 1920 wide or less; 2048 -> 1024 saves about three quarters of each. Hero art (Standees, Portraits, CardTiles, CardArt, Cards3DV1) and the Effects sheets are not in this list.
            }

            if (!IsPixelCellSheet(path)) RightSizeHeroFolders(importer, path);      // MT-119 step 1

            TextureImporterPlatformSettings androidSettings = importer.GetPlatformTextureSettings("Android");
            androidSettings.name = "Android";
            androidSettings.overridden = true;
            androidSettings.format = UsesAstc8x8(path) ? TextureImporterFormat.ASTC_8x8 : TextureImporterFormat.ASTC_6x6;      // CC13 2026-10-19: ASTC 8x8 only where the policy below says so; this postprocessor rewrites the .meta on every import, so a hand-edited format would be lost
            androidSettings.textureCompression = TextureImporterCompression.Compressed;
            androidSettings.compressionQuality = (int)TextureCompressionQuality.Normal;
            androidSettings.maxTextureSize = importer.maxTextureSize;
            importer.SetPlatformTextureSettings(androidSettings);
        }

        /// <summary>CR-423: textures whose frames/cells the code cuts with LITERAL source-pixel rects (EmpireLivingSceneView.WaterfallFrameRect, Cc10FrontierPresenter.CropLaneCell). They must keep their source size: raise this cap, never the rect.
        /// TextureCropContractTests asserts every such rect lies inside the imported texture.</summary>
        public static bool IsPixelCellSheet(string path)
        {
            return path.Contains("/Resources/UI/Empire/Fx/waterfall_flow_sheet") || path.Contains("/Resources/UI/CC10/VeinRelay/LaneControls_3Lane_5State");
        }

        private static bool IsHeroArt(string path) { return MyriadOfDragons.UI.TextureBudgetPolicy.IsHeroArt(path); }      // CR-513: the rule lives in TextureBudgetPolicy (testable)

        /// <summary>MT-96: bumping this makes Unity reimport every texture this postprocessor handles, which rewrites the metas under the new policy.</summary>
        public override uint GetVersion() { return 9; }

        /// <summary>MT-119 step 1: hero folders sized to what the 1920x1080 screens show (next power of two above 1.25x the largest on-screen size). Story portraits and cut-outs are shown at most about 800 px tall: 1024.
        /// Cards3DV1 and Story3DV1 pieces that are not thin strips (backdrops, cut-outs) follow the same rule; a thin strip (a panel header, a progress track) is drawn at its own size and keeps its cap.
        /// Standees (card figures are 525x696 sources, animation sheets are already 2048) and CardTiles (400x600 native tiles) are shown at their native size, so their caps stay.</summary>
        private static void RightSizeHeroFolders(TextureImporter importer, string path)
        {
            importer.GetSourceTextureWidthAndHeight(out int w, out int h);
            importer.maxTextureSize = MyriadOfDragons.UI.TextureBudgetPolicy.RightSizedCap(path, w, h, importer.maxTextureSize);      // CR-513: the folder caps and the full-screen hero exemption (UI/BattlePlate keeps 2048) are in TextureBudgetPolicy
        }

        /// <summary>Size policy (CC13): full-screen story backdrops are non-hero art and import at ASTC 8x8 (about 0.5 MB each); everything else stays 6x6 until the owner approves a wider 8x8 set (FR-93/FR-99 measurement).</summary>
        private static bool UsesAstc8x8(string path)
        {
            // MT-96: UI, VFX and cinematic textures import at ASTC 8x8 except the hero art, which stays 6x6.
            if (path.Contains("/Resources/UI/Cards3DV1/") && !path.Contains("/Resources/UI/Cards3DV1/Cards_Backdrop_1920x1080") && !path.Contains("/Resources/UI/Cards3DV1/pieces/Backdrop_Deck_1920x1080")) return true;      // MT-207: Cards3DV1 pieces use ASTC 8x8; full-screen backdrops stay 6x6.
            if (path.Contains("/Resources/UI/Standees/") || path.Contains("/Resources/UI/CardTiles/") || path.Contains("/Resources/CardArt/")) return true;      // CC13 2026-11-06 (MT-207 rank 2): card art is shown at about 340 px wide      // CC13 2026-11-04: card figures and tiles are shown at 220 px or less; 8x8 saves about 11 MB in the AAB
            if (IsHeroArt(path)) return false;
            if (path.Contains("/Resources/UI/") || path.Contains("/Resources/VFX/") || path.Contains("/Resources/Cinematics/")) return true;
            return path.Contains("/Resources/UI/StoryBackdrops/Story_CH") || path.Contains("/pieces/Backdrop_Chat_1920x1080") || path.Contains("/pieces/Backdrop_Friends_1920x1080") || path.Contains("/pieces/Backdrop_Mail_1920x1080") || path.Contains("/pieces/Backdrop_Deck_1920x1080") || path.Contains("/pieces/Arena_Floor");   // GUI-9: UX260 arena floor; GUI-4: UX245 clean scene backdrops
        }

        /// <summary>
        /// TextureImporter.GetSourceTextureWidthAndHeight reads the source file's actual
        /// dimensions before import finishes - the officially supported way to get pixel size
        /// at OnPreprocessTexture time, rather than depending on System.Drawing (not guaranteed
        /// available/referenced in Unity's Editor assembly) or the (not-yet-populated) imported
        /// texture itself.
        /// </summary>
        private static Vector4 FractionalBorder(TextureImporter importer, float fraction)
        {
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            float bx = width * fraction;
            float by = height * fraction;
            return new Vector4(bx, by, bx, by);
        }
    }
}
