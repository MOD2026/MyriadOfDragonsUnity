using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-638: "style B" (dark navy + gold, the look of Events / Shop / Guild Hall / Spells) for the screens whose kit art has the royal blue baked in (Tavern, Battle Pass, Command Circuit).
    /// A flat multiply tint cannot do it (it would brown the gold borders too), so the BLUE pixels of the existing kit piece are recoloured: a pixel whose hue is blue / cyan (about 180 to 260 degrees) and that is clearly saturated keeps its hue but loses
    /// 38 percent of its saturation and 58 percent of its brightness (royal blue becomes dark navy); gold, ivory, black and transparency are untouched, so the borders, ornaments and text plates stay. No layout, size or handler changes: only the Image sprites
    /// (and a Button's pressed / highlighted / disabled sprites) are swapped for the recoloured copy, which keeps the original's rect, pivot, pixels-per-unit and 9-slice borders. Play Mode only (it reads textures back through a render texture).
    /// </summary>
    public static class StyleBSkin
    {
        public const float HueLo = 0.50f, HueHi = 0.72f, SatMin = 0.30f, SatKeep = 0.62f, ValKeep = 0.42f;
        private static readonly Dictionary<Sprite, Sprite> Cache = new Dictionary<Sprite, Sprite>();
        private static readonly Dictionary<string, HashSet<Sprite>> Kits = new Dictionary<string, HashSet<Sprite>>();

        /// <summary>The recolour of one pixel (pure function, used by the tests and by <see cref="Recolor"/>).</summary>
        public static Color32 Pixel(Color32 c)
        {
            if (c.a == 0) return c;
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (h < HueLo || h > HueHi || s < SatMin || v < 0.12f) return c;
            Color o = Color.HSVToRGB(h, s * SatKeep, v * ValKeep);
            return new Color32((byte)Mathf.RoundToInt(o.r * 255f), (byte)Mathf.RoundToInt(o.g * 255f), (byte)Mathf.RoundToInt(o.b * 255f), c.a);
        }

        /// <summary>A recoloured copy of <paramref name="src"/> (cached); the source itself when it cannot be read.</summary>
        public static Sprite Recolor(Sprite src)
        {
            if (src == null || src.texture == null) return src;
            if (Cache.TryGetValue(src, out Sprite done) && done != null) return done;
            Texture2D copy = null;
            try
            {
                Rect r = src.rect; int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
                RenderTexture rt = RenderTexture.GetTemporary(src.texture.width, src.texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(src.texture, rt);
                RenderTexture prev = RenderTexture.active; RenderTexture.active = rt;
                copy = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = src.texture.filterMode, hideFlags = HideFlags.HideAndDontSave };
                copy.ReadPixels(new Rect(r.x, r.y, w, h), 0, 0);
                RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                Color32[] px = copy.GetPixels32();
                for (int i = 0; i < px.Length; i++) px[i] = Pixel(px[i]);
                copy.SetPixels32(px); copy.Apply(false, false);
            }
            catch (System.Exception e) { Debug.Log("[STYLEB] cannot recolour " + src.name + ": " + e.Message); if (copy != null) Object.Destroy(copy); return src; }
            Vector2 pivot = new Vector2(src.pivot.x / src.rect.width, src.pivot.y / src.rect.height);
            Sprite sp = Sprite.Create(copy, new Rect(0f, 0f, copy.width, copy.height), pivot, src.pixelsPerUnit, 0u, SpriteMeshType.FullRect, src.border);
            sp.name = src.name + "_B"; Cache[src] = sp;
            return sp;
        }

        private static HashSet<Sprite> SpritesOf(string folder)
        {
            if (!Kits.TryGetValue(folder, out HashSet<Sprite> set)) { set = new HashSet<Sprite>(Resources.LoadAll<Sprite>("UI/" + folder)); Kits[folder] = set; }
            return set;
        }

        /// <summary>Recolours every Image (and Button state sprite) under <paramref name="root"/> whose sprite comes from one of the kit folders (under Resources/UI). Returns how many Images changed; logs "[STYLEB] screen images=n".</summary>
        public static int Apply(Transform root, string screen, params string[] kitFolders)
        {
            if (root == null || !Application.isPlaying || kitFolders == null) return 0;
            var kit = new HashSet<Sprite>();
            foreach (string f in kitFolders) kit.UnionWith(SpritesOf(f));
            int n = 0;
            foreach (Image im in root.GetComponentsInChildren<Image>(true))
            {
                if (im == null) continue;
                if (im.sprite != null && kit.Contains(im.sprite)) { im.sprite = Recolor(im.sprite); n++; }
                Button b = im.GetComponent<Button>();
                if (b != null && b.transition == Selectable.Transition.SpriteSwap)
                {
                    SpriteState st = b.spriteState; bool changed = false;
                    if (st.highlightedSprite != null && kit.Contains(st.highlightedSprite)) { st.highlightedSprite = Recolor(st.highlightedSprite); changed = true; }
                    if (st.pressedSprite != null && kit.Contains(st.pressedSprite)) { st.pressedSprite = Recolor(st.pressedSprite); changed = true; }
                    if (st.selectedSprite != null && kit.Contains(st.selectedSprite)) { st.selectedSprite = Recolor(st.selectedSprite); changed = true; }
                    if (st.disabledSprite != null && kit.Contains(st.disabledSprite)) { st.disabledSprite = Recolor(st.disabledSprite); changed = true; }
                    if (changed) b.spriteState = st;
                }
            }
            Debug.Log("[STYLEB] " + screen + " images=" + n);
            return n;
        }
    }
}
