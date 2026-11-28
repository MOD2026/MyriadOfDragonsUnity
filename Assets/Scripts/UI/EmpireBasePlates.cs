using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-109: what one building's state plate shows right now (plain data, filled from the profile).</summary>
    public struct EmpirePlateData
    {
        public EmpireBuildingPlateState State;
        public bool Locked;
        public int Level;
        public string Name;
        public float Progress;      // 0..1 while building
        public string TimerText;    // remaining time while building, or the state word (ready / max)
    }

    /// <summary>CR-109: the plate model. The SAME rules as the old terrain plates (EmpirePresenter.RefreshWorldPlates): state from the profile, level, the Castle-prerequisite lock, progress and time from the construction slot.</summary>
    public static class EmpirePlateModel
    {
        public static EmpirePlateData Build(PlayerProfile profile, EmpireBuildingKind kind, long nowUtcMs)
        {
            EmpireBuildingPlateState state = EmpireBuildingPlateStates.Resolve(profile, kind);
            int level = EmpireBuildingLevels.HasStoredLevel(kind) ? EmpireBuildingLevels.LevelOf(profile, kind) : 0;
            bool locked = state == EmpireBuildingPlateState.Idle && EmpireBuildingRoster.Get(kind).HasUpgradeLadder
                && EmpireUpgradeQuote.IsRequirementBlock(EmpireUpgradeQuote.For(profile, kind).Block);
            float progress = state == EmpireBuildingPlateState.Construction ? EmpireBuildingPlateStates.Progress(profile, kind, nowUtcMs) : 0f;
            int seconds = state == EmpireBuildingPlateState.Construction ? EmpireBuildingPlateStates.SecondsRemaining(profile, kind, nowUtcMs) : 0;
#if MOD_DEMO_DATA
            if (EmpireDemoBuildings.TryGet(kind, out EmpireDemoBuildings.Entry demo))
            {
                state = demo.State; level = demo.Level; locked = demo.Locked;
                progress = state == EmpireBuildingPlateState.Construction ? demo.Progress : 0f; seconds = demo.SecondsLeft;
            }
#endif
            bool building = state == EmpireBuildingPlateState.Construction;
            return new EmpirePlateData
            {
                State = state, Locked = locked, Level = level, Name = EmpireBuildingRoster.Get(kind).DisplayName, Progress = progress,
                TimerText = EmpireCopyD112.BadgeWord(state, building ? EmpireConstructionTimer.FormatDuration(seconds) : null),
            };
        }

        public static string Piece(EmpireBuildingPlateState s)
        {
            switch (s)
            {
                case EmpireBuildingPlateState.UpgradeAvailable: return "UpgradeAvailable";
                case EmpireBuildingPlateState.Construction: return "Construction";
                case EmpireBuildingPlateState.ReadyToCollect: return "ReadyToCollect";
                case EmpireBuildingPlateState.InsufficientResources: return "InsufficientResources";
                case EmpireBuildingPlateState.MaxLevel: return "MaxLevel";
                default: return "Idle";
            }
        }

        public static string IconPiece(EmpireBuildingPlateState s)
        {
            switch (s)
            {
                case EmpireBuildingPlateState.UpgradeAvailable: return "ES_MedallionIcon_UpgradeArrow_Red";
                case EmpireBuildingPlateState.Construction: return "ES_MedallionIcon_Hammers";
                case EmpireBuildingPlateState.ReadyToCollect: return "ES_MedallionIcon_CollectBox";
                case EmpireBuildingPlateState.MaxLevel: return "ES_MedallionIcon_Star_Laurel";
                case EmpireBuildingPlateState.InsufficientResources: return "ES_MedallionIcon_NoSymbol_Red";
                default: return null;                                           // Idle: the level number (or the lock)
            }
        }
    }

    /// <summary>CR-112: the state plate at the APPROVED scale (reference BuildingPlateStates_SAMPLE): a SMALL round medallion (56 px) above a small name plate (150 x 30), with a progress bar and a timer plate below ONLY while the building is under construction. Counter-scaled with the zoom (constant screen size).</summary>
    public struct EmpirePlateBox { public Vector2 Anchor; public bool Building; }

    /// <summary>
    /// CR-112: the one-pass plate overlap resolver (plain). Plates are constant screen size, so their boxes are measured in screen px and divided by the zoom. Plates are placed back to front (small scene y first); a plate that overlaps an
    /// earlier one is shifted UP in 12 px steps (up to 12 steps); if it still overlaps, its name (and bar / timer) is dropped and only the medallion is kept, shifted the same way.
    /// </summary>
    public static class EmpirePlateLayout
    {
        // CR-205 (2): the Empire3DV1 plate (190 px wide, its medallion window centred on the anchor): 72 px above the anchor, 42 below; the timer chip of a building under construction adds a row to 98 px
        public const float MedallionPx = 56f, NameW = 190f, NameH = 36f, NameY = 46f, BarY = 76f, TimerY = 100f, TimerH = 28f, StepPx = 12f, NameMinZoom = 0.99f;
        public const float PlateW = 190f, PlateTop = 72f, PlateBottom = 42f, ChipBottom = 98f;
        public const int MaxSteps = 12;

        /// <summary>Screen-px extent of a plate relative to its medallion centre: (halfWidth, top, bottom).</summary>
        public static Vector3 Extent(bool showName, bool building)
        {
            float bottom = MedallionPx * 0.5f;
            if (showName) bottom = PlateBottom;
            if (showName && building) bottom = ChipBottom;
            return new Vector3(showName ? PlateW * 0.5f : MedallionPx * 0.5f, showName ? -PlateTop : -MedallionPx * 0.5f, bottom);
        }

        public static Rect BoxRect(Vector2 anchorScene, float offsetY, bool showName, bool building, float scale)
        {
            Vector3 e = Extent(showName, building); float s = Mathf.Max(0.1f, scale);
            return new Rect(anchorScene.x - e.x / s, anchorScene.y + offsetY + e.y / s, 2f * e.x / s, (e.z - e.y) / s);
        }

        public static void Resolve(System.Collections.Generic.IList<EmpirePlateBox> boxes, float scale, float[] offsetY, bool[] showName)
        {
            int n = boxes.Count;
            var order = new System.Collections.Generic.List<int>(); for (int i = 0; i < n; i++) order.Add(i);
            order.Sort((a, b) => boxes[a].Anchor.y.CompareTo(boxes[b].Anchor.y));
            var placed = new System.Collections.Generic.List<Rect>();
            bool nameAllowed = scale >= NameMinZoom;
            foreach (int i in order)
            {
                bool name = nameAllowed; float off = 0f;
                Rect r = BoxRect(boxes[i].Anchor, off, name, boxes[i].Building, scale);
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    off = 0f; r = BoxRect(boxes[i].Anchor, off, name, boxes[i].Building, scale);
                    for (int step = 0; step < MaxSteps && Hits(r, placed); step++) { off -= StepPx / Mathf.Max(0.1f, scale); r = BoxRect(boxes[i].Anchor, off, name, boxes[i].Building, scale); }
                    if (!Hits(r, placed) || !name) break;
                    name = false;                                                   // still overlapping: keep only the medallion
                }
                offsetY[i] = off; showName[i] = name; placed.Add(r);
            }
        }

        private static bool Hits(Rect r, System.Collections.Generic.List<Rect> others) { foreach (Rect o in others) if (r.Overlaps(o)) return true; return false; }
    }

    /// <summary>CR-205 (2): the state plate of one building on the Empire3DV1 kit (Plate_Empty / Upgrade_Ready / Building / Locked / Max, Badge_Collect, Chip_Timer): the piece for the state, the level or the state icon in its medallion
    /// window, "Name Lv N" in its label field, the progress fill and the timer chip while building. The medallion window sits on the anchor; the name plate goes when the layout drops it (<see cref="SetShowName"/>).</summary>
    public sealed class EmpirePlateUi
    {
        public RectTransform Root;
        private Image _plate, _icon, _badge, _barFill, _chip;
        private Text _level, _name, _timer;
        private bool _showName = true, _building;
        private EmpirePlateData _last;
        private const string Fields = "UI/plate_text_fields_empire3dv1";
        private const float PlateH = EmpirePlateLayout.PlateW * 171f / 285f;

        public bool Building => _building;

        private static Sprite Piece(string name) => EmpireSpriteLoader.Load("UI/Empire3DV1/pieces/" + name);
        private static Sprite Kit(string piece) => EmpireBasePlates3D.Load(piece) ?? Resources.Load<Sprite>("UI/EmpireStatesKit/" + piece);      // CR-232: the Empire3DV1 piece when one exists

        private static Image NewImage(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            Image im = go.GetComponent<Image>(); im.raycastTarget = false; im.preserveAspect = false; im.enabled = false;
            return im;
        }

        private static Text NewText(Transform parent, string name, Font font, int min, int max)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            Text t = go.GetComponent<Text>(); t.font = font; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = min; t.resizeTextMaxSize = max;           // one text per rect, best-fit shrink, never below the floor
            t.color = new Color(0.95f, 0.9f, 0.79f); t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            var ol = go.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.9f); ol.effectDistance = new Vector2(1.2f, -1.2f);
            return t;
        }

        /// <summary>Places <paramref name="rt"/> on a measured field of a piece laid out at (centre, size) in the plate's local space (y up).</summary>
        private static void OnField(RectTransform rt, string piece, string field, Vector2 pieceCentre, Vector2 pieceSize)
        {
            PlateField f = PlateTextField.Load(piece, field, Fields);
            float x0 = pieceCentre.x - pieceSize.x * 0.5f + f.x0 * pieceSize.x, x1 = pieceCentre.x - pieceSize.x * 0.5f + f.x1 * pieceSize.x;
            float yTop = pieceCentre.y + pieceSize.y * 0.5f - f.y0 * pieceSize.y, yBot = pieceCentre.y + pieceSize.y * 0.5f - f.y1 * pieceSize.y;
            rt.sizeDelta = new Vector2(x1 - x0, yTop - yBot); rt.anchoredPosition = new Vector2((x0 + x1) * 0.5f, (yTop + yBot) * 0.5f);
        }

        public static EmpirePlateUi Create(Transform parent, string key, Font font)
        {
            var ui = new EmpirePlateUi();
            var go = new GameObject("Plate_" + key, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            ui.Root = (RectTransform)go.transform; ui.Root.anchorMin = ui.Root.anchorMax = ui.Root.pivot = new Vector2(0.5f, 0.5f); ui.Root.sizeDelta = new Vector2(EmpirePlateLayout.PlateW, EmpirePlateLayout.MedallionPx);
            ui._plate = NewImage(ui.Root, "NamePlate");
            ui._icon = NewImage(ui.Root, "Icon"); ui._icon.preserveAspect = true;
            ui._level = NewText(ui.Root, "Level", font, 18, 26);
            ui._name = NewText(ui.Root, "Name", font, 18, 22); ui._name.verticalOverflow = VerticalWrapMode.Overflow;
            ui._barFill = NewImage(ui.Root, "BarFill"); ui._barFill.color = new Color(0.3f, 0.62f, 1f, 1f);
            ui._barFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            ui._chip = NewImage(ui.Root, "TimerPlate"); ui._chip.preserveAspect = true;
            ui._timer = NewText(ui.Root, "Timer", font, 18, 20);
            ui._badge = NewImage(ui.Root, "ExclaimBadge"); ui._badge.preserveAspect = true;
            return ui;
        }

        /// <summary>The name plate (and the construction extras) are shown only when the layout allows it; the medallion always stays.</summary>
        public void SetShowName(bool show) { if (_showName == show) return; _showName = show; Apply(_last); }

        private static string PieceFor(EmpirePlateData d)
        {
            if (d.Locked) return "Plate_Locked";
            switch (d.State)
            {
                case EmpireBuildingPlateState.UpgradeAvailable: return "Plate_Upgrade_Ready";
                case EmpireBuildingPlateState.Construction: return "Plate_Building";
                case EmpireBuildingPlateState.MaxLevel: return "Plate_Max";
                default: return "Plate_Empty";
            }
        }

        /// <summary>CR-361: the tag's rectangle in world space (for the overlap pass); false when no name tag is showing.</summary>
        public bool TryTagWorldRect(out Rect r)
        {
            r = default(Rect);
            if (_plate == null || !_plate.enabled || !_showName || Root == null || !Root.gameObject.activeInHierarchy) return false;
            var c = new Vector3[4]; _plate.rectTransform.GetWorldCorners(c);
            r = new Rect(c[0].x, c[0].y, c[2].x - c[0].x, c[2].y - c[0].y); return true;
        }

        private Image _stateDot;
        /// <summary>CR-361 (Clean v2): the building label is a small floating tag (name + level) with a state dot, no ornate plate; collect-ready keeps its badge. The plate-art code below stays for reference.</summary>
        private void ApplyClean(EmpirePlateData d)
        {
            _building = d.State == EmpireBuildingPlateState.Construction;
            string label = EmpireCopyD112.MapLabel(d.Name, d.Level);
            if (d.Locked) label += "  (locked)"; else if (_building && !string.IsNullOrEmpty(d.TimerText)) label += "  " + d.TimerText;
            float w = _showName ? Mathf.Clamp(36f + label.Length * 12f, 150f, 360f) : 34f, h = _showName ? 38f : 34f;
            var pr = _plate.rectTransform; pr.sizeDelta = new Vector2(w, h); pr.anchoredPosition = Vector2.zero;
            _plate.sprite = Resources.Load<Sprite>("UI/Shop3DV1/pieces/Buy_Glow") != null ? ArcaneUiSprites.Disc() : ArcaneUiSprites.Disc(); _plate.type = Image.Type.Simple; _plate.enabled = true; _plate.color = EmpireHomeStyle.LayeredPieces ? new Color(0.03f, 0.05f, 0.1f, 0.7f) : new Color(0f, 0f, 0f, 0f);      // CR-383: a tag is plain text with a shadow, no disc behind it
            _icon.enabled = false; _barFill.enabled = false; _chip.enabled = false; _timer.gameObject.SetActive(false); _level.gameObject.SetActive(false); _plate.enabled = _showName;      // a tag the layout dropped (it would overlap another) draws nothing; the collect badge still shows
            _level.text = d.Level > 0 ? d.Level.ToString() : string.Empty; _level.rectTransform.sizeDelta = pr.sizeDelta; _level.rectTransform.anchoredPosition = Vector2.zero;
            _name.gameObject.SetActive(_showName); _name.text = _showName ? label : string.Empty;
            _name.rectTransform.sizeDelta = new Vector2(w - 18f, h); _name.rectTransform.anchoredPosition = Vector2.zero; _name.resizeTextMinSize = 20; _name.resizeTextMaxSize = 22; _name.horizontalOverflow = HorizontalWrapMode.Wrap; _name.verticalOverflow = VerticalWrapMode.Overflow;
            if (_stateDot == null) { _stateDot = NewImage(Root, "StateDot"); _stateDot.sprite = ArcaneUiSprites.Disc(); }
            bool dot = d.State == EmpireBuildingPlateState.UpgradeAvailable && !d.Locked;
            _stateDot.enabled = dot && _showName && EmpireHomeStyle.LayeredPieces; _stateDot.rectTransform.sizeDelta = new Vector2(20f, 20f); _stateDot.rectTransform.anchoredPosition = new Vector2(w * 0.5f + 2f, h * 0.5f - 2f); _stateDot.color = new Color(0.3f, 0.9f, 0.4f, 1f);
            Set(_badge, d.State == EmpireBuildingPlateState.ReadyToCollect ? Piece("Badge_Collect") : null);
            if (_badge.enabled) { _badge.rectTransform.sizeDelta = new Vector2(52f, 52f); _badge.rectTransform.anchoredPosition = new Vector2(w * 0.5f + 20f, 0f); }
            Transform cg = Root.Find("CollectGlow"); if (cg != null) cg.gameObject.SetActive(d.State == EmpireBuildingPlateState.ReadyToCollect);
        }

        public void Apply(EmpirePlateData d)
        {
            _last = d;
            ApplyClean(d);
            return;
            _building = d.State == EmpireBuildingPlateState.Construction;
            string piece = PieceFor(d);
            Vector2 size = new Vector2(EmpirePlateLayout.PlateW, PlateH);
            PlateField win = PlateTextField.Load(piece, "icon_window", Fields);
            // the plate is placed so that the centre of its medallion window is the anchor (the Root origin)
            float winCx = (win.x0 + win.x1) * 0.5f, winCy = (win.y0 + win.y1) * 0.5f;
            Vector2 centre = new Vector2((0.5f - winCx) * size.x, (winCy - 0.5f) * size.y);
            var pr = _plate.rectTransform; pr.sizeDelta = size; pr.anchoredPosition = centre;
            Set(_plate, _showName ? Piece(piece) : Piece("Medallion_Empty"));
            if (!_showName) { pr.sizeDelta = new Vector2(EmpirePlateLayout.MedallionPx, EmpirePlateLayout.MedallionPx); pr.anchoredPosition = Vector2.zero; }
            Vector2 mc = _showName ? centre : Vector2.zero, ms = _showName ? size : new Vector2(EmpirePlateLayout.MedallionPx, EmpirePlateLayout.MedallionPx);
            string iconPiece = EmpirePlateModel.IconPiece(d.State);
            bool bakedIcon = d.Locked || d.State == EmpireBuildingPlateState.Construction || d.State == EmpireBuildingPlateState.MaxLevel;      // the lock, the hammers and the star are painted in the piece
            Sprite icon = !bakedIcon && iconPiece != null && d.State != EmpireBuildingPlateState.ReadyToCollect ? Kit(iconPiece) : null;
            Set(_icon, icon);
            if (icon != null) OnField(_icon.rectTransform, _showName ? piece : "Medallion_Empty", "icon_window", mc, ms);
            bool showLevel = !bakedIcon && icon == null && d.State != EmpireBuildingPlateState.ReadyToCollect;
            _level.gameObject.SetActive(showLevel && d.Level > 0);
            _level.text = d.Level > 0 ? d.Level.ToString() : string.Empty;
            if (showLevel) OnField(_level.rectTransform, _showName ? piece : "Medallion_Empty", "icon_window", mc, ms);
            _name.gameObject.SetActive(_showName && piece != "Plate_Building");
            _name.text = _showName ? EmpireCopyD112.MapLabel(d.Name, d.Level) : string.Empty;
            if (_showName && piece != "Plate_Building") OnField(_name.rectTransform, piece, "label", mc, ms);
            Set(_badge, d.State == EmpireBuildingPlateState.ReadyToCollect ? Piece("Badge_Collect") : null);
            if (_badge.enabled) { _badge.rectTransform.sizeDelta = new Vector2(52f, 52f); _badge.rectTransform.anchoredPosition = Vector2.zero; }
            // CR-247 (2): a collect-ready building pulses a slow gold glow behind its collect badge (Reduced Motion: a steady glow)
            Transform cg = Root.Find("CollectGlow");
            bool ready = d.State == EmpireBuildingPlateState.ReadyToCollect;
            if (ready && cg == null)
            {
                Image g = NewImage(Root, "CollectGlow"); g.sprite = Resources.Load<Sprite>("UI/Shop3DV1/pieces/Buy_Glow"); g.raycastTarget = false;
                g.rectTransform.sizeDelta = new Vector2(120f, 90f); g.rectTransform.anchoredPosition = Vector2.zero;
                g.transform.SetSiblingIndex(_badge.transform.GetSiblingIndex()); g.gameObject.AddComponent<SlowPulse>(); cg = g.transform;
            }
            if (cg != null) cg.gameObject.SetActive(ready);
            bool extras = _building && _showName;                                  // progress + timer chip: only a building under construction (the name sits in the chip row)
            _barFill.enabled = extras;
            if (extras)
            {
                PlateField fill = PlateTextField.Load("Plate_Building", "progress_fill", Fields);
                float x0 = mc.x - ms.x * 0.5f + fill.x0 * ms.x, x1 = mc.x - ms.x * 0.5f + fill.x1 * ms.x, yTop = mc.y + ms.y * 0.5f - fill.y0 * ms.y, yBot = mc.y + ms.y * 0.5f - fill.y1 * ms.y;
                _barFill.rectTransform.sizeDelta = new Vector2((x1 - x0) * Mathf.Clamp01(d.Progress) / Mathf.Max(0.0001f, 0.9f), yTop - yBot);
                _barFill.rectTransform.anchoredPosition = new Vector2(x0, (yTop + yBot) * 0.5f);
            }
            Set(_chip, extras ? Piece("Chip_Timer") : null);
            _timer.gameObject.SetActive(extras);
            if (extras)
            {
                Vector2 chipSize = new Vector2(120f, 120f * 92f / 222f), chipCentre = new Vector2(0f, -(EmpirePlateLayout.PlateBottom + chipSize.y * 0.5f + 4f));
                _chip.rectTransform.sizeDelta = chipSize; _chip.rectTransform.anchoredPosition = chipCentre;
                OnField(_timer.rectTransform, "Chip_Timer", "value", chipCentre, chipSize);
                _timer.text = d.TimerText ?? string.Empty;
            }
            else _timer.text = string.Empty;
        }

        private static void Set(Image im, Sprite sp) { im.sprite = sp; im.enabled = sp != null; }
    }

    /// <summary>CR-112 (D358): the square PLOT under a building, drawn as a diamond (its footprint seen at 3/4): a dark stone fill with a lighter stone border. Decoration only.</summary>
    public sealed class EmpirePlotGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            Vector2 l = new Vector2(r.xMin, r.center.y), t = new Vector2(r.center.x, r.yMax), rt = new Vector2(r.xMax, r.center.y), b = new Vector2(r.center.x, r.yMin);
            Color fill = new Color(0.2f, 0.19f, 0.2f, 0.78f), edge = new Color(0.62f, 0.55f, 0.38f, 0.95f), inner = new Color(0.1f, 0.1f, 0.11f, 0.9f);
            Quad(vh, l, t, rt, b, fill);
            Border(vh, l, t, rt, b, 3.5f, edge);
            Vector2 c = r.center; float k = 0.86f;
            Border(vh, c + (l - c) * k, c + (t - c) * k, c + (rt - c) * k, c + (b - c) * k, 1.5f, inner);
        }

        private static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
        {
            int i = vh.currentVertCount;
            vh.AddVert(a, col, Vector4.zero); vh.AddVert(b, col, Vector4.zero); vh.AddVert(c, col, Vector4.zero); vh.AddVert(d, col, Vector4.zero);
            vh.AddTriangle(i, i + 1, i + 2); vh.AddTriangle(i, i + 2, i + 3);
        }

        private static void Border(VertexHelper vh, Vector2 l, Vector2 t, Vector2 r, Vector2 b, float w, Color col)
        {
            Line(vh, l, t, w, col); Line(vh, t, r, w, col); Line(vh, r, b, w, col); Line(vh, b, l, w, col);
        }

        private static void Line(VertexHelper vh, Vector2 p0, Vector2 p1, float w, Color col)
        {
            Vector2 d = (p1 - p0).normalized, n = new Vector2(-d.y, d.x) * (w * 0.5f);
            Quad(vh, p0 - n, p0 + n, p1 + n, p1 - n, col);
        }
    }

    /// <summary>
    /// CR-109: the approved resource HUD (reference Empire_ResourceHUD_SAMPLE): three pills (Gold, Materials, Stamina) and the Quarry inset, built only from the states kit (ES_HUD_*) plus the Shop stamina icon
    /// and the Quarry building sprite as the inset picture. The pills sit in the header row (right side); the inset hangs under them. Values are refreshed by <see cref="Refresh"/>.
    /// </summary>
    public sealed class EmpireResourceHud
    {
        public GameObject Root;
        private Text _gold, _materials, _stamina;

        private static Sprite Kit(string piece) => EmpireBasePlates3D.Load(piece) ?? Resources.Load<Sprite>("UI/EmpireStatesKit/" + piece);      // CR-232: the Empire3DV1 piece when one exists

        private static Image Img(Transform parent, string name, Sprite s, Vector2 size, Vector2 pos, bool pivotCentre = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = size; r.anchoredPosition = pos;
            Image im = go.GetComponent<Image>(); im.sprite = s; im.raycastTarget = false; im.preserveAspect = true; im.enabled = s != null;
            return im;
        }

        private static Text Label(Transform parent, string name, Font font, int size, Vector2 boxSize, Vector2 pos, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = boxSize; r.anchoredPosition = pos;
            Text t = go.GetComponent<Text>(); t.font = font; t.fontSize = size; t.fontStyle = FontStyle.Bold; t.alignment = anchor; t.raycastTarget = false; t.color = new Color(0.95f, 0.9f, 0.79f);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var ol = go.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.9f); ol.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        private Text Pill(Transform parent, string name, string pillPiece, string ringPiece, Sprite icon, Font font, Vector2 pos)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 1f); r.sizeDelta = new Vector2(259f, 90f); r.anchoredPosition = pos;
            Img(go.transform, "Pill", Kit(pillPiece), new Vector2(259f, 90f), Vector2.zero);
            Img(go.transform, "Ring", Kit(ringPiece), new Vector2(87f, 87f), new Vector2(-86f, 0f));
            Img(go.transform, "Icon", icon, new Vector2(52f, 52f), new Vector2(-86f, 0f));
            return Label(go.transform, "Value", font, 28, new Vector2(150f, 40f), new Vector2(20f, 0f), TextAnchor.MiddleCenter);
        }

        /// <summary>Builds the HUD under <paramref name="viewport"/>. The right edge is kept inside the safe area (1872) and the pills sit on the header row (y 64 to 154).</summary>
        public static EmpireResourceHud Create(RectTransform viewport, Font font, System.Action onQuarry)
        {
            var hud = new EmpireResourceHud();
            hud.Root = new GameObject("EmpireResourceHud", typeof(RectTransform));
            hud.Root.transform.SetParent(viewport, false);
            var rr = (RectTransform)hud.Root.transform; rr.anchorMin = rr.anchorMax = rr.pivot = new Vector2(1f, 1f); rr.sizeDelta = new Vector2(860f, 420f); rr.anchoredPosition = new Vector2(-48f, -32f);
            Sprite stamina = Resources.Load<Sprite>("UI/ShopKit/Shop_Icon_Stamina");
            hud._gold = hud.Pill(hud.Root.transform, "GoldPill", "ES_HUD_GoldPill_Empty", "ES_HUD_Gold_Medallion_Ring", Kit("ES_HUD_Gold_CoinIcon"), font, new Vector2(-562f, -4f));
            hud._materials = hud.Pill(hud.Root.transform, "MaterialsPill", "ES_HUD_MaterialsPill_Empty", "ES_HUD_Materials_Medallion_Ring", Kit("ES_HUD_Materials_IngotIcon"), font, new Vector2(-292f, -4f));
            hud._stamina = hud.Pill(hud.Root.transform, "StaminaPill", "ES_HUD_MaterialsPill_Empty", "ES_HUD_Materials_Medallion_Ring", stamina, font, new Vector2(-22f, -4f));
            // the Quarry inset: the building sprite in the approved frame ring, under the pills; tapping it opens the Quarry detail
            var inset = new GameObject("QuarryInset", typeof(RectTransform), typeof(Image), typeof(Button));
            inset.transform.SetParent(viewport, false);                          // CR-112: bottom-left, clear of the pills, the plates and the buildings
            var ir = (RectTransform)inset.transform; ir.anchorMin = ir.anchorMax = ir.pivot = new Vector2(0f, 0f); ir.sizeDelta = new Vector2(240f, 136f); ir.anchoredPosition = new Vector2(48f, 40f);
            Image back = inset.GetComponent<Image>(); back.color = new Color(0.02f, 0.03f, 0.05f, 0.9f);
            Sprite quarry = EmpireSpriteLoader.Load("UI/Empire/BuildingsV2/Quarry");
            Image pic = Img(inset.transform, "Picture", quarry, new Vector2(200f, 108f), new Vector2(0f, -2f)); pic.preserveAspect = true;
            Img(inset.transform, "Frame", Kit("ES_HUD_QuarryInset_FrameRing"), new Vector2(240f, 136f), Vector2.zero);
            inset.GetComponent<Button>().onClick.AddListener(() => onQuarry?.Invoke());
            return hud;
        }

        public void Refresh(PlayerProfile profile)
        {
            if (profile == null) return;
            _gold.text = WalletFormat.Number(profile.gold);
            _materials.text = WalletFormat.Number(profile.constructionMaterials);
            _stamina.text = WalletFormat.Number(profile.stamina);
        }
    }
}

