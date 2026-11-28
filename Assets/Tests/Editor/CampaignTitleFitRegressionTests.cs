using System.IO;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// The Campaign header title sits in a fixed-height single-line plate. It used to wrap and
    /// be vertically truncated; it must now shrink-to-fit on one line at 1920x1080 and at
    /// compressed plate widths, with the approved copy unchanged.
    /// </summary>
    public class CampaignTitleFitRegressionTests
    {
        private GameObject _host;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDCampTitle_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) Object.DestroyImmediate(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void TitleText_IsShrinkToFit_NeverVerticallyTruncated_AndKeepsApprovedCopy()
        {
            _host = new GameObject("CampTitleHarness");
            _host.AddComponent<CampaignMapPresenter>().Initialize(null, null);
            Text title = null;
            foreach (Text t in GameObject.Find("CampaignMapCanvas").GetComponentsInChildren<Text>(true))
                if (t.name == "TitleText") title = t;
            Assert.IsNotNull(title);
            Assert.IsTrue(title.resizeTextForBestFit);
            Assert.AreNotEqual(VerticalWrapMode.Truncate, title.verticalOverflow);
            Assert.AreEqual(CampaignMapPresenter.GetChapterTitleForTests(
                CampaignMapPresenter.ResolveDisplayChapterForTests(SaveSystem.CurrentProfile)), title.text);
        }

        private static RectTransform TitlePlate()
        {
            foreach (RectTransform r in GameObject.Find("CampaignMapCanvas").GetComponentsInChildren<RectTransform>(true))
                if (r.name == "TitleTextPlate") return r;
            return null;
        }

        [Test]
        public void TitlePlate_TracksCanvasWidth_StaysCentered_AndEveryChapterFitsOneLine()
        {
            _host = new GameObject("CampTitleHarness2");
            _host.AddComponent<CampaignMapPresenter>().Initialize(null, null);
            RectTransform plate = TitlePlate();
            Assert.IsNotNull(plate);

            // Anchor-based (canvas-scale independent): the plate is 1229px at the 1920x1080
            // reference and shrinks proportionally, so it never depends on EditMode's ambient canvas.
            Assert.AreEqual(0f, plate.anchorMin.x, 1e-5f, "CR-375: the title plate stretches across the header and takes its insets from the offsets.");
            Assert.AreEqual(1f, plate.anchorMax.x, 1e-5f);
            Assert.Less(plate.sizeDelta.x, 0f, "Insets on both sides keep the plate off the Back button and the wallet.");

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            foreach (float canvasW in new[] { 1920f, 1200f, 900f, 600f })
            {
                float plateW = (plate.anchorMax.x - plate.anchorMin.x) * canvasW + plate.sizeDelta.x * canvasW / 1920f;      // anchors plus the insets, scaled with the canvas
                Assert.LessOrEqual(plateW, canvasW - 190f * (canvasW / 1920f),
                    $"Plate must leave the Back zone clear at canvas width {canvasW}.");
                for (int ch = 1; ch <= 18; ch++)
                {
                    var s = new TextGenerationSettings
                    {
                        font = font, fontStyle = FontStyle.Bold, fontSize = 12,
                        horizontalOverflow = HorizontalWrapMode.Wrap, verticalOverflow = VerticalWrapMode.Overflow,
                        generationExtents = new Vector2(plateW, 36f), textAnchor = TextAnchor.MiddleCenter,
                        scaleFactor = 1f, lineSpacing = 1f, color = Color.white, richText = true
                    };
                    var gen = new TextGenerator();
                    gen.Populate(CampaignMapPresenter.GetChapterTitleForTests(ch), s);
                    Assert.AreEqual(1, gen.lineCount, $"Chapter {ch} must fit one line at canvas width {canvasW}.");
                }
            }
        }
    }
}
