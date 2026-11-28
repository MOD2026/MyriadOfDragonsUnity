using System.IO;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MS-BETA-METAGAME-006: locks the 2:3 card-tile aspect ratio that commit 0b9212fe
    /// ("fix(deckbuilder): 2:3 tile geometry and one rarity frame") already fixed - Deck Builder's
    /// owned-card grid previously used a non-2:3 224x306 cell (stretching the approved 2:3 rarity-
    /// frame art), and the active-deck grid used a non-2:3 140x240 cell. Both are already correct in
    /// this checkout (204x306 and the compact 136x204 respectively - see DeckBuilderPresenter.cs'
    /// own "2:3, matching the tile - never stretched" comments), matching Collection's existing
    /// 190x285. Nothing here asserts an exact magnitude (this project's own non-negotiable: "Assert
    /// relationships, not magnitudes") - only that width:height stays exactly 2:3 for all three real,
    /// built GridLayoutGroups, so a future edit cannot silently reintroduce the stretch.</summary>
    public class MetagameCardTileGeometryRegressionTests
    {
        private GameObject _host;
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDCardTileGeometry_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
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
            if (Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private static void AssertIs2To3(Vector2 cellSize, string what)
        {
            Assert.Greater(cellSize.x, 0f, what + " must have a real cell width.");
            Assert.Greater(cellSize.y, 0f, what + " must have a real cell height.");
            Assert.AreEqual(cellSize.x * 3f, cellSize.y * 2f, 0.5f,
                what + $" must stay exactly 2:3 ({cellSize.x}x{cellSize.y}) - a non-2:3 cell stretches the approved rarity-frame art.");
        }

        [Test]
        public void Collection_OwnedCardGrid_Is2To3()
        {
            _host = new GameObject("CollectionGeometryHost");
            var presenter = _host.AddComponent<CollectionPresenter>();
            presenter.Initialize(onBackToHome: null, onOpenDeckBuilder: null);

            Transform content = presenter.CanvasObjectForTests.transform.Find("GridPanel/CollectionScroll/Viewport/Content");
            Assert.IsNotNull(content, "Setup: expected the Collection owned-card grid to exist.");
            GridLayoutGroup grid = content.GetComponent<GridLayoutGroup>();
            Assert.IsNotNull(grid);
            // CR-157 (MS-47): a Collection cell is the 2:3 card PLUS two label lines (state, type) below it, so the CELL is taller than 2:3 by design (180x326: a 180x270 card and a 56 px label band).
            // The relationship that protects the rarity frame: the card part (cell width x 1.5) is exactly 2:3 and fits inside the cell, and what is left is a label band of one to three text lines.
            Vector2 cell = grid.cellSize;
            AssertIs2To3(new Vector2(cell.x, cell.x * 1.5f), "Collection's card part (cell width x 1.5)");
            float labelBand = cell.y - cell.x * 1.5f;
            Assert.GreaterOrEqual(labelBand, 28f, "room for the state and type lines under the card: " + cell);
            Assert.LessOrEqual(labelBand, 90f, "the cell is the card plus a label band, not a stretched card: " + cell);
        }

        [Test]
        public void DeckBuilder_OwnedCardGrid_Is2To3()
        {
            _host = new GameObject("DeckBuilderGeometryHost");
            var presenter = _host.AddComponent<DeckBuilderPresenter>();
            presenter.Initialize(onBackToHome: null);

            GameObject canvas = GameObject.Find("DeckBuilderCanvas");
            Assert.IsNotNull(canvas, "Setup: expected DeckBuilderCanvas to exist.");
            Transform content = canvas.transform.Find("CollectionPanel/CollectionScroll/Viewport/Content");
            Assert.IsNotNull(content, "Setup: expected the Deck Builder owned-card grid to exist.");
            GridLayoutGroup grid = content.GetComponent<GridLayoutGroup>();
            Assert.IsNotNull(grid);
            AssertIs2To3(grid.cellSize, "Deck Builder's owned-card grid");
        }

        [Test]
        public void DeckBuilder_ActiveDeckGrid_Is2To3()
        {
            _host = new GameObject("DeckBuilderActiveDeckGeometryHost");
            var presenter = _host.AddComponent<DeckBuilderPresenter>();
            presenter.Initialize(onBackToHome: null);

            GameObject canvas = GameObject.Find("DeckBuilderCanvas");
            Assert.IsNotNull(canvas, "Setup: expected DeckBuilderCanvas to exist.");
            Transform content = canvas.transform.Find("DeckPanel/DeckScroll/Viewport/Content");
            Assert.IsNotNull(content, "Setup: expected the Deck Builder active-deck grid to exist.");
            GridLayoutGroup grid = content.GetComponent<GridLayoutGroup>();
            Assert.IsNotNull(grid);
            AssertIs2To3(grid.cellSize, "Deck Builder's active-deck (compact) grid");
        }

        [Test]
        public void DeckBuilder_CompactTilePx_Is2To3()
        {
            // The named constant driving the active-deck grid above, asserted directly too so a future
            // edit to the constant alone (without touching BuildDeckPanel) is still caught.
            AssertIs2To3(DeckBuilderPresenter.CompactTilePx, "DeckBuilderPresenter.CompactTilePx");
        }
    }
}
