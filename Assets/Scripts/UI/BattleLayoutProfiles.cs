using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    public enum BattleLayoutProfile { Full, Compact1280, Compact960 }

    /// <summary>
    /// The frozen Battle layouts. Full (1920x1080) keeps the region table in GameBootstrap; the two compact profiles
    /// (1280x720 and 960x540, from BATTLE_APPROVED_UI_REPLACEMENT_HANDOFF's single-board authority, 2026-09-22) are
    /// tables of screen-pixel rects in their own reference size, converted to canvas anchor fractions
    /// (px / reference size). The canvas scales uniformly, so a fixed design-size piece (a 108x152 card) lands on
    /// the handoff's screen footprint automatically. There is one Player 3x3 board (9 slots) at every profile; the
    /// Enemy is the portrait/health HUD plus a deck-stack visual and one presenter-owned targeting child - there is
    /// no Enemy board region. Pure and static so the geometry is fully unit-testable.
    /// </summary>
    public static class BattleLayoutProfiles
    {
        /// <summary>1280-wide or narrower 16:9 screens use Compact1280; 960-wide or narrower use Compact960. The compact
        /// tables are 16:9 layouts, so any other aspect keeps the Full profile (whose anchors scale with the window).</summary>
        public static BattleLayoutProfile ForScreen(int width, int height)
        {
            if (width <= 0 || height <= 0) return BattleLayoutProfile.Full;
            float aspect = (float)width / height;
            if (Mathf.Abs(aspect - 16f / 9f) > 0.03f) return BattleLayoutProfile.Full;
            if (width <= 960) return BattleLayoutProfile.Compact960;
            if (width <= 1280) return BattleLayoutProfile.Compact1280;
            return BattleLayoutProfile.Full;
        }

        public static Vector2 ReferenceSize(BattleLayoutProfile p) => p switch
        {
            BattleLayoutProfile.Compact1280 => new Vector2(1280f, 720f),
            BattleLayoutProfile.Compact960 => new Vector2(960f, 540f),
            _ => new Vector2(1920f, 1080f),
        };

        public static bool IsCompact(BattleLayoutProfile p) => p != BattleLayoutProfile.Full;

        // Rects are (x, y, w, h), top-left origin, in the profile's reference size.
        private static readonly string[] Lanes = { "Front", "Middle", "Back" };
        private static readonly Dictionary<string, Rect> C1280 = Build1280();
        private static readonly Dictionary<string, Rect> C960 = Build960();

        private static Dictionary<string, Rect> Build1280() => BuildProfile(
            hud: new Rect(32, 24, 1216, 72), player: new Rect(48, 32, 260, 56), phase: new Rect(510, 32, 260, 56), enemy: new Rect(948, 32, 260, 56),
            header: new Rect(120, 88, 1040, 28), tutorial: new Rect(600, 444, 600, 48),
            playerX: 360, regionW: 560, rowTops: new[] { 136f, 253f, 370f }, rowH: 101,
            enemyRailX: 32, playerRailX: 344, railW: 16, totalsW: 40, playerTotalsX: 880,  // rail: playerX(360) - railW(16); totals: embedded in the row's last 40 px
            leftRail: new Rect(32, 128, 280, 356), dock: new Rect(32, 500, 816, 180), strip: new Rect(256, 516, 528, 148),
            shared: new Rect(872, 500, 360, 180), vfx: new Rect(226, 100, 733, 400),
            enemyDeckStack: new Rect(984, 296, 208, 140), enemyTargetingChild: new Rect(1000, 316, 176, 100),
            vorthagaHealthBar: new Rect(972, 68, 212, 20),
            resultOverlay: new Rect(240, 120, 800, 480), resultActions: new Rect(360, 456, 560, 72));

        private static Dictionary<string, Rect> Build960() => BuildProfile(
            hud: new Rect(24, 16, 912, 56), player: new Rect(36, 20, 180, 48), phase: new Rect(390, 20, 180, 48), enemy: new Rect(744, 20, 168, 48),
            header: new Rect(72, 56, 816, 24), tutorial: new Rect(500, 328, 424, 40),
            playerX: 228, regionW: 420, rowTops: new[] { 96f, 180f, 264f }, rowH: 76,
            enemyRailX: 24, playerRailX: 216, railW: 12, totalsW: 40, playerTotalsX: 608,  // rail: playerX(228) - railW(12); totals: embedded in the row's last 40 px
            // Dock top trimmed 356->368 (2026-09-23): the doc's own (24,356,552,136) overlaps the doc's own
            // Tutorial callout (500,328,424,40) by a 76x12 sliver at this profile (the callout sits lower here
            // than at 1280/Full). The HandStrip (the actual interactive cards, 196,368,300,112) already clears
            // the callout with no gap needed, so only the dock's non-raycast backdrop needed trimming - the strip
            // still fits entirely inside the smaller dock (368-492 vs strip's 368-480).
            leftRail: new Rect(24, 88, 168, 260), dock: new Rect(24, 368, 552, 124), strip: new Rect(196, 368, 300, 112),
            shared: new Rect(600, 356, 336, 136), vfx: new Rect(170, 75, 550, 300),
            enemyDeckStack: new Rect(716, 228, 160, 104), enemyTargetingChild: new Rect(728, 244, 136, 72),
            vorthagaHealthBar: new Rect(756, 50, 144, 14),
            resultOverlay: new Rect(120, 80, 720, 380), resultActions: new Rect(232, 344, 496, 64));

        private static Dictionary<string, Rect> BuildProfile(Rect hud, Rect player, Rect phase, Rect enemy, Rect header, Rect tutorial,
            float playerX, float regionW, float[] rowTops, float rowH,
            float enemyRailX, float playerRailX, float railW, float totalsW, float playerTotalsX,
            Rect leftRail, Rect dock, Rect strip, Rect shared, Rect vfx,
            Rect enemyDeckStack, Rect enemyTargetingChild, Rect vorthagaHealthBar,
            Rect resultOverlay, Rect resultActions)
        {
            var d = new Dictionary<string, Rect>
            {
                ["TopHud"] = hud, ["PlayerHud"] = player, ["PhaseHud"] = phase, ["EnemyHud"] = enemy,
                // Tutorial callout has its own distinct rect (not the FormationHeader's) at every compact profile.
                ["FormationHeader"] = header, ["TutorialGuidanceCaption"] = tutorial,
                ["LeftActionRail"] = leftRail, ["HandAndPlacementPanel"] = dock, ["HandStrip"] = strip,
                ["SpellRail"] = shared, ["PrimaryActionPanel"] = shared, ["VfxStage"] = vfx,
                ["EnemyDeckStack"] = enemyDeckStack, ["EnemyTargetingChild"] = enemyTargetingChild,
                ["VorthagaHealthBar"] = vorthagaHealthBar,
                ["ResultOverlay/ResultPanel"] = resultOverlay, ["ResultActions"] = resultActions,
            };
            for (int i = 0; i < 3; i++)
            {
                string lane = Lanes[i];
                d[$"BoardRow_Player_{lane}"] = new Rect(playerX, rowTops[i], regionW, rowH);
                // Lane-label rails: cosmetic left-side plates, unrelated to the (removed) Enemy board - the "enemy"
                // rail name is historical only, kept so this table's key names still line up 1:1 with GameBootstrap.
                d[$"LaneLabel_{lane}"] = new Rect(enemyRailX, rowTops[i], railW, rowH);
                d[$"LaneLabelPlayer_{lane}"] = new Rect(playerRailX, rowTops[i], railW, rowH);
                d[$"LaneTotal_Player_{lane}"] = new Rect(playerTotalsX, rowTops[i], totalsW, rowH);
            }
            return d;
        }

        /// <summary>The compact rect for a named region in screen px of the profile's reference size, if it has one.</summary>
        public static bool TryGetRect(BattleLayoutProfile p, string region, out Rect rect)
        {
            rect = default;
            if (p == BattleLayoutProfile.Compact1280) return C1280.TryGetValue(region, out rect);
            if (p == BattleLayoutProfile.Compact960) return C960.TryGetValue(region, out rect);
            return false;
        }

        /// <summary>Anchor min/max (bottom-left origin fractions) of a top-left-origin px rect in `reference`.</summary>
        public static void ToAnchors(Rect px, Vector2 reference, out Vector2 min, out Vector2 max)
        {
            min = new Vector2(px.xMin / reference.x, 1f - px.yMax / reference.y);
            max = new Vector2(px.xMax / reference.x, 1f - px.yMin / reference.y);
        }

        /// <summary>The compact hand strip as fractions of the hand dock (dock and strip in the same reference).</summary>
        public static void StripInDock(BattleLayoutProfile p, out Vector2 min, out Vector2 max)
        {
            TryGetRect(p, "HandAndPlacementPanel", out Rect dock);
            TryGetRect(p, "HandStrip", out Rect strip);
            min = new Vector2((strip.xMin - dock.xMin) / dock.width, 1f - (strip.yMax - dock.yMin) / dock.height);
            max = new Vector2((strip.xMax - dock.xMin) / dock.width, 1f - (strip.yMin - dock.yMin) / dock.height);
        }

        /// <summary>The 9 Player card-slot centres (screen px of the profile's reference) as (lane index, column) ->
        /// centre. Slots are equal thirds of the Player board region; the lane centre y is the row centre. There is
        /// no Enemy board, so no Enemy slot centres exist.</summary>
        public static Vector2 SlotCentre(BattleLayoutProfile p, int laneIndex, int column)
        {
            if (p == BattleLayoutProfile.Full)
            {
                float[] tops = { 174f, 342f, 510f };
                return new Vector2(178f + 1246f * (2 * column + 1) / 6f, tops[laneIndex] + 76f);
            }
            TryGetRect(p, $"BoardRow_Player_{Lanes[laneIndex]}", out Rect row);
            return new Vector2(row.x + row.width * (2 * column + 1) / 6f, row.center.y);
        }
    }
}
