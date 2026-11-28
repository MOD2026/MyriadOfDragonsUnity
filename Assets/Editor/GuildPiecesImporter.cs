using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MyriadOfDragons.EditorTools
{
    /// <summary>GUI-8/ CU-213: imports the cut guild, terrain and settings pieces from their manifests.</summary>
    public sealed class GuildPiecesImporter : AssetPostprocessor
    {
        [Serializable] private sealed class Manifest { public Piece[] pieces; }
        [Serializable] private sealed class Piece { public string file; public NineSlice nine_slice; public NineSlice nine_slice_estimate; public string crown_class; public int body_top_row_in_sprite; public int[] crown_zone_x_in_body; public string crown_piece_exact; public int crown_x_in_body; public int crown_y_in_body; }
        [Serializable] private sealed class NineSlice { public float left, top, right, bottom; }

        private static readonly Dictionary<string, Manifest> cache = new Dictionary<string, Manifest>(StringComparer.OrdinalIgnoreCase);

        private void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.Contains("/Resources/UI/GuildPieces4DV2/") && !path.Contains("/Resources/UI/EmpireTerrain3DV1/pieces/") && !path.Contains("/Resources/UI/SettingsKit3DV1/") && !path.Contains("/Resources/UI/UtilityPieces4DV1/") && !path.Contains("/Resources/UI/WorldMapGround/") && !path.Contains("/Resources/UI/SpellLibrary3DV1/")) return;

            TextureImporter importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            Piece piece = FindPiece(path);
            NineSlice border = piece == null ? null : (piece.nine_slice ?? piece.nine_slice_estimate);
            if (border != null && !Path.GetFileName(path).StartsWith("CC_Arch_Card_", StringComparison.OrdinalIgnoreCase))
                importer.spriteBorder = new Vector4(border.left, border.bottom, border.right, border.top);

            if (path.Contains("/Resources/UI/EmpireTerrain3DV1/pieces/ET_Edge_") || path.EndsWith("/ET_Edge_Mist.png", StringComparison.OrdinalIgnoreCase) || path.EndsWith("/WorldMap_Ground_Tile.png", StringComparison.OrdinalIgnoreCase))
                importer.wrapMode = TextureWrapMode.Repeat;
        }

        private static Piece FindPiece(string path)
        {
            string manifestName = ManifestName(path);
            if (manifestName == null) return null;
            if (!cache.TryGetValue(manifestName, out Manifest manifest))
            {
                string full = Path.Combine("Assets/Editor/ImporterData", manifestName);
                if (!File.Exists(full)) return null;
                manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(full));
                cache[manifestName] = manifest;
            }
            string file = Path.GetFileName(path);
            foreach (Piece p in manifest.pieces ?? Array.Empty<Piece>()) if (string.Equals(p.file, file, StringComparison.OrdinalIgnoreCase)) return p;
            return null;
        }

        private static string ManifestName(string path)
        {
            if (path.Contains("/GuildPieces4DV2/Store/")) return "GuildStore_manifest.json";
            if (path.Contains("/GuildPieces4DV2/Research/")) return "GuildResearch_manifest.json";
            if (path.Contains("/GuildPieces4DV2/Rankings/")) return "GuildRankings_manifest.json";
            if (path.Contains("/GuildPieces4DV2/Expedition/")) return "GuildExpedition_manifest.json";
            if (path.Contains("/GuildPieces4DV2/Members/")) return "GuildMembersOffices_manifest.json";
            if (path.Contains("/GuildPieces4DV2/Embassy/")) return "GuildEmbassyHelp_manifest.json";
            if (path.Contains("/EmpireTerrain3DV1/pieces/")) return "EmpireGroundEdge_manifest.json";
            if (path.Contains("/SettingsKit3DV1/")) return "Settings_manifest.json";
            if (path.Contains("/UtilityPieces4DV1/Events/")) return "Events_manifest.json";
            if (path.Contains("/UtilityPieces4DV1/WarRoom/")) return "WarRoom_manifest.json";
            if (path.Contains("/UtilityPieces4DV1/BattlePass/")) return "BattlePass_manifest.json";
            if (path.Contains("/UtilityPieces4DV1/DailyLoginQuests/")) return "DailyLoginQuests_manifest.json";
            if (path.Contains("/UtilityPieces4DV1/CommandCircuit/")) return "CommandCircuit_manifest.json";
            if (path.Contains("/UtilityPieces4DV1/Small/")) return "Small_manifest.json";
            if (path.Contains("/SpellLibrary3DV1/")) return "SpellLibrary_manifest.json";
            return null;
        }

        public override uint GetVersion() => 1;
        public override int GetPostprocessOrder() => 1000;

        public static void ReimportAllBatch()
        {
            try
            {
                string[] roots = { "Assets/Resources/UI/GuildPieces4DV2", "Assets/Resources/UI/EmpireTerrain3DV1/pieces", "Assets/Resources/UI/SettingsKit3DV1", "Assets/Resources/UI/SpellLibrary3DV1" };
                foreach (string root in roots)
                    foreach (string path in Directory.GetFiles(root, "*.png", SearchOption.AllDirectories))
                        AssetDatabase.ImportAsset(path.Replace('\\', '/'), ImportAssetOptions.ForceUpdate);
                AssetDatabase.SaveAssets();
                Debug.Log("[CU-213] GUI-8 manifest reimport complete");
                UnityEditor.EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError("[CU-213] GUI-8 manifest reimport failed: " + ex);
                UnityEditor.EditorApplication.Exit(1);
            }
        }
    }
}
