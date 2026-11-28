using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-911 (P911): the inset maths of the HUD root on every aspect the Android closed test meets.</summary>
    public sealed class CanvasFrameInsetsTests
    {
        private static Vector4 At(float w, float h, Vector4 safe, bool mobile = true) { Vector2 c = CanvasFit.CanvasSize(w, h); return CanvasFrameInsets.For(c.x, c.y, safe, mobile); }

        [Test]
        public void At16x9_NoInsetOnADesktop_AndThePhoneMinimumOnAPhone()
        {
            Assert.AreEqual(Vector4.zero, At(1920f, 1080f, Vector4.zero, false));
            Vector4 phone = At(1920f, 1080f, Vector4.zero, true);
            Assert.AreEqual(CanvasFrameInsets.MinPhoneSide, phone.x); Assert.AreEqual(CanvasFrameInsets.MinPhoneSide, phone.z);
            Assert.AreEqual(0f, phone.y); Assert.AreEqual(0f, phone.w);
        }

        [Test]
        public void WiderPhones_KeepTheFrameCentred_BothSidesEqual()
        {
            foreach (float w in new[] { 2160f, 2340f, 2400f, 2520f })
            {
                Vector4 i = At(w, 1080f, Vector4.zero);
                Assert.AreEqual(i.x, i.z, 0.01f, w + ": the frame is centred");
                Assert.AreEqual((w - 1920f) * 0.5f, i.x, 0.01f, w + ": the inset is half the extra width, so the content is exactly 1920 wide");
                Assert.AreEqual(0f, i.y); Assert.AreEqual(0f, i.w);
            }
        }

        [Test]
        public void ATabletFourByThree_InsetsTopAndBottom_NotTheSides()
        {
            Vector4 i = At(2048f, 1536f, Vector4.zero, false);
            Assert.AreEqual(0f, i.x); Assert.AreEqual(0f, i.z);
            Assert.AreEqual(i.y, i.w, 0.01f); Assert.AreEqual((1920f * 1536f / 2048f - 1080f) * 0.5f, i.y, 0.01f);
        }

        [Test]
        public void ACutOutLargerThanTheFrameInset_Wins_OnThatSideOnly()
        {
            Vector4 i = At(2400f, 1080f, new Vector4(300f, 0f, 20f, 0f));
            Assert.AreEqual(300f, i.x); Assert.AreEqual(240f, i.z, 0.01f);
        }

        [Test]
        public void AnchorShift_PinsToTheStart_TheEnd_OrCentres()
        {
            Assert.AreEqual(10f, CanvasFrameInsets.AnchorShift(0f, 10f, 30f));
            Assert.AreEqual(-30f, CanvasFrameInsets.AnchorShift(1f, 10f, 30f));
            Assert.AreEqual(-10f, CanvasFrameInsets.AnchorShift(0.5f, 10f, 30f));
        }

        [Test]
        public void AspectLabel_ReadsTwoDecimals() => Assert.AreEqual("2.22", CanvasFrameInsets.AspectLabel(2400f, 1080f));
    }
}
