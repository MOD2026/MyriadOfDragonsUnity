using UnityEngine;
using MyriadOfDragons.UI;
using System.Globalization;
using System.Collections.Generic;
using System;

namespace MyriadOfDragons.Season
{
    /// <summary>MT-38 item 2: the server's UTC day for Daily Login screens. Every Daily Login answer carries <c>serverUtcMs</c>; the difference from the device clock is remembered for this session, so "claimed today" and the reset line follow the SERVER's day even when the device clock is wrong or was moved.
    /// Before the first server answer (or offline from the start) it is the device clock. The claim itself never depends on this: the server decides it.</summary>
    public static class ServerClock
    {
        private static TimeSpan _offset;
        private static bool _known;
        private static Func<DateTime> _deviceNow = () => DateTime.UtcNow;

        public static bool Known => _known;
        public static TimeSpan Offset => _offset;

        /// <summary>Learns the offset from a server timestamp (Unix ms UTC). A value of zero or less is ignored.</summary>
        public static void Learn(long serverUtcMs)
        {
            if (serverUtcMs <= 0) return;
            DateTime server = DateTimeOffset.FromUnixTimeMilliseconds(serverUtcMs).UtcDateTime;
            _offset = server - _deviceNow();
            _known = true;
        }

        /// <summary>The best known UTC now: the device clock plus the offset learned from the server.</summary>
        public static DateTime UtcNow => _deviceNow() + (_known ? _offset : TimeSpan.Zero);

        public static void SetDeviceClockForTests(Func<DateTime> now) { _deviceNow = now ?? (() => DateTime.UtcNow); }
        public static void ResetForTests() { _known = false; _offset = TimeSpan.Zero; _deviceNow = () => DateTime.UtcNow; }
    }

    /// <summary>MT-50: one entry of the live-ops calendar (Resources/Config/live_events.json). Dates are days from the season start; titles are StringTable keys with their English default. gold and materials are the one-time completion grant (live-ops plan, register 630f351f: at most 2 percent of the daily Gold baseline 860 and 5 percent of the daily Materials baseline 160; no Gems, no Permits).</summary>
    [Serializable]
    public sealed class LiveEventDef
    {
        public string id;
        public string titleKey, title, subtitleKey, subtitle;
        public int startDay, durationDays;
        public int gold, materials;
        public bool isPass;      // the Battle Pass season window: the Events screen already carries the pass card, so a dated event is preferred as the hero
    }

    [Serializable]
    public sealed class LiveEventsConfig
    {
        public string seasonStartUtc;
        public LiveEventDef[] events;
    }

    /// <summary>MT-50: the live-ops calendar, read from config. Pure logic over a time value so the Events screen and the tests share it; the screen passes <see cref="ServerClock.UtcNow"/>.</summary>
    public static class LiveEvents
    {
        public const string ConfigResource = "Config/live_events";
        public const int GoldGrantCap = 17;      // 2 percent of 860, rounded down
        public const int MaterialsGrantCap = 8;      // 5 percent of 160

        private static LiveEventsConfig _override;

        public static void SetConfigForTests(string json) { _override = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<LiveEventsConfig>(json); }

        public static LiveEventsConfig Config()
        {
            if (_override != null) return _override;
            TextAsset asset = Resources.Load<TextAsset>(ConfigResource);
            LiveEventsConfig c = asset == null ? null : JsonUtility.FromJson<LiveEventsConfig>(asset.text);
            return c ?? new LiveEventsConfig { events = new LiveEventDef[0] };
        }

        public static DateTime SeasonStart(LiveEventsConfig c)
        {
            return DateTime.TryParse(c.seasonStartUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime d) ? d : DateTime.MaxValue.Date;
        }

        public static DateTime StartOf(LiveEventsConfig c, LiveEventDef e) => SeasonStart(c).AddDays(e.startDay);
        public static DateTime EndOf(LiveEventsConfig c, LiveEventDef e) => StartOf(c, e).AddDays(e.durationDays);

