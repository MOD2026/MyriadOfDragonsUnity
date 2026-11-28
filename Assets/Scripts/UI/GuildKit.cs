using MyriadOfDragons.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>Shared builders for the guild secondary screens (Store, Embassy Help, Donations, Guild Expedition, Frontier lists), made ONLY from the
/// approved Guild Offices kit (UI/GuildOfficesV1) and Guild Landing kit (UI/GuildLandingV1) pieces and Cinzel. The kit's frame rings have a transparent
/// centre, so every frame is a dark fill Image with the sliced ring as its first child (decoration, never raycast). All positions are top-left px
/// inside the parent unless a method says it centres horizontally.</summary>
public static class GuildKit
{
    public const string OfficesFolder = "UI/GuildOfficesV1/", LandingFolder = "UI/GuildLandingV1/";
    public const string PanelRing = "GM_DetailPanel_FrameRing", RowRing = "GM_OfficeStatus_Bar_FrameRing", TitleRing = "GO_Header_Strip_FrameRing";
    public const string ButtonPlate = "Guild_Tile_Rankings_PedestalPlate_Empty";

    public static readonly Color Gold = new Color(0.93f, 0.80f, 0.48f, 1f);
    public static readonly Color Ivory = new Color(0.93f, 0.90f, 0.82f, 1f);
    public static readonly Color PanelFill = new Color(0.04f, 0.06f, 0.11f, 0.97f);
    public static readonly Color RowFill = new Color(0.08f, 0.11f, 0.18f, 1f);
    public static readonly Color RowFillSelected = new Color(0.22f, 0.17f, 0.07f, 1f);
    public static readonly Color RingSelected = new Color(1f, 0.86f, 0.52f, 1f);
    public static readonly Color RingDim = new Color(0.78f, 0.74f, 0.66f, 1f);

    public static Font Bold => HomeArtBoundLayout.CinzelBold();
    public static Font Regular => HomeArtBoundLayout.CinzelRegular();

    // WH-40: the GUILD_V1 kit (29 keyed pieces, UI/GuildV1) and its measured text fields (UI/plate_text_fields_guild_v1.json, y already in the
    // bottom-left anchor space PlateTextField uses). Fixed-width plates are drawn at their natural size; only the five sliced pieces are stretched.
    public const string V1Folder = "UI/GuildV1/", V1Fields = "UI/plate_text_fields_guild_v1";
    public static Sprite V1(string piece) => Resources.Load<Sprite>(V1Folder + piece);

    /// <summary>A GUILD_V1 piece at a top-left px position, at its natural size (or the given size for a sliced piece), never raycast by default.</summary>
    public static Image V1Plate(Transform parent, string name, string piece, float x, float y, float w = 0f, float h = 0f, bool raycast = false)
    {
        Sprite sp = V1(piece);
        Image img = NewImage(parent, name, sp != null ? Color.white : Color.clear, raycast);
        img.sprite = sp;
        bool sliced = sp != null && sp.border.sqrMagnitude > 0f;
        img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        img.preserveAspect = false;
        float pw = w > 0f ? w : (sp != null ? sp.rect.width : 100f), ph = h > 0f ? h : (sp != null ? sp.rect.height : 100f);
        Place(img.rectTransform, x, y, pw, ph);
        return img;
    }

    /// <summary>The measured field of a kit piece as a px rect (top-left origin) inside the plate drawn at plateW x plateH.</summary>
    public static Rect V1FieldPx(string piece, string field, float plateW, float plateH)
    {
        PlateField f = PlateTextField.Load(piece, field, V1Fields);
        return new Rect(f.x0 * plateW, (1f - f.y1) * plateH, (f.x1 - f.x0) * plateW, (f.y1 - f.y0) * plateH);
    }

