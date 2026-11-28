using MyriadOfDragons.UI;
using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>D64 / WH-23: the Field Operations hub built from the approved KIT_FIELD_OPERATIONS_V1 (Assets/Resources/UI/FieldOperations): clean backdrop,
/// seven tiles placed from the kit manifest (picture, 9-patch frame, title strip, crest), runtime Cinzel titles and a runtime hub title. Pieces are used
/// unchanged; every placement is in the kit's 1920x1080 frame, scaled to the canvas as fractions (the Guild Landing convention).</summary>
public static class FieldOperationsHubKit
{
    public const string Folder = "UI/FieldOperations/";
    public static string HubTitle => StringTable.T("fieldoperationshubkit.vanguard", "VANGUARD");

    /// <summary>One tile of the kit manifest: route label, kit key, outer frame, picture window and title strip (x, y, w, h in 1920x1080).</summary>
    public struct TileSpec
    {
        public string Label, Key;
        public Rect Frame, Picture, Strip;
    }

    private static Rect R(float x, float y, float w, float h) => new Rect(x, y, w, h);

    public static readonly TileSpec[] Tiles =
    {
        new TileSpec { Label = StringTable.T("fieldoperationshubkit.command_circuit", "COMMAND CIRCUIT"),   Key = "CommandCircuit",   Frame = R(116, 95, 403, 442),  Picture = R(126, 105, 383, 333),  Strip = R(126, 443, 383, 84) },
        new TileSpec { Label = StringTable.T("fieldoperationshubkit.memory_expedition", "MEMORY EXPEDITION"), Key = "MemoryExpedition", Frame = R(544, 95, 404, 442),  Picture = R(554, 105, 384, 333),  Strip = R(554, 443, 384, 84) },
        new TileSpec { Label = StringTable.T("vanguard.missions_cargo", "MISSIONS & CARGO"), Key = "EmpireExpedition", Frame = R(972, 95, 404, 442),  Picture = R(982, 105, 384, 333),  Strip = R(982, 443, 384, 84) }, // D87: the Empire Expedition tile is replaced by MISSIONS (art slot unchanged)
        new TileSpec { Label = StringTable.T("fieldoperationshubkit.guild_expedition", "GUILD EXPEDITION"),  Key = "GuildExpedition",  Frame = R(1401, 95, 404, 442), Picture = R(1411, 105, 384, 333), Strip = R(1411, 443, 384, 84) },
        new TileSpec { Label = StringTable.T("fieldoperationshubkit.war_room", "WAR ROOM"),          Key = "WarRoom",          Frame = R(188, 562, 509, 434), Picture = R(198, 572, 489, 324),  Strip = R(198, 901, 489, 85) },
        new TileSpec { Label = StringTable.T("fieldoperationshubkit.cargo", "CARGO"),             Key = "Cargo",            Frame = R(722, 562, 476, 434), Picture = R(732, 572, 456, 324),  Strip = R(732, 901, 456, 85) },
        new TileSpec { Label = StringTable.T("fieldoperationshubkit.vein_relay", "VEIN RELAY"),        Key = "VeinRelay",        Frame = R(1224, 562, 508, 434), Picture = R(1234, 572, 488, 324), Strip = R(1234, 901, 488, 85) },
        new TileSpec { Label = StringTable.T("vanguard.showcase", "SHOWCASE BATTLE"),   Key = "Showcase",         Frame = R(1224, 562, 508, 434), Picture = R(1234, 572, 488, 324), Strip = R(1234, 901, 488, 85) },      // CR-804 (P804): demo / closed-test builds only (the Home hub adds the route only then; no route = not drawn)
    };

