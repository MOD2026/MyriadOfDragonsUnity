using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-864 (P864): the TEXT SIZE step as plain rules, and the skin's non-compounding scaling.</summary>
    public sealed class TextSizeStepTests
    {
        [Test]
        public void Scale_GrowsWithTheStep_AndNormalIsOne()
        {
            Assert.AreEqual(1f, TextSizeStep.ScaleOf(TextSizeStep.Normal));
            Assert.Greater(TextSizeStep.ScaleOf(TextSizeStep.Large), TextSizeStep.ScaleOf(TextSizeStep.Normal));
            Assert.Greater(TextSizeStep.ScaleOf(TextSizeStep.Largest), TextSizeStep.ScaleOf(TextSizeStep.Large));
            Assert.AreEqual(1f, TextSizeStep.ScaleOf(99), "an unknown step is Normal");
            Assert.AreEqual(TextSizeStep.Normal, TextSizeStep.Clamp(-3));
        }

        [Test]
        public void Floor_IsTheEighteenPixelFloorTimesTheScale()
        {
            Assert.AreEqual(LocaleFit.FloorSize, TextSizeStep.FloorAt(TextSizeStep.Normal));
            Assert.Greater(TextSizeStep.FloorAt(TextSizeStep.Largest), TextSizeStep.FloorAt(TextSizeStep.Large));
            Assert.GreaterOrEqual(TextSizeStep.Scaled(18, TextSizeStep.Large), TextSizeStep.FloorAt(TextSizeStep.Large));
        }

        [Test]
        public void FitSize_NeverGoesUnderTheScaledFloor_AndNeverOverTheScaledSize()
        {
            for (int step = 0; step < TextSizeStep.StepCount; step++)
            {
                int size = TextSizeStep.FitSize("A VERY LONG LABEL THAT CANNOT FIT", 24, step, 90f);
                Assert.GreaterOrEqual(size, Mathf.Min(TextSizeStep.Scaled(24, step), TextSizeStep.FloorAt(step)));
                Assert.LessOrEqual(size, TextSizeStep.Scaled(24, step));
                int roomy = TextSizeStep.FitSize("OK", 24, step, 400f);
                Assert.AreEqual(TextSizeStep.Scaled(24, step), roomy, "a short text keeps its full scaled size");
            }
        }

        [Test]
        public void CardArtText_IsExempt()
        {
            var go = new GameObject("AtkStat", typeof(RectTransform), typeof(Text));
            var other = new GameObject("Caption", typeof(RectTransform), typeof(Text));
            var marked = new GameObject("Label", typeof(RectTransform), typeof(Text)); marked.AddComponent<TextSizeStep.NoScale>();
            try
            {
                Assert.IsTrue(TextSizeStep.IsExempt(go.GetComponent<Text>()));
                Assert.IsFalse(TextSizeStep.IsExempt(other.GetComponent<Text>()));
                Assert.IsTrue(TextSizeStep.IsExempt(marked.GetComponent<Text>()));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(other); Object.DestroyImmediate(marked); }
        }

        [Test]
        public void Skin_ScalesOnce_AndRestoresAtNormal()
        {
            int before = PlayerPrefs.GetInt(TextSizeStep.PrefKey, 0);
            var root = new GameObject("SkinRoot", typeof(RectTransform));
            var tg = new GameObject("T", typeof(RectTransform), typeof(Text)); tg.transform.SetParent(root.transform, false);
            Text t = tg.GetComponent<Text>(); t.fontSize = 30; t.text = "Hi"; t.horizontalOverflow = HorizontalWrapMode.Overflow;
            ((RectTransform)tg.transform).sizeDelta = new Vector2(400f, 60f);
            try
            {
                TextSizeStep.Set(TextSizeStep.Large);
                CinzelScreenSkin skin = CinzelScreenSkin.Attach(root);
                int once = t.fontSize;
                Assert.AreEqual(TextSizeStep.Scaled(30, TextSizeStep.Large), once);
                skin.Apply(); skin.Apply();
                Assert.AreEqual(once, t.fontSize, "a second pass does not compound");
                TextSizeStep.Set(TextSizeStep.Normal); skin.Apply();
                Assert.AreEqual(30, t.fontSize, "Normal restores the size the screen asked for");
            }
            finally { Object.DestroyImmediate(root); TextSizeStep.Set(before); }
        }
    }
}
