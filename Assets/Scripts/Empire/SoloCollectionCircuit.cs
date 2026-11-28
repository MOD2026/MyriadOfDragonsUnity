using System;
using System.Collections.Generic;

namespace MyriadOfDragons.Empire
{
    /// <summary>
    /// The three deterministic daily trials of the Solo Collection Circuit.
    ///
    /// Deliberately an enum rather than loose ints: the claim guard is a bitmask, and a bare int
    /// index would make "trial 2" mean different things in the persistence and the UI the first
    /// time someone reorders the list.
    /// </summary>
    public enum SoloCircuitTrial
    {
        Formation = 0,
        Collection = 1,
        TacticalBrief = 2,
    }

    /// <summary>
    /// Persisted state for the Solo Collection Circuit.
    ///
    /// A single nested serializable object rather than seven loose fields on PlayerProfile, which
    /// is the same shape CollectionMaterialWallet already uses. That matters for the frozen-file
    /// sign-off: the ask is ONE additive field, not seven, and future Circuit state lands here
    /// without touching PlayerProfile again.
    ///
    /// Every default below is the correct reading for a save that predates this feature - empty
    /// keys mean "no circuit run yet", so no migration step is required.
    /// </summary>
    [Serializable]
    public class SoloCircuitProgress
    {
        /// <summary>UTC day the counters below belong to, "yyyy-MM-dd". Empty = never run.</summary>
        public string dayKeyUtc = string.Empty;

        /// <summary>Highest UTC day key ever observed. The rollback guard - see
        /// SoloCollectionCircuit.EnsureCurrentDay. Never decreases.</summary>
        public string highWaterDayKeyUtc = string.Empty;

        /// <summary>Bitmask of SoloCircuitTrial values already cleared TODAY (1|2|4).</summary>
        public int trialsClearedTodayMask = 0;

        /// <summary>Gold granted by the Circuit today. Exists to enforce the daily cap explicitly
        /// rather than trusting the per-trial arithmetic to add up.</summary>
        public int goldEarnedTodayUtc = 0;

        /// <summary>Construction Materials granted by the Circuit today. Same reason as
        /// goldEarnedTodayUtc - the cap is enforced explicitly rather than inferred.
        ///
        /// REPLACED Avatar XP (BS option (b), 2026-08-26). XP was counted for this daily cap and
        /// then DISCARDED - PlayerProfile has no XP field and nothing consumed it, so every trial
        /// clear was "granting" into a void. Materials has a real field (constructionMaterials,
        /// 2026-08-24) and a real sink, so the reward now actually arrives.</summary>
        public int materialsEarnedTodayUtc = 0;

        /// <summary>UTC day the current personal cycle began, "yyyy-MM-dd". Empty = no cycle.
        /// Replaces the old ISO-week key (LOCKED 2026-08-26): weeks began Monday, so a player who
        /// joined on any later day could not reach 7 circuits that week at all. The cycle now
        /// starts on the player's own first completed Circuit, so the join day stops mattering.</summary>
        public string cycleStartDayKeyUtc = string.Empty;

        /// <summary>Most recent UTC day on which all three trials were cleared. Used to tell a
        /// continued cycle from a broken one - the two differ by exactly one calendar day.</summary>
        public string lastCircuitDayKeyUtc = string.Empty;

        /// <summary>Completed Circuit days in the current cycle (1..7).</summary>
        public int circuitDaysInCycle = 0;

        /// <summary>True once the current cycle's bonus has been paid. One-time per cycle.</summary>
        public bool cycleBonusClaimed = false;

        // ---- CR-138: the carryover bank (additive, default-safe; Circuit participation state, not construction state). See CircuitTrialBank.
        /// <summary>UTC day numbers (CircuitTrialBank.DayNumber) of the unused trials, oldest first. Each is valid for 7 UTC days.</summary>
        public List<int> bankIssueDays = new List<int>();

        /// <summary>The UTC day number the allotment was last issued for. 0 = never.</summary>
        public int bankLastIssuedDay = 0;

