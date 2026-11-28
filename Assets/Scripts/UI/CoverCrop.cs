using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-1171 (P1171): a portrait in a round or square box is cropped from its centre, never stretched. <see cref="Uv"/> is the part of the sprite (normalised to its texture) that covers a box of the given aspect.</summary>
    public static class CoverCrop
    {
        /// <summary>Plain: the centred crop of a <paramref name="spriteW"/> x <paramref name="spriteH"/> picture that fills a box of width over height <paramref name="boxAspect"/>, as fractions (x, y, w, h) of the picture.</summary>
        public static Rect Fraction(float spriteW, float spriteH, float boxAspect)
        {
            if (spriteW <= 0f || spriteH <= 0f || boxAspect <= 0f) return new Rect(0f, 0f, 1f, 1f);
            float picAspect = spriteW / spriteH;
            if (picAspect > boxAspect) { float w = boxAspect / picAspect; return new Rect((1f - w) * 0.5f, 0f, w, 1f); }
            float h = picAspect / boxAspect; return new Rect(0f, (1f - h) * 0.5f, 1f, h);
        }

        /// <summary>The uvRect of a RawImage showing <paramref name="sprite"/> cropped to <paramref name="boxAspect"/> from its centre.</summary>
        public static Rect Uv(Sprite sprite, float boxAspect)
        {
            if (sprite == null || sprite.texture == null) return new Rect(0f, 0f, 1f, 1f);
            Rect f = Fraction(sprite.rect.width, sprite.rect.height, boxAspect); Rect r = sprite.rect; Texture2D t = sprite.texture;
            return new Rect((r.x + f.x * r.width) / t.width, (r.y + f.y * r.height) / t.height, f.width * r.width / t.width, f.height * r.height / t.height);
        }
    }
}
