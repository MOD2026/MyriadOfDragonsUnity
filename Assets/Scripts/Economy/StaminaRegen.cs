using System;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.Economy
{
    /// <summary>CR-218 (owner order 2026-10-18, AD-50): stamina regenerates +1 per 180 minutes, only below the cap, never above it, and accrues offline. Plain methods; the profile's
    /// <c>staminaRegenLastUtcTicks</c> is the clock (0 = start now). Whole intervals only: the remainder of a partly elapsed interval is kept.</summary>
    public static class StaminaRegen
    {
        public const int IntervalMinutes = 180;
        public static readonly long IntervalTicks = TimeSpan.FromMinutes(IntervalMinutes).Ticks;
        public static int EffectiveMaxStamina(PlayerProfile profile) => profile == null ? 0 : Math.Max(0, profile.maxStamina + MyriadOfDragons.Empire.AcademyResearchSandbox.StaminaCapBonus(profile.research));

        /// <summary>Grants floor(elapsed / 180 min) points up to the cap and moves the clock by whole intervals. Returns the points granted. At or above the cap the clock is parked at now (no banking).</summary>
        public static int Apply(PlayerProfile profile, DateTime utcNow)
        {
            int maxStamina = EffectiveMaxStamina(profile);
            if (profile == null || maxStamina <= 0) return 0;
            long now = utcNow.Ticks;
            if (profile.stamina >= maxStamina) { profile.staminaRegenLastUtcTicks = now; return 0; }
            if (profile.staminaRegenLastUtcTicks <= 0 || profile.staminaRegenLastUtcTicks > now) { profile.staminaRegenLastUtcTicks = now; return 0; }
            long intervals = (now - profile.staminaRegenLastUtcTicks) / IntervalTicks;
            if (intervals <= 0) return 0;
            int grant = (int)Math.Min(intervals, maxStamina - profile.stamina);
            profile.stamina += grant;
            profile.staminaRegenLastUtcTicks = profile.stamina >= maxStamina ? now : profile.staminaRegenLastUtcTicks + intervals * IntervalTicks;
            return grant;
        }

        /// <summary>Seconds until the next point, or -1 when full / the clock has not started.</summary>
        public static double SecondsToNext(PlayerProfile profile, DateTime utcNow)
        {
            if (profile == null || profile.stamina >= EffectiveMaxStamina(profile) || profile.staminaRegenLastUtcTicks <= 0) return -1;
            long left = IntervalTicks - (utcNow.Ticks - profile.staminaRegenLastUtcTicks) % IntervalTicks;
            return TimeSpan.FromTicks(left).TotalSeconds;
        }

        /// <summary>"2:41" (h:mm) for the pill; empty when there is nothing to wait for.</summary>
        public static string NextLabel(PlayerProfile profile, DateTime utcNow)
        {
            double s = SecondsToNext(profile, utcNow);
            if (s < 0) return string.Empty;
            int m = (int)Math.Ceiling(s / 60.0);
            return (m / 60) + ":" + (m % 60).ToString("00");
        }
    }

    /// <summary>The runtime tick: applies the regeneration on start, on resume / focus and once a minute, and saves when points were granted.</summary>
    public sealed class StaminaRegenDriver : UnityEngine.MonoBehaviour
    {
        private float _next;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var go = new UnityEngine.GameObject("StaminaRegenDriver");
            DontDestroyOnLoad(go);
            go.AddComponent<StaminaRegenDriver>();
        }

        private static void Tick()
        {
            PlayerProfile p = MyriadOfDragons.Data.SaveManager.SaveData;
            if (p != null && StaminaRegen.Apply(p, DateTime.UtcNow) > 0) MyriadOfDragons.Data.SaveManager.Save();
        }

        private void OnApplicationFocus(bool focus) { if (focus) Tick(); }
        private void OnApplicationPause(bool paused) { if (!paused) Tick(); }
        private void Update() { if (UnityEngine.Time.unscaledTime >= _next) { _next = UnityEngine.Time.unscaledTime + 60f; Tick(); } }
    }
}
