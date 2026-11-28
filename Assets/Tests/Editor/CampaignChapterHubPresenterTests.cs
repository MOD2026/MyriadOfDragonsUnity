using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;

public sealed class CampaignChapterHubPresenterTests
{
    [TearDown] public void ResetFlags() { MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(null); }
    [Test] public void NullProfileUnlocksOnlyClosedTestChapters()
    { Assert.IsTrue(CampaignChapterHubPresenter.IsChapterUnlockedForTests(null, 1)); Assert.IsTrue(CampaignChapterHubPresenter.IsChapterUnlockedForTests(null, 3)); Assert.IsFalse(CampaignChapterHubPresenter.IsChapterUnlockedForTests(null, 4)); }
    [Test] public void GateLevelsUseCampaignGateRules()
    { var p = new PlayerProfile { gateLevel = 1 }; Assert.IsTrue(CampaignChapterHubPresenter.IsChapterUnlockedForTests(p, 1)); Assert.IsFalse(CampaignChapterHubPresenter.IsChapterUnlockedForTests(p, 2)); p.gateLevel = 3; Assert.IsTrue(CampaignChapterHubPresenter.IsChapterUnlockedForTests(p, 2)); p.gateLevel = 6; Assert.IsTrue(CampaignChapterHubPresenter.IsChapterUnlockedForTests(p, 3)); }
    [Test] public void ChapterCardsStayInsideLandscapeCanvas()
    { for (int i = 1; i <= 18; i++) { Rect r = CampaignChapterHubPresenter.ChapterCardRectForTests(i); Assert.LessOrEqual(r.xMax, 1920f); Assert.LessOrEqual(r.yMax, 1040f); } }
    [Test] public void ChapterCapLimitsEnterableChaptersAtGateLevels()
    {
        var p = new PlayerProfile { gateLevel = 12 };
        var cap1 = MyriadOfDragons.Metagame.ReleaseFlags.Defaults(false); cap1.max_chapter = 1;
        MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(cap1);
        Assert.IsTrue(CampaignChapterHubPresenter.IsChapterUnlockedForTests(p, 1)); Assert.IsFalse(CampaignChapterHubPresenter.IsChapterUnlockedForTests(p, 2));
        var cap3 = MyriadOfDragons.Metagame.ReleaseFlags.Defaults(false); cap3.max_chapter = 3;
        MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(cap3);
        p.gateLevel = 6; Assert.IsTrue(CampaignChapterHubPresenter.IsChapterUnlockedForTests(p, 3)); Assert.IsFalse(CampaignChapterHubPresenter.IsChapterUnlockedForTests(p, 4));
        var cap18 = MyriadOfDragons.Metagame.ReleaseFlags.Defaults(false); cap18.max_chapter = 18;
        MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(cap18);
        p.gateLevel = 12; Assert.IsTrue(CampaignChapterHubPresenter.IsChapterUnlockedForTests(p, 4));
    }
}
