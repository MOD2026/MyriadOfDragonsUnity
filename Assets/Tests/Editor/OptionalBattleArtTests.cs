using System;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-463 guards: the three optional art pieces fall back cleanly when the PNG is missing and are preferred when it exists. Written without a Unity run (cr-440 has no Library): NOT compiled or run here.</summary>
    public class OptionalBattleArtTests
    {
        private static Sprite MakeSprite() { var t = new Texture2D(4, 4); return Sprite.Create(t, new Rect(0, 0, 4, 4), Vector2.one * 0.5f); }

        [Test]
        public void TheBossNode_FallsBackToTheRegularNode_WhenItsArtIsMissing_OrTheLoaderThrows()
        {
            Sprite regular = MakeSprite();
            try
            {
                Assert.AreSame(regular, OptionalBattleArt.BossNode("Node_Current", true, p => null, () => regular));
                Assert.AreSame(regular, OptionalBattleArt.BossNode("Node_Current", true, p => throw new InvalidOperationException("boom"), () => regular));
                Assert.AreSame(regular, OptionalBattleArt.BossNode("Node_Current", true, null, () => regular));
                Assert.IsNull(OptionalBattleArt.BossNode("Node_Current", true, p => null, null), "no regular art either: null, never an exception");
                Assert.AreSame(regular, OptionalBattleArt.BossNode("Node_Current", true, OptionalBattleArt.ResourcesLoader, () => regular), "the real Resources lookup of a missing piece returns null");
            }
            finally { UnityEngine.Object.DestroyImmediate(regular.texture); UnityEngine.Object.DestroyImmediate(regular); }
        }

        [Test]
        public void TheBossNode_UsesItsOwnArt_OnlyForTheBossStage_AndLooksItUpByTheStateName()
        {
            Sprite regular = MakeSprite(), boss = MakeSprite(); string asked = null;
            try
            {
                Func<string, Sprite> load = p => { asked = p; return boss; };
                Assert.AreSame(boss, OptionalBattleArt.BossNode("Node_Locked", true, load, () => regular));
                StringAssert.EndsWith("Node_Boss_Locked", asked); StringAssert.StartsWith("UI/Campaign3DV1/pieces/", asked);
                asked = null;
                Assert.AreSame(regular, OptionalBattleArt.BossNode("Node_Locked", false, load, () => regular), "a normal stage never asks for the boss art");
                Assert.IsNull(asked);
                Assert.AreEqual("Node_Boss_Cleared", OptionalBattleArt.BossPieceFor("Node_Cleared"));
                Assert.AreEqual("Node_Boss_Current", OptionalBattleArt.BossPieceFor("Node_Current"));
                Assert.IsNull(OptionalBattleArt.BossPieceFor("Something_Else"));
            }
            finally { foreach (Sprite s in new[] { regular, boss }) { UnityEngine.Object.DestroyImmediate(s.texture); UnityEngine.Object.DestroyImmediate(s); } }
        }

        [Test]
        public void TheBossStage_IsTheLastBigStage_OfAChapterWithMoreThanOne()
        {
            Assert.IsTrue(OptionalBattleArt.IsBossGroup(5, 6));
            Assert.IsFalse(OptionalBattleArt.IsBossGroup(4, 6));
            Assert.IsFalse(OptionalBattleArt.IsBossGroup(0, 1), "a single-stage chapter has no separate boss");
        }

        [Test]
        public void TheHandTrayFrame_IsNothingWithoutItsArt_AndTheRealLookupOfAMissingPieceIsNull()
        {
            Assert.IsNull(OptionalBattleArt.HandTrayFrame(null));
            Assert.IsNull(OptionalBattleArt.HandTrayFrame(p => null));
            Assert.IsNull(OptionalBattleArt.HandTrayFrame(p => throw new Exception("x")));
            Sprite s = MakeSprite();
            try { Assert.AreSame(s, OptionalBattleArt.HandTrayFrame(p => { StringAssert.EndsWith("Frame_Hand_Tray", p); return s; })); }
            finally { UnityEngine.Object.DestroyImmediate(s.texture); UnityEngine.Object.DestroyImmediate(s); }
            if (Resources.Load<Sprite>(OptionalBattleArt.BattlePieces + OptionalBattleArt.HandTrayFrameName) == null)
                Assert.IsNull(OptionalBattleArt.HandTrayFrame(OptionalBattleArt.ResourcesLoader));
        }

        [Test]
        public void TheTrayFrameRect_CoversEveryTrayCell_InsideTheCanvas()
        {
            Rect f = OptionalBattleArt.TrayFrameRect();
            for (int i = 0; i < BattleArenaV3Layout.TrayCount; i++) { Rect c = BattleArenaV3Layout.TrayCell(i); Assert.IsTrue(f.Contains(c.min) && f.Contains(c.max), "cell " + i); }
            Assert.GreaterOrEqual(f.xMin, 0f); Assert.GreaterOrEqual(f.yMin, 0f); Assert.LessOrEqual(f.xMax, 1920f); Assert.LessOrEqual(f.yMax, 1080f);
        }

        [Test]
        public void TheLargeRings_FallBackToTheCompactOnes_AndWhenPresentStayOnTheCanvas()
        {
            Assert.IsNull(OptionalBattleArt.LargeRing(false, p => null));
            Assert.IsNull(OptionalBattleArt.LargeRing(true, null));
            Assert.IsNull(OptionalBattleArt.LargeRing(false, p => throw new Exception("x")));
            Assert.AreNotEqual(OptionalBattleArt.LargeRingName(false), OptionalBattleArt.LargeRingName(true));
            foreach (Rect compact in new[] { BattleArenaV3Layout.PlayerRing, BattleArenaV3Layout.EnemyRing })
            {
                Rect big = OptionalBattleArt.LargeRingRect(compact);
                Assert.AreEqual(OptionalBattleArt.LargeRingSize, big.width); Assert.AreEqual(big.width, big.height);
                Assert.Greater(big.width, compact.width, "larger than the compact ring");
                Assert.GreaterOrEqual(big.xMin, 0f); Assert.GreaterOrEqual(big.yMin, 0f); Assert.LessOrEqual(big.xMax, 1920f); Assert.LessOrEqual(big.yMax, 1080f);
            }
        }
    }
}
