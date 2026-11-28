using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-483: where the placing-screen pieces stand on the 1920x1080 canvas, as plain rects so EditMode can prove they do not overlap: AUTO FORMATION beside UNDO and CONFIRM, the one-line ready bar above the board.</summary>
    public static class BattleHudPlacing
    {
        public const string AutoLabelKey = "battle.auto_toggle";
        /// <summary>Left of UNDO, level with the lower part of the button row.</summary>
        public static Rect AutoFormationRect => new Rect(BattleArenaV3Layout.UndoRect.xMax + 22f, BattleArenaV3Layout.UndoRect.y, 88f, 88f);      // CR-536: an icon next to Reset
        /// <summary>CR-1988 (P2261, AD-60): the formation guidance caption on the phone path: one line, x 48..1872, y 812..842, no backing panel, a shadowed text.</summary>
        public static readonly Rect PhoneCaptionRect = new Rect(48f, 812f, 1824f, 30f);
        /// <summary>AD-60: the visible art inside the 126 px hit areas of the phone layout (the hit area stays the full cell): Leave 112 x 100, Energy orb 104 x 106, Speed/Pause 112 x 100, Skip 112 x 58, spell icons 92 x 115, all centred in their cells.</summary>
        public static readonly Vector2 PhoneLeaveArt = new Vector2(112f, 100f), PhoneEnergyArt = new Vector2(104f, 106f), PhoneSpeedArt = new Vector2(112f, 100f), PhoneSkipArt = new Vector2(112f, 58f), PhoneSpellIconArt = new Vector2(92f, 115f);
        /// <summary>The reinforcement card at the open state: 100 x 126 centred in its 126 cell (AD-60).</summary>
        public const float PhoneReinforceCardWidth = 100f;
        /// <summary>The drawn size of the DONE button inside its 126 px cell: the 257 x 104 art keeps its aspect (4 px margin on each side).</summary>
        public static Vector2 DoneArtSize(Rect cell) { float drawnWidth = Mathf.Max(0f, cell.width - 8f); return new Vector2(drawnWidth, drawnWidth * 104f / 257f); }
        /// <summary>A rect of the given size centred in a cell.</summary>
        public static Rect CenteredIn(Rect cell, Vector2 size) => new Rect(cell.center.x - size.x * 0.5f, cell.center.y - size.y * 0.5f, size.x, size.y);
        /// <summary>One line in the band between the timeline bar and the top of the board.</summary>
        public static Rect ReadyBarRect => new Rect(560f, BattleArenaV3Layout.BlueGridPiece.y - 36f, 800f, 32f);
    }
}
