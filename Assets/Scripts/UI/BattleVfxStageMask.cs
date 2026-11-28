using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// The alpha map of the Battle VFX stage's stencil mask. The stage is a clipped viewport; spell effect sprites are
    /// only ever drawn where this map is opaque. Every rect that must stay clear of effects (cards, HUD, hand, spell
    /// controls, tutorial callout, primary/result actions) is punched out as fully transparent, so the Mask's stencil
    /// excludes it. Pure and static: no scene state, so it is fully unit-testable.
    /// </summary>
    public static class BattleVfxStageMask
    {
        /// <summary>Design units per mask texel (2 = the mask is 550x300 for the 1100x600 stage).</summary>
        public const int TexelSize = 2;

        /// <summary>Texture size for a stage of the given design-unit size.</summary>
        public static Vector2Int TextureSize(float stageWidth, float stageHeight) =>
            new Vector2Int(Mathf.Max(1, Mathf.CeilToInt(stageWidth / TexelSize)), Mathf.Max(1, Mathf.CeilToInt(stageHeight / TexelSize)));

        /// <summary>
        /// Builds the mask's alpha in Unity texture order (row 0 = BOTTOM). `exclusions` are rects in design units,
        /// top-left origin, relative to the stage's top-left corner. Alpha is 255 where an effect may draw and 0
        /// inside any exclusion (a texel counts as excluded when its centre is inside the rect).
        /// </summary>
        public static byte[] BuildAlpha(int width, int height, IReadOnlyList<Rect> exclusions)
        {
            var alpha = new byte[width * height];
            for (int i = 0; i < alpha.Length; i++) alpha[i] = 255;
            if (exclusions == null) return alpha;

            for (int e = 0; e < exclusions.Count; e++)
            {
                Rect r = exclusions[e];
                if (r.width <= 0f || r.height <= 0f) continue;
                int x0 = Mathf.Max(0, Mathf.CeilToInt(r.xMin / TexelSize - 0.5f));
                int x1 = Mathf.Min(width - 1, Mathf.FloorToInt(r.xMax / TexelSize - 0.5f));
                int yTop0 = Mathf.Max(0, Mathf.CeilToInt(r.yMin / TexelSize - 0.5f));
                int yTop1 = Mathf.Min(height - 1, Mathf.FloorToInt(r.yMax / TexelSize - 0.5f));
                for (int yTop = yTop0; yTop <= yTop1; yTop++)
                {
                    int row = (height - 1 - yTop) * width; // top-left row -> bottom-first texture row
                    for (int x = x0; x <= x1; x++) alpha[row + x] = 0;
                }
            }
            return alpha;
        }

        /// <summary>Whether an effect may draw at `point` (design units, top-left origin, relative to the stage).</summary>
        public static bool Allows(byte[] alpha, int width, int height, Vector2 point)
        {
            int x = Mathf.FloorToInt(point.x / TexelSize);
            int yTop = Mathf.FloorToInt(point.y / TexelSize);
            if (x < 0 || yTop < 0 || x >= width || yTop >= height) return false; // outside the stage: clipped anyway
            return alpha[(height - 1 - yTop) * width + x] != 0;
        }
    }
}
