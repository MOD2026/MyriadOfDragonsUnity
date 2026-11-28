using MyriadOfDragons.Save;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Reads/writes player settings on the live profile and applies global side effects (audio, motion).</summary>
    public static class PlayerSettingsService
    {
        public static bool GetAudioEnabled(PlayerProfile profile) =>
            profile == null || profile.settingsAudioEnabled;

        public static bool GetNotificationsEnabled(PlayerProfile profile) =>
            profile == null || profile.settingsNotificationsEnabled;

        public static bool GetReduceMotionEnabled(PlayerProfile profile) =>
            profile != null && profile.settingsReduceMotionEnabled;

        public static string GetPreferredLanguageCode(PlayerProfile profile) =>
            PlayerSettingsCatalog.NormalizeLanguageCode(
                profile?.preferredLanguageCode ?? PlayerSettingsCatalog.DefaultLanguageCode);

        public static string GetPreferredLanguageDisplayName(PlayerProfile profile)
        {
            string code = GetPreferredLanguageCode(profile);
            return PlayerSettingsCatalog.TryGetDisplayName(code, out string displayName)
                ? displayName
                : code;
        }

        public static void SetAudioEnabled(PlayerProfile profile, bool enabled)
        {
            if (profile == null) return;
            profile.settingsAudioEnabled = enabled;
            ApplyAudioGlobally(enabled);
        }

        public static void SetNotificationsEnabled(PlayerProfile profile, bool enabled)
        {
            if (profile == null) return;
            profile.settingsNotificationsEnabled = enabled;
            SyncNotificationChoice(enabled);
        }

        /// <summary>MT-86: the one Notifications switch in Settings is also the local-notification opt-in. Off cancels everything scheduled and schedules nothing more; on allows scheduling again. The OS permission is not asked here: it is asked once, after the first reward moment.</summary>
        public static void SyncNotificationChoice(bool enabled)
        {
            try { MyriadOfDragons.Notifications.LocalNotificationServices.Current.SetOptOut(!enabled); } catch (System.Exception) { }
        }

        public static void SetReduceMotionEnabled(PlayerProfile profile, bool enabled)
        {
            if (profile == null) return;
            profile.settingsReduceMotionEnabled = enabled;
            ApplyReduceMotionGlobally(enabled);
        }

        public static void SetPreferredLanguageCode(PlayerProfile profile, string languageCode)
        {
            if (profile == null) return;
            string normalized = PlayerSettingsCatalog.NormalizeLanguageCode(languageCode);
            if (profile.preferredLanguageCode == normalized) return;

            profile.preferredLanguageCode = normalized;
            RealtimeTranslationPreferences.NotifyLanguageChanged(normalized);
        }

        public static void CyclePreferredLanguage(PlayerProfile profile)
        {
            if (profile == null) return;
            SetPreferredLanguageCode(profile, PlayerSettingsCatalog.GetNextLanguageCode(profile.preferredLanguageCode));
        }

        public static void ApplyFromProfile(PlayerProfile profile)
        {
            ApplyAudioGlobally(GetAudioEnabled(profile));
            ApplyReduceMotionGlobally(GetReduceMotionEnabled(profile));
            SyncNotificationChoice(GetNotificationsEnabled(profile));
        }

        public static void ApplyAudioGlobally(bool enabled)
        {
            AudioListener.volume = enabled ? 1f : 0f;
            // Shared BGM ownership layer (docs: GUI TASK - shared background-music ownership): the
            // one live music AudioSource (GameBootstrap's _musicSource) is muted/unmuted at the
            // source too, not just via the listener, so a per-source assertion (or a future
            // per-track mix) reflects this setting immediately without waiting for the screen that
            // owns the source to reload.
            if (GameBootstrap.Instance != null) GameBootstrap.Instance.SetMusicMuted(!enabled);
        }

        public static void ApplyReduceMotionGlobally(bool enabled)
        {
            MotionPolicy.ReduceMotion = enabled;
        }

        public static bool Persist(PlayerProfile profile)
        {
            if (profile == null) return false;
            return SaveSystem.Save(profile);
        }
    }
}
