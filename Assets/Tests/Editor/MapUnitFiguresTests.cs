using System.Collections.Generic;
using MyriadOfDragons.WorldMap;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-695 (P695): which marches get a 3D figure, the animator speed, the flip, and the clip config (plain rules, no figures created).</summary>
    public class MapUnitFiguresTests
    {
        [Test]
        public void Select_TakesTheCommanderFirst_ThenOthers_UpToTheMax_AndOnlyMarchingOnScreenUnits()
        {
            var mine = new List<bool> { false, false, true, false, false };
            var marching = new List<bool> { true, true, true, false, true };
            var onScreen = new List<bool> { true, true, true, true, false };
            List<int> chosen = MapUnitFigureRules.Select(mine, marching, onScreen, 3);
            CollectionAssert.AreEqual(new[] { 2, 0, 1 }, chosen);
            CollectionAssert.AreEqual(new[] { 2 }, MapUnitFigureRules.Select(mine, marching, onScreen, 1));
            Assert.IsEmpty(MapUnitFigureRules.Select(mine, marching, onScreen, 0));
        }

        [Test]
        public void AnimSpeed_FollowsTheMarchSpeed_Clamped()
        {
            Assert.AreEqual(0.5f, MapUnitFigureRules.AnimSpeed(0f), 0.0001f);
            Assert.AreEqual(1.6f, MapUnitFigureRules.AnimSpeed(1000f), 0.0001f);
            Assert.Greater(MapUnitFigureRules.AnimSpeed(90f), MapUnitFigureRules.AnimSpeed(40f));
        }

        [Test]
        public void FlipX_MirrorsOnlyWhenHeadingLeft()
        {
            Assert.AreEqual(1f, MapUnitFigureRules.FlipX(true, true));
            Assert.AreEqual(-1f, MapUnitFigureRules.FlipX(false, true));
            Assert.AreEqual(1f, MapUnitFigureRules.FlipX(false, false));
        }

        [Test]
        public void Config_ParsesTheClipName_AndFallsBackToDefaults()
        {
            var d = MapUnitFigureConfig.Parse("{\"figure\":\"ogre\",\"marchClip\":\"clip_walk\",\"maxFigures\":2}");
            Assert.AreEqual("ogre", d.figure); Assert.AreEqual("clip_walk", d.marchClip); Assert.AreEqual(2, d.maxFigures);
            var bad = MapUnitFigureConfig.Parse("not json");
            Assert.AreEqual("hooded_rogue", bad.figure); Assert.AreEqual("clip_fighting_idle", bad.marchClip); Assert.AreEqual(3, bad.maxFigures);
        }
    }
}
