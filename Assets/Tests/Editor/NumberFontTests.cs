using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1164 (P1164): number strings take the number face, words keep Cinzel.</summary>
    public sealed class NumberFontTests
    {
        [TestCase("100.3K", true)]
        [TestCase("1.7K", true)]
        [TestCase("320/320", true)]
        [TestCase("0:05", true)]
        [TestCase("12:34:56", true)]
        [TestCase("55%", true)]
        [TestCase("+25", true)]
        [TestCase("x3", true)]
        [TestCase("3,000", true)]
        [TestCase("1/10", true)]
        [TestCase("TIER 1", false)]
        [TestCase("LEVEL 28", false)]
        [TestCase("GOLD", false)]
        [TestCase("K", false)]
        [TestCase("", false)]
        [TestCase("12 KM", false)]
        public void IsNumber_ReadsOnlyWholeNumbers(string s, bool expected) => Assert.AreEqual(expected, NumberFont.IsNumber(s));

        [Test]
        public void TheNumberFacesAreBundled_WithTheirLicence()
        {
            Assert.IsNotNull(Resources.Load<Font>("Fonts/Inter-Regular")); Assert.IsNotNull(Resources.Load<Font>("Fonts/Inter-Medium"));
            Assert.IsNotNull(Resources.Load<TextAsset>("Fonts/OFL_Inter"), "the OFL licence file sits next to the font");
        }

        [Test]
        public void TheCinzelFaces_TheGameUses_CarryTheLiningFigures()
        {
            Assert.IsNotNull(Resources.Load<Font>("Fonts/CinzelFigures-Regular")); Assert.IsNotNull(Resources.Load<Font>("Fonts/CinzelDecorativeFigures-Bold"));
            Assert.IsNotNull(Resources.Load<TextAsset>("Fonts/OFL_CinzelFigures"), "the licence note of the derived faces");
            Assert.AreEqual(Resources.Load<Font>("Fonts/CinzelFigures-Regular"), HomeArtBoundLayout.CinzelRegular(), "Home / skin text uses the figures face");
        }

        [Test]
        public void Apply_SwitchesANumberText_AndGivesTheOldFaceBackWhenItBecomesWords()
        {
            var go = new GameObject("T", typeof(RectTransform), typeof(Text));
            try
            {
                Text t = go.GetComponent<Text>(); Font original = Resources.Load<Font>("Fonts/Cinzel-Regular"); t.font = original; t.text = "100.3K";
                NumberFont.Apply(t); Assert.AreNotEqual(original, t.font); Assert.AreEqual(NumberFont.Face(false), t.font);
                t.text = "GOLD"; NumberFont.Apply(t); Assert.AreEqual(original, t.font);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void TheDriver_EnumeratesACanvasOnlyWhenItsHierarchyChanged()
        {
            var cgo = new GameObject("C", typeof(Canvas)); var dgo = new GameObject("D", typeof(NumberFontDriver));
            try
            {
                var tg = new GameObject("T", typeof(RectTransform), typeof(Text)); tg.transform.SetParent(cgo.transform, false);
                Text t = tg.GetComponent<Text>(); t.text = "100.3K";
                var driver = dgo.GetComponent<NumberFontDriver>(); Canvas canvas = cgo.GetComponent<Canvas>();
                driver.ScanCanvas(canvas); Assert.AreEqual(1, driver.Scans); Assert.AreEqual(NumberFont.Face(false), t.font);
                for (int i = 0; i < 20; i++) driver.ScanCanvas(canvas);
                Assert.AreEqual(1, driver.Scans, "twenty looks at an unchanged canvas enumerated nothing");
                var tg2 = new GameObject("T2", typeof(RectTransform), typeof(Text)); tg2.transform.SetParent(cgo.transform, false); tg2.GetComponent<Text>().text = "12";
                driver.ScanCanvas(canvas); Assert.AreEqual(2, driver.Scans, "a new object triggers one enumeration");
            }
            finally { Object.DestroyImmediate(cgo); Object.DestroyImmediate(dgo); }
        }
    }
}
