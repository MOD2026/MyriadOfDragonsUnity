#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace MyriadOfDragons.Editor
{
    /// <summary>One-shot Android icon setup for the approved AndroidLaunch layers.</summary>
    public static class AndroidIconSetup
    {
        private const string Root = "Assets/_StoreAssets/AndroidLaunch";
        private const string Pieces = Root + "/pieces";
        private const string Generated = Root + "/generated";

        [MenuItem("MoD/Apply Android Icons")]
        public static void Apply()
        {
            Texture2D foreground = Load("Icon_Foreground");
            Texture2D background = Load("Icon_Background");
            Texture2D monochrome = Load("Icon_Monochrome");
            if (foreground == null || background == null || monochrome == null)
                throw new InvalidOperationException("AndroidLaunch icon layers are incomplete.");

            Prepare(foreground); Prepare(background); Prepare(monochrome);
            EnsureGeneratedFolder();
            GenerateCompositeSet(foreground, background, "Legacy");
            GenerateCompositeSet(foreground, background, "Round");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Texture2D[] legacy = LoadGeneratedSet("Legacy");
            Texture2D[] round = LoadGeneratedSet("Round");

            NamedBuildTarget android = NamedBuildTarget.Android;
            ApplyLayered(android, AndroidPlatformIconKind.Adaptive, new[] { background, foreground });
            ApplySingle(android, AndroidPlatformIconKind.Legacy, legacy);
            ApplySingle(android, AndroidPlatformIconKind.Round, round);

            Debug.Log("[AndroidIconSetup] adaptive, legacy and round icons assigned; monochrome layer deferred because this Unity API has no monochrome kind.");
            Debug.LogWarning("[AndroidIconSetup] Unity 6000.5 exposes Adaptive, Legacy and Round only; no Monochrome PlatformIconKind or notification-icon API is available. Monochrome and Notification_Small_96.png need an Android manifest/package owner decision.");
        }

        private static Texture2D Load(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Pieces}/{name}_432.png");

        private static void Prepare(Texture2D texture)
        {
            string path = AssetDatabase.GetAssetPath(texture);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.isReadable = true;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        private static void ApplyLayered(NamedBuildTarget target, PlatformIconKind kind, Texture2D[] layers)
        {
            PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(target, kind);
            for (int i = 0; i < icons.Length; i++)
            {
                Texture2D[] assigned = new Texture2D[icons[i].maxLayerCount];
                for (int layer = 0; layer < assigned.Length; layer++)
                    assigned[layer] = layers[Mathf.Min(layer, layers.Length - 1)];
                icons[i].SetTextures(assigned);
            }
            PlayerSettings.SetPlatformIcons(target, kind, icons);
        }

        private static void ApplySingle(NamedBuildTarget target, PlatformIconKind kind, Texture2D[] textures)
        {
            PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(target, kind);
            for (int i = 0; i < icons.Length; i++)
                icons[i].SetTexture(textures[Mathf.Min(i, textures.Length - 1)]);
            PlayerSettings.SetPlatformIcons(target, kind, icons);
        }

        private static void GenerateCompositeSet(Texture2D foreground, Texture2D background, string name)
        {
            int[] sizes = { 192, 144, 96, 72, 48 };
            for (int i = 0; i < sizes.Length; i++)
            {
                int size = sizes[i];
                Texture2D output = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
                Color32[] bg = background.GetPixels32();
                Color32[] fg = foreground.GetPixels32();
                Color32[] pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int sx = x * 432 / size;
                    int sy = y * 432 / size;
                    Color32 b = bg[sy * 432 + sx], f = fg[sy * 432 + sx];
                    float a = f.a / 255f;
                    pixels[y * size + x] = new Color32(
                        (byte)(f.r * a + b.r * (1f - a)),
                        (byte)(f.g * a + b.g * (1f - a)),
                        (byte)(f.b * a + b.b * (1f - a)), 255);
                }
                output.SetPixels32(pixels); output.Apply(false, false);
                string assetPath = $"{Generated}/Icon_{name}_{size}.png";
                File.WriteAllBytes(assetPath, output.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(output);
            }
        }

        private static Texture2D[] LoadGeneratedSet(string name)
        {
            int[] sizes = { 192, 144, 96, 72, 48 };
            Texture2D[] result = new Texture2D[sizes.Length];
            for (int i = 0; i < sizes.Length; i++)
                result[i] = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Generated}/Icon_{name}_{sizes[i]}.png");
            return result;
        }

        private static void EnsureGeneratedFolder()
        {
            if (!Directory.Exists(Generated)) Directory.CreateDirectory(Generated);
        }
    }
}
#endif
