using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-136 (D398): written, NOT run. The card face shows the 3D figure; six cards still fall back to their painting; the retired paintings never appear; a missing figure never gives a null sprite.</summary>
    public class CardFaceArtTests
    {
        private GameObject _go;
        private CardDatabase _db;

        [SetUp]
        public void SetUp()
        {
            CardFaceArt.ResetForTests();
            _go = new GameObject("CardFaceDb");
            CardDatabase database = _go.AddComponent<CardDatabase>();
            database.Initialize();
            _db = CardDatabase.Instance ?? database;
        }

        [TearDown]
        public void TearDown() { if (_go != null) Object.DestroyImmediate(_go); }

        // ---------------------------------------------------------------- the pure rule
        [Test]
        public void AFigureWins_ThenAnUnretiredPainting_ThenTheNeutralCardBack()
        {
            Assert.AreEqual(CardFaceArt.Source.Figure, CardFaceArt.Resolve("butcher", true, true));
            Assert.AreEqual(CardFaceArt.Source.Painting, CardFaceArt.Resolve("tribal_warrior", false, true));
            Assert.AreEqual(CardFaceArt.Source.CardBack, CardFaceArt.Resolve("tribal_warrior", false, false), "never nothing");
        }

        [Test]
        public void TheRetiredPaintings_NeverResolveToAPainting_EvenWhenOneExistsAndTheFigureIsMissing()
        {
            foreach (string id in new[] { "centaur", "screaming_knight", "dark_elf_witch", "cult_devotee", "elf_wanderer", "hooded_rogue" })
            {
                Assert.AreNotEqual(CardFaceArt.Source.Painting, CardFaceArt.Resolve(id, false, true), id);
                Assert.AreEqual(CardFaceArt.Source.CardBack, CardFaceArt.Resolve(id, false, true), id);
                Assert.AreEqual(CardFaceArt.Source.Figure, CardFaceArt.Resolve(id, true, true), id + " uses its figure");
            }
        }

        [Test]
        public void TheSixCardsWithoutAFigureYet_AreNoneOfTheRetiredOnes()
        {
            Assert.AreEqual(6, CardFaceArt.FigureComing.Length);
            foreach (string id in CardFaceArt.FigureComing) Assert.IsFalse(CardFaceArt.RetiredPaintings.Contains(id), id);
        }

        [Test]
        public void TheCrop_IsTheAlphaBoundsWhenTheDataFitsTheTexture_ElseTheWholeTexture()
        {
            Rect whole = CardFaceArt.CropRect("no_such_card", 100, 200);
            Assert.AreEqual(new Rect(0f, 0f, 100f, 200f), whole);
            Texture2D tex = Resources.Load<Texture2D>(CardFaceArt.FigureResource("butcher"));
            Assert.IsNotNull(tex);
            Rect crop = CardFaceArt.CropRect("butcher", tex.width, tex.height);
            Assert.LessOrEqual(crop.width, tex.width); Assert.LessOrEqual(crop.height, tex.height);
            Assert.Greater(crop.width, 0f); Assert.GreaterOrEqual(crop.xMin, 0f); Assert.GreaterOrEqual(crop.yMin, 0f);
            Assert.AreEqual(new Rect(0f, 0f, tex.width + 1, tex.height + 1), CardFaceArt.CropRect("butcher", tex.width + 1, tex.height + 1), "data for another size is ignored");
        }

        // ---------------------------------------------------------------- every card
        [Test]
        public void EveryCardId_ResolvesToAFigureOrTheDocumentedFallback()
        {
            var lacking = new List<string>();
            foreach (Card card in _db.AllCards)
            {
                bool figure = CardFaceArt.FigureExists(card.Id);
                bool painting = _db.GetPaintingForTests(card) != null;
                CardFaceArt.Source s = CardFaceArt.Resolve(card.Id, figure, painting);
                if (figure) { Assert.AreEqual(CardFaceArt.Source.Figure, s, card.Id); continue; }
                lacking.Add(card.Id);
                Assert.AreEqual(CardFaceArt.Source.Painting, s, card.Id + " has no figure: its painting is the fallback");
                CollectionAssert.Contains(CardFaceArt.FigureComing, card.Id, card.Id + " is not one of the six documented fallbacks");
            }
            // CR-158: the six figures have landed since CR-136, so the documented list is an upper bound that shrinks: every card that still lacks a figure is on it, and none off it does.
            foreach (string id in lacking) CollectionAssert.Contains(CardFaceArt.FigureComing, id, id);
            foreach (string id in CardFaceArt.FigureComing) Assert.AreEqual(!CardFaceArt.FigureExists(id), lacking.Contains(id), id + ": on the list exactly while its figure is missing");
        }

        [Test]
        public void GetArt_GivesTheFigureWhereOneExists_AndNeverTheRetiredPainting()
        {
            foreach (Card card in _db.AllCards)
            {
                Sprite art = _db.GetArt(card);
                Assert.IsNotNull(art, card.Id + ": a missing figure never gives a null sprite");
                if (CardFaceArt.FigureExists(card.Id)) StringAssert.EndsWith("_face", art.name, card.Id);
                if (CardFaceArt.RetiredPaintings.Contains(card.Id)) Assert.AreNotSame(_db.GetPaintingForTests(card), art, card.Id + " must never draw its retired painting");
            }
        }

        [Test]
        public void TheFiveRetiredPaintings_AllHaveFigures_SoTheyShowTheFigure()
        {
            foreach (string id in new[] { "centaur", "screaming_knight", "dark_elf_witch", "cult_devotee", "elf_wanderer" })
            {
                Assert.IsTrue(CardFaceArt.FigureExists(id), id + " has a 3D figure");
                Card card = _db.GetCard(id);
                if (card != null) StringAssert.EndsWith("_face", _db.GetArt(card).name);
            }
        }

        [Test]
        public void TheSixDocumentedCards_ShowTheirFigureOnceItLands_AndTheirPaintingUntilThen()
        {
            foreach (string id in CardFaceArt.FigureComing)
            {
                Card card = _db.GetCard(id);
                if (card == null) continue;
                if (CardFaceArt.FigureExists(id)) StringAssert.EndsWith("_face", _db.GetArt(card).name, id + " has its figure now");
                else Assert.AreSame(_db.GetPaintingForTests(card), _db.GetArt(card), id);
            }
        }
    }
}
