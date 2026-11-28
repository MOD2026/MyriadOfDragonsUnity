using System;
using System.IO;
using System.Linq;
using MyriadOfDragons.Season;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-50: the live-ops calendar for weeks 1 and 2 (and the later weeks' titles) from Resources/Config/live_events.json: which event runs, which is next, the countdown through ServerClock, and a real "Next event" line at every moment. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class LiveEventsTests
    {
        private static DateTime Start => LiveEvents.SeasonStart(LiveEvents.Config());
        private static DateTime Day(double d) => Start.AddDays(d);

        [SetUp] public void SetUp() { LiveEvents.SetConfigForTests(null); ServerClock.ResetForTests(); }
        [TearDown] public void TearDown() { LiveEvents.SetConfigForTests(null); ServerClock.ResetForTests(); }

        [Test]
        public void TheShippedCalendar_HasWeek1AndWeek2_WithBattlePassS1_AndEveryEventHasSixLanguageStrings()
        {
            LiveEventsConfig c = LiveEvents.Config();
            string[] ids = c.events.Select(e => e.id).ToArray();
            CollectionAssert.IsSubsetOf(new[] { "battle_pass_s1", "chapter_onboarding", "memory_expedition_week" }, ids);
            Assert.AreEqual(0, c.events.First(e => e.id == "chapter_onboarding").startDay, "week 1");
            Assert.AreEqual(7, c.events.First(e => e.id == "memory_expedition_week").startDay, "week 2");
            Assert.IsTrue(c.events.First(e => e.id == "battle_pass_s1").isPass);
            Assert.AreEqual(BattlePassOpenValues.SeasonLengthDays, c.events.First(e => e.id == "battle_pass_s1").durationDays, "the pass window is the locked 28-day season");
            string dir = Path.Combine(Application.dataPath, "Resources", "Localization");
            foreach (string lang in new[] { "en", "ja", "ko", "pt-BR", "es-419", "de" })
            {
                string text = File.ReadAllText(Path.Combine(dir, lang + ".json"));
                foreach (LiveEventDef e in c.events)
                {
                    StringAssert.Contains("\"" + e.titleKey + "\"", text, lang + " " + e.id);
                    if (!string.IsNullOrEmpty(e.subtitleKey)) StringAssert.Contains("\"" + e.subtitleKey + "\"", text, lang + " " + e.id);
                }
            }
        }

        [Test]
        public void EveryGrant_StaysInsideThePlanCaps_AndTheDataCarriesNoGemsOrPermits()
        {
            foreach (LiveEventDef e in LiveEvents.Config().events)
            {
                Assert.LessOrEqual(e.gold, LiveEvents.GoldGrantCap, e.id + " gold: at most 2 percent of 860");
                Assert.LessOrEqual(e.materials, LiveEvents.MaterialsGrantCap, e.id + " materials: at most 5 percent of 160");
            }
            string raw = Resources.Load<TextAsset>(LiveEvents.ConfigResource).text.ToLowerInvariant();
            StringAssert.DoesNotContain("gem", raw);
            StringAssert.DoesNotContain("permit", raw);
        }

        [Test]
        public void BeforeTheSeasonStarts_NothingRuns_AndTheNextEventIsTheFirstWithACountdown()
        {
            DateTime now = Day(-2.5);
            Assert.IsNull(LiveEvents.Current(now));
            Assert.AreEqual("chapter_onboarding", LiveEvents.Next(now).id);
            Assert.IsFalse(LiveEvents.TryCurrent(now, out _, out _));
            Assert.AreEqual("Next event: Chapter Onboarding in 2d 12h", LiveEvents.NextEventLine(now));
        }

        [Test]
        public void InWeek1_TheOnboardingEventIsFeatured_AndWeek2IsNext()
        {
            DateTime now = Day(3);
            Assert.AreEqual("chapter_onboarding", LiveEvents.Current(now).id, "a dated event is featured over the pass window");
            Assert.AreEqual("memory_expedition_week", LiveEvents.Next(now).id);
            Assert.IsTrue(LiveEvents.TryCurrent(now, out string name, out string cd));
            Assert.AreEqual("Chapter Onboarding", name);
            Assert.AreEqual("Ends in 4d 0h", cd);
        }

        [Test]
        public void InWeek2_MemoryExpeditionRuns_AndTheBoundaryIsExclusive()
        {
            Assert.AreEqual("chapter_onboarding", LiveEvents.Current(Day(7).AddSeconds(-1)).id);
            Assert.AreEqual("memory_expedition_week", LiveEvents.Current(Day(7)).id, "the new event starts exactly at its start");
            Assert.AreEqual("frontier_outer_mid", LiveEvents.Next(Day(8)).id);
        }

        [Test]
        public void WhenOnlyThePassWindowRuns_ItIsFeatured_AndTheNextLineIsStillReal()
        {
            string json = "{\"seasonStartUtc\":\"2026-11-02T00:00:00Z\",\"events\":[{\"id\":\"p\",\"titleKey\":\"events.live.battle_pass_s1.title\",\"title\":\"Battle Pass Season 1\",\"startDay\":0,\"durationDays\":28,\"isPass\":true}]}";
            LiveEvents.SetConfigForTests(json);
            Assert.AreEqual("p", LiveEvents.Current(Day(10)).id);
            Assert.IsNull(LiveEvents.Next(Day(10)), "the pass window is never the next event");
            StringAssert.StartsWith("Next event:", LiveEvents.NextEventLine(Day(10)));
        }

        [Test]
        public void TheNextEventLine_IsNeverEmpty_AtAnyTimeOfTheCalendar()
        {
            for (int d = -10; d < 120; d += 3)
            {
                string line = LiveEvents.NextEventLine(Day(d));
                Assert.IsFalse(string.IsNullOrWhiteSpace(line), "day " + d);
                StringAssert.StartsWith("Next event:", line, "day " + d);
                Assert.IsTrue(OfflineRetryState.IsClean(line), "no banned wording, day " + d);
            }
        }

        [Test]
        public void Countdown_FormatsDaysHoursMinutes_NeverBelowOneMinute()
        {
            Assert.AreEqual("3d 4h", LiveEvents.FormatSpan(new TimeSpan(3, 4, 30, 0)));
            Assert.AreEqual("4h 12m", LiveEvents.FormatSpan(new TimeSpan(0, 4, 12, 40)));
            Assert.AreEqual("12m", LiveEvents.FormatSpan(TimeSpan.FromMinutes(12)));
            Assert.AreEqual("1m", LiveEvents.FormatSpan(TimeSpan.FromSeconds(5)));
        }

        [Test]
        public void TheScreenClock_FollowsTheServer_NotTheDeviceClock()
        {
            DateTime device = Day(3);      // the device says week 1
            ServerClock.SetDeviceClockForTests(() => device);
            ServerClock.Learn(new DateTimeOffset(Day(8), TimeSpan.Zero).ToUnixTimeMilliseconds());      // the server says week 2
            Assert.AreEqual("memory_expedition_week", LiveEvents.Current(ServerClock.UtcNow).id);
        }

        [Test]
        public void TheEventsScreen_BuildsWithTheCalendar_AndShowsTheCurrentEventAndTheNextLine()
        {
            ServerClock.SetDeviceClockForTests(() => Day(3));
            var host = new GameObject("EventsHost");
            try
            {
                var p = host.AddComponent<EventsPresenter>();
                p.Initialize(() => { }, (out string n, out string c) => { n = null; c = null; return false; }, () => { });
                Transform cv = p.CanvasObjectForTests.transform;
                Assert.AreEqual("Chapter Onboarding", cv.Find("EventName").GetComponent<UnityEngine.UI.Text>().text);
                StringAssert.StartsWith("Ends in", cv.Find("EventCountdown").GetComponent<UnityEngine.UI.Text>().text);
                StringAssert.StartsWith("Next event: Memory Expedition Week in", cv.Find("NextEventLine").GetComponent<UnityEngine.UI.Text>().text);
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }
    }
}
