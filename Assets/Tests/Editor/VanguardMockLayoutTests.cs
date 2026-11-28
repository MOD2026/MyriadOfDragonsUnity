using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-156: the Vanguard (Field Operations) hub against its approved mock (UX55 / KIT_FIELD_OPERATIONS_V1): measured placements, one kit only, crest, the HOW IT WORKS panel and every tile free of text overlap; the Command Circuit without GuildLanding medallions.</summary>
    public class VanguardMockLayoutTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDVanguardMock_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir); SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject g in _spawned) if (g != null) UnityEngine.Object.DestroyImmediate(g);
            _spawned.Clear(); SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private Canvas BuildHub()
        {
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("VanguardMockCanvas", new Vector2(1920, 1080));
            _spawned.Add(canvas.gameObject);
            var tabs = FieldOperationsHubKit.Tiles.Select(t => (t.Label, (UnityEngine.Events.UnityAction)(() => { }))).ToArray();
            FieldOperationsHubKit.Build(canvas.transform, tabs, a => a(), l => string.Empty);
            canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            Canvas.ForceUpdateCanvases();
            return canvas;
        }

        private static bool FromAnotherKit(string spriteName) =>
            spriteName != null && (spriteName.StartsWith("GD_") || spriteName.StartsWith("Guild_") || spriteName.Contains("Medallion"));

        [Test]
        public void TheTileFrames_AreTheRectsMeasuredFromTheMock()
        {
            TextAsset ta = Resources.Load<TextAsset>("UI/FieldOperations/KIT_FIELD_OPERATIONS_V1_MANIFEST");
            Assert.IsNotNull(ta, "the kit manifest");
            foreach (FieldOperationsHubKit.TileSpec t in FieldOperationsHubKit.Tiles)
            {
                // the manifest lists "outer_frame": [x, y, w, h] per tile key
                int at = ta.text.IndexOf("\"" + t.Key + "\"", StringComparison.Ordinal);
                Assert.GreaterOrEqual(at, 0, t.Key);
                int fr = ta.text.IndexOf("outer_frame", at, StringComparison.Ordinal);
                var nums = System.Text.RegularExpressions.Regex.Matches(ta.text.Substring(fr, 160), @"-?\d+").Cast<System.Text.RegularExpressions.Match>().Select(m => int.Parse(m.Value)).Take(4).ToArray();
                Assert.AreEqual(nums[0], Mathf.RoundToInt(t.Frame.x), t.Key + " x"); Assert.AreEqual(nums[1], Mathf.RoundToInt(t.Frame.y), t.Key + " y");
                Assert.AreEqual(nums[2], Mathf.RoundToInt(t.Frame.width), t.Key + " w"); Assert.AreEqual(nums[3], Mathf.RoundToInt(t.Frame.height), t.Key + " h");
            }
        }

        [Test]
        public void TheTilesDoNotOverlap_AndSitInsideTheCanvas_AndTheTwoRowsAreCentred()
        {
            Rect[] f = FieldOperationsHubKit.Tiles.Select(t => t.Frame).ToArray();
            for (int a = 0; a < f.Length; a++)
            {
                Assert.GreaterOrEqual(f[a].xMin, 0f); Assert.LessOrEqual(f[a].xMax, 1920f); Assert.GreaterOrEqual(f[a].yMin, 0f); Assert.LessOrEqual(f[a].yMax, 1080f);
                for (int b = a + 1; b < f.Length; b++) Assert.IsFalse(f[a].Overlaps(f[b]), FieldOperationsHubKit.Tiles[a].Key + " vs " + FieldOperationsHubKit.Tiles[b].Key);
            }
            float row1L = f.Take(4).Min(r => r.xMin), row1R = f.Take(4).Max(r => r.xMax), row2L = f.Skip(4).Min(r => r.xMin), row2R = f.Skip(4).Max(r => r.xMax);
            Assert.AreEqual((row1L + row1R) * 0.5f, 960f, 6f, "row 1 is centred as in the mock");
            Assert.AreEqual((row2L + row2R) * 0.5f, 960f, 6f, "row 2 is centred as in the mock");
        }

        [Test]
        public void TheCrest_SitsOnTheFramesTopEdge_WithoutTheGhostPatches()
        {
            Assert.AreEqual(24f, FieldOperationsHubKit.CrestTopAboveFrame, "the crest piece was cut 24 px above the frame in the mock");
            Assert.AreEqual(72f, FieldOperationsHubKit.CrestCrop.width); Assert.AreEqual(24f, FieldOperationsHubKit.CrestCrop.x);
            Canvas c = BuildHub();
            foreach (FieldOperationsHubKit.TileSpec t in FieldOperationsHubKit.Tiles)
            {
                Image crest = c.transform.Find("FieldOperationsHub/Tile_" + t.Key + "/Crest").GetComponent<Image>();
                Assert.IsNotNull(crest.sprite); Assert.AreEqual("FO_TileFrame_CrestDiamond_core", crest.sprite.name);
                Assert.AreEqual(72f, crest.sprite.rect.width);
            }
        }

        [Test]
        public void TheHub_UsesTheFieldOperationsKitOnly()
        {
            Canvas c = BuildHub();
            foreach (Image im in c.GetComponentsInChildren<Image>(true))
                if (im.sprite != null) Assert.IsFalse(FromAnotherKit(im.sprite.name), im.name + " draws " + im.sprite.name);
        }

        [Test]
        public void TheHowItWorksPanel_IsBuiltFromFieldOperationsPiecesOnly_AndIsClean()
        {
            Canvas c = BuildHub();
            Button info = c.transform.Find("FieldOperationsHub/Tile_CommandCircuit/Btn_Info").GetComponent<Button>();
            info.onClick.Invoke();
            Transform panel = c.transform.Find("FieldOperationsHub/HowItWorks");
            Assert.IsNotNull(panel, "the panel opened");
            Canvas.ForceUpdateCanvases();
            foreach (Image im in panel.GetComponentsInChildren<Image>(true))
                if (im.sprite != null) { Assert.IsFalse(FromAnotherKit(im.sprite.name), im.name + " draws " + im.sprite.name); StringAssert.StartsWith("FO_", im.sprite.name, im.name); }
            Assert.IsNotNull(panel.Find("Box/Btn_CloseInfo"));
            LayoutAudit.Report r = LayoutAudit.Scan(panel);
            Assert.AreEqual(0, r.TextOverlaps, "overlapping texts in HOW IT WORKS");
            panel.Find("Box/Btn_CloseInfo").GetComponent<Button>().onClick.Invoke();
        }

        [Test]
        public void EveryTile_HasNoOverlappingTexts_AndAllTextIsAtLeastEighteenPixels()
        {
            Canvas c = BuildHub();
            foreach (FieldOperationsHubKit.TileSpec t in FieldOperationsHubKit.Tiles)
            {
                Transform tile = c.transform.Find("FieldOperationsHub/Tile_" + t.Key);
                LayoutAudit.Report r = LayoutAudit.Scan(tile);
                Assert.AreEqual(0, r.TextOverlaps, t.Key + ": overlapping texts");
                Assert.AreEqual(0, r.TextOutsidePlate, t.Key + ": text outside its plate");
                foreach (Text tx in tile.GetComponentsInChildren<Text>(true))
                    Assert.GreaterOrEqual(tx.resizeTextForBestFit ? tx.resizeTextMinSize : tx.fontSize, 18, t.Key + "/" + tx.name);
            }
        }

        [Test]
        public void TheCommandCircuit_HasNoGuildLandingMedallion_AndItsChipsSitInsideTheCardsInset()
        {
            var host = new GameObject("CircuitHost"); _spawned.Add(host);
            var circuit = host.AddComponent<SoloCircuitPresenter>();
            circuit.Initialize(SaveSystem.CurrentProfile, DateTime.UtcNow, onBack: () => { });
            GameObject canvas = GameObject.Find(SoloCircuitPresenter.CanvasName);
            Assert.IsNotNull(canvas);
            Assert.IsNull(canvas.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Seal"), "the GuildLanding seal is gone (the Field Operations kit has no medallion: listed for UX)");
            foreach (Image im in canvas.GetComponentsInChildren<Image>(true)) if (im.sprite != null) Assert.IsFalse(im.sprite.name.Contains("Medallion"), im.name + " draws " + im.sprite.name);
            foreach (SoloCircuitTrial trial in new[] { SoloCircuitTrial.Formation, SoloCircuitTrial.Collection, SoloCircuitTrial.TacticalBrief })
            {
                Transform card = canvas.transform.Find("TrialList/Trial_" + trial);
                Assert.IsNotNull(card, trial.ToString());
                RectTransform chips = card.Find("RewardChips") as RectTransform;
                Assert.IsNotNull(chips);
                Assert.GreaterOrEqual(chips.anchorMin.y, 0.14f, trial + ": the chips clear the card's bottom border inset");
            }
        }
    }
}
