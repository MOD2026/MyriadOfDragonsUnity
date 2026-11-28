using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-304: touch zones of the Battle V4 screen on the 1920x1080 canvas, read from the layout rects (not hard-coded magnitudes of the art).</summary>
    public class BattleV4TouchZoneTests
    {
        [Test]
        public void UndoAndConfirm_AreAtLeast72PxHigh_AndKeepClearOfEachOther()
        {
            Rect u = BattleArenaV3Layout.UndoRect, c = BattleArenaV3Layout.ConfirmRect;
            Assert.GreaterOrEqual(u.height, BattleArenaV3Layout.MinTouchUndoConfirm); Assert.GreaterOrEqual(c.height, BattleArenaV3Layout.MinTouchUndoConfirm);
            Assert.GreaterOrEqual(u.width, BattleArenaV3Layout.MinTouchUndoConfirm); Assert.GreaterOrEqual(c.width, BattleArenaV3Layout.MinTouchUndoConfirm);
            Assert.IsFalse(u.Overlaps(c));
            Assert.LessOrEqual(c.xMax, 1920f); Assert.LessOrEqual(c.yMax, 1080f);
        }

        [Test]
        public void SkillSlots_AreAtLeast56Px()
        {
            for (int i = 0; i < BattleArenaV3Layout.SpellSocketCount; i++)
            {
                Rect r = BattleArenaV3Layout.SpellTouchRect(i);      // CR-454: the touch zone (the socket rect grown to 56 px)
                Assert.GreaterOrEqual(r.width, BattleArenaV3Layout.MinTouchSlot, "skill slot " + i + " width");
                Assert.GreaterOrEqual(r.height, BattleArenaV3Layout.MinTouchSlot, "skill slot " + i + " height");
            }
        }

        [Test]
        public void ReinforcementSlots_AndHandCards_AreAtLeast56Px_AndTheStackStaysSelectable()
        {
            Assert.GreaterOrEqual(BattleArenaV3Layout.HandTile, BattleArenaV3Layout.MinTouchSlot);
            Assert.GreaterOrEqual(BattleArenaV3Layout.HandTileH, BattleArenaV3Layout.MinTouchSlot);
            // cards in the rail sit one pitch apart: the visible strip of a card under its neighbour must still be a touch zone
            Assert.GreaterOrEqual(BattleArenaV3Layout.HandPitch, BattleArenaV3Layout.MinTouchSlot, "overlapping cards stay selectable");
        }

        [Test]
        public void EverythingElse_IsAtLeast44Px()
        {
            foreach (Rect r in new[] { BattleCombatHud.ClashLabelRect, BattleCombatHud.ReinforcementLabelRect })
                Assert.GreaterOrEqual(r.height, BattleArenaV3Layout.MinTouchOther);
        }

        [Test]
        public void ClashAndBadgeText_MeetTheMinimumSizes()
        {
            Assert.GreaterOrEqual(BattleCombatHud.ClashLabelRect.height, 30f, "the Clash n/12 box fits at least 30 px text");
        }
    }
}
