using System.Linq;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    public sealed class HomeHitRectTests
    {
        [Test]
        public void HomeHitRects_DoNotOverlap_AndMenuKeepsMobileTargetInsideCanvas()
        {
            HomeArtBoundLayout.Control[] controls =
            {
                HomeArtBoundLayout.Identity, HomeArtBoundLayout.Quests, HomeArtBoundLayout.WorldMap,
                HomeArtBoundLayout.Guild, HomeArtBoundLayout.Shop, HomeArtBoundLayout.Chat,
                HomeArtBoundLayout.Menu, HomeArtBoundLayout.Events, HomeArtBoundLayout.HudGold,
                HomeArtBoundLayout.HudGems, HomeArtBoundLayout.HudStamina
            };

            Rect[] rects = controls.Select(HomeArtBoundLayout.HitRectForTests).ToArray();
            for (int i = 0; i < rects.Length; i++)
                for (int j = i + 1; j < rects.Length; j++)
                    Assert.IsFalse(rects[i].Overlaps(rects[j]), controls[i].Name + " overlaps " + controls[j].Name);

            Rect menu = HomeArtBoundLayout.HitRectForTests(HomeArtBoundLayout.Menu);
            Assert.GreaterOrEqual(menu.width, 126f);
            Assert.GreaterOrEqual(menu.height, 126f);
            Assert.AreEqual(931.9f, menu.y, 0.1f);
            Assert.LessOrEqual(menu.yMax, 1058f);
        }
    }
}
