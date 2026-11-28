using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-179: the spell-target feedback on the Battle3DV1 pieces: <c>Highlight_Lane</c> across each row of the side an armed spell can land on, and <c>Reticle_Spell</c> on the lane a cast arrives at.
    /// Presentation only; Reduced Motion draws the same still pieces (nothing here animates).
    /// </summary>
    public sealed class BattleSpellTargetFx
    {
        private const string Pieces = "UI/Battle3DV1/pieces/";
        private readonly Image[] _lanes = new Image[3];

        public BattleSpellTargetFx(Transform parent)
        {
            Sprite hl = EmpireSpriteLoader.Load(Pieces + "Highlight_Lane");
            for (int r = 0; r < 3; r++)
            {
                var go = new GameObject("SpellTargetLane_" + r, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(parent, false);
                _lanes[r] = go.GetComponent<Image>(); _lanes[r].sprite = hl; _lanes[r].raycastTarget = false; _lanes[r].preserveAspect = false; _lanes[r].enabled = false;
            }
        }

        /// <summary>The highlight rect of a row: three slots wide, a flat band centred on the row.</summary>
        public static Rect LaneRect(int row, bool enemySide)
        {
            Rect a = BattleArenaV3Layout.PlayerSlot(row, 0), c = BattleArenaV3Layout.PlayerSlot(row, 2);
            Rect r = new Rect(a.xMin - 24f, a.center.y - 46f, c.xMax - a.xMin + 48f, 92f);
            return enemySide ? new Rect(1920f - r.xMax, r.y, r.width, r.height) : r;
        }

        public void ShowLanes(bool enemySide)
        {
            for (int r = 0; r < 3; r++) { BattleArenaV3View.SetCanvasRect(_lanes[r].rectTransform, LaneRect(r, enemySide)); _lanes[r].enabled = _lanes[r].sprite != null; _lanes[r].transform.SetAsLastSibling(); }
        }

        public void Hide() { for (int r = 0; r < 3; r++) if (_lanes[r] != null) _lanes[r].enabled = false; }

        /// <summary>A Reticle_Spell at a canvas-px centre (the caller destroys it, or passes a lifetime).</summary>
        public static GameObject Reticle(Transform parent, Vector2 centerCanvasPx, float size, float lifetimeSeconds)
        {
            Sprite s = EmpireSpriteLoader.Load(Pieces + "Reticle_Spell");
            if (s == null) return null;
            var go = new GameObject("SpellReticle", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            BattleArenaV3View.SetCanvasRect((RectTransform)go.transform, new Rect(centerCanvasPx.x - size * 0.5f, centerCanvasPx.y - size * 0.5f, size, size));
            Image im = go.GetComponent<Image>(); im.sprite = s; im.raycastTarget = false; im.preserveAspect = true;
            if (Application.isPlaying) Object.Destroy(go, lifetimeSeconds);
            return go;
        }
    }
}
