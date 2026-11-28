using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class CoverCropTests
    {
        [Test]
        public void ATallPicture_IsCroppedTopAndBottom_AWidePictureLeftAndRight_NeverStretched()
        {
            Rect tall = CoverCrop.Fraction(500f, 700f, 1f);      // 5:7 into a square
            Assert.AreEqual(1f, tall.width, 1e-5f); Assert.AreEqual(500f / 700f, tall.height, 1e-5f); Assert.AreEqual((1f - tall.height) * 0.5f, tall.y, 1e-5f);
            Rect wide = CoverCrop.Fraction(700f, 500f, 1f);
            Assert.AreEqual(1f, wide.height, 1e-5f); Assert.AreEqual(500f / 700f, wide.width, 1e-5f); Assert.AreEqual((1f - wide.width) * 0.5f, wide.x, 1e-5f);
            Assert.AreEqual(new Rect(0f, 0f, 1f, 1f), CoverCrop.Fraction(100f, 100f, 1f));
            Assert.AreEqual(1f, tall.width * 500f / (tall.height * 700f), 1e-4f, "the crop has the box aspect");
        }
    }
}
