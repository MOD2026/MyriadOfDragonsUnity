using System.Reflection;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-454 guards (relationships, not magnitudes). Written without a Unity run (cr-440 has no Library): NOT compiled or run here.</summary>
    public class BattleClashFixTests
    {
        private const float RailArtRightFraction = 242f / 250f;      // SkillColumn_Frame.png: the painted art ends at x = 242 of 250

        [Test]
        public void TheSpellRail_NeverCoversAPaintedPlayerRecess()
        {
            Rect rail = BattleArenaV3Layout.SpellRail;
            float artRight = rail.x + RailArtRightFraction * rail.width;
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 3; col++)
                {
                    Rect recess = BattleArenaV3Layout.PlinthEllipse(BattleArenaV3Layout.PlayerPlinth(row, col));
                    bool sharesRows = rail.yMax > recess.yMin && rail.yMin < recess.yMax;
                    if (sharesRows) Assert.LessOrEqual(artRight, recess.xMin, "the rail art must stay left of the recess at row " + row + " col " + col);
                }
        }

        [Test]
        public void TheSpellRail_StaysBelowTheTopHud_AndKeepsEverySkillTouchZoneAtMinimumSize()
        {
            Assert.GreaterOrEqual(BattleArenaV3Layout.SpellRail.yMin, 250f, "below the home button");
            for (int i = 0; i < BattleArenaV3Layout.SpellSocketCount; i++)
            {
                Rect t = BattleArenaV3Layout.SpellTouchRect(i);
                Assert.GreaterOrEqual(Mathf.Min(t.width, t.height), BattleArenaV3Layout.MinTouchSlot);
                Assert.IsTrue(t.Contains(BattleArenaV3Layout.SpellSocketRect(i).center));
            }
        }

        [Test]
        public void TheTicker_SitsBelowTheClashLabel_WithoutOverlap()
        {
            Assert.IsFalse(BattleCombatHud.TickerRect.Overlaps(BattleCombatHud.ClashLabelRect));
            Assert.GreaterOrEqual(BattleCombatHud.TickerRect.yMin, BattleCombatHud.ClashLabelRect.yMax);
        }

        [Test]
        public void ANonReadableTexture_NeverThrowsFromTheFlashSilhouette_AndIsNotRetried()
        {
            var tex = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            tex.Apply(false, true);      // makeNoLongerReadable: GetPixels32 now throws ArgumentException, which the old catch (UnityException) let escape
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0f));
            MethodInfo m = typeof(StandeeVisual).GetMethod("SilhouetteOf", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(m);
            try
            {
                Assert.IsNull(m.Invoke(null, new object[] { sprite }));
                Assert.IsNull(m.Invoke(null, new object[] { sprite }), "second call: cached as unavailable");
            }
            finally { Object.DestroyImmediate(sprite); Object.DestroyImmediate(tex); }
        }
    }
}
