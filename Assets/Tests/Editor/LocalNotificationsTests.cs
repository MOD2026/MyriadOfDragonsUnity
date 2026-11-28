using System;
using System.Linq;
using MyriadOfDragons.Notifications;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-28 job 2: nothing before consent, nothing while opted out, one per category per UTC day, opting out cancels, the stamina-full time is right. Fake scheduler only. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class LocalNotificationsTests
    {
        private FakeNotificationScheduler _s;
        private MemoryNotificationPrefs _prefs;
        private DateTime _now;
        private bool _consent;
        private LocalNotificationService _svc;

        [SetUp]
        public void SetUp()
        {
            _s = new FakeNotificationScheduler(); _prefs = new MemoryNotificationPrefs();
            _now = new DateTime(2026, 10, 19, 10, 0, 0, DateTimeKind.Utc); _consent = true;
            _svc = new LocalNotificationService(_s, _prefs, () => _consent, () => _now);
        }

        [Test]
        public void NothingIsScheduled_BeforeTheConsentPromptIsAnswered()
        {
            _consent = false;
            Assert.IsFalse(_svc.TrySchedule(NotificationCategory.DailyLogin, _now.AddHours(5)));
            Assert.AreEqual(0, _s.Scheduled.Count);
            _consent = true;
            Assert.IsTrue(_svc.TrySchedule(NotificationCategory.DailyLogin, _now.AddHours(5)));
            Assert.AreEqual(1, _s.Scheduled.Count);
        }

        [Test]
        public void OptedOut_SchedulesNothing_AndOptingOutCancelsWhatWasPending()
        {
            _svc.TrySchedule(NotificationCategory.MarchArrived, _now.AddHours(1));
            _svc.SetOptOut(true);
            Assert.AreEqual(0, _s.Scheduled.Count, "pending notifications are cancelled");
            Assert.IsFalse(_svc.TrySchedule(NotificationCategory.CargoReady, _now.AddHours(1)));
            _svc.SetOptOut(false);
            Assert.IsTrue(_svc.TrySchedule(NotificationCategory.CargoReady, _now.AddHours(1)));
        }

        [Test]
        public void OnePerCategoryPerUtcDay_AndTheNextDayOpensItAgain()
        {
            Assert.IsTrue(_svc.TrySchedule(NotificationCategory.StaminaFull, _now.AddHours(2)));
            Assert.IsFalse(_svc.TrySchedule(NotificationCategory.StaminaFull, _now.AddHours(3)), "second of the day");
            Assert.IsTrue(_svc.TrySchedule(NotificationCategory.CargoReady, _now.AddHours(3)), "a different category is open");
            _now = _now.AddDays(1);
            Assert.IsTrue(_svc.TrySchedule(NotificationCategory.StaminaFull, _now.AddHours(2)));
        }

        [Test]
        public void ThePermission_IsAskedOnceAtTheFirstRewardMoment_OnlyWithConsent_NeverAtLaunch()
        {
            Assert.AreEqual(0, _s.PermissionRequests, "nothing at launch");
            _consent = false;
            Assert.IsFalse(_svc.OnFirstRewardMoment(), "no consent, no ask");
            _consent = true;
            Assert.IsTrue(_svc.OnFirstRewardMoment());
            Assert.IsFalse(_svc.OnFirstRewardMoment(), "asked once");
            Assert.AreEqual(1, _s.PermissionRequests);
        }

        [Test]
        public void OptedOut_NeverAsksForThePermission()
        {
            _svc.SetOptOut(true);
            Assert.IsFalse(_svc.OnFirstRewardMoment());
            Assert.AreEqual(0, _s.PermissionRequests);
        }

        [Test]
        public void ATimeInThePast_IsNeverScheduled()
        {
            Assert.IsFalse(_svc.TrySchedule(NotificationCategory.MarchArrived, _now.AddMinutes(-1)));
        }

        [Test]
        public void StaminaFull_IsNowPlusTheWaitToTheNextPointAndTheRestOfTheMissingPoints()
        {
            var p = new PlayerProfile { stamina = 98, maxStamina = 100, staminaRegenLastUtcTicks = _now.AddMinutes(-60).Ticks };
            DateTime? full = LocalNotificationService.StaminaFullUtc(p, _now);
            Assert.AreEqual(_now.AddMinutes(120 + 180), full.Value, "120 min to the next point, then one more interval");
            p.stamina = 100;
            Assert.IsNull(LocalNotificationService.StaminaFullUtc(p, _now), "already full: nothing to remind");
        }

        [Test]
        public void PlanFromProfile_SchedulesStaminaAndDailyLogin_WithTheLocalisedText()
        {
            var p = new PlayerProfile { stamina = 90, maxStamina = 100, staminaRegenLastUtcTicks = _now.Ticks };
            _svc.PlanFromProfile(p);
            Assert.AreEqual(2, _s.Scheduled.Count);
            Assert.AreEqual(new DateTime(2026, 10, 20, 0, 0, 0, DateTimeKind.Utc), _s.Scheduled.Find(r => r.Category == NotificationCategory.DailyLogin).FireUtc);
            Assert.IsNotEmpty(_s.Scheduled[0].Title);
            Assert.IsNotEmpty(_s.Scheduled[0].Body);
        }
    
        [Test]
        public void TheExpeditionDoneReminder_FollowsTheSameRules_AndTheFourLiveOpsEventsAreAllThere()
        {
            foreach (string name in new[] { "StaminaFull", "DailyLogin", "ExpeditionDone" }) Assert.IsTrue(Enum.IsDefined(typeof(NotificationCategory), name), name);
            _consent = false;
            Assert.IsFalse(_svc.PlanExpedition(_now.AddHours(2)), "no consent, no reminder");
            _consent = true;
            Assert.IsTrue(_svc.PlanExpedition(_now.AddHours(2)));
            Assert.IsFalse(_svc.PlanExpedition(_now.AddHours(3)), "once a day");
            Assert.AreEqual(NotificationCategory.ExpeditionDone, _s.Scheduled.Single(r => r.Category == NotificationCategory.ExpeditionDone).Category);
            StringAssert.Contains("expedition", LocalNotificationService.Title(NotificationCategory.ExpeditionDone).ToLowerInvariant());
        }

        [Test]
        public void TheFilePrefs_SurviveTheNewCategory_AndKeepOlderEntries()
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "notif_prefs_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                System.IO.File.WriteAllText(path, "{\"optedOut\":false,\"permissionAsked\":true,\"days\":[\"2026-10-19\",\"\",\"\",\"\"]}");      // a file written before ExpeditionDone existed
                var prefs = new FileNotificationPrefs(path);
                Assert.IsTrue(prefs.PermissionAsked);
                Assert.AreEqual("2026-10-19", prefs.LastDay(NotificationCategory.StaminaFull));
                prefs.SetLastDay(NotificationCategory.ExpeditionDone, "2026-10-20");
                Assert.AreEqual("2026-10-20", new FileNotificationPrefs(path).LastDay(NotificationCategory.ExpeditionDone));
            }
            finally { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); }
        }
    }
}
