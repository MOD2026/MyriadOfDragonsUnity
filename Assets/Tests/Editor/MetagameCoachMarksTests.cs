using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI.GuidedTutorial;

public sealed class MetagameCoachMarksTests
{
    [SetUp] public void SetUp() { MetagameCoachMarks.ClearAll(); }
    [TearDown] public void TearDown() { MetagameCoachMarks.ClearAll(); }

    [Test] public void FlowAdvancesAndSkipAreSupported()
    {
        var flow = MetagameCoachMarks.BuildFlowForTests("lineup");
        Assert.AreEqual(4, flow.StepCount); flow.Start(); Assert.AreEqual(0, flow.Index);
        Assert.IsTrue(flow.Continue()); Assert.AreEqual(1, flow.Index); flow.Skip();
        Assert.AreEqual(TutorialFlowState.Skipped, flow.State);
    }

    [Test] public void SeenFlagPersistsAndReplayClears()
    {
        Assert.IsFalse(MetagameCoachMarks.HasSeen("evolution"));
        MetagameCoachMarks.MarkSeenForTests("evolution");
        Assert.IsTrue(MetagameCoachMarks.HasSeen("evolution"));
        MetagameCoachMarks.ClearAll(); Assert.IsFalse(MetagameCoachMarks.HasSeen("evolution"));
    }

    [Test] public void SettingsReplayClearsAllCoachFlags()
    {
        MetagameCoachMarks.MarkSeenForTests("lineup");
        MetagameCoachMarks.MarkSeenForTests("war_room");
        MetagameCoachMarks.ClearAll();
        Assert.IsFalse(MetagameCoachMarks.HasSeen("lineup"));
        Assert.IsFalse(MetagameCoachMarks.HasSeen("war_room"));
    }
}
