using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-475 guards (plain logic, no scene): the Home weather is snow by default, readable in a still frame, inside the 150 slot cap, with parallax by size, a rain variant and a Reduced Motion picture. Written without a Unity run: NOT compiled or run here.</summary>
    public class EmpireWeatherSnowTests
    {
        private static readonly Rect Screen1080 = new Rect(0f, 0f, 1920f, 1080f);
        private static EmpireAmbientData Shipped() => EmpireAmbientData.Parse(Resources.Load<TextAsset>("Config/empire_ambient").text);
        private static EmpireWeather Settle(EmpireWeather w) { w.Update(0.1f, Screen1080); return w; }

        [Test]
        public void TheShippedConfig_IsSnow_Strong_AndInsideTheSlotCap()
        {
            EmpireAmbientData d = Shipped();
            Assert.AreEqual("snow", d.PrecipKind);
            Assert.GreaterOrEqual(d.WeatherIntensity, 0.8f); Assert.GreaterOrEqual(d.SnowAlpha, 0.7f);
            Assert.LessOrEqual(d.RainMax + d.DustMax + d.EmberMax, EmpireWeather.Cap);
            Assert.Greater(d.RainMax, d.DustMax + d.EmberMax, "snow is the main layer, dust and embers the accents");
        }

        [Test]
        public void AStillFrame_ShowsAtLeastFortyFlakes_AtTheShippedIntensity_AndStaysThatWayForTenSeconds()
        {
            EmpireWeather w = Settle(new EmpireWeather(Shipped(), new List<Vector2>(), 1));
            Assert.AreEqual(WeatherKind.Snow, w.Precip);
            Assert.GreaterOrEqual(w.VisiblePrecipitation(Screen1080), 40, "a single still screenshot");
            for (int i = 0; i < 100; i++) w.Update(0.1f, Screen1080);
            Assert.GreaterOrEqual(w.VisiblePrecipitation(Screen1080), 40, "the flakes keep coming");
            for (int i = 0; i < EmpireWeather.Cap; i++) if (w.Slots[i].Alive) Assert.IsTrue(w.Slots[i].Pos.y < Screen1080.yMax + 40f && w.Slots[i].Pos.x > Screen1080.xMin - 100f && w.Slots[i].Pos.x < Screen1080.xMax + 100f, "slot " + i + " stays near the screen");
        }

        [Test]
        public void TheFlakesHaveThreeSizes_AndTheBiggerOnesFallFasterAndSwayWider()
        {
            EmpireWeather w = Settle(new EmpireWeather(Shipped(), new List<Vector2>(), 3));
            float[] size = new float[3], speed = new float[3]; int[] n = new int[3];
            for (int i = 0; i < w.RainSlots; i++) { WeatherParticle p = w.Slots[i]; if (!p.Alive) continue; size[p.Layer] += p.Size; speed[p.Layer] += p.Vel.y; n[p.Layer]++; }
            for (int l = 0; l < 3; l++) { Assert.Greater(n[l], 5, "layer " + l + " has flakes"); size[l] /= n[l]; speed[l] /= n[l]; }
            Assert.Less(size[0], size[1]); Assert.Less(size[1], size[2]);
            Assert.Less(speed[0], speed[1]); Assert.Less(speed[1], speed[2]);
            Assert.Greater(speed[0], 0f, "snow falls down the screen");
            Assert.Less(EmpireWeather.SwayPx[0], EmpireWeather.SwayPx[1]); Assert.Less(EmpireWeather.SwayPx[1], EmpireWeather.SwayPx[2]);
            var big = new WeatherParticle { Layer = 2, Age = 1f / (EmpireWeather.SwayHz * 4f) };      // a quarter period: the sine is at its peak
            Assert.AreEqual(EmpireWeather.SwayPx[2], EmpireWeather.SnowSway(big), 0.01f);
        }

        [Test]
        public void TheSlotCap_IsNeverExceeded_WhateverTheConfig()
        {
            var d = new EmpireAmbientData { RainMax = 400, DustMax = 400, EmberMax = 400, WeatherIntensity = 1f };
            var w = new EmpireWeather(d, new List<Vector2> { new Vector2(500f, 500f) }, 5);
            Assert.LessOrEqual(w.RainSlots + w.DustSlots + w.EmberSlots, EmpireWeather.Cap);
            for (int i = 0; i < 50; i++) w.Update(0.1f, Screen1080);
            Assert.LessOrEqual(w.ActiveCount(), EmpireWeather.Cap);
            Assert.LessOrEqual(w.Slots.Count(s => s.Alive), EmpireWeather.Cap);
            w.SetHeavyRain(true); w.Update(0.1f, Screen1080); Assert.LessOrEqual(w.ActiveCount(), EmpireWeather.Cap);
        }

        [Test]
        public void RainIsTheVariant_ByConfigOrByChapter_AndSnowTheDefault()
        {
            var d = Shipped(); d.RainChapters.Add(3);
            Assert.AreEqual("snow", d.PrecipFor(1)); Assert.AreEqual("rain", d.PrecipFor(3));
            Assert.AreEqual(WeatherKind.Rain, new EmpireWeather(d, new List<Vector2>(), 1, d.PrecipFor(3)).Precip);
            Assert.AreEqual(WeatherKind.Snow, new EmpireWeather(d, new List<Vector2>(), 1, d.PrecipFor(1)).Precip);
            Assert.AreEqual(WeatherKind.Rain, new EmpireWeather(d, new List<Vector2>(), 1, "rain").KindOf(0));
            Assert.AreEqual(3, EmpireAmbientData.ChapterOfProgress(new[] { "1-1", "3-12", "2-4" })); Assert.AreEqual(1, EmpireAmbientData.ChapterOfProgress(null));
        }

        [Test]
        public void ReducedMotion_ShowsAStillPictureWithFewerFlakes_AndNoDustOrEmbers()
        {
            EmpireWeather w = Settle(new EmpireWeather(Shipped(), new List<Vector2> { new Vector2(900f, 500f) }, 2));
            int active = Enumerable.Range(0, w.RainSlots).Count(i => w.IsActive(i)), shown = Enumerable.Range(0, EmpireWeather.Cap).Count(i => w.IsShownReduced(i));
            Assert.Greater(shown, 0); Assert.Less(shown, active, "fewer flakes");
            Assert.AreEqual(Mathf.RoundToInt(active * w.ReducedFraction), shown, 1);
            for (int i = w.RainSlots; i < EmpireWeather.Cap; i++) Assert.IsFalse(w.IsShownReduced(i), "no dust or embers in the still picture");
            Vector2 before = w.Slots[0].Pos; w.Update(0f, Screen1080); Assert.AreEqual(before, w.Slots[0].Pos, "a zero step moves nothing");
        }

        [Test]
        public void TheTierScale_ThinsTheSnow_ButTheHighTierKeepsAtLeast40FlakesInView()
        {
            EmpireWeather high = Settle(new EmpireWeather(Shipped(), new List<Vector2>(), 1, null, DeviceTiers.ParticleScale(DeviceTier.High)));
            EmpireWeather low = Settle(new EmpireWeather(Shipped(), new List<Vector2>(), 1, null, DeviceTiers.ParticleScale(DeviceTier.Low)));
            Assert.Greater(high.VisiblePrecipitation(Screen1080), low.VisiblePrecipitation(Screen1080));
            Assert.GreaterOrEqual(high.VisiblePrecipitation(Screen1080), 40);
        }

        [Test]
        public void TheNpcWindow_IsTenToFourteenOnHigh_AndNeverMoreOnMidAndLow()
        {
            EmpireAmbientData d = Shipped();
            d.NpcWindow(DeviceTier.High, out int hMin, out int hMax); d.NpcWindow(DeviceTier.Mid, out int mMin, out int mMax); d.NpcWindow(DeviceTier.Low, out int lMin, out int lMax);
            Assert.AreEqual(10, hMin); Assert.AreEqual(14, hMax);
            Assert.LessOrEqual(mMax, hMax); Assert.LessOrEqual(lMax, mMax); Assert.LessOrEqual(mMin, hMin); Assert.LessOrEqual(lMin, mMin);
            foreach (int[] mm in new[] { new[] { hMin, hMax }, new[] { mMin, mMax }, new[] { lMin, lMax } }) Assert.LessOrEqual(mm[0], mm[1]);
        }
    }
}
