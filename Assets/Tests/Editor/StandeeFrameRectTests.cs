using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests.Editor
{
    /// <summary>CC12 2026-10-15: FR-66 found ~45 battle tests failing with "Could not create sprite (0, 611.3334, 256, 305.6667) from a 2048x917 texture".
    /// A frame rect must always lie inside the texture, whatever the sheet size and grid.</summary>
    public sealed class StandeeFrameRectTests
    {
        [TestCase(2048, 917, 8, 3)]
        [TestCase(2048, 1024, 8, 4)]
        [TestCase(1500, 701, 7, 3)]
        [TestCase(2048, 2048, 8, 8)]
        public void EveryFrameRect_LiesInsideTheTexture_AndIsNotEmpty(int w, int h, int cols, int rows)
        {
            for (int i = 0; i < cols * rows; i++)
            {
                Rect px = StandeeAnimMath.PixelRect(StandeeAnimMath.FrameUv(i, cols, rows), w, h);
                Assert.GreaterOrEqual(px.x, 0f); Assert.GreaterOrEqual(px.y, 0f);
                Assert.LessOrEqual(px.xMax, w); Assert.LessOrEqual(px.yMax, h);
                Assert.Greater(px.width, 0f); Assert.Greater(px.height, 0f);
            }
        }
    }
}