        /// <summary>Trials completed TODAY (at most CircuitTrialBank.MaxClaimsPerDay).</summary>
        public int trialClearsToday = 0;

        /// <summary>Bitmask of SoloCircuitTrial values already cleared a SECOND time today (a banked trial); each kind at most twice a day.</summary>
        public int trialRepeatMaskToday = 0;
    }

    /// <summary>CR-569: outcome of settling one trial's Materials receipt.</summary>
    public struct SoloCircuitReceiptResult
    {
        public bool Settled, AlreadyClaimed;
        public SoloCircuitTrial Trial;
        public int MaterialsGranted;
        public string Message;
    }

    /// <summary>Outcome of a trial clear. Carries the refusal reasons explicitly so a caller can
    /// show the player why nothing was granted, instead of a silent no-op.</summary>
    public struct SoloCircuitClearResult
    {
        public bool Cleared;
        public SoloCircuitTrial Trial;
        public int GoldGranted;
        public int MaterialsGranted;
        public bool CompletedAllThreeToday;
        public int EventMedalsGranted;
        public bool CycleBonusPaid;
        public string Message;
    }

    /// <summary>
    /// Solo Collection Circuit - UTC-seeded daily trials, first-clear-per-day per trial,
    /// retryable on fail.
    ///
    /// Real logic in a plain testable class per CLAUDE.md non-negotiable #6. Nothing here reads the
    /// clock on its own: every entry point takes nowUtc, so a test can drive a rollback or a week
    /// boundary without touching the machine clock. It never saves - the caller persists, the same
    /// contract ShopLoyaltyService and TacticalPuzzleSlate use.
    ///
    /// REWARD RULES (locked): 250 Gold + 50 Construction Materials per trial clear; +500 Gold +1 Event Medal for
    /// clearing all 3 the same day; +2,500 Gold (no Materials since CR-128) for 7 completed circuits in a PERSONAL
    /// 7-DAY CYCLE (LOCKED 2026-08-26, replacing a Monday-aligned ISO week that made the bonus
    /// unreachable for anyone who joined mid-week). Hard daily ceiling of 1,250 Gold / 275 Materials, enforced as its own check rather than
    /// inferred from the per-trial numbers. Nothing else is ever granted - no cards, packs, Forge
    /// Dust, Permits, Evolution materials or Market Credits - which keeps the Circuit out of the
    /// acquisition path, the same constraint the loyalty ladder carries.
    /// </summary>
    public static class SoloCollectionCircuit
    {
        /// <summary>Phase-1: no live event-ledger helper yet — medals stay 0 until one lands.
        /// Same gate MemoryExpeditionService.EventLedgerActive uses; reward-table constants stay.</summary>
        public static bool EventLedgerActive => false;

        public const int GoldPerTrialClear = 250;
        // D397 / CR-137 (package C, FINAL): 800 Materials per trial clear (D387 had 1,200; it was 50 before). The grant is the plain value (no clipping to a remaining need); only the daily ceiling limits it.
        public const int MaterialsPerTrialClear = 800;
        public const int GoldForAllThreeSameDay = 500;
        public const int EventMedalsForAllThreeSameDay = 1;
        public const int GoldForSevenCircuitCycle = 2500;
        /// <summary>NOT SPECIFIED by BS's ruling, which covered the per-trial conversion only.
        /// Derived at the SAME 5x ratio as the specified 10 XP -> 50 Materials conversion, so the
        /// cycle bonus keeps its proportion to a trial clear. Flagged rather than silently chosen -
        /// if BS wants a different figure this is the one line to change.</summary>
        // D387 / CR-128 (BS-52 + AD-34, option A): the 7-day cycle pays NO Materials. It used to be 125, which the 3,600 ceiling clipped to 0 anyway; the Gold (2,500) and Event Medal parts are unchanged.
        public const int MaterialsForSevenCircuitCycle = 0;
        public const int CircuitsRequiredForCycleBonus = 7;
        public const int CycleLengthDays = 7;

