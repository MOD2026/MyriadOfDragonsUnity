using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-63: pure fan maths for the UX80 hand tray (testable, no uGUI). For card <paramref name="index"/> of <paramref name="count"/>: a tilt of up to <see cref="MaxAngle"/> degrees at the
    /// outermost cards (positive = counter-clockwise, so the left cards lean left) and a vertical sag that grows with the square of the distance from the middle, reaching
    /// <see cref="MaxSag"/> px at the outermost cards. Measured from the painting: five cards, tilt about 4 / 8 degrees, edge cards about 24 px lower than the middle one.
    /// </summary>
    public static class HandFanMath
    {
        public const float MaxAngle = 8f;
        public const float MaxSag = 24f;
        public const float SelectedLift = 22f;

        /// <summary>-1 .. +1 across the hand (0 for a single card).</summary>
        public static float Spread(int index, int count) => count <= 1 ? 0f : (index - (count - 1) * 0.5f) / ((count - 1) * 0.5f);

        public static float AngleFor(int index, int count) => -Spread(index, count) * MaxAngle;

        /// <summary>Vertical offset in px (negative = down). The middle card sits highest.</summary>
        public static float OffsetFor(int index, int count)
        {
            float s = Spread(index, count);
            return -MaxSag * s * s;
        }
    }

    /// <summary>CR-63: keeps one hand card on its fan pose. The hand row's layout group owns the card's x and its resting y; this re-applies the fan's vertical offset and tilt
    /// every frame after layout, so a layout pass never flattens the arc. The selected card stands upright and lifted.</summary>
    public sealed class HandFanPose : MonoBehaviour
    {
        public float BaselineY;
        public float Offset;
        public float Angle;

        public void Capture(float offset, float angle)
        {
            RectTransform r = (RectTransform)transform;
            BaselineY = r.anchoredPosition.y;
            Offset = offset;
            Angle = angle;
            Apply();
        }

        private void LateUpdate() => Apply();

        private void Apply()
        {
            RectTransform r = (RectTransform)transform;
            r.localRotation = Quaternion.Euler(0f, 0f, Angle);
            Vector2 p = r.anchoredPosition;
            if (!Mathf.Approximately(p.y, BaselineY + Offset)) r.anchoredPosition = new Vector2(p.x, BaselineY + Offset);
        }
    }

    /// <summary>CR-63: a simple perspective for a floor-tile Image: the top edge is narrower than the bottom edge (rows recede toward the top of the painting). Moves the vertices of
    /// the image's quad only (no extra geometry). <see cref="TopScale"/> is the top width as a fraction of the bottom width.</summary>
    public sealed class PerspectiveTileSkew : BaseMeshEffect
    {
        [SerializeField] private float _topScale = 0.92f;

        public float TopScale
        {
            get => _topScale;
            set { _topScale = Mathf.Clamp(value, 0.5f, 1f); if (graphic != null) graphic.SetVerticesDirty(); }
        }

        /// <summary>The x of a vertex after the skew: pulled toward the horizontal centre in proportion to how high it is (yNorm 0 = bottom, 1 = top).</summary>
        public static float SkewX(float x, float centerX, float yNorm, float topScale) => centerX + (x - centerX) * Mathf.Lerp(1f, topScale, Mathf.Clamp01(yNorm));

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            Rect rect = graphic.rectTransform.rect;
            if (rect.height <= 0f) return;
            var v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                float yNorm = (v.position.y - rect.yMin) / rect.height;
                v.position.x = SkewX(v.position.x, rect.center.x, yNorm, _topScale);
                vh.SetUIVertex(v, i);
            }
        }
    }
}
