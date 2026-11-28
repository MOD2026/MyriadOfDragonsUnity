using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-483: the placing screen's AUTO FORMATION, ready bar and lane legend do not overlap the tray, the board or each other. Plain rects; not compiled or run here.</summary>
    public class BattleHudPlacingTests
    {
        private static readonly Rect Canvas = new Rect(0f, 0f, 1920f, 1080f);

        [Test]
        public void AutoFormation_StandsBesideTheStartCheck_InsideTheCanvas_ClearOfTheTrayAndTheButtons()
        {
            Rect a = BattleHudPlacing.AutoFormationRect;
            Assert.IsTrue(Canvas.Contains(new Vector2(a.xMin, a.yMin)) && Canvas.Contains(new Vector2(a.xMax, a.yMax)));
            Assert.LessOrEqual(a.xMax, BattleArenaV3Layout.UndoRect.xMin, "left of UNDO"); Assert.IsFalse(a.Overlaps(BattleArenaV3Layout.UndoRect)); Assert.IsFalse(a.Overlaps(BattleArenaV3Layout.ConfirmRect));
            for (int i = 0; i < 5; i++) Assert.IsFalse(a.Overlaps(BattleArenaV3Layout.TrayCell(i)), "tray cell " + i);
            Assert.IsFalse(a.Overlaps(BattleArenaV3Layout.HandPanel));
            Assert.AreEqual("battle.auto_toggle", BattleHudPlacing.AutoLabelKey);
        }

        [Test]
        public void TheReadyBar_IsOneLineAboveTheBoard_ClearOfTheTrayTheLegendAndTheTimeline()
        {
            Rect bar = BattleHudPlacing.ReadyBarRect;
            Assert.LessOrEqual(bar.height, 40f, "one line"); Assert.LessOrEqual(bar.yMax, BattleArenaV3Layout.BlueGridPiece.yMin, "above the board");
            Assert.GreaterOrEqual(bar.yMin, BattleArenaV3Layout.TimelineBar.yMax, "below the timeline");
            for (int i = 0; i < 3; i++) Assert.IsFalse(bar.Overlaps(BattleLaneLegend.PlateRect(i)));
            for (int i = 0; i < 5; i++) Assert.IsFalse(bar.Overlaps(BattleArenaV3Layout.TrayCell(i)));
        }

        [Test]
        public void TheLegendPlates_SitJustBelowTheBoardEdge_AboveTheTray()
        {
            float boardBottom = Mathf.Max(BattleArenaV3Layout.PlinthEllipse(BattleArenaV3Layout.PlayerPlinth(2, 0)).yMax, BattleArenaV3Layout.PlinthEllipse(BattleArenaV3Layout.PlayerPlinth(2, 2)).yMax);
            for (int i = 0; i < 3; i++)
            {
                Rect r = BattleLaneLegend.PlateRect(i);
                Assert.GreaterOrEqual(r.yMin, boardBottom); Assert.LessOrEqual(r.yMin, boardBottom + 3f, "just below the edge");
                Assert.LessOrEqual(r.yMax, BattleArenaV3Layout.TrayCell(0).yMin, "above the tray");
            }
        }
    }
}
