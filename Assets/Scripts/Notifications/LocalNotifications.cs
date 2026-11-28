using System;
using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using UnityEngine;

namespace MyriadOfDragons.Notifications
{
    public enum NotificationCategory { StaminaFull, DailyLogin, MarchArrived, CargoReady, ExpeditionDone }

    public sealed class NotificationRequest
    {
        public NotificationCategory Category;
        public DateTime FireUtc;
        public string Title, Body;
    }

    /// <summary>The platform side: Android shows the notification at its time. Tests and the review build use <see cref="FakeNotificationScheduler"/>.</summary>
    public interface ILocalNotificationScheduler
    {
        void Schedule(NotificationRequest request);
        void Cancel(NotificationCategory category);
        /// <summary>Asks the OS for permission to post (Android 13+ POST_NOTIFICATIONS). Called once, after the player's first reward moment and only with consent.</summary>
        void RequestPermission();
    }

    public sealed class FakeNotificationScheduler : ILocalNotificationScheduler
    {
        public readonly List<NotificationRequest> Scheduled = new List<NotificationRequest>();
        public readonly List<NotificationCategory> Cancelled = new List<NotificationCategory>();
        public int PermissionRequests;
        public void RequestPermission() { PermissionRequests++; }
        public void Schedule(NotificationRequest request) { Scheduled.RemoveAll(r => r.Category == request.Category); Scheduled.Add(request); }
        public void Cancel(NotificationCategory category) { Cancelled.Add(category); Scheduled.RemoveAll(r => r.Category == category); }
    }

    /// <summary>The player's notification choice and the one-per-category-per-day record. Device-level, not part of the profile.</summary>
    public interface INotificationPrefs
    {
        bool OptedOut { get; set; }
        bool PermissionAsked { get; set; }
        string LastDay(NotificationCategory category);
        void SetLastDay(NotificationCategory category, string utcDay);
    }

    public sealed class MemoryNotificationPrefs : INotificationPrefs
    {
        private readonly Dictionary<NotificationCategory, string> _days = new Dictionary<NotificationCategory, string>();
        public bool OptedOut { get; set; }
        public bool PermissionAsked { get; set; }
        public string LastDay(NotificationCategory c) => _days.TryGetValue(c, out string d) ? d : null;
        public void SetLastDay(NotificationCategory c, string d) { _days[c] = d; }
    }

    public sealed class FileNotificationPrefs : INotificationPrefs
    {
        [Serializable] private class Data { public bool optedOut, permissionAsked; public string[] days = new string[8]; }
        private readonly string _path;
        private Data _d;
        public FileNotificationPrefs(string path = null) { _path = path ?? Path.Combine(Application.persistentDataPath, "notifications.json"); }
        private Data Load()
        {
            if (_d != null) return _d;
            try { _d = File.Exists(_path) ? JsonUtility.FromJson<Data>(File.ReadAllText(_path)) : null; } catch (Exception) { _d = null; }
            if (_d == null) _d = new Data();
            if (_d.days == null || _d.days.Length < 8) { var grown = new string[8]; if (_d.days != null) Array.Copy(_d.days, grown, _d.days.Length); _d.days = grown; }
            return _d;
        }
        private void Save() { try { File.WriteAllText(_path, JsonUtility.ToJson(_d)); } catch (Exception) { } }
        public bool OptedOut { get => Load().optedOut; set { Load().optedOut = value; Save(); } }
        public bool PermissionAsked { get => Load().permissionAsked; set { Load().permissionAsked = value; Save(); } }
        public string LastDay(NotificationCategory c) => Load().days[(int)c];
        public void SetLastDay(NotificationCategory c, string day) { Load().days[(int)c] = day; Save(); }
    }

    /// <summary>MT-28 job 2: local notifications behind the consent gate. Four categories (Stamina full, Daily Login available, march arrived, cargo ready). Nothing is scheduled before the player has answered the first-run consent prompt, nothing while they have opted out,
    /// and each category is scheduled at most once per UTC day. Turning notifications off cancels everything already scheduled. No network and no profile writes.</summary>
    public sealed class LocalNotificationService
    {
        private readonly ILocalNotificationScheduler _scheduler;
        private readonly INotificationPrefs _prefs;
        private readonly Func<bool> _consentAnswered;
        private readonly Func<DateTime> _now;

