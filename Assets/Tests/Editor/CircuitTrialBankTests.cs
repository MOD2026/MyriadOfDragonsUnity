using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Empire;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-138: written, NOT run. The Circuit carryover bank in production (CircuitTrialBank + SoloCollectionCircuit): 3 issued a day, valid 7 UTC days, cap 21, at most 6 completed a day, oldest first, and the UTC edge rules.</summary>
    public class CircuitTrialBankTests
    {
        private static readonly DateTime D0 = new DateTime(2026, 3, 2, 10, 0, 0, DateTimeKind.Utc);
        private static readonly SoloCircuitTrial[] Kinds = { SoloCircuitTrial.Formation, SoloCircuitTrial.Collection, SoloCircuitTrial.TacticalBrief };

        private static int Clears(SoloCircuitProgress p, DateTime now, int attempts)
        {
            int ok = 0;
            for (int i = 0; i < attempts; i++) if (SoloCollectionCircuit.RecordClear(p, Kinds[i % 3], now).Cleared) ok++;
            return ok;
        }

        private static int Held(SoloCircuitProgress p, DateTime now) => CircuitTrialBank.Count(p, CircuitTrialBank.DayNumber(now));

        // ---------------------------------------------------------------- issue and expiry
        [Test]
        public void EachUtcDayIssuesThree_AndTheSameDayAgainIssuesNothing()
        {
            var p = new SoloCircuitProgress();
            Assert.AreEqual(3, CircuitTrialBank.IssueUpTo(p, CircuitTrialBank.DayNumber(D0)));
            Assert.AreEqual(0, CircuitTrialBank.IssueUpTo(p, CircuitTrialBank.DayNumber(D0.AddHours(5))));
            Assert.AreEqual(3, Held(p, D0));
        }

        [Test]
        public void ATrial_IsGoneAt0000OfIssueDayPlusSeven_AndStillValidTheSecondBefore()
        {
            var p = new SoloCircuitProgress();
            CircuitTrialBank.IssueUpTo(p, CircuitTrialBank.DayNumber(D0));
            Assert.AreEqual(3, Held(p, new DateTime(2026, 3, 8, 23, 59, 59, DateTimeKind.Utc)), "issue day + 6, 23:59:59");
            Assert.AreEqual(0, Held(p, new DateTime(2026, 3, 9, 0, 0, 0, DateTimeKind.Utc)), "issue day + 7, 00:00:00");
        }

        [Test]
        public void TheBankHoldsAtMost21_AndAfterAThirtyDayGapOnlyTheLastSevenDaysAreValid()
        {
            var p = new SoloCircuitProgress();
            SoloCollectionCircuit.EnsureCurrentDay(p, D0);
            SoloCollectionCircuit.EnsureCurrentDay(p, D0.AddDays(30));
            Assert.AreEqual(21, Held(p, D0.AddDays(30)));
            Assert.LessOrEqual(Held(p, D0.AddDays(30)), CircuitTrialBank.Cap);
        }

        [Test]
        public void LoggingInAt2359Then0001_GetsOneNewAllotment_NotTwo()
        {
            var p = new SoloCircuitProgress();
            SoloCollectionCircuit.EnsureCurrentDay(p, new DateTime(2026, 3, 2, 23, 59, 0, DateTimeKind.Utc));
            Assert.AreEqual(3, Held(p, D0));
            SoloCollectionCircuit.EnsureCurrentDay(p, new DateTime(2026, 3, 3, 0, 1, 0, DateTimeKind.Utc));
            Assert.AreEqual(6, Held(p, D0.AddDays(1)), "one new allotment of 3");
            SoloCollectionCircuit.EnsureCurrentDay(p, new DateTime(2026, 3, 3, 0, 2, 0, DateTimeKind.Utc));
            Assert.AreEqual(6, Held(p, D0.AddDays(1)), "and no more that day");
        }

        [Test]
        public void ADeviceClockMovedBack_MintsNothing_AndClaimsNothing()
        {
            var p = new SoloCircuitProgress();
            SoloCollectionCircuit.EnsureCurrentDay(p, D0.AddDays(3));
            int held = Held(p, D0.AddDays(3));
            DateTime back = D0.AddDays(1);
            Assert.IsFalse(SoloCollectionCircuit.EnsureCurrentDay(p, back), "the existing high-water guard refuses an earlier day");
            Assert.IsFalse(SoloCollectionCircuit.RecordClear(p, SoloCircuitTrial.Formation, back).Cleared, "and a clear on that clock is invalidated");
            Assert.AreEqual(held, Held(p, D0.AddDays(3)), "nothing was minted or spent");
            Assert.AreEqual(D0.AddDays(3).ToString("yyyy-MM-dd"), p.highWaterDayKeyUtc);
        }

        // ---------------------------------------------------------------- claiming
        [Test]
        public void AnOrdinaryDay_StillAllowsExactlyThreeFirstClears_AndNoRepeats()
        {
            var p = new SoloCircuitProgress();
            Assert.AreEqual(3, Clears(p, D0, 6), "each kind once; a repeat needs a banked trial and there is none");
            Assert.AreEqual(0, Held(p, D0));
            Assert.AreEqual(3 * SoloCollectionCircuit.MaterialsPerTrialClear, p.materialsEarnedTodayUtc);
        }

        [Test]
        public void WithCarryover_UpToSixAreCompletedADay_EachKindAtMostTwice_OldestFirst()
        {
            var p = new SoloCircuitProgress();
            SoloCollectionCircuit.EnsureCurrentDay(p, D0);                                    // day A: 3 trials, none spent
            SoloCollectionCircuit.EnsureCurrentDay(p, D0.AddDays(2));                         // two days later: 9 held
            DateTime now = D0.AddDays(2);
            Assert.AreEqual(9, Held(p, now));
            Assert.AreEqual(6, Clears(p, now, 12), "never more than six a day");
            Assert.AreEqual(3, Held(p, now), "three are left for tomorrow");
            Assert.AreEqual(CircuitTrialBank.DayNumber(D0.AddDays(2)), p.bankIssueDays.Min(), "the oldest were spent first: only today's allotment is left");
            Assert.AreEqual(6, p.trialClearsToday);
            Assert.AreEqual(3, CountBits(p.trialRepeatMaskToday), "each kind was cleared a second time exactly once");
        }

        [Test]
        public void ExtraTrialsPayMaterialsUpToTheCeiling_ButNoGoldBeyondItsCeiling()
        {
            var p = new SoloCircuitProgress();
            SoloCollectionCircuit.EnsureCurrentDay(p, D0);
            SoloCollectionCircuit.EnsureCurrentDay(p, D0.AddDays(2));
            Clears(p, D0.AddDays(2), 6);
            Assert.AreEqual(6 * SoloCollectionCircuit.MaterialsPerTrialClear, p.materialsEarnedTodayUtc);
            Assert.AreEqual(SoloCollectionCircuit.MaxMaterialsPerDay, p.materialsEarnedTodayUtc, "6 x 800 = 4,800 is the ceiling");
            Assert.AreEqual(SoloCollectionCircuit.MaxGoldPerDay, p.goldEarnedTodayUtc, "Gold stays at its own 1,250 ceiling");
        }

        [Test]
        public void TheAllThreeBonus_AndTheCycleAreCountedOncePerDay_NotPerRepeat()
        {
            var p = new SoloCircuitProgress();
            SoloCollectionCircuit.EnsureCurrentDay(p, D0);
            SoloCollectionCircuit.EnsureCurrentDay(p, D0.AddDays(2));
            Clears(p, D0.AddDays(2), 6);
            Assert.AreEqual(1, p.circuitDaysInCycle, "one Circuit day, whatever the number of trials");
        }

        [Test]
        public void ARepeat_NeverTakesTheTrialAKindStillToBeClearedNeeds()
        {
            var p = new SoloCircuitProgress();
            SoloCollectionCircuit.EnsureCurrentDay(p, D0);
            SoloCollectionCircuit.EnsureCurrentDay(p, D0.AddDays(1));                         // 6 held
            Assert.IsTrue(SoloCollectionCircuit.RecordClear(p, SoloCircuitTrial.Formation, D0.AddDays(1)).Cleared);
            Assert.IsTrue(SoloCollectionCircuit.RecordClear(p, SoloCircuitTrial.Formation, D0.AddDays(1)).Cleared, "a repeat is allowed: 5 held, 2 kinds still uncleared");
            Assert.IsTrue(SoloCollectionCircuit.RecordClear(p, SoloCircuitTrial.Collection, D0.AddDays(1)).Cleared);
            Assert.IsTrue(SoloCollectionCircuit.RecordClear(p, SoloCircuitTrial.TacticalBrief, D0.AddDays(1)).Cleared, "the first clears are never starved by repeats");
            Assert.IsFalse(SoloCollectionCircuit.RecordClear(p, SoloCircuitTrial.Formation, D0.AddDays(1)).Cleared, "a kind is cleared at most twice");
        }

        // ---------------------------------------------------------------- the screen lines
        [Test]
        public void TheCarryoverLines_AppearOnlyWhenCarryoverExists()
        {
            var p = new SoloCircuitProgress();
            SoloCollectionCircuit.EnsureCurrentDay(p, D0);
            Assert.IsNull(SoloCollectionCircuit.CarryoverLine(p, D0), "only today's allotment: no carryover lines");
            SoloCollectionCircuit.EnsureCurrentDay(p, D0.AddDays(2));
            string line = SoloCollectionCircuit.CarryoverLine(p, D0.AddDays(2));
            StringAssert.Contains("Circuit: 9 available - 6 max today", line);
            StringAssert.Contains("Oldest trials expire in 5 days", line);
        }

        [Test]
        public void AnOldSaveWithoutTheBankFields_IsAnEmptyBank_ThenOneAllotment()
        {
            var p = new SoloCircuitProgress { bankIssueDays = null };
            Assert.AreEqual(0, CircuitTrialBank.Count(p, CircuitTrialBank.DayNumber(D0)));
            SoloCollectionCircuit.EnsureCurrentDay(p, D0);
            Assert.AreEqual(3, Held(p, D0));
        }

        private static int CountBits(int v) { int n = 0; while (v != 0) { n += v & 1; v >>= 1; } return n; }
    }
}
