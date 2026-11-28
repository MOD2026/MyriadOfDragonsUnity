using System;
using System.Collections.Generic;
using MyriadOfDragons.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>CR-224: the ACTIVITIES hub in the UX41_ActivitiesHub_Revised layout, built from the Field Operations kit pieces (picture, 9-patch frame, title strip, info "i"): no hub title,
/// three wide tiles over four, tiles filling the screen edge to edge, the activity name and its one-line copy over the top of the picture, the daily-limit line in a plate at its foot.
/// Same hierarchy names as <see cref="FieldOperationsHubKit"/> ("FieldOperationsHub", "Tile_&lt;Key&gt;", Title, Subtitle, Btn_Info), so callers and the HOW IT WORKS panel are unchanged.
/// A row with fewer tiles (a hidden route) shares the row width among the tiles it has. Rects are 1920x1080 frame px (top-left origin).</summary>
public static class ActivitiesHubRevisedKit
{
    private const float Margin = 64f, Gap = 24f, Row1Y = 160f, Row1H = 424f, Row2Y = 608f, Row2H = 424f;      // CR-607: inside ContentArea (64,160,1792x872), 24 px gutters; the Back (y 32..128) stays clear      // CR-227: row 1 starts below the shared Back (it ends at y 128)
    private static readonly Color Gold = new Color(0.95f, 0.88f, 0.72f, 1f), Ivory = new Color(0.90f, 0.86f, 0.76f, 1f);

    public static void Build(Transform canvas, (string label, UnityAction action)[] tabs, Action<UnityAction> choose, Func<string, string> subtitleFor)
    {
        var rootGo = new GameObject("FieldOperationsHub", typeof(RectTransform));
        rootGo.transform.SetParent(canvas, false);
        var root = (RectTransform)rootGo.transform;
        root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;

        Image bd = Img(root, "Backdrop", 0f, 0f, 1920f, 1080f);
        bd.sprite = Resources.Load<Sprite>(FieldOperationsHubKit.Folder + "FO_Backdrop_Clean_1920x1080");
        if (bd.sprite == null) bd.color = new Color(0.05f, 0.04f, 0.04f, 1f);

        var top = new List<FieldOperationsHubKit.TileSpec>(); var bottom = new List<FieldOperationsHubKit.TileSpec>();
        var actions = new Dictionary<string, UnityAction>();
        for (int i = 0; i < FieldOperationsHubKit.Tiles.Length; i++)
        {
            FieldOperationsHubKit.TileSpec sp = FieldOperationsHubKit.Tiles[i];
            UnityAction a = null;
            foreach (var tab in tabs) if (tab.label == sp.Label) { a = tab.action; break; }
            if (a == null) continue;      // fail-closed: a tile with no route is not drawn
            actions[sp.Key] = a;
            (i < 4 ? top : bottom).Add(sp);      // CR-320 (UX55): four tiles on the top row, three below
        }
        // widths follow the mock's proportions (wide / narrow / wide on top, four unequal below) when the row is full, else the row is shared out evenly
        float[] topW = null, botW = null;      // CR-320: equal shares
        PlaceRow(root, top, Row1Y, Row1H, null, actions, choose, subtitleFor);
        PlaceRow(root, bottom, Row2Y, Row2H, null, actions, choose, subtitleFor);
    }

    private static void PlaceRow(RectTransform root, List<FieldOperationsHubKit.TileSpec> row, float y, float h, float[] shares, Dictionary<string, UnityAction> actions,
        Action<UnityAction> choose, Func<string, string> subtitleFor)
    {
        if (row.Count == 0) return;
        float avail = 1920f - 2f * Margin - Gap * (row.Count - 1);
        float x = Margin;
        for (int i = 0; i < row.Count; i++)
        {
            float w = shares != null ? avail * shares[i] / Sum(shares) : avail / row.Count;
            Tile(root, row[i], new Rect(x, y, w, h), actions[row[i].Key], choose, subtitleFor);
            x += w + Gap;
        }
    }

