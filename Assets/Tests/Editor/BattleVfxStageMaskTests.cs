using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>The Battle VFX stage mask's alpha map: pure geometry, no scene.</summary>
    public class BattleVfxStageMaskTests
    {
        private const int W = 550, H = 300; // the 1100x600 stage at 2 design units per texel

        [Test]
        public void TextureSize_IsTheStageAtTwoUnitsPerTexel()
        {
            Assert.AreEqual(new Vector2Int(W, H), BattleVfxStageMask.TextureSize(1100f, 600f));
            Assert.AreEqual(new Vector2Int(1, 1), BattleVfxStageMask.TextureSize(0f, 0f));
        }

        [Test]
        public void NoExclusions_EverythingIsOpaque()
        {
            byte[] alpha = BattleVfxStageMask.BuildAlpha(W, H, null);
            Assert.AreEqual(W * H, alpha.Length);
            foreach (byte a in alpha) Assert.AreEqual(255, a);
        }

        [Test]
        public void AnExcludedRect_IsTransparentInside_AndOpaqueOutside_TopLeftOrigin()
        {
            // 108x152 card at design (78,44) relative to the stage's top-left corner.
            var exclusions = new List<Rect> { new Rect(78f, 44f, 108f, 152f) };
            byte[] alpha = BattleVfxStageMask.BuildAlpha(W, H, exclusions);

            Assert.IsFalse(BattleVfxStageMask.Allows(alpha, W, H, new Vector2(132f, 120f)), "Inside the card: excluded.");
            Assert.IsFalse(BattleVfxStageMask.Allows(alpha, W, H, new Vector2(80f, 46f)), "Just inside its top-left corner.");
            Assert.IsFalse(BattleVfxStageMask.Allows(alpha, W, H, new Vector2(184f, 194f)), "Just inside its bottom-right corner.");
            Assert.IsTrue(BattleVfxStageMask.Allows(alpha, W, H, new Vector2(74f, 120f)), "Left of the card: free.");
            Assert.IsTrue(BattleVfxStageMask.Allows(alpha, W, H, new Vector2(190f, 120f)), "Right of the card: free.");
            Assert.IsTrue(BattleVfxStageMask.Allows(alpha, W, H, new Vector2(132f, 40f)), "Above the card: free.");
            Assert.IsTrue(BattleVfxStageMask.Allows(alpha, W, H, new Vector2(132f, 200f)), "Below the card: free.");

            // Unity texture rows run bottom-first: design y=120 of 600 is texel row 300-1-60.
            Assert.AreEqual(0, alpha[(H - 1 - 60) * W + 66], "Texture rows are bottom-first.");
        }

        [Test]
        public void ManyExclusions_AreUnioned_AndOutsideTheStageIsNeverAllowed()
        {
            var exclusions = new List<Rect> { new Rect(0f, 0f, 100f, 100f), new Rect(500f, 300f, 200f, 200f), new Rect(-50f, -50f, 20f, 20f), new Rect(0f, 0f, 0f, 50f) };
            byte[] alpha = BattleVfxStageMask.BuildAlpha(W, H, exclusions);
            Assert.IsFalse(BattleVfxStageMask.Allows(alpha, W, H, new Vector2(50f, 50f)));
            Assert.IsFalse(BattleVfxStageMask.Allows(alpha, W, H, new Vector2(600f, 400f)));
            Assert.IsTrue(BattleVfxStageMask.Allows(alpha, W, H, new Vector2(300f, 200f)));
            Assert.IsFalse(BattleVfxStageMask.Allows(alpha, W, H, new Vector2(-5f, 5f)), "Outside the stage: clipped anyway.");
            Assert.IsFalse(BattleVfxStageMask.Allows(alpha, W, H, new Vector2(1101f, 5f)));
        }
    }
}
