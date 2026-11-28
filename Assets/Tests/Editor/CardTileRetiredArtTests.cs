using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-497: a retired painting never reaches a card tile. A retired id with a figure resolves to the figure sprite, not the tile PNG; any other id keeps its tile PNG. Written, NOT run.</summary>
    public class CardTileRetiredArtTests
    {
        private Texture2D _tex;
        private Sprite Make(string name) { _tex = _tex != null ? _tex : new Texture2D(4, 4); Sprite s = Sprite.Create(_tex, new Rect(0, 0, 4, 4), Vector2.zero); s.name = name; return s; }

        [TearDown] public void TearDown() { if (_tex != null) Object.DestroyImmediate(_tex); _tex = null; }

        [Test]
        public void Resolver_RetiredWithFigure_ReturnsFigureNotTilePng()
        {
            foreach (string id in CardFaceArt.RetiredPaintings)
            {
                Sprite fig = Make("fig"), png = Make("png");
                Assert.AreSame(fig, CardTileCompositionV1.ResolveTileArt(id, fig, png), id);
            }
        }

        [Test]
        public void Resolver_RetiredWithoutFigure_KeepsTilePng_AndNonRetiredKeepsTilePng()
        {
            Sprite png = Make("png"), fig = Make("fig");
            foreach (string id in CardFaceArt.RetiredPaintings) Assert.AreSame(png, CardTileCompositionV1.ResolveTileArt(id, null, png), id);
            Assert.AreSame(png, CardTileCompositionV1.ResolveTileArt("archangel", null, png));
            Assert.AreSame(png, CardTileCompositionV1.ResolveTileArt("archangel", fig, png), "a non-retired id never takes the figure here");
        }

        [Test]
        public void LoadPortraitTile_RetiredWithFigure_IsTheFigureSprite_NonRetiredIsTheTilePng()
        {
            CardFaceArt.ResetForTests();
            int checkedRetired = 0;
            foreach (string id in CardFaceArt.RetiredPaintings)
            {
                if (!CardFaceArt.FigureExists(id)) continue;
                Sprite got = CardTileCompositionV1.LoadPortraitTile(id);
                Assert.IsTrue(CardFaceArt.IsFace(got), id + " must be the figure crop, got " + (got != null ? got.name : "null"));
                checkedRetired++;
            }
            Assert.Greater(checkedRetired, 0);
            Sprite plain = CardTileCompositionV1.LoadPortraitTile("archangel");
            Assert.NotNull(plain);
            Assert.IsFalse(CardFaceArt.IsFace(plain));
        }
    }
}
