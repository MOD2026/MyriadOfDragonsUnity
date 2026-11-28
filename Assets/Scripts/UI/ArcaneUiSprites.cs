using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Small procedural sprites for the Arcane, frameless Battle treatments: a feathered rounded surface, a soft rune ring and a
    /// tail. Generated once, cached, white-on-transparent so callers tint them with Image.color. Nothing here is art that can
    /// go missing or be mistaken for a placeholder, and none of them has a hard rectangular edge.
    /// </summary>
    public static class ArcaneUiSprites
    {
        private static Sprite _softSurface;
        private static Sprite _runeRing;
        private static Sprite _tail;
        private static Sprite _runeWell;
        private static Sprite _diamond;
        private static Sprite _cardBack;

        /// <summary>A neutral Arcane card back: a rounded dark-teal card with a thin gold edge and one centred diamond. It carries NO card art,
        /// name or stat - it is what an enemy unit looks like on the board (identity hidden).</summary>
        public static Sprite CardBack()
        {
            if (_cardBack != null) return _cardBack;
            const int w = 64, h = 92;
            var tex = NewTexture(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float d = RoundedRectDistance(x + 0.5f - w * 0.5f, y + 0.5f - h * 0.5f, h * 0.5f, 9f); // distance to a rounded box, tall
                float dx = Mathf.Abs(x + 0.5f - w * 0.5f) - (w * 0.5f - 9f), dy = Mathf.Abs(y + 0.5f - h * 0.5f) - (h * 0.5f - 9f);
                float outside = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f));
                float sd = outside + Mathf.Min(Mathf.Max(dx, dy), 0f) - 9f;
                float body = Mathf.Clamp01(0.5f - sd);
                float edge = Mathf.Clamp01(1f - Mathf.Abs(sd + 2.5f) / 1.6f);
                float cx = Mathf.Abs(x + 0.5f - w * 0.5f), cy = Mathf.Abs(y + 0.5f - h * 0.5f);
                float diamond = Mathf.Clamp01(1f - (cx + cy * 0.72f) / 15f);
                float diamondEdge = Mathf.Clamp01(1f - Mathf.Abs((cx + cy * 0.72f) - 13f) / 1.4f) * (cx + cy * 0.72f < 16f ? 1f : 0f);
                float gold = Mathf.Clamp01(edge + diamondEdge * 0.9f);
                Color body0 = new Color(0.05f, 0.13f, 0.16f);
                Color goldC = new Color(0.86f, 0.72f, 0.42f);
                Color c = Color.Lerp(body0 * (0.85f + 0.3f * diamond), goldC, gold);
                px[y * w + x] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), (byte)Mathf.RoundToInt(Mathf.Max(body, gold * body) * 255f));
                _ = d;
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            _cardBack = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            _cardBack.name = "ArcaneCardBack";
            return _cardBack;
        }
        private static Sprite _disc;

        /// <summary>Soft filled disc (feathered edge) - the fallback beat proxy and the lane pips: a round mark, never a flat rectangle.</summary>
        public static Sprite Disc()
        {
            if (_disc != null) return _disc;
            const int size = 64;
            var tex = NewTexture(size);
            var px = new Color32[size * size];
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c)) / c;
                float a = Mathf.Clamp01((1f - r) / 0.12f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            _disc = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _disc.name = "ArcaneDisc";
            return _disc;
        }

        /// <summary>Soft diamond (a square turned 45 degrees) - result icon and queue markers.</summary>
        public static Sprite Diamond()
        {
            if (_diamond != null) return _diamond;
            const int size = 64;
            var tex = NewTexture(size);
            var px = new Color32[size * size];
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = (Mathf.Abs(x + 0.5f - c) + Mathf.Abs(y + 0.5f - c)) / c; // 0 centre .. 1 tip
                float a = Mathf.Clamp01((1f - d) / 0.12f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            _diamond = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _diamond.name = "ArcaneDiamond";
            return _diamond;
        }

        /// <summary>Sliced rounded surface with a feathered edge - reads as soft glass/parchment, not a bordered box.</summary>
        public static Sprite SoftSurface()
        {
            if (_softSurface != null) return _softSurface;
            const int size = 64;
            const float radius = 22f, feather = 6f;
            var tex = NewTexture(size);
            var px = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = RoundedRectDistance(x + 0.5f - half, y + 0.5f - half, half - feather, radius);
                float a = Mathf.Clamp01(0.5f - d / feather);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            float border = radius + feather;
            _softSurface = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            _softSurface.name = "ArcaneSoftSurface";
            return _softSurface;
        }

        /// <summary>Sliced rune ring: a thin bright core with a soft outward glow. Used around the highlighted target instead of a
        /// hard rectangle.</summary>
        public static Sprite RuneRing()
        {
            if (_runeRing != null) return _runeRing;
            const int size = 96;
            const float radius = 24f, core = 2.2f, glow = 14f;
            var tex = NewTexture(size);
            var px = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = RoundedRectDistance(x + 0.5f - half, y + 0.5f - half, half - glow - 1f, radius);
                float ring = Mathf.Clamp01(1f - Mathf.Abs(d) / core);
                float outer = d > 0f ? Mathf.Exp(-d / (glow * 0.35f)) * 0.45f : 0f;
                float inner = d <= 0f ? Mathf.Exp(d / (glow * 0.5f)) * 0.14f : 0f;
                float a = Mathf.Clamp01(Mathf.Max(ring, outer + inner));
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            float border = radius + glow;
            _runeRing = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            _runeRing.name = "ArcaneRuneRing";
            return _runeRing;
        }

        /// <summary>Upward-pointing soft tail (a tapered wedge). Rotate it to aim at a target.</summary>
        public static Sprite Tail()
        {
            if (_tail != null) return _tail;
            const int w = 48, h = 40;
            var tex = NewTexture(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float t = y / (float)(h - 1);                 // 0 at the base, 1 at the tip
                float halfWidth = (1f - t) * (w * 0.5f - 2f); // wedge narrows to the tip
                float dx = Mathf.Abs(x + 0.5f - w * 0.5f);
                float a = Mathf.Clamp01((halfWidth - dx) / 2.5f);
                px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            _tail = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 100f);
            _tail.name = "ArcaneTail";
            return _tail;
        }

        /// <summary>Soft round rune well: a faint ring with a dim inner glow and no edge. Marks an empty formation slot.</summary>
        public static Sprite RuneWell()
        {
            if (_runeWell != null) return _runeWell;
            const int size = 128;
            var tex = NewTexture(size);
            var px = new Color32[size * size];
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c)) / c; // 0 centre .. 1 edge
                float ring = Mathf.Exp(-Mathf.Pow((r - 0.74f) / 0.045f, 2f));                       // thin ring
                float inner = r < 0.74f ? Mathf.Lerp(0.16f, 0.02f, r / 0.74f) : 0f;               // dim well glow
                float tick = 0f;                                                                    // four small rune ticks
                float ang = Mathf.Atan2(y + 0.5f - c, x + 0.5f - c);
                for (int k = 0; k < 4; k++)
                {
                    float da = Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, k * 90f));
                    tick = Mathf.Max(tick, (da < 4f && r > 0.86f && r < 0.96f) ? 0.9f : 0f);
                }
                float edgeFade = Mathf.Clamp01((1f - r) / 0.06f);
                float a = Mathf.Clamp01(Mathf.Max(ring * 0.9f, Mathf.Max(inner, tick)) * edgeFade);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            _runeWell = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _runeWell.name = "ArcaneRuneWell";
            return _runeWell;
        }

        private static Texture2D NewTexture(int size) => NewTexture(size, size);

        private static Texture2D NewTexture(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave,
        };

        /// <summary>Signed distance from (px,py) (centre-origin) to a rounded square of half-extent `half` and corner `radius`.</summary>
        private static float RoundedRectDistance(float px, float py, float half, float radius)
        {
            float qx = Mathf.Abs(px) - (half - radius);
            float qy = Mathf.Abs(py) - (half - radius);
            float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outside + inside - radius;
        }
    }
}
