using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// The one shared Social board (social_board_guild_shell_v2_rgba, 1920x1080 RGBA): header, left Chat/Mail/Friends rail, central list
    /// column, right detail column and composer well. Chat, Mail and Friends each draw it once and place runtime content on its wells.
    /// Geometry is the SOCIAL_BOARD_GUILD_RUNTIME_ASSET_NOTES.md v2 table (1920x1080 top-left pixels). The shell is decorative and
    /// non-raycast; all text, data and actions are runtime-owned.
    /// </summary>
    public static class SocialBoardShell
    {
        public const string ShellPath = "UI/ChatSocialV1/social_board_guild_shell_v2_rgba";

        // Wells (l, t, w, h). CC12-UIUX-METAGAME-HANDOFF-047: Header/rail/list/detail/composer
        // match the handoff's exact absolute rects; the rest (TitleWell, PlayerWell, tab/row
        // splits) are derived proportionally from them since the handoff gives the rail/list/
        // detail/composer as single block regions, not pre-split per-row/per-tab.
        public static readonly Vector4 Header = new Vector4(48f, 32f, 1824f, 88f);
        public static readonly Vector4 BackHit = new Vector4(16f, 16f, 120f, 56f); // relative to Header -> absolute (64,48,120,56)
        public static readonly Vector4 TitleWell = new Vector4(112f, 12f, 440f, 64f);
        public static readonly Vector4 PlayerWell = new Vector4(1056f, 12f, 720f, 64f); // ends flush with Header's right edge (1824)
        public static readonly Vector4 ChatTab = new Vector4(72f, 144f, 240f, 242f);
        public static readonly Vector4 MailTab = new Vector4(72f, 402f, 240f, 242f);
        public static readonly Vector4 FriendsTab = new Vector4(72f, 660f, 240f, 242f);
        public static readonly Vector4 ListHeader = new Vector4(344f, 144f, 760f, 44f);
        public static Vector4 ListRows = new Vector4(344f, 196f, 760f, 700f);   // six rows, pitch 116
        public static Vector4 DetailHeader = new Vector4(1128f, 144f, 720f, 110f);
        public static Vector4 DetailBody = new Vector4(1128f, 254f, 720f, 480f);
        public static Vector4 DetailStatus = new Vector4(1128f, 734f, 720f, 170f);
        public static Vector4 Composer = new Vector4(344f, 920f, 1104f, 80f);

        // Mutable per screen (SocialKit.ApplyLayout); every AddShell call resets them for the screen it builds.
        public static float RowPitch = 116f;
        public static float RowHeight = 104f;

        public static readonly Color Ivory = new Color(0.93f, 0.90f, 0.80f, 1f);
        public static readonly Color Muted = new Color(0.78f, 0.78f, 0.74f, 1f);

        public static Vector4 Row(int i) => new Vector4(ListRows.x, ListRows.y + RowPitch * i, ListRows.z, RowHeight);

        /// <summary>Anchors <paramref name="rect"/> to a canvas-pixel box; the parent must span the whole canvas.</summary>
        public static void Place(RectTransform rect, Vector4 w)
        {
            rect.anchorMin = new Vector2(w.x / 1920f, 1f - (w.y + w.w) / 1080f);
            rect.anchorMax = new Vector2((w.x + w.z) / 1920f, 1f - w.y / 1080f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>Same for a child whose parent occupies canvas box <paramref name="parent"/>.</summary>
        public static void PlaceIn(RectTransform rect, Vector4 w, Vector4 parent)
        {
            rect.anchorMin = new Vector2((w.x - parent.x) / parent.z, 1f - (w.y + w.w - parent.y) / parent.w);
            rect.anchorMax = new Vector2((w.x + w.z - parent.x) / parent.z, 1f - (w.y - parent.y) / parent.w);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static readonly Vector4 DefaultListRows = new Vector4(344f, 196f, 760f, 700f);
        private static readonly Vector4 DefaultDetailHeader = new Vector4(1128f, 144f, 720f, 110f);
        private static readonly Vector4 DefaultDetailBody = new Vector4(1128f, 254f, 720f, 480f);
        private static readonly Vector4 DefaultDetailStatus = new Vector4(1128f, 734f, 720f, 170f);
        private static readonly Vector4 DefaultComposer = new Vector4(344f, 920f, 1104f, 80f);

        /// <summary>MS-19: the approved Social kit replaces the baked board. Resets the wells, applies the screen's kit boxes, draws a dark base named
        /// "Background" (non-raycast) and the screen's kit layer above it.</summary>
        public static Image AddShell(Transform canvas, SocialScreen screen)
        {
            ListRows = DefaultListRows; DetailHeader = DefaultDetailHeader; DetailBody = DefaultDetailBody;
            DetailStatus = DefaultDetailStatus; Composer = DefaultComposer; RowPitch = 116f; RowHeight = 104f;
            SocialKit.ApplyLayout(screen);

            GameObject bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(canvas, false);
            UISharedFoundation.StretchFull(bg.GetComponent<RectTransform>());
            Image img = bg.GetComponent<Image>();
            Sprite partial = Resources.Load<Sprite>("UI/MailChat3DV1/pieces/Backdrop_Chat_1920x1080");      // CR-619: the MailChat3DV1 backdrop (was SocialKit Social_Backdrop_Partial)
            img.sprite = partial; img.preserveAspect = false;
            img.color = partial != null ? Color.white : new Color(0.04f, 0.05f, 0.07f, 1f);
            img.raycastTarget = false;
            SocialKit.BuildLayer(canvas, screen);
            return img;
        }

        /// <summary>The one shell layer, stretched over the canvas, non-raycast.</summary>
        public static Image AddShell(Transform canvas)
        {
            GameObject bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(canvas, false);
            UISharedFoundation.StretchFull(bg.GetComponent<RectTransform>());
            Image img = bg.GetComponent<Image>();
            Sprite s = Resources.Load<Sprite>(ShellPath);
            img.sprite = s;
            img.type = Image.Type.Simple;
            img.preserveAspect = false;
            img.color = s != null ? Color.white : new Color(0.08f, 0.09f, 0.12f, 1f);
            img.raycastTarget = false;
            if (s == null) Debug.LogWarning($"[Social] Failed to load shell sprite '{ShellPath}'.");
            return img;
        }

        public static Text MakeText(Transform parent, string name, string content, int size, TextAnchor anchor, Color color, bool bold)
        {
            Text t = UISharedFoundation.CreateText(parent, name, content, UITextRole.Body, anchor, color, true, new Vector2(200f, 40f));
            t.font = bold ? BodyFont.SemiBold() : BodyFont.Regular();
            t.fontSize = size;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Header host over the shell's header frame: an invisible Back hit target, the runtime title in the title well and the
        /// player identity in the player well. Returns the host (children: Btn_Back, Title, SelfIdentity).</summary>
        public static Transform BuildHeader(Transform canvas, string hostName, string title, string identity, Action onBack)
        {
            GameObject host = new GameObject(hostName, typeof(RectTransform));
            host.transform.SetParent(canvas, false);
            Place(host.GetComponent<RectTransform>(), Header);

            GameObject backBtn = new GameObject("Btn_Back", typeof(RectTransform), typeof(Image), typeof(Button));
            backBtn.transform.SetParent(host.transform, false);
            Image backImg = backBtn.GetComponent<Image>();
            backImg.color = new Color(1f, 1f, 1f, 0f);
            Button back = backBtn.GetComponent<Button>();
            back.targetGraphic = backImg;
            back.transition = Selectable.Transition.None;
            back.onClick.AddListener(() => onBack?.Invoke());
            PlaceIn(backBtn.GetComponent<RectTransform>(), BackHit, Header);
            // CC12-MS-3D-ICON-BINDING-CONTINUE-126: approved Icon_Back replaces the plain "<"
            // glyph when it loads, inside the same BackHit rect/raycast owner (Btn_Back itself);
            // falls back to the existing "<" text exactly as before if the asset is unavailable.
            Sprite backIcon = Resources.Load<Sprite>("UI/Icons3D/Icon_Back"); // approved, real-alpha export (UIUX_BETA_ICON_CLOSE_178)
            if (backIcon != null)
            {
                GameObject backIconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                backIconObj.transform.SetParent(backBtn.transform, false);
                Image backIconImg = backIconObj.GetComponent<Image>();
                backIconImg.sprite = backIcon;
                backIconImg.preserveAspect = true;
                backIconImg.raycastTarget = false;
                RectTransform backIconRect = backIconImg.rectTransform;
                backIconRect.anchorMin = new Vector2(0.5f, 0.5f);
                backIconRect.anchorMax = new Vector2(0.5f, 0.5f);
                backIconRect.pivot = new Vector2(0.5f, 0.5f);
                backIconRect.anchoredPosition = Vector2.zero;
                backIconRect.sizeDelta = new Vector2(40f, 40f);
            }
            else
            {
                Text backTxt = MakeText(backBtn.transform, "Text", "<", 34, TextAnchor.MiddleCenter, Ivory, true);
                UISharedFoundation.StretchFull(backTxt.rectTransform);
            }

            Text t = MakeText(host.transform, "Title", title, 32, TextAnchor.MiddleCenter, Ivory, true);
            PlaceIn(t.rectTransform, TitleWell, Header);

            Text who = MakeText(host.transform, "SelfIdentity", identity, 24, TextAnchor.MiddleCenter, Ivory, true);
            PlaceIn(who.rectTransform, new Vector4(PlayerWell.x + 130f, PlayerWell.y, PlayerWell.z - 200f, PlayerWell.w), Header);
            return host.transform;
        }
    }
}
