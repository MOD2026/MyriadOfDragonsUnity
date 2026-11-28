using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-349: shared motion maths. Pure functions (EditMode-testable); Reduced Motion is applied by the callers via <see cref="Allowed"/>.</summary>
    public static class MotionKit
    {
        public const float BreathPeriod = 3.2f, BreathScale = 0.012f, BreathBobPx = 3f, PressScale = 0.95f, PressTime = 0.08f, PanelTime = 0.25f, PanelSlidePx = 8f, VignetteAlpha = 0.25f, ShadowAlpha = 0.35f, DriftMax = 0.01f;
        public const int MaxParticles = 200;
        public static bool Allowed => (Application.isPlaying || _hasTestTime) && !MotionPolicy.ReduceMotion;      // CR-359: a capture that set the test clock counts as running
        /// <summary>CR-359: raised when a capture sets the test clock, so layers that only tick in Play Mode (clouds, banners, recess glow) can draw that instant.</summary>
        public static event System.Action<float> TimeSet;
        private static bool _hasTestTime;
        private static float _testTime;
        public static float CurrentTime => _hasTestTime ? _testTime : Time.unscaledTime;
        public static void SetTimeForTests(float seconds) { _hasTestTime = true; _testTime = Mathf.Max(0f, seconds); MotionShaderMaterials.SetTimeForTests(_testTime); TimeSet?.Invoke(_testTime); }
        public static void ClearTimeForTests() { _hasTestTime = false; MotionShaderMaterials.ClearTimeForTests(); }

        public static float EaseOut(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t) * (1f - t); }
        /// <summary>Smooth 0..1..0 wave over <paramref name="period"/> seconds.</summary>
        public static float Wave(float time, float period) { return 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * time / Mathf.Max(0.01f, period)); }
        public static float BreathScaleAt(float time, float phase = 0f) { return 1f + BreathScale * Wave(time + phase, BreathPeriod); }
        public static float BreathBobAt(float time, float phase = 0f) { return BreathBobPx * Wave(time + phase, BreathPeriod); }
        public static float CountUp(float from, float to, float t) { return Mathf.Round(Mathf.Lerp(from, to, EaseOut(t))); }
        public static float PressScaleAt(float t) { return Mathf.Lerp(1f, PressScale, Mathf.Clamp01(t / PressTime)); }
        public static float ChipPop(float t) { t = Mathf.Clamp01(t); return 1f + 0.18f * Mathf.Sin(t * Mathf.PI); }
        public static float GlowPulse(float time) { return 0.55f + 0.45f * Wave(time, 1.8f); }

        /// <summary>Slow 0.5-1% backdrop drift: x = scale, y/z = offset fractions.</summary>
        public static Vector3 Drift(float time, float amount = 0.0075f)
        {
            amount = Mathf.Clamp(amount, 0f, DriftMax);
            return new Vector3(1f + amount, Mathf.Sin(time * 0.11f) * amount * 0.5f, Mathf.Cos(time * 0.09f) * amount * 0.5f);
        }

        /// <summary>Banner/flag sway: x offset (px) for a vertex at height fraction h (0 = pole, 1 = free edge).</summary>
        public static float SwayOffset(float time, float h, float amplitudePx = 4f) { return Mathf.Sin(time * 2.1f + h * 3f) * amplitudePx * h * h; }
        /// <summary>Breathing warp weight from bottom (0) to top (1): the head moves most, the feet stay.</summary>
        public static float WobbleWeight(float heightFrac) { float h = Mathf.Clamp01(heightFrac); return h * h; }

        public enum Ambient { None, Embers, Dust, Fireflies, Shafts }

        /// <summary>Deterministic particle state in a unit box (x,y 0..1) + alpha + size px; never allocates.</summary>
        public static void Particle(Ambient kind, int i, float time, out Vector2 pos, out float alpha, out float size)
        {
            float h1 = Hash(i * 7 + 1), h2 = Hash(i * 13 + 3), h3 = Hash(i * 29 + 5);
            float life = Mathf.Repeat(time * (0.04f + 0.05f * h3) + h1, 1f);
            float rise = kind == Ambient.Dust ? 0.25f : 0.1f;
            float x = Mathf.Repeat(h2 + Mathf.Sin(time * 0.4f + i) * 0.03f, 1f);
            float y = kind == Ambient.Embers ? life : Mathf.Repeat(h1 * 3f + life * rise, 1f);
            if (kind == Ambient.Shafts) { x = Mathf.Repeat(h2 + life * 0.05f, 1f); y = 0.5f; }
            pos = new Vector2(x, y);
            float fade = Mathf.Sin(life * Mathf.PI);
            alpha = kind == Ambient.Fireflies ? fade * (0.4f + 0.6f * Wave(time * 1.3f + i, 1.5f)) : kind == Ambient.Shafts ? 0.06f * fade : 0.5f * fade;
            size = kind == Ambient.Shafts ? 220f : kind == Ambient.Dust ? 3f + 2f * h3 : 4f + 4f * h3;
        }

        static float Hash(int n) { return Mathf.Repeat(Mathf.Abs(Mathf.Sin(n * 12.9898f) * 43758.5453f), 1f); }
    }

    /// <summary>Breathing idle for any figure image (scale 1.0 to 1.012, 3 px bob, 3.2 s); static under Reduced Motion.</summary>
    public sealed class BreathingIdle : MonoBehaviour
    {
        RectTransform _rt; Vector2 _base; float _phase;
        void OnEnable() { _rt = transform as RectTransform; if (_rt != null) _base = _rt.anchoredPosition; _phase = Random.value * MotionKit.BreathPeriod; }
        void Update()
        {
            if (_rt == null) return;
            if (!MotionKit.Allowed) { _rt.localScale = Vector3.one; _rt.anchoredPosition = _base; return; }
            float t = MotionKit.CurrentTime;
            _rt.localScale = Vector3.one * MotionKit.BreathScaleAt(t, _phase);
            _rt.anchoredPosition = _base + new Vector2(0f, MotionKit.BreathBobAt(t, _phase));
        }
    }

    /// <summary>Slow parallax drift of a full-screen backdrop (0.5-1%).</summary>
    public sealed class BackdropDrift : MonoBehaviour
    {
        public float amount = 0.0075f; RectTransform _rt; Vector2 _base;
        void OnEnable() { _rt = transform as RectTransform; if (_rt != null) _base = _rt.anchoredPosition; }
        void Update()
        {
            if (_rt == null) return;
            if (!MotionKit.Allowed) { _rt.localScale = Vector3.one; _rt.anchoredPosition = _base; return; }
            Vector3 d = MotionKit.Drift(MotionKit.CurrentTime, amount);
            _rt.localScale = new Vector3(d.x, d.x, 1f);
            _rt.anchoredPosition = _base + new Vector2(d.y * _rt.rect.width, d.z * _rt.rect.height);
        }
    }

    /// <summary>Button press feedback (0.96 / 0.08 s) and optional glow pulse on a primary button's glow graphic.</summary>
    public sealed class MotionPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public Graphic glow; float _t; bool _down;
        public void OnPointerDown(PointerEventData e) { _down = true; }
        public void OnPointerUp(PointerEventData e) { _down = false; }
        void Update()
        {
            if (!MotionKit.Allowed) { transform.localScale = Vector3.one; return; }
            _t = Mathf.Clamp(_t + (_down ? 1f : -1f) * Time.unscaledDeltaTime, 0f, MotionKit.PressTime);
            float s = MotionKit.PressScaleAt(_t); transform.localScale = new Vector3(s, s, 1f);
            if (glow != null) { Color c = glow.color; c.a = MotionKit.GlowPulse(MotionKit.CurrentTime); glow.color = c; }
        }
    }

    /// <summary>CR-362: a glow behind a primary button: its alpha pulses 0.25..0.6 (steady 0.45 under Reduced Motion). No input, no scaling.</summary>
    public sealed class GlowPulse : MonoBehaviour
    {
        public Graphic target;
        void Update()
        {
            if (target == null) return;
            Color c = target.color; c.a = MotionKit.Allowed ? 0.25f + 0.35f * MotionKit.Wave(MotionKit.CurrentTime, 1.8f) : 0.45f; target.color = c;
        }
    }

    /// <summary>Drifting ambient particles for one screen: a pooled set of Images (max 200).</summary>
    public sealed class AmbientParticles : MonoBehaviour
    {
        public MotionKit.Ambient kind = MotionKit.Ambient.Dust; public int count = 40; public Color tint = new Color(1f, 0.85f, 0.55f, 1f);
        Image[] _p; RectTransform _rt;
        void OnEnable()
        {
            _rt = transform as RectTransform; count = Mathf.Clamp(Mathf.RoundToInt(count * DeviceTiers.ParticleScaleNow), 0, MotionKit.MaxParticles);      // CR-379: fewer motes on Mid and Low
            if (_p != null) return;
            _p = new Image[count];
            for (int i = 0; i < count; i++)
            {
                var g = new GameObject("Mote" + i, typeof(RectTransform), typeof(Image)); g.transform.SetParent(transform, false);
                var im = g.GetComponent<Image>(); im.raycastTarget = false; im.sprite = ArcaneUiSprites.Disc(); _p[i] = im;
            }
        }
        void Update()
        {
            if (_p == null) return;
            bool on = MotionKit.Allowed; float t = MotionKit.CurrentTime; Rect r = _rt.rect;
            for (int i = 0; i < _p.Length; i++)
            {
                if (_p[i] == null) continue;
                _p[i].enabled = on; if (!on) continue;
                MotionKit.Particle(kind, i, t, out Vector2 p, out float a, out float s);
                var rt = _p[i].rectTransform; rt.anchorMin = rt.anchorMax = Vector2.zero; rt.sizeDelta = new Vector2(s, kind == MotionKit.Ambient.Shafts ? r.height : s);
                rt.anchoredPosition = new Vector2(p.x * r.width, p.y * r.height); Color c = tint; c.a = a; _p[i].color = c;
            }
        }
    }
}

