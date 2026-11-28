using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-476: the building effects share the 150-slot cap with the weather. Plain logic; not compiled or run here.</summary>
    public class EmpireEffectsBudgetTests
    {
        [Test]
        public void WhenTheWantedEffectsFit_NothingIsCut()
        {
            EmpireEffectsBudget.Allocate(150, 110, 1, 4, 20, 5, out int smoke, out int ember);      // 1 x 20 + 4 x 5 = 40 = the room the weather leaves
            Assert.AreEqual(20, smoke); Assert.AreEqual(5, ember);
        }

        [Test]
        public void WhenTheyDoNotFit_WeatherPlusEffects_NeverExceedTheCap()
        {
            foreach (int weather in new[] { 0, 60, 110, 140, 150, 200 })
                foreach (int smokers in new[] { 0, 1, 3 })
                    foreach (int torches in new[] { 0, 4, 10 })
                    {
                        EmpireEffectsBudget.Allocate(150, weather, smokers, torches, 60, 20, out int smoke, out int ember);
                        Assert.LessOrEqual(Mathf.Min(weather, 150) + smokers * smoke + torches * ember, 150, "weather " + weather + " smokers " + smokers + " torches " + torches);
                        Assert.GreaterOrEqual(smoke, 0); Assert.GreaterOrEqual(ember, 0);
                    }
        }

        [Test]
        public void TheCoolFill_IsZeroByDay_RisesWithDusk_AndNeverBrightensTheLight()
        {
            Assert.AreEqual(0f, EmpireEffectsBudget.CoolFill(0f, 0.25f));
            Assert.Greater(EmpireEffectsBudget.CoolFill(1f, 0.25f), EmpireEffectsBudget.CoolFill(0.4f, 0.25f));
            Assert.AreEqual(0f, EmpireEffectsBudget.CoolFill(1f, 0f), "off");
            var amb = new Color(0.5f, 0.5f, 0.5f, 1f);
            Assert.AreEqual(amb, EmpireEffectsBudget.Cooled(amb, 0f, 0.25f));
            Color dusk = EmpireEffectsBudget.Cooled(amb, 1f, 1f);
            Assert.Greater(dusk.b, dusk.r, "cooler"); Assert.LessOrEqual(dusk.b, amb.b + 0.0001f); Assert.LessOrEqual(dusk.r, amb.r);
        }

        [Test]
        public void AFullWeatherLeavesNoRoomForEffects()
        {
            EmpireEffectsBudget.Allocate(150, 150, 2, 4, 24, 6, out int smoke, out int ember);
            Assert.AreEqual(0, smoke); Assert.AreEqual(0, ember);
        }

        [Test]
        public void TheShippedConfig_LeavesRoomForTheEffects_InTheHome3D()
        {
            EmpireAmbientData d = EmpireAmbientData.Parse(Resources.Load<TextAsset>("Config/empire_ambient").text);
            EmpireEffectsBudget.Allocate(EmpireWeather.Cap, d.RainMax + d.DustMax, 2, 6, d.EffSmokeParticles, d.EffEmberParticles, out int smoke, out int ember);
            Assert.Greater(smoke, 0); Assert.Greater(ember, 0);
            Assert.GreaterOrEqual(d.EffFlagSway, 0f); Assert.Greater(d.EffGlowPulse, 0f);
        }
    }
}
