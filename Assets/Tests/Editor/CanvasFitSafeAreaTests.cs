using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class CanvasFitSafeAreaTests
    {
        [Test]
        public void FullScreenSafeAreaProducesZeroInset()
        {
            Assert.AreEqual(Vector4.zero, CanvasFit.SafeInsetsForTests(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f)));
        }

        [Test]
        public void LeftNotchProducesOnlyLeftInset()
        {
            Vector4 inset = CanvasFit.SafeInsetsForTests(2400f, 1080f, new Rect(96f, 0f, 2304f, 1080f));
            Assert.Greater(inset.x, 0f);
            Assert.AreEqual(0f, inset.y);
            Assert.AreEqual(0f, inset.z);
            Assert.AreEqual(0f, inset.w);
        }

        [Test]
        public void SafeInsetNeverConsumesTenPercentOfReferenceWidth()
        {
            Vector4 inset = CanvasFit.SafeInsetsForTests(2400f, 1080f, new Rect(0f, 0f, 1800f, 1080f));
            Assert.LessOrEqual(inset.x, CanvasFit.RefW * 0.1f);
            Assert.LessOrEqual(inset.z, CanvasFit.RefW * 0.1f);
        }
    }
}
