using System.Threading;
using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.WorldMap
{
    /// <summary>CR-265 steps 3-6: the realm map screen: the isometric view, the Frontier Action pill, the tap panel (Panel_Detail from WorldMap3DV1 at x 1490..1900, y 60..940) for the selected cell,
    /// and the placement picker / relocation modal / march column added by later steps. All data comes through <see cref="IWorldMapGateway"/>.</summary>
    public sealed class WorldMapRealmScreen : MonoBehaviour
    {
        private const string K = "WorldMap3DV1", Fields = "UI/plate_text_fields_worldmap3dv1";
        private static readonly string[] SectorName = { "Grasslands", "Forest", "Frostlands", "Desert", "Ashlands", "Sea" };
        private static readonly Color Gold = Guild3D.Gold, Ivory = Guild3D.Ivory;

        public IWorldMapGateway Gateway;
        public WorldMapRealmView View;
        public WorldMapState State;
        private Transform _panel, _hud, _modal, _marches;
        public System.Action OnOverview;      // the minimap opens the 20-node static map
        public System.Action OnMissions, OnRankings;
        public System.Action OnBack;      // CC13 item 11: the screen's exit (Back button, HOME icon); the host returns to the Empire home
        public System.Action OnChat, OnGuild;     // CR-376: the chat feed and the Guild icon; null = the Home routes (the existing Chat and Guild screens)
        private RectTransform _root;

        public static WorldMapRealmScreen Build(Transform parent, IWorldMapGateway gateway, System.Action onBack = null)
        {
            var go = new GameObject("WorldMapRealmScreen", typeof(RectTransform), typeof(WorldMapRealmScreen));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var s = go.GetComponent<WorldMapRealmScreen>(); s.Gateway = gateway; s._root = rt; s.OnBack = onBack;      // CC13 item 11: set before Populate so the first HUD already carries the Back
            go.AddComponent<MyriadOfDragons.UI.CanvasFitSafeArea>();      // CR-923: the HUD pieces are inset (the frame centred, the safe area, 24 px on a phone); the map view below opts out
            LocaleFitScan.Attach(go, "WorldMap");      // CR-586: long-language texts on the realm map fit their boxes
            s.Populate();
            return s;
        }

        public bool OfflineForTests => _offlineHost != null;
        private GameObject _offlineHost;

        /// <summary>Reads the state and builds the map. When the server cannot be read the screen shows the neutral offline state with TRY AGAIN, which reads again and builds the map when the gateway is back.</summary>
        public bool Populate()
        {
            var s = this;
            var go = gameObject;
            if (_offlineHost != null) { DestroyImmediate(_offlineHost); _offlineHost = null; }
            Transform strayBack = transform.Find("Btn_Back"); if (strayBack != null) DestroyImmediate(strayBack.gameObject);
            var first = Gateway.GetStateAsync(CancellationToken.None).GetAwaiter().GetResult();
            if (first == null || !first.success || first.value == null)
            {
                _offlineHost = new GameObject("OfflineState", typeof(RectTransform)); _offlineHost.transform.SetParent(transform, false);
                Guild3D.PlaceTopLeft((RectTransform)_offlineHost.transform, 260f, 260f, 1400f, 600f);
                OfflineRetryState.Build((RectTransform)_offlineHost.transform, () => Populate());
                BuildBack(transform);      // CC13 item 11: the offline state is never a dead end
                return false;
            }
            s.State = first.value; s.SyncClock();
            if (s.View != null) DestroyImmediate(s.View.gameObject);
            s.View = WorldMapRealmView.Build(go.transform, Gateway, s.State.baseGx >= 0 ? s.State.baseGx : 50, s.State.baseGy >= 0 ? s.State.baseGy : 50);
            s.View.OnCellTapped = (gx, gy) => s.SelectCell(gx, gy);
            s.View.OnFollowChanged = () => s.BuildMarchColumn();      // CR-688: a drag switched FOLLOW off
            s.View.OnCompassTap = () => s.GoHome();      // CR-602 (P602): the compass recentres on the base
            s.View.transform.SetAsFirstSibling();      // CR-366: the map is the bottom layer; a rebuilt view must never sit above the HUD (HOME/Back) and take its clicks
            s.BuildHud();
            if (s.State.baseGx < 0) s.ShowPlacementPicker();      // first entry: pick one of three offered cells
            else { s.SelectQuiet(s.State.baseGx, s.State.baseGy); s.BuildMarchColumn(); }      // CR-376: the info popup appears only when a cell is tapped
            return true;
        }

        private Transform Fresh(string name, ref Transform slot)
        {
            if (slot != null) DestroyImmediate(slot.gameObject);
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(_root, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(1920f, 1080f); r.anchoredPosition = Vector2.zero;
            slot = go.transform; return slot;
        }

        private void BuildHud()
        {
            Transform h = Fresh("Hud", ref _hud);
            Canvas parentCanvas = GetComponentInParent<Canvas>();      // CR-366: the HUD (HOME, filters, minimap) has its own canvas, one order above the map's, so the map can never cover it
            if (parentCanvas != null && h.GetComponent<Canvas>() == null) { var hc = h.gameObject.AddComponent<Canvas>(); hc.overrideSorting = true; hc.sortingOrder = parentCanvas.sortingOrder + 1; h.gameObject.AddComponent<GraphicRaycaster>(); }
            Image pill = Guild3D.Piece(h, "ActionPill", K, "Plate_NodeName_Short", 720f, 104f, 440f, 64f); pill.sprite = null; pill.color = new Color(0.03f, 0.05f, 0.09f, 0.92f);
            Guild3D.Label(pill.transform, "Text", "FRONTIER ACTION  " + State.actionCurrent + " / " + State.actionCap, 0f, 0f, 440f, 64f, 24, Gold, true);      // CR-595 (13): 440 wide (was 520): it no longer reaches the caravan sprite at x 1245
            if (MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled)
                Guild3D.Label(h, "ClosedTestData", MyriadOfDragons.UI.StringTable.T("closedtest.data_tag", "CLOSED TEST DATA"), 48f, 104f, 260f, 30f, 18, Ivory, true);
            BuildTopTabs(h);
            BuildRegionBanner(h);
            BuildBack(h);
            BuildMinimap(h); BuildIconRow(h); BuildLegend(h); BuildChatFeed(h);      // CR-376 + MT-GAP-1: minimap, icon row, collapsible legend and a plain chat feed
        }

        // ---- CR-595 (P595) item 7: the region the camera is over, named on a Plate_NodeName_Long banner (26 px), live; left of the Frontier Action pill and clear of the base label (which sits over the map, not in the HUD)
        private Text _regionText, _coordText; private float _readoutIn;

        private void BuildRegionBanner(Transform h)
        {
            Image plate = Guild3D.Piece(h, "RegionBanner", K, "Plate_NodeName_Long", 232f, 100f, 400f, 89f);
            plate.raycastTarget = false;
            _regionText = Guild3D.Label(plate.transform, "Text", string.Empty, 44f, 18f, 312f, 53f, 26, Gold, true, TextAnchor.MiddleCenter);
            _regionText.resizeTextForBestFit = true; _regionText.resizeTextMinSize = 22; _regionText.resizeTextMaxSize = 26; _regionText.horizontalOverflow = HorizontalWrapMode.Wrap; _regionText.verticalOverflow = VerticalWrapMode.Truncate;
            UpdateReadout();
        }

        /// <summary>The cell under the camera centre, its sector name and the minimap caption "OVERVIEW  X n  Y n". Cheap: a cache lookup only (never a gateway call).</summary>
        private void UpdateReadout()
        {
            if (View == null || View.Camera == null) return;
            var c = WorldMapMath.FromPlane(View.Camera.CentreX, View.Camera.CentreY);
            int gx = Mathf.Clamp(c.gx, 0, WorldMapMath.ZoneCells - 1), gy = Mathf.Clamp(c.gy, 0, WorldMapMath.ZoneCells - 1);
            int sector = -1; if (View.Cache != null && View.Cache.TryCell(gx, gy, out WorldMapCell cell)) sector = cell.sector;
            if (_regionText != null) _regionText.text = sector >= 0 ? MyriadOfDragons.UI.StringTable.T("worldmap.sector_" + sector, SectorName[Mathf.Clamp(sector, 0, 5)]).ToUpperInvariant() : MyriadOfDragons.UI.StringTable.T("worldmap.sector_unknown", "THE REALM");
            if (_coordText != null)
            {
                string cap = MyriadOfDragons.UI.StringTable.T("worldmap.overview", "OVERVIEW") + "   X " + gx + "   Y " + gy;
                if (LocaleFit.Overflows(cap, 18, 300f)) cap = "X " + gx + "   Y " + gy;      // CR-739 (P739): a long translation of OVERVIEW would not fit the 320 px caption at 18 px: the coordinates stay, the word goes
                _coordText.text = cap;
            }
        }

        /// <summary>CC13 item 11: the visible Back at the top left (56 px, the shared Back look). Named Btn_Back so the Esc / Android Back router finds it too. Absent when the host gave no exit.</summary>
        private void BuildBack(Transform parent)
        {
            Transform old = parent.Find("Btn_Back"); if (old != null) DestroyImmediate(old.gameObject);
            if (OnBack == null) return;
            Button b = UiBackButton.Create(parent, () => OnBack(), "Btn_Back");
            // CR-603: the shared Back at its shared rect (48,32,160x96); it was a 56 px button at (24,24)
        }

        private void BuildTopTabs(Transform h)
        {
            string[] labels = { "MISSIONS", "WORLD MAP", "RANKINGS" };
            const float w = 276f, gap = 16f, y = 28f;      // CR-622: Plate_Wide_Title is 1221 x 239 (5.1:1): 276 x 54
            float x0 = 960f - (3f * w + 2f * gap) * 0.5f;
            for (int i = 0; i < labels.Length; i++)
            {
                float x = x0 + i * (w + gap);
                Image tab = Guild3D.Piece(h, "Tab_" + labels[i], K, "Plate_Wide_Title", x, y, w, 56f, true);
                Slice3(tab, 56f, 130f);
                tab.color = i == 1 ? Color.white : new Color(0.68f, 0.72f, 0.78f, 0.92f);
                Guild3D.Label(tab.transform, "Text", labels[i], 12f, 8f, w - 24f, 38f, 20, i == 1 ? Gold : Ivory, true, TextAnchor.MiddleCenter);
                Button button = tab.gameObject.GetComponent<Button>() ?? tab.gameObject.AddComponent<Button>();
                button.targetGraphic = tab; TouchTarget.Expand(tab);      // CR-658: 88 px hit area (the tab keeps its 56 px plate)
                int tabIndex = i;
                button.onClick.AddListener(() =>
                {
                    if (tabIndex == 0) OnMissions?.Invoke();
                    else if (tabIndex == 2) OnRankings?.Invoke();
                });
            }
        }

        // ---- CR-376: the frameless round icon row (bottom right), the layers popup, the coordinates popup and the chat feed
        private bool _layersOpen, _searchOpen, _legendOpen;      // CR-586 (P586): the legend starts collapsed to its header (it covered about 8 percent of the map); the + toggle opens it

        private void GoHome() { if (State.baseGx >= 0) { View.Camera.CentreOnCell(State.baseGx, State.baseGy); View.Redraw(); BuildHud(); } }

        /// <summary>Centres the camera on a cell (clamped to the realm); the coordinates popup's GO.</summary>
        public void GoToCell(int gx, int gy)
        {
            gx = Mathf.Clamp(gx, 0, WorldMapMath.ZoneCells - 1); gy = Mathf.Clamp(gy, 0, WorldMapMath.ZoneCells - 1);
            View.Camera.CentreOnCell(gx, gy); _searchOpen = false; View.Redraw(); BuildHud();
        }

        private void BuildIconRow(Transform h)
        {
            const float S = 72f, Gap = 26f, Y = 836f;      /* CR-1508: 34 px higher (was 870): the HOME / LAYERS / SEARCH / GUILD labels no longer reach the REALM MAP chip below */
            float x0 = 1890f - 4f * S - 3f * Gap;
            string[] names = { "Btn_Home", "Btn_Layers", "Btn_Search", "Btn_Guild" }, labels = { "HOME", "LAYERS", "SEARCH", "GUILD" }, pieces = { null, "Badge_Hex_Crystal", "Badge_Hex_Compass", "Badge_Hex_Handshake" };
            for (int i = 0; i < 4; i++)
            {
                float x = x0 + i * (S + Gap); int idx = i;
                var go = new GameObject(names[i], typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(h, false);
                Guild3D.PlaceTopLeft((RectTransform)go.transform, x, Y, S, S);
                if (i == 3 && !MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Guild)) go.SetActive(false);      // CR-424: no Guild button while Guild is off
                Image im = go.GetComponent<Image>(); im.preserveAspect = true; im.raycastTarget = true;
                im.sprite = i == 0 ? View.MarkerPicture(CellOccupancy.Own) : EmpireSpriteLoader.Load("UI/ActivitiesHub3DV1/pieces/" + pieces[i]);
                if (im.sprite == null) { im.sprite = ArcaneUiSprites.Disc(); im.color = new Color(0.12f, 0.3f, 0.68f, 0.9f); }
                Button b = go.GetComponent<Button>(); b.targetGraphic = im; b.transition = Selectable.Transition.None;
                TouchTarget.Expand(im);      // CR-586: the 72 px icons get an 88 px hit area
                b.onClick.AddListener(() =>
                {
                    if (idx == 0) { if (OnBack != null) OnBack(); else GoHome(); }      // CC13 item 11: HOME leaves to the Empire home (the camera recentre stays the fallback when the screen has no exit)
                    else if (idx == 1) { _layersOpen = !_layersOpen; _searchOpen = false; BuildHud(); }
                    else if (idx == 2) { _searchOpen = !_searchOpen; _layersOpen = false; BuildHud(); }
                    else { if (OnGuild != null) OnGuild(); else EmpireHomeRoutes.Invoke(HomeArtBoundLayout.Guild.Name); }
                });
                Text label = PlateLabel.Add(go.transform, "Label", labels[i], 18, Ivory, TextAnchor.MiddleCenter, -0.30f, 1.02f, 1.30f, 1.42f, true, 18);      // CR-586: the label under the icon (it sat inside the icon's bottom edge at 16-18 px)
                label.name = names[i] + "_Label";
                label.resizeTextForBestFit = true; label.resizeTextMinSize = 16; label.resizeTextMaxSize = 18; label.horizontalOverflow = HorizontalWrapMode.Overflow; label.verticalOverflow = VerticalWrapMode.Overflow;
            }
            if (_layersOpen) BuildLayersPopup(h);
            if (_searchOpen) BuildSearchPopup(h);
        }

        private void BuildLayersPopup(Transform h)
        {
            string[] names = { "EXPLORE", "MISSIONS", "CARGO", "BASE", MyriadOfDragons.UI.StringTable.T("worldmap.march_path", "MARCH PATH"), MyriadOfDragons.UI.StringTable.T("worldmap.borders", "BORDERS") }; int[] bits = { WorldMapRealmView.LayerExplore, WorldMapRealmView.LayerMissions, WorldMapRealmView.LayerCargo, WorldMapRealmView.LayerBase, 0, -1 };      // CR-1077: the sixth row (bit -1) is the BORDERS toggle      // CR-1042: the fifth row (bit 0) is the March Path toggle
            const float W = 270f, H = W * 121f / 389f; float x = 1890f - W;
            for (int i = 0; i < 6; i++)
            {
                int bit = bits[i]; bool on = bit == 0 ? View.ShowRoutes : bit == -1 ? View.ShowBorders : (View.Layers & bit) != 0; float y = 940f - (6 - i) * (H + 4f);
                string piece = on ? "Layer_Toggle_On" : "Layer_Toggle_Off";
                Image row = Guild3D.Piece(h, "Filter_" + names[i], K, piece, x, y, W, H, true);
                PlateField tw = PlateTextField.Load(piece, "text_window", Fields);
                Text lt = Guild3D.Label(row.transform, "Text", names[i], tw.x0 * W, tw.y0 * H, (tw.x1 - tw.x0) * W, (tw.y1 - tw.y0) * H, 22, on ? Gold : Ivory, true); lt.resizeTextForBestFit = true; lt.resizeTextMinSize = 16; lt.resizeTextMaxSize = 22;
                TouchTarget.Expand(row);      // CR-720: the 84 px layer rows reach 88
                row.gameObject.AddComponent<Button>().onClick.AddListener(() => { if (bit == 0) View.ShowRoutes = !View.ShowRoutes; else if (bit == -1) { View.ShowBorders = !View.ShowBorders; Debug.Log("[MAPBORDER] toggle=" + (View.ShowBorders ? "on" : "off")); } else View.Layers ^= bit; Debug.Log("[MAPFILTER] state=" + WorldMapMarchVisuals.FilterState(View.Layers, View.ShowRoutes)); View.Redraw(); BuildHud(); });
            }
        }

        private void BuildSearchPopup(Transform h)
        {
            KitPanel(h, "SearchBox", 1370f, 690f, 520f, 220f);
            Text searchTitle = Guild3D.Label(h, "SearchTitle", "GO TO COORDINATES", 1390f, 700f, 480f, 36f, 24, Gold, true);
            PlateLabel.Fit(searchTitle, 24, 18);
            InputField fx = MakeInput(h, "Input_X", 1400f, 752f, 150f, 56f, "X"), fy = MakeInput(h, "Input_Y", 1570f, 752f, 150f, 56f, "Y");
            float bw = 140f, bh = bw * 195f / 532f;
            Button go = Guild3D.PieceButton(h, "Btn_GoTo", K, "Button_Expand_Normal", 1740f, 752f + (56f - bh) * 0.5f, bw, bh, () =>
            {
                int.TryParse(fx.text, out int gx); int.TryParse(fy.text, out int gy); GoToCell(gx, gy);
            });
            Guild3D.Label(go.transform, "Text", "GO", 0f, 0f, bw, bh, 22, Ivory, true);
        }

        private void BuildLegend(Transform h)
        {
            const float X = 24f, Y = 610f, W = 540f, HeaderH = 56f;
            Image header = Guild3D.Piece(h, "LegendHeader", K, "Plate_Wide_Title", X, Y, W, HeaderH, true);
            Slice3(header, HeaderH, 130f);      // CR-624: Plate_Wide_Title is 1221 x 239 (5.1:1): a 540 x 56 header is a 3-slice (its end caps keep their ratio), no longer stretched 2x
            Button toggle = header.gameObject.GetComponent<Button>() ?? header.gameObject.AddComponent<Button>();
            toggle.targetGraphic = header; TouchTarget.Expand(header);      // CR-658
            toggle.onClick.AddListener(() => { _legendOpen = !_legendOpen; BuildHud(); });
            Guild3D.Label(header.transform, "Title", "MAP LEGEND", 44f, 4f, W - 110f, HeaderH - 8f, 22, Gold, true, TextAnchor.MiddleLeft);
            Guild3D.Label(header.transform, "Toggle", _legendOpen ? "−" : "+", W - 50f, 4f, 36f, HeaderH - 8f, 26, Ivory, true);
            if (!_legendOpen) return;

            const float BodyY = Y + HeaderH + 4f, BodyH = 250f;
            KitPanel(h, "LegendBody", X, BodyY, W, BodyH);
            // CR-1042 (P1042, BS-21 change 4): each entry is an icon AND a colour chip AND a word (never colour alone); the icons are the map's own pieces
            for (int li = 0; li < WorldMapMarchVisuals.Legend.Length; li++)
            {
                WorldMapMarchVisuals.LegendEntry e = WorldMapMarchVisuals.Legend[li];
                float lx = X + 18f + (li % 2) * 260f, ly = BodyY + 14f + (li / 2) * 58f;
                Image chip = Guild3D.Piece(h, "LegendChip_" + li, K, "Plate_NodeName_Short", lx, ly + 18f, 14f, 22f); chip.sprite = ArcaneUiSprites.Disc(); chip.color = e.Colour; chip.raycastTarget = false;
                var ig = new GameObject("LegendIcon_" + li, typeof(RectTransform), typeof(Image)); ig.transform.SetParent(h, false); Guild3D.PlaceTopLeft((RectTransform)ig.transform, lx + 22f, ly + 6f, 46f, 46f);
                Image icon = ig.GetComponent<Image>(); icon.sprite = View.WorldPiece(e.Piece); icon.preserveAspect = true; icon.raycastTarget = false; icon.enabled = icon.sprite != null;
                Text lab = Guild3D.Label(h, "LegendLabel_" + li, MyriadOfDragons.UI.StringTable.T(e.Key, e.Label), lx + 74f, ly + 8f, 176f, 42f, 20, Ivory, true, TextAnchor.MiddleLeft);
                lab.resizeTextForBestFit = true; lab.resizeTextMinSize = 18; lab.resizeTextMaxSize = 20; lab.horizontalOverflow = HorizontalWrapMode.Wrap; lab.verticalOverflow = VerticalWrapMode.Overflow;
            }
            BorderKeyRow(h, X + 18f, BodyY + 14f + 3 * 58f);      // CR-1077: the territory line is now the border key (icon + line style + colour + word)
        }

        /// <summary>CR-1077: the border key: three entries, each a base icon, a line sample in the border's own style (solid / dashed / dotted) and a word: never colour alone.</summary>
        private void BorderKeyRow(Transform h, float x, float y)
        {
            WorldMapTerritory.Kind[] kinds = { WorldMapTerritory.Kind.Own, WorldMapTerritory.Kind.Ally, WorldMapTerritory.Kind.Enemy };
            string[] pieces = { "Marker_Base_Own", "Marker_Base_Ally", "Marker_Raider" }, keys = { "worldmap.border_own", "worldmap.border_ally", "worldmap.border_enemy" }, fallbacks = { "YOURS", "ALLY", "ENEMY" };
            for (int i = 0; i < 3; i++)
            {
                float bx = x + i * 170f; Color col = WorldMapTerritory.ColourOf(kinds[i]);
                var ig = new GameObject("BorderIcon_" + i, typeof(RectTransform), typeof(Image)); ig.transform.SetParent(h, false); Guild3D.PlaceTopLeft((RectTransform)ig.transform, bx, y + 2f, 30f, 30f);
                Image icon = ig.GetComponent<Image>(); icon.sprite = View.WorldPiece(pieces[i]); icon.preserveAspect = true; icon.raycastTarget = false; icon.enabled = icon.sprite != null;
                void Bar(string n, float ox, float w, float hgt) { var g = new GameObject(n, typeof(RectTransform), typeof(Image)); g.transform.SetParent(h, false); Guild3D.PlaceTopLeft((RectTransform)g.transform, bx + 34f + ox, y + 15f - hgt * 0.5f, w, hgt); Image im = g.GetComponent<Image>(); im.color = col; im.raycastTarget = false; }
                if (i == 0) Bar("BorderLine_" + i, 0f, 36f, 5f); else if (i == 1) { Bar("BorderLine_" + i + "a", 0f, 15f, 5f); Bar("BorderLine_" + i + "b", 21f, 15f, 5f); } else { Bar("BorderLine_" + i + "a", 4f, 7f, 7f); Bar("BorderLine_" + i + "b", 25f, 7f, 7f); }
                Text lab = Guild3D.Label(h, "BorderLabel_" + i, MyriadOfDragons.UI.StringTable.T(keys[i], fallbacks[i]), bx + 76f, y, 84f, 34f, 18, Ivory, true, TextAnchor.MiddleLeft);
                lab.resizeTextForBestFit = true; lab.resizeTextMinSize = 18; lab.resizeTextMaxSize = 20; lab.horizontalOverflow = HorizontalWrapMode.Overflow; lab.verticalOverflow = VerticalWrapMode.Overflow;
            }
        }

        private static void LegendRow(Transform parent, string name, string heading, string detail, float x, float y, Color swatch)
        {
            Image dot = Guild3D.Piece(parent, "Legend" + name + "Dot", K, "Plate_NodeName_Short", x, y + 7f, 22f, 22f);
            dot.sprite = ArcaneUiSprites.Disc(); dot.color = swatch; dot.raycastTarget = false;
            Text entry = Guild3D.Label(parent, "Legend" + name + "Entry", heading + "  " + detail, x + 34f, y, 470f, 34f, 18, Ivory, true, TextAnchor.MiddleLeft);
            entry.resizeTextForBestFit = true; entry.resizeTextMinSize = 18; entry.resizeTextMaxSize = 20; entry.horizontalOverflow = HorizontalWrapMode.Overflow; entry.verticalOverflow = VerticalWrapMode.Overflow;
        }

        private static InputField MakeInput(Transform parent, string name, float x, float y, float w, float hgt, string hint)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(InputField)); go.transform.SetParent(parent, false);
            Guild3D.PlaceTopLeft((RectTransform)go.transform, x, y, w, hgt);
            go.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.1f, 0.9f);
            Font f = MyriadOfDragons.UI.BodyFont.Regular();
            Text Make(string n, string content, Color c, FontStyle fs)
            {
                var t = new GameObject(n, typeof(RectTransform), typeof(Text)); t.transform.SetParent(go.transform, false);
                var r = (RectTransform)t.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(10f, 4f); r.offsetMax = new Vector2(-10f, -4f);
                Text tx = t.GetComponent<Text>(); tx.font = f; tx.fontSize = 26; tx.fontStyle = fs; tx.alignment = TextAnchor.MiddleLeft; tx.color = c; tx.supportRichText = false; tx.text = content; tx.raycastTarget = false;
                return tx;
            }
            Text txt = Make("Text", string.Empty, Color.white, FontStyle.Bold), ph = Make("Placeholder", hint, new Color(1f, 1f, 1f, 0.4f), FontStyle.Italic);
            InputField fld = go.GetComponent<InputField>(); fld.textComponent = txt; fld.placeholder = ph; fld.contentType = InputField.ContentType.IntegerNumber; fld.characterLimit = 3;
            return fld;
        }

        /// <summary>CR-376: the last three guild / world chat lines at the bottom left as plain shadowed text (no box), read from the chat client's own cache: no server call here. A tap opens the Chat screen.</summary>
        private void BuildChatFeed(Transform h)
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Chat) || !MyriadOfDragons.UI.AgeGate.SocialAllowed) return;      // MT-143: no chat feed, plate or tap area while Chat is off (the Home ticker follows the same rule)
            // CC13 item 11: ONE line (the newest) on a dark pill; the old three lines over the Plate_NodeName_Long banner overlapped and were unreadable
            string[] lines = ChatLineCache.Latest(1);
            const float X = 464f, W = 640f, PH = 56f, Y = 968f;      /* CR-1508 (P1508 item 2): X 464 (was 32): the layer toggle and the three march rings stand at x 77-437 on this row and the pill covered them */      // CR-595 (14): 640 wide (was 560)      // 56 px touch target inside the 48 px bottom safe inset and clear of the icon row
            string line = lines.Length > 0 ? lines[0].Replace('\n', ' ') : "CHAT";
            line = FitChatLine(line, W - 32f);      // CR-595 (14): cut by the width model so the one line ends inside its plate with an ellipsis
            var hit = new GameObject("ChatFeedHit", typeof(RectTransform), typeof(Image), typeof(Button)); hit.transform.SetParent(h, false);
            Guild3D.PlaceTopLeft((RectTransform)hit.transform, X, Y, W, PH);
            Image hi = hit.GetComponent<Image>(); hi.color = new Color(0.03f, 0.05f, 0.09f, 0.82f); hi.raycastTarget = true;
            Button hb = hit.GetComponent<Button>(); hb.targetGraphic = hi; hb.transition = Selectable.Transition.None; TouchTarget.Expand(hi);      // CR-658
            hb.onClick.AddListener(() => { if (OnChat != null) OnChat(); else EmpireHomeRoutes.Invoke(HomeArtBoundLayout.Chat.Name); });
            Text lt = Guild3D.Label(hit.transform, "ChatLine", line, 16f, 0f, W - 32f, PH, 22, lines.Length == 0 ? new Color(Ivory.r, Ivory.g, Ivory.b, 0.6f) : Ivory, false, TextAnchor.MiddleLeft);
            lt.horizontalOverflow = HorizontalWrapMode.Overflow; lt.verticalOverflow = VerticalWrapMode.Overflow;
        }

        /// <summary>The chat line cut (with an ellipsis) to the longest prefix whose estimated width at 22 px fits <paramref name="width"/>; short lines are unchanged.</summary>
        private static string FitChatLine(string line, float width)
        {
            if (string.IsNullOrEmpty(line) || !LocaleFit.Overflows(line, 22, width)) return line;
            int n = line.Length;
            while (n > 4 && LocaleFit.Overflows(line.Substring(0, n) + "…", 22, width)) n--;
            return line.Substring(0, n).TrimEnd() + "…";
        }

        private void BuildMinimap(Transform h)
        {
            const float X = 1410f, Y = 24f, W = 320f, H = 180f;      // CR-595: 320 x 180 (was 240 x 135), right of the Rankings tab (ends x 1390) and left of the compass (x 1740+)
            Image rim = Guild3D.Piece(h, "MinimapRim", K, "Plate_Wide_Title", X - 5f, Y - 5f, W + 10f, H + 10f); rim.sprite = null; rim.color = new Color(0.9f, 0.75f, 0.35f, 1f);
            Image map = Guild3D.Piece(h, "Minimap", K, "Backdrop_World_Clean", X, Y, W, H, true);
            WorldMapDot[] dots = null; var ov = Gateway.GetOverviewAsync(CancellationToken.None).GetAwaiter().GetResult(); if (ov != null && ov.success && ov.value != null) dots = ov.value.dots;      // CR-370: the dots come from the overview call
            Texture2D mm = WorldMapRealmView.MakeMinimapTexture(View.Cache, dots); map.sprite = Sprite.Create(mm, new Rect(0, 0, mm.width, mm.height), new Vector2(0.5f, 0.5f), 100f); map.preserveAspect = false; map.color = Color.white;      // CR-358: a flat painted minimap from the same ground
            map.gameObject.AddComponent<Button>().onClick.AddListener(() => OnOverview?.Invoke());
            var c = WorldMapMath.FromPlane(View.Camera.CentreX, View.Camera.CentreY);
            float fx = Mathf.Clamp01(c.gx / (float)WorldMapMath.ZoneCells), fy = Mathf.Clamp01(c.gy / (float)WorldMapMath.ZoneCells);
            float vw = Mathf.Clamp(W * 0.2f / View.Camera.Zoom, 24f, W), vh = Mathf.Clamp(vw * 0.56f, 14f, H);
            float vx = Mathf.Clamp(X + fx * W - vw * 0.5f, X, X + W - vw), vy = Mathf.Clamp(Y + fy * H - vh * 0.5f, Y, Y + H - vh);
            Color gold = new Color(1f, 0.85f, 0.3f, 1f);      // the viewport: a 2 px gold outline
            foreach (Rect e in new[] { new Rect(vx, vy, vw, 2f), new Rect(vx, vy + vh - 2f, vw, 2f), new Rect(vx, vy, 2f, vh), new Rect(vx + vw - 2f, vy, 2f, vh) })
            { Image ln = Guild3D.Piece(h, "ViewportEdge", K, "Plate_Wide_Title", e.x, e.y, e.width, e.height); ln.sprite = null; ln.color = gold; ln.raycastTarget = false; }
            Image cp = Guild3D.Piece(h, "MinimapCapPlate", K, "Plate_Wide_Title", X, Y + H + 6f, W, 34f); cp.sprite = null; cp.color = new Color(0.03f, 0.05f, 0.09f, 0.92f);
            _coordText = Guild3D.Label(h, "MinimapCap", "OVERVIEW", X, Y + H + 6f, W, 34f, 20, Ivory, true);      // CR-595: the caption carries the live X / Y of the camera centre
            _coordText.resizeTextForBestFit = true; _coordText.resizeTextMinSize = 18; _coordText.resizeTextMaxSize = 20; _coordText.horizontalOverflow = HorizontalWrapMode.Overflow; UpdateReadout();
        }

        public void SelectCell(int gx, int gy)
        {
            View.SelectedGx = gx; View.SelectedGy = gy;
            WorldMapTile t = Gateway.GetTileAsync(WorldMapMath.LocationId(gx, gy), CancellationToken.None).GetAwaiter().GetResult().value;
            BuildPanel(t);
        }

        private float _popX = 1530f, _popY = 232f, _popH = 800f;

        /// <summary>Closes the info popup (a tap outside it) and clears the selection.</summary>
        public void ClosePanel()
        {
            if (_panel != null) { DestroyImmediate(_panel.gameObject); _panel = null; }
            View.SelectedGx = View.SelectedGy = -1; View.Redraw();
            if (State != null) BuildMarchColumn();      // CR-602 (P602): the march stack comes back when the tap panel closes
        }

        /// <summary>CR-602: the tap panel (360 wide, at _popX / _popY) and the march stack (x 1636 to 1856, y 250 to 710) share the right side; while they would overlap the stack is not drawn.</summary>
        private bool PanelOverlapsMarchStack() => _panel != null && new Rect(_popX, _popY, 360f, _popH).Overlaps(new Rect(1606f, 250f, 250f, 92f * 5f));
        public bool PanelOpenForTests => _panel != null;

        /// <summary>The selection without the popup (entering the screen, after a placement or a relocation).</summary>
        private void SelectQuiet(int gx, int gy) { View.SelectedGx = gx; View.SelectedGy = gy; }

        private void BuildPanel(WorldMapTile t)
        {
            Transform p = Fresh("TapPanel", ref _panel);
            // CR-376: not an always-open side panel: a small popup next to the tapped cell; a tap anywhere else closes it
            const float W = 360f;
            float ph = W * 635f / 562f, bhAct = 300f * 195f / 532f;
            int nAct = t.actions != null ? t.actions.Length : 0;
            float H = ph + 14f + nAct * (bhAct + 8f) + (t.occupancy == CellOccupancy.Own ? 90f : 14f);
            var cellPl = WorldMapMath.ToPlane(t.gx, t.gy); Vector2 sp = View.Camera.ToScreen(cellPl.x, cellPl.y);
            float cx = 960f + sp.x, cy = 540f + sp.y;
            float X = cx + 80f + W > 1856f ? cx - 80f - W : cx + 80f; X = Mathf.Clamp(X, 64f, 1856f - W);      // CR-720 (P720): inside the safe area (64 px left and right; it ran to x 1896)
            float Y = Mathf.Clamp(cy - ph * 0.5f, 120f, Mathf.Max(120f, 1032f - H));      // bottom safe margin 48 (it ran to y 1060)
            _popX = X; _popY = Y; _popH = H;
            BuildMarchColumn();      // CR-602 (P602): the march stack collapses while the panel would cover it
            Image blocker = Guild3D.Piece(p, "Blocker", K, "Plate_Wide_Title", 0f, 0f, 1920f, 1080f); blocker.sprite = null; blocker.color = new Color(0f, 0f, 0f, 0f); blocker.raycastTarget = true;
            blocker.gameObject.AddComponent<Button>().onClick.AddListener(ClosePanel);
            KitPanel(p, "Back", X, Y, W, H);
            PlateField hf = PlateTextField.Load("Panel_Detail", "header_art", Fields);
            Rect hr = new Rect(X + hf.x0 * W, Y + hf.y0 * ph, (hf.x1 - hf.x0) * W, (hf.y1 - hf.y0) * ph);
            Sprite pic = View.MarkerPicture(t.occupancy) ?? View.TerrainPicture(t.sector);      // bases show their marker art, open ground its terrain
            Guild3D.Piece(p, "Panel", K, "Panel_Detail", X, Y, W, ph);
            if (pic != null) { Image pi = Guild3D.Piece(p, "HeaderPicture", K, "Plate_Wide_Title", hr.x, hr.y, hr.width, hr.height); pi.sprite = pic; pi.preserveAspect = true; pi.color = Color.white; }
            PlateField tf = PlateTextField.Load("Panel_Detail", "title", Fields), r1 = PlateTextField.Load("Panel_Detail", "row_1", Fields), r2 = PlateTextField.Load("Panel_Detail", "row_2", Fields), r3 = PlateTextField.Load("Panel_Detail", "row_3", Fields);
            Rect R(PlateField f) => new Rect(X + f.x0 * W, Y + f.y0 * ph, (f.x1 - f.x0) * W, (f.y1 - f.y0) * ph);
            string title = t.occupancy == CellOccupancy.Own ? "YOUR BASE" : t.occupancy == CellOccupancy.Empty ? "OPEN GROUND" : t.occupancy == CellOccupancy.Ally ? "ALLIED BASE" : t.occupancy == CellOccupancy.Guild ? "GUILD BASE" : "PLAYER BASE";
            View.Cache.TryCell(t.gx, t.gy, out WorldMapCell cell);
            const float In = 16f;      // keep text off the frame edge
            Rect a = R(tf); Text tt = Guild3D.Label(p, "Title", title, a.x + In, a.y, a.width - In, a.height, 24, Gold, true, TextAnchor.MiddleLeft); tt.resizeTextForBestFit = true; tt.resizeTextMinSize = 16; tt.resizeTextMaxSize = 24;
            a = R(r1); Guild3D.Label(p, "Terrain", SectorName[Mathf.Clamp(t.sector, 0, 5)], a.x + In, a.y, a.width - In, a.height, 22, Ivory, false, TextAnchor.MiddleLeft);
            a = R(r2); Guild3D.Label(p, "Territory", cell != null && cell.enclave ? "Guild enclave territory" : "Outside any enclave", a.x + In, a.y, a.width - In, a.height, 22, Ivory, false, TextAnchor.MiddleLeft);
            a = R(r3); Guild3D.Label(p, "Version", t.occupancy == CellOccupancy.Empty ? "Open to settle" : t.occupancy == CellOccupancy.Own ? "Your command post" : "Held by a player", a.x + In, a.y, a.width - In, a.height, 22, Ivory, false, TextAnchor.MiddleLeft);
            Image chip = Guild3D.Piece(p, "CoordChip", K, "Chip_Coordinates", hr.xMax - 110f, hr.yMax - 100f, 110f, 104f);
            PlateField cw = PlateTextField.Load("Chip_Coordinates", "text_window", Fields);
            Text ct = Guild3D.Label(chip.transform, "Text", t.gx + "," + t.gy, cw.x0 * 110f, cw.y0 * 104f, (cw.x1 - cw.x0) * 110f, (cw.y1 - cw.y0) * 104f, 22, Ivory, true); ct.resizeTextForBestFit = true; ct.resizeTextMinSize = 12; ct.resizeTextMaxSize = 22;
            float y = Y + ph + 14f;
            PlateField bl = PlateTextField.Load("Button_Expand_Normal", "label", Fields);
            foreach (string act in t.actions)
            {
                string action = act; float bw = 300f, bh = bw * 195f / 532f;
                Image b = Guild3D.Piece(p, "Btn_" + act, K, "Button_Expand_Normal", X + (W - bw) * 0.5f, y, bw, bh, true);
                Text bt = Guild3D.Label(b.transform, "Text", act.ToUpperInvariant(), bl.x0 * bw, bl.y0 * bh, (bl.x1 - bl.x0) * bw, (bl.y1 - bl.y0) * bh, 22, Ivory, true); bt.resizeTextForBestFit = true; bt.resizeTextMinSize = 14; bt.resizeTextMaxSize = 22;
                b.gameObject.AddComponent<Button>().onClick.AddListener(() => OnAction(action, t));
                y += bh + 8f;
            }
            if (t.occupancy == CellOccupancy.Own)
                Guild3D.Label(p, "RelocateHint", "To move your base, tap an open cell, then press RELOCATE.", X + 20f, y + 6f, W - 40f, 70f, 22, Ivory, false, TextAnchor.UpperLeft);
        }

        /// <summary>Panel action: Scout reveals fog and spends 2 Frontier Action, March queues a march, Relocate opens the price modal.</summary>
        public void OnAction(string action, WorldMapTile t)
        {
            if (action == "Relocate") { if (t.occupancy != CellOccupancy.Own) ShowRelocation(t.gx, t.gy); return; }
            if (_panel == null) SelectCell(t.gx, t.gy);      // the error line needs the popup
            var res = action == "Scout" ? Gateway.ScoutAsync(t.locationId, System.Guid.NewGuid().ToString("N"), State.stateVersion, CancellationToken.None).GetAwaiter().GetResult()
                                        : Gateway.MarchAsync(t.locationId, System.Guid.NewGuid().ToString("N"), State.stateVersion, CancellationToken.None).GetAwaiter().GetResult();
            if (!res.success) { Guild3D.Label(_panel, "Error", res.errorCode == "NOT_ENOUGH_ACTION" ? "Not enough Frontier Action." : res.errorCode == "NOT_ELIGIBLE" ? "No free march slot." : "Try again.", _popX + 10f, _popY + _popH - 36f, 340f, 30f, 20, new Color(0.95f, 0.5f, 0.45f), false); return; }
            State = res.value; SyncClock(); View.Cache.Chunks.Clear(); View.Redraw(); BuildHud(); SelectCell(t.gx, t.gy); BuildMarchColumn();
        }

        /// <summary>MT-56: the map clock follows the server time of the last state for every gateway except the canned review realm, so a real march's start and end (server UTC) animate and arrive on time.</summary>
        private void SyncClock() { if (State != null && State.serverUtcMs > 0 && !(Gateway is DemoWorldMapGateway)) WorldMapMath.ClockMs = State.serverUtcMs; }

        private void Update() { Tick(Time.unscaledDeltaTime); }

        /// <summary>The plain tick the live screen calls every frame: advances the demo clock and redraws the moving march tokens and ring fills twice a second.</summary>
        public void Tick(float dt)
        {
            if (Gateway == null) return;
            WorldMapMath.ClockMs += (long)(dt * 1000f); _redrawIn -= dt; _readoutIn -= dt;
            if (_readoutIn <= 0f) { _readoutIn = 0.25f; UpdateReadout(); }      // CR-595: the region and the coordinates follow the camera
            if (_redrawIn <= 0f && State != null && State.marches.Length > 0) { _redrawIn = MyriadOfDragons.UI.MotionPolicy.ReduceMotion ? 5f : 0.5f; View.Redraw(); BuildMarchColumn(); }      // Reduced Motion: tokens and ring fills step every 5 s instead of gliding
        }
        private float _redrawIn;

        // CR-726 (P726): hidden or paused: the redraw timer restarts (no catch-up burst of redraws) and the view drops its figures and dust; both come back on their own when the screen shows again
        private void OnDisable() { _redrawIn = 0.5f; if (View != null) View.SuspendFx(); }
        private void OnApplicationPause(bool paused) { _redrawIn = 0.5f; if (paused && View != null) View.SuspendFx(); }

        // ---- step 4: the placement picker: three offered cells, a countdown, CONFIRM; typed errors
        private int _picked = -1;
        public void ShowPlacementPicker()
        {
            PlacementOffer offer = Gateway.GetPlacementOfferAsync(CancellationToken.None).GetAwaiter().GetResult().value;
            Transform m = Fresh("PlacementPicker", ref _modal);
            KitPanel(m, "Back", 1490f, 60f, 410f, 880f);
            Guild3D.Label(m, "Title", "CHOOSE YOUR BASE", 1510f, 80f, 370f, 44f, 26, Gold, true);
            long left = Mathf.Max(0, (int)((offer.expiresUtcMs - offer.serverUtcMs) / 1000L));
            Guild3D.Label(m, "Countdown", "Offer ends in " + left / 60 + "m " + (left % 60).ToString("00") + "s", 1510f, 126f, 370f, 30f, 20, Ivory, false);
            for (int i = 0; i < offer.locationIds.Length; i++)
            {
                int idx = i; float y = 176f + i * 150f;
                Image wells = Guild3D.Piece(m, "Cand_" + i, K, "Plate_NodeName_Long", 1510f, y, 370f, 130f, true);
                if (_picked == i) wells.color = new Color(1f, 0.9f, 0.55f, 1f);
                var b = wells.gameObject.AddComponent<Button>(); b.targetGraphic = wells; b.onClick.AddListener(() => { _picked = idx; View.Camera.CentreOnCell(offer.gx[idx], offer.gy[idx]); View.Redraw(); ShowPlacementPicker(); });
                Guild3D.Label(wells.transform, "Text", "OPTION " + (i + 1) + "  -  Cell " + offer.gx[i] + ", " + offer.gy[i], 30f, 30f, 310f, 36f, 22, Ivory, true);
                Guild3D.Label(wells.transform, "Sub", SectorName[Mathf.Clamp(DemoWorldMapGateway.SectorOf(offer.gx[i], offer.gy[i]), 0, 5)], 30f, 70f, 310f, 30f, 20, Gold, false);
            }
            float bw = 330f, bh = bw * 195f / 532f;
            Image ok = Guild3D.Piece(m, "Btn_Confirm", K, _picked >= 0 ? "Button_Expand_Normal" : "Button_Expand_Disabled", 1530f, 860f - bh + 60f, bw, bh, true);
            Guild3D.Label(ok.transform, "Text", "CONFIRM", 80f, 20f, bw - 100f, bh - 40f, 22, Ivory, true);
            TouchTarget.Expand(ok);      // CR-720: the placement CONFIRM reaches 88
            if (_picked >= 0) ok.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                var r = Gateway.PlaceBaseAsync(offer.offerId, offer.locationIds[_picked], System.Guid.NewGuid().ToString("N"), State.stateVersion, CancellationToken.None).GetAwaiter().GetResult();
                if (r.success) { State = r.value; SyncClock(); DestroyImmediate(_modal.gameObject); _modal = null; View.Camera.CentreOnCell(State.baseGx, State.baseGy); View.Cache.Chunks.Clear(); View.Redraw(); BuildHud(); SelectQuiet(State.baseGx, State.baseGy); BuildMarchColumn(); }
                else Guild3D.Label(m, "Error", r.errorCode == "OCCUPIED" ? "That cell was just taken. Pick another." : r.errorCode == "OFFER_EXPIRED" ? "The offer expired." : "Could not place the base.", 1510f, 800f, 370f, 40f, 20, new Color(0.95f, 0.5f, 0.45f), false);
            });
        }

        // ---- step 5: the relocation modal with the price table (canned demo values: the real prices are server configuration)
        public void ShowRelocation(int targetGx, int targetGy)
        {
            Transform m = Fresh("RelocationModal", ref _modal);
            Image dim = Guild3D.Piece(m, "Dim", K, "Plate_Wide_Title", 0f, 0f, 1920f, 1080f); dim.sprite = null; dim.color = new Color(0f, 0f, 0f, 0.7f); dim.raycastTarget = true;
            KitPanel(m, "Box", 560f, 220f, 800f, 640f);
            Guild3D.Label(m, "Title", "RELOCATE BASE", 580f, 236f, 760f, 52f, 32, Gold, true);
            Guild3D.Label(m, "Target", "To cell " + targetGx + ", " + targetGy, 580f, 292f, 760f, 34f, 22, Ivory, false);
            string[,] rows = { { "Outside your guild enclave", "100,000 Gold + 15,000 Materials" }, { "Inside your guild enclave", "10,000 Gold + 1,500 Materials" }, { "With a Guild Shop writ (once a week)", "1,500 Contribution" } };
            for (int i = 0; i < 3; i++)
            {
                Image row = Guild3D.Piece(m, "Row_" + i, K, "Row_Node_Normal", 590f, 350f + i * 96f, 740f, 86f);
                Guild3D.Label(row.transform, "Name", rows[i, 0], 100f, 6f, 630f, 34f, 22, Gold, true, TextAnchor.MiddleLeft);
                Guild3D.Label(row.transform, "Price", rows[i, 1], 100f, 44f, 630f, 32f, 22, Ivory, false, TextAnchor.MiddleLeft);
            }
            Guild3D.Label(m, "Cooldown", "After a move you cannot relocate again for 7 days. A base with an active march cannot move.", 580f, 650f, 760f, 60f, 20, Ivory, false);
            float bw = 330f, bh = bw * 195f / 532f;
            Image ok = Guild3D.Piece(m, "Btn_Relocate", K, "Button_Expand_Normal", 760f, 740f, bw, bh, true);
            Guild3D.Label(ok.transform, "Text", "RELOCATE", 80f, 20f, bw - 100f, bh - 40f, 22, Ivory, true);
            TouchTarget.Expand(ok);      // CR-720: the relocation CONFIRM (a short plate) reaches 88
            ok.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                var r = Gateway.RelocateBaseAsync(WorldMapMath.LocationId(targetGx, targetGy), System.Guid.NewGuid().ToString("N"), State.stateVersion, CancellationToken.None).GetAwaiter().GetResult();
                if (r.success) { State = r.value; SyncClock(); DestroyImmediate(_modal.gameObject); _modal = null; View.Camera.CentreOnCell(State.baseGx, State.baseGy); View.Cache.Chunks.Clear(); View.Redraw(); BuildHud(); SelectQuiet(State.baseGx, State.baseGy); BuildMarchColumn(); }
                else Guild3D.Label(m, "Error", r.errorCode == "NOT_ELIGIBLE" ? "Recall your marches first." : r.errorCode == "OCCUPIED" ? "That cell is taken." : "Could not relocate.", 580f, 700f, 760f, 34f, 20, new Color(0.95f, 0.5f, 0.45f), false);
            });
        }

        // ---- step 6: the march queue column (slots 1-5): each row is a March_Slot_Ring with a state dot, the token in the slot window and the remaining-time fill on the ring
        private static Sprite _annulus;
        private static Sprite Annulus()
        {
            if (_annulus != null) return _annulus;
            const int N = 128; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false); tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f, d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = d > 0.62f && d < 0.84f ? 1f : 0f; tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply(); return _annulus = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        }

        private static string Clock(long ms) { int t = Mathf.Max(0, (int)(ms / 1000L)); return (t / 60) + ":" + (t % 60).ToString("00"); }

        /// <summary>CR-353: a kit panel (FrontierV3 side-panel fill plus its sliced frame ring) in place of a flat dark box.</summary>
        private static readonly System.Collections.Generic.Dictionary<string, Sprite> _sliced = new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>CR-624: turns a plain Image into a horizontal 3-slice (left / right borders, no vertical border) drawn at its own height ratio: pixelsPerUnitMultiplier = native height / rect height.</summary>
        private static void Slice3(Image im, float rectH, float border)
        {
            if (im == null || im.sprite == null) return;
            Sprite src = im.sprite; string key = src.name + "|3slice|" + border;
            if (!_sliced.TryGetValue(key, out Sprite s) || s == null) { s = Sprite.Create(src.texture, src.rect, new Vector2(0.5f, 0.5f), src.pixelsPerUnit, 0u, SpriteMeshType.FullRect, new Vector4(border, 0f, border, 0f)); _sliced[key] = s; }
            im.sprite = s; im.type = Image.Type.Sliced; im.preserveAspect = false; im.pixelsPerUnitMultiplier = Mathf.Max(1f, src.rect.height / Mathf.Max(1f, rectH));
        }

        private static void KitPanel(Transform parent, string name, float x, float y, float w, float h)
        {
            Image fill = Guild3D.Piece(parent, name, "FrontierV3_3DV1", "FR_W_SidePanel_Fill", x, y, w, h); fill.color = new Color(1f, 1f, 1f, 0.96f); fill.raycastTarget = false;
            if (fill.sprite != null) { Sprite fs = fill.sprite; fill.sprite = Sprite.Create(fs.texture, fs.rect, new Vector2(0.5f, 0.5f), fs.pixelsPerUnit, 0u, SpriteMeshType.FullRect, new Vector4(40f, 40f, 40f, 40f)); fill.type = Image.Type.Sliced; fill.pixelsPerUnitMultiplier = 1f; }      // CR-624: the 385 x 465 fill is a 9-slice (the old 540 x 250 draw stretched it 2.6x)
            Image ring = Guild3D.Piece(parent, name + "Ring", "FrontierV3_3DV1", "FR_W_SidePanel_FrameRing", x, y, w, h);
            Sprite src = ring.sprite;
            if (src != null) { ring.sprite = Sprite.Create(src.texture, src.rect, new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, new Vector4(18f, 18f, 18f, 18f)); ring.type = Image.Type.Sliced; }
            ring.raycastTarget = false;
        }

        /// <summary>CR-358: a clean blue button face with a thin gold edge, so the label has its own window and no ornament behind it.</summary>
        private static void CleanButton(Button b)
        {
            Image im = b.GetComponent<Image>(); im.sprite = null; im.color = new Color(0.12f, 0.30f, 0.68f, 1f);
            var ol = b.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(0.92f, 0.75f, 0.33f, 1f); ol.effectDistance = new Vector2(2f, -2f);
        }

        /// <summary>CR-371/376: the detail list (RECALL / CLAIM per march) opens from a tap on a march in the right-edge stack.</summary>
        public bool MarchesOpen;

        /// <summary>CR-376: the marches as a vertical stack on the right edge: the squad icon with its timer under it, no plates, at most five. A tap centres the camera on that march and opens or closes the detail list (RECALL / CLAIM).</summary>
        private void BuildMarchStack(Transform c)
        {
            // CR-595 (P595) item 11: each march row reads "time / YOU > destination / X Y": the owner and the destination's name (the sector and cell) beside the squad icon, inside the safe area (x 1636 to 1856)
            const float X = 1606f, Y0 = 250f, Step = 92f;      // CR-739: 250 wide (x 1606 to 1856): the owner > destination line had 150 px, which a long sector name (Grasslands, Frostlands) already overflowed
            if (PanelOverlapsMarchStack()) return;      // CR-602 (P602): collapsed while the tap panel is open over it
            int shown = 0;
            for (int i = 0; i < State.marches.Length && i < 5; i++)
            {
                WorldMapMarch m = State.marches[i]; if (m == null) continue;
                int idx = i;
                var go = new GameObject("Chip_" + i, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(c, false);
                Guild3D.PlaceTopLeft((RectTransform)go.transform, X, Y0 + shown * Step, 250f, 88f);
                Image hit = go.GetComponent<Image>(); hit.color = new Color(0.03f, 0.05f, 0.09f, 0.55f); hit.raycastTarget = true;
                Button chip = go.GetComponent<Button>(); chip.targetGraphic = hit; chip.transition = Selectable.Transition.None; chip.onClick.AddListener(() => FocusMarch(idx));
                var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)); icon.transform.SetParent(go.transform, false);
                Guild3D.PlaceTopLeft((RectTransform)icon.transform, 0f, 12f, 64f, 64f);
                Image ii = icon.GetComponent<Image>(); ii.preserveAspect = true; ii.raycastTarget = false;
                ii.sprite = Resources.Load<Sprite>("UI/WorldMap3DV1/pieces/Token_March_" + (string.IsNullOrEmpty(m.kind) ? "Spear" : m.kind));
                if (ii.sprite == null) { ii.sprite = ArcaneUiSprites.Disc(); ii.color = new Color(1f, 0.8f, 0.3f, 0.95f); }
                bool arrived = WorldMapMath.ClockMs >= m.endUtcMs;
                Guild3D.Label(go.transform, "Time", arrived ? MyriadOfDragons.UI.StringTable.T("worldmap.march_done", "Done") : Clock(m.endUtcMs - WorldMapMath.ClockMs), 70f, 4f, 180f, 28f, 24, arrived ? Gold : Ivory, true, TextAnchor.MiddleLeft);
                int dgx = Mathf.Clamp(m.toGx, 0, WorldMapMath.ZoneCells - 1), dgy = Mathf.Clamp(m.toGy, 0, WorldMapMath.ZoneCells - 1);
                string dest = View.Cache != null && View.Cache.TryCell(dgx, dgy, out WorldMapCell dc) ? SectorName[Mathf.Clamp(dc.sector, 0, 5)] : MyriadOfDragons.UI.StringTable.T("worldmap.sector_unknown", "THE REALM");
                string whoLine = MyriadOfDragons.UI.StringTable.T("worldmap.march_owner", "YOU") + "  >  " + dest;
                if (LocaleFit.Overflows(whoLine, 18, 180f)) whoLine = dest;      // CR-739: too long for 180 px at 18: the destination name alone (the row is the player's own)
                Text who = Guild3D.Label(go.transform, "Owner", whoLine, 70f, 32f, 180f, 26f, 20, Ivory, false, TextAnchor.MiddleLeft);
                who.resizeTextForBestFit = true; who.resizeTextMinSize = 18; who.resizeTextMaxSize = 20; who.horizontalOverflow = HorizontalWrapMode.Overflow; who.verticalOverflow = VerticalWrapMode.Overflow;      // CR-792: same cause as the Settings hints: a Truncate text whose line is taller than its 26 px rect draws nothing (the "YOU > destination" line was missing in tour45)
                Guild3D.Label(go.transform, "Target", "X " + dgx + "  Y " + dgy, 70f, 58f, 180f, 26f, 20, Gold, false, TextAnchor.MiddleLeft);
                shown++;
            }
            if (shown > 0 && View != null)
            {
                // CR-688 (P688): FOLLOW under the stack: off by default, one tap keeps the camera on the first march, a drag of the map switches it off again. The label says the state in words (FOLLOW / FOLLOWING).
                bool on = View.Follow;
                Button fb = Guild3D.PieceButton(c, "Btn_Follow", K, "Plate_NodeName_Short", X + 30f, Y0 + shown * Step + 4f, 190f, 62f, () => { View.Follow = !View.Follow; BuildMarchColumn(); });
                fb.GetComponent<Image>().color = on ? new Color(1f, 0.86f, 0.45f, 1f) : new Color(1f, 1f, 1f, 0.9f);
                Text ft = Guild3D.Label(fb.transform, "Text", on ? MyriadOfDragons.UI.StringTable.T("worldmap.following", "FOLLOWING") : MyriadOfDragons.UI.StringTable.T("worldmap.follow", "FOLLOW"), 46f, 0f, 98f, 62f, 22, on ? Color.black : Ivory, true);      // CR-1508: the label window sits between the plate's end ornaments (x 34-156 of 190), it ran across them
                ft.resizeTextForBestFit = false; ft.horizontalOverflow = HorizontalWrapMode.Overflow; { int fsz = 18; ft.fontSize = fsz; while (fsz > 14 && ft.preferredWidth > 98f) { fsz--; ft.fontSize = fsz; } }      // CR-1520 (P1520 D): the plate's end ornaments take about 46 px each side of its 190: the label is measured into the 98 px between them
            }
        }

        /// <summary>Centres the camera on march <paramref name="i"/> (its current position on the path from the base to its target) and toggles the detail list.</summary>
        public void FocusMarch(int i)
        {
            if (State == null || i < 0 || i >= State.marches.Length || State.marches[i] == null) return;
            WorldMapMarch m = State.marches[i];
            if (State.baseGx >= 0)
            {
                var a = WorldMapMath.ToPlane(State.baseGx, State.baseGy); var b = WorldMapMath.ToPlane(m.toGx, m.toGy);
                float u = Mathf.Clamp01((float)(WorldMapMath.ClockMs - m.startUtcMs) / Mathf.Max(1f, m.endUtcMs - m.startUtcMs));
                View.Camera.CentreX = Mathf.Lerp(a.x, b.x, u); View.Camera.CentreY = Mathf.Lerp(a.y, b.y, u);
            }
            MarchesOpen = !MarchesOpen; View.Redraw(); BuildMarchColumn();
        }

        public void BuildMarchColumn()
        {
            Transform c = Fresh("MarchColumn", ref _marches);
            BuildMarchStack(c);
            if (!MarchesOpen)
            {
                if (!string.IsNullOrEmpty(_claimLine)) { Text cl = Guild3D.Label(c, "ClaimLine", _claimLine, 24f, 96f, 340f, 24f, 18, _claimLine == MyriadOfDragons.Realm.RealmCopy.Neutral ? new Color(1f, 0.6f, 0.55f) : Ivory, false); cl.resizeTextForBestFit = true; cl.resizeTextMinSize = 12; cl.resizeTextMaxSize = 18; }
                return;
            }
            KitPanel(c, "Back", 24f, 112f, 330f, 478f);
            Guild3D.Label(c, "Title", "MARCHES", 40f, 116f, 300f, 36f, 24, Gold, true);
            const float RW = 76f, RH = RW * 314f / 336f;
            PlateField rw = PlateTextField.Load("March_Slot_Ring", "ring_window", Fields), sw = PlateTextField.Load("March_Slot_Ring", "slot_window", Fields);
            for (int i = 0; i < 5; i++)
            {
                float y = 156f + i * 86f;
                bool open = i < State.slotsAvailable;
                WorldMapMarch m = open && i < State.marches.Length ? State.marches[i] : null;
                Image ring = Guild3D.Piece(c, "Slot_" + i, K, "March_Slot_Ring", 36f, y, RW, RH);
                if (!open) ring.color = new Color(0.5f, 0.5f, 0.55f, 1f);
                float u = m != null ? Mathf.Clamp01((float)(WorldMapMath.ClockMs - m.startUtcMs) / Mathf.Max(1f, m.endUtcMs - m.startUtcMs)) : 0f;
                // the remaining-time fill: a dark annulus hides the sample arc baked in the ring art, a blue radial fill shows the real elapsed share
                Rect rr = new Rect(36f + rw.x0 * RW, y + rw.y0 * RH, (rw.x1 - rw.x0) * RW, (rw.y1 - rw.y0) * RH);
                Image dark = Guild3D.Piece(c, "RingDark_" + i, K, "Plate_Wide_Title", rr.x, rr.y, rr.width, rr.height); dark.sprite = Annulus(); dark.color = new Color(0.07f, 0.09f, 0.13f, 1f); dark.raycastTarget = false;
                Image fill = Guild3D.Piece(c, "RingFill_" + i, K, "Plate_Wide_Title", rr.x, rr.y, rr.width, rr.height); fill.sprite = Annulus(); fill.color = new Color(0.25f, 0.6f, 1f, 1f); fill.raycastTarget = false;
                fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Radial360; fill.fillOrigin = (int)Image.Origin360.Top; fill.fillClockwise = true; fill.fillAmount = m != null ? u : 0f;
                if (m != null)
                {
                    Sprite tok = Resources.Load<Sprite>("UI/WorldMap3DV1/pieces/Token_March_" + (string.IsNullOrEmpty(m.kind) ? "Spear" : m.kind));
                    if (tok != null) { Image ti = Guild3D.Piece(c, "SlotToken_" + i, K, "Plate_Wide_Title", 36f + sw.x0 * RW + 4f, y + sw.y0 * RH, (sw.x1 - sw.x0) * RW - 8f, (sw.y1 - sw.y0) * RH); ti.sprite = tok; ti.preserveAspect = true; ti.raycastTarget = false; }
                }
                Image dot = Guild3D.Piece(c, "StateDot_" + i, K, "Plate_Wide_Title", 124f, y + 26f, 14f, 14f); dot.sprite = null; dot.raycastTarget = false;
                dot.color = !open ? new Color(0.45f, 0.45f, 0.5f) : m == null ? new Color(0.35f, 0.85f, 0.45f) : new Color(1f, 0.75f, 0.25f);
                Guild3D.Label(c, "SlotName_" + i, "SLOT " + (i + 1), 146f, y + 2f, 190f, 22f, 16, Gold, true, TextAnchor.MiddleLeft);
                bool arrived = m != null && WorldMapMath.ClockMs >= m.endUtcMs;
                bool canRecall = m != null && !arrived && (m.state == "Accepted" || m.state == "Scouting");      // MT-56: recall is possible only before departure
                string sub = m != null ? (arrived ? "Arrived" : canRecall ? Clock(m.endUtcMs - WorldMapMath.ClockMs) : m.state + " " + Clock(m.endUtcMs - WorldMapMath.ClockMs)) : open ? "Free" : "Locked";      // CR-353: beside RECALL only the timer
                Text st = Guild3D.Label(c, "State_" + i, sub, 146f, y + 24f, arrived || canRecall ? 92f : 200f, 34f, 20, Ivory, false, TextAnchor.MiddleLeft); st.resizeTextForBestFit = true; st.resizeTextMinSize = 16; st.resizeTextMaxSize = 20; st.horizontalOverflow = HorizontalWrapMode.Overflow;
                if (canRecall)
                {
                    string recallId = m.cargoId;
                    const float RBW = 108f, RBH = 40f;      // CR-358: a clean plate (no ornament behind the text), the label centred at 22 px
                    Button recall = Guild3D.PieceButton(c, "Btn_Recall_" + i, K, "Plate_NodeName_Short", 236f, y + 22f, RBW, RBH, () => Recall(recallId)); CleanButton(recall);
                    Text rt = Guild3D.Label(recall.transform, "Text", MyriadOfDragons.UI.StringTable.T("worldmap.recall", "RECALL"), 0f, 0f, RBW, RBH, 22, Color.white, true);
                    rt.alignment = TextAnchor.MiddleCenter; rt.resizeTextForBestFit = true; rt.resizeTextMinSize = 16; rt.resizeTextMaxSize = 22; rt.horizontalOverflow = HorizontalWrapMode.Overflow;
                }
                if (arrived)
                {
                    string cargo = m.cargoId;
                    const float BW = 108f, BH = 40f;
                    Button claim = Guild3D.PieceButton(c, "Btn_Claim_" + i, K, "Plate_NodeName_Short", 236f, y + 22f, BW, BH, () => { _ = ClaimAsync(cargo); }); CleanButton(claim);
                    Text ct = Guild3D.Label(claim.transform, "Text", "CLAIM", 0f, 0f, BW, BH, 22, Color.white, true);
                    ct.alignment = TextAnchor.MiddleCenter; ct.resizeTextForBestFit = true; ct.resizeTextMinSize = 16; ct.resizeTextMaxSize = 22; ct.horizontalOverflow = HorizontalWrapMode.Overflow;
                }
            }
            if (!string.IsNullOrEmpty(_claimLine)) { Text cl2 = Guild3D.Label(c, "ClaimLine", _claimLine, 40f, 560f, 300f, 24f, 18, _claimLine == MyriadOfDragons.Realm.RealmCopy.Neutral ? new Color(1f, 0.6f, 0.55f) : Ivory, false); cl2.resizeTextForBestFit = true; cl2.resizeTextMinSize = 12; cl2.resizeTextMaxSize = 18; }
        }

        /// <summary>MT-56: RECALL on a march that has not departed. The server decides (only Accepted or Scouting); a refusal or an offline answer is one neutral line and nothing changes.</summary>
        public void Recall(string cargoId)
        {
            var r = Gateway.RecallMarchAsync(cargoId, System.Guid.NewGuid().ToString("N"), State.stateVersion, CancellationToken.None).GetAwaiter().GetResult();
            if (r != null && r.success && r.value != null) { State = r.value; SyncClock(); _claimLine = string.Empty; View.Cache.Chunks.Clear(); View.Redraw(); BuildHud(); }
            else _claimLine = MyriadOfDragons.Metagame.WorldMapCodes.Message(MyriadOfDragons.Metagame.WorldMapCodes.Parse(r == null ? "OFFLINE" : r.errorCode)) ?? string.Empty;
            BuildMarchColumn();
        }

        private string _claimLine = string.Empty;
        public string ClaimLineForTests => _claimLine;
        public MyriadOfDragons.Realm.IGrantGateway Grants;      // tests; the live screen uses the service

        /// <summary>The CLAIM button on an arrived march: the server answers with a grant receipt; the client applies it once (Gold and Materials) and acknowledges it. Offline or refused: one neutral line, nothing granted.</summary>
        public System.Threading.Tasks.Task ClaimAsync(string cargoId) => ClaimCore(cargoId);

        private async System.Threading.Tasks.Task ClaimCore(string cargoId)
        {
            MyriadOfDragons.Realm.IGrantGateway grants = Grants ?? MyriadOfDragons.Realm.GrantServices.Gateway();
            var res = await MyriadOfDragons.Realm.GrantFlow.ClaimHotspotAsync(grants, MyriadOfDragons.Data.SaveManager.SaveData, cargoId, new MyriadOfDragons.Realm.AppliedGrantStore());
            if (this == null) return;
            _claimLine = MyriadOfDragons.Realm.GrantFlow.Copy(res.outcome, res.applied);
            if (res.outcome == MyriadOfDragons.Realm.GrantOutcome.Claimed)
            {
                var st = await Gateway.GetStateAsync(CancellationToken.None);
                if (st != null && st.success && st.value != null) { State = st.value; SyncClock(); View.Redraw(); BuildHud(); }
            }
            BuildMarchColumn();
        }
    }
}