namespace MyriadOfDragons.UI
{
    /// <summary>CR-353: one-line attachment helpers so a screen adds motion without hand-building layers.</summary>
    public static class MotionKitScene
    {
        /// <summary>A full-stretch, non-blocking ambient particle layer appended as the last child of <paramref name="parent"/> (so call it right after the backdrop).</summary>
        public static AmbientParticles AddAmbient(Transform parent, MotionKit.Ambient kind, int count)
        {
            var go = new GameObject("Ambient_" + kind, typeof(RectTransform)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var ap = go.AddComponent<AmbientParticles>(); ap.kind = kind; ap.count = count;
            ap.tint = kind == MotionKit.Ambient.Fireflies ? new Color(0.8f, 1f, 0.5f, 1f) : kind == MotionKit.Ambient.Shafts ? new Color(1f, 0.95f, 0.8f, 1f) : kind == MotionKit.Ambient.Dust ? new Color(1f, 0.95f, 0.85f, 1f) : new Color(1f, 0.6f, 0.25f, 1f);
            return ap;
        }

        /// <summary>CR-357: the building-ambience id of an Empire kind at a level: &lt;Kind&gt;_T1 (levels 1-9), plain &lt;Kind&gt; (10-19), &lt;Kind&gt;_T3 (20+); the plain id when the tiered one has no entry (GuildHall has only the plain one).</summary>
        public static string AmbienceId(string kind, int level)
        {
            string tiered = kind + EmpireBaseMap.TierSuffix(level);
            return BuildingAmbienceData.Find(BuildingAmbienceData.Current, tiered) != null ? tiered : kind;
        }

        /// <summary>CR-357: attaches the ambience rig to a building image by kind and level; an entry with no anchors draws nothing. Returns the rig (null when the image is null).</summary>
        public static BuildingAmbienceRig AttachBuilding(Image building, string kind, int level)
        {
            return building == null ? null : BuildingAmbienceRig.Attach(building, AmbienceId(kind, level));
        }

        private static Sprite _vignette;
        /// <summary>CR-368: a soft radial edge vignette (clear in the middle, opaque at the corners), tinted by the Image colour. Shared by the Home city mood.</summary>
        public static Sprite VignetteSprite()
        {
            if (_vignette != null) return _vignette;
            var tex = new Texture2D(64, 36, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < 36; y++) for (int x = 0; x < 64; x++)
            {
                float dx = (x + 0.5f) / 64f * 2f - 1f, dy = (y + 0.5f) / 36f * 2f - 1f;
                float d = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - 0.55f) / 0.75f); tex.SetPixel(x, y, new Color(1f, 1f, 1f, d * d));
            }
            tex.Apply(); return _vignette = Sprite.Create(tex, new Rect(0, 0, 64, 36), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Adds <see cref="MotionPress"/> to every Button under <paramref name="root"/>.</summary>
        public static void AddPressToButtons(Transform root)
        {
            foreach (Button b in root.GetComponentsInChildren<Button>(true)) if (b.GetComponent<MotionPress>() == null) b.gameObject.AddComponent<MotionPress>();
        }
    }
}

namespace MyriadOfDragons.UI
{
    /// <summary>CR-364: a slowly turning soft light burst (rays) behind a banner: fades in, holds, fades out over about 2.4 s, then stays as a faint glow. Static under Reduced Motion.</summary>
    public sealed class LightBurst : MonoBehaviour
    {
        public float startTime = -1f; Image _img; static Sprite _rays;
        public static LightBurst Create(Transform parent, Vector2 centre, float size)
        {
            var go = new GameObject("LightBurst", typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(size, size); rt.anchoredPosition = centre;
            Image im = go.GetComponent<Image>(); im.sprite = Rays(); im.raycastTarget = false; im.color = new Color(1f, 0.9f, 0.55f, 0.55f);
            var b = go.AddComponent<LightBurst>(); b._img = im; b.startTime = MotionKit.CurrentTime; return b;
        }
        static Sprite Rays()
        {
            if (_rays != null) return _rays;
            const int N = 128; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f, r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
                float ray = 0.5f + 0.5f * Mathf.Cos(a * 12f), fall = Mathf.Clamp01(1f - r); tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(fall, 1.4f) * (0.35f + 0.65f * ray)));
            }
            tex.Apply(); return _rays = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        }
        void Update()
        {
            if (_img == null) return;
            float t = MotionKit.CurrentTime - startTime; bool moving = MotionKit.Allowed;
            float k = !moving ? 0.5f : t < 0.4f ? t / 0.4f : t < 2.0f ? 1f : Mathf.Lerp(1f, 0.35f, Mathf.Clamp01((t - 2f) / 0.6f));
            Color c = _img.color; c.a = 0.55f * k; _img.color = c;
            if (moving) transform.localRotation = Quaternion.Euler(0f, 0f, -t * 14f);
        }
    }

    /// <summary>CR-364: a scale pop (0.8 to 1.0 with a small overshoot over 0.4 s) when a panel appears; instant under Reduced Motion.</summary>
    public sealed class PopIn : MonoBehaviour
    {
        float _t0; RectTransform _rt;
        void OnEnable() { _rt = transform as RectTransform; _t0 = MotionKit.CurrentTime; Apply(0f); }
        void Update() { Apply(MotionKit.CurrentTime - _t0); }
        void Apply(float t)
        {
            if (_rt == null) return;
            float k = !MotionKit.Allowed ? 1f : t >= 0.4f ? 1f : 0.8f + 0.2f * (1f + 2.2f * Mathf.Pow(t / 0.4f - 1f, 3f) + 1.2f * Mathf.Pow(t / 0.4f - 1f, 2f));
            _rt.localScale = new Vector3(k, k, 1f);
        }
    }

    /// <summary>CR-364: counts a number up from 0 to its final value over 1.2 s with an ease-out ("+120", "5,000" keep their prefix and thousands format); final text at once under Reduced Motion.</summary>
    public sealed class CountUpText : MonoBehaviour
    {
        Text _text; string _prefix = string.Empty; long _target; float _t0; bool _ready;
        public static void Begin(Text text)
        {
            if (text == null) return;
            string s = text.text ?? string.Empty; int i = 0; while (i < s.Length && !char.IsDigit(s[i])) i++;
            string digits = string.Empty; int j = i; while (j < s.Length && (char.IsDigit(s[j]) || s[j] == ',' || s[j] == '.')) { if (char.IsDigit(s[j])) digits += s[j]; j++; }
            if (digits.Length == 0 || !long.TryParse(digits, out long v) || v <= 0) return;
            var c = text.gameObject.GetComponent<CountUpText>() ?? text.gameObject.AddComponent<CountUpText>();
            c._text = text; c._prefix = s.Substring(0, i); c._target = v; c._t0 = MotionKit.CurrentTime; c._ready = true; c.Apply();
        }
        void Update() { Apply(); }
        void Apply()
        {
            if (!_ready || _text == null) return;
            float t = MotionKit.CurrentTime - _t0; long v = !MotionKit.Allowed || t >= 1.2f ? _target : (long)MotionKit.CountUp(0f, _target, t / 1.2f);
            _text.text = _prefix + v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            if (v >= _target && MotionKit.Allowed == false) _ready = false;
        }
    }
}

