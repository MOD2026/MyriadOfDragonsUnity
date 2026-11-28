using System.IO;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CampaignMap StatusText sits in a 28px band but its content needs ~50px when it wraps. It
    /// must stay one line (shrink-to-fit, no vertical truncation), keep its copy, and its plate
    /// must track canvas width (1229px at 1920x1080, narrower when compressed).
    /// </summary>
    public class CampaignStatusTextFitRegressionTests
    {
        private GameObject _host;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDCampStatus_" + System.Guid.NewGuid().ToString("N"));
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
        public void StatusText_IsSingleLineShrinkToFit_AtCompressedWidths_WithCopyIntact()
        {
            _host = new GameObject("CampStatusHarness");
            var presenter = _host.AddComponent<CampaignMapPresenter>();
            presenter.Initialize(null, null);

            Text status = null;
            RectTransform plate = null;
            foreach (Transform t in GameObject.Find("CampaignMapCanvas").GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "StatusText") status = t.GetComponent<Text>();
                if (t.name == "StatusTextPlate") plate = (RectTransform)t;
            }
            Assert.IsNotNull(status);
            Assert.IsNotNull(plate);

            StringAssert.StartsWith("Stamina: ", presenter.StatusTextForTests, "Status copy must be unchanged.");
            Assert.IsTrue(status.resizeTextForBestFit);
            Assert.AreNotEqual(VerticalWrapMode.Truncate, status.verticalOverflow);
            Assert.AreEqual(0f, plate.anchorMin.x, 1e-5f, "CR-375: the plate is stretched across the header; its insets (clear of Back and the wallet) come from the offsets.");
            Assert.AreEqual(1f, plate.anchorMax.x, 1e-5f);
            Assert.Less(plate.sizeDelta.x, 0f, "Insets on both sides: the plate is narrower than the canvas.");
            Assert.AreEqual(28f, plate.sizeDelta.y, 1e-5f, "Band height is unchanged.");

            foreach (float canvasW in new[] { 1920f, 1200f, 900f, 600f })
            {
                float plateW = (plate.anchorMax.x - plate.anchorMin.x) * canvasW + plate.sizeDelta.x * canvasW / 1920f;      // anchors plus the insets, scaled with the canvas
                Assert.Greater(plateW, 0f);
                Assert.Less(plateW, canvasW, "the plate stays inside the canvas");
                var settings = new TextGenerationSettings
                {
                    font = status.font, fontStyle = status.fontStyle, fontSize = status.resizeTextMinSize,
                    horizontalOverflow = HorizontalWrapMode.Wrap, verticalOverflow = VerticalWrapMode.Overflow,
                    generationExtents = new Vector2(plateW, 28f), textAnchor = TextAnchor.MiddleCenter,
                    scaleFactor = 1f, lineSpacing = 1f, color = Color.white, richText = true
                };
                var gen = new TextGenerator();
                gen.Populate(presenter.StatusTextForTests, settings);
                Assert.AreEqual(1, gen.lineCount, $"StatusText must fit one line at canvas width {canvasW}.");
                Assert.LessOrEqual(gen.GetPreferredHeight(presenter.StatusTextForTests, settings) / 1f, 28f,
                    $"Text height must fit the 28px band at canvas width {canvasW}.");
            }
        }
    }
}
