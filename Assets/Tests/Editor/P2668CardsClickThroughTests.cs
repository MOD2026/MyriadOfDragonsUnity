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
    public sealed class P2668CardsClickThroughTests
    {
        private string _root;
        private GameObject _dbGo;
        private GameObject _presenterGo;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "P2668Cards_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            SaveSystem.OverrideRootDirectoryForTests(_root);
            _dbGo = new GameObject("P2668CardDatabase");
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
            _presenterGo = new GameObject("P2668Collection");
            CollectionPresenter presenter = _presenterGo.AddComponent<CollectionPresenter>();
            presenter.Initialize(null, null);
            presenter.ShowDetailForTests(id);
            return presenter;
        }

        [Test]
        public void SevenStarCard_UsesExplicitSevenStarMarker()
        {
            Card seven = CardDatabase.Instance.AllCards.FirstOrDefault(c => c.Rarity == 7);
            Assert.IsNotNull(seven, "demo card data must contain a rarity-7 card");
            CollectionPresenter presenter = Spawn(seven.Id, 1);
            Text marker = presenter.CanvasObjectForTests.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "RarityStarCount");
            Assert.IsNotNull(marker);
            Assert.AreEqual("x7", marker.text);
            Assert.IsTrue(marker.gameObject.activeSelf);
        }

        [Test]
        public void AutoSelectFodder_OnClick_UpdatesTheFodderCount()
        {
            Card card = CardDatabase.Instance.AllCards.First();
            CollectionPresenter presenter = Spawn(card.Id, 2);
            Button burn = presenter.CanvasObjectForTests.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Btn_Burn");
            Assert.IsNotNull(burn);
            burn.onClick.Invoke();
            Button auto = presenter.CanvasObjectForTests.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "DuplicateAutoSelect");
            Assert.IsNotNull(auto);
            auto.onClick.Invoke();
            Text copies = presenter.CanvasObjectForTests.transform.Find("DuplicateSelector/DuplicateSelectorCopies")?.GetComponent<Text>();
            Assert.IsNotNull(copies);
            StringAssert.Contains("FODDER 1/1", copies.text);
        }
    }
}
