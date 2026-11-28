using System;
using System.Collections.Generic;
using MyriadOfDragons.Empire;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    public class SoloCircuitPuzzleTrialsTests
    {
        private static readonly List<string> Six = new List<string> { "p1", "p2", "p3", "p4", "p5", "p6" };

        [Test]
        public void SixPuzzles_SplitIntoEasyMidHardPairs()
        {
            for (int d = 0; d < 60; d++)
            {
                string day = new DateTime(2026, 10, 1).AddDays(d).ToString("yyyy-MM-dd");
                CollectionAssert.Contains(new[] { "p1", "p2" }, SoloCircuitPuzzleTrials.PuzzleIdFor(day, SoloCircuitTrial.Formation, Six));
                CollectionAssert.Contains(new[] { "p3", "p4" }, SoloCircuitPuzzleTrials.PuzzleIdFor(day, SoloCircuitTrial.Collection, Six));
                CollectionAssert.Contains(new[] { "p5", "p6" }, SoloCircuitPuzzleTrials.PuzzleIdFor(day, SoloCircuitTrial.TacticalBrief, Six));
            }
        }

        [Test] public void SameDay_SamePuzzle() => Assert.AreEqual(SoloCircuitPuzzleTrials.PuzzleIdFor("2026-10-21", SoloCircuitTrial.Collection, Six), SoloCircuitPuzzleTrials.PuzzleIdFor("2026-10-21", SoloCircuitTrial.Collection, Six));
        [Test] public void EmptyLibrary_NoPuzzle() => Assert.AreEqual(string.Empty, SoloCircuitPuzzleTrials.PuzzleIdFor("2026-10-21", SoloCircuitTrial.Formation, new List<string>()));
        [Test] public void ShortLibrary_UsesAllOfIt() { var two = new List<string> { "a", "b" }; CollectionAssert.Contains(two, SoloCircuitPuzzleTrials.PuzzleIdFor("2026-10-21", SoloCircuitTrial.TacticalBrief, two)); }

        [Test]
        public void OnlyTodaysPuzzle_ClearsTheTrial_AndOnlyOnce()
        {
            var p = new SoloCircuitProgress(); var now = new DateTime(2026, 10, 21, 9, 0, 0, DateTimeKind.Utc);
            SoloCollectionCircuit.EnsureCurrentDay(p, now);
            string today = SoloCircuitPuzzleTrials.PuzzleIdFor(SoloCollectionCircuit.UtcDayKey(now), SoloCircuitTrial.Formation, Six);
            Assert.IsFalse(SoloCircuitPuzzleTrials.ReportPuzzleWon(p, SoloCircuitTrial.Formation, Six, "p6", now).Cleared, "another puzzle's win does not clear it");
            Assert.IsTrue(SoloCircuitPuzzleTrials.ReportPuzzleWon(p, SoloCircuitTrial.Formation, Six, today, now).Cleared);
            Assert.IsFalse(SoloCircuitPuzzleTrials.ReportPuzzleWon(p, SoloCircuitTrial.Formation, Six, today, now).Cleared, "paid once per trial per day");
        }

        [Test]
        public void Timer_CountsToTheNextUtcDay()
        {
            var now = new DateTime(2026, 10, 21, 23, 0, 0, DateTimeKind.Utc);
            Assert.AreEqual("01:00:00", SoloCircuitPuzzleTrials.FormatTimer(SoloCircuitPuzzleTrials.UntilNextDay(now)));
        }
    }
}
