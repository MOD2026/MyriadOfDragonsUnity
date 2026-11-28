using MyriadOfDragons.Empire;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-475: which bubble each plate state shows. Plain logic; not compiled or run here.</summary>
    public class HomeBuildingBubblesTests
    {
        [Test]
        public void EveryPlateState_ShowsTheRightBubble()
        {
            Assert.AreEqual(HomeBubbleKind.Timer, HomeBuildingBubbles.KindFor(EmpireBuildingPlateState.Construction));
            Assert.AreEqual(HomeBubbleKind.Upgrade, HomeBuildingBubbles.KindFor(EmpireBuildingPlateState.UpgradeAvailable));
            foreach (EmpireBuildingPlateState s in new[] { EmpireBuildingPlateState.Idle, EmpireBuildingPlateState.ReadyToCollect, EmpireBuildingPlateState.InsufficientResources, EmpireBuildingPlateState.MaxLevel })
                Assert.AreEqual(HomeBubbleKind.None, HomeBuildingBubbles.KindFor(s), s.ToString());
        }

        [Test]
        public void ANullProfile_ShowsNothing()
        {
            Assert.AreEqual(string.Empty, HomeBuildingBubbles.TextFor(null, EmpireBuildingKind.Castle, 0L, out HomeBubbleKind b));
            Assert.AreEqual(HomeBubbleKind.None, b);
        }
    }
}
