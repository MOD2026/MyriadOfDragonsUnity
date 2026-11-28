using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.WorldMap;
using Kind = MyriadOfDragons.WorldMap.WorldMapTerritory.Kind;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1077 (P1077): the territory border rules.</summary>
    public sealed class WorldMapTerritoryTests
    {
        private static List<WorldMapTerritory.Base> Bases(params (int, int, Kind)[] b) { var l = new List<WorldMapTerritory.Base>(); foreach (var t in b) l.Add(new WorldMapTerritory.Base { Gx = t.Item1, Gy = t.Item2, Kind = t.Item3 }); return l; }

        [Test]
        public void ABaseClaimsTheCellsWithinTheRadius_AndTheNearestBaseWins()
        {
            var bases = Bases((10, 10, Kind.Own), (14, 10, Kind.Enemy));
            Assert.AreEqual(Kind.Own, WorldMapTerritory.ClassAt(12, 10, bases), "two cells from the own base, two from the enemy: a tie goes to the stronger");
            Assert.AreEqual(Kind.Own, WorldMapTerritory.ClassAt(11, 10, bases));
            Assert.AreEqual(Kind.Enemy, WorldMapTerritory.ClassAt(13, 10, bases));
            Assert.AreEqual(Kind.None, WorldMapTerritory.ClassAt(10, 14, bases));
        }

        [Test]
        public void ABorderIsDrawnOnTheOutsideEdge_NeverInside_AndOnceBetweenTwoTerritories()
        {
            Assert.IsTrue(WorldMapTerritory.ShouldDraw(Kind.Own, Kind.None));
            Assert.IsFalse(WorldMapTerritory.ShouldDraw(Kind.Own, Kind.Own));
            Assert.IsFalse(WorldMapTerritory.ShouldDraw(Kind.None, Kind.Own));
            Assert.IsTrue(WorldMapTerritory.ShouldDraw(Kind.Own, Kind.Enemy));
            Assert.IsFalse(WorldMapTerritory.ShouldDraw(Kind.Enemy, Kind.Own), "the other side of the same edge draws nothing");
        }

        [Test]
        public void EveryKindHasItsOwnColourAndItsOwnLineStyle()
        {
            Kind[] ks = { Kind.Own, Kind.Ally, Kind.Enemy };
            var styles = new HashSet<WorldMapTerritory.LineStyle>(); var colours = new HashSet<Color>();
            foreach (Kind k in ks) { styles.Add(WorldMapTerritory.StyleOf(k)); colours.Add(WorldMapTerritory.ColourOf(k)); }
            Assert.AreEqual(3, styles.Count, "the line style is the second cue next to the colour"); Assert.AreEqual(3, colours.Count);
            Assert.AreEqual(Kind.Ally, WorldMapTerritory.OfOccupancy(CellOccupancy.Guild)); Assert.AreEqual(Kind.Enemy, WorldMapTerritory.OfOccupancy(CellOccupancy.Other)); Assert.AreEqual(Kind.None, WorldMapTerritory.OfOccupancy(CellOccupancy.Empty));
        }

        [Test]
        public void TheFourEdgesTileTheDiamond()
        {
            Vector2 top = WorldMapTerritory.Corner(0f, 0f, 0), right = WorldMapTerritory.Corner(0f, 0f, 1), bottom = WorldMapTerritory.Corner(0f, 0f, 2), left = WorldMapTerritory.Corner(0f, 0f, 3);
            Assert.AreEqual(new Vector2(0f, -40f), top); Assert.AreEqual(new Vector2(80f, 0f), right); Assert.AreEqual(new Vector2(0f, 40f), bottom); Assert.AreEqual(new Vector2(-80f, 0f), left);
            // the edge shared with (gx + 1, gy) runs from the right corner to the bottom corner, and the neighbour's centre is on its far side
            var p = WorldMapMath.ToPlane(1, 0); Assert.AreEqual(80f, p.x); Assert.AreEqual(40f, p.y);
            Assert.AreEqual(4, WorldMapTerritory.Edges.Length);
        }
    }
}
