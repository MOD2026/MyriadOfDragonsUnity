using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-864 (P864 item 2): at a 1280 x 720 window the canvas is the reference frame scaled by 2/3; the touch rule (88 reference px) must still be at least 56 effective px, and the frame must not grow or crop.</summary>
    public sealed class SmallWindowFitTests
    {
        private const float EffectiveMin = 56f;

        [Test]
        public void At1280x720_TheCanvasIsTheReferenceFrame_ScaledByTwoThirds()
        {
            Assert.AreEqual(2f / 3f, CanvasFit.FitScale(1280f, 720f), 0.0001f);
            Vector2 size = CanvasFit.CanvasSize(1280f, 720f);
            Assert.AreEqual(CanvasFit.RefW, size.x, 0.01f); Assert.AreEqual(CanvasFit.RefH, size.y, 0.01f);
            Assert.AreEqual(Vector2.zero, CanvasFit.ExtraRoom(1280f, 720f), "no extra room and nothing cropped at exactly 16:9");
        }

        [Test]
        public void At1280x720_TheTouchMinimumIsStillAtLeastFiftySixEffectivePixels()
        {
            Assert.GreaterOrEqual(TouchTarget.Min * CanvasFit.FitScale(1280f, 720f), EffectiveMin);
        }

        [Test]
        public void TextSizeSteps_RaiseTheEffectiveFloorAtASmallWindow()
        {
            float s = CanvasFit.FitScale(1280f, 720f);
            float normal = TextSizeStep.FloorAt(TextSizeStep.Normal) * s, largest = TextSizeStep.FloorAt(TextSizeStep.Largest) * s;
            Assert.Greater(largest, normal, "the Largest step draws the floor text bigger on a small window");
        }
    }
}
