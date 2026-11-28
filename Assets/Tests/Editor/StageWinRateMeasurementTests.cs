using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-382 / CR-385: MEASURES (does not assert) how often a fresh player wins each campaign stage under <see cref="StageWinRule"/> (seeds 42, 7, 19, 31, 58; starter collection; Auto Formation).
    /// Explicit: run it by name only. Environment: MEASURE_CHAPTERS ("1-18" by default), MEASURE_TIER_SHIFT (lowers every chapter AI tier by n steps: the CR-202 check), MEASURE_TUNE=1 (for a stage below 3/5 tries enemy-HP multipliers
    /// 0.94 .. 0.52 and logs the first that reaches at least 4/5). Log lines: "[WinRate] 4-7 4/5 lost=42 ticks=..." and "[Tune] 4-22 before=1/5 mult=0.82 after=4/5".
    /// </summary>
    [Explicit("measurement, not a gate: run by name")]
    public class StageWinRateMeasurementTests : CampaignFullDepthTestBase
    {
        private string _dir; private CardDatabase _db; private GameObject _dbGo;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsWinRate_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            SoloAIScalingSystem.ChapterTierShiftForTests = 0;
            PlayerBattleState.ClearShuffleSeedForTests();
            if (_dbGo != null) Object.DestroyImmediate(_dbGo);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_dir != null && Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static void ParseRange(out int lo, out int hi)
        {
            string v = System.Environment.GetEnvironmentVariable("MEASURE_CHAPTERS"); if (string.IsNullOrEmpty(v)) v = "1-18";
            string[] p = v.Split('-'); lo = int.Parse(p[0]); hi = p.Length > 1 ? int.Parse(p[1]) : lo;
        }

        [Test]
        public void MeasureWinRates()
        {
            ParseRange(out int lo, out int hi);
            string shift = System.Environment.GetEnvironmentVariable("MEASURE_TIER_SHIFT"); if (!string.IsNullOrEmpty(shift)) SoloAIScalingSystem.ChapterTierShiftForTests = int.Parse(shift);
            bool tune = System.Environment.GetEnvironmentVariable("MEASURE_TUNE") == "1";
            _dbGo = new GameObject("WinRate_CardDatabase"); _dbGo.AddComponent<CardDatabase>().Initialize();
            var stages = CampaignMapPresenter.GetAllStagesForTests().Where(s => s != null && s.stageId != null).ToList();
            var perChapter = new Dictionary<int, int[]>();
            // CR-516: a whole-run wall-clock budget (MEASURE_BUDGET_SECONDS, default 1500): the run stops, reports the stages not reached and ends inconclusive instead of running for hours
            string budgetText = System.Environment.GetEnvironmentVariable("MEASURE_BUDGET_SECONDS");
            double budget = double.TryParse(budgetText, out double b) && b > 0 ? b : 1500.0;
            var runClock = System.Diagnostics.Stopwatch.StartNew(); var notReached = new List<string>();
            foreach (CampaignStageData stage in stages)
            {
                if (runClock.Elapsed.TotalSeconds > budget) { notReached.Add(stage.stageId); continue; }
                int dash = stage.stageId.IndexOf('-'); int chapter = int.Parse(stage.stageId.Substring(0, dash));
                if (chapter < lo || chapter > hi) continue;
                StageWinRule.Result r = StageWinRule.Measure(stage);
                Debug.Log("[WinRate] " + r + " ticks=" + string.Join(",", r.Ticks));
                if (!perChapter.ContainsKey(chapter)) perChapter[chapter] = new int[3];
                perChapter[chapter][0]++; perChapter[chapter][1] += r.Wins; if (!r.Passes) perChapter[chapter][2]++;
                if (tune && !r.Passes)
                {
                    int before = r.Wins; float used = 1f; int after = before;
                    foreach (float mult in new[] { 0.94f, 0.88f, 0.82f, 0.76f, 0.70f, 0.64f, 0.58f, 0.52f })
                    {
                        SoloAIScalingSystem.SetStageHpScaleForTests(stage.stageId, mult);
                        StageWinRule.Result t = StageWinRule.Measure(stage); used = mult; after = t.Wins;
                        if (t.Wins >= 4) break;
                    }
                    SoloAIScalingSystem.SetStageHpScaleForTests(stage.stageId, null);
                    Debug.Log("[Tune] " + stage.stageId + " before=" + before + "/5 mult=" + used.ToString("0.00") + " after=" + after + "/5");
                }
            }
            foreach (var kv in perChapter.OrderBy(k => k.Key)) Debug.Log("[ChapterSummary] " + kv.Key + " stages=" + kv.Value[0] + " meanWins=" + (kv.Value[1] / (float)kv.Value[0]).ToString("0.00") + " below3of5=" + kv.Value[2]);
            if (notReached.Count > 0) Assert.Inconclusive("CR-516: the " + budget.ToString("0") + " s budget ran out; stages not measured: " + string.Join(",", notReached) + " (set MEASURE_CHAPTERS to a range or MEASURE_BUDGET_SECONDS higher)");
            Assert.Pass("measurement only: read the [WinRate] / [Tune] / [ChapterSummary] lines in the log");
        }
    }
}
