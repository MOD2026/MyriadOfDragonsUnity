using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1120 (P1120): a card tile shows art plus at most three numbers (cost, ATK, HP) and a rarity pip; no text on a tile extends outside the tile.</summary>
    public sealed class CardTileTextContainmentTests
    {
        private static GameObject BuildFace(CardFaceStyle style, Vector2 size)
        {
            var go = new GameObject("Tile", typeof(RectTransform));
            var rt = (RectTransform)go.transform; rt.sizeDelta = size;
            CardFaceKitV2.Build(rt, size, new CardFaceSpec
            {
                Name = "A VERY LONG CARD NAME THAT WOULD NOT FIT", Cost = 3, Attack = 12, Health = 9, EvolutionStep = 3, Style = style,
                Skill = "Warrior: Frontline fighter (+1 Attack already included above). Taunt: absorbs incoming lane damage before other cards."
            });
            return go;
        }

        [TestCase(CardFaceStyle.Grid, 172f, 258f)]
        [TestCase(CardFaceStyle.Hand, 126f, 176f)]
        [TestCase(CardFaceStyle.Board, 100f, 140f)]
        public void NoTileText_ExtendsOutsideTheTile_AndAtMostFourTextsShow(CardFaceStyle style, float w, float h)
        {
            GameObject go = BuildFace(style, new Vector2(w, h));
            try
            {
                var tile = (RectTransform)go.transform; Rect bounds = tile.rect; int shown = 0;
                var corners = new Vector3[4];
                foreach (Text t in go.GetComponentsInChildren<Text>(true))
                {
                    if (!t.enabled) continue;
                    shown++;
                    t.rectTransform.GetWorldCorners(corners);
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 local = tile.InverseTransformPoint(corners[i]);
                        Assert.GreaterOrEqual(local.x, bounds.xMin - 1f, t.name + " (" + style + ") starts left of the tile");
                        Assert.LessOrEqual(local.x, bounds.xMax + 1f, t.name + " (" + style + ") ends right of the tile");
                        Assert.GreaterOrEqual(local.y, bounds.yMin - 1f, t.name + " (" + style + ") starts under the tile");
                        Assert.LessOrEqual(local.y, bounds.yMax + 1f, t.name + " (" + style + ") ends over the tile");
                    }
                    Assert.AreNotEqual(VerticalWrapMode.Overflow, t.verticalOverflow, t.name + " must clip inside its rect, not overflow");
                }
                Assert.LessOrEqual(shown, 4, "a tile shows the cost, ATK, HP and the rarity pip at most");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void TheSkillLine_TheNameAndTheEvolutionWords_AreNeverShownOnATile()
        {
            GameObject go = BuildFace(CardFaceStyle.Grid, new Vector2(172f, 258f));
            try
            {
                foreach (Text t in go.GetComponentsInChildren<Text>(true))
                    if (t.name == "SkillLine" || t.name == "Name" || t.name == "EvolutionRibbon") Assert.IsFalse(t.enabled, t.name + " is off on a tile");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
