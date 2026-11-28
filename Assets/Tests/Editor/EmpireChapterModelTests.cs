using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-113: written, NOT run (no test runs without a named decision). Plain logic of the Chapter 1 chain.</summary>
    public class EmpireChapterModelTests
    {
        private static List<CampaignStageData> Chapter() => EmpireChapterModel.Chapter1(CampaignMapPresenter.GetAllStagesForTests());

        [Test]
        public void FreshProfile_StartsAtWinStage11()
        {
            var p = new PlayerProfile();
            List<ChapterRow> rows = EmpireChapterModel.Build(p, Chapter());
            Assert.AreEqual(6, rows.Count);
            Assert.AreEqual("win_1_1", EmpireChapterModel.Current(rows).Id);
            Assert.AreEqual("Win Stage 1-1 - 0/1", EmpireChapterModel.ProgressText(EmpireChapterModel.Current(rows)));
        }

        [Test]
        public void ClearingStage11_MovesTheObjectiveToThePlacementRow()
        {
            var p = new PlayerProfile(); p.claimedStageRewardIds.Add("1-1");
            // CR-131 (D394): a new profile already has its Barracks placed, so after 1-1 the objective moves past the placement row
            Assert.AreEqual("continue", EmpireChapterModel.Current(EmpireChapterModel.Build(p, Chapter())).Id);
            // a profile whose Barracks is not placed gets the placement row
            p.buildingPlacements = System.Array.FindAll(p.buildingPlacements, b => b == null || b.buildingId != EmpireBuildingKind.Barracks);
            Assert.AreEqual("place_barracks", EmpireChapterModel.Current(EmpireChapterModel.Build(p, Chapter())).Id);
        }

        [Test]
        public void TheChapterFinale_IsReadFromTheCampaignData_NotHardcoded()
        {
            List<CampaignStageData> chapter = Chapter();
            CampaignStageData finale = EmpireChapterModel.ChapterFinale(chapter);
            List<List<CampaignStageData>> groups = CampaignBigStages.Group(chapter);
            Assert.AreSame(groups[groups.Count - 1].Last(), finale);
            var p = new PlayerProfile(); p.claimedStageRewardIds.Add(finale.stageId);
            Assert.IsTrue(EmpireChapterModel.Build(p, chapter).Single(r => r.Id == "clear_chapter").Done);
        }

        [Test]
        public void TheModel_GrantsNothing_AndChangesNoProfileField()
        {
            var p = new PlayerProfile(); int gold = p.gold, mats = p.constructionMaterials, gems = p.gems, stamina = p.stamina; int cleared = p.claimedStageRewardIds.Count;
            EmpireChapterModel.Build(p, Chapter());
            Assert.AreEqual(gold, p.gold); Assert.AreEqual(mats, p.constructionMaterials); Assert.AreEqual(gems, p.gems); Assert.AreEqual(stamina, p.stamina); Assert.AreEqual(cleared, p.claimedStageRewardIds.Count);
        }

        [Test]
        public void Wording_FollowsD367()
        {
            Assert.AreEqual("CHAPTER PROGRESS", EmpireChapterModel.Title);
            Assert.AreEqual("Uses existing campaign reward. No additional reward.", EmpireChapterModel.NoExtraReward);
            Assert.AreEqual("Progress Complete - Continue", EmpireChapterModel.StepDoneLabel);
            foreach (string banned in new[] { "Quest Reward", "Bonus Reward", "Claim Chapter Prize" })
                foreach (string s in new[] { EmpireChapterModel.CollectLabelReady, EmpireChapterModel.CollectLabelCampaign, EmpireChapterModel.StepDoneLabel, EmpireChapterModel.NoExtraReward })
                    StringAssert.DoesNotContain(banned, s);
        }

        [Test]
        public void ALaterChapter_StageRowCountsItsOwnWin_AndTheClearRowCountsTheChapter()
        {
            // CR-507b: Win Stage 2-1 is 0/1 (1/1 once cleared); the chapter-wide count (cleared / stage total) is on the Clear Chapter row
            List<CampaignStageData> ch2 = EmpireChapterModel.StagesOfChapter(CampaignMapPresenter.GetAllStagesForTests(), 2);
            Assert.Greater(ch2.Count, 1, "Setup: chapter 2 has stages in the campaign data");
            var p = new PlayerProfile();
            List<ChapterRow> rows = EmpireChapterModel.BuildFor(p, ch2, 2);
            ChapterRow stage = rows.First(r => r.Id == "next_stage"), clear = rows.First(r => r.Id == "clear_chapter");
            StringAssert.StartsWith("Win Stage " + ch2[0].stageId, stage.Title);
            StringAssert.EndsWith("0/1", EmpireChapterModel.ProgressText(stage));
            StringAssert.EndsWith("0/" + ch2.Count, EmpireChapterModel.ProgressText(clear));

            p.claimedStageRewardIds.Add(ch2[0].stageId);      // the first stage cleared: the stage row moves on to the next stage and is again 0/1; the chapter count is 1 of the total
            rows = EmpireChapterModel.BuildFor(p, ch2, 2);
            StringAssert.StartsWith("Win Stage " + ch2[1].stageId, rows.First(r => r.Id == "next_stage").Title);
            StringAssert.EndsWith("0/1", EmpireChapterModel.ProgressText(rows.First(r => r.Id == "next_stage")));
            StringAssert.EndsWith("1/" + ch2.Count, EmpireChapterModel.ProgressText(rows.First(r => r.Id == "clear_chapter")));

            foreach (CampaignStageData s in ch2) p.claimedStageRewardIds.Add(s.stageId);      // every stage cleared
            ChapterRow done = EmpireChapterModel.BuildFor(p, ch2, 2).First(r => r.Id == "next_stage");
            Assert.IsTrue(done.Done); StringAssert.EndsWith("1/1", EmpireChapterModel.ProgressText(done));
        }
    }
}
