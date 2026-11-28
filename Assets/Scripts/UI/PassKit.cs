using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>MS-33 / MS-34: loader and small builders for the approved result / Daily Login / Battle Pass kit (KIT_RESULT_DAILY_PASS_V2, imported unchanged under
    /// Resources/UI/PassKit). A missing sprite draws nothing, never a black box.</summary>
    public static class PassKit
    {
        public const string Root = "UI/PassKit/";
        private static readonly System.Collections.Generic.Dictionary<string, Sprite> Cache = new System.Collections.Generic.Dictionary<string, Sprite>();

        public static Sprite Get(string name)
        {
            if (Cache.TryGetValue(name, out Sprite s) && s != null) return s;
            s = Resources.Load<Sprite>(Root + name);
            Cache[name] = s;
            return s;
        }

        public static bool Available => Get("DL_TitlePlaque") != null && Get("BP_TitlePlate") != null;

        /// <summary>A kit piece at a canvas box (left, top, width, height) under a parent that spans the whole canvas; non-raycast.</summary>
        public static Image Add(Transform parent, string name, string sprite, Vector4 box)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            DeckShellKit.Place((RectTransform)go.transform, box);
            Image img = go.GetComponent<Image>();
            Sprite sp = Get(sprite);
            img.sprite = sp;
            img.preserveAspect = false;
            img.color = sp != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Cinzel text (22 px floor); a box of width 0 leaves the rect to the caller.</summary>
        public static Text Label(Transform parent, string name, string content, Vector4 box, int size, TextAnchor anchor, bool bold, Color? color = null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            if (box.z > 0f) DeckShellKit.Place((RectTransform)go.transform, box);
            Text t = go.GetComponent<Text>();
            t.font = bold ? HomeArtBoundLayout.CinzelBold() : HomeArtBoundLayout.CinzelRegular();
            t.text = content;
            t.fontSize = Mathf.Max(22, size);
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.alignment = anchor;
            t.color = color ?? new Color(0.96f, 0.91f, 0.78f);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            UISharedFoundation.ApplyTextShadow(t);
            return t;
        }
    }
}
