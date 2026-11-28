using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-100: the pure timing curves of the Empire micro-motion (tap glow, ripple, floating number, timer bubble). No Unity objects: testable in EditMode.</summary>
    public static class EmpirePulse
    {
        public const float GlowUp = 0.25f, GlowDown = 0.35f, GlowSeconds = GlowUp + GlowDown;
        public const float RippleSeconds = 0.5f, FloatSeconds = 0.7f, FloatRisePx = 40f, BurstFps = 12f, TimerPeriod = 1.6f, TimerAmplitude = 0.05f;
        public const float InstantHighlight = 0.35f;     // Reduced Motion: the glow is this alpha for GlowSeconds, no ramp

        /// <summary>0..1: rises over <see cref="GlowUp"/>, falls over <see cref="GlowDown"/>, 0 outside.</summary>
        public static float Glow(float t)
        {
            if (t <= 0f || t >= GlowSeconds) return 0f;
            return t < GlowUp ? Mathf.SmoothStep(0f, 1f, t / GlowUp) : Mathf.SmoothStep(1f, 0f, (t - GlowUp) / GlowDown);
        }

        public static float FloatRise(float t) => FloatRisePx * Mathf.Clamp01(t / FloatSeconds);
        public static float FloatAlpha(float t) => 1f - Mathf.SmoothStep(0.35f, 1f, Mathf.Clamp01(t / FloatSeconds));
        public static float RippleScale(float t) => Mathf.Lerp(0.2f, 1f, 1f - Mathf.Pow(1f - Mathf.Clamp01(t / RippleSeconds), 2f));
        public static float RippleAlpha(float t) => 0.7f * (1f - Mathf.Clamp01(t / RippleSeconds));
        public static float TimerScale(float time) => 1f + TimerAmplitude * Mathf.Sin(time * 2f * Mathf.PI / TimerPeriod);
    }

    public enum WeatherKind { Rain, Dust, Ember, Snow }

    public struct WeatherParticle { public WeatherKind Kind; public Vector2 Pos, Vel; public float Age, Life, Size, Phase; public int Layer; public bool Alive; }

    /// <summary>
    /// CR-100: the weather particle simulation of the living Empire, in scene pixels (top-left origin, y down). One master <see cref="Intensity"/> (0..1) scales how many of the fixed slots are active; the slot
    /// total never exceeds <see cref="Cap"/> (150). The PRECIPITATION slots (the first <see cref="RainSlots"/>) are SNOW by default (CR-475: soft flakes in three sizes, the bigger ones nearer: they fall faster and sway wider)
    /// or RAIN (a variant, by config or by chapter); dust motes drift near torches; ember sparks rise from torches (braziers). Plain and seeded: the drawn layer (<see cref="EmpireWeatherLayer"/>) only copies state onto Images.
    /// </summary>
    public sealed class EmpireWeather
    {
        public const int Cap = 150;
        public readonly WeatherParticle[] Slots = new WeatherParticle[Cap];
        public readonly int RainSlots, DustSlots, EmberSlots;
        public float Intensity;
        public float RainAlpha;
        /// <summary>CR-475: what the precipitation slots are (Snow or Rain), the flake opacity and the share of flakes a Reduced Motion screen shows.</summary>
        public readonly WeatherKind Precip; public readonly float SnowAlpha, ReducedFraction;
        private readonly float _baseIntensity, _baseRainAlpha;
        public const float HeavyRainAlpha = 0.26f;
        /// <summary>CR-475: the three flake sizes in scene px (small and far, medium, large and near), how far each sways sideways in px, and the sway rate.</summary>
        public const float MidScale = 0.5f, MinMidIntensity = 0.7f;
        public static readonly float[] FlakePx = { 6f, 11f, 20f }, SwayPx = { 5f, 10f, 18f }, FallPxPerSecond = { 38f, 62f, 100f };
        public const float SwayHz = 0.8f;
        /// <summary>CR-147: the heavy-rain overlay: every rain slot on and stronger streaks; off restores the configured values.</summary>
        public void SetHeavyRain(bool heavy)
        {
            Intensity = heavy ? 1f : _baseIntensity;
            RainAlpha = heavy ? Mathf.Max(_baseRainAlpha, HeavyRainAlpha) : _baseRainAlpha;
        }
        private readonly System.Collections.Generic.IList<Vector2> _torches;
        private readonly System.Random _rng;

        public EmpireWeather(EmpireAmbientData cfg, System.Collections.Generic.IList<Vector2> torches, int seed, string precipKind = null, float intensityScale = 1f)
        {
            int rain = Mathf.Max(0, cfg.RainMax), dust = Mathf.Max(0, cfg.DustMax), ember = Mathf.Max(0, cfg.EmberMax);
            while (rain + dust + ember > Cap)                                                    // keep the total inside the cap, trimming the largest group first
            {
                if (rain >= dust && rain >= ember) rain--; else if (dust >= ember) dust--; else ember--;
            }
            RainSlots = rain; DustSlots = dust; EmberSlots = ember;
            Precip = string.Equals(precipKind ?? cfg.PrecipKind, "rain", System.StringComparison.OrdinalIgnoreCase) ? WeatherKind.Rain : WeatherKind.Snow;
            SnowAlpha = Mathf.Clamp01(cfg.SnowAlpha); ReducedFraction = Mathf.Clamp01(cfg.ReducedFlakeFraction);
            Intensity = Mathf.Clamp01(intensityScale >= MidScale ? Mathf.Max(cfg.WeatherIntensity * intensityScale, MinMidIntensity) : cfg.WeatherIntensity * intensityScale);      // CR-482: Mid keeps a clearly visible snowfall
            RainAlpha = cfg.RainAlpha; _baseIntensity = Intensity; _baseRainAlpha = RainAlpha;      // CR-504: these three were swallowed by the comment above (CR-482), so SetHeavyRain(false) reset the intensity to 0 every tick
            _torches = torches; _rng = new System.Random(seed);
            for (int i = 0; i < Slots.Length; i++) { Slots[i].Kind = KindOf(i); Slots[i].Layer = i % 3; }
        }

        public WeatherKind KindOf(int slot) => slot < RainSlots ? Precip : slot < RainSlots + DustSlots ? WeatherKind.Dust : WeatherKind.Ember;
        private static bool IsPrecip(WeatherKind k) => k == WeatherKind.Rain || k == WeatherKind.Snow;
        private int StartOf(WeatherKind k) => IsPrecip(k) ? 0 : k == WeatherKind.Dust ? RainSlots : RainSlots + DustSlots;
        private int CountOf(WeatherKind k) => IsPrecip(k) ? RainSlots : k == WeatherKind.Dust ? DustSlots : EmberSlots;
        public bool IsActive(int slot) => slot < RainSlots + DustSlots + EmberSlots && slot - StartOf(KindOf(slot)) < Mathf.RoundToInt(CountOf(KindOf(slot)) * Intensity);
        public int ActiveCount() { int n = 0; for (int i = 0; i < Cap; i++) if (IsActive(i)) n++; return n; }

        /// <summary>CR-475: how many precipitation particles (flakes or streaks) are alive, active and inside <paramref name="window"/> right now: what a still screenshot shows.</summary>
        public int VisiblePrecipitation(Rect window)
        {
            int n = 0;
            for (int i = 0; i < RainSlots; i++) if (IsActive(i) && Slots[i].Alive && window.Contains(Slots[i].Pos)) n++;
            return n;
        }

        /// <summary>CR-475: Reduced Motion: a still picture with fewer flakes: only the first <see cref="ReducedFraction"/> of the active precipitation is shown, and dust and embers are not.</summary>
        public bool IsShownReduced(int slot)
        {
            if (slot >= RainSlots || !IsActive(slot)) return false;
            int active = Mathf.RoundToInt(RainSlots * Intensity);
            return slot < Mathf.Max(1, Mathf.RoundToInt(active * ReducedFraction));
        }

        /// <summary>CR-475: the sideways offset of a flake at its age: a slow sine, wider for the bigger (nearer) sizes.</summary>
        public static float SnowSway(WeatherParticle p) => Mathf.Sin(p.Age * SwayHz * Mathf.PI * 2f + p.Phase) * SwayPx[Mathf.Clamp(p.Layer, 0, 2)];

        private float U() => (float)_rng.NextDouble();
        private float R(float a, float b) => a + (b - a) * U();

        /// <summary>Advances every active slot; a slot that dies, or a raindrop or flake that leaves the window, respawns. Inactive slots are parked (not alive).</summary>
        public void Update(float dt, Rect window)
        {
            for (int i = 0; i < Cap; i++)
            {
                WeatherParticle p = Slots[i];
                if (!IsActive(i)) { p.Alive = false; Slots[i] = p; continue; }
                if (!p.Alive) Spawn(ref p, window, true);
                else
                {
                    p.Age += dt; p.Pos += p.Vel * dt;
                    bool out_ = p.Kind == WeatherKind.Rain ? (p.Pos.y > window.yMax + 20f || p.Pos.x < window.xMin - 120f)
                        : p.Kind == WeatherKind.Snow ? (p.Pos.y > window.yMax + 20f || p.Pos.x < window.xMin - 80f || p.Pos.x > window.xMax + 80f)
                        : p.Age >= p.Life;
                    if (p.Age >= p.Life || out_) Spawn(ref p, window, false);
                }
                Slots[i] = p;
            }
        }

        private bool TorchNear(Rect window, out Vector2 torch)
        {
            torch = default; if (_torches == null || _torches.Count == 0) return false;
            int start = _rng.Next(_torches.Count);
            for (int k = 0; k < _torches.Count; k++) { Vector2 t = _torches[(start + k) % _torches.Count]; if (window.Contains(t)) { torch = t; return true; } }
            return false;
        }

        private void Spawn(ref WeatherParticle p, Rect w, bool scatter)
        {
            p.Alive = true; p.Age = 0f;
            switch (p.Kind)
            {
                case WeatherKind.Rain:
                    p.Vel = new Vector2(R(-95f, -70f), R(560f, 700f)); p.Size = R(14f, 24f); p.Life = 99f;
                    p.Pos = new Vector2(R(w.xMin, w.xMax + 140f), scatter ? R(w.yMin, w.yMax) : w.yMin - R(0f, 60f));
                    break;
                case WeatherKind.Snow:
                    {
                        int layer = Mathf.Clamp(p.Layer, 0, 2);
                        p.Size = FlakePx[layer] * R(0.85f, 1.15f); p.Life = 99f; p.Phase = R(0f, 6.2832f);
                        p.Vel = new Vector2(R(-6f, 6f), FallPxPerSecond[layer] * R(0.85f, 1.15f));      // the larger, nearer flakes fall faster: parallax by size
                        p.Pos = new Vector2(R(w.xMin, w.xMax), scatter ? R(w.yMin, w.yMax) : w.yMin - R(0f, 40f));
                        break;
                    }
                case WeatherKind.Dust:
                    p.Size = R(3f, 5f); p.Life = R(4f, 8f); p.Vel = new Vector2(R(-9f, 9f), R(-14f, -4f));
                    if (TorchNear(w, out Vector2 t)) p.Pos = t + new Vector2(R(-70f, 70f), R(-60f, 30f)); else p.Pos = new Vector2(R(w.xMin, w.xMax), R(w.yMin, w.yMax));
                    break;
                default:
                    p.Size = R(3f, 6f); p.Life = R(1.2f, 2.4f); p.Vel = new Vector2(R(-14f, 14f), R(-55f, -25f));
                    if (TorchNear(w, out Vector2 b)) p.Pos = b + new Vector2(R(-6f, 6f), R(-10f, 0f)); else { p.Alive = false; return; }     // no brazier in view: no sparks
                    if (scatter) p.Age = R(0f, p.Life);
                    break;
            }
        }

        /// <summary>0..1 opacity multiplier over a particle's life (rain and snow constant; dust and embers fade in and out).</summary>
        public static float LifeFade(WeatherParticle p) => IsPrecip(p.Kind) ? 1f : Mathf.Sin(Mathf.Clamp01(p.Age / Mathf.Max(0.01f, p.Life)) * Mathf.PI);
    }

    /// <summary>CR-100: draws <see cref="EmpireWeather"/> as a pool of 150 Images inside one layer (scene space, above the occluders, below the badges and every HUD control). CR-475: snow flakes are soft discs; Reduced Motion shows a still picture with fewer flakes instead of hiding the layer; the 3D Home uses the same layer on a 1920x1080 screen extent.</summary>
    public sealed class EmpireWeatherLayer
    {
        private readonly RectTransform _root;
        private readonly EmpireWeather _w;
        private readonly Image[] _img = new Image[EmpireWeather.Cap];
        private readonly Vector2 _extent;
        private readonly Image _reducedTint;
        private static Sprite _streak, _flake;

        public EmpireWeather Sim => _w;

        public EmpireWeatherLayer(RectTransform root, EmpireWeather weather, Vector2 extent = default)
        {
            _root = root; _w = weather;
            _extent = extent.x > 1f && extent.y > 1f ? extent : new Vector2(LivingPaths.SceneW, LivingPaths.SceneH);
            for (int i = 0; i < _img.Length; i++)
            {
                var go = new GameObject("W" + i, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_root, false);
                var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
                Image im = go.GetComponent<Image>(); im.raycastTarget = false; im.enabled = false;
                WeatherKind k = _w.KindOf(i);
                im.sprite = k == WeatherKind.Rain ? Streak() : k == WeatherKind.Snow ? Flake() : CombatFx.Glow();
                _img[i] = im;
            }
            var tintGo = new GameObject("ReducedWeatherTint", typeof(RectTransform), typeof(Image));
            tintGo.transform.SetParent(_root, false);
            _reducedTint = tintGo.GetComponent<Image>();
            _reducedTint.raycastTarget = false; _reducedTint.sprite = Flake(); _reducedTint.rectTransform.sizeDelta = _extent;
            _reducedTint.color = new Color(0.38f, 0.47f, 0.60f, 0.055f); _reducedTint.enabled = false;
        }

        private static Sprite Streak()
        {
            if (_streak != null) return _streak;
            const int w = 4, h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Sin((y + 0.5f) / h * Mathf.PI) * Mathf.Clamp01(1.4f - Mathf.Abs(x - 1.5f))));
            tex.Apply(false, false);
            _streak = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f);
            return _streak;
        }

        /// <summary>CR-475: a soft round flake: a white disc with a smooth falloff to the rim.</summary>
        private static Sprite Flake()
        {
            if (_flake != null) return _flake;
            const int s = 24;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f, d = Mathf.Sqrt(dx * dx + dy * dy);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - Mathf.SmoothStep(0.35f, 1f, d))));
            }
            tex.Apply(false, false);
            _flake = Sprite.Create(tex, new Rect(0f, 0f, s, s), new Vector2(0.5f, 0.5f), 100f);
            return _flake;
        }

        private Vector2 ToLocal(Vector2 p) => new Vector2(p.x - _extent.x * 0.5f, _extent.y * 0.5f - p.y);

        public void Tick(float dt, bool reduceMotion, Rect window)
        {
            _w.SetHeavyRain(ScreenMotion.HeavyRain && !reduceMotion);      // CR-147: default OFF
            if (!_root.gameObject.activeSelf) _root.gameObject.SetActive(true);
            _w.Update(reduceMotion ? 0f : dt, window);      // CR-475: Reduced Motion: nothing advances, the picture is seeded once and stays
            _reducedTint.enabled = reduceMotion;
            for (int i = 0; i < _img.Length; i++)
            {
                WeatherParticle p = _w.Slots[i]; Image im = _img[i];
                bool show = !reduceMotion && _w.IsActive(i) && p.Alive;
                if (!show) { if (im.enabled) im.enabled = false; continue; }
                if (!im.enabled) im.enabled = true;
                RectTransform r = im.rectTransform;
                float fade = EmpireWeather.LifeFade(p);
                switch (p.Kind)
                {
                    case WeatherKind.Rain:
                        r.anchoredPosition = ToLocal(p.Pos);
                        r.sizeDelta = new Vector2(2f, p.Size);
                        r.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(p.Vel.x, p.Vel.y) * Mathf.Rad2Deg);   // streak leans with its fall direction
                        im.color = new Color(0.82f, 0.9f, 1f, _w.RainAlpha);
                        break;
                    case WeatherKind.Snow:
                        r.anchoredPosition = ToLocal(p.Pos + new Vector2(reduceMotion ? 0f : EmpireWeather.SnowSway(p), 0f));
                        r.sizeDelta = new Vector2(p.Size, p.Size); r.localRotation = Quaternion.identity;
                        im.color = new Color(0.96f, 0.98f, 1f, _w.SnowAlpha * (p.Layer == 0 ? 0.7f : 1f));      // the small far flakes are fainter
                        break;
                    case WeatherKind.Dust:
                        r.anchoredPosition = ToLocal(p.Pos);
                        r.sizeDelta = new Vector2(p.Size * 3f, p.Size * 3f); im.color = new Color(1f, 0.93f, 0.7f, 0.28f * fade); break;
                    default:
                        r.anchoredPosition = ToLocal(p.Pos);
                        r.sizeDelta = new Vector2(p.Size * 3.5f, p.Size * 3.5f); im.color = new Color(1f, 0.55f, 0.18f, 0.85f * fade); break;
                }
            }
        }
    }
}
