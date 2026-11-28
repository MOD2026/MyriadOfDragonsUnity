using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-464 guards: unit numbers appear at their unit, every number stays on the canvas, HUD-band numbers keep their rule. Written without a Unity run (cr-440 has no Library): NOT compiled or run here.</summary>
    public class FloatingNumberPlacementTests
    {
        private static readonly Vector2 Box = new Vector2(140f, 60f);
        private static Vector2 RootCentred(Rect cell) => new Vector2(cell.center.x - 960f, 540f - cell.center.y);

        [Test]
        public void ANumber_OverAUnitInTheLowerHalf_StaysNearItsOwnSlot()
        {
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 3; col++)
                    foreach (Rect cell in new[] { BattleArenaV3Layout.PlayerPlinth(row, col), BattleArenaV3Layout.EnemyPlinth(row, col) })
                    {
                        Vector2 unit = RootCentred(cell), wanted = unit + new Vector2(0f, 70f);      // what the unit number call passes
                        Vector2 at = FloatingNumberPlacement.Place(wanted, true, Box);
                        Assert.Less((at - unit).magnitude, 110f, "row " + row + " col " + col + ": the number is within a small distance of its slot");
                        Assert.AreEqual(wanted.y, at.y, 0.001f, "no lifting to the HUD band");
                    }
            Assert.Less(RootCentred(BattleArenaV3Layout.PlayerPlinth(2, 0)).y, 0f, "the front row IS in the lower half (the case that used to be lifted to y = 70)");
        }

        [Test]
        public void NoNumber_LeavesTheCanvas_AndAUnitNumberKeepsItsWholeBoxInside()
        {
            foreach (Vector2 far in new[] { new Vector2(5000f, 5000f), new Vector2(-5000f, -5000f), new Vector2(950f, -535f), new Vector2(-955f, 538f) })
            {
                Vector2 at = FloatingNumberPlacement.Place(far, true, Box);
                Assert.LessOrEqual(at.x + Box.x * 0.5f, FloatingNumberPlacement.CanvasHalfWidth); Assert.GreaterOrEqual(at.x - Box.x * 0.5f, -FloatingNumberPlacement.CanvasHalfWidth);
                Assert.LessOrEqual(at.y + Box.y * 0.5f, FloatingNumberPlacement.CanvasHalfHeight); Assert.GreaterOrEqual(at.y - Box.y * 0.5f, -FloatingNumberPlacement.CanvasHalfHeight);
            }
            Vector2 inside = new Vector2(100f, -50f);
            Assert.AreEqual(inside, FloatingNumberPlacement.Place(inside, true, Box), "a number already inside is not moved");
        }

        [Test]
        public void TheOtherNumbersOnTheRoot_KeepTodaysRule_NeverLowerThan70()
        {
            Assert.AreEqual(70f, FloatingNumberPlacement.Place(new Vector2(0f, 0f), false, Box).y, "the start banner, centred");
            Assert.AreEqual(70f, FloatingNumberPlacement.Place(new Vector2(10f, -300f), false, Box).y);
            Assert.AreEqual(437f + 64f, FloatingNumberPlacement.Place(new Vector2(-842f, 437f + 64f), false, Box).y, "the avatar number above the band is untouched (it is not clamped to the canvas either, as today)");
            Assert.AreEqual(-842f, FloatingNumberPlacement.Place(new Vector2(-842f, 501f), false, Box).x);
        }
    }
}
