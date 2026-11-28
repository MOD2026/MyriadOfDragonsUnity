using System;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-463: three art pieces that arrive later as separate PNGs (UX-297). Every lookup takes a loader so EditMode can prove the fallback; the real loader is Resources.Load, which returns null for a missing file (no exception).
    /// 1. the chapter-end boss stage node: Node_Boss_Locked / Node_Boss_Current / Node_Boss_Cleared in Resources/UI/Campaign3DV1/pieces, else the regular node art;
    /// 2. the battle hand-tray frame: Resources/UI/Battle3DV1/pieces/Frame_Hand_Tray, drawn behind the hand cards, else nothing;
    /// 3. the large avatar portrait rings: BA_AvatarRing_Player_Large / BA_AvatarRing_Enemy_Large (about 200 px) for the battle HUD, else the compact rings drawn today.
    /// </summary>
    public static class OptionalBattleArt
    {
        public const string CampaignPieces = "UI/Campaign3DV1/pieces/", BattlePieces = "UI/Battle3DV1/pieces/";
        public const string HandTrayFrameName = "Frame_Hand_Tray";
        public const float LargeRingSize = 200f;

        public static Sprite ResourcesLoader(string path) => Resources.Load<Sprite>(path);

        // ---- 1. boss node
        /// <summary>The chapter-end stage is the last big stage of a chapter that has more than one.</summary>
        public static bool IsBossGroup(int index, int count) => count > 1 && index == count - 1;

        /// <summary>"Node_Cleared" / "Node_Current" / "Node_Locked" (the regular kit pieces) to the boss piece name; anything else returns null.</summary>
        public static string BossPieceFor(string regularPiece)
        {
            switch (regularPiece) { case "Node_Cleared": return "Node_Boss_Cleared"; case "Node_Current": return "Node_Boss_Current"; case "Node_Locked": return "Node_Boss_Locked"; default: return null; }
        }

        /// <summary>The boss node sprite when <paramref name="boss"/> and the art exists, else <paramref name="regular"/>() (the existing node art). A missing piece, or a loader that throws, never propagates.</summary>
        public static Sprite BossNode(string regularPiece, bool boss, Func<string, Sprite> load, Func<Sprite> regular)
        {
            if (boss && load != null)
            {
                string piece = BossPieceFor(regularPiece);
                if (piece != null) { Sprite s = null; try { s = load(CampaignPieces + piece); } catch (Exception) { } if (s != null) return s; }
            }
            return regular != null ? regular() : null;
        }

        // ---- 2. hand tray frame
        public static Sprite HandTrayFrame(Func<string, Sprite> load)
        {
            if (load == null) return null;
            try { return load(BattlePieces + HandTrayFrameName); } catch (Exception) { return null; }
        }

        // ---- 3. large avatar rings
        public static string LargeRingName(bool enemy) => enemy ? "BA_AvatarRing_Enemy_Large" : "BA_AvatarRing_Player_Large";

        /// <summary>The large ring (looked up in the arena kit folder, then the Battle3DV1 pieces), or null: the caller keeps the compact ring.</summary>
        public static Sprite LargeRing(bool enemy, Func<string, Sprite> load)
        {
            if (load == null) return null;
            string n = LargeRingName(enemy);
            try { return load(BattleArenaV3Layout.ResourceRoot + n) ?? load(BattlePieces + n); } catch (Exception) { return null; }
        }

        /// <summary>The 200 px rect of a large ring, centred on the compact ring centre and kept inside the 1920x1080 canvas (a 200 px ring centred on the compact one would stick out of the top edge).</summary>
        public static Rect LargeRingRect(Rect compact)
        {
            float half = LargeRingSize * 0.5f, margin = 4f;
            float cx = Mathf.Clamp(compact.center.x, half + margin, 1920f - half - margin), cy = Mathf.Clamp(compact.center.y, half + margin, 1080f - half - margin);
            return new Rect(cx - half, cy - half, LargeRingSize, LargeRingSize);
        }

        /// <summary>The hand tray rect: the nine tray cells with a little padding, inside the canvas.</summary>
        public static Rect TrayFrameRect()
        {
            Rect first = BattleArenaV3Layout.TrayCell(0), last = BattleArenaV3Layout.TrayCell(BattleArenaV3Layout.TrayCount - 1);
            return Rect.MinMaxRect(Mathf.Max(0f, first.xMin - 16f), Mathf.Max(0f, first.yMin - 14f), Mathf.Min(1920f, last.xMax + 16f), Mathf.Min(1080f, first.yMax + 14f));
        }
    }
}