namespace MyriadOfDragons.UI
{
    /// <summary>CR-364: fills a Filled Image from one amount to another over a duration with an ease-out (the XP / wins bar); the final amount at once under Reduced Motion.</summary>
    public sealed class FillAnimator : MonoBehaviour
    {
        public Image target; public float from, to, duration = 1.2f, delay = 0.3f; float _t0 = -1f;
        public static FillAnimator Run(Image target, float from, float to, float duration = 1.2f, float delay = 0.3f)
        {
            if (target == null) return null;
            var f = target.gameObject.GetComponent<FillAnimator>() ?? target.gameObject.AddComponent<FillAnimator>();
            f.target = target; f.from = from; f.to = to; f.duration = duration; f.delay = delay; f._t0 = MotionKit.CurrentTime; f.Apply(); return f;
        }
        void Update() { Apply(); }
        void Apply()
        {
            if (target == null || _t0 < 0f) return;
            float t = MotionKit.CurrentTime - _t0 - delay;
            target.fillAmount = !MotionKit.Allowed || t >= duration ? to : Mathf.Lerp(from, to, MotionKit.EaseOut(Mathf.Max(0f, t) / duration));
        }
    }

    /// <summary>CR-374: the result screen's progress count: "WINS TO NEXT BONUS  n / m" with n rising from the old value to the new over <see cref="Seconds"/> (1.5 s), in step with the bar fill; the final text at once under Reduced Motion.</summary>
    public sealed class WinsCountUp : MonoBehaviour
    {
        public const float Seconds = 1.5f, Delay = 0.3f;
        Text _text; int _from, _to, _of; float _t0 = -1f;
        public static void Begin(Text text, int from, int to, int of)
        {
            if (text == null) return;
            var c = text.gameObject.GetComponent<WinsCountUp>() ?? text.gameObject.AddComponent<WinsCountUp>();
            c._text = text; c._from = from; c._to = to; c._of = of; c._t0 = MotionKit.CurrentTime; c.Apply();
        }
        public static int ValueAt(int from, int to, float t) => t >= 1f ? to : Mathf.Clamp(from + Mathf.FloorToInt((to - from) * MotionKit.EaseOut(Mathf.Max(0f, t))), Mathf.Min(from, to), to);
        void Update() { Apply(); }
        void Apply()
        {
            if (_text == null || _t0 < 0f) return;
            float t = (MotionKit.CurrentTime - _t0 - Delay) / Seconds;
            int n = !MotionKit.Allowed ? _to : ValueAt(_from, _to, t);
            _text.text = StringTable.F("levelprogresskit.wins_to_next_bonus_46", "PROGRESS TO NEXT BONUS  {0} / {1}", n, _of);
            if (n >= _to) _t0 = -1f;
        }
    }

