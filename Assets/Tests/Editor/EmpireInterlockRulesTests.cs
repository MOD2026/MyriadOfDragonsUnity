using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-120b: written, NOT run. The Castle rotation (BS-43b), the same-tier gates, the D313 first-build access rules and the "Requires ..." text, as plain logic. Costs, timers and the Materials ladder are not touched.</summary>
    public class EmpireInterlockRulesTests
    {
        private static EmpireInterlockRules.Facts Facts(int castle = 1, int barracks = 1, int gate = 1, IDictionary<EmpireBuildingId, int> levels = null, string cleared = null)
        {
            var cl = new HashSet<string>(); if (cleared != null) cl.Add(cleared);
            return new EmpireInterlockRules.Facts
            {
                Castle = castle,
                LevelOf = id => id == EmpireBuildingId.Barracks ? barracks : id == EmpireBuildingId.Gate ? gate : levels != null && levels.TryGetValue(id, out int v) ? v : 1,
                StageCleared = cl.Contains,
                Enforced = id => true,
            };
        }

        // ---------------------------------------------------------------- the Castle rotation
        [Test]
        public void TheEmbeddedTable_IsTheBs43bDoc_RowForRow()
        {
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "docs", "CASTLE_INTERLOCK_TABLE_BS43B_2026-10-15.md");
            Assert.IsTrue(File.Exists(path));
            var names = new Dictionary<string, EmpireBuildingId>
            {
                { "Academy", EmpireBuildingId.Academy }, { "Quarry", EmpireBuildingId.Quarry }, { "Storage", EmpireBuildingId.Storage }, { "Embassy", EmpireBuildingId.Embassy },
                { "Barracks", EmpireBuildingId.Barracks }, { "Training Grounds", EmpireBuildingId.TrainingGrounds }, { "Tree of Knowledge", EmpireBuildingId.TreeOfKnowledge }, { "Prison", EmpireBuildingId.Prison },
            };
            int rows = 0;
            foreach (Match m in Regex.Matches(File.ReadAllText(path), @"\|\s*(\d+)\s*\|\s*([A-Za-z ]+?)\s+(\d+)\s*(?=\|)"))
            {
                string name = m.Groups[2].Value.Trim(); int n = int.Parse(m.Groups[1].Value);
                if (!names.ContainsKey(name) || n < 2 || n > 30) continue;
                Assert.IsTrue(EmpireInterlockRules.TryCastleNeed(n, out EmpireBuildingId b, out int level), "Castle " + n);
                Assert.AreEqual(names[name], b, "Castle " + n); Assert.AreEqual(int.Parse(m.Groups[3].Value), level, "Castle " + n);
                rows++;
            }
            Assert.AreEqual(29, rows, "Castle 2 to 30");
        }

        [Test]
        public void CastleUpgrade_NeedsTheNamedBuilding_AtLevelNMinus1()
        {
            for (int n = 2; n <= 30; n++)
            {
                EmpireInterlockRules.TryCastleNeed(n, out EmpireBuildingId need, out int level);
                Assert.AreEqual(n - 1, level);
                var low = new Dictionary<EmpireBuildingId, int> { { need, level - 1 } };
                EmpireInterlockRules.Requirement r = EmpireInterlockRules.ForUpgrade(Facts(n - 1, 1, 1, low), EmpireBuildingId.Castle, n);
                Assert.IsNotNull(r, "Castle " + n + " with " + need + " at " + (level - 1));
                Assert.AreEqual("Requires " + EmpireInterlockRules.DisplayName(need) + " Lv " + level, r.Text);
                var ok = new Dictionary<EmpireBuildingId, int> { { need, level } };
                Assert.IsNull(EmpireInterlockRules.ForUpgrade(Facts(n - 1, need == EmpireBuildingId.Barracks ? level : 1, 1, ok), EmpireBuildingId.Castle, n), "Castle " + n + " with " + need + " at " + level);
            }
        }

        [Test]
        public void CastleQuote_NamesTheMissingBuilding_AndTheStartRefusesWithTheSameText()
        {
            // Barracks is upgradeable in every build, so this holds in the real build and in the demo build alike
            var p = new PlayerProfile { castleLevel = 5, barracksLevel = 1, gold = 10_000_000, constructionMaterials = 10_000_000 };
            EmpireUpgradeQuote q = EmpireUpgradeQuote.For(p, EmpireBuildingId.Castle);
            Assert.AreEqual(EmpireUpgradeBlock.RequirementNotMet, q.Block);
            Assert.AreEqual("Requires Barracks Lv 5", q.Requirement);
            StringAssert.StartsWith("Requires Barracks Lv 5", q.BlockedMessage(p.castleLevel));
            Assert.IsFalse(EmpireConstructionService.TryStart(p, EmpireBuildingId.Castle, "c", out string error));
            Assert.AreEqual("Requires Barracks Lv 5", error);
            Assert.AreEqual(10_000_000, p.gold, "nothing is charged");
            p.barracksLevel = 5;
            Assert.IsTrue(EmpireUpgradeQuote.For(p, EmpireBuildingId.Castle).Startable);
        }

        // ---------------------------------------------------------------- same tier
        [Test]
        public void SameTier_TheSevenBuildings_CannotPassTheCastleLevel()
        {
            foreach (EmpireBuildingId b in new[] { EmpireBuildingId.Storage, EmpireBuildingId.TrainingGrounds, EmpireBuildingId.Quarry, EmpireBuildingId.Academy, EmpireBuildingId.Embassy, EmpireBuildingId.TreeOfKnowledge, EmpireBuildingId.Prison })
            {
                Assert.IsTrue(EmpireInterlockRules.IsSameTier(b), b.ToString());
                EmpireInterlockRules.Requirement r = EmpireInterlockRules.ForUpgrade(Facts(castle: 4), b, 5);
                Assert.IsNotNull(r, b + " to 5 at Castle 4"); Assert.AreEqual("Requires Castle Lv 5", r.Text); Assert.AreEqual(5, r.CastleLevel);
                Assert.IsNull(EmpireInterlockRules.ForUpgrade(Facts(castle: 5), b, 5), b + " to 5 at Castle 5");
                Assert.IsNull(EmpireInterlockRules.ForUpgrade(Facts(castle: 30), b, 30), b + " to 30 at Castle 30");
            }
        }

        [Test]
        public void GateAndBarracks_KeepTheirOwnMilestoneGates_AndGuildHallStaysFlat()
        {
            Assert.AreEqual("Requires Castle Lv 5", EmpireInterlockRules.ForUpgrade(Facts(castle: 4), EmpireBuildingId.Gate, 3).Text);
            Assert.IsNull(EmpireInterlockRules.ForUpgrade(Facts(castle: 5), EmpireBuildingId.Gate, 3));
            Assert.AreEqual("Requires Castle Lv 29", EmpireInterlockRules.ForUpgrade(Facts(castle: 28), EmpireBuildingId.Gate, 27).Text, "CR-120a floor");
            Assert.AreEqual("Requires Castle Lv 3", EmpireInterlockRules.ForUpgrade(Facts(castle: 2), EmpireBuildingId.Barracks, 5).Text);
            Assert.IsFalse(EmpireInterlockRules.IsSameTier(EmpireBuildingId.Gate)); Assert.IsFalse(EmpireInterlockRules.IsSameTier(EmpireBuildingId.Barracks));
            Assert.IsFalse(EmpireInterlockRules.IsSameTier(EmpireBuildingId.None), "Guild Hall has no upgrade ladder");
        }

        [Test]
        public void SameTier_IsEnforcedByTheStart_WhenTheBuildingIsUpgradeableInThisBuild()
        {
#if MOD_DEMO_DATA
            var request = new EmpireConstructionStartRequest
            {
                BuildingId = EmpireBuildingId.Storage, CurrentBuildingLevel = 3, CastleLevel = 3, AvailableGold = 1_000_000, AvailableMaterials = 100_000_000, ProjectId = "s",
                NowUtcMs = 1_700_000_000_000L, Interlock = Facts(castle: 3),
            };
            EmpireConstructionStartResult blocked = EmpireConstructionRules.TryStart(new EmpireConstructionState(), request);
            Assert.IsFalse(blocked.Ok); Assert.AreEqual("Requires Castle Lv 4", blocked.Error); Assert.AreEqual(0, blocked.MaterialsCharged);
            request.CastleLevel = 4; request.Interlock = Facts(castle: 4);
            Assert.IsTrue(EmpireConstructionRules.TryStart(new EmpireConstructionState(), request).Ok);
#else
            Assert.Pass("the Materials-only buildings cannot be upgraded in a real build (D156); the rule itself is covered on Facts above");
#endif
        }

        // ---------------------------------------------------------------- D313 first-build access
        [Test]
        public void FirstBuild_Quarry_NeedsCastle2_AndStage1_1()
        {
            Assert.AreEqual("Requires Castle Lv 2", EmpireInterlockRules.ForFirstBuild(Facts(castle: 1, cleared: "1-1"), EmpireBuildingKind.Quarry).Text);
            Assert.AreEqual("Requires stage 1-1 cleared", EmpireInterlockRules.ForFirstBuild(Facts(castle: 2), EmpireBuildingKind.Quarry).Text);
            Assert.IsNull(EmpireInterlockRules.ForFirstBuild(Facts(castle: 2, cleared: "1-1"), EmpireBuildingKind.Quarry));
        }

        [Test]
        public void FirstBuild_Storage_NeedsCastle3_AndStage1_3()
        {
            Assert.AreEqual("Requires Castle Lv 3", EmpireInterlockRules.ForFirstBuild(Facts(castle: 2, cleared: "1-3"), EmpireBuildingKind.Storage).Text);
            Assert.AreEqual("Requires stage 1-3 cleared", EmpireInterlockRules.ForFirstBuild(Facts(castle: 3), EmpireBuildingKind.Storage).Text);
            Assert.IsNull(EmpireInterlockRules.ForFirstBuild(Facts(castle: 3, cleared: "1-3"), EmpireBuildingKind.Storage));
        }

        [Test]
        public void FirstBuild_TrainingGrounds_NeedsBarracks5_AndStage1_6()
        {
            Assert.AreEqual("Requires Barracks Lv 5", EmpireInterlockRules.ForFirstBuild(Facts(barracks: 1, cleared: "1-6"), EmpireBuildingKind.TrainingGrounds).Text);
            Assert.AreEqual("Requires stage 1-6 cleared", EmpireInterlockRules.ForFirstBuild(Facts(barracks: 5), EmpireBuildingKind.TrainingGrounds).Text);
            Assert.IsNull(EmpireInterlockRules.ForFirstBuild(Facts(barracks: 5, cleared: "1-6"), EmpireBuildingKind.TrainingGrounds));
        }

        [Test]
        public void FirstBuild_TreeOfKnowledge_NeedsChapter1Cleared()
        {
            Assert.AreEqual("Requires Chapter 1 cleared", EmpireInterlockRules.ForFirstBuild(Facts(), EmpireBuildingKind.TreeOfKnowledge).Text);
            Assert.IsNull(EmpireInterlockRules.ForFirstBuild(Facts(cleared: EmpireInterlockRules.Chapter1FinalStage), EmpireBuildingKind.TreeOfKnowledge));
        }

        [Test]
        public void FirstBuild_Prison_NeedsGate3_AndStage2_3()
        {
            Assert.AreEqual("Requires Gate Lv 3", EmpireInterlockRules.ForFirstBuild(Facts(gate: 1, cleared: "2-3"), EmpireBuildingKind.Prison).Text);
            Assert.AreEqual("Requires stage 2-3 cleared", EmpireInterlockRules.ForFirstBuild(Facts(gate: 3), EmpireBuildingKind.Prison).Text);
            Assert.IsNull(EmpireInterlockRules.ForFirstBuild(Facts(gate: 3, cleared: "2-3"), EmpireBuildingKind.Prison));
        }

        [Test]
        public void FirstBuild_AcademyAndEmbassy_AreAvailableAtStart_AndGuildHallNeedsCastle10AndChapter2()
        {
            Assert.IsNull(EmpireInterlockRules.ForFirstBuild(Facts(), EmpireBuildingKind.Academy));
            Assert.IsNull(EmpireInterlockRules.ForFirstBuild(Facts(), EmpireBuildingKind.Embassy));
            Assert.AreEqual("Requires Castle Lv 10", EmpireInterlockRules.ForFirstBuild(Facts(castle: 9, cleared: EmpireInterlockRules.Chapter2FinalStage), EmpireBuildingKind.GuildHall).Text);
            Assert.AreEqual("Requires Chapter 2 cleared", EmpireInterlockRules.ForFirstBuild(Facts(castle: 10), EmpireBuildingKind.GuildHall).Text);
            Assert.IsNull(EmpireInterlockRules.ForFirstBuild(Facts(castle: 10, cleared: EmpireInterlockRules.Chapter2FinalStage), EmpireBuildingKind.GuildHall));
        }

        [Test]
        public void FirstBuild_ReadsTheRealProfileField_ForStagesCleared()
        {
            var p = new PlayerProfile { castleLevel = 3 };
            Assert.AreEqual("Requires stage 1-3 cleared", EmpireInterlockRules.ForFirstBuild(p, EmpireBuildingKind.Storage).Text);
            p.claimedStageRewardIds.Add("1-3");
            Assert.IsNull(EmpireInterlockRules.ForFirstBuild(p, EmpireBuildingKind.Storage));
        }

        [Test]
        public void TheChapterFinalStages_AreTheLastStagesOfChapters1And2_InTheRealCampaignData()
        {
            string Last(int chapter)
            {
                CampaignStageData last = null;
                foreach (CampaignStageData s in CampaignMapPresenter.GetAllStagesForTests()) if (s.stageId.StartsWith(chapter + "-")) last = s;
                return last?.stageId;
            }
            Assert.AreEqual(EmpireInterlockRules.Chapter1FinalStage, Last(1));
            Assert.AreEqual(EmpireInterlockRules.Chapter2FinalStage, Last(2));
        }

        // ---------------------------------------------------------------- the text
        [Test]
        public void EveryBlockedMessage_NamesWhatIsMissing_NeverABareLocked()
        {
            var texts = new List<string>();
            for (int n = 2; n <= 30; n++)
                texts.Add(EmpireInterlockRules.ForUpgrade(Facts(castle: n - 1, barracks: 1, levels: new Dictionary<EmpireBuildingId, int> { { EmpireInterlockRules.TryCastleNeed(n, out EmpireBuildingId b, out _) ? b : EmpireBuildingId.None, 0 } }), EmpireBuildingId.Castle, n)?.Text);
            foreach (EmpireBuildingKind k in System.Enum.GetValues(typeof(EmpireBuildingKind)))
                texts.Add(EmpireInterlockRules.ForFirstBuild(Facts(), k)?.Text);
            texts = texts.Where(t => t != null).ToList();
            Assert.IsNotEmpty(texts);
            foreach (string t in texts) { StringAssert.StartsWith("Requires ", t); StringAssert.DoesNotContain("Locked", t); }

            var p = new PlayerProfile { castleLevel = 1 };
            EmpireUpgradeQuote gate = EmpireUpgradeQuote.For(p, EmpireBuildingId.Gate);
            Assert.AreEqual(EmpireUpgradeBlock.CastlePrerequisite, gate.Block);
            StringAssert.StartsWith("Requires Castle Lv 5", gate.BlockedMessage(p.castleLevel));
            StringAssert.DoesNotContain("Locked", gate.ButtonLabel());
        }

        [Test]
        public void ARealBuild_DoesNotDemandALevelOfABuildingThePlayerCannotUpgrade()
        {
            EmpireInterlockRules.Facts f = EmpireInterlockRules.Facts.Of(new PlayerProfile());
            Assert.AreEqual(!EmpireUpgradeAvailability.IsDisabled(EmpireBuildingId.Quarry), f.Enforced(EmpireBuildingId.Quarry));
            Assert.IsTrue(f.Enforced(EmpireBuildingId.Barracks), "Barracks upgrades in every build");
        }
    }
}
