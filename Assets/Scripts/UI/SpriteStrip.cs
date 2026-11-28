using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-60: sprite-strip playback, plain and testable (no MonoBehaviour, no uGUI). A strip is ONE horizontal sheet of equally wide frames,
    /// <c>Assets/Resources/UI/VFX/Sheets/&lt;Effect&gt;_sheet_8.png</c> (8 frames). The player maths is a pure function of elapsed time: frame = floor(elapsed * fps), played ONCE
    /// (the last frame holds until the effect is destroyed). A missing sheet returns null and the caller falls back to the existing static PNG, so this lands before the art does.
    /// Presentation only.
    /// </summary>
    public static class SpriteStrip
    {
        public const string SheetRoot = "UI/VFX/Sheets/";
        public const int DefaultFrames = 8;
        /// <summary>12-16 fps range; 14 reads smoothly on a short impact without looking like a slideshow.</summary>
        public const float MinFps = 12f, MaxFps = 16f, DefaultFps = 14f;

        public static float ClampFps(float fps) => Mathf.Clamp(fps, MinFps, MaxFps);

        /// <summary>Resource path of an effect's sheet, e.g. <c>UI/VFX/Sheets/Blood_Splash_sheet_8</c>.</summary>
        public static string SheetPath(string effectBaseName, int frames = DefaultFrames) => effectBaseName.StartsWith("UI/") ? effectBaseName : SheetRoot + effectBaseName + "_sheet_" + frames;

        /// <summary>Frame to show after <paramref name="elapsed"/> seconds: floor(elapsed * fps), clamped to the strip (play once: the last frame holds).</summary>
        public static int FrameIndex(float elapsed, float fps, int frames)
        {
            if (frames <= 0) return 0;
            if (elapsed <= 0f) return 0;
            return Mathf.Clamp(Mathf.FloorToInt(elapsed * ClampFps(fps)), 0, frames - 1);
        }

        public static float Duration(int frames, float fps) => frames / ClampFps(fps);

        public static bool IsFinished(float elapsed, float fps, int frames) => elapsed >= Duration(frames, fps);

        /// <summary>Pixel rect of frame <paramref name="index"/> in a sheet of <paramref name="textureWidth"/> x <paramref name="textureHeight"/> (bottom-left origin, as Sprite.Create expects).</summary>
        public static Rect FrameRect(int index, int frames, float textureWidth, float textureHeight)
        {
            float w = textureWidth / Mathf.Max(1, frames);
            return new Rect(Mathf.Clamp(index, 0, Mathf.Max(0, frames - 1)) * w, 0f, w, textureHeight);
        }

        /// <summary>CR-64: width of the soft edge, in pixels of a 256 px cell, over which an effect's alpha falls to zero at the cell boundary (no effect ends in a flat cut).</summary>
        public const float EdgeFeatherPx = 24f;

        /// <summary>Plain function: the alpha factor (0..1) of pixel (<paramref name="x"/>, <paramref name="y"/>) in a square cell of <paramref name="size"/> px: smoothstep over the outer
        /// <paramref name="feather"/> px on all four sides (the distance to the NEAREST edge decides, so corners fade on both axes). 1 in the interior, 0 at the very edge.</summary>
        public static float EdgeFactor(float x, float y, float size, float feather) => EdgeFactor(x, y, size, size, feather);

        public static float EdgeFactor(float x, float y, float width, float height, float feather)
        {
            if (feather <= 0f) return 1f;
            float edge = Mathf.Min(Mathf.Min(x, width - 1f - x), Mathf.Min(y, height - 1f - y));
            float t = Mathf.Clamp01(edge / feather);
            return t * t * (3f - 2f * t); // smoothstep(0, feather, edge)
        }

        /// <summary>A copy of <paramref name="source"/> with every frame cell's alpha multiplied by <see cref="EdgeFactor"/>. Returns the source unchanged when it cannot be read
        /// (not marked readable) so playback still works with the plain frames.</summary>
        public static Texture2D FeatherTexture(Texture2D source, int frames, float feather = EdgeFeatherPx)
        {
            if (source == null || frames <= 0) return source;
            if (!source.isReadable) return source;      // CR-148: a sheet imported without Read/Write (the RewardFx ones) is used as it is: Sprite.Create needs no pixel read
            try
            {
                Color32[] px = source.GetPixels32();
                int w = source.width, h = source.height, cellW = w / frames;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float f = EdgeFactor(x % cellW, y, cellW, h, feather);
                        int i = y * w + x;
                        px[i].a = (byte)Mathf.RoundToInt(px[i].a * f);
                    }
                var copy = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = source.name + "_feathered" };
                copy.SetPixels32(px);
                copy.Apply(false, true);
                return copy;
            }
            catch (System.Exception) { return source; } // not readable (Unity throws ArgumentException or UnityException depending on version)
        }

        private static readonly Dictionary<string, Sprite[]> Cache = new Dictionary<string, Sprite[]>();

        /// <summary>The sliced frames of an effect's sheet, cached; null when the sheet does not exist (use the static PNG instead).</summary>
        public static Sprite[] Load(string effectBaseName, int frames = DefaultFrames)
        {
            if (string.IsNullOrEmpty(effectBaseName)) return null;
            string key = effectBaseName + "#" + frames;
            if (Cache.TryGetValue(key, out Sprite[] cached) && (cached == null || cached.Length == 0 || cached[0] != null)) return cached;
            Texture2D tex = Resources.Load<Texture2D>(SheetPath(effectBaseName, frames));
            // CR-64: the sheet is feathered ONCE (cached with its sliced frames), so no effect ends in a flat cut at its cell edge.
            Sprite[] result = tex == null ? null : Slice(FeatherTexture(tex, frames), frames, effectBaseName);
            Cache[key] = result;
            return result;
        }

        public static Sprite[] Slice(Texture2D texture, int frames, string name = "strip")
        {
            if (texture == null || frames <= 0) return null;
            var sprites = new Sprite[frames];
            for (int i = 0; i < frames; i++)
            {
                Rect r = FrameRect(i, frames, texture.width, texture.height);
                sprites[i] = Sprite.Create(texture, r, new Vector2(0.5f, 0.5f), 100f);
                sprites[i].name = $"{name}_f{i}";
            }
            return sprites;
        }

        /// <summary>The asset base name of a resolved VFX resource path ("UI/VFX/Fire_Explosion_Static" -> "Fire_Explosion").</summary>
        public static string BaseNameFromAssetPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return null;
            string name = assetPath.Substring(assetPath.LastIndexOf('/') + 1);
            return name.EndsWith(SpellVfxCatalog.StaticSuffix) ? name.Substring(0, name.Length - SpellVfxCatalog.StaticSuffix.Length) : name;
        }
    }
}
