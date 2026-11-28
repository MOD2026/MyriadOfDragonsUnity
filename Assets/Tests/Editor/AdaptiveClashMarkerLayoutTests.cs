using MyriadOfDragons.UI;
using NUnit.Framework;

public sealed class AdaptiveClashMarkerLayoutTests
{
    [Test] public void LayoutHasOneMarkerPerTargetAndCurrentIsWithinIt()
    {
        AdaptiveClashMarkerLayout l = AdaptiveClashMarkerLayout.Build(18, 7);
        Assert.AreEqual(18, l.Count); Assert.AreEqual(6, l.CurrentIndex); Assert.Less(l.CurrentIndex, l.Count);
    }

    [Test] public void LayoutClampsToAdaptiveCapAndStarPipsAreOrdered()
    {
        AdaptiveClashMarkerLayout l = AdaptiveClashMarkerLayout.Build(40, 28);
        Assert.AreEqual(28, l.Count); Assert.LessOrEqual(l.ThreeStarPip, l.TwoStarPip); Assert.Less(l.TwoStarPip, l.Count);
    }

    [Test] public void FormationHasNoCurrentMarker()
    {
        Assert.AreEqual(-1, AdaptiveClashMarkerLayout.Build(10, 0).CurrentIndex);
    }
}
