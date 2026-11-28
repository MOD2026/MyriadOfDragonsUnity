using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-872 (P872): the TEXT SIZE step on screens without a skin (the Empire Home, the realm map): the shared scaler, the vertical-overflow rule and the Home nav labels at Largest.</summary>
    public sealed class TextSizeScreensTests
    {
        [Test]
        public void NeedsVerticalOverflow_OnlyWhenTheBoxIsShorterThanALine_AndTheWidthFits()
        {
            Assert.IsTrue(TextSizeStep.NeedsVerticalOverflow(24f, 23, true), "a 24 px box cannot hold a 23 px line");
            Assert.IsFalse(TextSizeStep.NeedsVerticalOverflow(60f, 23, true));
            Assert.IsFalse(TextSizeStep.NeedsVerticalOverflow(24f, 23, false), "a text that also overflows sideways is not let out downward");
        }

        [Test]
        public void HiddenByTruncate_IsABoxShorterThanOneLine_OnlyUnderTruncate()
        {
            Assert.IsTrue(TextSizeStep.HiddenByTruncate(20f, 18, true));
            Assert.IsFalse(TextSizeStep.HiddenByTruncate(30f, 18, true));
            Assert.IsFalse(TextSizeStep.HiddenByTruncate(20f, 18, false), "Overflow draws it");
        }

        [Test]
        public void Scaler_RescuesAHiddenText_AtNormalToo()
        {
            var root = new GameObject("Root", typeof(RectTransform));
            var tg = new GameObject("Hint", typeof(RectTransform), typeof(Text)); tg.transform.SetParent(root.transform, false);
            ((RectTransform)tg.transform).sizeDelta = new Vector2(300f, 20f);
            Text t = tg.GetComponent<Text>(); t.text = "Short hint"; t.fontSize = 18; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            var scaler = new TextSizeScaler();
            try { scaler.Apply(root.transform); Assert.AreEqual(VerticalWrapMode.Overflow, t.verticalOverflow); Assert.AreEqual(1, scaler.Rescued); }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void HomeNavLabels_FitTheirBoxAtTheScaledFloor_AtEveryStep()
        {
            string[] labels = { "STORY", "CARDS", "VANGUARD", "SPELLS" };
            for (int step = 0; step < TextSizeStep.StepCount; step++)
                foreach (string l in labels)
                    Assert.LessOrEqual(LocaleFit.EstimateWidth(l, TextSizeStep.FloorAt(step)), 170f, l + " at step " + step + " fits its 170 px label box at the scaled floor");
        }

        [Test]
        public void Scaler_ScalesOnce_RestoresAtNormal_AndLetsAShortBoxOverflowDownward()
        {
            int before = PlayerPrefs.GetInt(TextSizeStep.PrefKey, 0);
            var root = new GameObject("Root", typeof(RectTransform));
            var tg = new GameObject("Label", typeof(RectTransform), typeof(Text)); tg.transform.SetParent(root.transform, false);
            ((RectTransform)tg.transform).sizeDelta = new Vector2(170f, 24f);
            Text t = tg.GetComponent<Text>(); t.text = "CARDS"; t.fontSize = 18; t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = 18;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            var scaler = new TextSizeScaler();
            try
            {
                TextSizeStep.Set(TextSizeStep.Largest);
                scaler.Apply(root.transform);
                Assert.AreEqual(TextSizeStep.Scaled(18, TextSizeStep.Largest), t.resizeTextMaxSize);
                Assert.AreEqual(VerticalWrapMode.Overflow, t.verticalOverflow, "a 24 px box is shorter than a 23 px line: it overflows instead of drawing nothing");
                int max = t.resizeTextMaxSize; scaler.Apply(root.transform); scaler.Apply(root.transform);
                Assert.AreEqual(max, t.resizeTextMaxSize, "no compounding");
                TextSizeStep.Set(TextSizeStep.Normal); scaler.Apply(root.transform);
                Assert.AreEqual(18, t.resizeTextMaxSize); Assert.AreEqual(VerticalWrapMode.Truncate, t.verticalOverflow);
            }
            finally { Object.DestroyImmediate(root); TextSizeStep.Set(before); }
        }

        [Test]
        public void Scaler_NeverTouchesCardArt()
        {
            int before = PlayerPrefs.GetInt(TextSizeStep.PrefKey, 0);
            var root = new GameObject("Root", typeof(RectTransform));
            var tg = new GameObject("AtkStat", typeof(RectTransform), typeof(Text)); tg.transform.SetParent(root.transform, false);
            Text t = tg.GetComponent<Text>(); t.text = "12"; t.fontSize = 30;
            try { TextSizeStep.Set(TextSizeStep.Largest); new TextSizeScaler().Apply(root.transform); Assert.AreEqual(30, t.fontSize); }
            finally { Object.DestroyImmediate(root); TextSizeStep.Set(before); }
        }
    }
}
