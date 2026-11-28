using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    public sealed class UiBackButtonTouchTests
    {
        [Test]
        public void BackHitArea_ReachesMobileFloor_AndClearsCommonHeaderTitles()
        {
            float min = TouchTarget.MinForScreen(true, 1080f, 420f);
            Vector4 padding = TouchTarget.PaddingFor(UiBackButton.WidthPx, UiBackButton.HeightPx, min);
            Rect hit = new Rect(UiBackButton.LeftPx + padding.x, UiBackButton.TopPx + padding.y,
                UiBackButton.WidthPx - padding.x - padding.z, UiBackButton.HeightPx - padding.y - padding.w);

            Assert.GreaterOrEqual(hit.width, min);
            Assert.GreaterOrEqual(hit.height, min);
            Assert.IsFalse(hit.Overlaps(new Rect(232f, 32f, 360f, 48f)), "Mail/social title must stay clear.");
            Assert.IsFalse(hit.Overlaps(new Rect(260f, 28f, 210f, 107f)), "Friends title plate must stay clear.");
            Assert.LessOrEqual(hit.xMax, 1872f);
            Assert.LessOrEqual(hit.yMax, 1058f);
        }
    }
}