    /// <summary>CR-156: the crest piece (120x44) was cut from the mock at (257,71) while its tile frame starts at (116,95), so its gold bar sits 24 px ABOVE the frame's top edge; and its outer 24 px each side hold ghost patches of the old background
    /// (the manifest says: alpha derived from the difference to the backdrop). Only the middle 72 px (the diamond and its wings) is drawn, at that offset.</summary>
    public static readonly Rect CrestCrop = new Rect(24f, 0f, 72f, 44f);
    public const float CrestTopAboveFrame = 24f;
    private static readonly Vector2 CrestSize = new Vector2(72f, 44f);
    private static Sprite _crest;
    private static Sprite CrestSprite()
    {
        if (_crest != null) return _crest;
        Sprite whole = Load("FO_TileFrame_CrestDiamond");
        if (whole == null) return null;
        _crest = Sprite.Create(whole.texture, new Rect(whole.rect.x + CrestCrop.x, whole.rect.y + CrestCrop.y, CrestCrop.width, CrestCrop.height), new Vector2(0.5f, 0.5f), whole.pixelsPerUnit, 0u, SpriteMeshType.FullRect);
        _crest.name = "FO_TileFrame_CrestDiamond_core";
        return _crest;
    }
    private static readonly Color Gold = new Color(0.95f, 0.88f, 0.72f, 1f);
    private static readonly Color Ivory = new Color(0.81f, 0.76f, 0.66f, 1f);

    private static Sprite Load(string piece) => Resources.Load<Sprite>(Folder + piece);

