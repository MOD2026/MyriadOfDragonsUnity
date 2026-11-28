using NUnit.Framework;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class ClosedTestCampaignCapTests
    {
        [TearDown]
        public void ResetFlags() => ReleaseFlags.SetSnapshotForTests(null);

        [Test]
        public void ClosedTestDefaultHidesChaptersAboveThree()
        {
            ReleaseFlags.SetSnapshotForTests(null);
            Assert.IsNull(CampaignMapPresenter.GetNextStageId("3-30"));
            Assert.IsFalse(CampaignMapPresenter.IsStageWithinChapterCap("4-1"));
        }
    }
}
