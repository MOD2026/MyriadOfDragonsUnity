using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>GUI-6: what is left of the Shop V1 chrome library: the pack-opening frame (Resources/UI/ShopV1/pack_open_reveal_landscape_v1) that PackOpenOverlayPresenter loads, and a small well helper. The catalog shell, the gem-pack
    /// tile, the stamina tier slices and the Beta113 shell are gone; the Shop is drawn on the Shop4DV1 plates.</summary>
    public static class ShopV1UiLibrary
    {
        public const string ResourceRoot = "UI/ShopV1/";
        public const string PackOpenFrameName = "pack_open_reveal_landscape_v1";

        public static Sprite Load(string fileNameWithoutExtension)
        {
            if (string.IsNullOrEmpty(fileNameWithoutExtension)) return null;
            return Resources.Load<Sprite>(ResourceRoot + fileNameWithoutExtension);
        }

        /// <summary>Top-left normalised (x,y,w,h) to Unity anchors on a parent RectTransform.</summary>
        public static void SetNormalizedWellFromTopLeft(RectTransform rect, Vector4 wellXywh)
        {
            if (rect == null) return;
            float x = wellXywh.x, y = wellXywh.y, w = wellXywh.z, h = wellXywh.w;
            rect.anchorMin = new Vector2(x, 1f - (y + h));
            rect.anchorMax = new Vector2(x + w, 1f - y);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
