using System.Collections.Generic;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// WH-290: secondary screens must own an otherwise-empty midpoint tap.  These tests inspect
    /// the real presenter-built hierarchy, rather than a hand-authored rectangle or a callback
    /// flag, because the regression was caused by a decorative full-screen Image falling through
    /// to the still-live Home/Empire canvas.
    /// </summary>
    public class Wh290TapOwnershipTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned)
                if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            GameObject battlePass = GameObject.Find(BattlePassPresenter.CanvasName);
            if (battlePass != null) Object.DestroyImmediate(battlePass);
            GameObject deckBuilder = GameObject.Find("DeckBuilderCanvas");
            if (deckBuilder != null) Object.DestroyImmediate(deckBuilder);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [Test]
        public void BattlePass_MiddleTapIsOwnedByItsBuiltBlocker()
        {
            GameObject host = new GameObject("Wh290_BattlePassHost");
            _spawned.Add(host);
            BattlePassPresenter presenter = host.AddComponent<BattlePassPresenter>();
            presenter.Initialize(onBackToHome: null);

            Image blocker = presenter.CanvasObjectForTests.transform.Find("Background")?.GetComponent<Image>();
            Assert.IsNotNull(blocker, "The built Battle Pass must have a full-screen input blocker.");
            Assert.IsTrue(blocker.raycastTarget, "Battle Pass midpoint taps must not fall through to Home/Empire.");
            Assert.IsTrue(RectTransformUtility.RectangleContainsScreenPoint(
                blocker.rectTransform, new Vector2(960f, 540f), null));
        }

        [Test]
        public void DeckBuilder_MiddleTapIsOwnedByItsBuiltBlocker()
        {
            GameObject host = new GameObject("Wh290_DeckBuilderHost");
            _spawned.Add(host);
            DeckBuilderPresenter presenter = host.AddComponent<DeckBuilderPresenter>();
            presenter.Initialize(onBackToHome: null);

            Image blocker = GameObject.Find("DeckBuilderCanvas")?.transform.Find("Background")?.GetComponent<Image>();
            Assert.IsNotNull(blocker, "The built Deck Builder must have a full-screen input blocker.");
            Assert.IsTrue(blocker.raycastTarget, "Deck Builder midpoint taps must not fall through to Home/Empire.");
            Assert.IsTrue(RectTransformUtility.RectangleContainsScreenPoint(
                blocker.rectTransform, new Vector2(960f, 540f), null));
        }
    }
}