    private static float Sum(float[] v) { float s = 0f; foreach (float f in v) s += f; return s; }

    private static void Tile(RectTransform root, FieldOperationsHubKit.TileSpec spec, Rect fr, UnityAction action, Action<UnityAction> choose, Func<string, string> subtitleFor)
    {
        var hitGo = new GameObject("Tile_" + spec.Key, typeof(RectTransform), typeof(Image), typeof(CanvasRenderer), typeof(Button));
        hitGo.transform.SetParent(root, false);
        Place((RectTransform)hitGo.transform, fr.x, fr.y, fr.width, fr.height);
        Image hit = hitGo.GetComponent<Image>(); hit.color = new Color(0f, 0f, 0f, 0f); hit.raycastTarget = true;
        hitGo.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
        Button btn = hitGo.GetComponent<Button>(); btn.targetGraphic = hit; btn.transition = Selectable.Transition.None;
        UnityAction captured = action; btn.onClick.AddListener(() => choose(captured));
        Transform t = hitGo.transform;

        // the picture, cover-fitted to the tile (cropped, never stretched)
        Sprite pic = Resources.Load<Sprite>("UI/ActivitiesHub3DV1/pieces/Tile_Art_" + spec.Key);
        if (pic == null && spec.Key == "Showcase") pic = Resources.Load<Sprite>("UI/ActivitiesHub3DV1/pieces/Tile_Art_WarRoom");      // CR-1512 (P1512): the Showcase tile has its own picture (UX P1509 ShowcaseBattle_Tile); the War Room picture only if that file is missing
             // CR-804: the Showcase tile borrows the approved War Room picture (no new art)      // GUI-162 tile art, aspect-filled
        if (pic != null)
        {
            var pg = new GameObject("Picture", typeof(RectTransform), typeof(RawImage));
            pg.transform.SetParent(t, false);
            // CR-612: only the top 66 percent of the art is shown (the picture bakes a thin horizontal rule at about 70 percent of its height); the caption sits on the tile's own dark lower strip
            float picH = (fr.height - 16f) * 0.66f;
            Place((RectTransform)pg.transform, 8f, 8f, fr.width - 16f, picH);
            RawImage ri = pg.GetComponent<RawImage>(); ri.texture = pic.texture; ri.raycastTarget = false;
            float boxA = (fr.width - 16f) / (fr.height - 16f), picA = pic.rect.width / pic.rect.height;
            Rect uv = new Rect(pic.rect.x / pic.texture.width, pic.rect.y / pic.texture.height, pic.rect.width / pic.texture.width, pic.rect.height / pic.texture.height);
            if (picA > boxA) { float k = boxA / picA; uv.x += uv.width * (1f - k) * 0.5f; uv.width *= k; }
            else { float k = picA / boxA; uv.y += uv.height * (1f - k) * 0.5f; uv.height *= k; }
            uv.y += uv.height * 0.34f; uv.height *= 0.66f;      // top 66 percent (uv origin is bottom-left)
            ri.uvRect = uv;
        }
        {   // the lower strip: a plain dark fill under the caption, with a 40 px fade from transparent so the picture ends without a hard edge
            float stripY = 8f + (fr.height - 16f) * 0.66f, stripH = fr.height - 8f - stripY;
            Image fill = Img(t, "CaptionStrip", 8f, stripY, fr.width - 16f, stripH); fill.color = new Color(0.025f, 0.03f, 0.05f, 1f);
            Image fade = Img(t, "CaptionFade", 8f, stripY - 40f, fr.width - 16f, 40f); fade.sprite = FadeSprite(); fade.color = new Color(0.025f, 0.03f, 0.05f, 0.85f);
        }
        Image frame = Img(t, "Frame", 0f, 0f, fr.width, fr.height);
        frame.sprite = Resources.Load<Sprite>(FieldOperationsHubKit.Folder + "FO_TileFrame_9Patch"); frame.type = Image.Type.Sliced;
        if (frame.sprite == null) frame.color = Color.clear;

        float tw = fr.width - 96f;
        // CR-320 (UX55): the title stands on its Lineup3DV1 Plate_Title_* piece at the BOTTOM of the tile; no subtitle, status or limit lines over the art
        string plateName = TitlePlateFor(spec.Key); Sprite tp = Resources.Load<Sprite>("UI/Lineup3DV1/pieces/" + plateName);
        float tpw = Mathf.Min(fr.width - 40f, 460f), tph = tp != null ? tpw * tp.rect.height / tp.rect.width : 62f;
        Vector4 win = TitleWindow(plateName);
        float px0 = (fr.width - tpw) * 0.5f, py0 = fr.height - tph - 24f;
        { Vector4 w0 = TitleWindow(plateName); py0 = (fr.height - 24f - 46f) - (w0.y + w0.w) * 0.5f * tph; py0 = Mathf.Min(py0, fr.height - tph - 8f); }      // CR-776 (P776): the TEXT centre line is the same on every tile (the plates differ in height, so bottom-aligning them put MISSIONS & CARGO 18 px higher than GUILD EXPEDITION and under the compass crest);       // CR-610: the whole plate inside the tile, 16 px above the picture's bottom edge (8 px picture inset + 16)      // CR-607: the plate sits lower so the picture's own horizontal rule runs above the plate window, not through the caption
        // CR-610: the picture bakes a thin horizontal rule at about 78 percent of the tile height; it showed left and right of the plate and read as a strike-through. A dark caption band behind the plate (drawn before it) mutes it.
        if (tp != null) { Image pl = Img(t, "TitlePlate", px0, py0, tpw, tph); pl.sprite = tp; pl.type = Image.Type.Simple; pl.preserveAspect = false; pl.color = Color.white; }
        float wx = tp != null ? px0 + win.x * tpw : 26f, wy = tp != null ? py0 + win.y * tph + (spec.Key == "EmpireExpedition" ? 12f : 8f) : py0,      /* CR-1296: the compass-wings plate sits its text 4 px lower */      // CR-610: 4 px lower, clear of the compass crest
             ww = tp != null ? (win.z - win.x) * tpw : tw, wh = tp != null ? (win.w - win.y) * tph : 62f;
        int titleSize = 20;      // CR-1508 (P1508 item 3): ONE title size on every plate (it was width-driven: MISSIONS & CARGO, on the narrow compass-wings plate, came out smaller than the rest)
        Text title = Guild3D.Label(t, "Title", spec.Label, wx, wy, ww, wh, titleSize, Ivory, true, TextAnchor.MiddleCenter);
        title.resizeTextForBestFit = true; title.resizeTextMinSize = 18; title.resizeTextMaxSize = titleSize; title.fontSize = titleSize; title.horizontalOverflow = HorizontalWrapMode.Overflow; title.verticalOverflow = VerticalWrapMode.Overflow;

        // INFO "i": opens HOW IT WORKS for this activity (a 56 px hit on the tile's top-right corner)
        string infoLabel = spec.Label;
        var infoGo = new GameObject("Btn_Info", typeof(RectTransform), typeof(Image), typeof(CanvasRenderer), typeof(Button));
        infoGo.transform.SetParent(t, false);
        Place((RectTransform)infoGo.transform, fr.width - 74f, 16f, 56f, 56f);
        Image infoImg = infoGo.GetComponent<Image>();
        infoImg.sprite = Resources.Load<Sprite>("UI/MicroIcons/MI_Hint_64"); infoImg.preserveAspect = true;
        infoImg.color = infoImg.sprite != null ? Color.white : new Color(0.9f, 0.8f, 0.5f, 1f);
        infoGo.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
        Button ib = infoGo.GetComponent<Button>(); ib.targetGraphic = infoImg; ib.transition = Selectable.Transition.None; TouchTarget.Expand(infoImg);      // CR-658
        ib.onClick.AddListener(() => FieldOperationsHubKit.ShowInfoForTests(root, infoLabel));
        if (spec.Key == "Showcase")
        {   // CR-804 (P804): a short caption (22 px, 24 characters at most) on the dark strip above the title plate
            Text cap = Guild3D.Label(t, "Caption", StringTable.T("vanguard.showcase_sub", "A full 9 v 9 clash"), 24f, fr.height - 36f, fr.width - 48f, 28f, 20, Ivory, true, TextAnchor.MiddleCenter);      // CR-1508: on the dark panel under the title plate (it stood on the picture, above the plate)
            cap.resizeTextForBestFit = true; cap.resizeTextMinSize = 18; cap.resizeTextMaxSize = 20; cap.horizontalOverflow = HorizontalWrapMode.Overflow; cap.verticalOverflow = VerticalWrapMode.Overflow; cap.raycastTarget = false;
        }
    }

