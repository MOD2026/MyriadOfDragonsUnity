using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1427: the seven rarity colours of the name plates pass the game's own colour-blind distance and carry readable text.</summary>
    public class RarityColourCodeTests
    {
        [Test]
        public void SevenColours_ClosestPairPassesTheColourBlindDistance()
        {
            Assert.AreEqual(7, ColorSafety.RarityColors.Length); Assert.AreEqual(7, ColorSafety.RarityNames.Length);
            float d = ColorSafety.MinPairDistance(ColorSafety.RarityNames, ColorSafety.RarityColors, out string pair, out string type);
            Assert.GreaterOrEqual(d, ColorSafety.MinDistance, pair + " under " + type);
        }

        [Test]
        public void PlateText_IsReadableOnEveryPlate()
        {
            for (int r = 1; r <= 7; r++)
            {
                Color p = ColorSafety.RarityColor(r), t = ColorSafety.RarityTextColor(r);
                float lp = 0.2126f * p.r + 0.7152f * p.g + 0.0722f * p.b, lt = 0.2126f * t.r + 0.7152f * t.g + 0.0722f * t.b;
                Assert.GreaterOrEqual(Mathf.Abs(lp - lt), 0.35f, "rarity " + r);
            }
        }
    }
}