    /// <summary>Places a 1920x1080-frame rect as anchor fractions of its PARENT, whose own 1920x1080 rect is <paramref name="parentPx"/> (the whole
    /// frame when null). A tile's art is a child of the tile button, so it must be placed relative to the tile's frame, not the whole screen.</summary>
    private static void PlaceNorm(RectTransform rt, Rect px, Rect? parentPx = null)
    {
        Rect p = parentPx ?? new Rect(0f, 0f, 1920f, 1080f);
        rt.anchorMin = new Vector2((px.xMin - p.xMin) / p.width, 1f - (px.yMax - p.yMin) / p.height);
        rt.anchorMax = new Vector2((px.xMax - p.xMin) / p.width, 1f - (px.yMin - p.yMin) / p.height);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static Image Art(Transform parent, string name, string piece, Rect px, bool sliced = false, Rect? parentPx = null)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        Sprite s = Load(piece);
        img.sprite = s;
        img.type = sliced && s != null ? Image.Type.Sliced : Image.Type.Simple;
        // Picture art must remain proportional inside its measured window; frames and title strips are the only intentionally stretchable pieces.
        img.preserveAspect = piece.IndexOf("_Picture", StringComparison.OrdinalIgnoreCase) >= 0 || piece.IndexOf("Backdrop", StringComparison.OrdinalIgnoreCase) >= 0;
        if (s != null && piece.IndexOf("_Picture", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            var fitter = go.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = s.rect.width / Mathf.Max(1f, s.rect.height);
        }
        img.raycastTarget = false;
        if (s == null) img.color = Color.clear;
        PlaceNorm(go.GetComponent<RectTransform>(), px, parentPx);
        return img;
    }

    private static Text Label(Transform parent, string name, string text, Rect px, int size, Color color, bool bold, Rect? parentPx = null, bool fit = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        Text t = go.GetComponent<Text>();
        t.font = bold ? HomeArtBoundLayout.CinzelBold() : BodyFont.Regular();
        t.text = text ?? string.Empty;
        t.fontSize = Mathf.Max(22, size);
        t.alignment = TextAnchor.MiddleCenter;
        t.color = color;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        if (fit) // WH-60: one measured rect, wrapped and best-fit down to 18 px (never spilling into the line above or below)
        {
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = Mathf.Max(22, size);
        }
        PlaceNorm(go.GetComponent<RectTransform>(), px, parentPx);
        return t;
    }

    private static GameObject _infoPanel;
    private static void DestroyPanel() { if (_infoPanel == null) return; if (Application.isPlaying) UnityEngine.Object.Destroy(_infoPanel); else UnityEngine.Object.DestroyImmediate(_infoPanel); }

    /// <summary>HOW IT WORKS for one activity: its three steps, the limit line and the reward line (UI_COPY_D113), in a kit panel with CLOSE.</summary>
    private static void ShowInfo(RectTransform root, string hubLabel)
    {
        HowItWorksCopy.Entry e = HowItWorksCopy.For(hubLabel);
        if (e == null || root == null) return;
        if (_infoPanel != null) DestroyPanel();
        _infoPanel = new GameObject("HowItWorks", typeof(RectTransform), typeof(Image), typeof(CanvasRenderer));
        _infoPanel.transform.SetParent(root, false);
        UISharedFoundation.StretchFull((RectTransform)_infoPanel.transform);
        Image dim = _infoPanel.GetComponent<Image>();
        dim.color = new Color(0.01f, 0.02f, 0.05f, 0.82f);
        dim.raycastTarget = true;
        _infoPanel.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
        // CR-211 (10): the HowItWorks3DV1 modal (UX90): framed panel, HOW IT WORKS title plate, three numbered steps with their images and arrows, the LIMIT and REWARD chips, GOT IT and the close button
        Sprite HP(string n) => EmpireSpriteLoader.Load("UI/HowItWorks3DV1/pieces/" + n);
        const float W = 900f, H = 1020f;
        float left = (1920f - W) * 0.5f, top = (1080f - H) * 0.5f;
        Rect box = new Rect(left, top, W, H);
        var boxGo = new GameObject("Box", typeof(RectTransform), typeof(Image));
        boxGo.transform.SetParent(_infoPanel.transform, false);
        PlaceNorm((RectTransform)boxGo.transform, box);
        Image fill = boxGo.GetComponent<Image>(); fill.color = new Color(0.05f, 0.08f, 0.16f, 0.98f); fill.raycastTarget = true;
        Sprite fr = HP("HIW_Modal_Frame_9Slice");
        if (fr != null)
        {
            var frGo = new GameObject("Frame", typeof(RectTransform), typeof(Image)); frGo.transform.SetParent(boxGo.transform, false);
            UISharedFoundation.StretchFull((RectTransform)frGo.transform);
            Image fi = frGo.GetComponent<Image>(); fi.raycastTarget = false;
            fi.sprite = Sprite.Create(fr.texture, fr.rect, new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, new Vector4(24f, 24f, 24f, 24f)); fi.type = Image.Type.Sliced; fi.pixelsPerUnitMultiplier = 1.4f;
        }
        Image Pic(string name, string piece, Rect r)
        {
            var g = new GameObject(name, typeof(RectTransform), typeof(Image)); g.transform.SetParent(boxGo.transform, false);
            PlaceNorm((RectTransform)g.transform, r, box);
            Image im = g.GetComponent<Image>(); im.sprite = HP(piece); im.preserveAspect = true; im.raycastTarget = false; im.enabled = im.sprite != null;
            return im;
        }
        // title plate
        Rect titleR = new Rect(left + 150f, top - 38f, 600f, 600f * 223f / 698f);
        Pic("TitlePlate", "HIW_TitlePlate_Empty", titleR);
        PlateField tw = PlateTextField.Load("HIW_TitlePlate_Empty", "title_window", "UI/plate_text_fields_howitworks3dv1");
        Label(boxGo.transform, "Title", StringTable.T("fieldoperationshubkit.how_it_works", "HOW IT WORKS"), new Rect(titleR.x + tw.x0 * titleR.width, titleR.y + tw.y0 * titleR.height, (tw.x1 - tw.x0) * titleR.width, (tw.y1 - tw.y0) * titleR.height), 40, Gold, true, box, true);
        Label(boxGo.transform, "Activity", hubLabel, new Rect(left + 60f, top + 150f, W - 120f, 40f), 26, Gold, true, box, true);
        // three steps
        string[] img = { "HIW_StepImage_CrossedSwords", "HIW_StepImage_Chest", "HIW_StepImage_CalendarClock" };
        float colW = (W - 120f) / 3f;
        for (int i = 0; i < 3 && i < e.Steps.Length; i++)
        {
            float cx = left + 60f + i * colW;
            Rect circle = new Rect(cx + colW * 0.5f - 34f, top + 196f, 68f, 68f);
            Pic("StepCircle_" + (i + 1), "HIW_StepCircle_" + (i + 1) + "_Empty", circle);
            Label(boxGo.transform, "StepNumber_" + (i + 1), (i + 1).ToString(), new Rect(circle.x + 14f, circle.y + 12f, 40f, 44f), 32, Ivory, true, box);
            Pic("StepImage_" + (i + 1), img[i], new Rect(cx + colW * 0.5f - 80f, top + 280f, 160f, 150f));
            Label(boxGo.transform, "StepText_" + (i + 1), e.Steps[i], new Rect(cx + 10f, top + 440f, colW - 20f, 100f), 24, Ivory, false, box, true).alignment = TextAnchor.UpperCenter;
        }
        // LIMIT and REWARD chips
        string[] chips = { "HIW_LimitChip_Empty", "HIW_RewardChip_Empty" };
        string[] chipHead = { StringTable.T("fieldoperationshubkit.limit", "LIMIT"), StringTable.T("fieldoperationshubkit.reward", "REWARD") };
        string[] chipText = { e.Limit, e.Reward };
        for (int c = 0; c < 2; c++)
        {
            if (string.IsNullOrEmpty(chipText[c])) continue;
            Rect cr = new Rect(left + 60f, top + 580f + c * 100f, 300f, 300f * (c == 0 ? 183f / 525f : 190f / 543f));
            Pic("Chip_" + chipHead[c], chips[c], cr);
            PlateField lw = PlateTextField.Load(chips[c], "label_window", "UI/plate_text_fields_howitworks3dv1");
            Label(boxGo.transform, "ChipLabel_" + chipHead[c], chipHead[c], new Rect(cr.x + lw.x0 * cr.width, cr.y + lw.y0 * cr.height, (lw.x1 - lw.x0) * cr.width, (lw.y1 - lw.y0) * cr.height), 22, Gold, true, box, true);
            string t = chipText[c]; foreach (string pre in new[] { "Limit:", "Reward:" }) if (t.StartsWith(pre)) t = t.Substring(pre.Length).Trim();
            Label(boxGo.transform, chipHead[c] == "LIMIT" ? "LimitText" : "RewardText", t, new Rect(cr.xMax + 16f, cr.y, W - 120f - cr.width - 16f, cr.height), 24, Ivory, false, box, true).alignment = TextAnchor.MiddleLeft;
        }
        // GOT IT (closes) and the close button
        Rect gotR = new Rect(left + (W - 420f) * 0.5f, top + H - 150f, 420f, 420f * 113f / 466f);
        var closeGo = new GameObject("Btn_CloseInfo", typeof(RectTransform), typeof(Image), typeof(CanvasRenderer), typeof(Button));
        closeGo.transform.SetParent(boxGo.transform, false);
        PlaceNorm((RectTransform)closeGo.transform, gotR, box);
        Image ci = closeGo.GetComponent<Image>(); ci.sprite = HP("HIW_GotItButton_Empty"); ci.type = Image.Type.Simple; ci.preserveAspect = false; ci.raycastTarget = true;
        Button cb = closeGo.GetComponent<Button>(); cb.targetGraphic = ci; cb.transition = Selectable.Transition.None;
        cb.onClick.AddListener(() => { if (_infoPanel != null) DestroyPanel(); _infoPanel = null; });
        PlateField gw = PlateTextField.Load("HIW_GotItButton_Empty", "label_window", "UI/plate_text_fields_howitworks3dv1");
        Label(closeGo.transform, "Text", StringTable.T("fieldoperationshubkit.got_it", "GOT IT"), new Rect(gotR.x + gw.x0 * gotR.width, gotR.y + gw.y0 * gotR.height, (gw.x1 - gw.x0) * gotR.width, (gw.y1 - gw.y0) * gotR.height), 30, Ivory, true, gotR, true);
        Rect xr = new Rect(left + W - 70f, top - 40f, 84f, 84f * 110f / 106f);
        var xGo = new GameObject("Btn_CloseX", typeof(RectTransform), typeof(Image), typeof(CanvasRenderer), typeof(Button));
        xGo.transform.SetParent(boxGo.transform, false);
        PlaceNorm((RectTransform)xGo.transform, xr, box);
        Image xi = xGo.GetComponent<Image>(); xi.sprite = HP("HIW_CloseButton"); xi.preserveAspect = true; xi.raycastTarget = true;
        Button xb = xGo.GetComponent<Button>(); xb.targetGraphic = xi; xb.transition = Selectable.Transition.None;
        xb.onClick.AddListener(() => { if (_infoPanel != null) DestroyPanel(); _infoPanel = null; });
    }

    /// <summary>EditMode seam: opens the HOW IT WORKS panel of one activity over <paramref name="root"/>.</summary>
    public static void ShowInfoForTests(RectTransform root, string hubLabel) => ShowInfo(root, hubLabel);

    /// <summary>Builds the whole hub under <paramref name="canvas"/> (the Back plate is the caller's shared UiBackButton, created after this so it
    /// stays on top). <paramref name="tabs"/> are the hub routes in order; each tile whose label matches a kit tile gets that tile's art.
    /// <paramref name="choose"/> runs the route (the host tears the hub down and records the opener); <paramref name="subtitleFor"/> returns the
    /// existing one-line copy for a label (blank when there is none - nothing is invented).</summary>
    public static void Build(Transform canvas, (string label, UnityAction action)[] tabs, Action<UnityAction> choose, Func<string, string> subtitleFor)
    {
        var rootGo = new GameObject("FieldOperationsHub", typeof(RectTransform));
        rootGo.transform.SetParent(canvas, false);
        var root = (RectTransform)rootGo.transform;
        root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;

        Image backdrop = Art(root, "Backdrop", "FO_Backdrop_Clean_1920x1080", new Rect(0, 0, 1920, 1080));
        if (backdrop.sprite == null) backdrop.color = new Color(0.05f, 0.04f, 0.04f, 1f);

        Label(root, "HubTitle", HubTitle, new Rect(560f, 32f, 800f, 56f), 40, Gold, true);

        // Re-centre each row for the tiles that are present (no empty slot): a full row keeps the manifest positions; a row with fewer tiles is
        // centred as a group, keeping the manifest tile widths and a fixed gap.
        var shift = new System.Collections.Generic.Dictionary<string, float>();
        var rowsPresent = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<TileSpec>>();
        var rowsFull = new System.Collections.Generic.Dictionary<int, int>();
        foreach (TileSpec sp in Tiles)
        {
            int row = Mathf.RoundToInt(sp.Frame.y);
            rowsFull[row] = rowsFull.TryGetValue(row, out int rc) ? rc + 1 : 1;
            bool present = false;
            foreach (var tab in tabs) if (tab.label == sp.Label) { present = true; break; }
            if (!present) continue;
            if (!rowsPresent.TryGetValue(row, out var list)) rowsPresent[row] = list = new System.Collections.Generic.List<TileSpec>();
            list.Add(sp);
        }
        const float RowGap = 28f;
        foreach (var kv in rowsPresent)
        {
            if (kv.Value.Count == rowsFull[kv.Key]) continue; // full row: manifest positions
            float total = (kv.Value.Count - 1) * RowGap;
            foreach (TileSpec sp in kv.Value) total += sp.Frame.width;
            float x = (1920f - total) * 0.5f;
            foreach (TileSpec sp in kv.Value) { shift[sp.Key] = x - sp.Frame.x; x += sp.Frame.width + RowGap; }
        }

        foreach (TileSpec baseSpec in Tiles)
        {
            UnityAction action = null;
            foreach (var tab in tabs) if (tab.label == baseSpec.Label) { action = tab.action; break; }
            if (action == null) continue; // fail-closed: a tile with no route is not drawn
            TileSpec spec = baseSpec;
            if (shift.TryGetValue(spec.Key, out float dx))
            {
                spec.Frame.x += dx; spec.Picture.x += dx; spec.Strip.x += dx;
            }
            UnityAction captured = action;

            var hitGo = new GameObject("Tile_" + spec.Key, typeof(RectTransform), typeof(Image), typeof(CanvasRenderer), typeof(Button));
            hitGo.transform.SetParent(root, false);
            Image hit = hitGo.GetComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;
            hitGo.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            PlaceNorm(hitGo.GetComponent<RectTransform>(), spec.Frame);
            Button btn = hitGo.GetComponent<Button>();
            btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => choose(captured));

            // Decoration is built as children of the tile button, in draw order: picture, frame, title strip, crest (the crest covers the
            // kit's small seam beside the top crest), then the runtime text.
            Transform t = hitGo.transform;
            Rect fr = spec.Frame;
            Art(t, "Picture", "FO_Tile_" + spec.Key + "_Picture", spec.Picture, false, fr);
            Art(t, "Frame", "FO_TileFrame_9Patch", spec.Frame, true, fr);
            Art(t, "TitleStrip", "FO_TitleStrip_Empty", spec.Strip, false, fr);
            var crest = new Rect(spec.Frame.center.x - CrestSize.x * 0.5f, spec.Frame.y - CrestTopAboveFrame, CrestSize.x, CrestSize.y);
            Image crestImg = Art(t, "Crest", "FO_TileFrame_CrestDiamond", crest, false, fr);
            crestImg.sprite = CrestSprite(); crestImg.color = Color.white; crestImg.enabled = crestImg.sprite != null;

            // every tile has its one-line subtitle (UI_COPY_D113); the host's own copy is only the fallback
            string sub = HowItWorksCopy.Subtitle(spec.Label) ?? (subtitleFor != null ? subtitleFor(spec.Label) : string.Empty);
            bool hasSub = !string.IsNullOrEmpty(sub);
            float h = spec.Strip.height, sx = spec.Strip.x + 14f, sw = spec.Strip.width - 28f;
            // WH-60: title and subtitle each own a rect of the strip, disjoint (title 4-44, subtitle 46-80 of the 84 px strip); the title takes the whole strip when there is no subtitle
            Label(t, "Title", spec.Label, new Rect(sx + 92f, spec.Strip.y + 10f, sw - 184f, 34f), 26, Gold, true, fr, true);      // keep the title clear of the compass emblem
            if (hasSub) Label(t, "Subtitle", sub, new Rect(sx, spec.Strip.y + 46f, sw, 34f), 22, Ivory, false, fr, true);

            // daily limit line (from rules the game has) over the bottom of the picture, on a dark plate so it reads on any art
            string daily = HowItWorksCopy.DailyLimitLine(spec.Label);
            if (!string.IsNullOrEmpty(daily))
            {
                Rect line = new Rect(spec.Picture.x + 10f, spec.Picture.yMax - 46f, spec.Picture.width - 20f, 38f);
                var back = new GameObject("DailyLimitPlate", typeof(RectTransform), typeof(Image));
                back.transform.SetParent(t, false);
                Image backImg = back.GetComponent<Image>();
                backImg.color = new Color(0.02f, 0.03f, 0.06f, 0.78f);
                backImg.raycastTarget = false;
                PlaceNorm(back.GetComponent<RectTransform>(), line, fr);
                Label(back.transform, "DailyLimit", daily, new Rect(line.x + 8f, line.y + 3f, line.width - 16f, line.height - 6f), 22, Ivory, true, line, true); // WH-61: inside the dark plate on every edge
            }

            // INFO "i": opens HOW IT WORKS for this activity (a 56px hit on the picture's top-right corner)
            string infoLabel = spec.Label;
            Rect infoRect = new Rect(spec.Picture.xMax - 66f, spec.Picture.y + 8f, 56f, 56f);
            var infoGo = new GameObject("Btn_Info", typeof(RectTransform), typeof(Image), typeof(CanvasRenderer), typeof(Button));
            infoGo.transform.SetParent(t, false);
            PlaceNorm(infoGo.GetComponent<RectTransform>(), infoRect, fr);
            Image infoImg = infoGo.GetComponent<Image>();
            infoImg.sprite = Resources.Load<Sprite>("UI/MicroIcons/MI_Hint_64");
            infoImg.preserveAspect = true;
            infoImg.color = infoImg.sprite != null ? Color.white : new Color(0.9f, 0.8f, 0.5f, 1f);
            infoImg.raycastTarget = true; TouchTarget.Expand(infoImg);      // CR-658: the 56 px "i": 88 px hit area
            infoGo.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            Button infoBtn = infoGo.GetComponent<Button>();
            infoBtn.targetGraphic = infoImg;
            infoBtn.transition = Selectable.Transition.None;
            infoBtn.onClick.AddListener(() => ShowInfo(root, infoLabel));
        }
    }
}
