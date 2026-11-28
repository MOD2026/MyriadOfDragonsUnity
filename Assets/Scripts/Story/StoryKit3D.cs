using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.Story
{
    /// <summary>WH-76.2: the Story3DV1 pieces. Wide plates are used as 9-slice copies (the ornate corners keep their shape, the middle stretches), so a frame can be drawn at the mock's width without squashing the art.</summary>
    public static class StoryKit3D
    {
        public const string Kit = "Story3DV1";
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static Sprite Piece(string piece) => Resources.Load<Sprite>("UI/" + Kit + "/pieces/" + piece);

        /// <summary>A copy of <paramref name="piece"/> with a 9-slice border (pixels of the source) so it can be stretched on a Sliced Image; null when the piece is missing.</summary>
        public static Sprite Sliced(string piece, float left, float bottom, float right, float top)
        {
            string key = piece + "|" + left + "|" + bottom + "|" + right + "|" + top;
            if (Cache.TryGetValue(key, out Sprite hit) && hit != null) return hit;
            Sprite src = Piece(piece);
            if (src == null) return null;
            Sprite s = Sprite.Create(src.texture, src.rect, new Vector2(0.5f, 0.5f), src.pixelsPerUnit, 0, SpriteMeshType.FullRect, new Vector4(left, bottom, right, top));
            s.name = piece + "_sliced";
            Cache[key] = s;
            return s;
        }
    }
}
