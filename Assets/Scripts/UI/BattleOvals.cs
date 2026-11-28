using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-473: the painted slot ovals of the battle board, MEASURED from the board art itself (Resources/UI/Battle4DV1/pieces/Arena_Floor_Close.png, 1920x1080): the gold rim of every oval was detected in the picture and its outer bounding box taken
    /// (centre x, centre y, width, height, canvas px, top-left origin). Rows run top to bottom (Front, Middle, Back lane); on the blue side the columns run outermost first, on the red side nearest the centre first (the same order as
    /// <see cref="BattleArenaV3Layout"/>). Three rims merge with the central pillar in the picture and could not be isolated (blue middle column 2, red middle column 0, red front column 0): they are the mirror of their opposite oval or the row pitch (marked Estimated).
    /// The figures' FEET are pinned to <see cref="FeetPoint"/> (slightly below the oval centre) and their width capped to <see cref="FigureWidthFraction"/> of the oval width, so a figure stands ON its slot whatever the layout chain above it does.
    /// </summary>
    public static class BattleOvals
    {
        public readonly struct Oval
        {
            public readonly float X, Y, W, H; public readonly bool Estimated;
            public Oval(float x, float y, float w, float h, bool estimated = false) { X = x; Y = y; W = w; H = h; Estimated = estimated; }
            public Vector2 Centre => new Vector2(X, Y);
            /// <summary>True when the canvas point lies inside the ellipse (a point on the rim counts as outside).</summary>
            public bool Contains(Vector2 p) { float dx = (p.x - X) / (W * 0.5f), dy = (p.y - Y) / (H * 0.5f); return dx * dx + dy * dy < 1f; }
        }

        private static readonly Oval[,] LegacyBlue =
        {
            { new Oval(331.5f, 310f, 213f, 140f), new Oval(560f, 310f, 206f, 140f), new Oval(789.5f, 310f, 211f, 140f) },
            { new Oval(296.5f, 504f, 231f, 156f), new Oval(542.5f, 504f, 227f, 156f), new Oval(779f, 504f, 229f, 156f, true) },
            { new Oval(265f, 720.5f, 240f, 169f), new Oval(524f, 721f, 236f, 170f), new Oval(778f, 721f, 236f, 170f) },
        };

        private static readonly Oval[,] LegacyRed =
        {
            { new Oval(1130.5f, 309.5f, 211f, 141f), new Oval(1361.5f, 309.5f, 209f, 141f), new Oval(1592f, 309.5f, 214f, 141f) },
            { new Oval(1141f, 504f, 229f, 157f, true), new Oval(1379.5f, 504.5f, 229f, 159f), new Oval(1625.5f, 502.5f, 233f, 159f) },
            { new Oval(1142f, 721f, 238f, 170f, true), new Oval(1400f, 721f, 242f, 170f), new Oval(1660f, 723f, 242f, 174f) },
        };

        private static BattlePlateSlots.Table _builtFor; private static Oval[,] _blue, _red;

        /// <summary>CR-508c: the ovals of the active plate. The measured Battle4DV1 plate keeps its measured table above; any other plate (the reference one) has its ovals taken from the plate table: the slot centre and the ring size of the row.</summary>
        public static Oval[,] Blue { get { Sync(); return _blue; } }
        public static Oval[,] Red { get { Sync(); return _red; } }

        private static void Sync()
        {
            BattlePlateSlots.Table t = BattlePlateSlots.Current;
            if (ReferenceEquals(t, _builtFor)) return;
            if (t.IsLegacy) { _blue = LegacyBlue; _red = LegacyRed; }
            else { _blue = FromTable(t.Blue, t); _red = FromTable(t.Red, t); }
            _builtFor = t;
        }

        private static Oval[,] FromTable(Vector2[] centres, BattlePlateSlots.Table t)
        {
            var o = new Oval[3, 3];
            for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) o[r, c] = new Oval(centres[r * 3 + c].x, centres[r * 3 + c].y, t.Rings[r].x, t.Rings[r].y);
            return o;
        }

        /// <summary>The share of the oval height the feet sit below the oval centre ("slightly below the middle"): the measured plate's value; each plate names its own (<see cref="BattlePlateSlots.Table.FeetDrop"/>).</summary>
        public const float FeetDropFraction = 0.12f;
        /// <summary>A figure is at most this share of its oval wide.</summary>
        public const float FigureWidthFraction = 0.9f;
        /// <summary>A tile whose centre is farther than this from every oval of its side is not pinned (a double-slot unit stands between two ovals).</summary>
        public const float PinRadius = 100f;

        public static Oval Get(bool enemy, int row, int col) => (enemy ? Red : Blue)[Mathf.Clamp(row, 0, 2), Mathf.Clamp(col, 0, 2)];

        /// <summary>Where the feet of a figure stand: the oval centre, a little lower.</summary>
        public static Vector2 FeetPoint(Oval o) => new Vector2(o.X, o.Y + o.H * BattlePlateSlots.Current.FeetDrop);

        /// <summary>The widest a figure may be on this oval: 80 percent of the oval. (CR-508d: the spell rail left the left edge, so no ring has a rail beside it and the old narrowing rule is gone.)</summary>
        public static float MaxFigureWidth(Oval o, bool enemy = false)
        {
            float w = o.W * FigureWidthFraction;
            return Mathf.Max(60f, w);
        }

        /// <summary>Distance in canvas px between this oval's row and the neighbouring row of the same side (the row pitch; the nearer neighbour). A sprite standing on the ring is capped at <see cref="MaxHeightPitchFactor"/> x this, so it never covers the row above's HP bar.</summary>
        public const float MaxHeightPitchFactor = 1.6f;
        public static float RowPitch(bool enemy, Oval o)
        {
            Oval[,] side = enemy ? Red : Blue; int row = 0; float best = float.MaxValue;
            for (int r = 0; r < 3; r++) { float d = Mathf.Abs(side[r, 0].Y - o.Y); if (d < best) { best = d; row = r; } }
            float pitch = float.MaxValue;
            if (row > 0) pitch = Mathf.Min(pitch, Mathf.Abs(side[row, 0].Y - side[row - 1, 0].Y));
            if (row < 2) pitch = Mathf.Min(pitch, Mathf.Abs(side[row + 1, 0].Y - side[row, 0].Y));
            return pitch < 1f || pitch == float.MaxValue ? 150f : pitch;
        }

        /// <summary>The tallest a figure may be on this oval: two row pitches, never above the existing 246 px safety cap or the ring-width cap.</summary>
        public static float MaxFigureHeight(Oval o, bool enemy = false)
        {
            float rowPitch = RowPitch(enemy, o);
            int row = 0;
            Oval[,] side = enemy ? Red : Blue;
            float nearest = float.MaxValue;
            for (int r = 0; r < 3; r++) { float d = Mathf.Abs(side[r, 0].Y - o.Y); if (d < nearest) { nearest = d; row = r; } }
            float rowFactor = row == 0 ? MaxHeightPitchFactor : row == 1 ? 1.35f : 1.1f;
            return Mathf.Min(Mathf.Min(o.W * 1.4f, 246f), rowPitch * rowFactor);
        }

        /// <summary>The oval width at a row depth scale (0.767 back-row figures of the arena, 1 front), for sizing a figure before its slot is known.</summary>
        public static float WidthForDepth(float depth)
        {
            BattlePlateSlots.Table t = BattlePlateSlots.Current; if (t.IsLegacy) return Mathf.Lerp(211f, 238f, Mathf.InverseLerp(0.767f, 1f, Mathf.Clamp(depth, 0.767f, 1f)));
            float back = t.FigureScale[0];
            return Mathf.Lerp(t.Rings[0].x, t.Rings[2].x, Mathf.InverseLerp(back, 1f, Mathf.Clamp(depth, back, 1f)));
        }

        /// <summary>FR: the ring a unit stands on when <see cref="TryNearest"/> finds none, i.e. a double-slot unit whose tile stands midway between two rings: the row whose ring centre is nearest in y, then the column nearest in x (a tie within 3 px goes to the lower column = the FIRST slot the unit occupies). Feet formula everywhere: x = ring.X, y = ring.Y + ring.H * FeetDrop (FeetDrop 0 on the shipped plate = the ring centre).</summary>
        public static bool TryNearestRing(bool enemy, Vector2 canvasPoint, out Oval oval, float maxDistance = 150f)
        {
            oval = default; Oval[,] side = enemy ? Red : Blue;
            int row = -1; float bestDy = maxDistance;
            for (int r = 0; r < 3; r++) { float dy = Mathf.Abs(side[r, 0].Y - canvasPoint.y); if (dy < bestDy) { bestDy = dy; row = r; } }
            if (row < 0) return false;
            int col = -1; float bestDx = maxDistance;
            for (int c = 0; c < 3; c++) { float dx = Mathf.Abs(side[row, c].X - canvasPoint.x); if (dx < bestDx - 3f) { bestDx = dx; col = c; } }
            if (col < 0) return false;
            oval = side[row, col]; return true;
        }

        /// <summary>The oval of <paramref name="enemy"/>'s side nearest to a canvas point, within <see cref="PinRadius"/>.</summary>
        public static bool TryNearest(bool enemy, Vector2 canvasPoint, out Oval oval)
        {
            oval = default; float best = PinRadius * PinRadius; bool found = false;
            Oval[,] side = enemy ? Red : Blue;
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                {
                    float d = (side[r, c].Centre - canvasPoint).sqrMagnitude;
                    if (d < best) { best = d; oval = side[r, c]; found = true; }
                }
            return found;
        }
    }
}