        public LocalNotificationService(ILocalNotificationScheduler scheduler, INotificationPrefs prefs, Func<bool> consentAnswered, Func<DateTime> now = null)
        {
            _scheduler = scheduler; _prefs = prefs; _consentAnswered = consentAnswered; _now = now ?? (() => DateTime.UtcNow);
        }

        public bool OptedOut => _prefs.OptedOut;

        /// <summary>Called when the player has just received a reward (a claim, a first win). Asks the OS for the notification permission ONCE, never at launch, never before the consent prompt is answered, never while opted out.</summary>
        public bool OnFirstRewardMoment()
        {
            if (_prefs.PermissionAsked || _prefs.OptedOut || _consentAnswered == null || !_consentAnswered()) return false;
            _prefs.PermissionAsked = true;
            _scheduler.RequestPermission();
            return true;
        }

        /// <summary>The opt-out toggle. Opting out cancels every pending notification.</summary>
        public void SetOptOut(bool optedOut)
        {
            if (_prefs.OptedOut == optedOut && !optedOut) return;      // already on: nothing to write
            _prefs.OptedOut = optedOut;
            if (!optedOut) return;
            foreach (NotificationCategory c in Enum.GetValues(typeof(NotificationCategory))) _scheduler.Cancel(c);
        }

        /// <summary>Schedules one category for a future UTC time. False (nothing scheduled) before consent, while opted out, for a time already past, or when the category was already scheduled today.</summary>
        public bool TrySchedule(NotificationCategory category, DateTime fireUtc)
        {
            DateTime now = _now();
            if (_consentAnswered == null || !_consentAnswered() || _prefs.OptedOut || fireUtc <= now) return false;
            string day = now.ToString("yyyy-MM-dd");
            if (_prefs.LastDay(category) == day) return false;
            _scheduler.Schedule(new NotificationRequest { Category = category, FireUtc = fireUtc, Title = Title(category), Body = Body(category) });
            _prefs.SetLastDay(category, day);
            return true;
        }

        /// <summary>Called when the app goes to the background: plans the two notifications the game itself can time (Stamina full, Daily Login available).</summary>
        public void PlanFromProfile(PlayerProfile profile)
        {
            DateTime now = _now();
            DateTime? full = StaminaFullUtc(profile, now);
            if (full.HasValue) TrySchedule(NotificationCategory.StaminaFull, full.Value);
            TrySchedule(NotificationCategory.DailyLogin, NextDailyLoginUtc(now));
        }

        /// <summary>When the stamina is full again, or null when it already is (or the profile is missing).</summary>
        public static DateTime? StaminaFullUtc(PlayerProfile p, DateTime now)
        {
            if (p == null || p.maxStamina <= 0 || p.stamina >= p.maxStamina) return null;
            double toNext = MyriadOfDragons.Economy.StaminaRegen.SecondsToNext(p, now);
            if (toNext < 0) toNext = MyriadOfDragons.Economy.StaminaRegen.IntervalMinutes * 60.0;      // the regeneration clock has not started: a full interval
            int remaining = p.maxStamina - p.stamina;
            return now.AddSeconds(toNext + (remaining - 1) * MyriadOfDragons.Economy.StaminaRegen.IntervalMinutes * 60.0);
        }

        public static DateTime NextDailyLoginUtc(DateTime now) => now.Date.AddDays(1);

        /// <summary>The expedition-done reminder for a run that finishes at <paramref name="readyUtc"/> (same consent, opt-out and once-a-day rules). The client has no timed expedition yet, so nothing calls this until one exists; the event is ready for it.</summary>
        public bool PlanExpedition(DateTime readyUtc) => TrySchedule(NotificationCategory.ExpeditionDone, readyUtc);

        /// <summary>MT-86: the Tavern missions are the game's timed expeditions. Given how many milliseconds each running mission still has (the server clock's own remaining time, so a wrong device clock does not move it), the reminder is set for the first one to finish. A mission already past is ignored.</summary>
        public bool PlanMissions(IEnumerable<long> remainingMs)
        {
            long soonest = long.MaxValue;
            if (remainingMs != null) foreach (long ms in remainingMs) if (ms > 0 && ms < soonest) soonest = ms;
            return soonest == long.MaxValue ? false : PlanExpedition(_now().AddMilliseconds(soonest));
        }

