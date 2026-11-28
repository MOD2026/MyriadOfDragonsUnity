using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// The ONE card face (CardTileView over CardFaceKitV2, KIT_CARD_FACE_V2) for every card on screen (CR-26): rarity 1-7 frames, window-cropped art,
    /// cost diamond / sword plate / heart plate, name band on grid tiles only. Layout is measured on real RectTransforms and on the pure layout math.
    /// </summary>
    public class CardTileViewLayoutTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private CardDatabase _db;

        [SetUp]
        public void SetUp()
        {
            var go = new GameObject("TileTestCardDatabase");
            _spawned.Add(go);
            go.AddComponent<CardDatabase>().Initialize();
            _db = CardDatabase.Instance;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private RectTransform Canvas()
        {
            var go = new GameObject("TileCanvas", typeof(RectTransform), typeof(UnityEngine.Canvas));
            _spawned.Add(go);
            return (RectTransform)go.transform;
        }

        private RectTransform Tile(Card card, CardTileSize size = CardTileSize.Deck, CardTileState state = CardTileState.Normal, bool compact = false, bool hand = false, Vector2? px = null)
        {
            RectTransform t = CardTileView.Build(Canvas(), card, card.DisplayName, card.ResourceCost, card.Attack, card.Health, _db.GetArt(card), size, state, compact, px, hand);
            LayoutRebuilder.ForceRebuildLayoutImmediate(t);
            return t;
        }

        private IEnumerable<Card> OneOfEachRarity() => _db.AllCards.GroupBy(c => c.Rarity).Select(g => g.First());

        // ---------------------------------------------------------------- one structure everywhere

        [Test]
        public void EveryCard_AtEverySizeAndStyle_HasTheSameLayersInTheSameOrder()
        {
            foreach (Card card in OneOfEachRarity())
                foreach (CardTileSize size in System.Enum.GetValues(typeof(CardTileSize)))
                    foreach (bool compact in new[] { false, true })
                        foreach (bool hand in new[] { false, true })
                        {
                            RectTransform tile = Tile(card, size, CardTileState.Normal, compact, hand);
                            CollectionAssert.AreEqual(CardFaceKitV2.LayerNames, tile.Cast<Transform>().Select(t => t.name).ToArray(), $"{card.Id} @ {size} compact={compact} hand={hand}");
                        }
        }

        [Test]
        public void EveryTileSize_IsExactly2To3_AndMatchesTheKnownDeckAndCollectionSizes()
        {
            foreach (CardTileSize size in System.Enum.GetValues(typeof(CardTileSize)))
            {
                Vector2 v = CardTileView.SizeFor(size);
                Assert.AreEqual(2f / 3f, v.x / v.y, 0.002f, size.ToString());
            }
            Assert.AreEqual(CardTileCompositionV1.DisplaySizeForDeck(false), CardTileView.SizeFor(CardTileSize.Deck));
            Assert.AreEqual(CardTileCompositionV1.DisplaySizeForDeck(true), CardTileView.SizeFor(CardTileSize.DeckCompact));
            Assert.AreEqual(CardTileCompositionV1.DisplaySizeForCollection(), CardTileView.SizeFor(CardTileSize.Collection));
        }

        // ---------------------------------------------------------------- rarity 1-7 -> the kit frames

        [Test]
        public void EveryRarity1To7_MapsToItsOwnKitFrame_AndAllSevenPiecesImport()
        {
            string[] names = { "Iron", "Copper", "Emerald", "Sapphire", "Amethyst", "Crimson", "Radiant" };
            for (int r = 1; r <= 7; r++)
            {
                Assert.AreEqual($"CF2_Rarity{r}_{names[r - 1]}_Frame", CardFaceKitV2.RarityPiece(r));
                Assert.IsNotNull(Resources.Load<Sprite>(CardFaceKitV2.ResourceRoot + CardFaceKitV2.RarityPiece(r)), "frame " + r);
                if (r >= 5) Assert.IsNotNull(Resources.Load<Sprite>(CardFaceKitV2.ResourceRoot + CardFaceKitV2.RarityPiece(r) + "_Glow"), "glow " + r);
            }
            Assert.AreEqual(1, CardFaceKitV2.ClampRarity(0)); Assert.AreEqual(7, CardFaceKitV2.ClampRarity(9));
        }

        [Test]
        public void TheTileUsesTheFrameOfTheCardsOwnRarity_CrownAndGlowOnlyOnRarity5To7()
        {
            foreach (Card card in OneOfEachRarity())
            {
                RectTransform tile = Tile(card);
                Assert.AreSame(CardFaceKitV2.ThinBorder(), tile.Find("CardFrame").GetComponent<Image>().sprite, card.Id + ": CR-1427 the tile wears one thin neutral border, not the ornate frame of its rarity");
                Assert.AreEqual(0f, tile.Find("CardCrown").GetComponent<Image>().color.a, card.Id + ": no crown drawn"); { Image bd = tile.Find("RarityGlow").GetComponent<Image>(); bool fig = CardFaceArt.IsFace(tile.Find("CardPortrait").GetComponent<Image>().sprite); if (fig) { Assert.AreSame(CardFaceKitV2.RarityBackdrop(card.Rarity), bd.sprite, card.Id + ": CR-1493 a figure tile has the rarity backdrop behind it"); Assert.Greater(bd.color.a, 0f, card.Id + ": backdrop not clear"); } else Assert.AreEqual(0f, bd.color.a, card.Id + ": no backdrop without a figure"); }
                Assert.AreEqual(card.Rarity >= 5, tile.Find("CardCrown").GetComponent<Image>().enabled, card.Id + " crown only on 5-7");
                Assert.AreEqual(CardFaceArt.IsFace(tile.Find("CardPortrait").GetComponent<Image>().sprite), tile.Find("RarityGlow").GetComponent<Image>().enabled, card.Id + " CR-1493: the backdrop layer is on exactly when the tile shows a figure");
            }
        }

        [Test]
        public void TheWindowIsTheSameSizeForEveryRarity_SoRarity7sWingsOverhangInsteadOfShrinkingTheArt()
        {
            var size = new Vector2(200f, 300f);
            Rect reference = CardFaceKitV2.ComputeLayout(size, 1, CardFaceStyle.Grid).Window;
            for (int r = 1; r <= 7; r++)
            {
                CardFaceKitV2.FaceLayout l = CardFaceKitV2.ComputeLayout(size, r, CardFaceStyle.Grid);
                Assert.AreEqual(reference.height, l.Window.height, 0.01f, "window height, rarity " + r);
                Assert.AreEqual(reference.width, l.Window.width, reference.width * 0.12f, "window width stays close, rarity " + r);
                Assert.AreEqual(size.x * 0.5f, l.Window.center.x, size.x * 0.03f, "the window is centred");
            }
            Rect r7 = CardFaceKitV2.ComputeLayout(size, 7, CardFaceStyle.Grid).Frame;
            Rect r1 = CardFaceKitV2.ComputeLayout(size, 1, CardFaceStyle.Grid).Frame;
            Assert.Greater(r7.width, r1.width, "rarity 7 is the wider frame (wings)");
        }

        // ---------------------------------------------------------------- art, plates, numerals, name band

        [Test]
        public void ThePortrait_IsCroppedToTheWindowAspect_NeverStretched()
        {
            Card card = _db.AllCards.First();
            RectTransform tile = Tile(card);
            Image portrait = tile.Find("CardPortrait").GetComponent<Image>();
            Assert.IsNotNull(portrait.sprite);
            Rect window = CardFaceKitV2.ComputeLayout(CardTileView.SizeFor(CardTileSize.Deck), card.Rarity, CardFaceStyle.Grid).Window;
            Assert.AreEqual(window.width / window.height, portrait.sprite.rect.width / portrait.sprite.rect.height, 0.01f, "the crop matches the window aspect, so it is not stretched");
        }

        [Test]
        public void StatPlacement_CostTopLeft_AtkBottomLeft_HpBottomRight_AtEveryStyle()
        {
            foreach (CardFaceStyle style in System.Enum.GetValues(typeof(CardFaceStyle)))
            {
                var size = new Vector2(120f, 180f);
                CardFaceKitV2.FaceLayout l = CardFaceKitV2.ComputeLayout(size, 3, style);
                Assert.Less(l.Diamond.center.x, size.x * 0.5f, style + " cost left");
                Assert.Greater(l.Diamond.center.y, size.y * 0.5f, style + " cost top");
                Assert.Less(l.Sword.center.x, size.x * 0.5f, style + " attack left"); Assert.Less(l.Sword.center.y, size.y * 0.3f, style + " attack bottom");
                Assert.Greater(l.Heart.center.x, size.x * 0.5f, style + " health right"); Assert.Less(l.Heart.center.y, size.y * 0.3f, style + " health bottom");
                Assert.IsFalse(l.Sword.Overlaps(l.Heart), style + " plates do not overlap");
            }
        }

        [Test]
        public void TheNumerals_AreBareValuesAtLeast22px_AndAtLeast18pxOnTheHandCard()
        {
            Card card = _db.AllCards.First();
            RectTransform tile = CardTileView.Build(Canvas(), card, "Custom Name", 7, 11, 13, null);
            Assert.AreEqual("Custom Name", tile.Find("Name").GetComponent<Text>().text);
            Assert.AreEqual("7", tile.Find("Cost").GetComponent<Text>().text);
            Assert.AreEqual("11", tile.Find("AtkStat").GetComponent<Text>().text);
            Assert.AreEqual("13", tile.Find("HpStat").GetComponent<Text>().text);
            foreach (CardFaceStyle style in new[] { CardFaceStyle.Board, CardFaceStyle.Grid })
                foreach (float h in new[] { 160f, 225f, 285f, 315f, 420f })
                    Assert.GreaterOrEqual(CardFaceKitV2.ComputeLayout(new Vector2(h * 2f / 3f, h), 3, style).NumeralSize, 22, $"{style} {h}");
            Assert.GreaterOrEqual(CardFaceKitV2.ComputeLayout(new Vector2(100f, 140f), 3, CardFaceStyle.Hand).NumeralSize, 18, "the 100x140 hand card");
        }

        [Test]
        public void TheNameBand_ExistsOnGridTilesOnly_NotOnBoardOrHandCards()
        {
            Card card = _db.AllCards.First();
            RectTransform grid = Tile(card), board = Tile(card, compact: true, px: new Vector2(107f, 160f)), hand = Tile(card, hand: true, px: new Vector2(100f, 140f));
            Assert.IsTrue(grid.Find("NameBand").GetComponent<Image>().enabled); Assert.IsTrue(grid.Find("Name").GetComponent<Text>().enabled);
            foreach (RectTransform t in new[] { board, hand })
            {
                Assert.IsFalse(t.Find("NameBand").GetComponent<Image>().enabled);
                Assert.IsFalse(t.Find("Name").GetComponent<Text>().enabled);
            }
        }

        [Test]
        public void TheHandCard_UsesTheSmallHandFrame_AndNoCrownOrGlow()
        {
            Card card = _db.AllCards.OrderByDescending(c => c.Rarity).First();
            RectTransform hand = Tile(card, hand: true, px: new Vector2(100f, 140f));
            Assert.AreEqual("CF2_HandCard_Frame_Small", hand.Find("CardFrame").GetComponent<Image>().sprite.name);
            Assert.IsFalse(hand.Find("CardCrown").GetComponent<Image>().enabled);
            Assert.AreEqual(CardFaceArt.IsFace(hand.Find("CardPortrait").GetComponent<Image>().sprite), hand.Find("RarityGlow").GetComponent<Image>().enabled, "CR-1493: the hand tile has the backdrop exactly when it shows a figure");
        }

        // ---------------------------------------------------------------- states, input

        [Test]
        public void Selected_ShowsTheSelectionGlow_Locked_DimsTheFace_Normal_ShowsNeither()
        {
            Card card = _db.AllCards.First();
            RectTransform normal = Tile(card), selected = Tile(card, state: CardTileState.Selected), locked = Tile(card, state: CardTileState.Locked);
            Assert.IsFalse(normal.Find("SelectedRing").GetComponent<Image>().enabled);
            Assert.IsFalse(normal.Find("LockedVeil").GetComponent<Image>().enabled);
            Assert.IsTrue(selected.Find("SelectedRing").GetComponent<Image>().enabled);
            Assert.AreEqual("Selection_Glow_Square", selected.Find("SelectedRing").GetComponent<Image>().sprite.name);
            Assert.IsTrue(locked.Find("LockedVeil").GetComponent<Image>().enabled);
            Assert.Less(locked.Find("CardFrame").GetComponent<Image>().color.g, normal.Find("CardFrame").GetComponent<Image>().color.g, "locked frame is dimmer");
        }

        [Test]
        public void EveryLayer_IsNonRaycast_SoTheCallersButtonOwnsInput()
        {
            foreach (Card card in OneOfEachRarity())
                foreach (Graphic g in Tile(card, state: CardTileState.Selected).GetComponentsInChildren<Graphic>(true))
                    Assert.IsFalse(g.raycastTarget, $"{card.Id}/{g.name}");
        }

        [Test]
        public void FaceDown_IsTheKitCardBack()
        {
            Card card = _db.AllCards.First();
            RectTransform back = CardTileView.Build(Canvas(), card, "?", 0, 0, 0, null, faceDown: true);
            Assert.AreEqual("CardBack_Full", back.Find("CardBack").GetComponent<Image>().sprite.name);
            Assert.IsNull(back.Find("AtkStat"), "an unknown card shows no stats");
        }

        [Test]
        public void ANullCardOrPortrait_DegradesToAFrameWithoutArt_NotAThrowOrARectangle()
        {
            RectTransform t = CardTileView.Build(Canvas(), null, "?", 0, 0, 0, null);
            Assert.IsNotNull(t.Find("CardFrame"));
            Image portrait = t.Find("CardPortrait").GetComponent<Image>();
            Assert.IsFalse(portrait.enabled, "no art, no flat rectangle");
        }

        [Test]
        public void NoLayerIsAFilledPlate_EverySpriteImageHasAShapedSprite()
        {
            foreach (Card card in OneOfEachRarity())
                foreach (CardTileState state in System.Enum.GetValues(typeof(CardTileState)))
                    foreach (Image i in Tile(card, state: state).GetComponentsInChildren<Image>(true))
                        Assert.IsFalse(i.enabled && i.color.a > 0.05f && i.sprite == null, $"{card.Id}/{state}: '{i.name}' draws a flat rectangle");
        }
    }
}
