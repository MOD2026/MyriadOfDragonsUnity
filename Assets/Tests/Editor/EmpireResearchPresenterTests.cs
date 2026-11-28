using System;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;

public sealed class EmpireResearchPresenterTests
{
    [SetUp] public void EnableSandbox() { ReleaseFlags.SetSnapshotForTests(new ReleaseFlags.Snapshot { research_sandbox = true }); }
    [TearDown] public void DisableSandbox() { ReleaseFlags.SetSnapshotForTests(null); }

    [Test]
    public void LayoutPlacesEachBranchInThreeAscendingTiers()
    {
        for (int branch = 0; branch < 4; branch++)
        {
            Assert.Less(EmpireResearchPresenter.NodePosition(branch, 0).y, EmpireResearchPresenter.NodePosition(branch, 1).y);
            Assert.Less(EmpireResearchPresenter.NodePosition(branch, 1).y, EmpireResearchPresenter.NodePosition(branch, 2).y);
        }
    }

    [Test]
    public void StateMovesAvailableToProgressToReadyToDone()
    {
        PlayerProfile profile = new PlayerProfile { gold = 250, academyLevel = 1 };
        ResearchSandboxNode node = AcademyResearchSandbox.DefaultNodes[0];
        Assert.AreEqual(EmpireResearchPresenter.NodeState.Available, EmpireResearchPresenter.StateFor(profile, node, 1));
        AcademyResearchSandbox.Start(profile, node, 1);
        Assert.AreEqual(EmpireResearchPresenter.NodeState.InProgress, EmpireResearchPresenter.StateFor(profile, node, 1));
        Assert.AreEqual(EmpireResearchPresenter.NodeState.ReadyToCollect, EmpireResearchPresenter.StateFor(profile, node, 1 + node.durationSeconds * 1000L));
        AcademyResearchSandbox.Collect(profile.research, node);
        Assert.AreEqual(EmpireResearchPresenter.NodeState.Done, EmpireResearchPresenter.StateFor(profile, node, 1));
    }

    [Test]
    public void LockedNodeCannotBecomeAvailableWithoutGoldOrFreeSlot()
    {
        PlayerProfile profile = new PlayerProfile { gold = 0, academyLevel = 1 };
        profile.research.ownedSlotCount = 1;
        ResearchSandboxNode node = AcademyResearchSandbox.DefaultNodes[0];
        Assert.AreEqual(EmpireResearchPresenter.NodeState.Locked, EmpireResearchPresenter.StateFor(profile, node, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
    }
}
