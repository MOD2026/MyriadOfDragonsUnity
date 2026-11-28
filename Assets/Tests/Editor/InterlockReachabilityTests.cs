using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MyriadOfDragons.Empire;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-117: written, NOT run (no Unity run). Proves, with the REAL tables, that the BS-43b Castle table, the real Gate / Barracks Castle ladders, the real per-chapter Gate requirement, the real chapter stage counts and the
    /// building access rules (Quarry 1-1, Storage 1-3, Training Grounds 1-6, Tree = Chapter 1 clear, Prison = Gate 3 + 2-3) leave NO state where the player cannot progress. Changes no rule.
    /// </summary>
    public class InterlockReachabilityTests
    {
        /// <summary>CR-120b: the table the game itself enforces (EmpireInterlockRules, the single source); EmpireInterlockRulesTests proves it equals the BS-43b doc.</summary>
        private static Dictionary<int, KeyValuePair<string, int>> BsTable()
        {
            var table = new Dictionary<int, KeyValuePair<string, int>>();
            for (int n = 2; n <= 30; n++)
            {
                Assert.IsTrue(EmpireInterlockRules.TryCastleNeed(n, out EmpireBuildingId b, out int level), "Castle " + n);
                string key = b == EmpireBuildingId.TrainingGrounds ? "TG" : b == EmpireBuildingId.TreeOfKnowledge ? "Tree" : b.ToString();
                table[n] = new KeyValuePair<string, int>(key, level);
            }
            return table;
        }

        /// <summary>Stage counts per chapter from the REAL campaign data (ids "chapter-stage").</summary>
        private static int[] RealStagesPerChapter()
        {
            var counts = new int[18];
            foreach (CampaignStageData s in CampaignMapPresenter.GetAllStagesForTests())
            {
                int dash = s.stageId.IndexOf('-');
                if (dash > 0 && int.TryParse(s.stageId.Substring(0, dash), out int chapter) && chapter >= 1 && chapter <= 18) counts[chapter - 1]++;
            }
            return counts;
        }

        private static CastleInterlockModel.Inputs RealInputs() => new CastleInterlockModel.Inputs
        {
            CastleNeeds = BsTable(),
            MinCastleForGate = PlayerEmpireData.MinimumCastleForGateLevel,
            MinCastleForBarracks = PlayerEmpireData.MinimumCastleForBarracksLevel,
            GateForChapter = PlayerEmpireData.MinimumGateLevelForChapter,
            StagesPerChapter = RealStagesPerChapter(),
        };

        [Test]
        public void TheTableCoversCastle2To30_AndEachRuleIsBuildingAtLevelMinusOne()
        {
            var t = BsTable();
            Assert.AreEqual(Enumerable.Range(2, 29).ToList(), t.Keys.OrderBy(k => k).ToList());
            foreach (var kv in t) Assert.AreEqual(kv.Key - 1, kv.Value.Value, "Castle " + kv.Key);
        }

        [Test]
        public void TheCampaignDataHasAllEighteenChapters()
        {
            int[] c = RealStagesPerChapter();
            Assert.AreEqual(18, c.Length);
            foreach (int n in c) Assert.Greater(n, 0);
            Assert.GreaterOrEqual(c[0], 6, "Chapter 1 reaches stage 1-6 (Training Grounds access)");
            Assert.GreaterOrEqual(c[1], 3, "Chapter 2 reaches stage 2-3 (Prison access)");
        }

        [Test]
        public void NoDeadlock_EveryCastleTarget2To30_EveryStage_EveryBuildingReachesItsCap()
        {
            CastleInterlockModel.Result r = CastleInterlockModel.Run(RealInputs());
            Assert.IsFalse(r.Deadlock, r.FirstBlocker);
            Assert.AreEqual(30, r.Castle); Assert.AreEqual(30, r.Gate); Assert.AreEqual(r.StagesTotal, r.StagesCleared);
            for (int n = 2; n <= 30; n++) Assert.IsTrue(r.StagesClearedWhenCastleReached.ContainsKey(n), "Castle " + n + " is reachable");
            foreach (var kv in r.Levels) Assert.AreEqual(30, kv.Value, kv.Key);
        }

        [Test]
        public void EveryChapterGate_NeedsACastleLevelThatIsReachable()
        {
            // stage needs Gate, Gate needs Castle, Castle needs a building, the building needs a stage already cleared: the model reaches Castle 30 and every chapter's Gate level.
            CastleInterlockModel.Result r = CastleInterlockModel.Run(RealInputs());
            Assert.IsFalse(r.Deadlock, r.FirstBlocker);
            for (int chapter = 2; chapter <= 18; chapter++)
            {
                int gateNeeded = PlayerEmpireData.MinimumGateLevelForChapter(chapter);
                int castleNeeded = 1; for (int k = 1; k <= gateNeeded; k++) castleNeeded = System.Math.Max(castleNeeded, PlayerEmpireData.MinimumCastleForGateLevel(k));
                Assert.LessOrEqual(castleNeeded, r.Castle, "chapter " + chapter + " needs Castle " + castleNeeded);
                Assert.IsTrue(castleNeeded <= 1 || r.StagesClearedWhenCastleReached.ContainsKey(castleNeeded), "Castle " + castleNeeded + " (Gate of chapter " + chapter + ") is reachable");
            }
        }

        [Test]
        public void ADeliberateCycle_IsDetected_ByTheSameModel()
        {
            // control: make Castle 3 need Storage 2 while Storage needs Castle 3 (access): the model must report a deadlock at Castle 3, proving it can see one
            CastleInterlockModel.Inputs inp = RealInputs();
            inp.CastleNeeds[3] = new KeyValuePair<string, int>("Storage", 2);
            CastleInterlockModel.Result r = CastleInterlockModel.Run(inp);
            Assert.IsTrue(r.Deadlock);
            StringAssert.Contains("Castle 3 needs Storage 2", r.FirstBlocker);
        }

        [Test]
        public void AnUnreachableChapterGate_WouldBlockTheCastleChain_ControlForTheStageRules()
        {
            // control: if chapter 2 needed a Gate level that does not exist, stage 2-3 would never clear, Prison (Gate 3 + stage 2-3) would never open and Castle 14 (Prison 13) could never be reached
            CastleInterlockModel.Inputs inp = RealInputs();
            inp.GateForChapter = c => c == 2 ? 31 : PlayerEmpireData.MinimumGateLevelForChapter(c);
            CastleInterlockModel.Result r = CastleInterlockModel.Run(inp);
            Assert.IsTrue(r.Deadlock);
            Assert.Less(r.Castle, 14);
            StringAssert.Contains("Prison", r.FirstBlocker);
        }
    }
}