namespace MyriadOfDragons.UI
{
    /// <summary>CR-232: the Empire3DV1 equivalents of the 2D EmpireStatesKit (ES_*) pieces the Empire HUD and plates draw; same rect and role, so only the picture changes.</summary>
    public static class EmpireBasePlates3D
    {
        private static readonly System.Collections.Generic.Dictionary<string, string> Map = new System.Collections.Generic.Dictionary<string, string>
        {
            { "ES_MedallionIcon_UpgradeArrow_Red", "Icon_State_UpgradeArrow" }, { "ES_MedallionIcon_Hammers", "Icon_State_Hammers" }, { "ES_MedallionIcon_CollectBox", "Icon_State_CollectBox" },
            { "ES_MedallionIcon_Star_Laurel", "Icon_State_StarLaurel" }, { "ES_MedallionIcon_NoSymbol_Red", "Icon_State_NoSymbol" },
            { "ES_HUD_GoldPill_Empty", "Gold_Pill_Empty" }, { "ES_HUD_Gold_CoinIcon", "Gold_Coin_Icon" }, { "ES_HUD_Gold_Medallion_Ring", "Gold_Ring_Crown" },
            { "ES_HUD_MaterialsPill_Empty", "Materials_Pill_Empty" }, { "ES_HUD_Materials_IngotIcon", "Materials_Ingot_Icon" }, { "ES_HUD_Materials_Medallion_Ring", "Materials_Ring" },
            { "ES_HUD_QuarryInset_FrameRing", "Quarry_Inset_Frame" },
        };

        /// <summary>Any load of an ES_ piece (bare name or "UI/EmpireStatesKit/..." path): the Empire3DV1 piece when one replaces it, else the old path (CR-256: restores call sites CR-232 broke).</summary>
        public static UnityEngine.Sprite LoadAny(string pathOrName)
        {
            string name = pathOrName.Substring(pathOrName.LastIndexOf('/') + 1);
            return Load(name) ?? UnityEngine.Resources.Load<UnityEngine.Sprite>(pathOrName.Contains("/") ? pathOrName : "UI/EmpireStatesKit/" + pathOrName);
        }

        public static UnityEngine.Sprite Load(string es) => es != null && Map.TryGetValue(es, out string p) ? UnityEngine.Resources.Load<UnityEngine.Sprite>("UI/Empire3DV1/pieces/" + p) : null;
    }
}