    private static Sprite _fade;
    /// <summary>A 1 x 32 vertical ramp, transparent at the top to opaque at the bottom (tinted by the Image colour).</summary>
    private static Sprite FadeSprite()
    {
        if (_fade != null) return _fade;
        var tex = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < 32; y++) tex.SetPixel(0, y, new Color(1f, 1f, 1f, 1f - y / 31f));      // row 0 is the BOTTOM of the sprite: opaque there, transparent at the top
        tex.Apply();
        return _fade = Sprite.Create(tex, new Rect(0f, 0f, 1f, 32f), new Vector2(0.5f, 0.5f), 100f);
    }

    private static string TitlePlateFor(string key)
    {
        switch (key)
        {
            case "CommandCircuit": return "Plate_Title_Blue_Compass";
            case "MemoryExpedition": return "Plate_Title_Blue_Diamond";
            case "EmpireExpedition": return "Plate_Title_Blue_CompassWings";
            case "GuildExpedition": return "Plate_Title_Blue_DiamondDrop";
            case "WarRoom": return "Plate_Title_Cracked_Red";
            case "Cargo": return "Plate_Title_Blue_Pill";
            case "Showcase": return "Plate_Title_Blue_Diamond";
            default: return "Plate_Title_Blue_Diamond";      // VeinRelay: CR-494 (P494) the same blue plate family as its peers (it was the grey diamond); existing approved sprite, its measured window is in TitleWindow
        }
    }

    /// <summary>The measured title_window of a Plate_Title piece (plate_text_fields_lineup3dv1.json): x0, y0, x1, y1 as fractions.</summary>
    private static Vector4 TitleWindow(string plate)
    {
        switch (plate)
        {
            case "Plate_Title_Blue_Compass": return new Vector4(0.0736f, 0.4454f, 0.9264f, 0.7904f);
            case "Plate_Title_Blue_Diamond": return new Vector4(0.0319f, 0.4093f, 0.9176f, 0.8705f);
            case "Plate_Title_Blue_CompassWings": return new Vector4(0.1f, 0.3f, 0.9f, 0.78f);
            case "Plate_Title_Blue_DiamondDrop": return new Vector4(0.0279f, 0.418f, 0.922f, 0.9048f);
            case "Plate_Title_Cracked_Red": return new Vector4(0.0368f, 0.3875f, 0.8987f, 0.8875f);
            case "Plate_Title_Blue_Pill": return new Vector4(0.1071f, 0.1917f, 0.8889f, 0.7583f);
            default: return new Vector4(0.1013f, 0.3624f, 0.895f, 0.7651f);
        }
    }

    private static string StatusLine(string key)
    {
        switch (key)
        {
            case "CommandCircuit": return "Plans Ready";
            case "MemoryExpedition": return "Fragments Detected";
            case "EmpireExpedition": return "Fronts Reported";
            case "GuildExpedition": return "Guilds Mobilizing";
            case "WarRoom": return "Threats Identified";
            case "Cargo": return "Caravans En Route";
            default: return "Nodes Active";
        }
    }

    private static Image Img(Transform parent, string name, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
        go.transform.SetParent(parent, false);
        Place((RectTransform)go.transform, x, y, w, h);
        UnityEngine.UI.Image im = go.GetComponent<UnityEngine.UI.Image>(); im.raycastTarget = false;
        return im;
    }

    private static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
    }
}
