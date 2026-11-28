using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>WH-62: shared placement helpers for the five Guild 3D kits (GuildMembers3DV1, GuildDonationsEmbassy3DV1, GuildRankings3DV1, GuildStore3DV1,
    /// GuildResearchExpedition3DV1). A piece is placed at a top-left px rect of its parent's 1920x1080 frame; every text sits in ONE measured field of its piece
    /// (UI/plate_text_fields_&lt;kit&gt;.json, top-left fractions), Cinzel, wrapped, best-fit down to 18 px, and is a child of the piece image so it can never leave it.</summary>
    public static class Guild3D
    {
        public const string Members = "GuildMembers3DV1", DonationsEmbassy = "GuildDonationsEmbassy3DV1", Rankings = "GuildRankings3DV1",
            Store = "GuildStore3DV1", ResearchExpedition = "GuildResearchExpedition3DV1";
        public const string Crests = "GuildCrests3DV1";
        public const string Settings = "Settings3DV1", Friends = "Friends3DV1", BattlePass = "BattlePass3DV1"; // WH-63

        public static readonly Color Gold = new Color(0.95f, 0.84f, 0.55f, 1f);
        public static readonly Color Ivory = new Color(0.93f, 0.90f, 0.80f, 1f);
        public static readonly Color Muted = new Color(0.72f, 0.70f, 0.64f, 1f);
        public static readonly Color Dark = new Color(0.16f, 0.10f, 0.04f, 1f);

        public static Sprite Get(string kit, string piece) => Resources.Load<Sprite>("UI/" + kit + "/pieces/" + piece);
        public static string FieldsPath(string kit) => "UI/plate_text_fields_" + kit.ToLowerInvariant();

        /// <summary>The six GuildCrests3DV1 shields, in manifest order.</summary>
        public static readonly string[] CrestNames = { "Seraphic_Dawn", "Crimson_Blades", "Northwatch", "Veiled_Accord", "Golden_Concord", "Ember_Wardens" };

        /// <summary>Crest index (0..5) of a guild name: an exact kit name (spaces or underscores) wins, otherwise a stable hash so one guild always wears one shield.</summary>
        public static int CrestIndex(string guildName)
        {
            string n = (guildName ?? string.Empty).Trim().Replace(' ', '_');
            for (int i = 0; i < CrestNames.Length; i++) if (string.Equals(CrestNames[i], n, System.StringComparison.OrdinalIgnoreCase)) return i;
            int h = 17;
            for (int i = 0; i < n.Length; i++) h = unchecked(h * 31 + char.ToUpperInvariant(n[i]));
            return (h & 0x7fffffff) % CrestNames.Length;
        }

        public static Sprite Crest(int index) => Resources.Load<Sprite>("UI/" + Crests + "/pieces/Crest_" + CrestNames[((index % CrestNames.Length) + CrestNames.Length) % CrestNames.Length]);

        /// <summary>A kit piece at the top-left px rect (x, y, w, h) of <paramref name="parent"/>; a h of 0 keeps the piece's own aspect ratio.</summary>
        public static Image Piece(Transform parent, string name, string kit, string piece, float x, float y, float w, float h = 0f, bool raycast = false)
        {
            Sprite sp = Get(kit, piece);
            if (h <= 0f) h = sp != null ? w * sp.rect.height / sp.rect.width : w;
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            Image img = go.GetComponent<Image>();
            img.sprite = sp;
            img.type = Image.Type.Simple;
            img.preserveAspect = false;
            img.raycastTarget = raycast;
            if (sp == null) { img.color = Color.clear; Debug.LogWarning("[Guild3D] Missing sprite " + kit + "/" + piece); }
            return img;
        }

        /// <summary>The original look of a shared Back button, kept so a Guild skin can be taken off again (the Frontier shell reuses one Back across guild and non-guild sections).</summary>
        private sealed class BackOriginal : MonoBehaviour { public Sprite Sprite; public Image.Type Type; public Color Color; public Vector2 Size; public bool Saved; public Vector2 LabelPos, LabelSize; public float IconAlpha = 1f; }

        public const float BackW = 160f, BackH = 96f;      // CR-603: the shared Back size (was 96 x 106) // >= 48 px hit target, inside the safe area (top-left at 48,32)

        /// <summary>WH-64: the Guild screens Back: the shared Back button (same position, name, click) wearing a 3D kit Close_Button piece instead of the 2D bronze plate and icon.</summary>
        public static void SkinBack(Button back, string kit, string piece)
        {
            if (back == null) return;
            Image img = back.GetComponent<Image>();
            Sprite sp = Get(kit, piece);
            if (img == null || sp == null) return;
            BackOriginal o = back.GetComponent<BackOriginal>();
            if (o == null) o = back.gameObject.AddComponent<BackOriginal>();
            RectTransform rt = (RectTransform)back.transform;
            Transform label = back.transform.Find("Text");
            RectTransform lr = label != null ? label as RectTransform : null;
            if (!o.Saved) { o.Sprite = img.sprite; o.Type = img.type; o.Color = img.color; o.Size = rt.sizeDelta; o.Saved = true; if (lr != null) { o.LabelPos = lr.anchoredPosition; o.LabelSize = lr.sizeDelta; } }
            if (lr != null) { lr.anchoredPosition = Vector2.zero; lr.sizeDelta = new Vector2(BackW - 20f, 30f); } // the (hidden) label stays inside the smaller piece
            img.sprite = sp; img.type = Image.Type.Simple; img.preserveAspect = false; img.color = Color.white;
            rt.sizeDelta = new Vector2(BackW, BackH);
            Transform icon = back.transform.Find("Icon");
            if (icon != null)
            {
                Image ii = icon.GetComponent<Image>();
                if (ii != null && o.IconAlpha > 0f) { o.IconAlpha = ii.color.a > 0f ? ii.color.a : 1f; ii.color = new Color(ii.color.r, ii.color.g, ii.color.b, 0f); } // the 2D back icon stays out of the way
                icon.gameObject.SetActive(false);
            }
        }

        /// <summary>Puts the shared Back look back (a non-guild section of a shell that is shared with guild sections).</summary>
        public static void UnskinBack(Button back)
        {
            if (back == null) return;
            BackOriginal o = back.GetComponent<BackOriginal>();
            if (o == null || !o.Saved) return;
            Image img = back.GetComponent<Image>();
            img.sprite = o.Sprite; img.type = o.Type; img.color = o.Color;
            ((RectTransform)back.transform).sizeDelta = o.Size;
            RectTransform lr = back.transform.Find("Text") as RectTransform;
            if (lr != null) { lr.anchoredPosition = o.LabelPos; lr.sizeDelta = o.LabelSize; }
            Transform icon = back.transform.Find("Icon");
            if (icon != null)
            {
                Image ii = icon.GetComponent<Image>();
                if (ii != null) ii.color = new Color(ii.color.r, ii.color.g, ii.color.b, o.IconAlpha);
                icon.gameObject.SetActive(true);
            }
            o.Saved = false;
        }

        /// <summary>WH-73: a Chrome3DV1 scrollbar (track + handle) bound to a ScrollRect: the handle follows the scroll position (its height is the visible share, aspect kept), dragging it scrolls, and the whole bar is hidden when
        /// the content fits. <paramref name="track"/> is the px rect of the track inside <paramref name="parent"/>.</summary>
        public static void AddScrollbar(Transform parent, ScrollRect sr, Rect track)
        {
            Image trackImg = Piece(parent, "ScrollTrack", "Chrome3DV1", "Scrollbar_Track", track.x, track.y, track.width, track.height);
            Image handle = Piece(trackImg.transform, "ScrollHandle", "Chrome3DV1", "Scrollbar_Handle", 0f, 0f, 20f, 20f, true);
            var bar = handle.gameObject.AddComponent<ScrollbarHandle>();
            bar.Init(sr, trackImg.rectTransform, handle.rectTransform, handle.sprite != null ? handle.sprite.rect.width / handle.sprite.rect.height : 0.23f);
            sr.onValueChanged.AddListener(_ => bar.Sync());
            bar.Sync();
        }

        /// <summary>A scrollbar of plain flat shapes (no sprite, so it belongs to no kit and a one-kit screen stays one kit): a dark track and a gold handle of a fixed width,
        /// bound to a ScrollRect exactly like <see cref="AddScrollbar"/>.</summary>
        public static void AddFlatScrollbar(Transform parent, ScrollRect sr, Rect track)
        {
            var tgo = new GameObject("ScrollTrack", typeof(RectTransform), typeof(Image));
            tgo.transform.SetParent(parent, false);
            PlaceTopLeft((RectTransform)tgo.transform, track.x, track.y, track.width, track.height);
            Image trackImg = tgo.GetComponent<Image>(); trackImg.color = new Color(0.03f, 0.05f, 0.10f, 0.85f); trackImg.raycastTarget = false;
            var hgo = new GameObject("ScrollHandle", typeof(RectTransform), typeof(Image));
            hgo.transform.SetParent(tgo.transform, false);
            Image handle = hgo.GetComponent<Image>(); handle.color = new Color(0.80f, 0.64f, 0.32f, 1f); handle.raycastTarget = true;
            var bar = hgo.AddComponent<ScrollbarHandle>();
            bar.Init(sr, trackImg.rectTransform, handle.rectTransform, 0.23f);
            bar.FixedWidth = Mathf.Max(6f, track.width - 8f);
            sr.onValueChanged.AddListener(_ => bar.Sync());
            bar.Sync();
        }

        /// <summary>The handle of <see cref="AddScrollbar"/>.</summary>
        public sealed class ScrollbarHandle : MonoBehaviour, IDragHandler
        {
            private ScrollRect _sr; private RectTransform _track, _handle; private float _aspect;
            /// <summary>When above 0 the handle keeps this width instead of following its piece aspect.</summary>
            public float FixedWidth;
            public void Init(ScrollRect sr, RectTransform track, RectTransform handle, float aspect) { _sr = sr; _track = track; _handle = handle; _aspect = aspect; }

            public void Sync()
            {
                if (_sr == null || _sr.content == null || _track == null) return;
                float view = ((RectTransform)_sr.transform).rect.height, content = _sr.content.rect.height;
                bool need = content > view + 1f;
                _track.gameObject.SetActive(need);
                if (!need) return;
                float th = _track.rect.height;
                float h = Mathf.Clamp(th * view / content, 70f, th);
                float w = FixedWidth > 0f ? FixedWidth : h * _aspect;
                float off = (1f - _sr.verticalNormalizedPosition) * (th - h);
                _handle.anchorMin = _handle.anchorMax = new Vector2(0.5f, 1f); _handle.pivot = new Vector2(0.5f, 1f);
                _handle.sizeDelta = new Vector2(w, h); _handle.anchoredPosition = new Vector2(0f, -off);
            }

            public void OnDrag(PointerEventData e)
            {
                if (_sr == null || _track == null) return;
                float th = _track.rect.height - _handle.rect.height;
                if (th <= 1f) return;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_track, e.position, e.pressEventCamera, out Vector2 local);
                float y01 = Mathf.Clamp01((_track.rect.yMax - local.y - _handle.rect.height * 0.5f) / th);
                _sr.verticalNormalizedPosition = 1f - y01;
            }
        }

        /// <summary>Top-left px placement of any rect inside its parent px frame.</summary>
        public static void PlaceTopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>A piece that is also a button (its label text is a field child, so the label stays inside the button image).</summary>
        public static Button PieceButton(Transform parent, string name, string kit, string piece, float x, float y, float w, float h, UnityAction onClick, bool enabled = true)
        {
            Image img = Piece(parent, name, kit, piece, x, y, w, h, true);
            var go = img.gameObject;
            img.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            Button b = go.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            b.interactable = enabled;
            if (onClick != null) b.onClick.AddListener(onClick);
            TouchTarget.Expand(img);      // CR-522: every kit button has an 88 px hit area (the piece keeps its size)
            return b;
        }

        /// <summary>One Text in the measured field <paramref name="field"/> of <paramref name="piece"/>, a child of <paramref name="plate"/>.</summary>
        public static Text Field(Image plate, string kit, string piece, string field, string text, int max, Color color, bool bold = false, TextAnchor anchor = TextAnchor.MiddleCenter, string name = null)
        {
            PlateField f = PlateTextField.Load(piece, field, FieldsPath(kit));
            return FieldIn(plate.transform, f, name ?? field, text, max, color, bold, anchor);
        }

        public static Text FieldIn(Transform parent, PlateField f, string name, string text, int max, Color color, bool bold, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(f.x0, 1f - f.y1); rt.anchorMax = new Vector2(f.x1, 1f - f.y0);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            Text t = go.GetComponent<Text>();
            t.font = bold ? HomeArtBoundLayout.CinzelBold() : HomeArtBoundLayout.CinzelRegular();
            t.text = text ?? string.Empty;
            t.alignment = anchor;
            t.color = color;
            t.fontSize = Mathf.Max(18, max);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = Mathf.Max(18, max);
            t.raycastTarget = false;
            UISharedFoundation.ApplyTextShadow(t);
            return t;
        }

        /// <summary>A free Text at a top-left px rect (for headings that have no measured field); parent must be an Image-backed or plain container.</summary>
        public static Text Label(Transform parent, string name, string text, float x, float y, float w, float h, int max, Color color, bool bold = true, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
            Text t = go.GetComponent<Text>();
            t.font = bold ? HomeArtBoundLayout.CinzelBold() : HomeArtBoundLayout.CinzelRegular();
            t.text = text ?? string.Empty; t.alignment = anchor; t.color = color; t.fontSize = Mathf.Max(18, max);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = Mathf.Max(18, max);
            t.raycastTarget = false;
            UISharedFoundation.ApplyTextShadow(t);
            return t;
        }

        /// <summary>The top-left px rect of a measured field of a piece placed at <paramref name="plate"/> (parent px).</summary>
        public static Rect FieldRect(Rect plate, string kit, string piece, string field)
        {
            PlateField f = PlateTextField.Load(piece, field, FieldsPath(kit));
            return new Rect(plate.x + f.x0 * plate.width, plate.y + f.y0 * plate.height, (f.x1 - f.x0) * plate.width, (f.y1 - f.y0) * plate.height);
        }

        /// <summary>Full-screen opaque dimmer + (optional) child root, a container for a Guild sub-screen.</summary>
        public static RectTransform Root(Transform parent, string name, Color dim)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(CanvasRenderer));
            go.transform.SetParent(parent, false);
            UISharedFoundation.StretchFull((RectTransform)go.transform);
            Image img = go.GetComponent<Image>();
            img.color = dim; img.raycastTarget = true;
            go.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            return (RectTransform)go.transform;
        }
    }
}
