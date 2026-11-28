using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-55: the combat presentation toolkit. Procedural sprites (soft glow, shockwave ring, spark streak, four-point star) and the small coroutines that drive them:
    /// impact bursts, number pops, spell sprite pops, lane-boost glows and the reinforcement banner. PRESENTATION ONLY: nothing here reads or writes battle state; every
    /// caller decides whether Reduced Motion applies (the animated routines are never started under it).
    /// Benchmark notes (shipped card battlers: Marvel Snap, Hearthstone, Legends of Runeterra, Clash Royale): damage numbers pop with an overshoot, ride an eased arc and fade
    /// late; an impact is layered (a hot core flash, an expanding shockwave ring, short-lived sparks), never one sprite fading; a boost is a soft pulse that settles, not a flash.
    /// </summary>
    public static class CombatFx
    {
        // ---------- procedural sprites (generated once, 8-bit RGBA, bilinear) ----------
        private static Sprite _glow, _ring, _spark, _star;

        public static Sprite Glow() => _glow != null ? _glow : _glow = Make("CombatFxGlow", 128, 128, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            return Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f);
        });

        public static Sprite Ring() => _ring != null ? _ring : _ring = Make("CombatFxRing", 256, 256, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float inner = Mathf.SmoothStep(0.78f, 0.90f, r), outer = 1f - Mathf.SmoothStep(0.90f, 1f, r);
            return inner * outer;
        });

        public static Sprite Spark() => _spark != null ? _spark : _spark = Make("CombatFxSpark", 128, 32, (x, y) =>
        {
            // elongated, brightest at the head (x = +1), tapering to the tail
            float along = Mathf.Clamp01(1f - Mathf.Abs(x * 0.9f - 0.1f));
            float across = Mathf.Clamp01(1f - Mathf.Abs(y) * (1.6f + (1f - x) * 1.2f));
            return along * across * Mathf.Clamp01(0.35f + (x + 1f) * 0.5f);
        });

        public static Sprite Star() => _star != null ? _star : _star = Make("CombatFxStar", 128, 128, (x, y) =>
        {
            float f = 1f - (Mathf.Sqrt(Mathf.Abs(x)) + Mathf.Sqrt(Mathf.Abs(y)));
            return Mathf.Clamp01(f * 2.2f);
        });

        private static Sprite Make(string name, int w, int h, System.Func<float, float, float> alphaAt)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = name };
            var px = new Color32[w * h];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    float x = (i + 0.5f) / w * 2f - 1f, y = (j + 0.5f) / h * 2f - 1f;
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alphaAt(x, y)) * 255f);
                    px[j * w + i] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = name;
            return sprite;
        }

        // ---------- easing ----------
        public static float EaseOutCubic(float t) { t = Mathf.Clamp01(t); float u = 1f - t; return 1f - u * u * u; }
        public static float EaseOutBack(float t, float overshoot = 1.70158f) { t = Mathf.Clamp01(t) - 1f; return 1f + t * t * ((overshoot + 1f) * t + overshoot); }

        private static Image NewImage(Transform parent, string name, Sprite sprite, Color color, Vector2 size, Vector2 anchored)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = anchored;
            Image img = go.GetComponent<Image>();
            img.sprite = sprite; img.color = color; img.raycastTarget = false; img.preserveAspect = false;
            return img;
        }

        // ---------- impact burst: hot core + shockwave ring + sparks ----------
        /// <summary>Builds a burst root under <paramref name="parent"/> at <paramref name="anchored"/>. Returns the root; <paramref name="routine"/> animates and destroys it.
        /// The caller registers the root for cleanup and starts the routine on its own MonoBehaviour.</summary>
        public static GameObject CreateBurst(Transform parent, Vector2 anchored, Color color, float size, int sparks, out IEnumerator routine, float duration = 0.55f, int seed = 0)
        {
            var root = new GameObject("FxBurst", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rt = (RectTransform)root.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            rt.anchoredPosition = anchored;
            root.transform.SetAsLastSibling();

            Color hot = Color.Lerp(color, Color.white, 0.65f);
            Image core = NewImage(root.transform, "Core", Glow(), hot, new Vector2(size * 0.9f, size * 0.9f), Vector2.zero);
            Image halo = NewImage(root.transform, "Halo", Glow(), new Color(color.r, color.g, color.b, 0.7f), new Vector2(size * 1.6f, size * 1.6f), Vector2.zero);
            Image ring = NewImage(root.transform, "Ring", Ring(), new Color(color.r, color.g, color.b, 0.95f), new Vector2(size * 0.3f, size * 0.3f), Vector2.zero);
            Image star = NewImage(root.transform, "Star", Star(), hot, new Vector2(size * 0.7f, size * 0.7f), Vector2.zero);

            var rng = new System.Random(seed != 0 ? seed : Random.Range(1, int.MaxValue));
            var sparkImgs = new Image[sparks];
            var headings = new float[sparks];
            var speeds = new float[sparks];
            for (int i = 0; i < sparks; i++)
            {
                headings[i] = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                speeds[i] = size * (0.9f + (float)rng.NextDouble() * 1.1f);
                float len = size * (0.30f + (float)rng.NextDouble() * 0.22f);
                sparkImgs[i] = NewImage(root.transform, "Spark", Spark(), Color.Lerp(color, Color.white, 0.4f), new Vector2(len, len * 0.22f), Vector2.zero);
                sparkImgs[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, headings[i] * Mathf.Rad2Deg);
            }
            routine = RunBurst(root, core, halo, ring, star, sparkImgs, headings, speeds, size, duration);
            return root;
        }

        private static IEnumerator RunBurst(GameObject root, Image core, Image halo, Image ring, Image star, Image[] sparks, float[] headings, float[] speeds, float size, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration && root != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float fast = EaseOutCubic(t);
                float fadeLate = 1f - Mathf.SmoothStep(0.35f, 1f, t);
                float coreFade = 1f - Mathf.SmoothStep(0f, 0.45f, t);
                if (core != null) { float s = size * Mathf.Lerp(0.5f, 1.15f, fast); core.rectTransform.sizeDelta = new Vector2(s, s); core.canvasRenderer.SetAlpha(coreFade); }
                if (halo != null) { halo.canvasRenderer.SetAlpha(fadeLate * 0.8f); }
                if (star != null) { float s = size * Mathf.Lerp(0.3f, 1.0f, EaseOutBack(Mathf.Clamp01(t * 2.2f))); star.rectTransform.sizeDelta = new Vector2(s, s); star.rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * 40f); star.canvasRenderer.SetAlpha(1f - Mathf.SmoothStep(0f, 0.55f, t)); }
                if (ring != null) { float s = size * Mathf.Lerp(0.3f, 2.1f, fast); ring.rectTransform.sizeDelta = new Vector2(s, s); ring.canvasRenderer.SetAlpha(1f - Mathf.SmoothStep(0.15f, 0.85f, t)); }
                for (int i = 0; i < sparks.Length; i++)
                {
                    if (sparks[i] == null) continue;
                    float dist = speeds[i] * fast * 0.9f;
                    float gravity = size * 0.35f * t * t;
                    sparks[i].rectTransform.anchoredPosition = new Vector2(Mathf.Cos(headings[i]) * dist, Mathf.Sin(headings[i]) * dist - gravity);
                    sparks[i].canvasRenderer.SetAlpha(1f - Mathf.SmoothStep(0.25f, 1f, t));
                }
                yield return null;
            }
            if (root != null && !BattleVfxPool.ReleaseOrDestroy(root)) Object.Destroy(root);
        }

        // ---------- number pop: overshoot, eased arc, late fade ----------
        /// <summary>Pops a combat number: scale 0.35 -> overshoot 1.35 -> 1.0, rides an eased arc upward with a slight sideways drift, holds, then fades over its last third.</summary>
        public static IEnumerator NumberPop(GameObject go, Text label, float duration, float rise = 56f, float drift = 0f)
        {
            var rect = (RectTransform)go.transform;
            Color start = label.color;
            Vector2 basePos = rect.anchoredPosition;
            float elapsed = 0f;
            bool motion2 = BattleMotion.Enabled && !MotionPolicy.ReduceMotion; BattleMotionData md = BattleMotion.Data;      // CR-446/448: the spec's pop (0.5 to 1.35 to 1.0), rise and late fade from Config/battle_motion.json
            if (motion2) duration = md.number.seconds;
            while (elapsed < duration && go != null)
            {
                elapsed += Time.unscaledDeltaTime;
                if (motion2)
                {
                    BattleMotion.NumberPose(elapsed, md, out float s2, out float rise2, out float alpha2);
                    rect.localScale = new Vector3(s2, s2, 1f);
                    rect.anchoredPosition = basePos + new Vector2(drift * EaseOutCubic(Mathf.Clamp01(elapsed / duration)), rise2);
                    label.color = new Color(start.r, start.g, start.b, start.a * alpha2);
                    yield return null;
                    continue;
                }
                float t = Mathf.Clamp01(elapsed / duration);
                float pop = EaseOutBack(Mathf.Clamp01(t / 0.22f), 2.4f);
                float scale = Mathf.Lerp(0.35f, 1f, pop);
                rect.localScale = new Vector3(scale, scale, 1f);
                float arc = EaseOutCubic(t);
                rect.anchoredPosition = basePos + new Vector2(drift * arc, rise * arc);
                float alpha = 1f - Mathf.SmoothStep(0.62f, 1f, t);
                label.color = new Color(start.r, start.g, start.b, alpha);
                yield return null;
            }
            if (go != null && !BattleVfxPool.ReleaseOrDestroy(go)) Object.Destroy(go);
        }

        // ---------- sprite-strip playback (CR-60) ----------
        /// <summary>Plays a sliced strip ONCE at <paramref name="fps"/> (frame = <see cref="SpriteStrip.FrameIndex"/>), then destroys the object.</summary>
        public static IEnumerator PlayStrip(GameObject go, Image image, Sprite[] frames, float fps)
        {
            fps = DeviceTiers.FxFpsNow(fps);      // CR-379: half the frame rate on Low
            float elapsed = 0f;
            float duration = SpriteStrip.Duration(frames.Length, fps);
            while (go != null && elapsed < duration)
            {
                image.sprite = frames[SpriteStrip.FrameIndex(elapsed, fps, frames.Length)];
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            if (go != null && !BattleVfxPool.ReleaseOrDestroy(go)) Object.Destroy(go);
        }

        /// <summary>Impact strip playback: authored frames, a brief scale pop, and a soft fade on the final frames.</summary>
        public static IEnumerator PlayImpactStrip(GameObject go, Image image, Sprite[] frames, float fps, float popScale, float fadeSeconds)
        {
            fps = DeviceTiers.FxFpsNow(fps);
            float elapsed = 0f, duration = SpriteStrip.Duration(frames.Length, fps);
            RectTransform rect = go == null ? null : go.GetComponent<RectTransform>();
            float fadeStart = Mathf.Max(0f, duration - Mathf.Max(0f, fadeSeconds));
            while (go != null && elapsed < duration)
            {
                image.sprite = frames[SpriteStrip.FrameIndex(elapsed, fps, frames.Length)];
                float u = Mathf.Clamp01(elapsed / Mathf.Max(0.001f, duration));
                float scale = Mathf.Lerp(0.82f, Mathf.Max(1f, popScale), Mathf.Sin(Mathf.Clamp01(u / 0.35f) * Mathf.PI * 0.5f));
                if (rect != null) rect.localScale = new Vector3(scale, scale, 1f);
                float alpha = elapsed < fadeStart ? 1f : 1f - Mathf.Clamp01((elapsed - fadeStart) / Mathf.Max(0.001f, fadeSeconds));
                image.canvasRenderer.SetAlpha(alpha);
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            if (go != null && !BattleVfxPool.ReleaseOrDestroy(go)) Object.Destroy(go);
        }

        // ---------- sprite pop for spell / placement effects ----------
        /// <summary>Scales a spell family sprite in with an overshoot (and an optional spin), holds, then dissolves; replaces the plain grow-and-fade.</summary>
        public static IEnumerator EffectPop(GameObject go, Image image, float duration, float spinDegrees = 0f, float peakScale = 1.18f)
        {
            var rect = (RectTransform)go.transform;
            float elapsed = 0f;
            while (elapsed < duration && go != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float scale = Mathf.Lerp(0.3f, peakScale, EaseOutBack(Mathf.Clamp01(t / 0.35f), 2.0f));
                if (t > 0.35f) scale = Mathf.Lerp(peakScale, peakScale * 1.12f, (t - 0.35f) / 0.65f);
                rect.localScale = new Vector3(scale, scale, 1f);
                rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-spinDegrees, spinDegrees * 0.25f, EaseOutCubic(t)));
                image.canvasRenderer.SetAlpha(1f - Mathf.SmoothStep(0.55f, 1f, t));
                yield return null;
            }
            if (go != null) Object.Destroy(go);
        }

        // ---------- lane-boost glow: a soft pulse that settles ----------
        public static GameObject CreateLaneGlow(Transform laneSlot, Color color, out IEnumerator routine, float duration = 0.9f)
        {
            Image glow = NewImage(laneSlot, "FxLaneGlow", Glow(), new Color(color.r, color.g, color.b, 0.9f), Vector2.zero, Vector2.zero);
            RectTransform rt = glow.rectTransform;
            rt.anchorMin = new Vector2(-0.05f, -0.1f); rt.anchorMax = new Vector2(1.05f, 1.1f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            glow.transform.SetAsLastSibling();
            routine = RunLaneGlow(glow, duration);
            return glow.gameObject;
        }

        private static IEnumerator RunLaneGlow(Image glow, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration && glow != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float pulse = Mathf.Sin(t * Mathf.PI);                       // rise and settle
                float breathe = 0.78f + 0.22f * Mathf.Sin(t * Mathf.PI * 3f); // two soft beats on top
                glow.canvasRenderer.SetAlpha(pulse * breathe * 0.85f);
                yield return null;
            }
            if (glow != null) Object.Destroy(glow.gameObject);
        }

        // ---------- banner sweep (reinforcement window opens) ----------
        public static GameObject CreateBanner(Transform parent, string text, Color accent, Font font, out IEnumerator routine, float duration = 1.5f, float y = 40f)
        {
            var root = new GameObject("FxBanner", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rt = (RectTransform)root.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(980f, 84f);
            rt.anchoredPosition = new Vector2(0f, y);
            root.transform.SetAsLastSibling();

            Image band = NewImage(root.transform, "Band", Glow(), new Color(0.03f, 0.04f, 0.07f, 0.92f), new Vector2(1240f, 150f), Vector2.zero);
            Image lineTop = NewImage(root.transform, "LineTop", null, new Color(accent.r, accent.g, accent.b, 0.95f), new Vector2(900f, 3f), new Vector2(0f, 38f));
            Image lineBottom = NewImage(root.transform, "LineBottom", null, new Color(accent.r, accent.g, accent.b, 0.95f), new Vector2(900f, 3f), new Vector2(0f, -38f));
            Image ring = NewImage(root.transform, "Ring", Ring(), new Color(accent.r, accent.g, accent.b, 0.8f), new Vector2(140f, 140f), Vector2.zero);

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(root.transform, false);
            var tr = (RectTransform)textGo.transform;
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
            Text label = textGo.GetComponent<Text>();
            label.text = text; label.font = font; label.fontSize = 44; label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter; label.color = Color.Lerp(accent, Color.white, 0.55f); label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            var outline = textGo.AddComponent<Outline>(); outline.effectColor = new Color(0f, 0f, 0f, 0.95f); outline.effectDistance = new Vector2(2.5f, -2.5f);

            routine = RunBanner(root, band, lineTop, lineBottom, ring, label, duration);
            return root;
        }

        private static IEnumerator RunBanner(GameObject root, Image band, Image lineTop, Image lineBottom, Image ring, Text label, float duration)
        {
            var rt = (RectTransform)root.transform;
            float baseY = rt.anchoredPosition.y;
            float elapsed = 0f;
            while (elapsed < duration && root != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float enter = EaseOutBack(Mathf.Clamp01(t / 0.22f), 1.2f);
                float exit = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.78f) / 0.22f));
                rt.anchoredPosition = new Vector2(Mathf.Lerp(-520f, 0f, enter) + exit * 520f, baseY);
                float alpha = Mathf.Clamp01(t / 0.12f) * (1f - exit);
                if (band != null) band.canvasRenderer.SetAlpha(alpha);
                if (lineTop != null) lineTop.canvasRenderer.SetAlpha(alpha);
                if (lineBottom != null) lineBottom.canvasRenderer.SetAlpha(alpha);
                if (label != null) label.canvasRenderer.SetAlpha(alpha);
                if (ring != null) { float s = Mathf.Lerp(120f, 260f, EaseOutCubic(Mathf.Repeat(t * 1.6f, 1f))); ring.rectTransform.sizeDelta = new Vector2(s, s); ring.canvasRenderer.SetAlpha(alpha * (1f - EaseOutCubic(Mathf.Repeat(t * 1.6f, 1f)))); }
                yield return null;
            }
            if (root != null) Object.Destroy(root);
        }
    }
}
