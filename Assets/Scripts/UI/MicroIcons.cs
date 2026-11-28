using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    public enum MicroIcon { AutoPlay, Block, Hint, Report, Reset, Settings, Skip, Translate }

    /// <summary>MS-53: KIT_MICRO_ICONS_V1 (imported unchanged under Resources/UI/MicroIcons). Use at 48-64 px; the 32 px piece only beside a label. A missing piece
    /// returns null so a caller draws nothing.</summary>
    public static class MicroIcons
    {
        public const string Root = "UI/MicroIcons/";

        public static Sprite Get(MicroIcon icon, float pixelSize) =>
            Resources.Load<Sprite>(Root + "MI_" + icon + "_" + (pixelSize <= 32f ? 32 : 64));

        /// <summary>Adds the icon as a non-raycast Image child (centered, aspect kept) of <paramref name="parent"/>, sized <paramref name="size"/>.</summary>
        public static Image AddTo(Transform parent, string name, MicroIcon icon, float size, Vector2 anchoredPosition, Vector2 anchor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = anchor;
            r.sizeDelta = new Vector2(size, size);
            r.anchoredPosition = anchoredPosition;
            Image img = go.GetComponent<Image>();
            img.sprite = Get(icon, size);
            img.preserveAspect = true;
            img.raycastTarget = false;
            if (img.sprite == null) img.color = new Color(1f, 1f, 1f, 0f);
            return img;
        }
    }
}