        /// <summary>The event to feature at <paramref name="utcNow"/>: the first one in the file that is running and is not the pass window; the pass window if only that is running; null when nothing runs.</summary>
        public static LiveEventDef Current(DateTime utcNow) => Current(Config(), utcNow);

        public static LiveEventDef Current(LiveEventsConfig c, DateTime utcNow)
        {
            LiveEventDef pass = null;
            foreach (LiveEventDef e in c.events ?? new LiveEventDef[0])
            {
                if (utcNow < StartOf(c, e) || utcNow >= EndOf(c, e)) continue;
                if (!e.isPass) return e;
                if (pass == null) pass = e;
            }
            return pass;
        }

        /// <summary>The next event to start after <paramref name="utcNow"/> (the earliest start; the file order breaks a tie). The pass window never counts as "next". Null once the calendar is over.</summary>
        public static LiveEventDef Next(DateTime utcNow) => Next(Config(), utcNow);

        public static LiveEventDef Next(LiveEventsConfig c, DateTime utcNow)
        {
            LiveEventDef best = null;
            foreach (LiveEventDef e in c.events ?? new LiveEventDef[0])
            {
                if (e.isPass || StartOf(c, e) <= utcNow) continue;
                if (best == null || StartOf(c, e) < StartOf(c, best)) best = e;
            }
            return best;
        }

        /// <summary>"3d 4h", "4h 12m" or "12m" (never below 1m).</summary>
        public static string FormatSpan(TimeSpan span)
        {
            if (span < TimeSpan.FromMinutes(1)) span = TimeSpan.FromMinutes(1);
            if (span.TotalDays >= 1) return StringTable.F("events.live.span_dh", "{0}d {1}h", (int)span.TotalDays, span.Hours);
            if (span.TotalHours >= 1) return StringTable.F("events.live.span_hm", "{0}h {1}m", (int)span.TotalHours, span.Minutes);
            return StringTable.F("events.live.span_m", "{0}m", (int)span.TotalMinutes);
        }

        public static string TitleOf(LiveEventDef e) => StringTable.T(e.titleKey, e.title);
        public static string SubtitleOf(LiveEventDef e) => string.IsNullOrEmpty(e.subtitleKey) ? string.Empty : StringTable.T(e.subtitleKey, e.subtitle);

        /// <summary>The running event's name and "Ends in ..." line; false when nothing runs.</summary>
        public static bool TryCurrent(DateTime utcNow, out string name, out string countdown)
        {
            LiveEventsConfig c = Config();
            LiveEventDef e = Current(c, utcNow);
            name = null; countdown = null;
            if (e == null) return false;
            name = TitleOf(e);
            countdown = StringTable.F("events.live.ends_in", "Ends in {0}", FormatSpan(EndOf(c, e) - utcNow));
            return true;
        }

        /// <summary>P2665: the running calendar event's real dates, UTC, e.g. "Nov 23 - Nov 30" (the end day is the last full day); empty when nothing runs.</summary>
        public static string DateRangeLine(DateTime utcNow)
        {
            LiveEventsConfig c = Config();
            LiveEventDef e = Current(c, utcNow);
            if (e == null) return string.Empty;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return StartOf(c, e).ToString("MMM d", inv) + " - " + EndOf(c, e).AddDays(-1).ToString("MMM d", inv);
        }

        /// <summary>Always a real sentence: "Next event: {title} in {time}", or, once the calendar is over, a line that points at the next season. Never empty.</summary>
        public static string NextEventLine(DateTime utcNow)
        {
            LiveEventsConfig c = Config();
            LiveEventDef n = Next(c, utcNow);
            if (n == null) return StringTable.T("events.live.next_season", "Next event: the next season's opening event");
            return StringTable.F("events.live.next_event", "Next event: {0} in {1}", TitleOf(n), FormatSpan(StartOf(c, n) - utcNow));
        }
    }
}
