using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-507: the Home's name tags fit their plates, the ground sits in the dusk palette, and a building with no texture wears stone, not white. Relationships only. Written, NOT run.</summary>
    public class HomeFitAndFallbackTests
    {
        [Test]
        public void TheTagText_IsInsideItsPlate_With12PxClear_AndShrinksToA16PxFloor()
        {
            Vector2 plate = HomeTagLook.PlateSize, text = HomeTagLook.TextSize;
            Assert.LessOrEqual(text.x, plate.x - 24f + 0.001f); Assert.LessOrEqual(text.y, plate.y - 24f + 0.001f);
            Assert.Greater(text.x, 0f); Assert.Greater(text.y, 0f);
            Assert.GreaterOrEqual(HomeTagLook.MinFontSize, 16);
            Assert.LessOrEqual(HomeTagLook.MinFontSize, HomeTagLook.FontSize);
        }

        [Test]
        public void TheGroundTint_IsCoolAndDarkerThanTheOldNeutralOne()
        {
            Color old = new Color(0.82f, 0.80f, 0.78f), t = DioramaLook.GroundTint;
            Assert.GreaterOrEqual(t.b, t.r, "cool: blue at least red");
            Assert.Less(t.r * 0.299f + t.g * 0.587f + t.b * 0.114f, old.r * 0.299f + old.g * 0.587f + old.b * 0.114f, "darker than the neutral tint that read as bright yellow under the warm key");
        }

        [Test]
        public void TheFallbackBuildingTexture_IsNotWhiteAndNotFlat()
        {
            Texture2D tex = EmpireWorldPilot.FallbackStoneTexture();
            Assert.NotNull(tex);
            Color32[] px = tex.GetPixels32();
            float sum = 0f, min = 1f, max = 0f;
            foreach (Color32 c in px) { float l = (c.r * 0.299f + c.g * 0.587f + c.b * 0.114f) / 255f; sum += l; if (l < min) min = l; if (l > max) max = l; }
            Assert.Less(sum / px.Length, 0.8f, "not white");
            Assert.Greater(max - min, 0.05f, "a texture, not a flat colour");
            Assert.AreSame(tex, EmpireWorldPilot.FallbackStoneTexture(), "built once");
        }
    }
}
