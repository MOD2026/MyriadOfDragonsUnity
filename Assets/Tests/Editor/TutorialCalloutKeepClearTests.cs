using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-517 (QA row: tutorial battle hint over the hand cards): the tutorial callout is placed with the arena's hand tray as a keep-clear block (GameBootstrap.CollectTutorialKeepClearRects now adds it). With that block the placed bubble and avatar never overlap the tray or the target, for a target on any tray tile. Written, NOT run.</summary>
    public class TutorialCalloutKeepClearTests
    {
        private static Rect TrayBlock()
        {
            Rect block = BattleArenaV3Layout.TrayCell(0);
            for (int i = 1; i < BattleArenaV3Layout.TrayCount; i++) { Rect r = BattleArenaV3Layout.TrayCell(i); block = Rect.MinMaxRect(Mathf.Min(block.xMin, r.xMin), Mathf.Min(block.yMin, r.yMin), Mathf.Max(block.xMax, r.xMax), Mathf.Max(block.yMax, r.yMax)); }
            return block;
        }

        [Test]
        public void ForAnyTrayTileTarget_TheCalloutAndItsAvatarStayOffTheTrayAndTheTarget()
        {
            Rect block = TrayBlock();
            Vector2 bubble = new Vector2(520f, 120f), avatar = TutorialCalloutView.AvatarBustSize;
            for (int i = 0; i < BattleArenaV3Layout.TrayCount; i++)
            {
                Rect target = BattleArenaV3Layout.TrayCell(i);
                CalloutPlacement p = TutorialCalloutLayout.Place(target, bubble, avatar, new[] { block });
                Assert.IsFalse(p.Bubble.Overlaps(block), "tile " + i + ": the speech bubble " + p.Bubble + " is off the tray " + block);
                Assert.IsFalse(p.Avatar.Overlaps(block), "tile " + i + ": the avatar " + p.Avatar + " is off the tray");
                Assert.IsFalse(p.Footprint.Overlaps(target), "tile " + i + ": and off its own target");
                Assert.IsTrue(TutorialCalloutLayout.SafeArea.Contains(p.Footprint.min) && TutorialCalloutLayout.SafeArea.Contains(p.Footprint.max), "tile " + i + ": inside the safe area");
            }
        }
    }
}
