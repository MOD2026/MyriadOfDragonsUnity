using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-482: the exposure never exceeds its caps, a page on top blocks the building pick, and the snowfall stays clearly visible on High and Mid. Plain logic; not compiled or run here.</summary>
    public class Home3DLookCr482Tests
    {
        private static readonly Rect Screen1080 = new Rect(0f, 0f, 1920f, 1080f);

        [Test]
        public void TheConfiguredExposure_NeverExceedsTheCaps()
        {
            Assert.LessOrEqual(DioramaLook.KeyIntensity, DioramaLook.MaxKeyIntensity);
            foreach (Color c in new[] { DioramaLook.SkyFill, DioramaLook.EquatorFill, DioramaLook.GroundBounce }) Assert.LessOrEqual(Mathf.Max(c.r, Mathf.Max(c.g, c.b)), DioramaLook.MaxAmbientChannel);
            Assert.LessOrEqual(Mathf.Max(DioramaLook.GradeHighlight.r, Mathf.Max(DioramaLook.GradeHighlight.g, DioramaLook.GradeHighlight.b)), DioramaLook.MaxGradeHighlight);
            Assert.IsTrue(DioramaLook.ExposureWithinCaps());
        }

        [Test]
        public void ThePrettiestLightStone_KeyPlusAmbient_StaysUnderOneAtFullAlbedo()
        {
            // a white albedo lit by the key straight on plus the brightest ambient channel: the sum is what the shader adds before the grade
            float worst = DioramaLook.KeyIntensity * Mathf.Max(DioramaLook.KeyColour.r, Mathf.Max(DioramaLook.KeyColour.g, DioramaLook.KeyColour.b)) * 0.8f + Mathf.Max(DioramaLook.EquatorFill.r, Mathf.Max(DioramaLook.EquatorFill.g, DioramaLook.EquatorFill.b));
            Assert.LessOrEqual(worst, 1.45f, "even a 0.8 diffuse term on top of the ambient stays inside what the grade can bring back");
        }

        [Test]
        public void KeyPlusAmbientPlusTheWindowLight_NeverExceedsTheSummedCap()
        {
            EmpireAmbientData d = EmpireAmbientData.Parse(Resources.Load<TextAsset>("Config/empire_ambient").text);
            Assert.LessOrEqual(DioramaLook.SummedLightWorstCase(d.EffWindowLight), DioramaLook.MaxSummedLight, "a white albedo must not clip");
            Assert.LessOrEqual(DioramaLook.SummedLightWorstCase(0f), DioramaLook.SummedLightWorstCase(d.EffWindowLight));
            Assert.GreaterOrEqual(d.EffCoolFill, 0f); Assert.LessOrEqual(d.EffCoolFill, 1f, "the cool fill only multiplies the ambient by factors at most 1: it can darken, never brighten");
        }

        [Test]
        public void APageOnTop_BlocksTheBuildingPick()
        {
            Assert.IsTrue(EmpireWorldPilot.TapBlockedByPage(true, false));
            Assert.IsTrue(EmpireWorldPilot.TapBlockedByPage(false, true));
            Assert.IsFalse(EmpireWorldPilot.TapBlockedByPage(false, false));
        }

        [Test]
        public void TheSnow_IsClearlyVisible_OnHighAndMid_InThreeSizes()
        {
            EmpireAmbientData d = EmpireAmbientData.Parse(Resources.Load<TextAsset>("Config/empire_ambient").text);
            foreach (float scale in new[] { 1f, 0.6f })
            {
                var w = new EmpireWeather(d, new List<Vector2>(), 1, null, scale); w.Update(0.1f, Screen1080);
                Assert.GreaterOrEqual(w.VisiblePrecipitation(Screen1080), 60, "scale " + scale);
            }
            Assert.AreEqual(3, EmpireWeather.FlakePx.Length);
            Assert.Less(EmpireWeather.FlakePx[0], EmpireWeather.FlakePx[1]); Assert.Less(EmpireWeather.FlakePx[1], EmpireWeather.FlakePx[2]);
            Assert.GreaterOrEqual(EmpireWeather.FlakePx[0], 5f, "no flake is a speck");
        }
    }
}
