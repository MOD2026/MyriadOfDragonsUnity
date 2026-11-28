using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-472 guards for the Home 3D pass against the approved mock (relationships, not magnitudes). Written without a Unity run: NOT compiled or run here.</summary>
    public class HomeMockPassTests
    {
        private static float Warmth(Color c) => c.r / Mathf.Max(0.01f, c.b);
        private static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        [Test]
        public void TheKeyLight_IsWarmerThanTheFill_AndTheFillIsCool()
        {
            Assert.Greater(Warmth(DioramaLook.KeyColour), Warmth(DioramaLook.SkyFill) * 1.3f, "a warm key over a cooler fill");
            Assert.Greater(DioramaLook.SkyFill.b, DioramaLook.SkyFill.r, "the sky fill is blue");
            Assert.Greater(DioramaLook.GroundBounce.r, DioramaLook.GroundBounce.b, "the ground bounce is warm");
            Assert.That(DioramaLook.KeySunPitch, Is.InRange(20f, 50f), "low enough for long warm shadows, high enough to light the roofs");
        }

        [Test]
        public void TheHaze_IsLighterThanBefore_NotOrange_AndTheShaftsAreStronger()
        {
            Assert.Greater(Luma(DioramaLook.FogColour), Luma(new Color(0.30f, 0.36f, 0.46f)), "the old dark navy haze");
            Assert.GreaterOrEqual(DioramaLook.FogColour.b, DioramaLook.FogColour.r, "a cool haze, so the scene is not one orange or olive field");
            Assert.Greater(DioramaLook.ShaftGain, 1f);
            Assert.GreaterOrEqual(DioramaLook.GradeSaturation, 1f, "the grade no longer desaturates (0.95 before)");
            Assert.Greater(Luma(DioramaLook.SkyTint), 1f, "the sky dome is brightened");
        }

        [Test]
        public void TheTrees_ArePinesFromTheProps3DSprites_FewerThanBefore_WithNoOrangeLeafCards()
        {
            CollectionAssert.DoesNotContain(DioramaLook.TreeMix, "TreeAutumn");
            int pines = 0; foreach (string n in DioramaLook.TreeMix) if (n.StartsWith("pine_")) { pines++; Assert.IsNotNull(Resources.Load<Sprite>(EmpireWorldPilot.PropsResource + n), n); }
            Assert.GreaterOrEqual(pines, 3, "at least three pine pictures");
            Assert.Less(DioramaLook.TreeMix.Length - pines, pines, "dead trees stay the exception");
            Assert.Less(DioramaLook.TreesHigh, 64, "the old High count"); Assert.Less(DioramaLook.TreesMid, 36, "the old Mid count");
            Assert.Less(DioramaLook.TreesMid, DioramaLook.TreesHigh);
            Assert.GreaterOrEqual(DioramaLook.PineMinHeight, 6f);
            Assert.Greater(Luma(DioramaLook.PineTint), 0.85f, "the pine picture keeps its own colour");
        }
        [Test]
        public void ThePaths_UseTheExistingPavingSprite_JoinTheThreeBuildings_AndLeaveNoGaps()
        {
            Sprite tile = Resources.Load<Sprite>(EmpireWorldPilot.PropsResource + "paving_straight");
            Assert.IsNotNull(tile);
            float length = DioramaLook.PavingWidth * tile.rect.height / tile.rect.width;
            Assert.GreaterOrEqual(length, DioramaLook.PavingStep, "a tile is at least as long as the step: no gaps along the path");
            Assert.Less(DioramaLook.PavingStep, length * 1.2f, "and not stacked deep");
            Assert.GreaterOrEqual(DioramaLook.PathLinks.Length, 2);
            foreach (int[] l in DioramaLook.PathLinks) { Assert.That(l[0], Is.InRange(0, 2)); Assert.That(l[1], Is.InRange(0, 2)); Assert.AreNotEqual(l[0], l[1]); }
            Assert.Less(DioramaLook.PavingLift, 0.15f, "paving lies on the ground"); Assert.LessOrEqual(DioramaLook.PavingMaxTiles, 120, "one static batch, a small draw cost");
        }

        [Test]
        public void TheGroundShader_HasWiderVariationAndFineDetail()
        {
            string src = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "Resources/Shaders/DioramaGround.shader"));
            StringAssert.Contains("lerp(0.70, 1.26, macro)", src, "the large-scale light and dark patches were 0.78 to 1.18");
            StringAssert.Contains("vnoise(xz * 1.9", src, "fine speckle detail");
        }
        [Test]
        public void TheBuildingPlate_CarriesTheNameAndTheLevel_OnThePlateArtProportions()
        {
            string text = HomeTagLook.Text(MyriadOfDragons.Empire.EmpireBuildingKind.Castle, 7);
            string[] lines = text.Split((char)10);
            Assert.AreEqual(2, lines.Length, "the name, then the level");
            Assert.AreEqual(lines[0], lines[0].ToUpperInvariant()); Assert.IsNotEmpty(lines[0]); Assert.AreEqual("Lv 7", lines[1]);
            StringAssert.EndsWith("Lv 1", HomeTagLook.Text(MyriadOfDragons.Empire.EmpireBuildingKind.Castle, 0), "never below level 1");
            Sprite plate = Resources.Load<Sprite>(HomeTagLook.PlateResource);
            Assert.IsNotNull(plate);
            Assert.AreEqual(plate.rect.width / plate.rect.height, HomeTagLook.PlateSize.x / HomeTagLook.PlateSize.y, 0.2f, "the plate art is not stretched");
            Assert.GreaterOrEqual(HomeTagLook.FontSize, 26);
            Assert.GreaterOrEqual(HomeTagLook.PlateSize.y, HomeTagLook.FontSize * 2f, "two lines fit the plate");
        }
        [Test]
        public void TheLife_UsesExistingSprites_CapsTheLightsByTier_AndFlickersWithinABand()
        {
            Assert.IsNotNull(Resources.Load<Sprite>(EmpireWorldPilot.PropsResource + "torch")); Assert.IsNotNull(Resources.Load<Sprite>(EmpireWorldPilot.PropsResource + "banner"));
            Assert.Greater(DioramaLook.TorchLights(DeviceTier.High), DioramaLook.TorchLights(DeviceTier.Mid));
            Assert.Greater(DioramaLook.TorchLights(DeviceTier.Mid), 0); Assert.AreEqual(0, DioramaLook.TorchLights(DeviceTier.Low));
            for (float t = 0f; t < 20f; t += 0.37f) { float f = DioramaLook.Flicker(t, 1.7f); Assert.That(f, Is.InRange(0.74f, 1.26f)); }
            Assert.AreNotEqual(DioramaLook.Flicker(3f, 0f), DioramaLook.Flicker(3f, 5.1f), "each torch has its own rhythm");
            Assert.Greater(DioramaLook.FireColour.r, DioramaLook.FireColour.b * 2f, "a warm fire light");
            Assert.Greater(DioramaLook.BannerHeight, DioramaLook.TorchHeight, "a banner stands taller than a torch");
            Assert.Greater(DioramaLook.TorchRange, 3f);
        }
    }
}
