using MyriadOfDragons.Battle;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-61 / CR-62: the geometry and captions of the approved UX80_BattleFormationV3 painting (1920x1080), plus the pure logic of the in-fight clash timeline (UX80_BattleInfightHUD, frame only).
    /// Rects are top-left pixel rects of the CARD FRAMES in the painting (the gem under each frame is excluded), measured in CR-62 from 2x zoomed crops with 20 px rulers
    /// (edges read to about +-2 px; the CR-61 estimates were off by up to 8 px in x and 13 px in height, listed in the CR-62 report). The live board derives its row rects,
    /// tile pitch and card size from them (<see cref="LaneRowLeft"/>, <see cref="LanePitch"/>, <see cref="LaneCardSize"/>), so the lanes widen toward the viewer exactly as painted.
    /// Captions come from the RULES (RepositionRules, BattleController.BackLaneEnergyPerCard), never from copies. Presentation only.
    /// </summary>
    public static class BattleFormationV3Layout
    {
        // Columns (painting): spell column LEFT, reinforcement column RIGHT, hand tray bottom centre, CANCEL bottom-left, CONFIRM bottom-right.
        public static readonly Rect SpellColumn = new Rect(36f, 40f, 236f, 800f);
        public static readonly Rect ReinforcementColumn = new Rect(1648f, 40f, 236f, 800f);
        public static readonly Rect HandTray = new Rect(560f, 800f, 800f, 280f);
        public static readonly Rect CancelButton = new Rect(60f, 884f, 450f, 120f);
        public static readonly Rect ConfirmButton = new Rect(1430f, 884f, 450f, 120f);

        /// <summary>CR-87a (BATTLE ARENA V3): the PLAYER's slot rects per lane (Front, Middle, Back), three per lane, left to right; portrait 132x176 (see <see cref="BattleArenaV3Layout"/>).</summary>
        public static Rect[][] LaneTiles { get { SyncTiles(); return _laneTiles; } }

        /// <summary>CR-87a: the ENEMY's slot rects (red), mirror side of the same flat arena, nearest the centre first.</summary>
        public static Rect[][] EnemyTiles { get { SyncTiles(); return _enemyTiles; } }

        private static BattlePlateSlots.Table _tilesFor; private static Rect[][] _laneTiles, _enemyTiles;
        /// <summary>CR-508c: the tiles are built from the active plate table and rebuilt when it changes (they were built once at type load).</summary>
        private static void SyncTiles()
        {
            BattlePlateSlots.Table t = BattlePlateSlots.Current;
            if (ReferenceEquals(t, _tilesFor)) return;
            _laneTiles = BuildTiles(false); _enemyTiles = BuildTiles(true); _tilesFor = t;
        }

        private static Rect[][] BuildTiles(bool enemy)
        {
            var rows = new Rect[3][];
            for (int r = 0; r < 3; r++)
            {
                rows[r] = new Rect[3];
                for (int c = 0; c < 3; c++) rows[r][c] = enemy ? BattleArenaV3Layout.EnemyLaneSlot(r, c) : BattleArenaV3Layout.PlayerLaneSlot(r, c);      // P2533: [lane][slot]: lanes are columns, slots are rows
            }
            return rows;
        }

        public static Rect EnemyTile(Lane lane, int column) => EnemyTiles[(int)lane][Mathf.Clamp(column, 0, 2)];

        /// <summary>Lane plate rects of UX97 (left = player, right = enemy), for reference/tests; the live plates are derived from the tile rows.</summary>
        public static readonly Rect[] PlayerLanePlates = { new Rect(315f, 300f, 150f, 100f), new Rect(292f, 462f, 150f, 112f), new Rect(240f, 648f, 155f, 118f) };
        public static readonly Rect[] EnemyLanePlates = { new Rect(1482f, 300f, 142f, 100f), new Rect(1512f, 462f, 142f, 112f), new Rect(1550f, 648f, 150f, 118f) };

        public static Rect Tile(Lane lane, int column) => LaneTiles[(int)lane][Mathf.Clamp(column, 0, 2)];

        /// <summary>Centre of a lane's tile on the 1920x1080 canvas.</summary>
        public static Vector2 TileCenter(Lane lane, int column) => Tile(lane, column).center;

        /// <summary>Distance between neighbouring tile centres of a lane (Front about 203, Middle 224, Back 242: the rows widen toward the viewer).</summary>
        public static float LanePitch(Lane lane) => Mathf.Abs(TileCenter(lane, 2).y - TileCenter(lane, 0).y) * 0.5f;      // P2533: a lane is a COLUMN (lanes = columns, slots = rows): the pitch is the vertical distance between neighbouring slot centres, always positive (it was the x difference between slot 2 and slot 0, which is 0 or negative on the column board)

        /// <summary>Left edge of the lane's column of three slot tiles.</summary>
        public static float LaneRowLeft(Lane lane) => Tile(lane, 1).xMin;      // P2533: the left edge of the lane column (all three slots of a lane share one x range)

        public static float LaneCenterY(Lane lane) => TileCenter(lane, 1).y;

        /// <summary>Tile inset: the card fills its floor tile with this margin on every side, in the empty and the occupied state alike (CR-68).</summary>
        public const float TileInset = 6f;

        /// <summary>Portrait (2:3) card footprint for a lane (CR-68): 150 / 155 / 160 px tall for Front / Middle / Back (the rows recede toward the top), so it fills the 165 px lane row.</summary>
        public static Vector2 LaneCardSize(Lane lane)
        {
            // CR-90: the card art fills the slot frame's interior (156x208 minus the ~11 / 14 px painted border): 136 x 182
            float depth = Tile(lane, 1).width / 126f;      // (126 = the card size the 129 px standee was drawn for)      // CR-301: the standee follows the perspective (back row about 85 %)
            return new Vector2(BattleArenaV3Layout.SlotHeight * 0.75f * depth, BattleArenaV3Layout.SlotHeight * depth);      // CR-177 E2: the card fills its board tile box
        }

        /// <summary>The floor tile under (and around) the card: the card plus <see cref="TileInset"/> on every side.</summary>
        public static Vector2 LanePadSize(Lane lane) => Tile(lane, 1).size; // CR-81: the floor tile is the painted outline rect (the standee stands on it)

        public static float LanePadWidth(Lane lane) => LanePadSize(lane).x;

        /// <summary>Lane name as the painting writes it.</summary>
        public static string LaneName(Lane lane) => lane == Lane.Front ? "Front" : lane == Lane.Middle ? "Middle" : "Back";

        /// <summary>Lane boost caption from the rules: Front "+1 ATK", Middle "+1 HP", Back "+1 Resource per clash".</summary>
        public static string LaneBonus(Lane lane)
        {
            switch (lane)
            {
                case Lane.Front: return $"+{RepositionRules.LaneAttackBonusFor(Lane.Front)} ATK";
                case Lane.Middle: return $"+{RepositionRules.LaneHealthBonusFor(Lane.Middle)} HP";
                default: return BattleRules.V2Rules ? BattleV2HudLogic.BackLaneCaption() : $"+{BattleV2HudLogic.NumberText(BattleRules.BackLaneResourcePerClash)} Resource per clash";      // P2428
            }
        }

        // ---------- in-fight clash timeline (UX80_BattleInfightHUD): one node per clash combat can run, the reinforcement windows at clash 4 and 8 marked ----------
        /// <summary>Combat can run to <see cref="BattleController.MaxCombatTicks"/> (12) clashes, so the timeline has a node for every one of them (the painting shows 8; 9-12 are plain nodes).</summary>
        public static int TimelineNodes => BattleController.MaxCombatTicks;

        public enum NodeState { Upcoming, Current, Done }

        /// <summary>State of timeline node <paramref name="node"/> (1-based) after <paramref name="tickCount"/> resolved clashes: Done up to the current one, Current = the clash
        /// now resolving / just resolved, Upcoming after it. Before combat (tickCount 0) everything is Upcoming.</summary>
        public static NodeState NodeStateFor(int node, int tickCount)
        {
            if (tickCount <= 0) return NodeState.Upcoming;
            int shown = Mathf.Min(tickCount, TimelineNodes);
            return node < shown ? NodeState.Done : node == shown ? NodeState.Current : NodeState.Upcoming;
        }

        /// <summary>True for the timeline nodes that are reinforcement windows (BattleController.ReinforcementTicks, i.e. clash 4 and 8).</summary>
        public static bool IsWindowNode(int node) => System.Array.IndexOf(BattleController.ReinforcementTicks, node) >= 0;

        /// <summary>The next window clash strictly after <paramref name="tickCount"/>, or -1 when none is left.</summary>
        public static int NextWindow(int tickCount)
        {
            foreach (int w in BattleController.ReinforcementTicks) if (w > tickCount) return w;
            return -1;
        }
    }
}
