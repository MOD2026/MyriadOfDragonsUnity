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
    public sealed class P2680SacrificeCountTests
    {
        private string _root;
        private GameObject _dbGo;
        private GameObject _presenterGo;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "P2680Sac_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            SaveSystem.OverrideRootDirectoryForTests(_root);
            _dbGo = new GameObject("P2680CardDatabase");
            _dbGo.AddComponent<CardDatabase>().Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            if (_presenterGo != null) Object.DestroyImmediate(_presenterGo);
            if (_dbGo != null) Object.DestroyImmediate(_dbGo);
            Object.DestroyImmediate(GameObject.Find("CollectionCanvas"));
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        private CollectionPresenter Spawn(string id, int copies)
        {
            PlayerProfile profile = new PlayerProfile();
            CollectionSchemaMigration.Apply(profile);
            profile.cardProgression.Add(new CardProgressionRecord { cardId = id, copyCount = copies, cardLevel = 1, evolutionStep = 0 });
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();
            _presenterGo = new GameObject("P2680Collection");
            CollectionPresenter presenter = _presenterGo.AddComponent<CollectionPresenter>();
            presenter.Initialize(null, null);
            presenter.ShowDetailForTests(id);
            return presenter;
        }

        [Test]
        public void FodderLine_ReadsZeroOverNeeded_BeforeAnyPick_AndKOverNAfterPicks()
        {
            Card card = CardDatabase.Instance.AllCards.First();
            CollectionPresenter presenter = Spawn(card.Id, 3);
            int need = CollectionPresenter.SacrificeFodderNeeded();
            Assert.GreaterOrEqual(need, 1);
            presenter.BeginSacrificeSelectionForTests();
            StringAssert.Contains("FODDER 0/" + need, presenter.SacrificeCountTextForTests);
            presenter.SelectSacrificeSlotForTests(1);
            StringAssert.Contains("FODDER 1/" + need, presenter.SacrificeCountTextForTests);
            presenter.SelectSacrificeSlotForTests(1);
            StringAssert.Contains("FODDER 0/" + need, presenter.SacrificeCountTextForTests);
        }

        [Test]
        public void FodderLine_WithOneCopyOwned_StillReadsZeroOverNeeded_NotOneOverZero()
        {
            Card card = CardDatabase.Instance.AllCards.First();
            CollectionPresenter presenter = Spawn(card.Id, 1);
            presenter.BeginSacrificeSelectionForTests();
            StringAssert.Contains("FODDER 0/" + CollectionPresenter.SacrificeFodderNeeded(), presenter.SacrificeCountTextForTests);
            StringAssert.DoesNotContain("/0", presenter.SacrificeCountTextForTests);
        }

        [Test]
        public void SacrificeModal_ScrimIsNearOpaque_AndBlocksRaycasts()
        {
            Card card = CardDatabase.Instance.AllCards.First();
            CollectionPresenter presenter = Spawn(card.Id, 2);
            presenter.BeginSacrificeSelectionForTests();
            Image scrim = presenter.CanvasObjectForTests.transform.Find("DuplicateSelector").GetComponent<Image>();
            Assert.IsTrue(scrim.raycastTarget);
            Assert.GreaterOrEqual(scrim.color.a, 0.95f);
            Assert.AreEqual(scrim.transform.parent.childCount - 1, scrim.transform.GetSiblingIndex(), "the modal is the top-most child of the canvas");
        }
    }
}