        /// <summary>Hard per-day ceilings. Stated as constants and checked directly, because the
        /// spec caps them explicitly - "don't let stacking exceed it" is a separate requirement
        /// from the per-trial amounts happening to sum correctly today.</summary>
        public const int MaxGoldPerDay = 1250;
        /// <summary>
        /// LOCKED 275 (BS, 2026-08-26) - deliberately NOT the 5x-ratio derivation.
        ///
        /// My first pass derived 150 from the 30 XP cap at the same 5x ratio as the per-trial
        /// conversion, and that number silently broke the feature: three trial clears total exactly
        /// 150, leaving ZERO room, so the 125 cycle bonus clipped to nothing on every occurrence -
        /// a 7-day streak reward that could never pay. A full suite passed over it, because nothing
        /// asserted the bonus pays anything.
        ///
        /// 275 = 150 (three trials) + 125 (cycle bonus), so a cycle-completion day pays both in
        /// full. Unlike Gold - whose cap deliberately clips its weekly bonus and is BS-locked to do
        /// so - this one is sized to leave room, because a streak reward that structurally cannot
        /// pay is worse than no streak reward.
        /// </summary>
        // CR-138: the carryover bank lets up to 6 trials be completed in a day: 6 x 800 = 4,800. A day without carryover still pays at most 3 x 800 = 2,400. Gold keeps its 1,250 ceiling, so trials above 3 pay no extra Gold.
        public const int MaxMaterialsPerDay = 2400;     // CR-569 (locked by BS): 3 x 800: one receipt per trial per UTC day, settled by CLAIM; the cycle pays no Materials (CR-128), so the ceiling is exactly the three trials

        /// <summary>CR-126: the Materials the Circuit has paid today (0 when the stored day is not today), for the "2,400 / 3,600 today" line.</summary>
        public static int MaterialsEarnedToday(SoloCircuitProgress progress, DateTime nowUtc) =>
            progress != null && progress.dayKeyUtc == UtcDayKey(nowUtc) ? Math.Max(0, progress.materialsEarnedTodayUtc) : 0;

        /// <summary>CR-126: what the Circuit screen tells the player about the Materials: the per-trial pay, the daily ceiling and today's progress, from the real constants.</summary>
        public static string RewardCapLine(int earnedToday) =>
            MaterialsPerTrialClear.ToString("N0") + " Materials per trial, up to " + MaxMaterialsPerDay.ToString("N0") + " a day · " +
            Math.Min(Math.Max(0, earnedToday), MaxMaterialsPerDay).ToString("N0") + " / " + MaxMaterialsPerDay.ToString("N0") + " today";

        public static string UtcDayKey(DateTime nowUtc) => nowUtc.ToString("yyyy-MM-dd");

        /// <summary>Parses a "yyyy-MM-dd" day key back to a date, or null if it is empty or
        /// malformed (an old save, or a hand-edited one).</summary>
        public static DateTime? ParseDayKey(string dayKeyUtc)
        {
            if (string.IsNullOrEmpty(dayKeyUtc)) return null;
            if (DateTime.TryParseExact(
                    dayKeyUtc, "yyyy-MM-dd",
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal |
                    System.Globalization.DateTimeStyles.AssumeUniversal,
                    out DateTime parsed))
            {
                return parsed.Date;
            }

            return null;
        }

        /// <summary>True when <paramref name="dayKeyUtc"/> is the calendar day immediately after
        /// <paramref name="previousDayKeyUtc"/>. Real date arithmetic, not string adjacency - the
        /// month and year boundaries are exactly where a naive check would break.</summary>
        public static bool IsNextCalendarDay(string previousDayKeyUtc, string dayKeyUtc)
        {
            DateTime? previous = ParseDayKey(previousDayKeyUtc);
            DateTime? current = ParseDayKey(dayKeyUtc);
            if (previous == null || current == null) return false;
            return (current.Value - previous.Value).TotalDays == 1.0;
        }

