using System;
using System.Linq;
using MyriadOfDragons.Notifications;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-86 item 2: the Settings Notifications switch is the local-notification opt-in, the OS permission comes after the first reward and only once, and the timed expedition (a running Tavern mission) gets its reminder. Fake scheduler only. Compile-checked only; NOT RUN (Unity freeze).</summary>
    public class NotificationsWiringTests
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
            _now = new DateTime(2026, 10, 21, 10, 0, 0, DateTimeKind.Utc); _consent = true;
            _svc = new LocalNotificationService(_s, _prefs, () => _consent, () => _now);
            LocalNotificationServices.SetForTests(_svc);
        }

        [TearDown] public void TearDown() { LocalNotificationServices.SetForTests(null); }

        [Test]
        public void TheSettingsSwitchOff_OptsOut_CancelsEverything_AndSchedulesNothingMore()
        {
            _svc.TrySchedule(NotificationCategory.DailyLogin, _now.AddHours(5));
            var profile = new PlayerProfile();

            PlayerSettingsService.SetNotificationsEnabled(profile, false);

            Assert.IsTrue(_svc.OptedOut);
            Assert.AreEqual(0, _s.Scheduled.Count, "what was pending is gone");
            foreach (NotificationCategory c in Enum.GetValues(typeof(NotificationCategory))) CollectionAssert.Contains(_s.Cancelled, c);
            Assert.IsFalse(_svc.TrySchedule(NotificationCategory.StaminaFull, _now.AddHours(2)));
        }

        [Test]
        public void TheSettingsSwitchBackOn_AllowsSchedulingAgain()
        {
            var profile = new PlayerProfile();
            PlayerSettingsService.SetNotificationsEnabled(profile, false);
            PlayerSettingsService.SetNotificationsEnabled(profile, true);
            Assert.IsFalse(_svc.OptedOut);
            Assert.IsTrue(_svc.TrySchedule(NotificationCategory.StaminaFull, _now.AddHours(2)));
        }

        [Test]
        public void ApplyFromProfile_FollowsTheSavedChoice_OnTheNextLaunch()
        {
            var profile = new PlayerProfile { settingsNotificationsEnabled = false };
            PlayerSettingsService.ApplyFromProfile(profile);
            Assert.IsTrue(_svc.OptedOut, "a player who switched them off stays opted out after a restart");
        }

        [Test]
        public void TheOsPermission_IsNotAskedAtLaunch_OnlyAfterTheFirstRewardMoment_AndOnce()
        {
            Assert.AreEqual(0, _s.PermissionRequests, "building the service asks nothing");
            Assert.IsTrue(_svc.OnFirstRewardMoment());
            Assert.IsFalse(_svc.OnFirstRewardMoment());
            Assert.AreEqual(1, _s.PermissionRequests);
        }

        [Test]
        public void TheOsPermission_IsNotAskedBeforeConsent_OrWhileOptedOut()
        {
            _consent = false;
            Assert.IsFalse(_svc.OnFirstRewardMoment());
            _consent = true;
            _svc.SetOptOut(true);
            Assert.IsFalse(_svc.OnFirstRewardMoment());
            Assert.AreEqual(0, _s.PermissionRequests);
        }

        [Test]
        public void TheGameItselfOnlySchedules_StaminaFull_AndTheDailyReward()
        {
            var p = new PlayerProfile { stamina = 10, maxStamina = 100 };
            _svc.PlanFromProfile(p);
            var categories = _s.Scheduled.Select(r => r.Category).Distinct().ToList();
            CollectionAssert.IsSubsetOf(categories, new[] { NotificationCategory.StaminaFull, NotificationCategory.DailyLogin });
            CollectionAssert.Contains(categories, NotificationCategory.DailyLogin);
        }

        [Test]
        public void ARunningMission_SchedulesTheExpeditionReminder_ForTheFirstOneToFinish()
        {
            Assert.IsTrue(_svc.PlanMissions(new long[] { 90 * 60 * 1000L, 30 * 60 * 1000L, 3 * 60 * 60 * 1000L }));
            NotificationRequest r = _s.Scheduled.Single(x => x.Category == NotificationCategory.ExpeditionDone);
            Assert.AreEqual(_now.AddMinutes(30), r.FireUtc);
        }

        [Test]
        public void AMissionAlreadyDone_OrNoMissions_ScheduleNothing()
        {
            Assert.IsFalse(_svc.PlanMissions(new long[] { 0L, -5000L }));
            Assert.IsFalse(_svc.PlanMissions(new long[0]));
            Assert.IsFalse(_svc.PlanMissions(null));
            Assert.AreEqual(0, _s.Scheduled.Count);
        }

        [Test]
        public void TheExpeditionReminder_FollowsTheSameRules_NoConsentNoOptOutOnceADay()
        {
            _consent = false;
            Assert.IsFalse(_svc.PlanMissions(new long[] { 60000L }));
            _consent = true;
            Assert.IsTrue(_svc.PlanMissions(new long[] { 60000L }));
            Assert.IsFalse(_svc.PlanMissions(new long[] { 120000L }), "once a day per category");
            _svc.SetOptOut(true);
            Assert.AreEqual(0, _s.Scheduled.Count);
        }

        [Test]
        public void EveryReminderHasAPlainTitleAndBody()
        {
            foreach (NotificationCategory c in new[] { NotificationCategory.StaminaFull, NotificationCategory.DailyLogin, NotificationCategory.ExpeditionDone })
            {
                Assert.IsNotEmpty(LocalNotificationService.Title(c));
                Assert.IsNotEmpty(LocalNotificationService.Body(c));
            }
        }
    }
}
