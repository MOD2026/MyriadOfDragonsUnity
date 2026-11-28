using MyriadOfDragons.Battle;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-1177 / CR-1188 (P1177, P1188): the axis of the Formation board. A LANE is a COLUMN: Front is the column nearest the centre (the right column on the player's half), Middle the next, Back the left-most; the SLOTS of a lane
    /// run top to bottom. Lane and slot numbers in the save data do not change. The column of a lane comes from FR's single mapping, <see cref="BoardMap"/> (FR-1176), so the Formation screen and the Battle board can never disagree;
    /// this class only adds the Formation tab's row / column vocabulary on top of it (no mapping math of its own).
    /// </summary>
    public static class FormationAxis
    {
        public const int LaneCount = 3, SlotCount = 3;

        /// <summary>The board column of a lane (player half): <see cref="BoardMap.ColumnFor"/>.</summary>
        public static int ColumnOf(int laneIndex) => BoardMap.ColumnFor(false, (Lane)Mathf.Clamp(laneIndex, 0, LaneCount - 1));

        /// <summary>The board cell (row, column) of a lane's slot: the slot is the row from the top, the lane is the column.</summary>
        public static (int row, int col) Cell(int laneIndex, int slot) => (Mathf.Clamp(slot, 0, SlotCount - 1), ColumnOf(laneIndex));

        /// <summary>The inverse, by search over <see cref="BoardMap"/>: the lane index and slot of a board cell.</summary>
        public static (int laneIndex, int slot) LaneSlotOf(int row, int col)
        {
            for (int lane = 0; lane < LaneCount; lane++) if (ColumnOf(lane) == Mathf.Clamp(col, 0, LaneCount - 1)) return (lane, Mathf.Clamp(row, 0, SlotCount - 1));
            return (0, Mathf.Clamp(row, 0, SlotCount - 1));
        }
    }
}
