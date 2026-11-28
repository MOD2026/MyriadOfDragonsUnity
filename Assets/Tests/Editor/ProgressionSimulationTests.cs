using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Empire;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-127: written, NOT run. The in-engine progression simulation (ProgressionSimulation) and its report. Assertions are relationships; the numbers go to docs/PROGRESSION_SIMULATION_2026-10-15.md when
    /// <see cref="WriteTheReport"/> runs. Run it with: powershell -File tools/run_editmode_tests.ps1 -TestFilter "MyriadOfDragons.Tests.ProgressionSimulationTests"
    /// </summary>
    public class ProgressionSimulationTests
    {
        [TearDown]
        public void TearDown() => EmpireConstructionTimer.ClearTestClock();

        private static ProgressionSimulation.Cohort Cohort(string name) => ProgressionSimulation.Cohorts.First(c => c.Name == name);

        // ---------------------------------------------------------------- the one override stays honest
        [Test]
        public void TheCircuitMirror_PaysExactlyWhatTheRealRecordClearPays_UnderTheProductionConstants()
        {
            ProgressionSimulation.CircuitRule rule = ProgressionSimulation.CircuitRule.Production();
            var state = new ProgressionSimulation.CircuitState();
            var progress = new SoloCircuitProgress();
            DateTime start = new DateTime(2026, 3, 2, 0, 0, 0, DateTimeKind.Utc);
            int[] pattern = { 3, 3, 3, 3, 3, 3, 3, 3, 2, 3, 3, 1, 3, 3, 3, 3, 3, 3, 3, 3, 0, 3, 3, 3, 3, 3, 3, 3, 3, 3 };
            SoloCircuitTrial[] trials = { SoloCircuitTrial.Formation, SoloCircuitTrial.Collection, SoloCircuitTrial.TacticalBrief };
            for (int day = 0; day < pattern.Length; day++)
            {
                int realGold = 0, realMaterials = 0;
                for (int i = 0; i < pattern[day]; i++)
                {
                    SoloCircuitClearResult c = SoloCollectionCircuit.RecordClear(progress, trials[i], start.AddDays(day));
                    realGold += c.GoldGranted; realMaterials += c.MaterialsGranted;
                }
                ProgressionSimulation.CircuitDay(rule, state, day, pattern[day], out int gold, out int materials);
                Assert.AreEqual(realGold, gold, "Gold on day " + day);
                Assert.AreEqual(realMaterials, materials, "Materials on day " + day);
            }
        }

        [Test]
        public void TheRules_AreOrderedTheWayD387Says()
        {
            ProgressionSimulation.CircuitRule before = ProgressionSimulation.CircuitRule.BeforeD387(), d387 = ProgressionSimulation.CircuitRule.D387();
            Assert.Greater(d387.MaterialsPerTrial, before.MaterialsPerTrial);
            Assert.Greater(d387.MaxMaterialsPerDay, before.MaxMaterialsPerDay);
            Assert.AreEqual(3 * d387.MaterialsPerTrial, d387.MaxMaterialsPerDay, "the ceiling is exactly three trials");
            Assert.AreEqual(before.GoldPerTrial, d387.GoldPerTrial, "only the Materials rule differs");
        }

        // ---------------------------------------------------------------- the run
        private static ProgressionSimulation.Result Run(string cohort, ProgressionSimulation.CircuitRule rule) => ProgressionSimulation.Run(Cohort(cohort), rule);

        [Test]
        public void ARun_IsDeterministic_AndNeverGoesBackwards()
        {
            ProgressionSimulation.Result a = Run("regular", ProgressionSimulation.CircuitRule.Production());
            ProgressionSimulation.Result b = Run("regular", ProgressionSimulation.CircuitRule.Production());
            Assert.AreEqual(a.MaterialsEarned, b.MaterialsEarned); Assert.AreEqual(a.GoldEarned, b.GoldEarned);
            Assert.AreEqual(a.LevelsAt[180][0], b.LevelsAt[180][0]);
            int lastCastle = 0, lastBarracks = 0, lastGate = 0;
            foreach (int d in ProgressionSimulation.ReportDays)
            {
                int[] l = a.LevelsAt[d];
                Assert.GreaterOrEqual(l[0], lastCastle, "Castle day " + d); Assert.GreaterOrEqual(l[1], lastBarracks, "Barracks day " + d); Assert.GreaterOrEqual(l[2], lastGate, "Gate day " + d);
                lastCastle = l[0]; lastBarracks = l[1]; lastGate = l[2];
            }
            Assert.LessOrEqual(a.MaterialsSpent, a.MaterialsEarned, "nothing is spent that was not earned");
            Assert.GreaterOrEqual(a.LevelsAt[180][0], 1);
        }

        [Test]
        public void TheInterlockAndFloors_AreRespected_CastleNeverOutrunsBarracksOrGateFloors()
        {
            ProgressionSimulation.Result r = Run("regular", ProgressionSimulation.CircuitRule.Production());
            foreach (int d in ProgressionSimulation.ReportDays)
            {
                int castle = r.LevelsAt[d][0], gate = r.LevelsAt[d][2], barracks = r.LevelsAt[d][1];
                Assert.GreaterOrEqual(castle, PlayerEmpireData.MinimumCastleForGateLevel(gate), "Gate " + gate + " needs its Castle floor (day " + d + ")");
                Assert.GreaterOrEqual(castle, PlayerEmpireData.MinimumCastleForBarracksLevel(barracks), "Barracks " + barracks + " needs its Castle floor (day " + d + ")");
            }
        }

        [Test]
        public void MoreWins_ClearAtLeastAsManyStages_AndMoreCircuit_EarnsMoreMaterials()
        {
            ProgressionSimulation.CircuitRule rule = ProgressionSimulation.CircuitRule.Production();
            ProgressionSimulation.Result casual = Run("casual", rule), regular = Run("regular", rule), heavy = Run("heavy", rule), none = Run("no-circuit", rule);
            Assert.GreaterOrEqual(regular.StagesAt[150][0], casual.StagesAt[150][0]);
            Assert.GreaterOrEqual(heavy.StagesAt[150][0], regular.StagesAt[150][0]);
            Assert.Greater(regular.MaterialsEarned, none.MaterialsEarned, "the Circuit adds Materials");
            Assert.Greater(regular.MaterialsEarned, casual.MaterialsEarned, "three clears beat two");
        }

        [Test]
        public void TheBiggerCircuitPay_NeverMakesAPlayerSlower()
        {
            ProgressionSimulation.Result before = Run("regular", ProgressionSimulation.CircuitRule.BeforeD387());
            ProgressionSimulation.Result after = Run("regular", ProgressionSimulation.CircuitRule.D387());
            Assert.Greater(after.MaterialsEarned, before.MaterialsEarned);
            Assert.GreaterOrEqual(after.LevelsAt[180][0], before.LevelsAt[180][0]);
            foreach (int c in ProgressionSimulation.CastleMarks)
                if (before.DayCastleReached.TryGetValue(c, out int dayBefore))
                {
                    Assert.IsTrue(after.DayCastleReached.TryGetValue(c, out int dayAfter), "Castle " + c + " is still reached");
                    Assert.LessOrEqual(dayAfter, dayBefore, "Castle " + c + " is reached no later");
                }
        }

        // ---------------------------------------------------------------- the report
        [Test]
        public void WriteTheReport()
        {
            var current = new List<ProgressionSimulation.Result>();
            var before = new List<ProgressionSimulation.Result>();
            foreach (ProgressionSimulation.Cohort c in ProgressionSimulation.Cohorts)
            {
                current.Add(ProgressionSimulation.Run(c, ProgressionSimulation.CircuitRule.Production()));
                before.Add(ProgressionSimulation.Run(c, ProgressionSimulation.CircuitRule.BeforeD387()));
            }
            string text = ProgressionSimulation.Render(current, before);
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "docs", "PROGRESSION_SIMULATION_2026-10-15.md");
            File.WriteAllText(path, text);
            foreach (ProgressionSimulation.Cohort c in ProgressionSimulation.Cohorts) StringAssert.Contains("## Cohort: " + c.Name, text);
            StringAssert.Contains("## Verdict against the targets", text);
            StringAssert.Contains("## Before / after the Circuit change", text);
        }
    }
}