        /// <summary>
        /// Rolls the daily counters forward, and REFUSES to roll them backward.
        ///
        /// The plain key-mismatch reset every other daily system uses (see
        /// EmpireExpeditionDailyReset) is NOT sufficient here. That shape resets whenever the
        /// stored key differs from the current one - including when the current one is EARLIER,
        /// which is exactly what a client clock rollback produces. A player could clear all three
        /// trials, set the clock back a day, and clear them again for full rewards, indefinitely.
        ///
        /// So the guard is a high-water mark: a day key below the highest ever seen is treated as
        /// a rollback and the day is NOT reset - today's claims stay spent. The spec's wording is
        /// "clock rollback must INVALIDATE the claim attempt, never re-grant", and refusing the
        /// reset is what makes that true. Day keys are "yyyy-MM-dd", so ordinal string comparison
        /// is chronological.
        /// </summary>
        public static bool EnsureCurrentDay(SoloCircuitProgress progress, DateTime nowUtc)
        {
            if (progress == null) return false;

            string today = UtcDayKey(nowUtc);

            if (!string.IsNullOrEmpty(progress.highWaterDayKeyUtc) &&
                string.CompareOrdinal(today, progress.highWaterDayKeyUtc) < 0)
            {
                // Rolled back. Leave every counter exactly where it is.
                return false;
            }

            if (progress.dayKeyUtc != today)
            {
                progress.dayKeyUtc = today;
                progress.trialsClearedTodayMask = 0;
                progress.goldEarnedTodayUtc = 0;
                progress.materialsEarnedTodayUtc = 0;
                progress.trialClearsToday = 0;
                progress.trialRepeatMaskToday = 0;
            }

            progress.highWaterDayKeyUtc = today;
            // CR-138: the bank is issued here, AFTER the rollback guard above: a clock moved back never gets this far, so it mints and claims nothing. One allotment per UTC day however often the app is opened.
            CircuitTrialBank.IssueUpTo(progress, CircuitTrialBank.DayNumber(nowUtc));

            // No cycle bookkeeping here on purpose. A cycle advances only when a Circuit is
            // actually COMPLETED, so it is settled in RecordClear rather than on every read - a
            // player who opens the app and clears nothing must not disturb their own streak.
            return true;
        }

        public static bool IsTrialClearedToday(SoloCircuitProgress progress, SoloCircuitTrial trial) =>
            progress != null && (progress.trialsClearedTodayMask & MaskOf(trial)) != 0;

        public static bool AllThreeClearedToday(SoloCircuitProgress progress) =>
            progress != null && (progress.trialsClearedTodayMask & AllTrialsMask) == AllTrialsMask;

        private const int AllTrialsMask = 1 | 2 | 4;

        // CR-569: the per-trial Materials RECEIPT is kept in the high bits of trialsClearedTodayMask (no new field, no save-shape change): bit 8 << trial = that trial's receipt was claimed today.
        // Every reader of the mask above (IsTrialClearedToday, AllThreeClearedToday, the repeat count in RecordClear) masks with MaskOf / AllTrialsMask, so these bits never read as a clear.
        private static int ClaimedMaskOf(SoloCircuitTrial trial) => 8 << (int)trial;

        public static bool IsTrialClaimedToday(SoloCircuitProgress progress, SoloCircuitTrial trial) =>
            progress != null && (progress.trialsClearedTodayMask & ClaimedMaskOf(trial)) != 0;

        /// <summary>A cleared trial whose single receipt is still unclaimed today and whose Materials fit under the daily ceiling.</summary>
        public static bool CanClaimTrial(SoloCircuitProgress progress, SoloCircuitTrial trial) =>
            progress != null && IsTrialClearedToday(progress, trial) && !IsTrialClaimedToday(progress, trial)
            && progress.materialsEarnedTodayUtc + MaterialsPerTrialClear <= MaxMaterialsPerDay;

