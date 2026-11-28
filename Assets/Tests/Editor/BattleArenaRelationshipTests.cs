using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-177 E3 wrote these for the BattleArena V3 grid-piece layout (never run); CR-398 rewrites them for the Battle V4 board that replaced it (CR-298..CR-343: the perspective board with measured slot centres, no chips,
    /// the energy orb in the skill column, the reinforcement column at x 1736). Relationships only, never pixel magnitudes: every slot sits on the canvas and in its row band, the two sides mirror about the centre,
    /// the rails and the action buttons never cover a slot, and the top HUD sits above the first row.
    /// </summary>
    public class BattleArenaRelationshipTests
    {
        private static readonly Rect SafeArea = new Rect(48f, 32f, 1824f, 1016f);

        private static IEnumerable<Rect> AllSlots()
        {
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++) { yield return BattleArenaV3Layout.PlayerSlot(r, c); yield return BattleArenaV3Layout.EnemySlot(r, c); }
        }

        [Test]
        public void EverySlot_StandsInsideTheSafeArea_AndThePlayerSlotInsideItsRowBand()
        {
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                {
                    Rect p = BattleArenaV3Layout.PlayerSlot(r, c), e = BattleArenaV3Layout.EnemySlot(r, c), band = BattleArenaV3Layout.PlayerRowBand(r);
                    foreach (Rect s in new[] { p, e }) Assert.IsTrue(SafeArea.Contains(s.min) && SafeArea.Contains(s.max), "slot " + r + "," + c + " is inside the safe area");
                    // CR-522: on the approved plate the rows are 116 / 137 px apart and a slot cell (the figure with its head room) is about 130 px tall, so two neighbouring cells overlap and no band can hold a whole cell without overlapping its neighbour. What stands in a band is the RING (where the figure's feet are) and the cell's centre line
                    Rect ring = BattleArenaV3Layout.PlinthEllipse(BattleArenaV3Layout.PlayerPlinth(r, c));
                    Assert.IsTrue(band.Contains(ring.min) && band.Contains(ring.max), "the player ring " + ring + " is inside its row band " + band);
                    Assert.IsTrue(band.Contains(p.center), "the player slot's centre is inside its row band");
                }
        }

        [Test]
        public void TheTwoSides_MirrorEachOtherAboutTheCentre_AndNeverOverlap()
        {
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                {
                    Rect p = BattleArenaV3Layout.PlayerSlot(r, c);
                    bool mirrored = false;
                    for (int ec = 0; ec < 3; ec++)
                    {
                        Rect e = BattleArenaV3Layout.EnemySlot(r, ec);
                        if (Mathf.Abs((p.center.x + e.center.x) - 1920f) <= 12f && Mathf.Abs(p.center.y - e.center.y) <= 12f) mirrored = true;
                        Assert.IsFalse(p.Overlaps(e), "a player slot never overlaps an enemy slot");
                    }
                    Assert.IsTrue(mirrored, "player slot " + r + "," + c + " has its mirror on the enemy side of the same row");
                }
        }

        [Test]
        public void TheRowsRecede_BackRowAboveMiddleAboveFront_OnBothSides()
        {
            for (int c = 0; c < 3; c++)
            {
                Assert.Less(BattleArenaV3Layout.PlayerSlot(0, c).center.y, BattleArenaV3Layout.PlayerSlot(1, c).center.y);
                Assert.Less(BattleArenaV3Layout.PlayerSlot(1, c).center.y, BattleArenaV3Layout.PlayerSlot(2, c).center.y);
                Assert.Less(BattleArenaV3Layout.EnemySlot(0, c).center.y, BattleArenaV3Layout.EnemySlot(2, c).center.y);
            }
            Assert.Less(BattleArenaV3Layout.PlayerSlot(0, 0).width, BattleArenaV3Layout.PlayerSlot(2, 0).width, "the back row is drawn smaller than the front row (perspective)");
        }

        [Test]
        public void TheRails_NeverCoverASlot_OrEachOther()
        {
            foreach (Rect slot in AllSlots())
            {
                Rect s = new Rect(slot.x + 14f, slot.y + 14f, slot.width - 28f, slot.height - 28f);      // the cell rect includes transparent margin: the figure itself is the inner part
                // CR-508d: the skill row is at the bottom-left under the board; no slot's figure area reaches it
                Assert.IsFalse(BattleArenaV3Layout.SpellRail.Overlaps(s), "the skill row never sits over a slot");
                Assert.IsFalse(BattleArenaV3Layout.HandPanel.Overlaps(s), "the reinforcement column never covers a slot");
            }
            Assert.IsFalse(BattleArenaV3Layout.SpellRail.Overlaps(BattleArenaV3Layout.HandPanel));
        }

        [Test]
        public void UndoAndConfirm_StayBelowTheGrids_ApartFromEachOther_AndTouchSized()
        {
            Rect undo = BattleArenaV3Layout.UndoRect, confirm = BattleArenaV3Layout.ConfirmRect;
            foreach (Rect s in AllSlots())
            {
                Assert.IsFalse(undo.Overlaps(s)); Assert.IsFalse(confirm.Overlaps(s));
                Assert.Less(s.yMax, undo.y, "the grids end above the action buttons");
            }
            Assert.IsFalse(undo.Overlaps(confirm));
            Assert.GreaterOrEqual(undo.height, BattleArenaV3Layout.MinTouchUndoConfirm); Assert.GreaterOrEqual(confirm.height, BattleArenaV3Layout.MinTouchUndoConfirm);
        }

        [Test]
        public void TheTimeline_SitsAboveTheFirstRow()
        {
            Assert.Less(BattleArenaV3Layout.TimelineBar.yMax, BattleArenaV3Layout.PlayerSlot(0, 0).y, "the top HUD is above the grids");
            Assert.Less(BattleArenaV3Layout.TimelineBar.yMax, BattleArenaV3Layout.EnemySlot(0, 0).y);
        }
    }
}