        public static string Title(NotificationCategory c)
        {
            switch (c)
            {
                case NotificationCategory.StaminaFull: return StringTable.T("notifications.stamina_title", "Stamina is full");
                case NotificationCategory.DailyLogin: return StringTable.T("notifications.daily_title", "Daily login is ready");
                case NotificationCategory.MarchArrived: return StringTable.T("notifications.march_title", "Your march has arrived");
                case NotificationCategory.ExpeditionDone: return StringTable.T("notifications.expedition_title", "Your expedition is done");
                default: return StringTable.T("notifications.cargo_title", "Your cargo is ready");
            }
        }

        public static string Body(NotificationCategory c)
        {
            switch (c)
            {
                case NotificationCategory.StaminaFull: return StringTable.T("notifications.stamina_body", "Your Stamina has refilled. Time to ride out.");
                case NotificationCategory.DailyLogin: return StringTable.T("notifications.daily_body", "Today's login reward is waiting.");
                case NotificationCategory.MarchArrived: return StringTable.T("notifications.march_body", "Your march reached its destination. Claim what it found.");
                case NotificationCategory.ExpeditionDone: return StringTable.T("notifications.expedition_body", "Your expedition has finished. Come back for the rewards.");
                default: return StringTable.T("notifications.cargo_body", "Your cargo has arrived and can be collected.");
            }
        }
    }

    /// <summary>When the app goes to the background, plans the notifications the game can time itself.</summary>
    public sealed class NotificationPauseHook : MonoBehaviour
    {
        private void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            try { LocalNotificationServices.Current.PlanFromProfile(MyriadOfDragons.Data.SaveManager.SaveData); } catch (Exception) { }
        }
    }

    /// <summary>The one service the game uses. Review builds and the editor use the fake scheduler; an Android player build uses the platform adapter once the Unity Mobile Notifications package (com.unity.mobile.notifications) is added and MOD_MOBILE_NOTIFICATIONS is defined.</summary>
    public static class LocalNotificationServices
    {
        private static LocalNotificationService _current;
        public static LocalNotificationService Current => _current ?? (_current = new LocalNotificationService(CreateScheduler(), new FileNotificationPrefs(), () => !MyriadOfDragons.Account.ConsentGate.NeedsPromptNow));
        public static void SetForTests(LocalNotificationService s) { _current = s; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InstallPauseHook()
        {
            if (!Application.isPlaying || UnityEngine.Object.FindObjectOfType<NotificationPauseHook>() != null) return;
            var go = new GameObject("NotificationPauseHook") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<NotificationPauseHook>();
        }

        private static ILocalNotificationScheduler CreateScheduler()
        {
#if UNITY_ANDROID && MOD_MOBILE_NOTIFICATIONS && !UNITY_EDITOR
            return new AndroidNotificationScheduler();
#else
            return new FakeNotificationScheduler();
#endif
        }
    }

#if UNITY_ANDROID && MOD_MOBILE_NOTIFICATIONS && !UNITY_EDITOR
    /// <summary>Android adapter over Unity.Notifications.Android. One channel, one notification per category (the category index is the notification id, so scheduling again replaces it).</summary>
    public sealed class AndroidNotificationScheduler : ILocalNotificationScheduler
    {
        private const string Channel = "myriad_reminders";
        public AndroidNotificationScheduler()
        {
            Unity.Notifications.Android.AndroidNotificationCenter.RegisterNotificationChannel(new Unity.Notifications.Android.AndroidNotificationChannel
            { Id = Channel, Name = "Reminders", Importance = Unity.Notifications.Android.Importance.Default, Description = "Stamina, daily login, marches and cargo" });
        }
        public void Schedule(NotificationRequest r)
        {
            var notification = new Unity.Notifications.Android.AndroidNotification(r.Title, r.Body, r.FireUtc.ToLocalTime())
            {
                SmallIcon = "ic_stat_notify"
            };
            Unity.Notifications.Android.AndroidNotificationCenter.SendNotificationWithExplicitID(notification, Channel, (int)r.Category + 1);
        }
        public void Cancel(NotificationCategory c) { Unity.Notifications.Android.AndroidNotificationCenter.CancelScheduledNotification((int)c + 1); }
        public void RequestPermission()
        {
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission("android.permission.POST_NOTIFICATIONS")) UnityEngine.Android.Permission.RequestUserPermission("android.permission.POST_NOTIFICATIONS");
        }
    }
#endif
}
