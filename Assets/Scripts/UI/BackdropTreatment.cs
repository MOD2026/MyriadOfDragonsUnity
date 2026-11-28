using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>Put on any object (or ancestor) whose full-screen backdrop must keep its original look.</summary>
    public sealed class NoBackdropTreatment : MonoBehaviour { }

    /// <summary>Marks the runtime vignette overlay so it is never itself treated as a backdrop.</summary>
    public sealed class BackdropVignetteMarker : MonoBehaviour { }

    /// <summary>
    /// State of one treated backdrop Image: what it looked like before (so the treatment is idempotent and
    /// reversible) and which cached treated sprite it holds a reference on.
    /// </summary>
    public sealed class BackdropTreated : MonoBehaviour
    {
        public Sprite OriginalSprite;
        public Color OriginalColor;
        public Sprite TreatedSprite;
        public Color AppliedColor;
        public string CacheKey;
        public Image Vignette;

        public void Release()
        {
            if (CacheKey != null) BackdropTreatment.ReleaseTreated(CacheKey);
            CacheKey = null;
        }

        private void OnDestroy() => Release();
    }

    /// <summary>
    /// Central screen-backdrop treatment (owner item 8: backgrounds too busy / wrong contrast vs UI).
    /// Every full-screen backdrop Image gets: (a) a 0.52 brightness tint, (b) a swap to a cached 480x270,
    /// 25%-desaturated, bilinear-upsampled copy (the downsample is the blur), (c) a radial vignette child.
    /// Applied by <see cref="BackdropTreatmentRunner"/> (installed once from GameBootstrap) or directly via
    /// <see cref="Apply"/>. All logic lives here in plain static methods so EditMode can test it.
    /// </summary>
    public static class BackdropTreatment
    {
        /// <summary>Master switch. false = nothing is treated and everything already treated is reverted.</summary>
        public static bool Enabled = true;

        public const float Brightness = 0.52f;
        public const float DesaturateAmount = 0.25f;
        public const float VignetteEdgeAlpha = 0.3f;
        public const float MinCoverage = 0.9f;
        public const int DownWidth = 480;
        public const int DownHeight = 270;

        /// <summary>
        /// Case-insensitive substrings matched against the backdrop's own name and every ancestor name up to
        /// the canvas root. EASY TO EDIT: add a pattern here to exempt a screen.
        /// </summary>
        public static readonly string[] ExemptNamePatterns =
        {
            // Battle arena / battle plate
            "ArenaBackdrop", "BattlePresentationRoot", "BattleArena", "BattlePlate", "BattleStage",
            // CR-576: the Victory / Defeat result art is a mood scene, not a UI backdrop: its overlay hangs off the battle canvas (NOT under BattlePresentationRoot), so it was being dimmed to 0.52, blurred and vignetted
            "ResultOverlay",
            // CR-576: the Empire canvas: its painted scene is the Home itself when the 3D world is off (the 2D fallback); it is not a screen behind UI
            "EmpireCanvas",
            // Empire 3D home
            "EmpireHome", "Empire3D", "EmpireCity", "EmpireScene", "EmpireView",
            // Story scenes
            "StoryBackdrop", "StoryScene", "StoryOverlay", "StoryPresenter",
            // Splash / title / landing / cinematics
            "Splash", "TitleScreen", "Landing", "Cinematic", "Cutscene", "VideoSurface", "VideoPlayer",
            // Our own overlay
            "BackdropVignette",
        };

        /// <summary>Name tokens that mark a full-screen Image as a backdrop (ordinal, case-insensitive; "Bg" token rules below).</summary>
        private static readonly string[] BackdropNameParts = { "Backdrop", "Background" };

        private sealed class CacheEntry { public Sprite Sprite; public Texture2D Texture; public int Refs; }
        private static readonly Dictionary<string, CacheEntry> Cache = new Dictionary<string, CacheEntry>();
        private static Sprite _vignetteSprite;
        private static readonly List<Image> ScanBuffer = new List<Image>(256);

        public static int CachedSpriteCount => Cache.Count;

        public static void EnsureInstalled() => BackdropTreatmentRunner.EnsureInstalled();

        // ---------------------------------------------------------------- detection

        public static bool IsExempt(Transform t)
        {
            if (t == null) return true;
            if (t.GetComponentInParent<NoBackdropTreatment>(true) != null) return true;
            for (Transform c = t; c != null; c = c.parent)
            {
                string n = c.name;
                for (int i = 0; i < ExemptNamePatterns.Length; i++)
                    if (n.IndexOf(ExemptNamePatterns[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        private static bool NameLooksLikeBackdrop(string n)
        {
            for (int i = 0; i < BackdropNameParts.Length; i++)
                if (n.IndexOf(BackdropNameParts[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            // "Bg" as a token ("Bg", "BG", "_bg", "ScreenBg"); avoids "Debug", "Bgm".
            for (int i = 0; i + 1 < n.Length; i++)
            {
                char a = n[i], b = n[i + 1];
                bool upper = (a == 'B' && (b == 'g' || b == 'G')) || (a == 'b' && b == 'g');
                if (!upper) continue;
                bool startOk = i == 0 || !char.IsLetter(n[i - 1]) || (a == 'B' && char.IsLower(n[i - 1]));
                bool endOk = i + 2 >= n.Length || !char.IsLower(n[i + 2]);
                if (startOk && endOk) return true;
            }
            return false;
        }

        private static bool SpriteIsScreenSized(Sprite s)
        {
            Rect r = s.rect;
            int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
            return (w == 1920 && h == 1080) || (w == 1672 && h == 941);
        }

        /// <summary>Fraction of the root canvas rect covered by this RectTransform (0..1).</summary>
        public static float CanvasCoverage(RectTransform rt, RectTransform canvasRect)
        {
            if (rt == null || canvasRect == null) return 0f;
            Rect cr = canvasRect.rect;
            if (cr.width < 1f || cr.height < 1f)
            {
                // Canvas rect not resolved (EditMode / not yet laid out): compare against the 1920x1080 reference.
                Rect rr = rt.rect;
                return Mathf.Clamp01(Mathf.Min(rr.width / 1920f, 1f) * Mathf.Min(rr.height / 1080f, 1f));
            }
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = canvasRect.InverseTransformPoint(corners[i]);
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
            }
            float ix = Mathf.Max(0f, Mathf.Min(maxX, cr.xMax) - Mathf.Max(minX, cr.xMin));
            float iy = Mathf.Max(0f, Mathf.Min(maxY, cr.yMax) - Mathf.Max(minY, cr.yMin));
            return (ix * iy) / (cr.width * cr.height);
        }

        public static bool IsBackdropCandidate(Image img)
        {
            if (img == null || img.sprite == null || img.sprite.texture == null) return false;
            if (img.GetComponent<BackdropVignetteMarker>() != null) return false;
            Canvas canvas = img.canvas;
            if (canvas == null) return false;
            Canvas root = canvas.rootCanvas;
            bool byName = NameLooksLikeBackdrop(img.name);
            // A treated backdrop's sprite is the 480x270 copy: judge it by its remembered original.
            var m = img.GetComponent<BackdropTreated>();
            Sprite basis = m != null && m.OriginalSprite != null && img.sprite == m.TreatedSprite ? m.OriginalSprite : img.sprite;
            bool bySize = !byName && SpriteIsScreenSized(basis) && img.transform.GetSiblingIndex() == 0;
            if (!byName && !bySize && m == null) return false; // an already-treated backdrop stays a candidate
            if (IsExempt(img.transform)) return false;
            return CanvasCoverage(img.rectTransform, root.transform as RectTransform) >= MinCoverage;
        }

        // ---------------------------------------------------------------- apply / revert

        /// <summary>Treats one backdrop. Returns true if anything changed. Idempotent.</summary>
        public static bool Apply(Image img)
        {
            if (!Enabled || !IsBackdropCandidate(img)) return false;

            var m = img.GetComponent<BackdropTreated>();
            bool changed = false;
            if (m == null)
            {
                m = img.gameObject.AddComponent<BackdropTreated>();
                m.OriginalSprite = img.sprite;
                m.OriginalColor = img.color;
                changed = true;
            }
            else
            {
                if (img.sprite != m.TreatedSprite) { m.OriginalSprite = img.sprite; changed = true; }
                if (img.color != m.AppliedColor) { m.OriginalColor = img.color; changed = true; }
                if (!changed) { EnsureVignette(img, m); return false; }
            }

            Sprite src = m.OriginalSprite;
            string oldKey = m.CacheKey;
            Sprite treated = AcquireTreated(src, out string key);
            m.CacheKey = key;
            if (oldKey != null) ReleaseTreated(oldKey);
            m.TreatedSprite = treated != null ? treated : src;
            img.sprite = m.TreatedSprite;

            Color o = m.OriginalColor;
            m.AppliedColor = new Color(o.r * Brightness, o.g * Brightness, o.b * Brightness, o.a);
            img.color = m.AppliedColor;
            EnsureVignette(img, m);
            return true;
        }

        public static void Revert(Image img)
        {
            if (img == null) return;
            var m = img.GetComponent<BackdropTreated>();
            if (m == null) return;
            if (img.sprite == m.TreatedSprite) img.sprite = m.OriginalSprite;
            if (img.color == m.AppliedColor) img.color = m.OriginalColor;
            if (m.Vignette != null) DestroyObj(m.Vignette.gameObject);
            m.Release();
            DestroyObj(m);
        }

        private static void EnsureVignette(Image backdrop, BackdropTreated m)
        {
            if (m.Vignette != null) return;
            // Child, not sibling: a child of the backdrop draws directly above it without shifting any sibling
            // index other presenters may rely on (GetChild(n), first-sibling checks).
            var go = new GameObject("BackdropVignette", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                typeof(BackdropVignetteMarker), typeof(LayoutElement));
            go.transform.SetParent(backdrop.transform, false);
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var v = go.GetComponent<Image>();
            v.sprite = VignetteSprite();
            v.type = Image.Type.Simple;
            v.raycastTarget = false;
            m.Vignette = v;
        }

        public static Sprite VignetteSprite()
        {
            if (_vignetteSprite != null) return _vignetteSprite;
            const int w = 256, h = 144;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false)
            {
                name = "BackdropVignette", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = Mathf.Abs((x + 0.5f) / w * 2f - 1f), ny = Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                float d = Mathf.Pow(Mathf.Pow(nx, 2.5f) + Mathf.Pow(ny, 2.5f), 1f / 2.5f);
                float a = VignetteEdgeAlpha * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1f, Mathf.Min(d, 1f)));
                px[y * w + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            _vignetteSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            _vignetteSprite.name = "BackdropVignette";
            _vignetteSprite.hideFlags = HideFlags.DontSave;
            return _vignetteSprite;
        }

        // ---------------------------------------------------------------- scan

        public static int ScanCanvas(Canvas canvas)
        {
            if (!Enabled || canvas == null) return 0;
            ScanBuffer.Clear();
            canvas.GetComponentsInChildren(false, ScanBuffer);
            int n = 0;
            for (int i = 0; i < ScanBuffer.Count; i++)
                if (Apply(ScanBuffer[i])) n++;
            ScanBuffer.Clear();
            return n;
        }

        public static int ScanAll()
        {
            if (!Enabled) return 0;
            int n = 0;
            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
                if (canvases[i] != null && canvases[i].isRootCanvas) n += ScanCanvas(canvases[i]);
            return n;
        }

        public static void RevertAll()
        {
            BackdropTreated[] all = UnityEngine.Object.FindObjectsByType<BackdropTreated>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null) Revert(all[i].GetComponent<Image>());
        }

        // ---------------------------------------------------------------- treated-sprite cache

        private static Sprite AcquireTreated(Sprite src, out string key)
        {
            key = src.name + "#" + src.GetHashCode();
            if (Cache.TryGetValue(key, out CacheEntry e) && e.Sprite != null) { e.Refs++; return e.Sprite; }
            Texture2D tex = GenerateDownsampled(src);
            if (tex == null) { key = null; return null; }
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            sp.name = src.name + "_BackdropTreated";
            sp.hideFlags = HideFlags.DontSave;
            Cache[key] = new CacheEntry { Sprite = sp, Texture = tex, Refs = 1 };
            return sp;
        }

        public static void ReleaseTreated(string key)
        {
            if (key == null || !Cache.TryGetValue(key, out CacheEntry e)) return;
            if (--e.Refs > 0) return;
            Cache.Remove(key);
            DestroyObj(e.Sprite);
            DestroyObj(e.Texture);
        }

        private static void DestroyObj(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o);
        }

        // ---------------------------------------------------------------- image generation

        private static Texture2D GenerateDownsampled(Sprite src)
        {
            Texture tex = src.texture;
            if (tex == null) return null;
            Rect r = src.textureRect;
            Color32[] px = null;

            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                RenderTexture big = null, small = null, prev = RenderTexture.active;
                try
                {
                    big = RenderTexture.GetTemporary(DownWidth * 2, DownHeight * 2, 0, RenderTextureFormat.ARGB32);
                    small = RenderTexture.GetTemporary(DownWidth, DownHeight, 0, RenderTextureFormat.ARGB32);
                    big.filterMode = FilterMode.Bilinear; small.filterMode = FilterMode.Bilinear;
                    Graphics.Blit(tex, big, new Vector2(r.width / tex.width, r.height / tex.height),
                        new Vector2(r.x / tex.width, r.y / tex.height));
                    Graphics.Blit(big, small);
                    RenderTexture.active = small;
                    var t = new Texture2D(DownWidth, DownHeight, TextureFormat.RGBA32, false, false);
                    t.ReadPixels(new Rect(0, 0, DownWidth, DownHeight), 0, 0, false);
                    px = t.GetPixels32();
                    UnityEngine.Object.DestroyImmediate(t);
                }
                catch (Exception) { px = null; }
                finally
                {
                    RenderTexture.active = prev;
                    if (big != null) RenderTexture.ReleaseTemporary(big);
                    if (small != null) RenderTexture.ReleaseTemporary(small);
                }
            }

            if (px == null)
            {
                var t2 = src.texture as Texture2D;
                if (t2 == null || !t2.isReadable) return null;
                px = BoxDownsample(t2.GetPixels32(), t2.width, (int)r.x, (int)r.y, (int)r.width, (int)r.height);
            }

            // 25% desaturation toward Rec.709 luma.
            for (int i = 0; i < px.Length; i++)
            {
                Color32 c = px[i];
                float l = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                px[i] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(c.r, l, DesaturateAmount)), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(c.g, l, DesaturateAmount)), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(c.b, l, DesaturateAmount)), 0, 255), c.a);
            }

            var outTex = new Texture2D(DownWidth, DownHeight, TextureFormat.RGBA32, false, false)
            {
                name = src.name + "_BackdropTreated", filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
            };
            outTex.SetPixels32(px);
            outTex.Apply(false, false); // keep readable: measurement helpers and tests read it back
            return outTex;
        }

        private static Color32[] BoxDownsample(Color32[] src, int srcStride, int rx, int ry, int rw, int rh)
        {
            var dst = new Color32[DownWidth * DownHeight];
            for (int y = 0; y < DownHeight; y++)
            {
                int y0 = ry + (int)((long)y * rh / DownHeight);
                int y1 = Math.Max(y0 + 1, ry + (int)((long)(y + 1) * rh / DownHeight));
                for (int x = 0; x < DownWidth; x++)
                {
                    int x0 = rx + (int)((long)x * rw / DownWidth);
                    int x1 = Math.Max(x0 + 1, rx + (int)((long)(x + 1) * rw / DownWidth));
                    int sr = 0, sg = 0, sb = 0, sa = 0, n = 0;
                    for (int yy = y0; yy < y1; yy++)
                    for (int xx = x0; xx < x1; xx++)
                    {
                        Color32 c = src[yy * srcStride + xx];
                        sr += c.r; sg += c.g; sb += c.b; sa += c.a; n++;
                    }
                    dst[y * DownWidth + x] = new Color32((byte)(sr / n), (byte)(sg / n), (byte)(sb / n), (byte)(sa / n));
                }
            }
            return dst;
        }

        // ---------------------------------------------------------------- measurement helpers (tests / QA)

        /// <summary>Mean Rec.709 luminance 0..1 of a readable sprite's pixels (whole texture rect).</summary>
        public static float MeanLuminance(Sprite s)
        {
            Color32[] px = ReadPixels(s);
            double sum = 0;
            for (int i = 0; i < px.Length; i++)
                sum += (0.2126 * px[i].r + 0.7152 * px[i].g + 0.0722 * px[i].b) / 255.0;
            return px.Length == 0 ? 0f : (float)(sum / px.Length);
        }

        /// <summary>Mean HSV saturation 0..1 of a readable sprite's pixels (near-black pixels skipped).</summary>
        public static float MeanSaturation(Sprite s)
        {
            Color32[] px = ReadPixels(s);
            double sum = 0; int n = 0;
            for (int i = 0; i < px.Length; i++)
            {
                int mx = Math.Max(px[i].r, Math.Max(px[i].g, px[i].b));
                if (mx < 8) continue;
                int mn = Math.Min(px[i].r, Math.Min(px[i].g, px[i].b));
                sum += (mx - mn) / (double)mx; n++;
            }
            return n == 0 ? 0f : (float)(sum / n);
        }

        private static Color32[] ReadPixels(Sprite s)
        {
            var t = s != null ? s.texture as Texture2D : null;
            if (t == null || !t.isReadable) return new Color32[0];
            return t.GetPixels32();
        }
    }

    /// <summary>
    /// Lightweight driver: polls the live canvases a few times a second so any newly built or newly opened
    /// screen's backdrop is treated without that presenter knowing. Installed once, DontDestroyOnLoad.
    /// </summary>
    public sealed class BackdropTreatmentRunner : MonoBehaviour
    {
        private const float ScanIntervalSeconds = 0.35f;
        private static BackdropTreatmentRunner _instance;
        private float _next;
        private bool _wasEnabled = true;

        public static void EnsureInstalled()
        {
            if (!Application.isPlaying || _instance != null) return;
            var go = new GameObject("BackdropTreatmentRunner");
            go.hideFlags = HideFlags.DontSave;
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<BackdropTreatmentRunner>();
        }

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + ScanIntervalSeconds;
            if (!BackdropTreatment.Enabled)
            {
                if (_wasEnabled) BackdropTreatment.RevertAll();
                _wasEnabled = false;
                return;
            }
            _wasEnabled = true;
            BackdropTreatment.ScanAll();
        }
    }
}