    private static void AnchorToField(RectTransform rt, string piece, string field)
    {
        PlateField f = PlateTextField.Load(piece, field, V1Fields);
        rt.anchorMin = new Vector2(f.x0, f.y0); rt.anchorMax = new Vector2(f.x1, f.y1);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    /// <summary>Text in a measured field of a kit plate: the anchors come from the kit JSON through PlateTextField (no hand-set rect), 22px or larger, never shrunk below the type floor.</summary>
    public static Text V1Text(Image plate, string piece, string field, string text, int size, Color color, bool bold = true, TextAnchor anchor = TextAnchor.MiddleCenter, bool wrap = false)
    {
        Text t = Label(plate.transform, "Text_" + field, text, 0f, 0f, 10f, 10f, size, anchor, color, bold);
        AnchorToField(t.rectTransform, piece, field);
        t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
        return t;
    }

    /// <summary>An icon filling a measured field of a kit plate (aspect preserved).</summary>
    public static Image V1FieldIcon(Image plate, string piece, string field, string name, Sprite sprite, Color? tint = null)
    {
        Image img = NewImage(plate.transform, name, tint ?? (sprite != null ? Color.white : Color.clear), false);
        img.sprite = sprite; img.preserveAspect = true;
        AnchorToField(img.rectTransform, piece, field);
        return img;
    }

    /// <summary>A sub-sprite of a kit piece cut from the piece's OWN pixels at one of its measured fields (e.g. an empty or a gold pip), so a baked state
    /// can be covered with real pixels from the same plate. Null when the piece is missing.</summary>
    public static Sprite V1Crop(string piece, string field)
    {
        Sprite src = V1(piece);
        if (src == null || src.texture == null) return null;
        PlateField f = PlateTextField.Load(piece, field, V1Fields);
        Texture2D tex = src.texture;
        var r = new Rect(Mathf.Floor(f.x0 * tex.width), Mathf.Floor(f.y0 * tex.height), Mathf.Max(1f, Mathf.Ceil((f.x1 - f.x0) * tex.width)), Mathf.Max(1f, Mathf.Ceil((f.y1 - f.y0) * tex.height)));
        return Sprite.Create(tex, r, new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>Covers one measured field of a kit plate with a crop of another field of the same plate (a pip drawn filled or empty).</summary>
    public static Image V1Cover(Image plate, string piece, string field, string cropField, string name)
    {
        Image img = V1FieldIcon(plate, piece, field, name, V1Crop(piece, cropField));
        img.preserveAspect = false;
        return img;
    }

    public static Sprite Offices(string piece) => Resources.Load<Sprite>(OfficesFolder + piece);
    public static Sprite Landing(string piece) => Resources.Load<Sprite>(LandingFolder + piece);

    public static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    /// <summary>Top-centre placement: x is an offset from the parent's horizontal centre, y the distance from its top.</summary>
    public static void PlaceTopCenter(RectTransform rt, float xOffset, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(xOffset, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    private static Image NewImage(Transform parent, string name, Color color, bool raycast)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    /// <summary>A sliced kit ring as the FIRST child of <paramref name="frame"/> (so it draws over the frame's fill and under everything else).</summary>
    public static Image AddRing(Image frame, string ring, Color tint)
    {
        Image r = NewImage(frame.transform, "Ring", tint, false);
        Sprite s = Offices(ring);
        r.sprite = s;
        r.type = s != null ? Image.Type.Sliced : Image.Type.Simple;
        if (s == null) r.color = Color.clear;
        var rt = r.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        r.transform.SetAsFirstSibling();
        return r;
    }

    /// <summary>A framed panel (dark fill + panel ring). Returns the fill Image; children are positioned top-left inside it.</summary>
    public static Image Panel(Transform parent, string name, float x, float y, float w, float h, bool raycast = false, bool centerX = false)
    {
        Image fill = NewImage(parent, name, PanelFill, raycast);
        if (centerX) PlaceTopCenter(fill.rectTransform, x, y, w, h); else Place(fill.rectTransform, x, y, w, h);
        AddRing(fill, PanelRing, Color.white);
        return fill;
    }

    /// <summary>A title plate (header-strip ring) with a centred Cinzel title.</summary>
    public static Text TitlePlate(Transform parent, string name, string title, float x, float y, float w, float h, int size = 34)
    {
        // WH-46: the GUILD_V1 parchment ribbon plate (sliced) with ink text in its measured field; the header-strip ring stays the fallback
        if (V1("GD_ParchmentPlate_Ribbon") != null && w >= 100f && h >= 52f)
        {
            Image ribbon = V1Plate(parent, name, "GD_ParchmentPlate_Ribbon", x, y, w, h);
            Text t = V1Text(ribbon, "GD_ParchmentPlate_Ribbon", "text_full", title, size, new Color(0.20f, 0.13f, 0.07f, 1f));
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }
        Image fill = NewImage(parent, name, new Color(0.07f, 0.09f, 0.15f, 1f), false);
        Place(fill.rectTransform, x, y, w, h);
        AddRing(fill, TitleRing, Color.white);
        return Label(fill.transform, "Title", title, 24f, 0f, w - 48f, h, size, TextAnchor.MiddleCenter, Gold, true);
    }

    /// <summary>A list-row plate (status-bar ring); selected rows get the gold fill and ring tint.</summary>
    public static Image Row(Transform parent, string name, float x, float y, float w, float h, bool selected, bool raycast = false)
    {
        Image fill = NewImage(parent, name, selected ? RowFillSelected : RowFill, raycast);
        Place(fill.rectTransform, x, y, w, h);
        AddRing(fill, RowRing, selected ? RingSelected : RingDim);
        return fill;
    }

    public static Text Label(Transform parent, string name, string text, float x, float y, float w, float h, int size, TextAnchor anchor, Color color, bool bold = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        Place((RectTransform)go.transform, x, y, w, h);
        Text t = go.GetComponent<Text>();
        t.font = bold ? Bold : BodyFont.Regular();
        t.text = text ?? string.Empty;
        t.fontSize = Mathf.Max(22, size);
        t.alignment = anchor;
        t.color = color;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow; // Cinzel's line height exceeds its size: Truncate would hide a tight single line
        t.raycastTarget = false;
        return t;
    }

    /// <summary>A kit icon (Landing or Offices piece) at a px rect, aspect preserved, never raycast.</summary>
    public static Image Icon(Transform parent, string name, Sprite sprite, float x, float y, float w, float h)
    {
        Image img = NewImage(parent, name, sprite != null ? Color.white : Color.clear, false);
        img.sprite = sprite;
        img.preserveAspect = true;
        Place(img.rectTransform, x, y, w, h);
        return img;
    }

    /// <summary>A kit button: the Landing pedestal plate drawn as a plain scaled image (so its face sits under the centred label) with a Cinzel label.
    /// The Button's own Image takes the taps; the label does not.</summary>
    public static Button PlateButton(Transform parent, string name, string label, float x, float y, float w, float h, UnityAction onClick, int size = 24, bool primary = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(CanvasRenderer), typeof(Button));
        go.transform.SetParent(parent, false);
        Place((RectTransform)go.transform, x, y, w, h);
        Image img = go.GetComponent<Image>();
        // WH-40: the GUILD_V1 button pieces (sliced; Laurel versions for wide buttons, Small for tabs and chips); the Landing plate stays the fallback
        string v1 = (primary ? "GD_Button_Green_" : "GD_Button_Blue_") + (w >= 200f ? (primary ? "GoldLaurel" : "SilverLaurel") : "Small");
        Sprite v1Sprite = V1(v1);
        Sprite plate = v1Sprite ?? Landing(ButtonPlate);
        img.sprite = plate;
        img.type = plate != null && plate.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
        img.preserveAspect = false;
        img.color = plate != null ? Color.white : new Color(0.14f, 0.20f, 0.34f, 1f);
        img.raycastTarget = true;
        go.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
        Button b = go.GetComponent<Button>();
        b.targetGraphic = img;
        b.transition = Selectable.Transition.ColorTint;
        var colors = b.colors;
        colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 1f);
        b.colors = colors;
        if (onClick != null) b.onClick.AddListener(onClick);
        Text t = Label(go.transform, "Text", label, 0f, 0f, w, h, size, TextAnchor.MiddleCenter, Ivory, true);
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        if (v1Sprite != null) AnchorToField(t.rectTransform, v1, "text"); // the label sits in the piece's measured text field
        return b;
    }

    /// <summary>A state pip: a kit status icon (Active / ExpiringSoon / Archived ...) in a px box.</summary>
    public static Image StatusIcon(Transform parent, string name, string piece, float x, float y, float size) =>
        Icon(parent, name, Offices(piece), x, y, size, size);

    /// <summary>A single-line search box: a row plate with an InputField (Cinzel, 22px+) and a placeholder. The callback fires on every edit.</summary>
    public static InputField Input(Transform parent, string name, string placeholder, float x, float y, float w, float h, System.Action<string> onChanged)
    {
        Image bg = Row(parent, name, x, y, w, h, false, true);
        var field = bg.gameObject.AddComponent<InputField>();
        Text text = Label(bg.transform, "Text", string.Empty, 18f, 0f, w - 36f, h, 24, TextAnchor.MiddleLeft, Ivory);
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.raycastTarget = false;
        Text ph = Label(bg.transform, "Placeholder", placeholder, 18f, 0f, w - 36f, h, 24, TextAnchor.MiddleLeft, new Color(0.6f, 0.58f, 0.52f, 1f));
        ph.fontStyle = FontStyle.Italic;
        field.textComponent = text;
        field.placeholder = ph;
        field.lineType = InputField.LineType.SingleLine;
        field.targetGraphic = bg;
        if (onChanged != null) field.onValueChanged.AddListener(v => onChanged(v));
        return field;
    }

    /// <summary>The painted button / tab / title plate: FO_TitleStrip_Empty of the approved KIT_FIELD_OPERATIONS_V1 (a 383x84 sprite, drawn as a plain scaled
    /// image so its ornate ends keep their shape). Null when the piece is not imported.</summary>
    public static Sprite PlateSprite => Resources.Load<Sprite>("UI/FieldOperations/FO_TitleStrip_Empty");

    /// <summary>Turns <paramref name="img"/> into a painted plate (no flat fill): gold tint when primary or selected, grey when disabled. False when the
    /// plate piece is missing, so the caller keeps its flat fallback.</summary>
    public static bool StylePlate(Image img, bool primary, bool enabled)
    {
        // WH-40: the GUILD_V1 green (primary) / blue button pieces, sliced; the Field Operations strip stays the fallback
        float bw = img != null ? img.rectTransform.rect.width : 0f;
        Sprite plate = V1((primary ? "GD_Button_Green_" : "GD_Button_Blue_") + (bw >= 200f ? (primary ? "GoldLaurel" : "SilverLaurel") : "Small"));
        bool v1 = plate != null;
        if (!v1) plate = PlateSprite;
        if (img == null || plate == null) return false;
        img.sprite = plate;
        img.type = v1 ? Image.Type.Sliced : Image.Type.Simple;
        img.preserveAspect = false;
        img.color = !enabled ? new Color(0.42f, 0.42f, 0.44f, 1f) : v1 || !primary ? Color.white : new Color(1f, 0.86f, 0.55f, 1f);
        return true;
    }

    /// <summary>One icon per currency, from the approved KIT_CURRENCY_ICONS_V1 (Gold, Gems, Materials, Stamina); size picks the 32 / 64 / 128 piece.</summary>
    public static Sprite CurrencySprite(string currency, float size, bool mono = false) =>
        Resources.Load<Sprite>("UI/CurrencyIcons/CI_" + currency + "_" + (size <= 40f ? "32" : size <= 80f ? "64" : "128") + (mono ? "_Mono" : ""));

    public static Image Currency(Transform parent, string name, string currency, float x, float y, float size) =>
        Icon(parent, name, CurrencySprite(currency, size), x, y, size, size);

    /// <summary>Moves a screen's DEMO DATA tag (attached by DemoDataTag.AttachIfDemo) to the top-right corner of the safe area, so it never sits
    /// over a centred or left title. No-op when the tag does not exist (clean builds).</summary>
    public static void MoveDemoTagTopRight(Transform canvas)
    {
        Transform tag = canvas != null ? canvas.Find("DemoDataTag") : null;
        if (tag == null) return;
        var tr = (RectTransform)tag;
        tr.anchorMin = tr.anchorMax = new Vector2(1f, 1f);
        tr.pivot = new Vector2(1f, 1f);
        tr.sizeDelta = new Vector2(264f, 36f);      // CR-658: 36 high (was 28): the label rect is 32, the text 29      // CR-494: wide enough for "CLOSED TEST DATA" at 22 px on one line (Vein Relay [TEXTFIT] flagged it clipped)
        tr.anchoredPosition = new Vector2(-56f, -3f); // the top margin above the safe area (y 32): clear of every title, strip and panel
    }
}

/// <summary>WH-22: attached to a Field Operations screen canvas. Puts Cinzel at 22px+ on its text (CinzelScreenSkin) and turns every flat, sprite-less,
/// translucent panel of card/row size into a kit panel (opaque fill + sliced Guild kit ring). Re-scans a few times a second so rows built later are
/// covered; idempotent (a framed panel carries a "Ring" child). Opaque custom fills (state colours) are kept, only translucent greys are replaced.</summary>
public sealed class GuildKitSkin : MonoBehaviour
{
    private const float ScanIntervalSeconds = 0.25f;
    private float _next;

    public static GuildKitSkin Attach(GameObject canvas)
    {
        if (canvas == null) return null;
        MyriadOfDragons.UI.CinzelScreenSkin.Attach(canvas);
        GuildKitSkin skin = canvas.GetComponent<GuildKitSkin>();
        if (skin == null) skin = canvas.AddComponent<GuildKitSkin>();
        return skin;
    }

    private void Update()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + ScanIntervalSeconds;
        Apply();
    }

    private static readonly string[] SkipNameParts = { "Dim", "Scrim", "Background", "Backdrop", "Atmosphere", "Header", "Gradient", "Fill", "Track", "Ring", "Overlay", "Divider", "Bar" };

    public void Apply()
    {
        foreach (Image img in GetComponentsInChildren<Image>(true))
        {
            if (img == null || img.sprite != null || img.GetComponent<Button>() != null || img.GetComponent<Mask>() != null) continue;
            if (img.transform.Find("Ring") != null) continue;
            string n = img.name;
            bool skip = false;
            foreach (string part in SkipNameParts) if (n.Contains(part)) { skip = true; break; }
            if (skip) continue;
            for (Transform p = img.transform.parent; p != null && !skip; p = p.parent) if (p.name == "Ring") skip = true;
            if (skip) continue;
            Vector2 size = img.rectTransform.rect.size;
            if (size.x < 240f || size.y < 56f || size.x > 1700f || size.y > 900f) continue;
            Color c = img.color;
            if (c.a < 0.9f) img.color = size.y <= 120f ? GuildKit.RowFill : GuildKit.PanelFill;
            else img.color = new Color(c.r, c.g, c.b, 1f);
            GuildKit.AddRing(img, size.y <= 120f ? GuildKit.RowRing : GuildKit.PanelRing, size.y <= 120f ? GuildKit.RingDim : Color.white);
        }
    }
}

/// <summary>Counts a label down to the next donation charge (HH:MM:SS) and adds a charge each period. DEMO ONLY: it runs on the local clock and is
/// labelled DEMO; a real build never has a local clock as authority (D3), so the real Donations path stays "Not available yet" until the server supplies
/// the next-charge time.</summary>
public sealed class GuildKitCountdown : MonoBehaviour
{
    public Text Target;
    public double EndAt;
    public double Period = 7200d;
    public System.Action OnPeriod;

    private void Update()
    {
        if (Target == null) return;
        double left = EndAt - Time.realtimeSinceStartupAsDouble;
        while (left <= 0d) { left += Period; EndAt += Period; OnPeriod?.Invoke(); }
        int t = Mathf.Max(0, Mathf.CeilToInt((float)left));
        Target.text = (t / 3600).ToString("00") + ":" + (t / 60 % 60).ToString("00") + ":" + (t % 60).ToString("00");
    }
}