        /// <summary>
        /// CR-569: settles the cleared trial's single receipt: pays <see cref="MaterialsPerTrialClear"/> Materials once per trial per UTC day (idempotent by trial and day: the claimed bit is cleared with the rest of the day's mask at the UTC rollover).
        /// The Materials are returned in the result and counted in the day's ceiling; the CALLER credits them to the profile and saves (this class never touches the profile).
        /// </summary>
        public static SoloCircuitReceiptResult ClaimTrialMaterials(SoloCircuitProgress progress, SoloCircuitTrial trial, DateTime nowUtc)
        {
            var result = new SoloCircuitReceiptResult { Trial = trial };
            if (progress == null) { result.Message = "No circuit progress."; return result; }
            if (!EnsureCurrentDay(progress, nowUtc)) { result.Message = "Clock rollback detected: the claim is invalidated, not re-granted."; return result; }
            if (!IsTrialClearedToday(progress, trial)) { result.Message = trial + " is not cleared today."; return result; }
            if (IsTrialClaimedToday(progress, trial)) { result.AlreadyClaimed = true; result.Message = trial + " was already claimed today."; return result; }
            if (progress.materialsEarnedTodayUtc + MaterialsPerTrialClear > MaxMaterialsPerDay) { result.Message = "Today's Materials ceiling is reached."; return result; }
            progress.trialsClearedTodayMask |= ClaimedMaskOf(trial);
            progress.materialsEarnedTodayUtc += MaterialsPerTrialClear;
            result.Settled = true;
            result.MaterialsGranted = MaterialsPerTrialClear;
            result.Message = "Claimed " + trial + ".";
            return result;
        }

        private static int CountBits(int v) { int n = 0; while (v != 0) { n += v & 1; v >>= 1; } return n; }

        /// <summary>CR-138: "Circuit: N available - 6 max today" and "Oldest trials expire in X days", or null when no carryover exists (nothing older than today's allotment is held). Never mints: a read only.</summary>
        public static string CarryoverLine(SoloCircuitProgress progress, DateTime nowUtc)
        {
            if (progress == null) return null;
            int day = CircuitTrialBank.DayNumber(nowUtc);
            if (progress.bankLastIssuedDay != day || !CircuitTrialBank.CarryoverExists(progress, day)) return null;
            int left = Math.Max(0, CircuitTrialBank.MaxClaimsPerDay - progress.trialClearsToday);
            int expires = CircuitTrialBank.OldestExpiresInDays(progress, day);
            return "Circuit: " + CircuitTrialBank.Count(progress, day) + " available - " + left + " max today · Oldest trials expire in " + expires + (expires == 1 ? " day" : " days");
        }

        private static int MaskOf(SoloCircuitTrial trial) => 1 << (int)trial;

        /// <summary>
        /// Records a first-clear of one trial today and returns what was granted.
        ///
        /// Retryable-on-fail lives in the caller: this is only ever called on a real clear. A
        /// second call for the same trial on the same day is refused, which is what makes the
        /// trial first-clear-per-day rather than farmable.
        /// </summary>
        public static SoloCircuitClearResult RecordClear(
            SoloCircuitProgress progress, SoloCircuitTrial trial, DateTime nowUtc)
        {
            var result = new SoloCircuitClearResult { Trial = trial };
            if (progress == null)
            {
                result.Message = "No circuit progress.";
                return result;
            }

            if (!EnsureCurrentDay(progress, nowUtc))
            {
                result.Message =
                    "Clock rollback detected (" + UtcDayKey(nowUtc) + " is before " +
                    progress.highWaterDayKeyUtc + "). The claim is invalidated, not re-granted.";
                return result;
            }

            int dayNumber = CircuitTrialBank.DayNumber(nowUtc);
            bool repeat = IsTrialClearedToday(progress, trial);
            if (repeat)
            {
                // CR-138: a second clear of the same trial is possible only with a banked trial: the bank must hold more trials than the kinds still to be cleared for the first time today (those keep their own),
                // the kind has not been repeated yet, and fewer than 6 trials were completed today.
                int unclearedKinds = 3 - CountBits(progress.trialsClearedTodayMask & AllTrialsMask);
                bool allowed = (progress.trialRepeatMaskToday & MaskOf(trial)) == 0 && progress.trialClearsToday < CircuitTrialBank.MaxClaimsPerDay
                    && CircuitTrialBank.Count(progress, dayNumber) > unclearedKinds;
                if (!allowed)
                {
                    result.Message = trial + " is already cleared today - first clear per day only.";
                    return result;
                }
            }
            else if (CircuitTrialBank.Count(progress, dayNumber) <= 0)
            {
                result.Message = "No Circuit trial is available.";
                return result;
            }

            CircuitTrialBank.TrySpendOldest(progress, dayNumber);
            progress.trialClearsToday++;
            if (repeat) progress.trialRepeatMaskToday |= MaskOf(trial); else progress.trialsClearedTodayMask |= MaskOf(trial);
            result.Cleared = true;

            GrantCapped(progress, GoldPerTrialClear, 0, ref result);      // CR-569: the Materials are no longer paid on the win: they are the trial's receipt, settled by ClaimTrialMaterials

            if (!repeat && AllThreeClearedToday(progress))
            {
                result.CompletedAllThreeToday = true;
                GrantCapped(progress, GoldForAllThreeSameDay, 0, ref result);
                // Forward-declared EventMedalsForAllThreeSameDay stays on the table; gate zeroes
                // at grant time (MemoryExpedition pattern) until a trusted server ledger exists.
                result.EventMedalsGranted += EventLedgerActive ? EventMedalsForAllThreeSameDay : 0;

                AdvanceCycle(progress, UtcDayKey(nowUtc));

                if (!progress.cycleBonusClaimed &&
                    progress.circuitDaysInCycle >= CircuitsRequiredForCycleBonus)
                {
                    progress.cycleBonusClaimed = true;
                    result.CycleBonusPaid = true;
                    GrantCapped(progress, GoldForSevenCircuitCycle, MaterialsForSevenCircuitCycle, ref result);
                }
            }

            result.Message = "Cleared " + trial + ".";
            return result;
        }

