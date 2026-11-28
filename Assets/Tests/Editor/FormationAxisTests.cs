using NUnit.Framework;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1177 (P1177): a lane is a column (Front nearest the centre), its slots run top to bottom; lane and slot numbers keep their meaning.</summary>
    public sealed class FormationAxisTests
    {
        [Test]
        public void Front_IsTheColumnNearestTheCentre_Back_TheLeftMost()
        {
            Assert.AreEqual(2, FormationAxis.ColumnOf(0), "Front = the right column of the player's half");
            Assert.AreEqual(1, FormationAxis.ColumnOf(1));
            Assert.AreEqual(0, FormationAxis.ColumnOf(2), "Back = the left-most column");
        }

        [Test]
        public void SlotsRunTopToBottom_InsideTheLanesColumn()
        {
            for (int lane = 0; lane < 3; lane++)
                for (int slot = 0; slot < 3; slot++)
                {
                    var (row, col) = FormationAxis.Cell(lane, slot);
                    Assert.AreEqual(slot, row, "slot 0 is the top row"); Assert.AreEqual(FormationAxis.ColumnOf(lane), col);
                }
        }

        [Test]
        public void TheMappingRoundTrips_ForEveryCell_SoSavedLaneAndSlotNumbersAreUnchanged()
        {
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 3; col++)
                {
                    var (lane, slot) = FormationAxis.LaneSlotOf(row, col);
                    var (r2, c2) = FormationAxis.Cell(lane, slot);
                    Assert.AreEqual(row, r2); Assert.AreEqual(col, c2);
                }
        }
    }
}
