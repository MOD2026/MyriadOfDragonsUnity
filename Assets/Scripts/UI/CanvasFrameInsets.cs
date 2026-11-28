using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-911 (P911): the inset maths of the HUD root, as plain methods. A screen is authored inside the 1920 x 1080 frame; on any other aspect the canvas is larger than the frame (wider phones: extra width, 4:3 tablets: extra height).
    /// The content root is inset so that the authored frame stays centred and the same size on every aspect (never stretched, never pushed to one edge), and never closer to a screen edge than the device's safe area
    /// (notch, punch-hole, rounded corners, gesture bar), nor closer than <see cref="MinPhoneSide"/> canvas px to a side edge on a landscape phone. Insets are (left, top, right, bottom) in canvas units, the order of
    /// <see cref="CanvasFit.SafeInsets"/>.
    /// </summary>
    public static class CanvasFrameInsets
    {
        /// <summary>The smallest side inset on a landscape phone, in canvas px: round screen corners and the display's own bezel eat that much even when the OS reports no cut-out.</summary>
        public const float MinPhoneSide = 24f;

        /// <summary>The extra room around the 1920 x 1080 frame, halved per side: (left, top, right, bottom).</summary>
        public static Vector4 FrameInsets(float canvasW, float canvasH)
        {
            float ex = Mathf.Max(0f, canvasW - CanvasFit.RefW) * 0.5f, ey = Mathf.Max(0f, canvasH - CanvasFit.RefH) * 0.5f;
            return new Vector4(ex, ey, ex, ey);
        }

        /// <summary>Per side the largest of the frame inset, the safe inset and (left and right only, landscape phone) the phone minimum.</summary>
        public static Vector4 Combine(Vector4 frame, Vector4 safe, bool landscapePhone)
        {
            float side = landscapePhone ? MinPhoneSide : 0f;
            return new Vector4(Mathf.Max(frame.x, safe.x, side), Mathf.Max(frame.y, safe.y), Mathf.Max(frame.z, safe.z, side), Mathf.Max(frame.w, safe.w));
        }

        public static Vector4 For(float canvasW, float canvasH, Vector4 safe, bool mobile)
            => Combine(FrameInsets(canvasW, canvasH), safe, mobile && canvasW > canvasH);

        /// <summary>The shift of a rect edge anchored at <paramref name="anchor"/> (0..1) along one axis, from the inset at its start and its end: 0 pins to the start, 1 to the end, 0.5 centres.</summary>
        public static float AnchorShift(float anchor, float startInset, float endInset) => (1f - anchor) * startInset - anchor * endInset;

        /// <summary>CR-923: an anchor fraction (0..1 of the whole canvas along one axis) mapped into the inset frame: the same fraction of the frame, as a fraction of the canvas. 0 insets leave it unchanged.</summary>
        public static float MapAnchor(float a, float canvasSize, float startInset, float endInset)
            => canvasSize <= 0f ? a : (startInset + a * Mathf.Max(0f, canvasSize - startInset - endInset)) / canvasSize;

        /// <summary>The anchor point mapped on both axes; <paramref name="inset"/> is (left, top, right, bottom) and y is up (the bottom inset is the start of the y axis).</summary>
        public static Vector2 MapAnchor(Vector2 a, Vector2 canvasSize, Vector4 inset)
            => new Vector2(MapAnchor(a.x, canvasSize.x, inset.x, inset.z), MapAnchor(a.y, canvasSize.y, inset.w, inset.y));

        /// <summary>CR-963: where a point authored in the 1920 x 1080 frame (top-left origin, y down) stands in the local space of a stretched root (origin at its centre, y up) once the frame is inset: the same fraction of the inset frame. With no inset and a 1920 x 1080 canvas it is (x - 960, 540 - y), the old constant.</summary>
        public static Vector2 FrameToRoot(Vector2 authoredPx, Vector2 canvasSize, Vector4 inset)
        {
            float fw = Mathf.Max(0f, canvasSize.x - inset.x - inset.z), fh = Mathf.Max(0f, canvasSize.y - inset.y - inset.w);
            return new Vector2(inset.x + authoredPx.x / CanvasFit.RefW * fw - canvasSize.x * 0.5f, canvasSize.y * 0.5f - inset.y - authoredPx.y / CanvasFit.RefH * fh);
        }

        /// <summary>CR-963: how far the centre of the inset frame is from the centre of the canvas, in root-local units (left minus right over 2, bottom minus top over 2); 0 when the insets are symmetric.</summary>
        public static Vector2 CentreShift(Vector4 inset) => new Vector2((inset.x - inset.z) * 0.5f, (inset.w - inset.y) * 0.5f);

        /// <summary>The width over height of a screen as the log prints it ("2.22").</summary>
        public static string AspectLabel(float w, float h) => h > 0f ? (w / h).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "0.00";
    }
}