        /// <summary>
        /// Extends the personal cycle, or starts a fresh one.
        ///
        /// A completed Circuit on the calendar day immediately after the last one continues the
        /// cycle; anything else starts a new cycle at day 1. That is what "a missed day ends the
        /// cycle" means in practice - the cycle is a 7-consecutive-day streak that begins whenever
        /// the player's first Circuit lands, so the join day no longer decides whether the bonus is
        /// reachable at all.
        ///
        /// Same day twice cannot happen (each trial is first-clear-per-day, so all-three fires once
        /// per day), but it is guarded anyway rather than relying on a caller invariant that a
        /// future UI could break.
        /// </summary>
        private static void AdvanceCycle(SoloCircuitProgress progress, string today)
        {
            if (progress.lastCircuitDayKeyUtc == today) return;

            if (IsNextCalendarDay(progress.lastCircuitDayKeyUtc, today))
            {
                progress.circuitDaysInCycle++;
            }
            else
            {
                progress.cycleStartDayKeyUtc = today;
                progress.circuitDaysInCycle = 1;
                progress.cycleBonusClaimed = false;
            }

            progress.lastCircuitDayKeyUtc = today;
        }

        /// <summary>
        /// Adds a grant, clipped to whatever the day's ceiling still allows.
        ///
        /// The weekly bonus is why this clips rather than asserts: 3 trials (750) + the all-three
        /// bonus (500) is exactly 1,250, so on the one day a week the 2,500-Gold weekly bonus also
        /// lands, the uncapped total would be 3,750. The cap is the locked number, so the surplus
        /// is clipped and simply not granted.
        /// </summary>
        private static void GrantCapped(
            SoloCircuitProgress progress, int gold, int materials, ref SoloCircuitClearResult result)
        {
            int goldRoom = Math.Max(0, MaxGoldPerDay - progress.goldEarnedTodayUtc);
            int goldPaid = Math.Min(Math.Max(0, gold), goldRoom);
            progress.goldEarnedTodayUtc += goldPaid;
            result.GoldGranted += goldPaid;

            int materialsRoom = Math.Max(0, MaxMaterialsPerDay - progress.materialsEarnedTodayUtc);
            int materialsPaid = Math.Min(Math.Max(0, materials), materialsRoom);
            progress.materialsEarnedTodayUtc += materialsPaid;
            result.MaterialsGranted += materialsPaid;
        }
    }
}
