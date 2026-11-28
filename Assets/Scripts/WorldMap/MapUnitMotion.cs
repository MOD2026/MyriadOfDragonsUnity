using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.WorldMap
{
    public enum MapUnitKind { Walker, Caravan, Idle }

    /// <summary>
    /// CR-680 (P680) step 1: the pure curves of a procedural walk, so a flat marker sprite reads as moving and not as sliding. No Unity objects (testable): <see cref="Bob"/> is a hop synced to the walk speed
    /// (about 3.5 px at 1x zoom, 2 steps a second), <see cref="Tilt"/> leans into the heading (within +-4 degrees), <see cref="Squash"/> is a 3 percent squash on landing and stretch at the top of the hop,
    /// <see cref="Breathe"/> is the idle scale (1.0 to 1.02 over 2.4 s) and <see cref="CaravanRock"/> is the wagon's rocking tilt when no separate wheel layer exists.
    /// </summary>
    public static class MapUnitKinds
    {
        /// <summary>CR-726 (P726): the motion kind of a token: parked (arrived) units breathe (Idle); a cargo / convoy / caravan token rocks (Caravan); every squad token (Spear, Archer, Cavalry) walks (Walker).</summary>
        public static MapUnitKind For(string tokenKind, bool marching)
        {
            if (!marching) return MapUnitKind.Idle;
            string k = (tokenKind ?? string.Empty).ToLowerInvariant();
            return k.Contains("cargo") || k.Contains("convoy") || k.Contains("caravan") || k.Contains("wagon") ? MapUnitKind.Caravan : MapUnitKind.Walker;
        }
    }

    public static class MapUnitCurves
    {
        public const float StepsPerSecond = 2f, BobPxAt1x = 3.5f, MaxTiltDeg = 4f, SquashAmount = 0.03f, BreathAmount = 0.02f, BreathPeriod = 2.4f, CaravanRockDeg = 2.5f, IdleRockDeg = 0.8f;
        public const float DustInterval = 0.22f, DustLife = 0.9f;
        public const int DustPoolSize = 6;

        /// <summary>Hop height in px: |sin| with one hop per step, scaled by the speed (0 to 1) and the map zoom.</summary>
        public static float Bob(float t, float speed01, float zoom) => Mathf.Abs(Mathf.Sin(Mathf.PI * StepsPerSecond * t)) * BobPxAt1x * Mathf.Clamp01(speed01) * Mathf.Max(0.25f, zoom);

        /// <summary>Tilt in degrees: a lean into the heading (-1 left to 1 right) plus a one-per-second sway, scaled by the speed and never beyond +-4.</summary>
        public static float Tilt(float t, float headingX, float speed01)
        {
            float lean = Mathf.Clamp(headingX, -1f, 1f) * 2.5f, sway = 1.5f * Mathf.Sin(2f * Mathf.PI * (StepsPerSecond * 0.5f) * t);
            return Mathf.Clamp((lean + sway) * Mathf.Clamp01(speed01), -MaxTiltDeg, MaxTiltDeg);
        }

        /// <summary>Scale (x, y) of the walk: y stretches and x narrows at the top of the hop, the reverse on landing; volume is kept; never more than 3 percent.</summary>
        public static Vector2 Squash(float t, float speed01)
        {
            float s = (Mathf.Abs(Mathf.Sin(Mathf.PI * StepsPerSecond * t)) - 0.5f) * 2f * SquashAmount * Mathf.Clamp01(speed01);
            return new Vector2(1f - s, 1f + s);
        }

        /// <summary>Idle breathing scale: 1.0 to 1.02 over <see cref="BreathPeriod"/> seconds.</summary>
        public static float Breathe(float t, float phase = 0f) => 1f + BreathAmount * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * (t + phase) / BreathPeriod));

        /// <summary>A wagon without a separate wheel layer rocks: +-2.5 degrees at one rock a second when moving, +-0.8 when parked.</summary>
        public static float CaravanRock(float t, float speed01) => Mathf.Sin(2f * Mathf.PI * t) * Mathf.Lerp(IdleRockDeg, CaravanRockDeg, Mathf.Clamp01(speed01));

        /// <summary>CR-689: the escort walk sheet's frames per second from the march speed in plane units a second: one 8-frame cycle per <see cref="StridePlane"/> plane units, clamped to 4..16 fps (scale-free: the soldier size and the on-screen speed both follow the zoom).</summary>
        public static float EscortFps(float planeSpeedPerSecond, int frameCount) => Mathf.Clamp(planeSpeedPerSecond / StridePlane * Mathf.Max(1, frameCount), 4f, 16f);
        public const float StridePlane = 40f;

        /// <summary>The escort's frame index at time <paramref name="t"/>: the shared clock at <paramref name="fps"/>, each soldier two frames apart so they do not march in lock step; never negative.</summary>
        public static int EscortFrame(float t, float fps, int soldier, int frameCount)
        {
            int n = Mathf.Max(1, frameCount); int f = Mathf.FloorToInt(t * fps) + soldier * 2;
            return ((f % n) + n) % n;
        }

        /// <summary>CR-688: a route dot's alpha: 0.6 ahead of the unit (f >= u), fading to 0 over the 35 percent of the route behind it.</summary>
        public static float RouteDotAlpha(float f, float u) => f >= u ? 0.6f : 0.6f * Mathf.Clamp01(1f - (u - f) / 0.35f);

        /// <summary>Dust is drawn only while moving, under full motion, and not on the Low device tier.</summary>
        public static bool DustAllowed(bool moving, bool motionAllowed, bool lowTier) => moving && motionAllowed && !lowTier;
    }

    /// <summary>
    /// CR-680 (P680) step 1: the reusable component that gives a map marker (a march token, a convoy, a patrol, a raider) a procedural walk: hop-bob, heading tilt, squash / stretch, idle breathing, and a small
    /// pooled dust trail (6 puffs at most per unit, one soft sprite, none under Reduced Motion or on the Low tier). It never touches the marker's sprite. The owner keeps setting the unit's position each frame
    /// (it may overwrite it); this component adds its offset in LateUpdate and takes its own offset back first, so a static marker does not drift. It owns the unit's local scale and rotation (the mirror for
    /// a heading to the right is <see cref="FaceRight"/>). Reduced Motion: no offset, no tilt, no squash, no breathing, only the mirror.
    /// </summary>
    public sealed class MapUnitMotion : MonoBehaviour
    {
        public MapUnitKind Kind = MapUnitKind.Walker;
        public bool Moving;
        public float Speed01 = 1f, HeadingX, Zoom = 1f, Phase;
        public bool FaceRight;

        /// <summary>The unit's dust pool (owned by the map view, so it survives the redraws that rebuild the unit's object); null = no dust.</summary>
        public MapUnitDust Dust;

        private RectTransform _rt;
        private Vector2 _lastApplied, _lastBase, _lastOffset;
        private bool _hasApplied;

        /// <summary>The vertical offset (px, up) applied this frame: the unit's escorts hop with it (CR-726).</summary>
        public float CurrentBobPx => _lastOffset.y;

        private void Awake() { _rt = transform as RectTransform; }

        private void LateUpdate()
        {
            if (_rt == null) return;
            bool motion = MotionKit.Allowed;
            float t = Time.unscaledTime + Phase;
            // CR-726 (P726): the base position is STORED, not recomputed by subtracting the last offset: if the unit is still where this component put it (within 0.01 px: the RectTransform round-trips floats through its anchors),
            // the owner did not move it and the stored base stays the base; otherwise the owner wrote a new position and that IS the new base. This removes the drift the old "cur - lastOffset" arithmetic could collect.
            Vector2 cur = _rt.anchoredPosition;
            Vector2 basePos = _hasApplied && (cur - _lastApplied).sqrMagnitude < 0.0001f ? _lastBase : cur;
            float mirror = FaceRight ? -1f : 1f;
            if (!motion)
            {
                _rt.anchoredPosition = basePos; _lastApplied = basePos; _lastBase = basePos; _lastOffset = Vector2.zero; _hasApplied = true;
                _rt.localRotation = Quaternion.identity; _rt.localScale = new Vector3(mirror, 1f, 1f);
                return;
            }
            float speed = Moving ? Mathf.Clamp01(Speed01) : 0f;
            float bob = Kind == MapUnitKind.Walker ? MapUnitCurves.Bob(t, speed, Zoom) : Kind == MapUnitKind.Caravan ? MapUnitCurves.Bob(t, speed * 0.5f, Zoom) : 0f;
            float tilt = Kind == MapUnitKind.Caravan ? MapUnitCurves.CaravanRock(t, speed) : Kind == MapUnitKind.Walker ? MapUnitCurves.Tilt(t, HeadingX, speed) : 0f;
            Vector2 sq = Kind == MapUnitKind.Walker && Moving ? MapUnitCurves.Squash(t, speed) : Vector2.one;
            float breathe = Moving ? 1f : MapUnitCurves.Breathe(t, Phase);
            Vector2 offset = new Vector2(0f, bob);      // the marker layer uses -y for screen down: a hop is +y
            _rt.anchoredPosition = basePos + offset; _lastApplied = _rt.anchoredPosition; _lastBase = basePos; _lastOffset = offset; _hasApplied = true;
            _rt.localRotation = Quaternion.Euler(0f, 0f, tilt);
            _rt.localScale = new Vector3(mirror * sq.x * breathe, sq.y * breathe, 1f);
            if (Dust != null && Kind != MapUnitKind.Idle && MapUnitCurves.DustAllowed(Moving, motion, DeviceTiers.Current == DeviceTier.Low)) Dust.Emit(basePos + new Vector2(FaceRight ? -14f : 14f, 2f) * Mathf.Max(0.5f, Zoom), Zoom);
        }
    }

    /// <summary>
    /// CR-680: one unit's dust trail: at most <see cref="MapUnitCurves.DustPoolSize"/> pooled puffs of one soft sprite, reused oldest first. Owned by the map view and ticked by it every frame (<see cref="Fade"/>), so it
    /// survives the map's periodic redraws. Plain C# (it only creates Images under the parent it is given).
    /// </summary>
    public sealed class MapUnitDust
    {
        private readonly Image[] _puffs = new Image[MapUnitCurves.DustPoolSize];
        private readonly float[] _born = new float[MapUnitCurves.DustPoolSize];
        private readonly RectTransform _parent; private readonly Sprite _sprite; private readonly int _siblingIndex;
        private float _next; private int _nextPuff;

        public MapUnitDust(RectTransform parent, Sprite sprite, int siblingIndex) { _parent = parent; _sprite = sprite; _siblingIndex = siblingIndex; }

        public int LiveCount { get { int n = 0; for (int i = 0; i < _puffs.Length; i++) if (_puffs[i] != null && _puffs[i].enabled) n++; return n; } }

        /// <summary>Adds a puff at <paramref name="pos"/> (the parent's anchored coordinates) when the interval has passed.</summary>
        public void Emit(Vector2 pos, float zoom)
        {
            if (_parent == null || _sprite == null) return;
            float now = Time.unscaledTime; if (now < _next) return;
            _next = now + MapUnitCurves.DustInterval;
            int i = _nextPuff; _nextPuff = (_nextPuff + 1) % _puffs.Length;
            if (_puffs[i] == null) _puffs[i] = Make();
            Image p = _puffs[i]; if (p == null) return;
            var r = (RectTransform)p.transform; r.anchoredPosition = pos; r.sizeDelta = Vector2.one * 20f * Mathf.Max(0.5f, zoom);
            _born[i] = now; p.enabled = true; Color c = p.color; c.a = 0.38f; p.color = c;
        }

        private Image Make()
        {
            var go = new GameObject("Dust", typeof(RectTransform), typeof(Image)); go.transform.SetParent(_parent, false);
            go.transform.SetSiblingIndex(Mathf.Clamp(_siblingIndex, 0, _parent.childCount - 1));
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            Image im = go.GetComponent<Image>(); im.sprite = _sprite; im.color = new Color(0.78f, 0.7f, 0.55f, 0.38f); im.raycastTarget = false; im.enabled = false;
            return im;
        }

        /// <summary>Per frame: puffs grow, drift up and fade out; under Reduced Motion they are gone at once.</summary>
        public void Fade()
        {
            bool allowed = MotionKit.Allowed; float now = Time.unscaledTime;
            for (int i = 0; i < _puffs.Length; i++)
            {
                Image p = _puffs[i]; if (p == null || !p.enabled) continue;
                float k = (now - _born[i]) / MapUnitCurves.DustLife;
                if (k >= 1f || !allowed) { p.enabled = false; continue; }
                var r = (RectTransform)p.transform; float sz = r.sizeDelta.x; sz = Mathf.Max(sz, 20f) + 20f * 1.1f * Time.unscaledDeltaTime / MapUnitCurves.DustLife;
                r.sizeDelta = new Vector2(sz, sz); r.anchoredPosition += new Vector2(0f, 9f * Time.unscaledDeltaTime);
                Color c = p.color; c.a = 0.38f * (1f - k); p.color = c;
            }
        }

        public void Destroy() { for (int i = 0; i < _puffs.Length; i++) { if (_puffs[i] != null) Object.Destroy(_puffs[i].gameObject); _puffs[i] = null; } }
    }
}
