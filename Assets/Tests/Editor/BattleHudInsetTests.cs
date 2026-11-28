using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-923 (P923): the Battle HUD band mapping into the inset frame.</summary>
    public sealed class BattleHudInsetTests
    {
        [Test]
        public void MapAnchor_IsTheIdentity_WithNoInset()
        {
            Assert.AreEqual(0.37f, CanvasFrameInsets.MapAnchor(0.37f, 1920f, 0f, 0f), 1e-6f);
            Vector2 p = CanvasFrameInsets.MapAnchor(new Vector2(0.2f, 0.9f), new Vector2(1920f, 1080f), Vector4.zero);
            Assert.AreEqual(0.2f, p.x, 1e-6f); Assert.AreEqual(0.9f, p.y, 1e-6f);
        }

        [Test]
        public void MapAnchor_PutsTheEdgesOnTheInsets_AndKeepsTheFrameWidth()
        {
            // a 2400 wide canvas with the 1920 frame centred: 240 each side
            float left = CanvasFrameInsets.MapAnchor(0f, 2400f, 240f, 240f), right = CanvasFrameInsets.MapAnchor(1f, 2400f, 240f, 240f);
            Assert.AreEqual(240f / 2400f, left, 1e-6f); Assert.AreEqual(2160f / 2400f, right, 1e-6f);
            Assert.AreEqual(1920f, (right - left) * 2400f, 0.01f, "a full-width band is exactly the frame wide");
            Assert.AreEqual(0.5f, CanvasFrameInsets.MapAnchor(0.5f, 2400f, 240f, 240f), 1e-6f, "the centre stays the centre");
        }

        [Test]
        public void MapAnchor_YAxis_UsesBottomAsStart()
        {
            // inset (left, top, right, bottom): a 100 bottom and 20 top inset on a 1000 high canvas
            Vector2 p = CanvasFrameInsets.MapAnchor(new Vector2(0f, 0f), new Vector2(1000f, 1000f), new Vector4(0f, 20f, 0f, 100f));
            Assert.AreEqual(0.1f, p.y, 1e-6f);
            Vector2 q = CanvasFrameInsets.MapAnchor(new Vector2(0f, 1f), new Vector2(1000f, 1000f), new Vector4(0f, 20f, 0f, 100f));
            Assert.AreEqual(0.98f, q.y, 1e-6f);
        }

        [Test]
        public void Inset_CoversTheHudAndTheBoard_NotTheBackdropOrOtherFullBleedPieces()
        {
            Vector2 band0 = new Vector2(0.1f, 0.05f), band1 = new Vector2(0.6f, 0.2f), full0 = Vector2.zero, full1 = Vector2.one;
            foreach (string n in new[] { "PlayerNamePlate", "TimelineBar", "SpellRail", "BattleSpeedButton", "LaneGlow_0", "PlayerRing_00", "EnemyGlow_11", "BoardRow_Player_Front", "HandAndPlacementPanel" })
                Assert.IsTrue(BattleHudInset.IsInset(n, band0, band1), n);
            foreach (string n in new[] { "ArenaBackdrop", "BoardShade", "Vignette", "Background" })
                Assert.IsFalse(BattleHudInset.IsInset(n, band0, band1), n + " is full-bleed by name");
            Assert.IsFalse(BattleHudInset.IsInset("ResultOverlay", full0, full1), "a piece over the whole canvas stays");
            Assert.IsTrue(BattleHudInset.IsInset("ArenaStageFloor", full0, full1), "the stage floor belongs to the board");
            Assert.IsTrue(BattleHudInset.IsInset("VfxStage", full0, full1));
        }

        [Test]
        public void CoversCanvas_NeedsBothAxes()
        {
            Assert.IsTrue(BattleHudInset.CoversCanvas(Vector2.zero, Vector2.one));
            Assert.IsFalse(BattleHudInset.CoversCanvas(new Vector2(0f, 0f), new Vector2(1f, 0.4f)), "a full-width band is not the whole canvas");
        }

        private static RectTransform Piece(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform; r.anchorMin = min; r.anchorMax = max; r.offsetMin = r.offsetMax = Vector2.zero; return r;
        }

        [Test]
        public void Step_DoesNoWork_WhenNothingChanged_AndRunsOnceForEachTrigger()
        {
            var rootGo = new GameObject("BattlePresentationRoot", typeof(RectTransform));
            try
            {
                var root = (RectTransform)rootGo.transform; root.sizeDelta = new Vector2(2400f, 1080f);
                for (int i = 0; i < 200; i++) Piece(root, "PlayerRing_" + i, new Vector2(0.1f, 0.1f), new Vector2(0.2f, 0.2f));      // hundreds of children, as in a fight
                var inset = rootGo.AddComponent<BattleHudInset>();
                Vector2 size = new Vector2(2400f, 1080f); Vector4 frame = CanvasFrameInsets.For(2400f, 1080f, Vector4.zero, true);
                Assert.IsTrue(inset.Step(size, frame), "the first frame maps the pieces");
                Assert.AreEqual(1, inset.Passes);
                for (int f = 0; f < 120; f++) Assert.IsFalse(inset.Step(size, frame), "frame " + f + ": nothing changed, no pass");
                Assert.AreEqual(1, inset.Passes, "120 idle frames ran no pass over the children");
                inset.MarkDirty(); Assert.IsTrue(inset.Step(size, frame)); Assert.IsFalse(inset.Step(size, frame));
                Assert.AreEqual(2, inset.Passes, "a layout pass (MarkDirty) runs exactly one pass");
                Piece(root, "TimelineBar", Vector2.zero, new Vector2(1f, 0.1f)); Assert.IsTrue(inset.Step(size, frame)); Assert.IsFalse(inset.Step(size, frame));
                Assert.AreEqual(3, inset.Passes, "a child added runs exactly one pass");
                Assert.IsTrue(inset.Step(new Vector2(2340f, 1080f), CanvasFrameInsets.For(2340f, 1080f, Vector4.zero, true)), "a new screen size runs a pass");
                Assert.AreEqual(4, inset.Passes);
                Assert.IsTrue(inset.Step(new Vector2(2340f, 1080f), new Vector4(200f, 0f, 0f, 0f)), "a new safe area runs a pass");
                Assert.AreEqual(5, inset.Passes);
            }
            finally { Object.DestroyImmediate(rootGo); }
        }

        [Test]
        public void Step_At1920x1080_LeavesEveryAnchorWhereItWas()
        {
            var rootGo = new GameObject("BattlePresentationRoot", typeof(RectTransform));
            try
            {
                var root = (RectTransform)rootGo.transform; root.sizeDelta = new Vector2(1920f, 1080f);
                RectTransform a = Piece(root, "PlayerNamePlate", new Vector2(0.05f, 0.9f), new Vector2(0.3f, 0.98f)), b = Piece(root, "LaneGlow_0", new Vector2(0.17f, 0.4f), new Vector2(0.83f, 0.6f));
                Vector2 a0 = a.anchorMin, a1 = a.anchorMax, b0 = b.anchorMin, b1 = b.anchorMax;
                rootGo.AddComponent<BattleHudInset>().Step(new Vector2(1920f, 1080f), CanvasFrameInsets.For(1920f, 1080f, Vector4.zero, false));
                Assert.AreEqual(a0, a.anchorMin); Assert.AreEqual(a1, a.anchorMax); Assert.AreEqual(b0, b.anchorMin); Assert.AreEqual(b1, b.anchorMax);
            }
            finally { Object.DestroyImmediate(rootGo); }
        }

        [Test]
        public void FrameToRoot_IsTheOldConstant_At1920x1080WithNoInset()
        {
            Vector2 p = CanvasFrameInsets.FrameToRoot(new Vector2(118f, 255f), new Vector2(1920f, 1080f), Vector4.zero);
            Assert.AreEqual(118f - 960f, p.x, 1e-3f); Assert.AreEqual(540f - 255f, p.y, 1e-3f);
            Assert.AreEqual(Vector2.zero, CanvasFrameInsets.CentreShift(Vector4.zero));
        }

        [Test]
        public void FrameToRoot_FollowsTheInsetFrame_OnAWidePhone()
        {
            Vector2 canvas = new Vector2(2400f, 1080f);
            Vector4 centred = new Vector4(240f, 0f, 240f, 0f);
            Assert.AreEqual(0f, CanvasFrameInsets.FrameToRoot(new Vector2(960f, 540f), canvas, centred).x, 1e-3f, "the frame centre is the root centre");
            Assert.AreEqual(-960f, CanvasFrameInsets.FrameToRoot(new Vector2(0f, 540f), canvas, centred).x, 1e-3f, "the frame left edge is 960 left of the centre, not 1200");
            Vector4 notch = new Vector4(300f, 0f, 24f, 0f);      // a left notch only
            Assert.AreEqual(300f - 1200f, CanvasFrameInsets.FrameToRoot(new Vector2(0f, 540f), canvas, notch).x, 1e-3f);
            Assert.AreEqual(300f + 2076f - 1200f, CanvasFrameInsets.FrameToRoot(new Vector2(1920f, 540f), canvas, notch).x, 1e-3f);
            Assert.AreEqual(138f, CanvasFrameInsets.CentreShift(notch).x, 1e-3f, "a centred banner moves half the difference of the insets");
        }

        [Test]
        public void FrameToRoot_MatchesWhereMapAnchorPutsAPiece()
        {
            // a piece authored at x = 480 px (fraction 0.25) of the frame: its mapped anchor, as a local position, equals FrameToRoot of the same authored point
            Vector2 canvas = new Vector2(2400f, 1080f); Vector4 inset = new Vector4(300f, 0f, 24f, 0f);
            float mappedLocal = CanvasFrameInsets.MapAnchor(480f / 1920f, canvas.x, inset.x, inset.z) * canvas.x - canvas.x * 0.5f;
            Assert.AreEqual(mappedLocal, CanvasFrameInsets.FrameToRoot(new Vector2(480f, 540f), canvas, inset).x, 1e-3f);
        }
    }
}
