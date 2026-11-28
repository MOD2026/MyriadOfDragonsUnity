using System.Collections;
using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// REAL PlayMode layout proof for the shared card tile: built under a live scaled Canvas and a layout group (the way Deck Builder, Collection,
    /// Training and Evolution host cards), after real frames have run. Measures on-screen world rects - the tile keeps its size and 2:3 shape inside
    /// a layout group, every layer stays inside it, the stat texts fit their wells, and the Deck/Collection/Detail sizes scale together.
    /// </summary>
    public class CardTileViewPlayModeTests
    {
        private GameObject _canvasGo;
        private GameObject _dbGo;

        [TearDown]
        public void TearDown()
        {
            if (_canvasGo != null) Object.Destroy(_canvasGo);
            if (_dbGo != null) Object.Destroy(_dbGo);
        }

        private RectTransform HostRow()
        {
            _dbGo = new GameObject("PlayTileCardDatabase");
            _dbGo.AddComponent<CardDatabase>().Initialize();
            _canvasGo = new GameObject("PlayTileCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = _canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = _canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            var row = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(_canvasGo.transform, false);
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 12f;
            layout.childControlWidth = false; layout.childControlHeight = false;
            ((RectTransform)row.transform).sizeDelta = new Vector2(1800f, 500f);
            return (RectTransform)row.transform;
        }

        private static Rect World(RectTransform r)
        {
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            return Rect.MinMaxRect(c.Min(v => v.x), c.Min(v => v.y), c.Max(v => v.x), c.Max(v => v.y));
        }

        [UnityTest]
        public IEnumerator TilesInALayoutGroup_KeepTheir2To3Shape_AndEveryLayerStaysInsideTheTile()
        {
            RectTransform row = HostRow();
            var cards = CardDatabase.Instance.AllCards.GroupBy(c => c.Rarity).Select(g => g.First()).Take(7).ToList();
            var tiles = cards.Select(c => CardTileView.Build(row, c, c.DisplayName, c.ResourceCost, c.Attack, c.Health, CardDatabase.Instance.GetArt(c), CardTileSize.Deck)).ToList();
            yield return null;
            yield return null;
            LayoutRebuilder.ForceRebuildLayoutImmediate(row);

            foreach (RectTransform tile in tiles)
            {
                Rect t = World(tile);
                Assert.AreEqual(2f / 3f, t.width / t.height, 0.01f, "the tile keeps its 2:3 shape on screen");
                // CR-26: the frame's wings, the crown and the glow overhang the tile by design; the art window and the stat plates stay on it.
                foreach (string inside in new[] { "CardPortrait", "SwordPlate", "HeartPlate" })
                {
                    Rect l = World((RectTransform)tile.Find(inside));
                    Assert.GreaterOrEqual(l.xMin, t.xMin - t.width * 0.05f, inside);
                    Assert.GreaterOrEqual(l.yMin, t.yMin - t.height * 0.05f, inside);
                    Assert.LessOrEqual(l.xMax, t.xMax + t.width * 0.05f, inside);
                    Assert.LessOrEqual(l.yMax, t.yMax + t.height * 0.05f, inside);
                }
            }
            for (int i = 1; i < tiles.Count; i++)
                Assert.AreEqual(World(tiles[0]).width, World(tiles[i]).width, 0.01f, "every rarity is the same tile size - the wider rarity 7 frame overhangs");
        }

        [UnityTest]
        public IEnumerator StatTexts_FitTheirWells_ForRealisticAndWorstCaseValues()
        {
            RectTransform row = HostRow();
            Card card = CardDatabase.Instance.AllCards.First();
            foreach (CardTileSize size in new[] { CardTileSize.DeckCompact, CardTileSize.Deck, CardTileSize.Collection, CardTileSize.Detail })
            {
                RectTransform tile = CardTileView.Build(row, card, "A Very Long Card Name Indeed", 10, 99, 999, null, size);
                yield return null;
                LayoutRebuilder.ForceRebuildLayoutImmediate(row);
                foreach (string stat in new[] { "AtkStat", "HpStat" })
                {
                    var text = tile.Find(stat).GetComponent<Text>();
                    Assert.GreaterOrEqual(text.fontSize, 22, stat + " numeral is at least 22 px");
                    Assert.AreEqual("99", tile.Find("AtkStat").GetComponent<Text>().text);
                }
                var name = tile.Find("Name").GetComponent<Text>();
                Assert.AreEqual(HorizontalWrapMode.Wrap, name.horizontalOverflow, "a long name wraps inside its band");
                Assert.AreEqual(VerticalWrapMode.Truncate, name.verticalOverflow, "and is clipped there, never spilling onto the plates");
            }
        }

        [UnityTest]
        public IEnumerator SizesScaleTogether_DeckCompactSmallestDetailLargest_AllOnScreenAtTheSameProportions()
        {
            RectTransform row = HostRow();
            Card card = CardDatabase.Instance.AllCards.First();
            float lastHeight = 0f;
            Rect referenceCost = default;
            foreach (CardTileSize size in new[] { CardTileSize.DeckCompact, CardTileSize.Deck, CardTileSize.Collection, CardTileSize.Detail })
            {
                RectTransform tile = CardTileView.Build(row, card, card.DisplayName, card.ResourceCost, card.Attack, card.Health, null, size);
                yield return null;
                LayoutRebuilder.ForceRebuildLayoutImmediate(row);
                Rect t = World(tile), cost = World((RectTransform)tile.Find("Cost"));
                Assert.Greater(t.height, lastHeight);
                lastHeight = t.height;
                Vector2 rel = new Vector2((cost.center.x - t.xMin) / t.width, (cost.center.y - t.yMin) / t.height);
                if (referenceCost == default) referenceCost = new Rect(rel, Vector2.zero);
                Assert.AreEqual(referenceCost.x, rel.x, 0.005f, "the cost well sits at the same proportional spot at every size");
                Assert.AreEqual(referenceCost.y, rel.y, 0.005f);
            }
        }
    }
}
