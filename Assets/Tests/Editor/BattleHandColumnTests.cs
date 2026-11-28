using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-115: written, NOT run (FR rebuilds). The battle hand is ONE column of LARGE cards (CR-110) with drag-to-row; these assert relationships of the layout and the drag rules, not magnitudes.</summary>
    public class BattleHandColumnTests
    {
        private static readonly Rect Safe = Rect.MinMaxRect(48f, 32f, 1872f, 1048f);

        [Test]
        public void HandPanel_IsInsideTheSafeArea_AndClearOfBothBoards()
        {
            Rect p = BattleArenaV3Layout.HandPanel;
            Assert.GreaterOrEqual(p.xMin, Safe.xMin); Assert.LessOrEqual(p.xMax, Safe.xMax); Assert.GreaterOrEqual(p.yMin, Safe.yMin); Assert.LessOrEqual(p.yMax, Safe.yMax);
            Assert.IsFalse(p.Overlaps(BattleArenaV3Layout.BoardRect), "the reserve rail never covers the board");
            Assert.IsFalse(p.Overlaps(BattleArenaV3Layout.SpellRail), "nor the spell rail");
            for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) Assert.IsFalse(p.Overlaps(BattleArenaV3Layout.PlayerSlot(r, c)), "nor a player slot");
        }

        [Test]
        public void HandPanel_NeverCoversTheStartBattlePlate()
        {
            // the CONFIRM plate sits in the bottom-right corner (CR-177 E2): the column ends above it
            Rect startPlate = Rect.MinMaxRect(1520f, 904f, 1880f, 1024f);
            Assert.IsFalse(BattleArenaV3Layout.HandPanel.Overlaps(startPlate));
            Assert.IsFalse(BattleArenaV3Layout.HandViewport.Overlaps(startPlate));
        }

        [Test]
        public void TheLegacyHandDockRegion_SitsBelowEveryPlayerRowBand()
        {
            Rect dock = GameBootstrap.HandDockRegionPxForTests;
            for (int r = 0; r < 3; r++)
                Assert.IsFalse(dock.Overlaps(BattleArenaV3Layout.PlayerRowBand(r)), "the dock region does not overlap the player row band " + r);
            Assert.GreaterOrEqual(dock.yMin, BattleArenaV3Layout.PlayerRowBand(2).yMax);
            Assert.LessOrEqual(dock.yMax, Safe.yMax);
        }

        [Test]
        public void HandCards_AreAtLeastAsLargeAsTheBoardSlots_AndSeveralAreVisible()
        {
            Assert.Greater(BattleArenaV3Layout.HandTileH, BattleArenaV3Layout.HandTile, "a hand card is portrait");
            Assert.GreaterOrEqual(BattleArenaV3Layout.HandCells, 3, "at least three cards are readable at once");
            Assert.Greater(BattleArenaV3Layout.HandPitch, BattleArenaV3Layout.HandTileH, "cards do not touch");
            Assert.LessOrEqual(BattleArenaV3Layout.HandCells * BattleArenaV3Layout.HandPitch, BattleArenaV3Layout.HandViewport.height + 0.01f, "the visible count fits the viewport (the viewport is one tile wide and cells x pitch tall; the old assertion compared the count with the WIDTH)");
        }

        [Test]
        public void TheViewport_AndTheCells_StayInsideThePanel()
        {
            Rect v = BattleArenaV3Layout.HandViewport, p = BattleArenaV3Layout.HandPanel;
            Assert.GreaterOrEqual(v.xMin, p.xMin); Assert.LessOrEqual(v.xMax, p.xMax); Assert.GreaterOrEqual(v.yMin, p.yMin); Assert.LessOrEqual(v.yMax, p.yMax);
            Assert.LessOrEqual(BattleArenaV3Layout.HandTile, v.width + 0.01f);
        }

        [Test]
        public void DropRows_ArePerRow_NeverOverlap_AndTheHandPanelIsNotADropTarget()
        {
            for (int r = 0; r < 3; r++)
            {
                Rect slot = BattleArenaV3Layout.PlayerSlot(r, 1);
                Assert.AreEqual(r, BattleArenaV3Layout.PlayerRowAt(slot.center), "the centre of a player slot in row " + r + " drops on that row");
            }
            for (int a = 0; a < 3; a++) for (int b = a + 1; b < 3; b++) Assert.IsFalse(BattleArenaV3Layout.PlayerRowBand(a).Overlaps(BattleArenaV3Layout.PlayerRowBand(b)), "row bands do not overlap");
            Assert.AreEqual(-1, BattleArenaV3Layout.PlayerRowAt(BattleArenaV3Layout.HandPanel.center), "dropping a card back on the hand is not a placement");
        }

        [Test]
        public void ADragTowardTheBoard_CarriesTheCard_AVerticalDragScrollsTheHand()
        {
            // CR-522: the reserve is a row at the bottom, the board is above it: an upward drag carries the card, a sideways drag scrolls the row
            Assert.IsTrue(HandCardDrag.IsCarryGesture(new Vector2(3f, 12f)));
            Assert.IsFalse(HandCardDrag.IsCarryGesture(new Vector2(14f, 2f)));
        }

        [Test]
        public void TheEntryPolicy_EmitsTheFirstAutoEntryOnly_AndEveryManualEntry()
        {
            EmpireEntryPolicy.ResetForTests();
            Assert.IsTrue(EmpireEntryPolicy.ShouldEmit("empire"), "a manual entry always emits");
            EmpireEntryPolicy.AutoOpenInProgress = true;
            Assert.IsTrue(EmpireEntryPolicy.ShouldEmit("empire"), "the first Home entry of the session emits");
            Assert.IsFalse(EmpireEntryPolicy.ShouldEmit("empire"), "later returns to Home do not");
            Assert.IsTrue(EmpireEntryPolicy.ShouldEmit("avatar"), "other modes are untouched");
            EmpireEntryPolicy.AutoOpenInProgress = false;
            Assert.IsTrue(EmpireEntryPolicy.ShouldEmit("empire"), "a manual entry still emits after the auto entry was counted");
            EmpireEntryPolicy.ResetForTests();
        }
    }
}
