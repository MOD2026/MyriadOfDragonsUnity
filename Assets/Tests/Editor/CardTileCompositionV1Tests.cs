using System.IO;
using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Card tile composition V1 — 400×600 frame + asset-driven portrait catalog; hierarchy and live
    /// text wired in Deck Builder and Collection, with three approved legacy-art exceptions.
    /// </summary>
    public class CardTileCompositionV1Tests
    {
        private string _scratchSaveDir;
        private GameObject _databaseGo;
        private GameObject _deckGo;
        private GameObject _collectionGo;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(),
                "MyriadOfDragonsCardTileV1_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();

            _databaseGo = new GameObject("CardDatabase_CardTileV1");
            _databaseGo.AddComponent<CardDatabase>().Initialize();

            var profile = new PlayerProfile();
            CollectionSchemaMigration.Apply(profile);
            foreach (string cardId in CardTileCompositionV1.CompositionCardIds)
            {
                profile.cardProgression.Add(new CardProgressionRecord
                {
                    cardId = cardId,
                    copyCount = 1,
                    cardLevel = 1,
                    evolutionStep = 0,
                    trainingXp = 0,
                });
            }

            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            if (_deckGo != null) Object.DestroyImmediate(_deckGo);
            if (_collectionGo != null) Object.DestroyImmediate(_collectionGo);
            if (_databaseGo != null) Object.DestroyImmediate(_databaseGo);
            Object.DestroyImmediate(GameObject.Find("DeckBuilderCanvas"));
            Object.DestroyImmediate(GameObject.Find("CollectionCanvas"));
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir))
            {
                try { Directory.Delete(_scratchSaveDir, true); }
                catch (IOException) { }
            }
        }

        [Test]
        public void CardTileV1Pack_IsPresentInResources()
        {
            Assert.IsTrue(CardTileCompositionV1.HasPack,
                "Resources/UI/CardTiles/V1 must include the frame and authored portrait catalog.");
            Assert.AreEqual("card_tile_frame_v1", CardTileCompositionV1.LoadFrame().name);
            Assert.AreEqual(85, CardTileCompositionV1.CompositionCardIds.Count,
                "all 85 catalog cards must use V1 composition (2026-09-29: no legacy exceptions remain).");
            foreach (string cardId in CardTileCompositionV1.CompositionCardIds)
                Assert.NotNull(CardTileCompositionV1.LoadPortraitTile(cardId), cardId);
        }

        [Test]
        public void DeckBuilder_PocCard_UsesV1LayerOrderAndLiveStats()
        {
            _deckGo = new GameObject("DeckBuilderCardTileV1Harness");
            var presenter = _deckGo.AddComponent<DeckBuilderPresenter>();
            presenter.Initialize(null);

            Transform warriorTile = GameObject.Find("DeckBuilderCanvas")
                ?.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("Card_"));
            Assert.NotNull(warriorTile, "Setup: at least one owned card tile must exist.");

            // Approved authority: rarity frame below the existing CardArt, aspect preserved; live stats stay runtime text.
            AssertRarityFrameTile(warriorTile);

            Card card = CardDatabase.Instance.GetCard(warriorTile.name.Substring("Card_".Length));
            Assert.NotNull(card);
            Assert.AreEqual(card.DisplayName, warriorTile.Find("CardTile/Name").GetComponent<Text>().text);
            Assert.AreEqual($"{card.ResourceCost}", warriorTile.Find("CardTile/Cost").GetComponent<Text>().text);
            Assert.AreEqual($"{card.Attack}", warriorTile.Find("CardTile/AtkStat").GetComponent<Text>().text);
            Assert.AreEqual($"{card.Health}", warriorTile.Find("CardTile/HpStat").GetComponent<Text>().text);
        }

        [Test]
        public void Collection_PocCard_UsesV1LayerOrderAndLiveStats()
        {
            _collectionGo = new GameObject("CollectionCardTileV1Harness");
            var presenter = _collectionGo.AddComponent<CollectionPresenter>();
            presenter.Initialize(null, null);

            Transform cyclopsTile = GameObject.Find("CollectionCanvas")
                ?.transform.Find("GridPanel/CollectionScroll/Viewport/Content/OwnedCard_cyclops");
            Assert.NotNull(cyclopsTile, "Setup: owned cyclops tile must exist.");

            AssertRarityFrameTile(cyclopsTile);

            Card card = CardDatabase.Instance.GetCard("cyclops");
            Assert.NotNull(card);
            Assert.AreEqual(card.DisplayName, cyclopsTile.Find("CardTile/Name").GetComponent<Text>().text);
            Assert.AreEqual($"{card.Attack}", cyclopsTile.Find("CardTile/AtkStat").GetComponent<Text>().text);
            Assert.NotNull(cyclopsTile.Find("CardTile/EvolutionStars"), "The shared card face owns the live progression marker; legacy standalone LevelText is not part of the current tile.");
        }

        private static void AssertRarityFrameTile(Transform tile)
        {
            // CR-26: every tile is the shared kit face (CardTile) - window-cropped art under a rarity 1-7 frame.
            Transform face = tile.Find("CardTile");
            Assert.NotNull(face, "The shared card face is the tile's visual.");
            Assert.NotNull(face.Find("CardFrame").GetComponent<Image>().sprite, "Rarity frame sprite bound.");
            Assert.IsTrue(face.Find("CardPortrait").GetSiblingIndex() < face.Find("CardFrame").GetSiblingIndex(), "Art sits under the frame.");
            Assert.IsNull(tile.Find("OpaqueCardBase"), "The pre-kit frame layer is gone.");
        }

        [Test]
        public void FormerlyLegacyCards_NowUseV1LayerOrderAndLiveStats()
        {
            var profile = SaveManager.SaveData ?? new PlayerProfile();
            CollectionSchemaMigration.Apply(profile);
            string[] migrated = { "dragon_tamer", "ancient_dragon", "forest_fairy" };
            foreach (string cardId in migrated)
                profile.cardProgression.Add(new CardProgressionRecord { cardId = cardId, copyCount = 1, cardLevel = 1 });
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();

            _collectionGo = new GameObject("CollectionMigratedTileHarness");
            var presenter = _collectionGo.AddComponent<CollectionPresenter>();
            presenter.Initialize(null, null);
            Transform content = GameObject.Find("CollectionCanvas")
                ?.transform.Find("GridPanel/CollectionScroll/Viewport/Content");
            Assert.NotNull(content, "Setup: grid content must exist.");

            foreach (string cardId in migrated)
            {
                Transform tile = content.Find("OwnedCard_" + cardId);
                Assert.NotNull(tile, cardId + ": owned tile must exist.");
                AssertRarityFrameTile(tile);

                Card card = CardDatabase.Instance.GetCard(cardId);
                Assert.NotNull(card);
                Assert.AreEqual(card.DisplayName, tile.Find("CardTile/Name").GetComponent<Text>().text);
                Assert.AreEqual($"{card.Attack}", tile.Find("CardTile/AtkStat").GetComponent<Text>().text);
                Assert.AreEqual($"{card.Health}", tile.Find("CardTile/HpStat").GetComponent<Text>().text);
            }
        }

        [Test]
        public void FullCatalog_AllEightyFiveCardsUseTheV1Composition_NoLegacyExceptionsRemain()
        {
            Assert.AreEqual(85, CardDatabase.Instance.AllCards.Count);
            CollectionAssert.IsEmpty(CardTileCompositionV1.LegacyCardIds, "no card is held back on the legacy tile any more.");

            string[] notComposed = CardDatabase.Instance.AllCards
                .Where(card => !CardTileCompositionV1.ShouldUseComposition(card.Id))
                .Select(card => card.Id)
                .ToArray();
            CollectionAssert.IsEmpty(notComposed, "every catalog card must use the shared V1 tile: " + string.Join(",", notComposed));
            Assert.AreEqual(85, CardDatabase.Instance.AllCards.Count(card => CardTileCompositionV1.ShouldUseComposition(card.Id)));
        }

    }
}
