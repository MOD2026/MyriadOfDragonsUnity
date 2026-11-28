using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-503 (P503): the 88 px touch gate (56 px stays the hard floor). <see cref="Expand"/> grows a control's HIT area to 88 px on a short side by negative raycast padding on its target graphic: the picture does not move or resize.
    /// <see cref="EffectiveSize"/> is what the tour audit reads (rect plus that padding). Only for controls with room around them; a dense row or grid must be resized in its layout instead.
    /// </summary>
    public static class TouchTarget
    {
        public const float Min = 88f;
        public const float MobileDpFloor = 48f;
        /// <summary>CC14 correction of the first version (which divided the SCREEN pixel height by 411 and so over-sized every phone whose short edge is not 1080 px): the touch floor of a phone in CANVAS pixels. The canvas is 1080 px high whatever the screen: one dp is 1080 / (screen height in dp) canvas px, where the screen height in dp is Screen.height / (Screen.dpi / 160). A 1080 x 2400 phone at 420 dpi (411 dp high) gives 48 dp = 126 canvas px; a QHD 1440 px phone at 560 dpi gives the same; the editor, Windows and tests (not mobile, or no height or dpi) keep 88.</summary>
        public static float MinForDevice => MinForScreen(Application.isMobilePlatform, Screen.height, Screen.dpi);

        /// <summary>Pure form of <see cref="MinForDevice"/> for the tests.</summary>
        public static float MinForScreen(bool mobile, float screenHeightPx, float dpi)
        {
            if (!mobile || screenHeightPx <= 0f) return Min;
            float density = dpi > 0f ? dpi / 160f : 2.625f;      // no dpi: the common 420 dpi phone
            float screenHeightDp = screenHeightPx / density;
            return screenHeightDp <= 0f ? Min : Mathf.Max(Min, MobileDpFloor * 1080f / screenHeightDp);
        }

        /// <summary>Plain: the padding (left, bottom, right, top) that lifts a w x h rect to <paramref name="min"/> on each short side; zero where it already is.</summary>
        public static Vector4 PaddingFor(float w, float h, float min = Min)
        {
            float px = Mathf.Max(0f, (min - w) * 0.5f), py = Mathf.Max(0f, (min - h) * 0.5f);
            return new Vector4(-px, -py, -px, -py);
        }

        public static void Expand(Graphic g)
        {
            if (g == null) return;
            UiHitArea keeper = g.GetComponent<UiHitArea>();      // the keeper re-computes the padding whenever the rect changes, so the order of "create" and "place" does not matter
            if (keeper == null) keeper = g.gameObject.AddComponent<UiHitArea>();
            if (keeper == null) return;      // CR-568: Unity-null check at use time (the component or object can be destroyed between the lookup and here)
            keeper.Min = MinForDevice; keeper.Apply();
        }

        /// <summary>For a Button with a UiHitArea (the 44 px keeper) the keeper itself is raised to 88, so it keeps holding when the rect changes; otherwise the padding is set directly.</summary>
        public static void Expand(Selectable s)
        {
            if (s == null) return;
            UiHitArea keeper = s.GetComponent<UiHitArea>();
            if (keeper != null) { keeper.Min = MinForDevice; keeper.Apply(); return; }      // CR-568: "!= null" is Unity's destroyed-object check, evaluated at the moment of use
            Graphic target = s.targetGraphic;
            if (target != null) Expand(target);
        }

        public static Vector2 EffectiveSize(Selectable s, Rect rect)
        {
            Graphic g = s != null ? s.targetGraphic : null;
            if (g == null) return rect.size;
            Vector4 p = g.raycastPadding; Vector2 sc = UiHitArea.LocalToCanvasScale(s.transform);      // CR-776: the padding is in local units, the rect in canvas px
            return new Vector2(rect.width - (p.x + p.z) * sc.x, rect.height - (p.y + p.w) * sc.y);
        }
    }
}
