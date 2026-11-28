using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.WorldMap
{
    /// <summary>
    /// DECORATIVE (CR-1089): the territory this class draws is NOT real. The realm data has no territory, only occupied cells (bases), so every base is given an invented radius of <see cref="Radius"/> cells. It must be REPLACED
    /// by the real territory as soon as the server sends it (the rules below then read the server's cells instead of the radius); until then the borders only suggest where a base's influence would be.
    /// CR-1077 (P1077): the plain rules of the territory borders. Every occupied cell (a base) claims the cells within <see cref="Radius"/> (Chebyshev); the nearest base wins a cell, own before allied before enemy on a tie.
    /// A border line is drawn on the edge of a claimed cell whose neighbour is not the same territory (and, between two territories, once: on the stronger one's side). Own = a solid gold line, allied = a dashed blue one,
    /// enemy = a dotted red one: the line style is the second cue next to the colour, and the legend pairs each with a base icon.
    /// </summary>
    public static class WorldMapTerritory
    {
        public enum Kind { None = 0, Own = 1, Ally = 2, Enemy = 3 }
        public enum LineStyle { Solid, Dashed, Dotted }

        public const int Radius = 2;

        public struct Base { public int Gx, Gy; public Kind Kind; }

        public static Kind OfOccupancy(CellOccupancy o)
        {
            switch (o) { case CellOccupancy.Own: return Kind.Own; case CellOccupancy.Ally: case CellOccupancy.Guild: return Kind.Ally; case CellOccupancy.Other: return Kind.Enemy; default: return Kind.None; }
        }

        /// <summary>The territory a cell belongs to: the nearest base within the radius; on a tie the stronger kind (Own, then Ally, then Enemy).</summary>
        public static Kind ClassAt(int gx, int gy, IList<Base> bases)
        {
            int best = int.MaxValue; Kind kind = Kind.None;
            for (int i = 0; i < bases.Count; i++)
            {
                Base b = bases[i];
                int d = Mathf.Max(Mathf.Abs(b.Gx - gx), Mathf.Abs(b.Gy - gy));
                if (d > Radius) continue;
                if (d < best || (d == best && b.Kind < kind)) { best = d; kind = b.Kind; }
            }
            return kind;
        }

        /// <summary>A border segment is drawn for cell class <paramref name="c"/> next to a neighbour of class <paramref name="n"/>: never for no territory, never inside one, and once between two (the stronger side).</summary>
        public static bool ShouldDraw(Kind c, Kind n) => c != Kind.None && c != n && (n == Kind.None || c < n);

        public static Color ColourOf(Kind k) => k == Kind.Own ? new Color(1f, 0.82f, 0.3f, 0.92f) : k == Kind.Ally ? new Color(0.45f, 0.7f, 1f, 0.92f) : new Color(0.95f, 0.3f, 0.28f, 0.92f);
        public static LineStyle StyleOf(Kind k) => k == Kind.Own ? LineStyle.Solid : k == Kind.Ally ? LineStyle.Dashed : LineStyle.Dotted;

        /// <summary>The four neighbours of a cell and the edge of its diamond each one shares: (dx, dy, from, to) as corner indexes 0 top, 1 right, 2 bottom, 3 left. (gx + 1: south-east, gy + 1: south-west, gx - 1: north-west, gy - 1: north-east.)</summary>
        public static readonly int[][] Edges = { new[] { 1, 0, 1, 2 }, new[] { 0, 1, 2, 3 }, new[] { -1, 0, 3, 0 }, new[] { 0, -1, 0, 1 } };

        /// <summary>A corner of the cell diamond on the map plane (centre cx, cy; half width 80, half height 40 at zoom 1).</summary>
        public static Vector2 Corner(float cx, float cy, int index)
        {
            float hw = WorldMapMath.TileW * 0.5f, hh = WorldMapMath.TileH * 0.5f;
            switch (index) { case 0: return new Vector2(cx, cy - hh); case 1: return new Vector2(cx + hw, cy); case 2: return new Vector2(cx, cy + hh); default: return new Vector2(cx - hw, cy); }
        }

        /// <summary>The [MAPBORDER] state text.</summary>
        public static string State(bool on, int edges, int own, int ally, int enemy) => (on ? "on" : "off") + " edges=" + edges + " own=" + own + " ally=" + ally + " enemy=" + enemy;
    }
}
