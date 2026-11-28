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
    public sealed class P2674FormationClickThroughTests
    {
        private string _root;
        private GameObject _dbGo;
        private GameObject _presenterGo;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "P2674Formation_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            SaveSystem.OverrideRootDirectoryForTests(_root);
            _dbGo = new GameObject("P2674FormationDatabase");
            _dbGo.AddComponent<CardDatabase>().Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            if (_presenterGo != null) Object.DestroyImmediate(_presenterGo);
            if (_dbGo != null) Object.DestroyImmediate(_dbGo);
            Object.DestroyImmediate(GameObject.Find("DeckBuilderCanvas"));
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        [Test]
        public void FormationTrayCard_OnClickThenSlot_OnClickPlacesTheCard()
        {
            PlayerProfile profile = MyriadOfDragons.Metagame.DemoData.DemoReviewProfile.Build();
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();
            _presenterGo = new GameObject("P2674FormationPresenter");
            DeckBuilderPresenter presenter = _presenterGo.AddComponent<DeckBuilderPresenter>();
            presenter.Initialize(null, startOnFormation: true);
            Button card = presenter.CanvasObjectForTests.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "DeckStripCard_0");
            Button slot = presenter.CanvasObjectForTests.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name.StartsWith("FormationTile_"));
            Assert.IsNotNull(card, "the Formation tab exposes a selectable deck-card list");
            Assert.IsNotNull(slot, "the Formation tab exposes a selectable slot");
            card.onClick.Invoke();
            slot.onClick.Invoke();
            Assert.GreaterOrEqual(presenter.FormationPreviewForTests.AllPlaced.Count(), 1, "card selection and slot click place a card in the Formation tab");
            Text count = presenter.CanvasObjectForTests.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "FormationDeckCardCount");
            Assert.IsNotNull(count);
            StringAssert.StartsWith("DECK CARDS ", count.text);
        }
    }
}
