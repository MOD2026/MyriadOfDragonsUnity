using System;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-490: the Lady's 3D settings (Resources/Config/avatar_lady.json): the baked prefab, the two state names, the greet length, and where the staff goes on the hand at bake time. A missing or broken file gives the defaults below.</summary>
    [Serializable]
    public sealed class AvatarLadyConfig
    {
        public const string Resource = "Config/avatar_lady";
        public string prefab = "Baked3D/Avatar/Lady_body_rigged", idleClip = "Idle", greetClip = "Greet", castClip = "Cast", handBone = "mixamorig:RightHand";
        public float greetSeconds = 3f, staffScale = 1f, fov = 22f, height = 1.8f;
        public Vector3 staffLocalPos = Vector3.zero, staffLocalEuler = Vector3.zero;

        public static AvatarLadyConfig Parse(string json)
        {
            AvatarLadyConfig c = null;
            if (!string.IsNullOrEmpty(json)) { try { c = JsonUtility.FromJson<AvatarLadyConfig>(json); } catch (Exception) { c = null; } }
            if (c == null) c = new AvatarLadyConfig();
            if (string.IsNullOrEmpty(c.prefab)) c.prefab = "Baked3D/Avatar/Lady_body_rigged";
            if (string.IsNullOrEmpty(c.idleClip)) c.idleClip = "Idle";
            if (string.IsNullOrEmpty(c.greetClip)) c.greetClip = "Greet";
            if (string.IsNullOrEmpty(c.castClip)) c.castClip = "Cast";
            if (string.IsNullOrEmpty(c.handBone)) c.handBone = "mixamorig:RightHand";
            c.greetSeconds = Mathf.Clamp(c.greetSeconds, 0.5f, 20f); c.staffScale = Mathf.Max(0.01f, c.staffScale); c.fov = Mathf.Clamp(c.fov, 8f, 60f); c.height = Mathf.Max(0.1f, c.height);
            return c;
        }

        private static AvatarLadyConfig _current;
        /// <summary>Tests only: use this config instead of the shipped file (undo with <see cref="ResetForTests"/>).</summary>
        public static void UseForTests(AvatarLadyConfig c) { _current = c; }
        public static void ResetForTests() { _current = null; }
        public static AvatarLadyConfig Current { get { if (_current == null) { TextAsset ta = Resources.Load<TextAsset>(Resource); _current = Parse(ta != null ? ta.text : null); } return _current; } }
    }

    public enum LadyState { Idle, Greet, Cast }

    /// <summary>
    /// CR-490: what the Lady does, as a plain state machine. She idles in a loop; when the Avatar screen opens she greets once and returns to Idle; under Reduced Motion she stays in the idle pose only (frozen, never a greet).
    /// The stage asks <see cref="TakeClip"/> each frame: it returns a clip name only when the clip to play changed.
    /// </summary>
    public sealed class LadyAvatarPlayer
    {
        public LadyState State { get; private set; } = LadyState.Idle;
        public bool Frozen { get; private set; }
        public float GreetElapsed { get; private set; }
        public int CastCount { get; private set; }
        private readonly AvatarLadyConfig _cfg; private readonly System.Random _random; private bool _dirty = true;
        private float _idleVarietyRemaining = -1f, _lastTap = float.NegativeInfinity; private bool _tapOccurred;

        public LadyAvatarPlayer(AvatarLadyConfig cfg, int seed = 0) { _cfg = cfg ?? new AvatarLadyConfig(); _random = new System.Random(seed); }

        public string CurrentClip => State == LadyState.Greet ? _cfg.greetClip : State == LadyState.Cast ? _cfg.castClip : _cfg.idleClip;

        /// <summary>The screen opened (or the Lady was chosen): greet once, or hold the idle pose when motion is reduced.</summary>
        public void OnScreenOpen(bool reduceMotion)
        {
            Frozen = reduceMotion; GreetElapsed = 0f; _idleVarietyRemaining = -1f; _tapOccurred = false; _lastTap = float.NegativeInfinity;
            State = LadyState.Idle;
            _dirty = true;
        }

        public void Tick(float dt)
        {
            if (Frozen || dt <= 0f) return;
            if (State == LadyState.Greet)
            {
                GreetElapsed += dt;
                if (GreetElapsed >= _cfg.greetSeconds)
                { State = LadyState.Idle; GreetElapsed = 0f; _idleVarietyRemaining = NextIdleDelay(); _dirty = true; }
                return;
            }
            if (State == LadyState.Cast)
            {
                GreetElapsed += dt;
                if (GreetElapsed >= 1.2f)
                { State = LadyState.Idle; GreetElapsed = 0f; _idleVarietyRemaining = NextIdleDelay(); _dirty = true; }
                return;
            }
            if (State == LadyState.Idle && !_tapOccurred && _idleVarietyRemaining >= 0f)
            {
                _idleVarietyRemaining -= dt;
                if (_idleVarietyRemaining <= 0f && _random.NextDouble() < 0.15)
                { State = LadyState.Cast; GreetElapsed = 0f; _idleVarietyRemaining = -1f; CastCount++; _dirty = true; }
                else if (_idleVarietyRemaining <= 0f) _idleVarietyRemaining = NextIdleDelay();
            }
        }

        private float NextIdleDelay() => 5f + (float)_random.NextDouble() * 3f;

        /// <summary>Attempts one user-triggered cast; the old greeting is no longer used on the Avatar screen.</summary>
        public bool OnTap(float now)
        {
            if (Frozen || State == LadyState.Cast || now - _lastTap < 6f) return false;
            _lastTap = now; _tapOccurred = true; return RequestCast(now);
        }

        public bool RequestCast(float now)
        {
            if (Frozen || State == LadyState.Cast) return false;
            State = LadyState.Cast; GreetElapsed = 0f; _idleVarietyRemaining = -1f; CastCount++; _dirty = true; return true;
        }

        /// <summary>The clip to start now, or null when nothing changed since the last call.</summary>
        public string TakeClip() { if (!_dirty) return null; _dirty = false; return CurrentClip; }
    }
}
