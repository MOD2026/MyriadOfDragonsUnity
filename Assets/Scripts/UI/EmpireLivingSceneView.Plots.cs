using System.Collections.Generic;
using MyriadOfDragons.Empire;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-368: which fixed plot each unbuilt building stands on. Pure and deterministic (no clock, no random): the buildable mask cells are scanned in a fixed order and each kind takes the first anchor whose footprint is buildable,
    /// inside the grid and not overlapping any placed building or earlier plot.</summary>
    public static class EmpirePlotAssignment
    {
        /// <summary>The unbuilt kinds in the order they claim a plot.</summary>
        public static readonly string[] Order = { "Storage", "TrainingGrounds", "Quarry", "Academy", "Embassy", "TreeOfKnowledge", "Prison", "GuildHall" };

        public static Dictionary<string, Vector2Int> Assign(EmpireGrid grid, IDictionary<string, Vector2Int> placed, IEnumerable<string> kinds, System.Func<string, Vector2Int, bool> blocked = null)
        {
            var result = new Dictionary<string, Vector2Int>();
            if (grid == null) return result;
            var occupied = new List<RectInt>();
            if (placed != null) foreach (var kv in placed) occupied.Add(Grow(grid.Footprint(kv.Key, kv.Value)));
            var wanted = new HashSet<string>(kinds ?? new string[0]);
            foreach (string kind in Order)
            {
                if (!wanted.Contains(kind)) continue;
                for (int y = 0; y < grid.Rows; y++)
                    for (int x = 0; x < grid.Cols; x++)
                    {
                        RectInt fp = grid.Footprint(kind, new Vector2Int(x, y));
                        if (!grid.InGrid(fp) || !grid.IsBuildable(fp)) continue;
                        if (blocked != null && blocked(kind, new Vector2Int(x, y))) continue;      // CR-371: not under the HUD
                        bool clear = true;
                        foreach (RectInt o in occupied) if (EmpireGrid.Overlaps(Grow(fp), o)) { clear = false; break; }
                        if (!clear) continue;
                        result[kind] = new Vector2Int(x, y); occupied.Add(fp);
                        y = grid.Rows; break;      // placed: next kind
                    }
            }
            return result;
        }

        private static RectInt Grow(RectInt r) => r;      // no gap: the buildable plazas are small, and with a one-cell gap only two plots fit (measured offline); eight fit without it
    }

    public sealed partial class EmpireLivingSceneView
    {
        private RectTransform _plotMarkerLayer;
        private readonly Dictionary<string, bool> _lockedKinds = new Dictionary<string, bool>();
        private Text _lockedHint; private float _lockedHintUntil;

        /// <summary>CR-371: HUD hit areas at the default view (screen px, y down): the top bar and avatar, the left rail, the bottom action band, the quest bar and the BUILD button. A plot whose marker would sit under one at the default camera is skipped.</summary>
        private static readonly Rect[] HudRects =
        {
            new Rect(0f, 0f, 1920f, 170f), new Rect(0f, 0f, 260f, 560f), new Rect(520f, 830f, 860f, 250f), new Rect(0f, 940f, 620f, 140f), new Rect(1580f, 760f, 340f, 320f),
        };

        private bool UnderHud(string kind, Vector2Int anchor) => UnderHudScene(_baseGrid.FootprintCentre(kind, anchor));

        private bool UnderHudScene(Vector2 scenePx)
        {
            Vector2 c = ToLocal(scenePx), d = ToLocal(new Vector2(DefaultCenterFraction.x * LivingPaths.SceneW, DefaultCenterFraction.y * LivingPaths.SceneH));
            Vector2 v = (c - d) * ZDefault;      // viewport offset from the centre at the default zoom (y up)
            Vector2 screen = new Vector2(960f + v.x, 540f - v.y);
            foreach (Rect r in HudRects) { Rect e = new Rect(r.x - 60f, r.y - 60f, r.width + 120f, r.height + 120f); if (e.Contains(screen)) return true; }
            return false;
        }

        private void ShowLockedHint(string kind)
        {
            if (_lockedHint == null)
            {
                var go = new GameObject("LockedHint", typeof(RectTransform), typeof(Image)); go.transform.SetParent(_viewport, false);
                var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(640f, 70f); r.anchoredPosition = new Vector2(0f, -200f);
                go.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.1f, 0.85f); go.GetComponent<Image>().raycastTarget = false;
                var tg = new GameObject("Text", typeof(RectTransform), typeof(Text)); tg.transform.SetParent(go.transform, false);
                var tr = (RectTransform)tg.transform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
                _lockedHint = tg.GetComponent<Text>(); _lockedHint.alignment = TextAnchor.MiddleCenter; _lockedHint.fontSize = 26; _lockedHint.color = new Color(0.96f, 0.92f, 0.8f); _lockedHint.raycastTarget = false;
                _lockedHint.font = HomeArtBoundLayout.ButtonFont() != null ? HomeArtBoundLayout.ButtonFont() : MyriadOfDragons.UI.BodyFont.Regular();
            }
            _lockedHint.text = kind + " is locked. Raise your Castle level to unlock it.";
            _lockedHint.transform.parent.gameObject.SetActive(true); _lockedHintUntil = Time.unscaledTime + 2.5f;
        }
        public string DebugTagsForTests()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var kv in _plateUis)
            {
                string k = kv.Key; _baseSprites.TryGetValue(k, out Image im);
                sb.Append(k).Append(": built=").Append(_baseAnchors.ContainsKey(k)).Append(" sprite=").Append(im != null).Append(" tag=").Append(TagScene(k)).Append(" root=").Append(kv.Value.Root != null ? kv.Value.Root.anchoredPosition.ToString() : "null").Append(" active=").Append(kv.Value.Root != null && kv.Value.Root.gameObject.activeSelf);
                if (im != null) sb.Append(" spriteLocal=").Append(im.rectTransform.anchoredPosition);
                sb.Append("|");
            }
            return sb.ToString();
        }
        public bool LockedHintShownForTests => _lockedHint != null && _lockedHint.transform.parent.gameObject.activeSelf;
        public void SetLockedForTests(string kind, bool locked) { _lockedKinds[kind] = locked; }
        private readonly Dictionary<string, GameObject> _plotMarkers = new Dictionary<string, GameObject>();
        private float _plotRefreshTimer;
        public int PlotMarkerCountForTests => _plotMarkers.Count;

        /// <summary>CR-368: every building that is not on the map yet shows a small dim construction-site marker on its fixed plot (a soft shadow, a dim disc, a "+"); tapping it starts placing that building there.</summary>
        private void BuildPlotMarkers()
        {
            if (_baseGrid == null) return;
            if (!EmpireHomeStyle.LayeredPieces)      // CR-383: no plot rings, no "+" markers, no props: the build action is the BUILD icon only
            {
                foreach (var old in _plotMarkers) if (old.Value != null) DestroyImmediate(old.Value);
                _plotMarkers.Clear();
                BuildCityProps(null);
                return;
            }
            if (_plotMarkerLayer == null) _plotMarkerLayer = NewLayer("PlotMarkers");
            foreach (var kv in _plotMarkers) if (kv.Value != null) DestroyImmediate(kv.Value);
            _plotMarkers.Clear();
            var unbuilt = new List<string>();
            foreach (string kind in EmpirePlotAssignment.Order) if (!_baseAnchors.ContainsKey(kind)) unbuilt.Add(kind);
            Dictionary<string, Vector2Int> plots = EmpirePlotAssignment.Assign(_baseGrid, _baseAnchors, unbuilt, UnderHud);
            foreach (var kv in plots)
            {
                string kind = kv.Key; Vector2 centre = ToLocal(_baseGrid.FootprintCentre(kind, kv.Value));
                var go = new GameObject("PlotMarker_" + kind, typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(_plotMarkerLayer, false);
                var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(96f, 96f); rt.anchoredPosition = centre;
                Image shadow = go.GetComponent<Image>(); shadow.raycastTarget = true; shadow.preserveAspect = true;
                Sprite ring = EmpireSpriteLoader.Load("UI/EmpireStatesKit/ES_Medallion_Construction_Ring_Empty");      // CR-371: the painted construction medallion of the states kit, with a "+" over it
                if (ring != null) { shadow.sprite = ring; shadow.color = new Color(1f, 1f, 1f, 0.92f); }
                else
                {
                    shadow.sprite = ArcaneUiSprites.Disc(); shadow.color = new Color(0f, 0f, 0f, 0.35f);
                    var face = new GameObject("Face", typeof(RectTransform), typeof(Image)); face.transform.SetParent(go.transform, false);
                    var fr = (RectTransform)face.transform; fr.anchorMin = fr.anchorMax = new Vector2(0.5f, 0.5f); fr.sizeDelta = new Vector2(72f, 72f);
                    Image fi = face.GetComponent<Image>(); fi.sprite = ArcaneUiSprites.Disc(); fi.color = new Color(0.12f, 0.13f, 0.18f, 0.7f); fi.raycastTarget = false;
                }
                var plus = new GameObject("Plus", typeof(RectTransform), typeof(Text)); plus.transform.SetParent(go.transform, false);
                var pr = (RectTransform)plus.transform; pr.anchorMin = Vector2.zero; pr.anchorMax = Vector2.one; pr.offsetMin = pr.offsetMax = Vector2.zero;
                Text pt = plus.GetComponent<Text>(); pt.text = "+"; pt.fontSize = 48; pt.fontStyle = FontStyle.Bold; pt.alignment = TextAnchor.MiddleCenter; pt.color = new Color(0.95f, 0.8f, 0.4f, 0.9f); pt.raycastTarget = false;
                pt.font = HomeArtBoundLayout.ButtonFont() != null ? HomeArtBoundLayout.ButtonFont() : MyriadOfDragons.UI.BodyFont.Regular();
                Button b = go.GetComponent<Button>(); b.targetGraphic = shadow; b.transition = Selectable.Transition.None;
                Vector2Int anchor = kv.Value; string captured = kind;
                b.onClick.AddListener(() => { if (_lockedKinds.TryGetValue(captured, out bool lk) && lk) { ShowLockedHint(captured); return; } SetBuildMode(true); if (_build != null) _build.BeginPlacing(captured, anchor); });
                _plotMarkers[kind] = go;
            }
            BuildCityProps(plots);
        }

        // ---------------------------------------------------------------- CR-377: ready bubbles and timers over the buildings
        /// <summary>(building key, "collect" | "upgrade"): a tap on a ready bubble. The Empire presenter performs the real action (collect the finished project, or open the building's upgrade).</summary>
        public System.Action<string, string> OnBubbleTapped;

        private sealed class Bubble { public RectTransform Root; public Image Icon; public Text Time; public Button Btn; public string What; }
        private readonly Dictionary<string, Bubble> _bubbles = new Dictionary<string, Bubble>();

        private static Sprite KitIcon(params string[] names)
        {
            foreach (string n in names) { Sprite s = EmpireBasePlates3D.LoadAny(n); if (s != null) return s; }
            return null;
        }

        private Bubble EnsureBubble(string kind)
        {
            if (_bubbles.TryGetValue(kind, out Bubble have) && have.Root != null) return have;
            if (_badgeLayer == null) return null;
            var go = new GameObject("Bubble_" + kind, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(_badgeLayer, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(64f, 64f);
            Image disc = go.GetComponent<Image>(); disc.sprite = ArcaneUiSprites.Disc(); disc.color = new Color(0.03f, 0.05f, 0.1f, 0.55f); disc.raycastTarget = true;
            var ic = new GameObject("Icon", typeof(RectTransform), typeof(Image)); ic.transform.SetParent(go.transform, false);
            var ir = (RectTransform)ic.transform; ir.anchorMin = ir.anchorMax = ir.pivot = new Vector2(0.5f, 0.5f); ir.sizeDelta = new Vector2(46f, 46f);
            Image ii = ic.GetComponent<Image>(); ii.preserveAspect = true; ii.raycastTarget = false;
            var tg = new GameObject("Time", typeof(RectTransform), typeof(Text)); tg.transform.SetParent(go.transform, false);
            var tr = (RectTransform)tg.transform; tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0f); tr.pivot = new Vector2(0.5f, 1f); tr.sizeDelta = new Vector2(160f, 30f); tr.anchoredPosition = new Vector2(0f, -2f);
            Text tt = tg.GetComponent<Text>(); tt.font = HomeArtBoundLayout.CinzelBold() != null ? HomeArtBoundLayout.CinzelBold() : MyriadOfDragons.UI.BodyFont.Regular();
            tt.fontSize = 24; tt.fontStyle = FontStyle.Bold; tt.alignment = TextAnchor.UpperCenter; tt.color = new Color(1f, 0.92f, 0.7f); tt.raycastTarget = false; tt.horizontalOverflow = HorizontalWrapMode.Overflow;
            var sh = tg.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(2f, -2f);
            var b = new Bubble { Root = rt, Icon = ii, Time = tt, Btn = go.GetComponent<Button>() };
            b.Btn.targetGraphic = disc; b.Btn.transition = Selectable.Transition.None;
            string captured = kind; b.Btn.onClick.AddListener(() => { if (!string.IsNullOrEmpty(b.What)) OnBubbleTapped?.Invoke(captured, b.What); });
            go.SetActive(false);
            _bubbles[kind] = b; return b;
        }

        /// <summary>One small icon bubble over a BUILT building: the finished project (tap collects), an upgrade you can afford now (tap opens its upgrade), or a countdown with the builder icon while it is under construction. Existing painted icons only.</summary>
        private void ApplyBubble(string kind, EmpirePlateData d)
        {
            if (!EmpireHomeStyle.LayeredPieces)      // CR-383: no bubble discs over the buildings
            {
                if (_bubbles.TryGetValue(kind, out Bubble off) && off.Root != null) off.Root.gameObject.SetActive(false);
                return;
            }
            Bubble b = EnsureBubble(kind); if (b == null) return;
            string what = null, time = string.Empty; Sprite icon = null;
            if (_baseSprites.ContainsKey(kind))
                switch (d.State)
                {
                    case EmpireBuildingPlateState.ReadyToCollect: what = "collect"; icon = KitIcon("ES_MedallionIcon_CollectBox", "ES_CollectBadge_Exclaim"); break;
                    case EmpireBuildingPlateState.UpgradeAvailable: if (!d.Locked) { what = "upgrade"; icon = KitIcon("ES_MedallionIcon_UpgradeArrow_Red", "ES_Medallion_UpgradeAvailable_Ring_Empty"); } break;
                    case EmpireBuildingPlateState.Construction: icon = KitIcon("ES_MedallionIcon_Hammers", "ES_Medallion_Construction_Ring_Empty"); time = d.TimerText ?? string.Empty; break;
                }
            bool show = icon != null;
            b.Root.gameObject.SetActive(show); if (!show) return;
            b.What = what; b.Btn.interactable = what != null;
            b.Icon.sprite = icon; b.Icon.enabled = true;
            b.Time.text = time; b.Time.gameObject.SetActive(time.Length > 0);
        }

        /// <summary>Every frame: a bubble hangs over the top of its building, counter-scaled with the zoom, and bounces 4 px (no bounce under Reduced Motion).</summary>
        private void TickBubbles()
        {
            if (!_baseMode || _bubbles.Count == 0 || _baseGrid == null || _baseMap == null) return;
            float bounce = MotionPolicy.ReduceMotion ? 0f : 4f * Mathf.Sin(Time.unscaledTime * 5f);
            Vector3 inv = Vector3.one / Mathf.Max(0.01f, _scale);
            foreach (var kv in _bubbles)
            {
                Bubble b = kv.Value; if (b.Root == null || !b.Root.gameObject.activeSelf) continue;
                if (!_baseAnchors.TryGetValue(kv.Key, out Vector2Int a)) continue;
                Rect r = _baseMap.SpriteRect(_baseGrid, kv.Key, a);
                b.Root.anchoredPosition = ToLocal(new Vector2(r.center.x, r.yMin + r.height * 0.08f)) + new Vector2(0f, bounce);
                b.Root.localScale = inv;
            }
        }

        public bool BubbleShownForTests(string kind) => _bubbles.TryGetValue(kind, out Bubble b) && b.Root != null && b.Root.gameObject.activeSelf;
        public string BubbleWhatForTests(string kind) => _bubbles.TryGetValue(kind, out Bubble b) ? b.What : null;
        public string BubbleTimeForTests(string kind) => _bubbles.TryGetValue(kind, out Bubble b) && b.Time.gameObject.activeSelf ? b.Time.text : string.Empty;
        public void ApplyBubbleForTests(string kind, EmpirePlateData d) { ApplyBubble(kind, d); }
        public void PressBubbleForTests(string kind) { if (_bubbles.TryGetValue(kind, out Bubble b) && b.Btn != null) b.Btn.onClick.Invoke(); }

        // ---------------------------------------------------------------- CR-377: props between the plots (existing WorldMap3DV1 props and banner only)
        private readonly List<KeyValuePair<float, Transform>> _cityProps = new List<KeyValuePair<float, Transform>>();
        private readonly List<Vector2> _cityPropFeet = new List<Vector2>();
        private static readonly string[] PropNames = { "props/Tree_A", "props/Tree_Pine", "props/Tree_Autumn", "props/Rock_Small", "props/Campfire", "props/Tree_Pine", "props/Rock_Small", "buildings/Banner_Blue" };
        private static readonly float[] PropWidths = { 96f, 92f, 96f, 70f, 56f, 92f, 70f, 34f };
        public const int MaxCityProps = 14;
        public int CityPropCountForTests => _cityProps.Count;
        public IReadOnlyList<Vector2> CityPropFeetForTests => _cityPropFeet;
        public bool SceneUnderHudForTests(Vector2 scenePx) => UnderHudScene(scenePx);

        /// <summary>Trees, rocks, a campfire and banners on the free buildable cells: clear of every building (one cell margin), every plot and the HUD. Deterministic (no random), depth-sorted with the buildings and walkers.</summary>
        private void BuildCityProps(Dictionary<string, Vector2Int> plots)
        {
            foreach (var kv in _cityProps) if (kv.Value != null) DestroyImmediate(kv.Value.gameObject);
            _cityProps.Clear(); _cityPropFeet.Clear();
            if (!EmpireHomeStyle.LayeredPieces || _baseGrid == null || _walkerLayer == null) return;
            var blocked = new List<RectInt>();
            foreach (var kv in _baseAnchors) { RectInt f = _baseGrid.Footprint(kv.Key, kv.Value); blocked.Add(new RectInt(f.x - 1, f.y - 1, f.width + 2, f.height + 2)); }
            if (plots != null) foreach (var kv in plots) blocked.Add(_baseGrid.Footprint(kv.Key, kv.Value));
            for (int y = 0; y < _baseGrid.Rows && _cityProps.Count < MaxCityProps; y++)
                for (int x = 0; x < _baseGrid.Cols && _cityProps.Count < MaxCityProps; x++)
                {
                    int h = (x * 73856093) ^ (y * 19349663); h &= 0x7fffffff;
                    if (h % 5 != 0) continue;
                    var cell = new RectInt(x, y, 1, 1);
                    if (!_baseGrid.InGrid(cell) || !_baseGrid.IsBuildable(cell)) continue;
                    bool hit = false; foreach (RectInt bl in blocked) if (EmpireGrid.Overlaps(cell, bl)) { hit = true; break; }
                    if (hit) continue;
                    Rect px = _baseGrid.ScenePx(cell); Vector2 foot = new Vector2(px.center.x, px.yMax - 6f);
                    if (UnderHudScene(foot)) continue;
                    int pick = (h / 5) % PropNames.Length;
                    Sprite sp = Resources.Load<Sprite>("UI/WorldMap3DV1/" + PropNames[pick]); if (sp == null) continue;
                    var go = new GameObject("CityProp_" + x + "_" + y, typeof(RectTransform), typeof(Image)); go.transform.SetParent(_walkerLayer, false);
                    var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.06f);
                    float w = PropWidths[pick]; rt.sizeDelta = new Vector2(w, w * sp.rect.height / sp.rect.width); rt.anchoredPosition = ToLocal(foot);
                    Image im = go.GetComponent<Image>(); im.sprite = sp; im.raycastTarget = false; im.preserveAspect = true;
                    _cityProps.Add(new KeyValuePair<float, Transform>(foot.y, rt)); _cityPropFeet.Add(foot);
                }
        }

        /// <summary>CR-370: runs the walker simulation and draws it for <paramref name="seconds"/> of scene time (Update does not run in EditMode): the real walk-sheet frames on the real road graph. Returns how many walker images are shown.</summary>
        public int TickWalkersForTests(float seconds)
        {
            if (Sim == null) return 0;
            _window = VisibleWindow(0f);
            for (float t = 0f; t < seconds; t += 0.1f) { Sim.Update(0.1f); }
            Sim.EnsureVisible(VisibleWindow(0f), WalkersOnScreenMinNow, WalkersOnScreenMaxNow);
            DrawWalkers();
            return VisibleWalkerCountForTests;
        }
        public int VisibleWalkerCountForTests { get { int n = 0; if (_walkerImgs != null) foreach (Image im in _walkerImgs) if (im != null && im.enabled && im.sprite != null) n++; return n; } }

        // ---------------------------------------------------------------- CR-370: the three hexagon actions over a tapped building
        public bool HexActions = EmpireHomeStyle.LayeredPieces;      // CR-383: the hexagon menu is one of the layered pieces
        public System.Action<EmpireBuildingKind> OnBuildingEnter;
        private RectTransform _hexRoot; private LivingBuilding _hexFor; private float _hexUntil;
        public bool HexActionsShownForTests => _hexRoot != null && _hexRoot.gameObject.activeSelf;
        public Button HexButtonForTests(string name) => _hexRoot != null ? _hexRoot.Find(name)?.GetComponent<Button>() : null;

        private void ShowHexActions(LivingBuilding b, EmpireBuildingKind kind)
        {
            HideHexActions();
            _hexFor = b; _hexUntil = Time.unscaledTime + 8f;
            var root = new GameObject("HexActions", typeof(RectTransform)); root.transform.SetParent(_viewport, false);
            _hexRoot = (RectTransform)root.transform; _hexRoot.anchorMin = _hexRoot.anchorMax = _hexRoot.pivot = new Vector2(0.5f, 0.5f); _hexRoot.sizeDelta = Vector2.zero;
            string[] names = { "Hex_Info", "Hex_Upgrade", "Hex_Enter" }, labels = { "INFO", "UPGRADE", "ENTER" }, pieces = { "Badge_Hex_Compass", "Badge_Hex_Crystal", "Badge_Hex_Handshake" };
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject(names[i], typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(_hexRoot, false);
                var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(96f, 96f); rt.anchoredPosition = new Vector2((i - 1) * 116f, i == 1 ? 14f : 0f);
                Image im = go.GetComponent<Image>(); im.sprite = EmpireSpriteLoader.Load("UI/ActivitiesHub3DV1/pieces/" + pieces[i]); im.preserveAspect = true; im.raycastTarget = true;
                if (im.sprite == null) { im.sprite = ArcaneUiSprites.Disc(); im.color = new Color(0.12f, 0.3f, 0.68f, 0.95f); }
                Button btn = go.GetComponent<Button>(); btn.targetGraphic = im; btn.transition = Selectable.Transition.None;
                var lab = new GameObject("Label", typeof(RectTransform), typeof(Text)); lab.transform.SetParent(go.transform, false);
                var lr = (RectTransform)lab.transform; lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 0f); lr.pivot = new Vector2(0.5f, 1f); lr.sizeDelta = new Vector2(140f, 28f); lr.anchoredPosition = new Vector2(0f, -2f);
                Text t = lab.GetComponent<Text>(); t.text = labels[i]; t.fontSize = 22; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.color = new Color(0.96f, 0.92f, 0.8f); t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.font = HomeArtBoundLayout.ButtonFont() != null ? HomeArtBoundLayout.ButtonFont() : MyriadOfDragons.UI.BodyFont.Regular();
                var sh = lab.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(2f, -2f);
                int idx = i; EmpireBuildingKind k = kind;
                btn.onClick.AddListener(() => { HideHexActions(); if (idx == 2 && OnBuildingEnter != null) OnBuildingEnter(k); else OnBuildingTapped?.Invoke(k); });      // Info / Upgrade open the building's detail (its Upgrade button is there); Enter goes to the building's own screen when it has one
            }
            TickHexActions();
        }

        public void ShowHexActionsForTests(EmpireBuildingKind kind) { if (Paths.Buildings.TryGetValue(kind.ToString(), out LivingBuilding b)) ShowHexActions(b, kind); }

        private void HideHexActions() { if (_hexRoot != null) { if (Application.isPlaying) Destroy(_hexRoot.gameObject); else DestroyImmediate(_hexRoot.gameObject); _hexRoot = null; } _hexFor = null; }

        private void TickHexActions()
        {
            if (_hexRoot == null) return;
            if (Time.unscaledTime > _hexUntil || _hexFor == null || (_build != null && _build.Enabled)) { HideHexActions(); return; }
            Vector2 local = ToLocal(_hexFor.Badge);      // content-local of the building's badge, then to viewport space (the camera glides)
            Vector2 vs = _viewport.rect.size; if (vs.x < 1f) vs = new Vector2(1920f, 1080f);
            Vector2 basePos = _content.anchoredPosition + local * _scale;
            Vector2 pos = basePos + new Vector2(0f, 150f);
            if (pos.y > vs.y * 0.5f - 150f) pos = basePos + new Vector2(0f, -150f);      // no room above: below the building
            pos.x = Mathf.Clamp(pos.x, -vs.x * 0.5f + 220f, vs.x * 0.5f - 220f); pos.y = Mathf.Clamp(pos.y, -vs.y * 0.5f + 220f, vs.y * 0.5f - 150f);
            _hexRoot.anchoredPosition = pos;
        }

        public void RefreshPlotMarkersForTests() { BuildPlotMarkers(); }
        public bool HasBuildingSpriteForTests(string kind) => _baseSprites.TryGetValue(kind, out Image im) && im != null;
        public bool HasPlotMarkerForTests(string kind) => _plotMarkers.ContainsKey(kind) && _plotMarkers[kind] != null;
        public Button PlotMarkerButtonForTests(string kind) => _plotMarkers.TryGetValue(kind, out GameObject g) && g != null ? g.GetComponent<Button>() : null;

        /// <summary>CR-370: a building placed for the first time (from its plot marker through the existing build mode): its plot diamond, sprite, plate and tap polygon are created, then the marker goes.</summary>
        private void AddBaseBuilding(string kind, Vector2Int anchor)
        {
            if (_baseGrid == null || _baseMap == null) return;
            Transform plotLayer = _content != null ? _content.Find("Plots") : null;
            if (plotLayer != null && !_plots.ContainsKey(kind))
            {
                var pgo = new GameObject("Plot_" + kind, typeof(RectTransform), typeof(CanvasRenderer), typeof(EmpirePlotGraphic)); pgo.transform.SetParent(plotLayer, false);
                EmpirePlotGraphic pg = pgo.GetComponent<EmpirePlotGraphic>(); pg.raycastTarget = false; _plots[kind] = pg; PlacePlot(pg.rectTransform, kind, anchor);
            }
            int level = 1; try { if (System.Enum.TryParse(kind, out MyriadOfDragons.Empire.EmpireBuildingKind k)) level = Mathf.Max(1, MyriadOfDragons.Empire.EmpireBuildingLevels.LevelOf(MyriadOfDragons.Data.SaveManager.SaveData, k)); } catch (System.Exception) { }
            Sprite s = EmpireSpriteLoader.Load(_baseMap.SpriteResFor(kind, level));
            if (s != null && _walkerLayer != null)
            {
                Image im = NewImage(_walkerLayer, "BuildingSprite_" + kind, s, _baseMap.SpriteRect(_baseGrid, kind, anchor));
                im.raycastTarget = false; im.preserveAspect = false; _baseSprites[kind] = im;
                MotionKitScene.AttachBuilding(im, kind, level);
            }
            if (_badgeLayer != null && !_plateUis.ContainsKey(kind) && Paths.Buildings.TryGetValue(kind, out LivingBuilding lb))
            {
                Font f = HomeArtBoundLayout.CinzelBold() != null ? HomeArtBoundLayout.CinzelBold() : MyriadOfDragons.UI.BodyFont.Regular();
                EmpirePlateUi ui = EmpirePlateUi.Create(_badgeLayer, kind, f); ui.Root.anchoredPosition = ToLocal(lb.Badge);
                _plateUis[kind] = ui; _badges[kind] = new Badge { Root = ui.Root };
            }
            _plateDirty = true;
            BuildPlotMarkers();      // the marker of a placed building goes
        }

        /// <summary>Called from Update: re-derives the markers about once a second so a building that was just placed loses its marker.</summary>
        private void TickPlotMarkers()
        {
            if (_lockedHint != null && _lockedHint.transform.parent.gameObject.activeSelf && Time.unscaledTime > _lockedHintUntil) _lockedHint.transform.parent.gameObject.SetActive(false);
            if (!EmpireHomeStyle.LayeredPieces || !_baseMode || _plotMarkerLayer == null) return;
            _plotRefreshTimer -= Time.unscaledDeltaTime;
            if (_plotRefreshTimer > 0f) return;
            _plotRefreshTimer = 1f;
            bool changed = false;
            foreach (string kind in EmpirePlotAssignment.Order) if (_baseAnchors.ContainsKey(kind) == _plotMarkers.ContainsKey(kind)) { changed = true; break; }
            if (changed) BuildPlotMarkers();
        }

        /// <summary>CR-368: the city-wide light mood: a warm key from the upper left (a faint amber wash) and a 12 percent edge vignette, above the scene and below the chrome. No input.</summary>
        private void BuildCityMood()
        {
            if (!EmpireHomeStyle.LayeredPieces) return;      // CR-383: no wash or vignette layers over the scene
            RectTransform layer = NewLayer("CityMood");
            Image warm = new GameObject("WarmKey", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            warm.transform.SetParent(layer, false); warm.sprite = MotionKitScene.VignetteSprite(); warm.raycastTarget = false;
            var wr = warm.rectTransform; wr.anchorMin = Vector2.zero; wr.anchorMax = Vector2.one; wr.offsetMin = wr.offsetMax = Vector2.zero;
            warm.color = new Color(1f, 0.82f, 0.5f, 0.07f);
            Image vig = new GameObject("Vignette", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            vig.transform.SetParent(layer, false); vig.sprite = MotionKitScene.VignetteSprite(); vig.raycastTarget = false;
            var vr = vig.rectTransform; vr.anchorMin = Vector2.zero; vr.anchorMax = Vector2.one; vr.offsetMin = vr.offsetMax = Vector2.zero;
            vig.color = new Color(0f, 0f, 0f, 0.12f);
        }
    }
}
