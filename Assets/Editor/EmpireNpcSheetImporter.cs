using System;
using UnityEditor;
using UnityEngine;

namespace MyriadOfDragons.Editor
{
    /// <summary>FR-368: keeps the approved UX108 8x4 sheets deterministic when copied into Resources.</summary>
    public sealed class EmpireNpcSheetImporter : AssetPostprocessor
    {
        private const string Folder = "Assets/Resources/UI/Empire/Npc/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder, StringComparison.OrdinalIgnoreCase)) return;
            TextureImporter importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.spritePixelsPerUnit = 100f;
            bool cart = assetPath.EndsWith("UX108_CartHorse_Walk_8x4_96x64.png", StringComparison.OrdinalIgnoreCase);
            int cellWidth = cart ? 96 : 64, cellHeight = 64, imageHeight = 256;
            var sheets = new SpriteMetaData[32];
            string sheetName = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            for (int row = 0; row < 4; row++) for (int column = 0; column < 8; column++)
            {
                int index = row * 8 + column;
                sheets[index] = new SpriteMetaData
                {
                    name = sheetName + "_" + index,
                    rect = new Rect(column * cellWidth, imageHeight - (row + 1) * cellHeight, cellWidth, cellHeight),
                    pivot = new Vector2(0.5f, 0f),
                    alignment = (int)SpriteAlignment.Custom
                };
            }
            importer.spritesheet = sheets;
        }
    }
}
