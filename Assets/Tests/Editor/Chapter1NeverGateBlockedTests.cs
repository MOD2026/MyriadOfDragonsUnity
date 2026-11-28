using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    public class Chapter1NeverGateBlockedTests
    {
        [Test]
        public void Chapter1_IsNeverGateBlocked_ForAnyStoredGateLevel_ButChapter2StillNeedsGateL3()
        {
            foreach (int gate in new[] { -1, 0, 1, 2 })
            {
                Assert.IsTrue(PlayerEmpireData.IsCampaignChapterAllowedByGate(gate, 1), $"Chapter 1 must never be Gate-blocked (gateLevel {gate}).");
                Assert.IsFalse(PlayerEmpireData.IsCampaignChapterAllowedByGate(gate, 2), $"Chapter 2 needs Gate L3 (gateLevel {gate}).");
            }
            Assert.IsTrue(PlayerEmpireData.IsCampaignChapterAllowedByGate(3, 2));
        }

        [Test]
        public void Stage1_1_IsNotGateBlockedOnAStaleZeroGateProfile_AndStage2_1Is()
        {
            var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MoDCh1Gate_" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(dir);
            SaveSystem.OverrideRootDirectoryForTests(dir);
            try
            {
                SaveSystem.ResetCurrentProfileForTests();
                SaveSystem.CurrentProfile.gateLevel = 0;
                Assert.IsFalse(CampaignMapPresenter.IsStageBlockedByGateForTests(CampaignMapPresenter.GetStageForTests("1-1")),
                    "Stage 1-1 must never redirect to a Gate upgrade.");
                Assert.IsTrue(CampaignMapPresenter.IsStageBlockedByGateForTests(CampaignMapPresenter.GetStageForTests("2-1")),
                    "Stage 2-1 is still Gate-blocked below Gate L3.");
            }
            finally
            {
                SaveSystem.ClearRootDirectoryOverride();
                SaveSystem.ResetCurrentProfileForTests();
                System.IO.Directory.Delete(dir, true);
            }
        }
    }
}
