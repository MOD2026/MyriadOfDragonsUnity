using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.WorldMap;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1042 (P1042): the plain rules of the march badge, the visible route, the time left and the legend.</summary>
    public sealed class WorldMapMarchVisualsTests
    {
        [Test]
        public void Crest_IsDeterministic_AndOneOfTheExistingPieces()
        {
            string a = WorldMapMarchVisuals.CrestFor("tok-7");
            Assert.AreEqual(a, WorldMapMarchVisuals.CrestFor("tok-7"));
            Assert.Contains(a, WorldMapMarchVisuals.CrestPieces);
            Assert.AreEqual("avatar", WorldMapMarchVisuals.SquadLabel(true, "tok-7"));
            Assert.AreEqual(a, WorldMapMarchVisuals.SquadLabel(false, "tok-7"));
        }

        [Test]
        public void Route_StaysVisibleBehindTheUnit_AndOwnAndAlliedDifferInColour()
        {
            Assert.GreaterOrEqual(WorldMapMarchVisuals.VisibleRouteAlpha(0f), 0.3f);
            Assert.AreEqual(0.6f, WorldMapMarchVisuals.VisibleRouteAlpha(0.6f));
            Assert.AreNotEqual(WorldMapMarchVisuals.RouteColor(true), WorldMapMarchVisuals.RouteColor(false));
        }

        [Test]
        public void Remaining_FormatsMinutesAndHours_AndNeverNegative()
        {
            Assert.AreEqual("0:00", WorldMapMarchVisuals.FormatRemaining(-5000));
            Assert.AreEqual("0:01", WorldMapMarchVisuals.FormatRemaining(1));
            Assert.AreEqual("2:05", WorldMapMarchVisuals.FormatRemaining(125000));
            Assert.AreEqual("1:01:01", WorldMapMarchVisuals.FormatRemaining(3661000));
        }

        [Test]
        public void FilterState_AndRouteLabel_ReadAsLogged()
        {
            Assert.AreEqual("explore:1,missions:0,cargo:1,base:1,path:0", WorldMapMarchVisuals.FilterState(WorldMapRealmView.LayerExplore | WorldMapRealmView.LayerCargo | WorldMapRealmView.LayerBase, false));
            Assert.AreEqual("10,20>30,40", WorldMapMarchVisuals.RouteLabel(10, 20, 30, 40));
        }

        [Test]
        public void Legend_HasSixEntries_EachWithItsOwnIconAndColour()
        {
            var legend = WorldMapMarchVisuals.Legend;
            Assert.AreEqual(6, legend.Length);
            var pieces = new System.Collections.Generic.HashSet<string>(); var colours = new System.Collections.Generic.HashSet<Color>();
            foreach (var e in legend) { Assert.IsFalse(string.IsNullOrEmpty(e.Piece)); pieces.Add(e.Piece); colours.Add(e.Colour); }
            Assert.AreEqual(6, pieces.Count, "no two entries share an icon: colour is never the only cue");
            Assert.AreEqual(6, colours.Count);
            foreach (var e in legend) Assert.IsNotNull(Resources.Load<Sprite>("UI/WorldMap3DV1/pieces/" + e.Piece), e.Piece + " exists");
        }
    }
}
