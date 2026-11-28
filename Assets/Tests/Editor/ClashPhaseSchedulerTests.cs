using NUnit.Framework;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class ClashPhaseSchedulerTests
    {
        [Test] public void SixSecondPlanHasAuthoredBeatsAndShortLaneRead()
        { ClashPhaseSchedule s = ClashPhaseSchedule.Build(1f, false, false); Assert.Greater(s.AuthoredMs, s.LaneReadMs * 3); Assert.LessOrEqual(s.AuthoredMs, ClashPhaseSchedule.ActiveLaneBudgetMs); Assert.LessOrEqual(s.LaneReadMs, 600); }
        [Test] public void DoubleSpeedHalvesThePhaseDurations()
        { Assert.AreEqual(ClashPhaseSchedule.Build(1f, false, false).AuthoredMs / 2, ClashPhaseSchedule.Build(2f, false, false).AuthoredMs); }
        [Test] public void EmptyLaneHasOnlyLaneRead()
        { ClashPhaseSchedule s = ClashPhaseSchedule.Build(1f, true, false); Assert.AreEqual(s.AnticipationMs + s.LaneReadMs, s.AuthoredMs); }
        [Test] public void SkipIsPresentationOnly()
        { Assert.IsTrue(ClashPhaseSchedule.ShouldSkipPresentation(true)); Assert.IsFalse(ClashPhaseSchedule.ShouldSkipPresentation(false)); }
        [Test] public void ActiveLaneOrderIsFrontMiddleBackAndSkipsEmpty()
        { CollectionAssert.AreEqual(new[] { 0, 2 }, ClashPhaseSchedule.ActiveLaneOrder(true, false, true)); }
        [Test] public void PresentationTimeIsTheSumOfActiveLaneBudgets()
        { Assert.AreEqual(10500, ClashPhaseSchedule.TotalPresentationMs(3, 1f)); Assert.AreEqual(5250, ClashPhaseSchedule.TotalPresentationMs(3, 2f)); }
        [Test] public void SchedulerDoesNotRepresentCombatOutcome()
        { Assert.AreEqual(0, ClashPhaseSchedule.TotalPresentationMs(0, 1f)); Assert.AreEqual(3500, ClashPhaseSchedule.TotalPresentationMs(1, 1f)); }
        [Test] public void LaneWindowsAreSequentialAndSumToTotal()
        {
            ClashPhaseSchedule.LaneWindow[] windows = ClashPhaseSchedule.BuildLaneWindows(3, 1f);
            Assert.AreEqual(ClashPhaseSchedule.TotalPresentationMs(3, 1f), windows[windows.Length - 1].EndMs);
            for (int i = 1; i < windows.Length; i++) Assert.AreEqual(windows[i - 1].EndMs, windows[i].StartMs);
        }
    }
}
