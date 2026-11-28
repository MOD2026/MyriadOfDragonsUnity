using System;
using System.Collections.Generic;

namespace MyriadOfDragons.Empire
{
    /// <summary>
    /// CR-367 (CC13 decision 2026-10-21): the Command Circuit's three daily trials are three PUZZLES from the authored puzzle library (the War Room's), picked by the deterministic UTC-day seed:
    /// trial 1 (Formation slot) an easy one, trial 2 (Collection slot) a mid one, trial 3 (Tactical Brief slot) a hard one. The library is split into thirds by its authored order (levels 1-2 / 3-4 / 5-6 for six puzzles).
    /// A WIN of today's puzzle for that trial clears it through <see cref="SoloCollectionCircuit.RecordClear"/> (the existing once-per-trial-per-day, capped, locked reward rules; the numbers there are the Balance-flagged data).
    /// Pure functions: no clock, no save, no UI.
    /// </summary>
    public static class SoloCircuitPuzzleTrials
    {
        /// <summary>0 = easy, 1 = mid, 2 = hard.</summary>
        public static int TierOf(SoloCircuitTrial trial) => trial == SoloCircuitTrial.Formation ? 0 : trial == SoloCircuitTrial.Collection ? 1 : 2;

        /// <summary>The [lo, hi) index range of a tier in a library of <paramref name="count"/> puzzles; a library shorter than three uses all of it.</summary>
        public static void TierRange(int tier, int count, out int lo, out int hi)
        {
            if (count < 3) { lo = 0; hi = Math.Max(0, count); return; }
            lo = tier * count / 3; hi = (tier + 1) * count / 3;
            if (hi <= lo) hi = lo + 1;
        }

        /// <summary>Today's puzzle id for a trial (empty when the library is empty). Same UTC day, same puzzle, every device.</summary>
        public static string PuzzleIdFor(string dayKeyUtc, SoloCircuitTrial trial, IReadOnlyList<string> libraryIds)
        {
            if (libraryIds == null || libraryIds.Count == 0) return string.Empty;
            TierRange(TierOf(trial), libraryIds.Count, out int lo, out int hi);
            int pick = SoloCircuitDailySeed.IndexFor(dayKeyUtc, trial, hi - lo);
            return pick < 0 ? string.Empty : libraryIds[lo + pick];
        }

        /// <summary>Clears the trial when the puzzle just WON is today's puzzle for it. Solving some other puzzle is not solving the trial's (the free-play War Room entry must not clear it).</summary>
        public static SoloCircuitClearResult ReportPuzzleWon(SoloCircuitProgress progress, SoloCircuitTrial trial, IReadOnlyList<string> libraryIds, string solvedPuzzleId, DateTime nowUtc)
        {
            var refused = new SoloCircuitClearResult { Trial = trial };
            if (progress == null || string.IsNullOrEmpty(solvedPuzzleId)) { refused.Message = "No win to report."; return refused; }
            string today = PuzzleIdFor(SoloCollectionCircuit.UtcDayKey(nowUtc), trial, libraryIds);
            if (string.IsNullOrEmpty(today)) { refused.Message = "No puzzle is selected today."; return refused; }
            if (today != solvedPuzzleId) { refused.Message = "Won " + solvedPuzzleId + ", but today's puzzle for this trial is " + today + "."; return refused; }
            return SoloCollectionCircuit.RecordClear(progress, trial, nowUtc);
        }

        /// <summary>The time left until the next UTC day (the next daily trials), for the DONE card.</summary>
        public static TimeSpan UntilNextDay(DateTime nowUtc) => nowUtc.Date.AddDays(1) - nowUtc;

        public static string FormatTimer(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            return ((int)t.TotalHours).ToString("00") + ":" + t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00");
        }
    }
}
