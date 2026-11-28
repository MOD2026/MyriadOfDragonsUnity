using System.IO;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-455 guards for the Home 3D look pass (relationships, not magnitudes). Written without a Unity run (cr-440 has no Library): NOT compiled or run here.</summary>
    public class HomeLookPassTests
    {
        [Test]
        public void TheHaze_HidesTheFarGroundEdge_AndFadesWithDistance()
        {
            Assert.Less(DioramaLook.FogKeep(EmpireWorldPilot.GroundHalf), 0.02f, "the far ground edge is fully in the haze: no hard horizon line");
            Assert.Greater(DioramaLook.FogKeep(10f), DioramaLook.FogKeep(100f));
            Assert.Greater(DioramaLook.FogKeep(100f), DioramaLook.FogKeep(400f));
            Assert.Greater(DioramaLook.FogKeep(10f), 0.95f, "the buildings themselves are not hazed");
        }

        [Test]
        public void TheShadows_AreSofterThanTheOldBlackOnes()
        {
            Assert.Less(DioramaLook.ShadowStrength, 0.95f, "the real-time shadow strength it replaced");
            Assert.Less(DioramaLook.BlobColour.a, 0.38f, "the blob shadow alpha it replaced");
            Assert.Greater(DioramaLook.BlobSpread, 1.15f, "wider, so the blob edge is softer");
            Assert.Greater(DioramaLook.BlobColour.b, DioramaLook.BlobColour.r, "cool, not pure black");
        }

        [Test]
        public void TheFoliageShader_UsesCoverageEdges_NotAHardClipAtTheCutoff()
        {
            string src = File.ReadAllText(Path.Combine(Application.dataPath, "Resources/Shaders/PilotSway.shader"));
            StringAssert.Contains("AlphaToMask On", src);
            StringAssert.DoesNotContain("alphatest:_Cutoff", src, "the hard clip at the cutoff made the jagged leaf edges");
            StringAssert.Contains("fwidth", src, "the alpha edge is sharpened to about one pixel");
            Assert.Less(DioramaLook.ClipLow(4), DioramaLook.ClipLow(0), "with MSAA the edge keeps its partial coverage; without it the clip stays at the edge centre");
        }

        [Test]
        public void TheLevelTags_UseExistingPlateArt_AndReadAtASizeAndContrast()
        {
            Assert.IsNotNull(Resources.Load<Sprite>(HomeTagLook.PlateResource), "ES_BuildingPlate");
            Assert.IsNotNull(Resources.Load<Sprite>(HomeTagLook.BadgeResource), "Badge_Level");
            Assert.GreaterOrEqual(HomeTagLook.FontSize, 26);
            Assert.GreaterOrEqual(HomeTagLook.PlateSize.y, HomeTagLook.FontSize * 1.6f, "the plate is taller than the number");
            Assert.Greater(HomeTagLook.PlateSize.x, HomeTagLook.BadgeSize * 2f);
            Color c = HomeTagLook.TextColour;
            Assert.Greater(0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b, 0.8f, "light text on the dark plate");
        }

        [Test]
        public void TheGroundTextures_StayInsideTheAndroidDioramaCap()
        {
            foreach (string name in new[] { "Ground_Grass", "Ground_DryEarth", "Ground_Rocky", "CloudShadow", "SkyDusk", "HorizonMountains" })
            {
                Texture2D t = Resources.Load<Texture2D>("Diorama/" + name);
                Assert.IsNotNull(t, name);
                Assert.LessOrEqual(Mathf.Max(t.width, t.height), 1024, name + ": the diorama texture cap");
            }
        }
    }
}
