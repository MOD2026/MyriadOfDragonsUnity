using System;
using System.Collections.Generic;

namespace MyriadOfDragons.Empire
{
    /// <summary>
    /// CR-138 (D397: BS-53 rule, AD-35 caution): the Circuit carryover bank as plain, testable logic over <see cref="SoloCircuitProgress"/> (Circuit participation state, NOT construction state).
    /// Each UTC day issues <see cref="DailyIssue"/> trials. An unused trial stays valid for <see cref="ValidDays"/> UTC days (issue day + 6; gone at 00:00:00 of issue day + 7). The bank holds at most <see cref="Cap"/>
    /// (the oldest is lost first); at most <see cref="MaxClaimsPerDay"/> trials are completed in a day; the oldest trial is spent first. Nothing here reads the clock: every call takes the UTC time, and the
    /// clock-moved-back guard is the existing <c>SoloCollectionCircuit.EnsureCurrentDay</c> (<c>highWaterDayKeyUtc</c>), which calls <see cref="IssueUpTo"/> only after the guard passes, so a clock moved back mints and claims nothing.
    /// Stored in <c>SoloCircuitProgress.bankIssueDays</c> (additive, default empty) and <c>bankLastIssuedDay</c> (0 = never).
    /// </summary>
    public static class CircuitTrialBank
    {
        public const int DailyIssue = 3, ValidDays = 7, Cap = 21, MaxClaimsPerDay = 6;
        private static readonly DateTime Epoch = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>UTC day number since 2020-01-01 (1 = that day), so 0 can mean "never".</summary>
        public static int DayNumber(DateTime nowUtc) => (int)(nowUtc.ToUniversalTime().Date - Epoch).TotalDays + 1;

        private static List<int> Days(SoloCircuitProgress p)
        {
            if (p.bankIssueDays == null) p.bankIssueDays = new List<int>();
            return p.bankIssueDays;
        }

        private static void Expire(SoloCircuitProgress p, int day) => Days(p).RemoveAll(i => day - i >= ValidDays);

        /// <summary>Mints the daily allotment for every UTC day since the last one issued (only days whose trials are still valid matter), then expires what is gone. Returns how many trials were minted. Same day again: 0.</summary>
        public static int IssueUpTo(SoloCircuitProgress p, int day)
        {
            if (p == null) return 0;
            List<int> bank = Days(p);
            if (p.bankLastIssuedDay != 0 && day <= p.bankLastIssuedDay) { Expire(p, day); return 0; }
            int before = bank.Count;
            int from = p.bankLastIssuedDay == 0 ? day : Math.Max(p.bankLastIssuedDay + 1, day - (ValidDays - 1));
            for (int d = from; d <= day; d++)
            {
                Expire(p, d);
                for (int i = 0; i < DailyIssue; i++) bank.Add(d);
                while (bank.Count > Cap) bank.RemoveAt(0);
            }
            p.bankLastIssuedDay = day;
            Expire(p, day);
            return Math.Max(0, bank.Count - before);
        }

        public static int Count(SoloCircuitProgress p, int day) { if (p == null) return 0; Expire(p, day); return Days(p).Count; }

        /// <summary>Spends the oldest trial. False when the bank is empty.</summary>
        public static bool TrySpendOldest(SoloCircuitProgress p, int day)
        {
            if (p == null) return false;
            Expire(p, day);
            List<int> bank = Days(p);
            if (bank.Count == 0) return false;
            bank.RemoveAt(0);
            return true;
        }

        /// <summary>True when something older than today's allotment is held (this is "carryover exists": the screen shows the extra lines only then).</summary>
        public static bool CarryoverExists(SoloCircuitProgress p, int day)
        {
            if (p == null) return false;
            Expire(p, day);
            foreach (int i in Days(p)) if (i < day) return true;
            return false;
        }

        /// <summary>Days until the OLDEST held trial is gone (issue day + 7 - today): 7 for a trial issued today, 1 on its last valid day. 0 when the bank is empty.</summary>
        public static int OldestExpiresInDays(SoloCircuitProgress p, int day)
        {
            if (p == null) return 0;
            Expire(p, day);
            List<int> bank = Days(p);
            return bank.Count == 0 ? 0 : bank[0] + ValidDays - day;
        }
    }
}
