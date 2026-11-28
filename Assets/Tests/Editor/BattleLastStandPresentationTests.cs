using System.Collections.Generic;
using NUnit.Framework;
using MyriadOfDragons.Battle;

namespace MyriadOfDragons.Tests
{
    public sealed class BattleLastStandPresentationTests
    {
        [Test] public void FlagOffPreservesCurrentPresentation()
        {
            Assert.AreEqual(LastStandSide.None, BattleLastStandPresentation.SideFor(false, true, false));
            Assert.AreEqual(PresentationTarget.OpponentUnit, BattleLastStandPresentation.TargetFor(false, false));
        }

        [Test] public void EmptyOpponentTargetsAvatarAndIdentifiesLastStand()
        {
            Assert.AreEqual(PresentationTarget.Avatar, BattleLastStandPresentation.TargetFor(false, true));
            Assert.AreEqual(LastStandSide.Enemy, BattleLastStandPresentation.SideFor(true, false, true));
        }

        [Test] public void BothLivingUnitsKeepUnitTargetAndNoLastStand()
        {
            Assert.AreEqual(PresentationTarget.OpponentUnit, BattleLastStandPresentation.TargetFor(true, true));
            Assert.AreEqual(LastStandSide.None, BattleLastStandPresentation.SideFor(true, true, true));
        }

        [Test] public void ScaleAndSlotsRemainDistinct()
        {
            Assert.Less(BattleLastStandPresentation.AvatarScale(0f, false, true), 1.01f);
            Assert.AreEqual(1.3f, BattleLastStandPresentation.AvatarScale(0.4f, false, true), 0.001f);
            Assert.AreEqual(1.3f, BattleLastStandPresentation.AvatarScale(0f, true, true), 0.001f);
            Assert.IsTrue(BattleLastStandPresentation.HasDistinctSlots(new List<int> { 0, 1, 2 }));
            Assert.IsFalse(BattleLastStandPresentation.HasDistinctSlots(new List<int> { 0, 1, 1 }));
        }
    }
}