    /// <summary>CR-364: destroys its GameObject after a lifetime (ember bursts, celebration layers). Never under Reduced Motion: it is simply not created there.</summary>
    public sealed class TimedDestroy : MonoBehaviour
    {
        public float seconds = 2f; float _t0 = -1f;
        void OnEnable() { _t0 = MotionKit.CurrentTime; }
        void Update() { if (_t0 >= 0f && MotionKit.CurrentTime - _t0 >= seconds) { if (Application.isPlaying) Destroy(gameObject); else DestroyImmediate(gameObject); } }
    }
}

namespace MyriadOfDragons.UI
{
    /// <summary>CR-364: draws a line in: its x scale grows 0 to 1 over a duration after a delay (the path to the newly unlocked stage); full at once under Reduced Motion.</summary>
    public sealed class GrowX : MonoBehaviour
    {
        public float duration = 0.6f, delay = 0.4f; float _t0;
        void OnEnable() { _t0 = MotionKit.CurrentTime; Apply(); }
        void Update() { Apply(); }
        void Apply()
        {
            float t = MotionKit.CurrentTime - _t0 - delay;
            float k = !MotionKit.Allowed || t >= duration ? 1f : Mathf.Clamp01(t / duration);
            var s = transform.localScale; transform.localScale = new Vector3(MotionKit.EaseOut(k), s.y, s.z);
        }
    }
}
