using NUnit.Framework;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests.Editor
{
    public sealed class CampaignTwoLevelTests
    {
        [Test]
        public void BigStageGroupingHasSixLevelOneEntriesForChapterTwelve()
        {
            var stages = new System.Collections.Generic.List<CampaignStageData>();
            for (int i = 1; i <= 12; i++)
                stages.Add(new CampaignStageData("1-" + i, "T", "E", "", "D", 0, 0));
            var groups = CampaignBigStages.Group(stages);
            Assert.That(groups.Count, Is.EqualTo(6));
            Assert.That(groups[0].Count, Is.LessThanOrEqualTo(5));
            Assert.That(groups[5].Count, Is.LessThanOrEqualTo(5));
        }

        [Test]
        public void AuditTourOrderIsStableAndUnique()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (string label in ScreenTour.Order) Assert.That(seen.Add(label), Is.True, label);
        }
    }
}
