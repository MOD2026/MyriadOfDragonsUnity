using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-928 (P928): the one-line label fit with the bold factor, the 18 px skin-lift guard and the two-line fallback.</summary>
    public sealed class FitLineTests
    {
        [Test]
        public void BoldText_NeedsMoreRoomThanRegular()
        {
            Assert.GreaterOrEqual(LocaleFit.FitFontSize("BROKEN CAUSEWAY", 28, 206f), LocaleFit.FitFontSizeBold("BROKEN CAUSEWAY", 28, 206f));
            Assert.IsTrue(LocaleFit.NeedsTwoLines("BROKEN CAUSEWAY", 150f, true));
            Assert.IsFalse(LocaleFit.NeedsTwoLines("GO", 150f, true));
        }

        [Test]
        public void FitLine_KeepsTheLabelOffTheSkinLift_AndWrapsWhenEighteenDoesNotFit()
        {
            var go = new GameObject("L", typeof(RectTransform), typeof(Text));
            try
            {
                Text t = go.GetComponent<Text>(); t.text = "UNLOCK GUILD RESEARCH TREE NOW"; t.fontSize = 22;
                LocaleFit.FitLine(t, 22, 214f, false, true);
                Assert.IsNotNull(go.GetComponent<CinzelScreenSkin.SmallTextFloor>(), "the 22 px lift does not apply");
                Assert.AreEqual(LocaleFit.FloorSize, t.fontSize);
                Assert.AreEqual(HorizontalWrapMode.Wrap, t.horizontalOverflow);
                Assert.AreEqual(VerticalWrapMode.Overflow, t.verticalOverflow);
                t.text = "OK"; LocaleFit.FitLine(t, 22, 214f, false, true);
                Assert.AreEqual(22, t.fontSize); Assert.AreEqual(HorizontalWrapMode.Overflow, t.horizontalOverflow);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ChooseSize_UsesTheMeasuredWidth_FitsShrinksOrWraps()
        {
            // a measured width of 13 px per size unit: 18 px = 234 wide, 16 = 208
            System.Func<int, float> w = sz => 13f * sz;
            Assert.AreEqual(22, LocaleFit.ChooseSize(sz => 5f * sz, 22, 18, 214f, true, out bool wrap0)); Assert.IsFalse(wrap0, "fits at the maximum");
            Assert.AreEqual(18, LocaleFit.ChooseSize(w, 22, 18, 214f, true, out bool wrap1)); Assert.IsTrue(wrap1, "234 px at 18 px in a 214 px box: two lines");
            Assert.AreEqual(18, LocaleFit.ChooseSize(w, 22, 18, 214f, false, out bool wrap2)); Assert.IsFalse(wrap2, "no wrap allowed: stays one line at the floor");
            Assert.AreEqual(19, LocaleFit.ChooseSize(sz => 11f * sz, 22, 18, 214f, true, out bool wrap3)); Assert.IsFalse(wrap3, "11 x 19 = 209 fits; 20 = 220 does not");
        }
    }
}
