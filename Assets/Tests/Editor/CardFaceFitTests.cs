using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-143: written, NOT run. The figure is shown whole and uniformly scaled, nothing covers it, and the Lineup's standing layout has no overlaps and 18 px text.</summary>
    public class CardFaceFitTests
    {
        [TearDown] public void TearDown() { CardFaceArt.ResetForTests(); }

        [Test]
        public void ContainBottom_IsUniform_FitsTheRegion_AndSitsOnItsBottomEdge()
        {
            foreach (Vector2 sprite in new[] { new Vector2(300f, 600f), new Vector2(900f, 300f), new Vector2(500f, 500f) })
            {
                var region = new Rect(10f, 20f, 200f, 260f);
                Rect r = CardFaceArt.ContainBottom(region, sprite);
                Assert.AreEqual(sprite.x / sprite.y, r.width / r.height, 1e-3f, "never stretched");
                Assert.LessOrEqual(r.width, region.width + 1e-3f); Assert.LessOrEqual(r.height, region.height + 1e-3f);
                Assert.AreEqual(region.yMin, r.yMin, 1e-3f, "feet on the slab line");
                Assert.AreEqual(region.center.x, r.center.x, 1e-3f);
                Assert.IsTrue(Mathf.Approximately(r.width, region.width) || Mathf.Approximately(r.height, region.height), "as large as it can be");
            }
        }

        [Test]
        public void TheFigureRegion_StaysAboveThePlates_AndNeverTakesMoreThanTheReservedShare()
        {
            var window = new Rect(0f, 100f, 200f, 300f);
            Assert.AreEqual(150f, CardFaceArt.FigureRegion(window, 150f).yMin, 1e-3f);
            Assert.AreEqual(window.yMax, CardFaceArt.FigureRegion(window, 150f).yMax);
            Assert.LessOrEqual(CardFaceArt.FigureRegion(window, 9999f).yMin, window.yMin + window.height * 0.45f + 1e-3f);
            Assert.GreaterOrEqual(CardFaceArt.FigureRegion(window, -50f).yMin, window.yMin);
        }

        [Test]
        public void ForEveryRarityAndStyle_TheFigureWellIsInsideTheWindow_AboveTheStatPlates()
        {
            foreach (CardFaceStyle style in System.Enum.GetValues(typeof(CardFaceStyle)))
                for (int rarity = 1; rarity <= 7; rarity++)
                {
                    var l = CardFaceKitV2.ComputeLayout(new Vector2(200f, 300f), rarity, style);
                    Rect well = CardFaceKitV2.FigureWell(l, style == CardFaceStyle.Grid);
                    Assert.GreaterOrEqual(well.yMin, l.Window.yMin - 1e-3f, style + " " + rarity);
                    Assert.LessOrEqual(well.yMax, l.Window.yMax + 1e-3f);
                    Assert.Greater(well.height, l.Window.height * 0.5f, "a figure keeps most of the window: " + style + " " + rarity);
                    float plateTop = Mathf.Min(l.Window.yMin + l.Window.height * 0.45f, style == CardFaceStyle.Grid ? l.NameBand.yMax : Mathf.Max(l.Sword.yMax, l.Heart.yMax));
                    Assert.GreaterOrEqual(well.yMin, plateTop - 1e-3f, "the plates / name band do not cover the figure");
                }
        }

        [Test]
        public void ApplyContain_OnlyTouchesFigures_AndBottomAlignsThem()
        {
            var go = new GameObject("img", typeof(RectTransform), typeof(Image));
            try
            {
                Image img = go.GetComponent<Image>();
                var tex = new Texture2D(8, 16);
                img.sprite = Sprite.Create(tex, new Rect(0, 0, 8, 16), new Vector2(0.5f, 0.5f)); img.sprite.name = "painting";
                CardFaceArt.ApplyContain(img);
                Assert.IsFalse(img.preserveAspect, "a painting is left alone");
                img.sprite.name = "butcher_face";
                var rt = img.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                CardFaceArt.ApplyContain(img);
                Assert.IsTrue(img.preserveAspect); Assert.AreEqual(0f, rt.pivot.y); Assert.AreEqual(0.5f, rt.pivot.x);
                Object.DestroyImmediate(tex);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ApplyContain_KeepsAPointAnchoredRectWhereItWas()
        {
            var go = new GameObject("img", typeof(RectTransform), typeof(Image));
            try
            {
                Image img = go.GetComponent<Image>();
                var tex = new Texture2D(8, 16);
                img.sprite = Sprite.Create(tex, new Rect(0, 0, 8, 16), new Vector2(0.5f, 0.5f)); img.sprite.name = "x_face";
                var rt = img.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f); rt.sizeDelta = new Vector2(100f, 150f); rt.anchoredPosition = new Vector2(0f, -48f);
                var c = new Vector3[4]; rt.GetLocalCorners(c); float topBefore = rt.TransformPoint(c[1]).y, bottomBefore = rt.TransformPoint(c[0]).y;
                CardFaceArt.ApplyContain(img);
                rt.GetLocalCorners(c);
                Assert.AreEqual(topBefore, rt.TransformPoint(c[1]).y, 1e-3f); Assert.AreEqual(bottomBefore, rt.TransformPoint(c[0]).y, 1e-3f);
                Object.DestroyImmediate(tex);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void TheStandingSprite_IsTheFigureWithItsSlabCutOff_AndMissingFiguresGiveNull()
        {
            Assert.IsNull(CardFaceArt.StandingSprite("no_such_card"));
            Sprite face = CardFaceArt.FigureSprite("butcher"), stand = CardFaceArt.StandingSprite("butcher");
            Assert.IsNotNull(face); Assert.IsNotNull(stand);
            Assert.Less(stand.rect.height, face.rect.height);
            Assert.AreEqual(face.rect.width, stand.rect.width, 1e-3f);
            Assert.AreEqual(face.rect.height * (1f - CardFaceArt.SlabFraction), stand.rect.height, 1f);
            Assert.AreEqual(face.rect.yMin + face.rect.height * CardFaceArt.SlabFraction, stand.rect.yMin, 1f, "the bottom is what is cut");
        }

        [Test]
        public void TheLineupStandingLayout_HasNoOverlapBetweenPlateAndGem_AndEighteenPxText()
        {
            foreach (Rect cell in new[] { new Rect(218f, 68f, 110f, 77f), new Rect(198f, 160f, 124f, 87f), new Rect(185f, 265f, 133f, 85f), new Rect(185f, 265f, 133f + 140f, 85f) })
            {
                var l = DeckBuilderPresenter.StandingLayout(cell);
                Assert.IsFalse(l.Plate.Overlaps(l.Gem), "the gem sits on the figure, not on the plate");
                Assert.IsFalse(l.Plate.Overlaps(l.Figure), "the figure stands on the plate's top edge");
                Assert.AreEqual(l.Plate.yMin, l.Figure.yMax, 1e-3f, "feet on the cell");
                Assert.GreaterOrEqual(l.Plate.height / 2f, 18f, "two text lines of 18 px fit the plate: " + l.Plate.height);
                Assert.GreaterOrEqual(l.Figure.width, 18f); Assert.LessOrEqual(l.Figure.xMax, cell.xMax); Assert.GreaterOrEqual(l.Figure.xMin, cell.xMin);
                Assert.IsTrue(l.Glow.Contains(l.Figure.center) && l.Glow.Contains(l.Plate.center), "the selection glow wraps figure and plate");
            }
        }
    }
}
