using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Data;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>Dedicated Empire screen — construction upgrades live here, not on Home.</summary>
    public class EmpirePresenter : MonoBehaviour
    {
        private GameObject _canvasObj;
        private CanvasGroup _rootCanvasGroup;
        private ScrollRect _empireScrollRect;
        private RectMask2D _empireCanvasRectMask;
        private Action _onBackToHome;
        private Text _empireStatusText;
        private Text _empireMessageText;
        private Text _avatarSummaryText;
        private Text _goldPillText;
        private Image _buildingArtImage;
        private EmpireBuildingKind _selectedKind = EmpireBuildingKind.Castle;
        private readonly System.Collections.Generic.Dictionary<EmpireBuildingKind, Image> _railTiles = new System.Collections.Generic.Dictionary<EmpireBuildingKind, Image>();
        private readonly System.Collections.Generic.Dictionary<EmpireBuildingKind, Text> _railTexts = new System.Collections.Generic.Dictionary<EmpireBuildingKind, Text>();

        /// <summary>UIUX final asset bindings: building artwork well (64,176,552,566), 1920x1080 top-left px.</summary>
        public const string BuildingArtResourceFolder = "UI/Empire/Buildings/";
        public const string CastleArt = "castle_high_fidelity_v1";
        public const string GateArt = "gate_high_fidelity_v2";
        public Image BuildingArtImageForTests => _buildingArtImage;

        /// <summary>The building the artwork well shows: the Castle while it is still below the level the next Gate step
        /// requires, then the Gate (the player's actual next goal). Pure choice of an existing approved render.</summary>
        public static string ShowcaseBuildingArtName(PlayerProfile profile)
        {
            if (profile == null) return CastleArt;
            int nextGate = PlayerEmpireData.NextPaidGateMilestone(profile.gateLevel);
            int requiredCastle = nextGate > 0 ? PlayerEmpireData.MinimumCastleForGateLevel(nextGate) : 0;
            return profile.castleLevel < requiredCastle ? CastleArt : GateArt;
        }
        private Text _materialsPillText;
        private Text _projectDetailText;
        private GameObject _empireCollectButtonRoot;
        private Action _onOpenAvatar;
        private Image _constructionStateOverlay;
        private Image _collectStateOverlay;

        /// <summary>Exposed for tests: the two root-screen state atmosphere overlays
        /// (Empire_Building_Detail_State_Assets_2026-09-23). Null when the asset failed to load.</summary>
        public Image ConstructionOverlayForTests => _constructionStateOverlay;
        public Image CollectOverlayForTests => _collectStateOverlay;

        public void Initialize(Action onBackToHome)
        {
            Initialize(onBackToHome, onOpenAvatar: null);
        }

        /// <summary>CR-110: set by <see cref="EmpireHomeBoot"/> right before it opens the Empire as the Home screen; consumed by the next Initialize.</summary>
        public static bool OpenAsHome;
        /// <summary>CR-598: how many Empire canvases this session has built (1 is the normal Home; more means a rebuild).</summary>
        public static int BuildCount;
        private bool _homeMode;
        private EmpireHomeChrome _homeChrome;
        private EmpireChapterPanel _chapterPanel;
        public bool IsBuilt => _canvasObj != null;

        public void Initialize(Action onBackToHome, Action onOpenAvatar)
        {
            // CR-140: with the takeover on, EVERY Empire is the Home Empire (BUILD and the EMPIRE entry never open a second, classic Empire screen with a Back arrow and a different pill set).
            _homeMode = EmpireHomePolicy.IsHomeMode(OpenAsHome, EmpireHomeFlag.Active() && EmpireLivingSceneView.Available(), ForceClassicMapForTests); OpenAsHome = false;
            _onBackToHome = onBackToHome;
            _onOpenAvatar = onOpenAvatar;
            BuildUI();
            RefreshPanel();
        }

        public void BuildUIForTests() => BuildUI();

        public void RefreshPanelForTests() => RefreshPanel();

        public GameObject CanvasObjectForTests => _canvasObj;

        /// <summary>CR-591: true when this Empire carries the Home chrome (rail, top bar, bottom row). HomePagePresenter's watchdog rebuilds an Empire that lost it.</summary>
        public bool HasHomeChrome => _canvasObj != null && _homeChrome != null && _homeChrome.Root != null;
        public string QueueStatusTextForTests => _empireStatusText != null ? _empireStatusText.text : null;
        public ScrollRect EmpireScrollRectForTests => _empireScrollRect;

        public void OpenExpeditionForTests() => OpenExpedition();

        public void OpenBuildingDetailForTests(EmpireBuildingKind kind) => OpenBuildingDetail(kind);

        public void OpenGuildHallEntryForTests() => OpenGuildHallEntry();

        /// <summary>CC11-MS-NAV-002: also the real production entry point a sibling MS-owned
        /// presenter (Cc10FrontierPresenter's persistent Home button, Guild Hall's persistent
        /// Home button) calls to jump straight to Home - not only a test seam, despite the name
        /// matching this file's established convention for such dual-use methods.</summary>
        public void HandleBackToHomeForTests() => HandleBackToHome();

        /// <summary>CR-50 (N-13 / N-54): the existing Empire "go home" action (exit fade, TeardownUI - which also tears down nested presenters such as the Guild Landing -
        /// then the Home callback), public so a Guild Landing opened from Empire can bind its Home nav slot to it. No behaviour change: this is the Back button's own handler.</summary>
        public void GoHome() => HandleBackToHome();

        /// <summary>CR-58 (D87 / D89): Missions is the sole jobs catalogue, so the Empire's earning route (the EXPEDITION entry and the "earn Materials" path of a short upgrade)
        /// opens the Frontier shell on its Missions section through <see cref="FrontierSectionLauncher"/> (demo gateway in demo builds, the live fail-closed gateway otherwise).
        /// Back returns to Empire. The old Empire Expedition screen is no longer opened from here (its presenter, catalogue and transaction stay in code, unreachable).</summary>
        private void OpenExpedition()
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled) return; // CR-71: Missions live in the Frontier shell: no route in a release build
            TeardownUI();
            FrontierSectionLauncher.OpenMissions(gameObject, () =>
            {
                BuildUI();
                RefreshPanel();
            });
        }

        // ---------------------------------------------------------------- EMP-2: the living scene
        private EmpireLivingSceneView _living;
        private float _livingNextTick;
        public EmpireLivingSceneView LivingSceneForTests => _living;

        private void BuildLivingScene()
        {
            Font body = MyriadOfDragons.UI.BodyFont.Regular();
            _living = EmpireLivingSceneView.Build(_canvasObj.transform, body, HomeArtBoundLayout.CinzelBold(), 20261014);
            if (_living != null) _living.gameObject.AddComponent<SafeAreaOptOut>();      // CR-923: the world view is full-bleed; only the HUD chrome is inset
            if (_living == null) { Debug.LogWarning("[EmpireHome] EmpireLivingSceneView.Build returned null (no scene art / paths): the old Empire map is used"); return; }
            Debug.Log("[EmpireHome] living scene built baseMode=" + _living.BaseMode + " homeMode=" + _homeMode);
            _living.transform.SetSiblingIndex(1);                       // above the backdrop, below the header and every HUD control
            _living.OnBuildingTapped = OnLivingBuildingTapped;
            _living.OnBubbleTapped = (key, what) =>      // CR-377: a ready bubble performs the real action: collect the finished project, or open the building (its upgrade)
            {
                if (what == "collect") { OnCollectConstruction(); RefreshLiving(); }
                else if (Enum.TryParse(key, out EmpireBuildingKind bk)) OpenBuildingDetail(bk);
            };
            _living.OnBuildingEnter = kind => { if (kind == EmpireBuildingKind.GuildHall) { if (MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Guild)) OpenGuildHallEntry(); return; } OpenBuildingDetail(kind); };      // CR-424: with Guild off the Guild Hall opens nothing (no sheet, no panel)
            // Owner direction: the 3D world (snow / rain / wind weather) is the Empire home; the painted terrain (CR-537) is only the fallback when the 3D world cannot open.
            if (Application.isPlaying && EmpireHomeStyle.World3DActiveNow) OpenWorld3D();      // CR-459: also the memory floor (EmpireHomeStyle.MemoryFloorOk)
            if (Application.isPlaying && _world3d == null) OpenTerrainHome();      // 3D world first (owner 2026-11-07); the painted terrain only if the 3D world could not open. The approved UX107 HUD (the Home chrome below) is the navigation: no extra marker columns.
            HomeFrameSampler.Begin(Application.isPlaying && EmpireHomeStyle.World3DActiveNow ? "home3d" : "home2d");      // CR-459: development builds only: 20 s of frame times to Logcat and persistentDataPath
                 // CR-406: the 3D Home behind the same chrome (flag EmpireHomeStyle.World3D, default off)      // CR-370: Enter
            if (_living.BaseMode && _homeMode)
            {
                // CR-110 (D302): the Empire IS the Home. The Empire header is gone; the Home chrome (identity, currency pills, Events badge, left rail, bottom nav) sits over the scene.
                // Owner decision 2026-11-07: the Empire 3D scene with the approved UX107 navigation HUD IS the one master Home (the old tile page is retired), so the HUD stays and the Home has no Back button.
                Transform hdr = _canvasObj.transform.Find("EmpireHeader");
                if (hdr != null) hdr.gameObject.SetActive(false);
                _homeChrome = EmpireHomeChrome.Build(_canvasObj.transform, body, HomeArtBoundLayout.CinzelBold(), _living);
                // CR-113 (D363/D367): the CHAPTER PROGRESS panel on the left; GO opens the Campaign map or the build mode; it grants nothing
                if (_living != null) _living.HideBuildToggleButton();
                _chapterPanel = EmpireChapterPanel.Build(_canvasObj.transform, HomeArtBoundLayout.CinzelBold() != null ? HomeArtBoundLayout.CinzelBold() : body);
                _chapterPanel.OnGo = go => { if (go == ChapterGo.BuildMode) _homeChrome.EnterBuild(); else EmpireHomeRoutes.Invoke("Pillar_0_STORY"); };
                RefreshLiving();
                EmpireClaimMoment.TryStart(_canvasObj.transform, HomeArtBoundLayout.CinzelBold() != null ? HomeArtBoundLayout.CinzelBold() : body, _homeChrome, null);   // the claim animation, BEFORE the scene is interactive
                return;
            }
            if (_living.BaseMode)
            {
                // CR-109: the bare-land scene brings its own approved resource HUD; the shared header pills are hidden
                Transform hdr = _canvasObj.transform.Find("EmpireHeader");
                if (hdr != null) foreach (HorizontalLayoutGroup g in hdr.GetComponentsInChildren<HorizontalLayoutGroup>(true)) g.gameObject.SetActive(false);
                _living.BuildHud(HomeArtBoundLayout.CinzelBold() != null ? HomeArtBoundLayout.CinzelBold() : body, () => OpenBuildingDetail(EmpireBuildingKind.Quarry));
                // CR-115: this is the Empire opened by a route that comes BACK (Gate-blocked Campaign launch, Avatar): the scene brings its own HUD, so the header keeps ONLY the shared Back button
                // (Btn_Back returns to the Campaign map / the Avatar); the title, the Avatar summary, the AVATAR button and the old pills are hidden, so nothing overlaps the HUD.
                if (hdr != null) foreach (Transform child in hdr) if (child.name != "Btn_Back") child.gameObject.SetActive(false);
            }
            RefreshLiving();
#if MOD_DEMO_DATA
            var dbg = new GameObject("Btn_LivingDebug", typeof(RectTransform), typeof(Image), typeof(Button));
            dbg.transform.SetParent(_canvasObj.transform, false);
            var dr = (RectTransform)dbg.transform; dr.anchorMin = dr.anchorMax = new Vector2(0f, 0f); dr.pivot = new Vector2(0f, 0f); dr.sizeDelta = new Vector2(150f, 44f); dr.anchoredPosition = new Vector2(55f, 18f); // centre (130,1040) in 1920x1080
            dbg.GetComponent<Image>().color = new Color(0.35f, 0.08f, 0.08f, 0.95f);
            dbg.GetComponent<Button>().onClick.AddListener(() => _living.ToggleDebug());
            dbg.SetActive(false);                       // CR-112: hidden in demo builds too, unless the hidden toggle (F9) is on
            Text dt = UISharedFoundation.CreateText(dbg.transform, "Label", "DEBUG", UITextRole.Caption, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.5f), true, new Vector2(150f, 44f));
            dt.fontSize = 22; dt.raycastTarget = false;
#endif
        }

        private EmpireTerrainHome _terrain;
        public EmpireTerrainHome TerrainForTests => _terrain;

        /// <summary>CR-537 step 1: builds the approved scrollable terrain with its buildings (name + level on the plates, a tap area on each building) over the backdrop, under the HUD. Returns false (nothing changes) when the terrain tiles are not in the build.</summary>
        private bool OpenTerrainHome()
        {
            if (_terrain != null) return true;
            Font cinzel = HomeArtBoundLayout.CinzelBold();
            _terrain = EmpireTerrainHome.Build(_canvasObj.transform, cinzel != null ? cinzel : MyriadOfDragons.UI.BodyFont.Regular(), OnLivingBuildingTapped);
            if (_terrain == null) return false;
            _terrain.Root.gameObject.AddComponent<SafeAreaOptOut>();      // CR-923: the terrain world view is full-bleed
            _terrain.Root.SetSiblingIndex(1);      // above the backdrop, below the header and every HUD control
            Transform backdrop = _canvasObj.transform.Find("Background");
            if (backdrop != null) backdrop.gameObject.SetActive(false);
            if (_living != null) _living.gameObject.SetActive(false);
            BuildActivityMarkers(cinzel);
            BuildZoomButtons(cinzel);
            Debug.Log("[EmpireHome] approved terrain hub built");
            return true;
        }

        /// <summary>CR-537 step 4: the + and - zoom buttons of the approved overview (UX28 layout guide), over the terrain at the right edge, under the HUD. They zoom the painted terrain about the screen centre (50 % to 125 %).</summary>
        private void BuildZoomButtons(Font font)
        {
            if (_terrain == null) return;
            Sprite ring = Resources.Load<Sprite>(EmpireTerrainHome.MarkerMedallion);
            void Zoom(string name, string glyph, float cy, float delta)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(_canvasObj.transform, false);
                go.transform.SetSiblingIndex(_terrain.Root.GetSiblingIndex() + 1);      // above the terrain and its markers, below the HUD chrome built after it
                var rt = (RectTransform)go.transform;
                float cx = 1824f, half = 40f;
                rt.anchorMin = new Vector2((cx - half) / 1920f, 1f - (cy + half) / 1080f); rt.anchorMax = new Vector2((cx + half) / 1920f, 1f - (cy - half) / 1080f); rt.offsetMin = rt.offsetMax = Vector2.zero;
                Image im = go.GetComponent<Image>(); im.sprite = ring; im.preserveAspect = true; im.enabled = ring != null; im.color = Color.white;
                Button b = go.GetComponent<Button>(); b.targetGraphic = im; b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => { if (_terrain != null) _terrain.SetZoom(_terrain.Zoom + delta); });
                var tg = new GameObject("Glyph", typeof(RectTransform), typeof(Text)); tg.transform.SetParent(rt, false);
                var tr = (RectTransform)tg.transform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
                Text t = tg.GetComponent<Text>(); t.font = font; t.text = glyph; t.fontSize = 44; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.color = new Color(0.96f, 0.9f, 0.74f); t.raycastTarget = false;
            }
            Zoom("ZoomIn", "+", 470f, 0.25f);
            Zoom("ZoomOut", "-", 570f, -0.25f);
        }

        /// <summary>Owner direction: hides, by name, the Home navigation that <see cref="EmpireHomeChrome"/> draws (left rail incl. Quests / Events / Shop / Chat / World Map, bottom nav Story / Cards / Vanguard / Spells, chat ticker, Menu, identity badge).
        /// Kept: the resource strip (HudPill_* / Plate_* / Icon_* / Value_* / StaminaNext), the gradients, and the BUILD orb. Back is the header's Btn_Back.</summary>
        private static void HideHomeNavFromEmpire(Transform chromeRoot)
        {
            if (chromeRoot == null) return;
            string[] prefixes = { "Rail_", "RailHit_", "Label_", "BadgeDisc_", "Count_", "Nav_", "ChatTicker" };
            string[] exact = { "RailBody", "Menu", "MenuGlyph", "MenuHit", "AvatarFace", "Level", "Name", "Role", "IdentityHit" };
            foreach (Transform child in chromeRoot)
            {
                bool hide = System.Array.IndexOf(exact, child.name) >= 0;
                for (int i = 0; !hide && i < prefixes.Length; i++) hide = child.name.StartsWith(prefixes[i], System.StringComparison.Ordinal);
                if (hide) child.gameObject.SetActive(false);
            }
        }

        /// <summary>The activity markers on the 3D world: the same markers as <see cref="BuildActivityMarkers"/> (minus the hidden Memory Expedition) as screen-space medallions in two edge columns (left and right), clear of Back, the resource strip, BUILD and the chapter panel.</summary>
        private void BuildActivityMarkers3D(Font font)
        {
            if (_canvasObj == null || _canvasObj.transform.Find("ActivityMarkers3D") != null) return;
            var root = new GameObject("ActivityMarkers3D", typeof(RectTransform));
            root.transform.SetParent(_canvasObj.transform, false); root.AddComponent<SafeAreaOptOut>();      // CR-923: the markers sit on the world, so they follow it (not inset)
            root.transform.SetSiblingIndex(Mathf.Min(2, _canvasObj.transform.childCount - 1));      // above the 3D view and the header, below the HUD chrome built after it
            var rr = (RectTransform)root.transform; rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one; rr.offsetMin = rr.offsetMax = Vector2.zero;
            Sprite ring = Resources.Load<Sprite>(EmpireTerrainHome.MarkerMedallion);
            bool social = MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled;
            void Marker(string id, string label, float cx, float cy, string icon, bool enabled, Action open)
            {
                var go = new GameObject("Marker_" + id, typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(root.transform, false);
                var rt = (RectTransform)go.transform; const float w = 150f, h = 150f;
                rt.anchorMin = new Vector2((cx - w * 0.5f) / 1920f, 1f - (cy + h * 0.5f) / 1080f); rt.anchorMax = new Vector2((cx + w * 0.5f) / 1920f, 1f - (cy - h * 0.5f) / 1080f); rt.offsetMin = rt.offsetMax = Vector2.zero;
                Image hit = go.GetComponent<Image>(); hit.color = new Color(0f, 0f, 0f, 0f); hit.raycastTarget = true;
                Button b = go.GetComponent<Button>(); b.targetGraphic = hit; b.transition = Selectable.Transition.None; b.interactable = enabled;
                if (enabled && open != null) b.onClick.AddListener(() => open());
                Color tint = enabled ? Color.white : new Color(0.55f, 0.55f, 0.58f, 1f);
                var mg = new GameObject("Medallion", typeof(RectTransform), typeof(Image)); mg.transform.SetParent(rt, false);
                var mr = (RectTransform)mg.transform; mr.anchorMin = mr.anchorMax = new Vector2(0.5f, 1f); mr.pivot = new Vector2(0.5f, 1f); mr.sizeDelta = new Vector2(96f, 96f); mr.anchoredPosition = Vector2.zero;
                Image mi = mg.GetComponent<Image>(); mi.sprite = ring; mi.preserveAspect = true; mi.raycastTarget = false; mi.color = tint; mi.enabled = ring != null;
                Sprite shown = enabled ? EmpireSpriteLoader.Load("UI/ActivitiesHub3DV1/pieces/" + icon) : (Resources.Load<Sprite>(EmpireTerrainHome.LockIcon) ?? EmpireSpriteLoader.Load("UI/ActivitiesHub3DV1/pieces/" + icon));
                if (shown != null)
                {
                    var ig = new GameObject("Icon", typeof(RectTransform), typeof(Image)); ig.transform.SetParent(mr, false);
                    var ir = (RectTransform)ig.transform; ir.anchorMin = new Vector2(0.2f, 0.2f); ir.anchorMax = new Vector2(0.8f, 0.8f); ir.offsetMin = ir.offsetMax = Vector2.zero;
                    Image ii = ig.GetComponent<Image>(); ii.sprite = shown; ii.preserveAspect = true; ii.raycastTarget = false; ii.color = tint;
                }
                var lg = new GameObject("Label", typeof(RectTransform), typeof(Text)); lg.transform.SetParent(rt, false);
                var lr = (RectTransform)lg.transform; lr.anchorMin = new Vector2(0f, 0f); lr.anchorMax = new Vector2(1f, 0f); lr.pivot = new Vector2(0.5f, 0f); lr.sizeDelta = new Vector2(0f, 44f); lr.anchoredPosition = Vector2.zero;
                Text lt = lg.GetComponent<Text>(); lt.font = font != null ? font : MyriadOfDragons.UI.BodyFont.Regular(); lt.text = label.ToUpperInvariant();
                lt.alignment = TextAnchor.MiddleCenter; lt.fontStyle = FontStyle.Bold; lt.color = enabled ? new Color(0.96f, 0.9f, 0.74f) : new Color(0.7f, 0.7f, 0.72f); lt.raycastTarget = false;
                lt.horizontalOverflow = HorizontalWrapMode.Wrap; lt.verticalOverflow = VerticalWrapMode.Overflow; lt.resizeTextForBestFit = true; lt.resizeTextMinSize = 16; lt.resizeTextMaxSize = 24;
                var sh = lg.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(2f, -2f);
            }
            const float lx = 100f, rx = 1820f, y0 = 220f, pitch = 140f;
            Marker("Frontier", "Frontier", lx, y0, "Icon_Flag", social, () => OpenFrontierSection(Cc10SystemId.Journal));
            Marker("Tavern", "Tavern", lx, y0 + pitch, "Icon_Handshake", social, () => OpenFrontierSection(Cc10SystemId.Tavern));
            Marker("Expedition", "Expedition", lx, y0 + 3f * pitch, "Badge_Hex_Compass", social, OpenExpedition);
            Marker("Cargo", "Cargo", lx, y0 + 4f * pitch, "Icon_Crate", social, OpenExpedition);      // opens the Missions (Tavern missions board): FrontierSectionLauncher.OpenMissions via OpenExpedition()
            Marker("GuildHall", "Guild Hall", rx, y0, "Icon_Crown", social && MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Guild), OpenGuildHallEntry);
            Marker("WarRoom", "War Room", rx, y0 + pitch, "Badge_Hex_Swords", true, () => { HomePagePresenter h = FindHome(); if (h != null) h.OpenWarRoom(); });
            Marker("CommandCircuit", "Command Circuit", rx, y0 + 2f * pitch, "Icon_Gear", true, () => { HomePagePresenter h = FindHome(); if (h != null) h.OpenCommandCircuit(); });
            Marker("VeinRelay", "Vein Relay", rx, y0 + 3f * pitch, "Badge_Hex_Crystal", social && MyriadOfDragons.Metagame.ReleaseFlags.VeinRelayVisible, () => { HomePagePresenter h = FindHome(); if (h != null) h.OpenVeinRelay(); });
        }

        private static HomePagePresenter FindHome() => UnityEngine.Object.FindAnyObjectByType<HomePagePresenter>(FindObjectsInactive.Include);

        /// <summary>CR-537 step 2: opens a Frontier shell section from the Empire; Back rebuilds the Empire (the same shape as <see cref="OpenExpedition"/>).</summary>
        private void OpenFrontierSection(string section)
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled) return;
            TeardownUI();
            FrontierSectionLauncher.Open(gameObject, section, () => { BuildUI(); RefreshPanel(); });
        }

        /// <summary>
        /// CR-537 step 2: the ACTIVITY MARKERS of the approved Empire overview (UX28_MARKER_POSITIONS.json, native px on the 5760x3240 terrain): Frontier, Expedition, Guild Hall, War Room, Command Circuit, Memory Expedition, plus Tavern, Cargo, Vein Relay and World Map
        /// (the brief's list; their spots are proposals near the Frontier / Expedition / Memory markers, marked TO_REVIEW). Each marker opens its feature through the existing opener: this presenter's own Guild Hall / Expedition / Frontier routes, or HomePagePresenter's public
        /// open methods (War Room, Command Circuit, Memory Expedition) and the Home World Map route. A marker whose release flag is off is drawn locked and does nothing.
        /// </summary>
        private void BuildActivityMarkers(Font font)
        {
            if (_terrain == null) return;
            Sprite Icon(string n) => EmpireSpriteLoader.Load("UI/ActivitiesHub3DV1/pieces/" + n);
            bool social = MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled;
            void Marker(string id, string label, float x, float y, string icon, bool enabled, Action open) => _terrain.AddMarker(id, label, new Vector2(x, y), Icon(icon), enabled, open, font);
            Marker("Frontier", "Frontier", 1120f, 440f, "Icon_Flag", social, () => OpenFrontierSection(Cc10SystemId.Journal));
            Marker("Tavern", "Tavern", 1500f, 430f, "Icon_Handshake", social, () => OpenFrontierSection(Cc10SystemId.Tavern));
            Marker("Expedition", "Expedition", 2380f, 1280f, "Badge_Hex_Compass", social, OpenExpedition);
            Marker("Cargo", "Cargo", 2700f, 1340f, "Icon_Crate", social, OpenExpedition);      // Cargo opens the Missions (Tavern missions board), not the Cargo screen
            Marker("GuildHall", "Guild Hall", 3240f, 960f, "Icon_Crown", social && MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Guild), OpenGuildHallEntry);
            Marker("WarRoom", "War Room", 4120f, 1180f, "Badge_Hex_Swords", true, () => { HomePagePresenter h = FindHome(); if (h != null) h.OpenWarRoom(); });
            Marker("CommandCircuit", "Command Circuit", 1760f, 2140f, "Icon_Gear", true, () => { HomePagePresenter h = FindHome(); if (h != null) h.OpenCommandCircuit(); });
            // Memory Expedition marker: hidden in the beta (no gameplay), not drawn.
            Marker("VeinRelay", "Vein Relay", 4400f, 2260f, "Badge_Hex_Crystal", social && MyriadOfDragons.Metagame.ReleaseFlags.VeinRelayVisible, () => { HomePagePresenter h = FindHome(); if (h != null) h.OpenVeinRelay(); });
        }

        private EmpireWorldPilot _world3d;
        public EmpireWorldPilot World3DForTests => _world3d;

        /// <summary>CR-406: the pilot scene as the Home: the painted backdrop and the living sprite scene stop drawing, the real-time terrain and buildings show through, and a tap on a building takes the same route as a tap on its sprite.</summary>
        private void OpenWorld3D()
        {
            if (_world3d != null) return;
            _world3d = EmpireWorldPilot.OpenHome(OnLivingBuildingTapped);
            if (_world3d == null) return;
            EmpireWorldPilot.PageOpenGuard = () => _canvasObj == null || !_canvasObj.activeInHierarchy;      // CR-482: a page on top of the Home blocks the building pick
            Transform backdrop = _canvasObj != null ? _canvasObj.transform.Find("Background") : null;
            if (backdrop != null) backdrop.gameObject.SetActive(false);
            if (_living != null) _living.gameObject.SetActive(false);
        }

        private void OnLivingBuildingTapped(EmpireBuildingKind kind)
        {
            if (kind == EmpireBuildingKind.GuildHall && !MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Guild)) return;      // CR-424: Guild off: the Guild Hall is not tappable (no name plate, no sheet)
            _living.ShowName(kind.ToString(), EmpireBuildingRoster.Get(kind).DisplayName);   // the name shows ONLY on tap, in one plate
            if (kind == EmpireBuildingKind.GuildHall && MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Guild)) OpenGuildHallEntry();
            else OpenBuildingDetail(kind);
        }

        private void TickLiving()
        {
            if (Time.unscaledTime < _livingNextTick) return;
            _livingNextTick = Time.unscaledTime + 1f;
            PlayerProfile profile = SaveManager.SaveData;
            if (profile != null && EmpireConstructionSlots.AnyBuilding(profile))
            {
                // CR-119: every slot has its own timer; each project that finishes gets its burst
                List<EmpireConstructionState> finished = EmpireConstructionSlots.AdvanceAll(EmpireConstructionSlots.OfProfile(profile), EmpireConstructionTimer.UtcNowMs);
                if (finished.Count > 0)
                {
                    foreach (EmpireConstructionState done in finished)
                    {
                        EmpireBuildingKind? doneKind = EmpireBuildingIdMap.KindOf(done.buildingId);
                        if (doneKind.HasValue) _living.PlayUpgradeComplete(doneKind.Value.ToString(), "+Lv " + done.targetLevel);     // CR-100: burst on the building + a rising number
                        if (doneKind.HasValue && _world3d != null) _world3d.PunchBuilding(doneKind.Value, EmpireWorldPilot.CompleteHopMetres);      // CR-532: the 3D Home has no 2D burst (that scene is hidden): the finished building hops
                    }
                    RefreshLiving();
                }
                else RefreshLivingBadges(profile);
            }
            else RefreshLivingBadges(profile);
        }

        private void RefreshLiving()
        {
            PlayerProfile profile = SaveManager.SaveData;
            if (profile == null || _canvasObj == null) return;
            profile.ApplyDataToEmpire();
            RefreshAvatarSummary(profile);
            if (_goldPillText != null) _goldPillText.text = WalletFormat.Number(profile.gold);
            if (_materialsPillText != null) _materialsPillText.text = WalletFormat.Number(profile.constructionMaterials);
            EmpireConstructionService.AdvanceIfDue(profile);
            _living?.RefreshHud(profile);
            _terrain?.Refresh(profile);      // CR-537: the level on each painted plate
            _homeChrome?.Refresh(profile);
            RefreshLivingBadges(profile);
        }

        /// <summary>One small badge per building (nothing for the rest): upgrade-ready arrow, hammer + remaining time while building, collect box, lock. Reuses the painted Empire states kit icons; no resource chips.</summary>
        private void RefreshLivingBadges(PlayerProfile profile)
        {
            if (_living == null || profile == null) return;
            if (_chapterPanel != null)
            {
                // CR-207: the card shows the chapter the player is actually in (chapter 1 keeps its chain)
                var allStages = CampaignMapPresenter.GetAllStagesForTests();
                int activeChapter = EmpireChapterModel.ActiveChapter(profile, allStages);
                _chapterPanel.Refresh(profile, EmpireChapterModel.StagesOfChapter(allStages, activeChapter), activeChapter);
            }
            long now = EmpireConstructionTimer.UtcNowMs;
            foreach (EmpireBuildingKind kind in Enum.GetValues(typeof(EmpireBuildingKind)))
            {
                if (_living.BaseMode) { _living.SetPlate(kind.ToString(), EmpirePlateModel.Build(profile, kind, now)); continue; }     // CR-109: the approved medallion + name plate (+ bar and timer) from the states kit
                EmpireBuildingPlateState state = EmpireBuildingDisplay.StateOf(profile, kind);
                Sprite icon = null; string time = string.Empty;
                switch (state)
                {
                    case EmpireBuildingPlateState.UpgradeAvailable: icon = StatesKit("ES_MedallionIcon_UpgradeArrow_Red"); break;
                    case EmpireBuildingPlateState.ReadyToCollect: icon = StatesKit("ES_MedallionIcon_CollectBox"); break;
                    case EmpireBuildingPlateState.Construction:
                        icon = StatesKit("ES_MedallionIcon_Hammers");
                        int secs = EmpireBuildingPlateStates.SecondsRemaining(profile, kind, now);
#if MOD_DEMO_DATA
                        if (EmpireDemoBuildings.TryGet(kind, out EmpireDemoBuildings.Entry demo) && demo.State == EmpireBuildingPlateState.Construction) secs = demo.SecondsLeft;
#endif
                        time = EmpireConstructionTimer.FormatDuration(secs);
                        break;
                }
                if (icon == null && EmpireBuildingRoster.Get(kind).HasUpgradeLadder && EmpireUpgradeQuote.IsRequirementBlock(EmpireUpgradeQuote.For(profile, kind).Block))
                    icon = Resources.Load<Sprite>("UI/Empire/States/Icon_Locked_Cutout");   // EMP-8: the Icons3D lock has an opaque grey square; this is the same art with the background cut out
                _living.SetBadge(kind.ToString(), icon, time);
            }
        }

        /// <summary>CR-123: tests that need the classic Castle / Barracks / Gate rows (the fallback map) set this; with the living scene art present (always, in a real build) the rows are not built.</summary>
        public static bool ForceClassicMapForTests;

        private void BuildUI()
        {
            TeardownUI();
            CampaignMapPresenter.CleanupStaleMetagameCanvases(true);      // CR-598: never the live Empire canvas of the presenter being (re)opened

            Canvas canvas = UISharedFoundation.CreateScreenCanvas("EmpireCanvas", new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            LocaleFitScan.Attach(_canvasObj, "Home");      // CR-586: long-language texts on the Empire canvas fit their boxes (no CinzelScreenSkin on this canvas)
            BuildCount++;
            _rootCanvasGroup = _canvasObj.AddComponent<CanvasGroup>();

            // Approved text-free city backdrop (same asset Home, Expedition and Settings bind).
            // Deliberately NOT UI/RevampV2Approved/Empire/empire_v2: that PNG is a flattened mockup
            // with the old "EMPIRE OVERVIEW" title, subtitle, left rail, Return-to-Home, notifications
            // panel and bottom building bar baked in, which rendered as a second, dead shell behind
            // the runtime header/controls.
            // Non-raycastable: this is decoration covering the entire 1920x1080 canvas, and
            // CreateFullscreenBackground leaves raycastTarget at Unity's default true. On a
            // fullscreen screen that turns the whole surface into one graphic that absorbs
            // every tap the controls above it do not claim first - a real Empire UI regression
            // (VS-REVAMPV2-009), not a style preference. Proven by
            // EmpireLayoutTests.Empire_Background_BindsTheApprovedTextFreeCityBackdrop.
            Image backdrop = UISharedFoundation.CreateFullscreenBackground(
                _canvasObj.transform, "UI/Backdrops/Zihan_City_NO NAMES", new Color(0.12f, 0.11f, 0.16f));
            backdrop.raycastTarget = false;

            BuildHeader();
            // EMP-2: the living scene replaces the scrapped map visual (D203); the old building art well / construction panel stays only as a fallback when the scene art is missing.
            if (EmpireLivingSceneView.Available() && !ForceClassicMapForTests)
            {
                BuildLivingScene();
                // CR-92: a transparent HUD row over the scene (no black band): the header keeps its back button, title, wallet and AVATAR button
                Transform hdr = _canvasObj.transform.Find("EmpireHeader");
                if (hdr != null) { Image hi = hdr.GetComponent<Image>(); if (hi != null) { hi.sprite = null; hi.color = Color.clear; } }
            }
            else
            {
                BuildBuildingArtWell();
                BuildConstructionPanel();
            }

            // CR-145: the Empire's dust + mist ABOVE the map (inside the living scene, below the HUD), press feedback and shine on every plate of the screen
            if (_living != null) { ScreenMotion.Attach(_living.transform, AmbientPreset.DustMist, onTop: true); EmpireAn7bOverlays.Add(_living.transform); }      // CR-152: AN-7B overlays (fog + shimmer on; rain, snow, leaves behind ScreenMotion switches, OFF)
            ScreenMotion.AddPress(_canvasObj.transform); ScreenMotion.AddShine(_canvasObj.transform);

            // CC9 metagame transition slice: entry fade / loading-to-content handoff. Content is
            // already fully built above (this presenter has no async loading phase) - the canvas
            // simply reveals it over a short, bounded fade rather than popping in fully formed.
            // Application.isPlaying-gated: coroutines never run in EditMode, so every existing
            // structural test that reads this screen via transform.Find/GetComponent immediately
            // after BuildUI() sees the same content it always has, at CanvasGroup's untouched
            // default alpha of 1 - this is purely additive in EditMode.
            if (Application.isPlaying)
            {
                StartCoroutine(ScreenTransitionPresentation.FadeInGated(
                    _rootCanvasGroup, ScreenTransitionPresentation.EntryFadeMs, MotionPolicy.ReduceMotion));
                if (_homeChrome != null && _homeChrome.Root != null) StartCoroutine(EmpireEntryMotion.Run((RectTransform)_homeChrome.Root.transform));      // CR-532: the HUD rises and settles as the screen opens
            }
        }

        /// <summary>CC9 back-navigation transition: a short exit fade, then the real teardown and
        /// callback - same pattern as every other Reduced-Motion-aware presentation coroutine in
        /// this codebase (see ScreenTransitionPresentation's own doc comment). EditMode/no-root-
        /// group callers get the exact same synchronous TeardownUI()+invoke as before this slice;
        /// only real Play Mode gets the fade.</summary>
        private void HandleBackToHome()
        {
            if (!Application.isPlaying || _rootCanvasGroup == null)
            {
                TeardownUI();
                _onBackToHome?.Invoke();
                return;
            }

            CanvasGroup group = _rootCanvasGroup;
            StartCoroutine(ScreenTransitionPresentation.FadeOutThenInvoke(
                group, ScreenTransitionPresentation.BackNavExitMs, MotionPolicy.ReduceMotion,
                () =>
                {
                    TeardownUI();
                    _onBackToHome?.Invoke();
                }));
        }

        // CR-16: Shop kit plates for the header buttons (sliced at runtime from the approved Shop pieces) and Cinzel for the header text.
        private static readonly System.Collections.Generic.Dictionary<string, Sprite> HeaderPlateCache = new System.Collections.Generic.Dictionary<string, Sprite>();

        private static Sprite SlicedKitPlate(string piece, float border, string folder = "UI/ShopKit/")
        {
            if (HeaderPlateCache.TryGetValue(folder + piece, out Sprite cached) && cached != null) return cached;
            Sprite src = Resources.Load<Sprite>(folder + piece);
            if (src == null) return null;
            Sprite sliced = Sprite.Create(src.texture, src.rect, new Vector2(0.5f, 0.5f), src.pixelsPerUnit, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sliced.name = piece + "_sliced";
            HeaderPlateCache[folder + piece] = sliced;
            return sliced;
        }

        /// <summary>Dark Shop plate on a header button (replaces the plain nav tile); returns false (leaving the old look) if the piece is missing.</summary>
        private static bool ApplyHeaderPlate(Image img, Text label)
        {
            Sprite plate = SlicedKitPlate("Shop_Stamina_BuyNextBanner_Empty", 10f);
            if (plate == null) return false;
            img.sprite = plate; img.type = Image.Type.Sliced; img.color = new Color(1f, 1f, 1f, 1f);
            Font cinzel = HomeArtBoundLayout.CinzelBold();
            if (cinzel != null && label != null) label.font = cinzel;
            return true;
        }

        private void BuildHeader()
        {
            GameObject topBar = new GameObject("EmpireHeader", typeof(RectTransform), typeof(Image));
            topBar.transform.SetParent(_canvasObj.transform, false);
            Image topBg = topBar.GetComponent<Image>();
            topBg.raycastTarget = false;
            if (!HomeV3UiLibrary.TryApplyHeaderFrame(topBg))
            {
                Color headerColor = UIFrozenTokens.ColorHeader;
                // Opaque: at 0.92 the approved backdrop's baked "EMPIRE OVERVIEW" title ghosted through
                // beside the runtime EMPIRE title - a second, stale header layer.
                topBg.color = new Color(headerColor.r, headerColor.g, headerColor.b, 1f);
            }
            RectTransform topRect = topBar.GetComponent<RectTransform>();
            topRect.anchorMin = new Vector2(0f, 1f);
            topRect.anchorMax = Vector2.one;
            topRect.pivot = new Vector2(0.5f, 1f);
            topRect.sizeDelta = new Vector2(0f, 144f); // UIUX handoff: header content spans y=48..144 (Back 64px, title lane 96px)

            // The one shared Back (48,32,160x96) inside the 144 px header; the name stays "Btn_Back" because tests and routes look it up.
            UiBackButton.Create(topBar.transform, HandleBackToHome, "Btn_Back");

            Text title = UISharedFoundation.CreateText(topBar.transform, "Title", "EMPIRE", UITextRole.Display,
                TextAnchor.MiddleLeft, Color.white, true, new Vector2(220f, 60f));
            title.fontSize = 32;
            title.fontStyle = FontStyle.Bold;
            RectTransform titleRect = title.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 0.5f);
            titleRect.anchorMax = new Vector2(0f, 0.5f);
            titleRect.pivot = new Vector2(0f, 0.5f);
            titleRect.anchoredPosition = new Vector2(224f, -24f); // UIUX handoff: title/identity lane (224,48,1030,96)
            titleRect.sizeDelta = new Vector2(220f, 60f);

            _avatarSummaryText = UISharedFoundation.CreateText(topBar.transform, "AvatarSummary", "Avatar L1",
                // Band grown 36 -> 60: at 24px bold this summary wraps to two lines (measured 55px
                // against a 36px band), so the box grows rather than the type shrinking - the 22px
                // font floor holds and height overflows are fixed by the surface, not the font.
                UITextRole.Body, TextAnchor.MiddleLeft, Color.white, true, new Vector2(360f, 60f));
            _avatarSummaryText.fontSize = 22;
            _avatarSummaryText.horizontalOverflow = HorizontalWrapMode.Overflow; // one intentional compact line
            _avatarSummaryText.verticalOverflow = VerticalWrapMode.Overflow;
            _avatarSummaryText.fontStyle = FontStyle.Bold;
            RectTransform avatarRect = _avatarSummaryText.rectTransform;
            avatarRect.anchorMin = new Vector2(0f, 0.5f);
            avatarRect.anchorMax = new Vector2(0f, 0.5f);
            avatarRect.pivot = new Vector2(0f, 0.5f);
            avatarRect.anchoredPosition = new Vector2(450f, -24f);
            // 36 -> 60: this line OVERRIDES the size passed to CreateText above, so it is the
            // band the geometry gate actually measures. At 24px bold the summary wraps to two
            // lines (55px measured), so the box grows; the font floor is untouched.
            avatarRect.sizeDelta = new Vector2(380f, 60f);

            if (_onOpenAvatar != null)
            {
                // Visible HomeV3 nav affordance (was invisible hit-only).
                GameObject avatarBtnObj = new GameObject("OpenAvatarButton", typeof(RectTransform), typeof(Image), typeof(Button));
                avatarBtnObj.transform.SetParent(topBar.transform, false);
                Image avatarBtnImg = avatarBtnObj.GetComponent<Image>();
                avatarBtnImg.color = HexColor("#1A3A4A");
                Button avatarBtn = avatarBtnObj.GetComponent<Button>();
                // EMP-8: the approved Empire states kit button plate (painted, not the flat dark header plate)
                Sprite avatarPlate = SlicedKitPlate("ES_Upgrade_UpgradeButton_Empty", 30f, "UI/EmpireStatesKit/");
                bool avatarBtnImgPlate = avatarPlate != null;
                if (avatarBtnImgPlate) { avatarBtnImg.sprite = avatarPlate; avatarBtnImg.type = Image.Type.Sliced; avatarBtnImg.color = Color.white; }
                else avatarBtnImgPlate = ApplyHeaderPlate(avatarBtnImg, null);
                if (!avatarBtnImgPlate) HomeV3UiLibrary.ApplyNavTileButton(avatarBtn, avatarBtnImg);
                avatarBtn.onClick.AddListener(() =>
                {
                    TeardownUI();
                    _onOpenAvatar.Invoke();
                });
                RectTransform hitRect = avatarBtnObj.GetComponent<RectTransform>();
                hitRect.anchorMin = new Vector2(0f, 0.5f);
                hitRect.anchorMax = new Vector2(0f, 0.5f);
                hitRect.pivot = new Vector2(0f, 0.5f);
                hitRect.anchoredPosition = new Vector2(830f, -24f);
                hitRect.sizeDelta = new Vector2(150f, 64f);
                if (!avatarBtnImgPlate) UISharedFoundation.AddLocalGradientScrim(avatarBtnObj.transform, Vector2.zero, new Vector2(140f, 56f), UISharedFoundation.GradientDirection.TopToBottom, 0.95f);
                Text avatarLabel = UISharedFoundation.CreateText(avatarBtnObj.transform, "ActionLabel", "AVATAR",
                    UITextRole.Body, TextAnchor.MiddleCenter, Color.white, true, new Vector2(120f, 36f));
                avatarLabel.fontSize = 28;
                avatarLabel.fontStyle = FontStyle.Bold;
                if (HomeArtBoundLayout.CinzelBold() != null) avatarLabel.font = HomeArtBoundLayout.CinzelBold();
                UISharedFoundation.StretchFull(avatarLabel.rectTransform);
                avatarBtnObj.AddComponent<InteractionStateController>().Tier = UIDesignTokens.FrameTier.Tier3Utility;
            }

            // CR-49 (N-09): ONE Empire Expedition entry on this screen - the EMPIRE EXPEDITION marker on the terrain; the duplicate header button is gone.

            GameObject resourceGroup = new GameObject("ResourceGroup", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            resourceGroup.transform.SetParent(topBar.transform, false);
            RectTransform resRect = resourceGroup.GetComponent<RectTransform>();
            resRect.anchorMin = new Vector2(1f, 0.5f);
            resRect.anchorMax = new Vector2(1f, 0.5f);
            resRect.pivot = new Vector2(1f, 0.5f);
            // -30 -> -90: measured 2026-08-28 (UiGeometryRegressionTests, OFFCANVAS) - the gold
            // pill's own ResourceTextPlate scrim (HomeV3UiLibrary.CreateResourcePill, not owned
            // by this seat) rendered its right edge 49.8px past the real canvas edge at -30. The
            // scrim itself is correctly centered within the pill's own local bounds; this group's
            // real WORLD position was simply anchored too close to the screen edge for that pill
            // width (190) to clear it. Shifted 60px further inward for real margin (measured
            // after: right edge safely inside canvas, see commit evidence).
            resRect.anchoredPosition = new Vector2(-48f, -8f);
            resRect.sizeDelta = new Vector2(592f, 64f); // UIUX handoff: resource/status strip (1280,48,592,64)
            HorizontalLayoutGroup hlg = resourceGroup.GetComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.spacing = 12f;
            hlg.childControlWidth = false;

            PlayerProfile profile = SaveManager.SaveData;
            int gold = profile != null ? profile.gold : 0;
            _goldPillText = HomeV3UiLibrary.CreateResourcePill(resourceGroup.transform, "home_resource_gold_pill_v3", "Gold", WalletFormat.Number(gold), 190f);
            // Upgrades cost Materials as well as Gold, so both are on screen where the player decides.
            int materials = profile != null ? profile.constructionMaterials : 0;
            _materialsPillText = HomeV3UiLibrary.CreateResourcePill(resourceGroup.transform, "home_resource_gold_pill_v3", "Materials", WalletFormat.Number(materials), 210f);
            SetPillIcon(_goldPillText, "ES_HUD_Gold_CoinIcon");
            SetPillIcon(_materialsPillText, "ES_HUD_Materials_IngotIcon");
            RefreshAvatarSummary(profile);
        }

        /// <summary>CR-45: the kit's gold / materials icon sits left of the pill label (replacing any icon the shared pill already drew); the two wells are unchanged.</summary>
        private static void SetPillIcon(Text valueText, string kitPiece)
        {
            Sprite icon = StatesKit(kitPiece);
            if (valueText == null || icon == null) return;
            Transform plate = valueText.transform.parent;
            Transform label = plate != null ? plate.Find("ResourceLabel") : null;
            Transform old = plate != null ? plate.Find("ResourceIcon") : null;
            bool hadIcon = old != null;
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("ResourceIcon", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(plate, false);
            RectTransform ir = go.GetComponent<RectTransform>();
            ir.anchorMin = ir.anchorMax = new Vector2(0f, 0.5f); ir.pivot = new Vector2(0f, 0.5f);
            ir.sizeDelta = new Vector2(38f, 38f); ir.anchoredPosition = new Vector2(6f, 0f);
            Image img = go.GetComponent<Image>(); img.sprite = icon; img.preserveAspect = true; img.raycastTarget = false;
            if (label != null && !hadIcon) ((RectTransform)label).anchoredPosition += new Vector2(40f, 0f);
        }

        private void BuildBuildingArtWell()
        {
            GameObject art = new GameObject("BuildingArt", typeof(RectTransform), typeof(Image));
            art.transform.SetParent(_canvasObj.transform, false);
            _buildingArtImage = art.GetComponent<Image>();
            _buildingArtImage.preserveAspect = true;
            _buildingArtImage.raycastTarget = false; // decorative; the presenter owns every control
            RectTransform r = art.GetComponent<RectTransform>();
            // Central selected-building composition (UIUX Empire replacement): inside detail/content (384,136,976,872).
            r.anchorMin = new Vector2(1540f / 1920f, 1f - 480f / 1080f);
            r.anchorMax = new Vector2(1860f / 1920f, 1f - 180f / 1080f);
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
            RefreshBuildingArt(SaveManager.SaveData);
        }

        private static readonly System.Collections.Generic.Dictionary<string, Sprite> PictureCrops =
            new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>The approved render is a full 1672x941 building-detail mock (baked UPGRADE button, [runtime] rows,
        /// variant strip). Only its building picture belongs in the artwork well, so that region of the SAME approved
        /// texture is shown; the baked, non-interactive controls around it are never drawn.
        /// Crop rects are top-left pixels inside the render (inside the picture's own frame).</summary>
        private static Sprite PictureOnly(Sprite full, string artName)
        {
            if (full == null) return null;
            if (PictureCrops.TryGetValue(artName, out Sprite cached) && cached != null) return cached;
            RectInt crop = artName == GateArt ? new RectInt(56, 120, 472, 340)
                : artName.StartsWith("barracks") ? new RectInt(80, 150, 360, 360) // the building emblem only, not the mock's baked labels
                : new RectInt(52, 120, 744, 486);
            Texture2D tex = full.texture;
            float bottom = tex.height - (crop.y + crop.height);
            if (crop.x < 0 || bottom < 0 || crop.xMax > tex.width) return full;
            Sprite picture = Sprite.Create(tex, new Rect(crop.x, bottom, crop.width, crop.height), new Vector2(0.5f, 0.5f), full.pixelsPerUnit);
            picture.name = artName + "_picture";
            PictureCrops[artName] = picture;
            return picture;
        }

        private void RefreshBuildingArt(PlayerProfile profile)
        {
            if (_buildingArtImage == null) return;
            string artName = _selectedKind == EmpireBuildingKind.Barracks ? "barracks_high_fidelity_v1"
                : _selectedKind == EmpireBuildingKind.Gate ? GateArt
                : CastleArt;
            Sprite sprite = PictureOnly(Resources.Load<Sprite>(BuildingArtResourceFolder + artName), artName);
            // No approved render imported: draw nothing rather than a placeholder box.
            _buildingArtImage.sprite = sprite;
            _buildingArtImage.enabled = sprite != null;
        }

        private void BuildConstructionPanel()
        {
            GameObject empireRoot = new GameObject("EmpireConstructionRoot", typeof(RectTransform), typeof(Image));
            empireRoot.transform.SetParent(_canvasObj.transform, false);
            Image empireBg = empireRoot.GetComponent<Image>();
            empireBg.raycastTarget = false;
            RectTransform empireRect = empireRoot.GetComponent<RectTransform>();
            // Fill the working area under the 100px header (y≈0.907–1.0). The old 0.12–0.82 band
            // left unused strips above and below, and status/collect overlapped the Gate row.
            empireRect.anchorMin = new Vector2(32f / 1920f, 1f - 1008f / 1080f); // UIUX Empire replacement region (32,136)-(1888,1008)
            // 0.88 (pre-existing) sat close enough to the header's fixed 100px height that the
            // panel's real world rect crept into Btn_Back's - invisible while this panel was a
            // flat, sprite-less color fill (EmpireLayoutTests' art/button overlap check only
            // considers Images with a sprite), surfaced once ApplyFramedPanel gave it a real
            // bordered sprite. 0.85 restores real clearance.
            empireRect.anchorMax = new Vector2(1888f / 1920f, 1f - 136f / 1080f);
            empireRect.offsetMin = Vector2.zero;
            empireRect.offsetMax = Vector2.zero;

            // MS-METAGAME-RUNTIME-GAPS: scrollable Empire overview. EmpireConstructionRoot is the
            // ScrollRect's real content - every existing building/chip child keeps the exact same
            // anchors it already had (all normalized relative to THIS rect via PlaceRootRect's own
            // "root spans (32,136,1856,872)" math above), so nothing here moves a single existing
            // hit area, route, or Find("EmpireConstructionRoot/...") path (production or test) by
            // even one pixel today - empireRect's own anchor/offset stretch is untouched. This is a
            // real, wired ScrollRect (see EmpireScrollRectForTests), not a decorative stub: it only
            // has nothing to scroll today because every approved building already fits the fixed
            // region above, exactly as MS-EMPIRE-RESEARCH-BUILDINGS-001's audit found - the moment a
            // future approved building makes that region taller than the canvas, this same
            // ScrollRect clips and scrolls it for free, with no further wiring.
            _empireCanvasRectMask = _canvasObj.AddComponent<RectMask2D>();
            _empireScrollRect = _canvasObj.AddComponent<ScrollRect>();
            _empireScrollRect.content = empireRect;
            _empireScrollRect.horizontal = false;
            _empireScrollRect.vertical = true;
            _empireScrollRect.movementType = ScrollRect.MovementType.Clamped;
            _empireScrollRect.inertia = false;
            // The canvas-root ScrollRect has nothing to scroll (its content already fits the canvas) and no viewport, so it is
            // not an input surface. The real, bounded terrain scroll owner is EmpireWorldScroll inside the world viewport.
            _empireScrollRect.enabled = false;

            // Applied AFTER final positioning, not before: ApplyFramedPanel's 9-slice border-fit
            // math (UISharedFoundation.FitSlicedBorderToRect) reads the rect's live size at call
            // time - applying it while empireRoot was still at Unity's default 100x100 would have
            // fit the border against that stale size instead of this panel's real final one.
            // UIUX handoff: one restrained surface - a flat token plate, not an ornate bordered frame.
            Color rootPlate = UIFrozenTokens.ColorPanel;
            // No visible plate: a 0.35 tint over (32,136)-(1888,1008) drew a darker rectangle on the full-screen city backdrop, a seam round
            // the world viewport (owner screenshot 10_Empire, 2026-10-08). The Image stays (alpha 0) as the root's layout/graphic anchor.
            empireBg.color = new Color(rootPlate.r, rootPlate.g, rootPlate.b, 0f);

            Text subtitle = UISharedFoundation.CreateText(empireRoot.transform, "EmpireSubtitle",
                "Castle · Barracks · Gate", UITextRole.Body, TextAnchor.MiddleLeft, Color.white,
                true, new Vector2(800f, 36f));
            subtitle.fontSize = 24;
            subtitle.fontStyle = FontStyle.Bold;
            UISharedFoundation.AddLocalGradientScrim(subtitle.transform, Vector2.zero, new Vector2(400f, 36f), UISharedFoundation.GradientDirection.TopToBottom, 0.95f);
            SetNormalizedRect(subtitle.rectTransform, 0.03f, 0.93f, 0.50f, 0.99f);

            BuildZoomControl(empireRoot.transform);
            CreateBuildingRow(empireRoot.transform, "CastleRow", "UpgradeCastleButton",
                EmpireBuildingKind.Castle, 0.64f, 0.84f, OnUpgradeCastle);
            CreateBuildingRow(empireRoot.transform, "BarracksRow", "UpgradeBarracksButton",
                EmpireBuildingKind.Barracks, 0.41f, 0.60f, OnUpgradeBarracks);
            CreateBuildingRow(empireRoot.transform, "GateRow", "UpgradeGateButton",
                EmpireBuildingKind.Gate, 0.19f, 0.38f, OnUpgradeGate);

            // CC12-MS-EMPIRE-WORLD-VIEWPORT: the approved Empire art dependency is resolved
            // (Assets/Resources/UI/Backdrops/Zihan_City_NO NAMES.jpg, 3840x2160). Replaces the flat
            // RemainingStructuresStrip tile rail with a real pannable world viewport - same ten
            // building destinations, same click routing (Academy -> real Research,
            // Castle/Barracks/Gate/Embassy/Prison/Storage/TrainingGrounds/Quarry/TreeOfKnowledge ->
            // the existing OpenBuildingDetail popup), just reached by tapping a marker over the
            // actual world art instead of a flat strip. CastleRow/BarracksRow/GateRow's own inline
            // Gold-upgrade mechanics above are real gameplay UI, not navigation, and are untouched.
            BuildEmpireWorldViewport(empireRoot.transform);

            // State atmosphere overlays (Empire_Building_Detail_State_Assets_2026-09-23) - non-raycast,
            // above the shell/backdrop and below the runtime status/detail text and the Collect button's
            // own label, exactly the layering the handoff specifies. Both start disabled; RefreshPanel
            // toggles them with the exact same construction-status condition that already governs the
            // text/button they sit behind, so the overlay can never show a state the runtime disagrees
            // with. Reduced Motion picks the static sibling via EmpireStateArtSet, same rule as Battle's
            // own state atmosphere (BattleArtSet).
            _constructionStateOverlay = CreateStateOverlay(empireRoot.transform, "StateAtmosphere_Construction",
                EmpireDetailAtmosphere.Construction, 0.03f, 0.045f, 0.68f, 0.135f);
            _collectStateOverlay = CreateStateOverlay(empireRoot.transform, "StateAtmosphere_Collect",
                EmpireDetailAtmosphere.Collect, 0.71f, 0.01f, 0.97f, 0.215f);

            _empireStatusText = UISharedFoundation.CreateText(empireRoot.transform, "EmpireStatus", "",
                UITextRole.Body, TextAnchor.MiddleLeft, Color.white, true, new Vector2(1200f, 48f));
            _empireStatusText.fontSize = 24;
            _empireStatusText.fontStyle = FontStyle.Bold;
            // Best-fit, not a fixed size: dynamic status content ("QUEUE - empty - One project at
            // a time...") wraps to 2 lines at 24pt bold and MEASURED 55.0px against a 31.8px band
            // (23.2px over) - UiGeometryRegressionTests. The band is thin by design (0.095-0.13,
            // see the collision-fix comment above); shrinking the text to actually fit it is
            // smaller and safer than reopening that band-height decision.
            //
            // resizeTextMaxSize must itself be small enough to genuinely fit the band, not just
            // resizeTextForBestFit=true with the old fontSize as the ceiling: MEASURED that
            // Text.preferredHeight (what this project's own overflow auditor reads) calls
            // GetGenerationSettings with height=0, which cannot search within the real band height
            // and effectively falls back to resizeTextMaxSize as the "worst case" size - so a
            // ceiling left at the original overflowing fontSize still reads as unfixed even with
            // best-fit enabled. 31.8/55.0 * 24 =~ 13.9; 13 leaves margin for the two-line wrap.
            _empireStatusText.resizeTextForBestFit = true;
            _empireStatusText.resizeTextMinSize = 12;
            _empireStatusText.resizeTextMaxSize = 13;
            // Bottom-label collision fix: this band used to be 0.12-0.20, which shared its full
            // 0.02-0.11 y-range with RemainingStructuresStrip below (both drawn full/near-full
            // width) - ActiveProjectDetail and EmpireMessage sat directly under the structure
            // tiles, real visual overlap the overlap-only-checks-sprited-Images-over-Buttons test
            // (EmpireLayoutTests) never caught. Status/Detail/Message now stack in their own
            // band (0.005-0.13) strictly ABOVE the strip (0.14-0.215); Collect moved to its own
            // right-hand column so it never shares a row with the strip either.
            SetNormalizedRect(_empireStatusText.rectTransform, 0.03f, 0.095f, 0.68f, 0.13f);

            _projectDetailText = UISharedFoundation.CreateText(empireRoot.transform, "ActiveProjectDetail", "",
                UITextRole.Body, TextAnchor.MiddleLeft, Color.white, true, new Vector2(900f, 40f));
            _projectDetailText.fontSize = 24;
            _projectDetailText.fontStyle = FontStyle.Bold;
            // Goal line / active project: two best-fit lines (the goal states cost, timer, prerequisite and unlock).
            _projectDetailText.resizeTextForBestFit = true;
            _projectDetailText.resizeTextMinSize = 12;
            _projectDetailText.resizeTextMaxSize = 16;
            _projectDetailText.horizontalOverflow = HorizontalWrapMode.Wrap;
            SetNormalizedRect(_projectDetailText.rectTransform, 0.03f, 0.048f, 0.68f, 0.094f);

            _empireMessageText = UISharedFoundation.CreateText(empireRoot.transform, "EmpireMessage", "",
                UITextRole.Body, TextAnchor.MiddleLeft, Color.white, true, new Vector2(500f, 48f));
            _empireMessageText.fontSize = 24;
            _empireMessageText.fontStyle = FontStyle.Bold;
            // Feedback / blocked-reason line (what to do next, where Materials come from): two best-fit lines.
            _empireMessageText.resizeTextForBestFit = true;
            _empireMessageText.resizeTextMinSize = 12;
            _empireMessageText.resizeTextMaxSize = 16;
            _empireMessageText.horizontalOverflow = HorizontalWrapMode.Wrap;
            SetNormalizedRect(_empireMessageText.rectTransform, 0.03f, 0.004f, 0.68f, 0.046f);

            // Right-hand column (x 0.71-0.97) never shared by Status/Detail/Message (x 0.03-0.68)
            // or by the narrowed RemainingStructuresStrip (x 0.03-0.68) - full-height button, no
            // more sharing a row with structure tiles.
            _empireCollectButtonRoot = CreateActionButton(empireRoot.transform, "CollectConstructionButton",
                "COLLECT", 0.71f, 0.01f, 0.97f, 0.215f, OnCollectConstruction, primary: true);

            ApplyEmpireShellLayout(empireRoot.transform);
        }

        // ---- UIUX Empire replacement geometry (1920x1080 top-left px) ----
        private static void PlaceRoot(Transform root, string path, float x, float y, float w, float h)
        {
            Transform t = root.Find(path);
            if (t == null) return;
            PlaceRootRect((RectTransform)t, x, y, w, h);
        }

        private static void PlaceRootRect(RectTransform rt, float x, float y, float w, float h)
        {
            // root spans (32,136,1856,872)
            rt.anchorMin = new Vector2((x - 32f) / 1856f, 1f - (y + h - 136f) / 872f);
            rt.anchorMax = new Vector2((x + w - 32f) / 1856f, 1f - (y - 136f) / 872f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private Text _queueSummaryText;
        private Text _selectedTitleText;
        private readonly System.Collections.Generic.List<CanvasGroup> _actionLane = new System.Collections.Generic.List<CanvasGroup>();

        private static CanvasGroup LaneGroup(GameObject go)
        {
            CanvasGroup g = go.GetComponent<CanvasGroup>();
            return g != null ? g : go.AddComponent<CanvasGroup>();
        }

        /// <summary>While a building popup is open, the underlying Upgrade / Details / queue lane is neither visible nor
        /// raycastable: the popup owns the single Upgrade/state action.</summary>
        private void SetActionLaneVisible(bool visible)
        {
            foreach (CanvasGroup g in _actionLane)
            {
                if (g == null) continue;
                g.alpha = visible ? 1f : 0f;
                g.blocksRaycasts = visible;
                g.interactable = visible;
            }
        }

        /// <summary>Measured Empire layout (EMPIRE_BUILDING_DETAIL_MEASURED_UI_CLEANUP_HANDOFF): artwork (64,176,552,566), rail
        /// (64,760,552,96), detail surface (640,176,744,566), action region (1416,176,440,566), footer (64,900,1792,96).</summary>
        private void ApplyEmpireShellLayout(Transform root)
        {
            // APPROVED_PRODUCTION overview (empire_revamp_v2, owner-approved 2026-09-02): the art is the visual castle/city map,
            // the left navigation, the notification area and the bottom building selector. Runtime adds only invisible hit
            // areas over that art (routing to the existing building popup / destinations); every data-bearing control lives in
            // the popup (X, Upgrade, requirements) or the existing header. Nothing here duplicates the baked art.
            Transform sub = root.Find("EmpireSubtitle");
            if (sub != null) sub.gameObject.SetActive(false);
            if (_buildingArtImage != null) _buildingArtImage.gameObject.SetActive(false);

            _actionLane.Clear();
            // Rows stay as inactive data holders (their summaries, costs and Upgrade handlers are unchanged; the popup drives them).
            float holderY = 300f;
            foreach (string rn in new[] { "CastleRow", "BarracksRow", "GateRow" })
            {
                Transform row = root.Find(rn);
                if (row == null) continue;
                PlaceRootRect((RectTransform)row, 64f, holderY, 200f, 40f);
                holderY += 48f;
                row.gameObject.SetActive(false);
            }
            foreach (string n in new[] { "EmpireStatus", "ActiveProjectDetail", "EmpireMessage" })
            {
                Transform t = root.Find(n);
                if (t == null) continue;
                PlaceRoot(root, n, 320f, holderY, 300f, 40f);
                holderY += 48f;
                t.gameObject.SetActive(false);
            }
            // Footer building selector (all ten non-guild buildings), above the Collect / chip band.
            PlaceRoot(root, "RemainingStructuresStrip", 64f, 726f, 1476f, 146f);
            Transform structures = root.Find("RemainingStructuresStrip");
            if (structures != null) structures.gameObject.SetActive(true);

            // Destinations that the approved art does not carry stay reachable in one dedicated
            // right-side rail. All eight existing routes share the same two-column geometry;
            // leaving the later chips in their authored horizontal anchors was the source of the
            // Guild Hall / World Map / Command overlap and stale raycast regions.
            // Four rows of 56px hit regions need a real vertical rhythm; the previous 256px
            // rail compressed each row below the minimum on the runtime-scaled Empire canvas.
            // Keep the rail inside the approved world extent while giving its eight existing
            // routes independent readable targets.
            // CR-23 (D51): the fixed FRONTIER chip is gone (it is a map marker on the terrain now). The small +/- zoom control sits bottom-right inside the safe area.
            PlaceRoot(root, "ZoomControl", 1736f, 928f, 136f, 64f);

            // Collect stays reachable (only while a project is ready), bottom-left.
            PlaceRoot(root, "CollectConstructionButton", 64f, 880f, 300f, 80f);
            if (_empireCollectButtonRoot != null) _actionLane.Add(LaneGroup(_empireCollectButtonRoot));
            PlaceRoot(root, "StateAtmosphere_Construction", 64f, 880f, 300f, 80f);
            PlaceRoot(root, "StateAtmosphere_Collect", 64f, 880f, 300f, 80f);
            if (_constructionStateOverlay != null) _constructionStateOverlay.enabled = false;
            // D43: the invisible left-nav hit areas (Overview / Research) are removed; Research opens from the Academy plate.
        }

        /// <summary>The canonical Research surface for a single player: the same
        /// Cc10SystemId.IndividualResearch section the World Map chip's Cc10Frontier shell
        /// already renders (real rows, real hub/drill navigation, real costs/timers/prerequisites
        /// from the server - nothing invented here). Guild Hall's own Research listing stays
        /// separate, reading GetGuildHallManagement.guild.research directly
        /// (GuildHallManagementPresenter) rather than this per-player section.</summary>
        private void OpenCc10FrontierOnResearch()
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled) return; // CR-71
            OpenCc10Frontier();
            GetComponent<Cc10FrontierPresenter>()?.SelectSection(Cc10SystemId.IndividualResearch);
        }

        public Cc10FrontierPresenter OpenCc10FrontierOnResearchForTests(Cc10FrontierClient testClient = null)
        {
            if (testClient == null)
            {
                OpenCc10FrontierOnResearch();
                return GetComponent<Cc10FrontierPresenter>();
            }
            var host = OpenCc10FrontierForTests(testClient);
            host.SelectSection(Cc10SystemId.IndividualResearch);
            return host;
        }

        /// <summary>Exposed for tests: the left-menu items, their state and hit areas.</summary>

        private static string FirstSentence(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            int cut = text.IndexOf(". ", System.StringComparison.Ordinal);
            return cut > 0 ? text.Substring(0, cut + 1) : text;
        }

        private void RefreshQueueSummary()
        {
            if (_queueSummaryText == null) return;
            // ONE short status line for the selected building (min 20px): the blocker, the running project, or "Upgrade ready".
            string project = _projectDetailText != null ? _projectDetailText.text : string.Empty;
            string message = FirstSentence(_empireMessageText != null ? _empireMessageText.text : string.Empty);
            string status = _empireStatusText != null ? _empireStatusText.text : string.Empty;
            bool queued = !string.IsNullOrEmpty(status) && status.IndexOf("empty", System.StringComparison.OrdinalIgnoreCase) < 0;
            string freeSlot = EmpireFreeSlotLine.For(MyriadOfDragons.Data.SaveManager.SaveData);      // CR-139
            string line = queued ? FirstSentence(project.Length > 0 ? project : status)
                : freeSlot != null ? freeSlot
                : !string.IsNullOrEmpty(message) ? message : "Upgrade ready";
            _queueSummaryText.text = line;
        }


        /// <summary>One selected state: the rail tile, the centre composition and the action lane all follow it.</summary>
        private void SelectBuilding(EmpireBuildingKind kind)
        {
            _selectedKind = kind;
            if (_canvasObj == null) return;
            Transform root = _canvasObj.transform.Find("EmpireConstructionRoot");
            if (root == null) return;
            foreach (var pair in new[] { ("CastleRow", EmpireBuildingKind.Castle), ("BarracksRow", EmpireBuildingKind.Barracks), ("GateRow", EmpireBuildingKind.Gate) })
            {
                Transform row = root.Find(pair.Item1);
                if (row != null) row.gameObject.SetActive(false); // rows are data holders under the approved overview
            }
            foreach (var kv in _railTiles)
                if (kv.Value != null)
                    kv.Value.color = kv.Key == kind ? new Color(0.16f, 0.3f, 0.26f, 0.95f) : new Color(0.06f, 0.08f, 0.11f, 0.8f);
            RefreshBuildingArt(SaveManager.SaveData);
            RefreshSelectedTitle(SaveManager.SaveData);
        }

        private void RefreshSelectedTitle(PlayerProfile profile)
        {
            if (_selectedTitleText == null) return;
            int lvl = profile == null ? 1 : _selectedKind == EmpireBuildingKind.Castle ? profile.castleLevel
                : _selectedKind == EmpireBuildingKind.Barracks ? profile.barracksLevel : profile.gateLevel;
            _selectedTitleText.text = _selectedKind.ToString().ToUpperInvariant() + "\nLEVEL " + lvl;
        }

        public void SelectBuildingForTests(EmpireBuildingKind kind) => SelectBuilding(kind);
        public EmpireBuildingKind SelectedBuildingForTests => _selectedKind;

        /// <summary>Empire_Building_Detail_State_Assets_2026-09-23: a non-raycast state atmosphere
        /// overlay over a normalized region, starting disabled - the caller (RefreshPanel) enables it
        /// only under the exact same condition that already governs the runtime content it sits
        /// behind. Returns null (no GameObject created) when neither motion variant is imported.</summary>
        private static Image CreateStateOverlay(Transform parent, string name, EmpireDetailAtmosphere state,
            float left, float bottom, float right, float top)
        {
            Sprite sprite = EmpireStateArtSet.ResolveAtmosphereSprite(
                state, MotionPolicy.ReduceMotion, Resources.Load<Sprite>);
            if (sprite == null) return null;

            GameObject overlay = new GameObject(name, typeof(RectTransform), typeof(Image));
            overlay.transform.SetParent(parent, false);
            Image image = overlay.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = false;
            image.raycastTarget = false;
            image.enabled = false;
            SetNormalizedRect(overlay.GetComponent<RectTransform>(), left, bottom, right, top);
            return image;
        }

        private void RefreshPanel()
        {
            if (_living != null) { RefreshLiving(); return; } // EMP-2
            if (_empireStatusText == null || _canvasObj == null) return;

            PlayerProfile profile = SaveManager.SaveData;
            RefreshBuildingArt(profile);
            foreach (var kv in _railTexts)
            {
                if (kv.Value == null || profile == null) continue;
                int lvl = kv.Key == EmpireBuildingKind.Castle ? profile.castleLevel : kv.Key == EmpireBuildingKind.Barracks ? profile.barracksLevel : profile.gateLevel;
                kv.Value.text = kv.Key.ToString().ToUpperInvariant();
            }
            if (profile == null)
            {
                _empireStatusText.text = MyriadOfDragons.UI.StringTable.T("empirepresenter.empire_loading", "Your empire is loading. Try again in a moment.");
                if (_empireCollectButtonRoot != null) _empireCollectButtonRoot.SetActive(false);
                if (_constructionStateOverlay != null) _constructionStateOverlay.enabled = false;
                if (_collectStateOverlay != null) _collectStateOverlay.enabled = false;
                return;
            }

            profile.ApplyDataToEmpire();
            RefreshAvatarSummary(profile);
            if (_goldPillText != null)
                _goldPillText.text = WalletFormat.Number(profile.gold);
            if (_materialsPillText != null)
                _materialsPillText.text = WalletFormat.Number(profile.constructionMaterials);
            RefreshWellTexts(profile);
            RefreshWorldPlates(profile);

            int deckSlots = profile.Empire.DeckSlotCount;
            int gateChapter = PlayerEmpireData.GetHighestCampaignChapterAllowed(profile.gateLevel);
            int castleResourceBonus = PlayerEmpireData.CastleResourceBonusForLevel(profile.castleLevel);
            int castleHealthBonus = PlayerEmpireData.CastleHealthBonusForLevel(profile.castleLevel);
            // Live totals after ApplyDataToEmpire (Block AA display-only — same readers battle uses).
            int liveResourceCap = profile.Empire.ResourceCap;
            int liveStartHp = profile.Empire.StartingAvatarHealth;

            // CR-123: every construction slot is shown (two once the second persisted slot exists), not slot 0 only
            EmpireConstructionService.AdvanceIfDue(profile);
            List<EmpireConstructionState> slots = EmpireConstructionSlots.OfProfile(profile);
            List<EmpireConstructionState> activeProjects = slots.FindAll(EmpireConstructionSlots.IsActive);
            bool building = activeProjects.Exists(s => s.status == EmpireConstructionStatus.Building);
            bool ready = activeProjects.Exists(s => s.status == EmpireConstructionStatus.ReadyToCollect);
            bool allSlotsBusy = EmpireConstructionSlots.FreeSlotIndex(slots) < 0;
            bool IsQueued(EmpireBuildingId id) => EmpireConstructionSlots.ForBuilding(slots, id) != null;
            string SlotLine(EmpireConstructionState c) => c.status == EmpireConstructionStatus.ReadyToCollect
                ? $"QUEUE · {c.buildingId} → L{c.targetLevel} · DONE — Collect to apply ({c.costGold:N0} Gold / {c.costMaterials:N0} Materials already spent)."
                : $"QUEUE · {c.buildingId} → L{c.targetLevel} · Building · {EmpireConstructionTimer.FormatRemaining(c.endsAtUtcMs, EmpireConstructionTimer.UtcNowMs)} left ({c.costGold:N0} Gold / {c.costMaterials:N0} Materials spent).";

            Text castleRow = _canvasObj.transform.Find("EmpireConstructionRoot/CastleRow/RowSummary")?.GetComponent<Text>();
            Text barracksRow = _canvasObj.transform.Find("EmpireConstructionRoot/BarracksRow/RowSummary")?.GetComponent<Text>();
            Text gateRow = _canvasObj.transform.Find("EmpireConstructionRoot/GateRow/RowSummary")?.GetComponent<Text>();

            if (castleRow != null)
            {
                castleRow.text = FormatCastleRow(
                    profile.castleLevel, castleResourceBonus, castleHealthBonus,
                    liveResourceCap, liveStartHp, IsQueued(EmpireBuildingId.Castle));
            }

            int barracksTarget = PlayerEmpireData.NextPaidBarracksMilestone(profile.barracksLevel);
            int barracksCost = barracksTarget == 0 ? 0 : PlayerEmpireData.GoldCostForBarracksUpgrade(profile.barracksLevel, barracksTarget);
            if (barracksRow != null)
            {
                barracksRow.text = FormatBarracksRow(
                    profile.barracksLevel, barracksTarget, deckSlots, barracksCost,
                    IsQueued(EmpireBuildingId.Barracks));
            }

            int gateTarget = PlayerEmpireData.NextPaidGateMilestone(profile.gateLevel);
            int gateCost = gateTarget == 0 ? 0 : PlayerEmpireData.GoldCostForGateUpgrade(profile.gateLevel, gateTarget);
            int gateMaterialsCost = gateTarget == 0 ? 0 : EmpireMaterialsLadder.CostBetween(profile.gateLevel, gateTarget);
            if (gateRow != null)
            {
                EmpireConstructionState gateProject = EmpireConstructionSlots.ForBuilding(slots, EmpireBuildingId.Gate);
                string gateTimer = gateProject != null
                    ? (gateProject.status == EmpireConstructionStatus.ReadyToCollect
                        ? " · Ready to Collect"
                        : $" · {EmpireConstructionTimer.FormatRemaining(gateProject.endsAtUtcMs, EmpireConstructionTimer.UtcNowMs)} left")
                    : string.Empty;
                gateRow.text = FormatGateRowWithPreview(
                    profile.gateLevel, gateChapter, gateTarget, gateCost, gateMaterialsCost,
                    profile.gold, profile.constructionMaterials, profile.castleLevel,
                    IsQueued(EmpireBuildingId.Gate)) + gateTimer;
            }

            string freeSlotLine = EmpireFreeSlotLine.For(profile);      // CR-139: a free slot with nothing eligible to build says so, honestly
            if (activeProjects.Count > 0)
                _empireStatusText.text = string.Join("\n", activeProjects.ConvertAll(SlotLine)) + (freeSlotLine != null ? "\n" + freeSlotLine : string.Empty);
            else
            {
                _empireStatusText.text = freeSlotLine != null ? "QUEUE · empty · " + freeSlotLine
                    : "QUEUE · empty · " + (EmpireConstructionSlots.SecondSlotEnabled ? "Two projects at a time. " : "One project at a time. ") + "Upgrade charges Gold + Materials and builds on the locked 30min-14d timer - then Collect.";
            }

            if (_projectDetailText != null)
            {
                if (activeProjects.Count > 0)
                {
                    _projectDetailText.text = string.Join("\n", activeProjects.ConvertAll(c => c.status == EmpireConstructionStatus.ReadyToCollect
                        ? $"Building now: {c.buildingId} · Target L{c.targetLevel} · Status: Ready to Collect"
                        : $"Building now: {c.buildingId} · Target L{c.targetLevel} · Timer {EmpireConstructionTimer.FormatDuration(EmpireConstructionTimer.DurationSecondsForTargetLevel(c.targetLevel))} · Remaining {EmpireConstructionTimer.FormatRemaining(c.endsAtUtcMs, EmpireConstructionTimer.UtcNowMs)}"));
                }
                else
                {
                    // The Gate opens Campaign chapters: state exactly what the next Gate step costs, takes and
                    // unlocks, and (when the Castle gates it) the Castle step to do first.
                    _projectDetailText.text = EmpireUpgradeQuote.GoalLine(profile);
                    if (_empireMessageText != null && string.IsNullOrEmpty(_empireMessageText.text))
                    {
                        EmpireUpgradeQuote gateQuote = EmpireUpgradeQuote.For(profile, EmpireBuildingId.Gate);
                        EmpireUpgradeQuote blocking = EmpireUpgradeQuote.IsRequirementBlock(gateQuote.Block)
                            ? EmpireUpgradeQuote.For(profile, EmpireBuildingId.Castle) : gateQuote;
                        _empireMessageText.text = blocking.BlockedMessage(profile.castleLevel);
                    }
                }
            }

            RefreshQueueSummary();
            RefreshSelectedTitle(profile);
            if (_empireCollectButtonRoot != null)
                _empireCollectButtonRoot.SetActive(ready);
            if (_constructionStateOverlay != null)
                _constructionStateOverlay.enabled = building;
            if (_collectStateOverlay != null)
                _collectStateOverlay.enabled = ready;

            // Active project (Building or Ready) blocks starting another upgrade; every other block keeps the
            // button live so it can say (and route) what the player must do instead of sitting dead.
            // CR-130: with two free slots a row is live while a slot is free; it is dead only when both slots are busy or THIS building is already building (every other block keeps the button live to say why)
            SetUpgradeButtonsInteractable(!allSlotsBusy);
            SetRowInteractable("EmpireConstructionRoot/CastleRow/UpgradeCastleButton", !allSlotsBusy && !IsQueued(EmpireBuildingId.Castle));
            SetRowInteractable("EmpireConstructionRoot/BarracksRow/UpgradeBarracksButton", !allSlotsBusy && !IsQueued(EmpireBuildingId.Barracks));
            SetRowInteractable("EmpireConstructionRoot/GateRow/UpgradeGateButton", !allSlotsBusy && !IsQueued(EmpireBuildingId.Gate));
            EmpireUpgradeQuote castleQuote = EmpireUpgradeQuote.For(profile, EmpireBuildingId.Castle);
            EmpireUpgradeQuote barracksQuote = EmpireUpgradeQuote.For(profile, EmpireBuildingId.Barracks);
            EmpireUpgradeQuote gateQuote2 = EmpireUpgradeQuote.For(profile, EmpireBuildingId.Gate);
            ApplyUpgradeButtonState("EmpireConstructionRoot/CastleRow/UpgradeCastleButton", castleQuote);
            ApplyUpgradeButtonState("EmpireConstructionRoot/BarracksRow/UpgradeBarracksButton", barracksQuote);
            ApplyUpgradeButtonState("EmpireConstructionRoot/GateRow/UpgradeGateButton", gateQuote2);
            // The Castle/Barracks rows only listed Gold; every upgrade also costs Materials and a build timer.
            if (castleRow != null && castleQuote.Block != EmpireUpgradeBlock.MaxLevel)
                castleRow.text += $" + {castleQuote.MaterialsCost:N0} Materials · {EmpireConstructionTimer.FormatDuration(castleQuote.DurationSeconds)}";
            if (barracksRow != null && barracksQuote.Block != EmpireUpgradeBlock.MaxLevel)
                barracksRow.text += $" + {barracksQuote.MaterialsCost:N0} Materials · {EmpireConstructionTimer.FormatDuration(barracksQuote.DurationSeconds)}";
            if (gateRow != null && gateQuote2.Block != EmpireUpgradeBlock.MaxLevel)
                gateRow.text += $" · {EmpireConstructionTimer.FormatDuration(gateQuote2.DurationSeconds)} build";
        }

        /// <summary>Castle row: current live Cap/Start HP + next-level delta before Gold commit.</summary>
        private static string FormatCastleRow(
            int castleLevel, int castleResourceBonus, int castleHealthBonus,
            int liveCap, int liveStartHp, bool isQueued)
        {
            string queueMark = isQueued ? "▶ QUEUE · " : string.Empty;
            string current =
                $"Progression spine, capacity milestones\n{queueMark}Castle L{castleLevel} · Cap {liveCap} · Start HP {liveStartHp} (+{castleResourceBonus} Cap / +{castleHealthBonus} HP from Castle)";

            if (castleLevel >= PlayerEmpireData.MaxCastleLevel)
                return $"{current} · MAX";

            int nextLevel = castleLevel + 1;
            int cost = PlayerEmpireData.GoldCostForCastleUpgrade(castleLevel);
            int nextResBonus = PlayerEmpireData.CastleResourceBonusForLevel(nextLevel);
            int nextHpBonus = PlayerEmpireData.CastleHealthBonusForLevel(nextLevel);
            int dCap = nextResBonus - castleResourceBonus;
            int dHp = nextHpBonus - castleHealthBonus;
            string deltaCap = dCap > 0 ? $"+{dCap} Cap" : "Cap unchanged";
            string deltaHp = dHp > 0 ? $"+{dHp} Start HP" : "Start HP unchanged";
            return $"{current} → Next L{nextLevel}: {deltaCap}, {deltaHp} · {cost:N0} Gold";
        }

        /// <summary>Barracks row: current Deck Slots + next milestone slot count before Gold commit.</summary>
        private static string FormatBarracksRow(
            int barracksLevel, int targetMilestone, int currentDeckSlots, int goldCost, bool isQueued)
        {
            string queueMark = isQueued ? "▶ QUEUE · " : string.Empty;
            string current = $"Recruits soldiers; deck-slot/Resource-regen/replenishment\n{queueMark}Barracks L{barracksLevel} · {currentDeckSlots} Deck Slots";

            if (targetMilestone == 0)
                return $"{current} · MAX";

            int nextSlots = PlayerEmpireData.DeckSlotsForBarracksLevel(targetMilestone);
            string slotDelta = nextSlots > currentDeckSlots
                ? $"{currentDeckSlots} → {nextSlots} Deck Slots"
                : $"{nextSlots} Deck Slots (unchanged)";
            return $"{current} → Next L{targetMilestone}: {slotDelta} · {goldCost:N0} Gold";
        }

        /// <summary>Gate row: Campaign chapter open now + next milestone chapter unlock before Gold commit.</summary>
        private static string FormatGateRowWithPreview(
            int gateLevel, int highestChapterAllowed, int nextGateMilestone, int gateUpgradeGold,
            int gateUpgradeMaterials, int currentGold, int currentMaterials, int castleLevel, bool isQueued)
        {
            string queueMark = isQueued ? "▶ QUEUE · " : string.Empty;
            string baseSummary = FormatGateRowSummary(
                gateLevel, highestChapterAllowed, nextGateMilestone, gateUpgradeGold,
                gateUpgradeMaterials, currentGold, currentMaterials, castleLevel);
            if (nextGateMilestone == 0)
                return queueMark + baseSummary;

            int chapterAtNext = PlayerEmpireData.GetHighestCampaignChapterAllowed(nextGateMilestone);
            string nextPreview = chapterAtNext > highestChapterAllowed
                ? $" · Next L{nextGateMilestone} unlocks through Ch{chapterAtNext}"
                : $" · Next L{nextGateMilestone} (Campaign still Ch{highestChapterAllowed})";
            string unavailable = isQueued
                ? string.Empty
                : FormatGateUnavailableReason(gateUpgradeGold, gateUpgradeMaterials, currentGold, currentMaterials, castleLevel, nextGateMilestone);
            return queueMark + baseSummary + nextPreview + unavailable;
        }

        /// <summary>The one real reason Upgrade cannot be pressed right now, in the same order
        /// EmpireConstructionRules.TryStart itself checks it (Castle prerequisite, then Gold, then
        /// Materials) - so this never claims a different reason than what a real press would report.
        /// Empty when the upgrade is actually startable (its own row-level "▶ QUEUE" marker already
        /// covers the one remaining block, another project active elsewhere).</summary>
        private static string FormatGateUnavailableReason(
            int gateUpgradeGold, int gateUpgradeMaterials, int currentGold, int currentMaterials, int castleLevel, int nextGateMilestone)
        {
            int requiredCastle = PlayerEmpireData.MinimumCastleForGateLevel(nextGateMilestone);
            if (requiredCastle > 0 && castleLevel < requiredCastle)
                return $" · Requires Castle Lv {requiredCastle} (have Lv {castleLevel})";
            if (currentGold < gateUpgradeGold)
                return $" · Locked: need {gateUpgradeGold - currentGold:N0} more Gold";
            if (currentMaterials < gateUpgradeMaterials)
                return $" · Locked: need {gateUpgradeMaterials - currentMaterials:N0} more Materials";
            return string.Empty;
        }

        private void ApplyUpgradeButtonState(string path, EmpireUpgradeQuote quote)
        {
            Transform t = _canvasObj != null ? _canvasObj.transform.Find(path) : null;
            if (t == null) return;
            Text label = t.Find("ActionLabel")?.GetComponent<Text>();
            if (label != null)
            {
                label.text = quote.ButtonLabel();
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 14;
                label.resizeTextMaxSize = 28;
            }
            Button button = t.GetComponent<Button>();
            if (button != null && quote.Block == EmpireUpgradeBlock.MaxLevel) button.interactable = false;
        }

        private void SetRowInteractable(string path, bool interactable)
        {
            Button button = _canvasObj != null ? _canvasObj.transform.Find(path)?.GetComponent<Button>() : null;
            if (button != null) button.interactable = interactable;
        }

        private void SetUpgradeButtonsInteractable(bool interactable)
        {
            if (_canvasObj == null) return;
            foreach (string path in new[]
                     {
                         "EmpireConstructionRoot/CastleRow/UpgradeCastleButton",
                         "EmpireConstructionRoot/BarracksRow/UpgradeBarracksButton",
                         "EmpireConstructionRoot/GateRow/UpgradeGateButton",
                     })
            {
                Button button = _canvasObj.transform.Find(path)?.GetComponent<Button>();
                if (button != null) button.interactable = interactable;
            }
        }

        private void RefreshAvatarSummary(PlayerProfile profile)
        {
            if (_avatarSummaryText == null) return;
            if (profile == null)
            {
                _avatarSummaryText.text = MyriadOfDragons.UI.StringTable.T("empirepresenter.avatar_not_set", "Avatar not set. Open Avatar to choose one.");
                return;
            }

            profile.ApplyDataToEmpire();
            _avatarSummaryText.text =
                EmpireCopyD112.Header(profile.avatarLevel, profile.Empire.StartingAvatarHealth, profile.Empire.ResourceCap); // CR-74: D112 header
        }

        private void OnUpgradeCastle() => TryStartUpgrade(EmpireBuildingId.Castle);
        private void OnUpgradeBarracks() => TryStartUpgrade(EmpireBuildingId.Barracks);
        private void OnUpgradeGate() => TryStartUpgrade(EmpireBuildingId.Gate);

        /// <summary>
        /// Gate row clarity (Block Z): show which Campaign chapter is open now, and — without
        /// inventing Gate-level thresholds — prompt upgrading to open the next chapter when
        /// <see cref="PlayerEmpireData.GetHighestCampaignChapterAllowed"/> is below max (1–10).
        /// Chapter ceiling mirrors PlayerEmpireData GateLevelForChapter (read-only; do not invent 11).
        /// </summary>
        public const int MaxCampaignChapterForGateCopy = 10;

        public static string FormatGateRowSummary(int gateLevel, int highestChapterAllowed, int nextGateMilestone, int gateUpgradeGold) =>
            FormatGateRowSummary(gateLevel, highestChapterAllowed, nextGateMilestone, gateUpgradeGold, 0, 0, 0, 0);

        /// <summary>Gate row clarity, extended: current Gold/Materials on hand alongside the real cost
        /// (not just the cost alone), so the player can see whether Upgrade is actually affordable
        /// without pressing it first. gateUpgradeMaterials/currentGold/currentMaterials/castleLevel are
        /// 0 only from the legacy 4-arg overload above (a caller that has not been updated to pass
        /// them) - a real RefreshPanel call always supplies the live values.</summary>
        public static string FormatGateRowSummary(int gateLevel, int highestChapterAllowed, int nextGateMilestone, int gateUpgradeGold,
            int gateUpgradeMaterials, int currentGold, int currentMaterials, int castleLevel)
        {
            int openChapter = Mathf.Clamp(highestChapterAllowed, 1, MaxCampaignChapterForGateCopy);
            string openCopy = $"Campaign open: Ch{openChapter}";

            string nextChapterCopy = string.Empty;
            if (openChapter < MaxCampaignChapterForGateCopy)
            {
                int nextChapter = openChapter + 1;
                if (!PlayerEmpireData.IsCampaignChapterAllowedByGate(gateLevel, nextChapter))
                    nextChapterCopy = $" · Upgrade Gate to open Ch{nextChapter}";
            }

            const string purpose = "World-map defence, protected-loot floor\n";
            if (nextGateMilestone == 0)
                return $"{purpose}Gate L{gateLevel} · {openCopy}{nextChapterCopy} · MAX";

            return $"{purpose}Gate L{gateLevel} → L{nextGateMilestone} · {openCopy}{nextChapterCopy} · " +
                   $"{gateUpgradeGold:N0} Gold (have {currentGold:N0}) / {gateUpgradeMaterials:N0} Materials (have {currentMaterials:N0})";
        }

        private void TryStartUpgrade(EmpireBuildingId building)
        {
            PlayerProfile profile = SaveManager.SaveData;
            if (profile == null) return;

            EmpireUpgradeQuote quote = EmpireUpgradeQuote.For(profile, building);
            if (!quote.Startable && quote.Block != EmpireUpgradeBlock.ProjectActive)
            {
                // Never a dead press: say exactly why, and for Materials go straight to the real earning path.
                SetMessage(quote.BlockedMessage(profile.castleLevel));
                if (quote.Block == EmpireUpgradeBlock.NeedMaterials && Application.isPlaying && MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled)
                {
                    OpenExpedition();
                    return;
                }
                RefreshPanel();
                return;
            }

            string projectId = $"empire-{building.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}";
            if (!EmpireConstructionService.TryStart(profile, building, projectId, out string error))
            {
                SetMessage(error ?? "Upgrade could not start.");
                RefreshPanel();
                return;
            }

            SaveManager.Save();
            int durationSec = EmpireConstructionTimer.DurationSecondsForTargetLevel(
                EmpireConstructionSlots.ForBuilding(profile, building).targetLevel);
            SetMessage($"{building} queued - building for {EmpireConstructionTimer.FormatDuration(durationSec)}.");
            RefreshPanel();
        }

        private void OnCollectConstruction()
        {
            PlayerProfile profile = SaveManager.SaveData;
            EmpireConstructionState ready = EmpireConstructionSlots.FirstReady(profile);     // CR-119: the first finished project of either slot
            if (ready == null) return;

            EmpireBuildingId finished = ready.buildingId;
            int target = ready.targetLevel;

            if (!EmpireConstructionService.TryClaimComplete(profile, ready.projectId))
            {
                SetMessage("Nothing ready to collect.");
                RefreshPanel();
                return;
            }

            SaveManager.Save();
            if (_homeChrome != null && _homeChrome.Root != null) UiMotionKit.FlyToWallet(_homeChrome.Root.transform, new Vector2(960f, 540f), MyriadOfDragons.UI.RewardFxMoment.BuildComplete);      // CR-532: the COLLECT pop (coins and light fly to the wallet; none under Reduced Motion)
            EmpireBuildingKind? collectedKind = EmpireBuildingIdMap.KindOf(finished);
            if (collectedKind.HasValue && _world3d != null) _world3d.PunchBuilding(collectedKind.Value, EmpireWorldPilot.CompleteHopMetres);
            string opened = finished == EmpireBuildingId.Gate
                ? $" Campaign Ch{PlayerEmpireData.GetHighestCampaignChapterAllowed(profile.gateLevel)} is open."
                : string.Empty;
            SetMessage($"{finished} collected — now L{target}.{opened} Queue empty.");
            RefreshPanel();
        }

        private void SetMessage(string message)
        {
            if (_empireMessageText != null)
                _empireMessageText.text = message ?? string.Empty;
        }

        /// <summary>CR-194b: a Gate-blocked Campaign launch lands here: the Gate's detail popup opens, with a one-line caption saying why. (No pulse ring on the building: the living scene has no per-building highlight hook.)</summary>
        public void HighlightGateAndOpen()
        {
            if (_canvasObj == null) return;
            OpenBuildingDetail(EmpireBuildingKind.Gate);
            var go = new GameObject("GateHintCaption", typeof(RectTransform), typeof(Text)); go.transform.SetParent(_canvasObj.transform, false); go.transform.SetAsLastSibling();
            var r = (RectTransform)go.transform; r.anchorMin = new Vector2(0.2f, 0f); r.anchorMax = new Vector2(0.8f, 0f); r.pivot = new Vector2(0.5f, 0f); r.sizeDelta = new Vector2(0f, 44f); r.anchoredPosition = new Vector2(0f, 24f);
            Text t = go.GetComponent<Text>(); t.font = HomeArtBoundLayout.CinzelBold() ?? MyriadOfDragons.UI.BodyFont.Regular(); t.text = StringTable.T("empirepresenter.upgrade_gate", "Upgrade the Gate to open this chapter"); t.fontSize = 28; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.color = new Color(1f, 0.9f, 0.55f); t.raycastTarget = false;
            go.AddComponent<UnityEngine.UI.Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            if (Application.isPlaying) UnityEngine.Object.Destroy(go, 6f);
        }

        private void OpenBuildingDetail(EmpireBuildingKind kind)
        {
            EmpireBuildingDetailPresenter detail = gameObject.GetComponent<EmpireBuildingDetailPresenter>();
            if (detail == null) detail = gameObject.AddComponent<EmpireBuildingDetailPresenter>();

            GraphicRaycaster empireRaycaster = _canvasObj != null ? _canvasObj.GetComponent<GraphicRaycaster>() : null;
            detail.TornDown = null; // a reopen must not run the previous registration

            detail.Initialize(
                kind,
                onClose: () =>
                {
                    // DestroyImmediate, not the deferred Destroy: reopening a detail (or any Empire popup) in the
                    // same or next frame otherwise finds this still-attached, queued-for-destruction component via
                    // GetComponent, re-Initializes it, and the pending OnDestroy then tears the NEW popup down.
                    // Also guarantees the dimmer/raycasters are gone before the next screen appears.
                    DestroyImmediate(detail);
                },
                onV1Upgrade: requested =>
                {
                    if (requested == EmpireBuildingKind.Castle) OnUpgradeCastle();
                    else if (requested == EmpireBuildingKind.Barracks) OnUpgradeBarracks();
                    else if (requested == EmpireBuildingKind.Gate) OnUpgradeGate();
                    else if (EmpireBuildingIdMap.IdOf(requested) != EmpireBuildingId.None) TryStartUpgrade(EmpireBuildingIdMap.IdOf(requested)); // D51: Materials-only buildings
                    RefreshPanel();
                },
                onOpenFeature: key =>
                {
                    if (key == "Avatar" || key == "Train") { if (_onOpenAvatar != null) _onOpenAvatar.Invoke(); }      // P2602: the Avatar screen carries the training panel
                    else if (EmpireBuildingDetailPresenter.FeatureRoute != null) EmpireBuildingDetailPresenter.FeatureRoute(key);
                    else Debug.Log("[BUILDING-FN] no route for " + key);
                });
            detail.OnStateChanged = RefreshPanel;

            // Only the popup may take input while it is open: Empire's own raycaster is off until the popup is torn
            // down by ANY route (X, dimmer, Upgrade, Guild Hall/other popup destroying it, Empire leaving).
            SetActionLaneVisible(false);
            if (empireRaycaster != null)
            {
                empireRaycaster.enabled = false;
                detail.TornDown = () => { SetActionLaneVisible(true); if (empireRaycaster != null) empireRaycaster.enabled = true; };
            }
            else detail.TornDown = () => SetActionLaneVisible(true);
        }

        private void OpenGuildHallEntry()
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled) return; // CR-71
            // Close any open building-detail overlay first so only one popup is live.
            EmpireBuildingDetailPresenter existingDetail = gameObject.GetComponent<EmpireBuildingDetailPresenter>();
            if (existingDetail != null)
            {
                existingDetail.TeardownUI();
                if (Application.isPlaying) Destroy(existingDetail);
                else DestroyImmediate(existingDetail);
            }

            // Guild Hall is a popup over Empire, same convention as BuildingDetail/TacticalPuzzle -
            // Empire's canvas stays active underneath (MetagameNavigationSpineTests.
            // OpenAndCloseGuildHallEntry asserts this explicitly, mirroring
            // OpenAndCloseBuildingDetail). An earlier fix here (dcf9610) wrongly hid Empire's
            // canvas under the assumption Guild Hall was a full-screen replacement like Guild
            // Expedition - reverted. The real fix for the visible-overlap bug is Guild Hall's own
            // backdrop actually covering the screen (GuildHallEntryPresenter.BuildBackground),
            // not hiding what's underneath it.
            GuildHallEntryPresenter entry = gameObject.GetComponent<GuildHallEntryPresenter>();
            if (entry == null) entry = gameObject.AddComponent<GuildHallEntryPresenter>();

            // Opened by the Frontier shell's own Guild jump (it closed this same frame)? Back then returns to that section.
            string returnToSection = Time.frameCount == _frontierClosedFrame ? _frontierClosedSection : null;
            _frontierClosedFrame = -1;

            entry.Initialize(() =>
            {
                if (Application.isPlaying) Destroy(entry);
                else DestroyImmediate(entry);

                // Guild Hall's EXPEDITION opens the full-screen Guild Expedition, whose BuildUI runs
                // CleanupStaleMetagameCanvases and destroys EmpireCanvas. Coming back through Guild Hall's caller
                // callback then landed on a blank screen (Home hidden, Empire gone, nothing to tap). Rebuild
                // Empire the same way Empire's own Expedition Back does.
                if (_canvasObj == null)
                {
                    BuildUI();
                    RefreshPanel();
                }

                if (!string.IsNullOrEmpty(returnToSection))
                {
                    OpenCc10Frontier();
                    GetComponent<Cc10FrontierPresenter>()?.SelectSection(returnToSection);
                }
            });
        }

        // ---- CR-23 (D51): zoom. DETAIL is the 1:1 terrain; OVERVIEW fits the whole terrain in the working area (about 0.27) with plate text hidden.
        // Mouse wheel, two-finger pinch, double tap and the +/- control switch between the two stops with a short tween; panning stays clamped at both.
        private RectTransform _worldContentRect;
        private ScrollRect _worldScroll;
        private Vector2 _zoomContent, _zoomView;
        private float _zoomScale = 1f, _zoomTarget = 1f;
        private EmpireZoomStop _zoomStop = EmpireZoomStop.Detail;
        private Button _zoomInButton, _zoomOutButton;
        private readonly System.Collections.Generic.List<GameObject> _markerLabelObjects = new System.Collections.Generic.List<GameObject>();
        private bool _pinching, _pinchDone;
        private float _pinchStartDistance, _pinchStartScale;

        public EmpireZoomStop ZoomStopForTests => _zoomStop;
        public float ZoomScaleForTests => _zoomScale;
        public void SetEmpireZoomImmediateForTests(EmpireZoomStop stop) => SetEmpireZoom(stop, immediate: true);
        public RectTransform WorldContentForTests => _worldContentRect;

        private void BuildZoomControl(Transform parent)
        {
            GameObject box = new GameObject("ZoomControl", typeof(RectTransform));
            box.transform.SetParent(parent, false);
            SetNormalizedRect(box.GetComponent<RectTransform>(), 0.03f, 0.05f, 0.2f, 0.12f);
            _zoomOutButton = CreateZoomButton(box.transform, "Btn_ZoomOut", "\u2212", 0f, 0.46f, () => ZoomBy(1f / EmpireWorldZoom.ButtonFactor));
            _zoomInButton = CreateZoomButton(box.transform, "Btn_ZoomIn", "+", 0.54f, 1f, () => ZoomBy(EmpireWorldZoom.ButtonFactor));
            UpdateZoomButtons();
        }

        private Button CreateZoomButton(Transform parent, string name, string glyph, float left, float right, System.Action onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            if (!ApplyHeaderPlate(img, null)) img.color = HexColor("#0F1A24");
            Button b = go.GetComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(() => onClick());
            SetNormalizedRect(go.GetComponent<RectTransform>(), left, 0f, right, 1f);
            Text t = UISharedFoundation.CreateText(go.transform, "Label", glyph, UITextRole.Body, TextAnchor.MiddleCenter, HexColor("#F2E5C9"), true, new Vector2(64f, 64f));
            t.fontSize = 36;
            t.fontStyle = FontStyle.Bold;
            t.raycastTarget = false;
            if (HomeArtBoundLayout.CinzelBold() != null) t.font = HomeArtBoundLayout.CinzelBold();
            UISharedFoundation.StretchFull(t.rectTransform);
            go.AddComponent<InteractionStateController>().Tier = UIDesignTokens.FrameTier.Tier3Utility;
            return b;
        }

        private void UpdateZoomButtons()
        {
            float fit = EmpireWorldZoom.FitScale(_zoomContent, _zoomView);
            if (_zoomInButton != null) _zoomInButton.interactable = _zoomTarget < EmpireWorldZoom.MaxScale - 0.01f;
            if (_zoomOutButton != null) _zoomOutButton.interactable = _zoomTarget > fit + 0.01f;
        }

        private void SetEmpireZoom(EmpireZoomStop stop, bool immediate = false)
        {
            _zoomStop = stop;
            _zoomTarget = EmpireWorldZoom.ScaleFor(stop, _zoomContent, _zoomView);
            if (immediate || MotionPolicy.ReduceMotion || !Application.isPlaying) ApplyZoomScale(_zoomTarget);
            UpdateZoomButtons();
        }

        /// <summary>CR-56: continuous zoom about the view centre (wheel, +/- and pinch all land here or in ApplyZoomScale); the scale stays between OVERVIEW and MaxScale.</summary>
        private void ZoomBy(float factor)
        {
            _zoomTarget = EmpireWorldZoom.ClampScale(_zoomTarget * factor, _zoomContent, _zoomView);
            _zoomStop = EmpireWorldZoom.NearestStop(_zoomTarget, _zoomContent, _zoomView);
            if (MotionPolicy.ReduceMotion || !Application.isPlaying) ApplyZoomScale(_zoomTarget);
            UpdateZoomButtons();
        }

        private void ToggleEmpireZoom() =>
            SetEmpireZoom(_zoomStop == EmpireZoomStop.Detail ? EmpireZoomStop.Overview : EmpireZoomStop.Detail);

        /// <summary>Applies one scale about the view centre and re-clamps the pan; the terrain is centred on an axis where it fits.</summary>
        private void ApplyZoomScale(float scale)
        {
            if (_worldContentRect == null || _zoomContent.x <= 0f) return;
            Vector2 off = EmpireWorldZoom.OffsetFromAnchored(_worldContentRect.anchoredPosition, _zoomScale, _zoomContent, _zoomView);
            off = EmpireWorldZoom.OffsetKeepingCenter(off, _zoomScale, scale, _zoomView);
            off = EmpireWorldZoom.ClampOffset(off, scale, _zoomContent, _zoomView);
            _zoomScale = scale;
            _worldContentRect.localScale = new Vector3(scale, scale, 1f);
            _worldContentRect.anchoredPosition = EmpireWorldZoom.AnchoredFromOffset(off, scale, _zoomContent, _zoomView);
            if (_worldScroll != null) _worldScroll.StopMovement();
            // CR-56: building names are ALWAYS shown and stay readable: each name label is counter-scaled so its text keeps about its native size on screen at any zoom.
            float inverse = Mathf.Clamp(1f / Mathf.Max(0.01f, scale), 1f, 3.8f);
            foreach (GameObject label in _markerLabelObjects)
            {
                if (label == null) continue;
                label.SetActive(true);
                label.transform.localScale = new Vector3(inverse, inverse, 1f);
            }
        }

        private void UpdateZoom()
        {
            if (_worldContentRect == null) return;
            if (!Mathf.Approximately(_zoomScale, _zoomTarget))
                ApplyZoomScale(EmpireWorldZoom.Step(_zoomScale, _zoomTarget, Time.unscaledDeltaTime));

            // Two-finger pinch (CR-56): continuous, the scale follows the finger distance relative to where the pinch started.
            if (Input.touchCount == 2)
            {
                float distance = (Input.GetTouch(0).position - Input.GetTouch(1).position).magnitude;
                if (!_pinching) { _pinching = true; _pinchStartDistance = distance; _pinchStartScale = _zoomScale; }
                else if (_pinchStartDistance > 1f)
                {
                    float s = EmpireWorldZoom.ClampScale(_pinchStartScale * distance / _pinchStartDistance, _zoomContent, _zoomView);
                    _zoomTarget = s;
                    _zoomStop = EmpireWorldZoom.NearestStop(s, _zoomContent, _zoomView);
                    ApplyZoomScale(s);
                    UpdateZoomButtons();
                }
            }
            else _pinching = false;
        }

        // ---- CR-23 (D51): activity markers on the terrain layer. They scroll and zoom with the terrain, each opens the route Empire already owns for that
        // activity. The positions are ONE data table (native terrain px, medallion centre) so the UX-28 mockup can replace them; until it is approved they sit
        // in open ground near the building medallions, clear of every baked plate (Empire_Terrain_Approved_2026-10-11_PLACEMENT_SHEET).
        // CR-56: the letter markers (F / E / G / W / M / C) are gone. Expeditions, War Room, Command Circuit and Memory live only in the Field Operations hub; the Frontier
        // is reached from the hub and the Academy. The Guild Hall stays on the terrain as a BUILDING marker (guild icon, no letter).
        private static readonly (string id, string label, string glyph, float cx, float cy)[] EmpireActivityMarkers =
        {
            ("GuildHall", "GUILD HALL", "", 1850f, 1250f),
        };

        public static string[] ActivityMarkerIds => System.Array.ConvertAll(EmpireActivityMarkers, m => m.id);

        public Button ActivityMarkerForTests(string id)
        {
            Transform t = _worldContentRect != null ? _worldContentRect.Find("ActivityMarker_" + id) : null;
            return t != null ? t.GetComponent<Button>() : null;
        }

        private System.Action ActivityRoute(string id)
        {
            switch (id)
            {
                case "Frontier": return OpenCc10Frontier;
                case "Expedition": return OpenExpedition;
                case "GuildHall": return OpenGuildHallEntry;
                case "WarRoom": return OpenWarRoomReconstructions;
                case "CommandCircuit": return OpenSoloCircuit;
                case "MemoryExpedition": return MyriadOfDragons.Metagame.ReleaseFlags.MemoryExpeditionVisible ? (System.Action)OpenMemoryExpeditionFromEmpire : null;      // MT-59: hidden in the beta
                default: return null;
            }
        }

        private void CreateActivityMarker(Transform parent, string id, string label, string glyph, float cx, float cy)
        {
            if (id == "MemoryExpedition" && !MyriadOfDragons.Metagame.ReleaseFlags.MemoryExpeditionVisible) return;      // MT-59: no marker for a hidden screen
            float s = EmpireWorldViewportScale;
            const float ring = 200f, plateW = 380f, plateH = 78f, plateGap = 122f;
            float left = (cx - plateW * 0.5f) * s, right = (cx + plateW * 0.5f) * s, top = (cy - ring * 0.5f) * s, bottom = (cy + plateGap + plateH * 0.5f) * s;
            GameObject marker = new GameObject("ActivityMarker_" + id, typeof(RectTransform), typeof(Image), typeof(Button));
            marker.transform.SetParent(parent, false);
            RectTransform mr = marker.GetComponent<RectTransform>();
            mr.anchorMin = mr.anchorMax = new Vector2(0f, 1f);
            mr.pivot = new Vector2(0.5f, 0.5f);
            mr.anchoredPosition = new Vector2((left + right) * 0.5f, -(top + bottom) * 0.5f);
            mr.sizeDelta = new Vector2(right - left, bottom - top);
            Image hit = marker.GetComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.004f);
            hit.raycastTarget = true;
            Button button = marker.GetComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            System.Action route = ActivityRoute(id);
            button.onClick.AddListener(() => route?.Invoke());

            Image ringImg = PlateImage(marker.transform, "Ring", cx * s, cy * s, ring * s, ring * s, left, top);
            ringImg.sprite = StatesKit("ES_Medallion_Idle_Ring_Empty");
            ringImg.enabled = ringImg.sprite != null;
            Text g = UISharedFoundation.CreateText(marker.transform, "Glyph", glyph, UITextRole.Display, TextAnchor.MiddleCenter, HexColor("#E4C16A"), true, new Vector2(120f, 120f));
            g.fontSize = 84; g.fontStyle = FontStyle.Bold; g.raycastTarget = false;
            if (string.IsNullOrEmpty(glyph))
            {
                g.enabled = false; // building marker: the guild icon instead of a letter
                Image gi = PlateImage(marker.transform, "Icon", cx * s, cy * s, 130f * s, 130f * s, left, top);
                gi.sprite = Resources.Load<Sprite>("UI/Icons3D/Icon_Guild");
                gi.enabled = gi.sprite != null;
            }
            if (HomeArtBoundLayout.CinzelBold() != null) g.font = HomeArtBoundLayout.CinzelBold();
            RectTransform gr = g.rectTransform;
            gr.anchorMin = gr.anchorMax = new Vector2(0f, 1f); gr.pivot = new Vector2(0.5f, 0.5f);
            gr.sizeDelta = new Vector2(130f * s, 130f * s);
            gr.anchoredPosition = new Vector2(cx * s - left, -(cy * s - top));
            g.resizeTextForBestFit = true; g.resizeTextMinSize = 22; g.resizeTextMaxSize = 84;

            Image plate = PlateImage(marker.transform, "Plate", cx * s, (cy + plateGap) * s, plateW * s, plateH * s, left, top);
            plate.type = Image.Type.Sliced;
            plate.preserveAspect = false;
            plate.sprite = StatesPlate("ES_Plate_Idle_Empty");
            plate.enabled = plate.sprite != null;

            GameObject labelGo = new GameObject("MarkerLabel", typeof(RectTransform));
            labelGo.transform.SetParent(marker.transform, false);
            RectTransform lr = labelGo.GetComponent<RectTransform>();
            lr.anchorMin = lr.anchorMax = new Vector2(0f, 1f); lr.pivot = new Vector2(0.5f, 0.5f);
            lr.sizeDelta = new Vector2((plateW - 40f) * s, (plateH - 14f) * s);
            lr.anchoredPosition = new Vector2(cx * s - left, -((cy + plateGap) * s - top));
            Text t = UISharedFoundation.CreateText(labelGo.transform, "Name", label, UITextRole.Caption, TextAnchor.MiddleCenter, HexColor("#F2E5C9"), true, new Vector2(300f, 56f));
            t.fontSize = 26; t.fontStyle = FontStyle.Bold; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 22; t.resizeTextMaxSize = 26;
            if (HomeArtBoundLayout.CinzelBold() != null) t.font = HomeArtBoundLayout.CinzelBold();
            UISharedFoundation.StretchFull(t.rectTransform);
            _markerLabelObjects.Add(labelGo);
        }

        private System.Action _pendingFrontierBack;
        private int _frontierClosedFrame = -1;
        private string _frontierClosedSection;

        /// <summary>World Map opened from another screen (Home): Back returns to that screen, not to Empire. One-shot - the
        /// override is consumed by the Frontier shell it opens, so Empire's own World Map chip still returns to Empire.</summary>
        public void OpenWorldMapReturningTo(System.Action onBack)
        {
            _pendingFrontierBack = onBack;
            OpenCc10FrontierOnWorldMap();
        }

        private void OpenCc10FrontierOnWorldMap()
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled) return; // CR-71
            OpenCc10Frontier();
            GetComponent<Cc10FrontierPresenter>()?.SelectSection(Cc10SystemId.WorldMap);
        }

        public Cc10FrontierPresenter OpenCc10FrontierOnWorldMapForTests(Cc10FrontierClient testClient = null)
        {
            if (testClient == null)
            {
                OpenCc10FrontierOnWorldMap();
                return GetComponent<Cc10FrontierPresenter>();
            }
            var host = OpenCc10FrontierForTests(testClient);
            host.SelectSection(Cc10SystemId.WorldMap);
            return host;
        }

        /// <summary>Popups opened over Empire (Memory Expedition, War Room) strip raycasts from their own backdrops, so the
        /// Empire chips and tiles beneath would stay tappable through empty areas. Switch the Empire canvas's raycaster off
        /// while one is open and back on when it closes.</summary>
        private void SetEmpireInputBlocked(bool blocked)
        {
            GraphicRaycaster gr = _canvasObj != null ? _canvasObj.GetComponent<GraphicRaycaster>() : null;
            if (gr != null) gr.enabled = !blocked;
        }

        public bool EmpireInputBlockedForTests =>
            _canvasObj != null && _canvasObj.GetComponent<GraphicRaycaster>() is GraphicRaycaster gr && !gr.enabled;

        private void OpenMemoryExpeditionFromEmpire()
        {
            var host = GetComponent<MemoryExpeditionPresenter>();
            if (host == null) host = gameObject.AddComponent<MemoryExpeditionPresenter>();
            SetEmpireInputBlocked(true);
            host.Initialize(onBack: () => SetEmpireInputBlocked(false));
        }

        public MemoryExpeditionPresenter OpenMemoryExpeditionForTests()
        {
            OpenMemoryExpeditionFromEmpire();
            return GetComponent<MemoryExpeditionPresenter>();
        }

        /// <summary>
        /// Opens the Tactical Puzzle screen as an overlay, leaving the Empire canvas underneath -
        /// same pattern as the building-detail popup.
        ///
        /// It opens with whatever puzzle definitions the library provides, which is currently NONE:
        /// content is a separate design pass that has not landed. The screen handles that honestly
        /// with an empty state rather than pretending, and the moment real definitions exist this
        /// button starts working with no UI change.
        /// </summary>
        private void OpenWarRoomReconstructions()
        {
            if (TacticalPuzzleLibrary.IsEmpty) return; // CR-85 / D158
            AudioService.PlayWarRoomOpen();
            var host = GetComponent<TacticalPuzzlePresenter>();
            if (host == null) host = gameObject.AddComponent<TacticalPuzzlePresenter>();
            SetEmpireInputBlocked(true);
            host.Initialize(TacticalPuzzleLibrary.AvailablePuzzles(), onExit: () => SetEmpireInputBlocked(false));
        }

        public TacticalPuzzlePresenter OpenWarRoomForTests()
        {
            OpenWarRoomReconstructions();
            return GetComponent<TacticalPuzzlePresenter>();
        }

        /// <summary>
        /// Opens the Command Circuit as a POPUP over Empire - EmpireCanvas stays alive underneath,
        /// same convention as the building-detail popup and War-Room Reconstructions.
        ///
        /// nowUtc is passed explicitly rather than read inside the screen, so the presenter stays
        /// drivable from a test at any date. DateTime.UtcNow is read HERE, at the one edge where
        /// real wall-clock time legitimately enters.
        /// </summary>
        private void OpenSoloCircuit()
        {
            var host = GetComponent<SoloCircuitPresenter>();
            if (host == null) host = gameObject.AddComponent<SoloCircuitPresenter>();
            host.Initialize(SaveSystem.Profile, System.DateTime.UtcNow, onBack: null);
        }

        public SoloCircuitPresenter OpenSoloCircuitForTests()
        {
            OpenSoloCircuit();
            return GetComponent<SoloCircuitPresenter>();
        }

        /// <summary>
        /// Opens the CC10 Frontier shell as a POPUP over Empire - same convention as War Room and
        /// Command Circuit (EmpireCanvas stays alive underneath). Cc10FrontierPresenter itself was,
        /// until this change, only ever constructed directly by a test; this is the real production
        /// integration seam. The real deployed gateway (UnityCloudCodeCc10FrontierGateway) is used,
        /// never a fake - RefreshAsync then loads the actual server snapshot, exactly the same
        /// GetFrontierState call every existing test fakes.
        ///
        /// guildId now comes from the real server (WH 0e34c53b, consuming BE ec4b49b3's
        /// GetCallerGuildIdentity): RefreshGuildIdentityAsync() is fired alongside RefreshAsync()
        /// below, and the guildId provider reads client.GuildId, which that call - and only that
        /// call - ever sets. hasGuild=false/guildId=null is a valid, successful no-guild answer, not
        /// a failure; the client already fails closed (GuildId stays/goes null) on any transport
        /// error, unsuccessful result, or malformed response, so this provider never needs its own
        /// guard - it simply reflects whatever the client currently holds, exactly like every other
        /// GuildTerritory/GuildResearch/Rankings read already does via Cc10FrontierPresenter's own
        /// _guildId func. callerPseudonym stays null - GetCallerGuildIdentity does not return one and
        /// this task does not add a pseudonym source; the per-guild contribution ledger inside
        /// GuildTerritory (the only reader of callerPseudonym) simply stays without that one row
        /// until a real pseudonym source exists, same as before this change. cards is real: the same
        /// SaveSystem.Profile.cardProgression CollectionPresenter itself reads, needed for Card
        /// Training/Evolution eligibility previews inside the Frontier shell's own sections.
        /// </summary>
        private void OpenCc10Frontier()
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled && !MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled) return;
            // Another screen (Campaign opened from the World Map, Home's World Map pillar) may have removed the Empire
            // shell while this component survived: rebuild it first so closing the World Map never leaves a blank screen.
            if (_canvasObj == null) { BuildUI(); RefreshPanel(); }
            var host = GetComponent<Cc10FrontierPresenter>();
            if (host == null) host = gameObject.AddComponent<Cc10FrontierPresenter>();
            var client = MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled
                ? new Cc10FrontierClient(new DemoCc10FrontierGateway())
#if MOD_DEMO_DATA
                : new Cc10FrontierClient(new DemoCc10FrontierGateway());
#else
                : new Cc10FrontierClient(new UnityCloudCodeCc10FrontierGateway());
#endif
            System.Action returnOverride = _pendingFrontierBack;
            _pendingFrontierBack = null;
            host.Initialize(
                onBack: () =>
                {
                    // Remember that (and where) the Frontier shell just closed: its persistent Guild jump closes it and opens Guild
                    // Hall in the same frame, and Guild Hall's Back must then return to that section, not skip past it.
                    _frontierClosedFrame = Time.frameCount;
                    _frontierClosedSection = host != null ? host.ActiveSection : null;
                    if (Application.isPlaying) Destroy(host);
                    else DestroyImmediate(host);
                    returnOverride?.Invoke();
                },
                client: client,
                cards: () => SaveSystem.Profile?.cardProgression,
                guildId: () => client.GuildId,
                callerPseudonym: null);
            _ = client.RefreshGuildIdentityAsync();
            _ = client.RefreshAsync();
        }

        /// <summary>Test seam: lets a test supply its own client (a fake gateway) instead of the
        /// real deployed one, while exercising the exact same production entry point (the chip
        /// click path) rather than constructing Cc10FrontierPresenter directly. Wires guildId the
        /// same way the real path does - () => testClient.GuildId - so a test can drive a fake
        /// GetCallerGuildIdentity response through the real chip click and assert on the real
        /// downstream effect, for both the has-guild and no-guild cases.</summary>
        public Cc10FrontierPresenter OpenCc10FrontierForTests(Cc10FrontierClient testClient = null)
        {
            if (testClient == null)
            {
                OpenCc10Frontier();
                return GetComponent<Cc10FrontierPresenter>();
            }
            var host = GetComponent<Cc10FrontierPresenter>();
            if (host == null) host = gameObject.AddComponent<Cc10FrontierPresenter>();
            host.Initialize(
                onBack: () =>
                {
                    if (Application.isPlaying) Destroy(host);
                    else DestroyImmediate(host);
                },
                client: testClient,
                cards: () => SaveSystem.Profile?.cardProgression,
                guildId: () => testClient.GuildId,
                callerPseudonym: null);
            return host;
        }

        /// <summary>Pixel size of a rect on the 1920x1080 canvas (anchor chain up to the canvas).</summary>
        private static Vector2 CanvasPixelSize(RectTransform target)
        {
            var chain = new System.Collections.Generic.List<RectTransform>();
            for (Transform t = target; t != null && t.GetComponent<Canvas>() == null; t = t.parent) chain.Add((RectTransform)t);
            chain.Reverse();
            float w = 1920f, h = 1080f;
            foreach (RectTransform r in chain)
            {
                w = (r.anchorMax.x - r.anchorMin.x) * w + r.offsetMax.x - r.offsetMin.x;
                h = (r.anchorMax.y - r.anchorMin.y) * h + r.offsetMax.y - r.offsetMin.y;
            }
            return new Vector2(w, h);
        }

        /// <summary>Transparent, non-decorative hit padding so a compact visual control still presents at least <paramref name="minPx"/>
        /// on each axis. The pad is a child of the button, so the button keeps its callback and remains the only action owner.</summary>
        private static void AddHitPadding(RectTransform control, float minPx)
        {
            Vector2 size = CanvasPixelSize(control);
            Transform existing = control.Find("HitPad");
            RectTransform pr;
            Image img;
            if (existing != null)
            {
                pr = (RectTransform)existing;
                img = pr.GetComponent<Image>();
            }
            else
            {
                GameObject pad = new GameObject("HitPad", typeof(RectTransform), typeof(Image));
                pad.transform.SetParent(control, false);
                pr = (RectTransform)pad.transform;
                img = pad.GetComponent<Image>();
            }
            // Use an explicit centered reference-pixel rect rather than relying on stretch offsets:
            // the latter can be reinterpreted by a late parent reflow and leave a 52.7px chip hit
            // region even though the requested minimum was 56px. The rail grid supplies the
            // separation; keep the pad at the requested size so adjacent hit regions stay
            // independent instead of expanding across the neighboring route.
            float targetPx = minPx;
            pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f);
            pr.pivot = new Vector2(0.5f, 0.5f);
            pr.sizeDelta = new Vector2(targetPx, targetPx);
            pr.anchoredPosition = Vector2.zero;
            img.color = new Color(1f, 1f, 1f, 0f);
            img.raycastTarget = true;
            pr.SetAsFirstSibling();
        }

        public Vector2 VariantChipHitSizeForTests(string chipName)
        {
            Transform chip = _canvasObj != null ? _canvasObj.transform.Find("EmpireConstructionRoot/VariantStrip/" + chipName) : null;
            Transform pad = chip != null ? chip.Find("HitPad") : null;
            RectTransform rt = (RectTransform)(pad != null ? pad : chip);
            return rt != null ? CanvasPixelSize(rt) : Vector2.zero;
        }

        private void CreateVariantChip(Transform parent, string name, string label, EmpireBuildingKind kind,
            float left, float right, System.Action onClickOverride = null)
        {
            GameObject chip = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            chip.transform.SetParent(parent, false);
            Image img = chip.GetComponent<Image>();
            HomeV3UiLibrary.ApplyNeutralActionButton(chip.GetComponent<Button>(), img, HexColor("#0F1A24"));
            EmpireBuildingKind captured = kind;
            if (onClickOverride != null)
                chip.GetComponent<Button>().onClick.AddListener(() => onClickOverride());
            else
                chip.GetComponent<Button>().onClick.AddListener(() => OpenBuildingDetail(captured));
            SetNormalizedRect(chip.GetComponent<RectTransform>(), left, 0.08f, right, 0.92f);
            // MS-CC11-100 (real build screenshot, not a cosmetic nit): the strip has grown from 5
            // to 8 chips over several passes, and a fixed-pixel decorative scrim went off-canvas on
            // the rightmost chip TWICE already (6 chips, now 8) because it never tracked the
            // chip's own real width. Read the chip's actual on-screen pixel width (already valid
            // immediately after SetNormalizedRect - anchor-based sizing needs no layout pass) and
            // clamp the scrim to a fraction of it, so a future chip-count change can't repeat this.
            float chipPixelWidth = chip.GetComponent<RectTransform>().rect.width;
            float scrimWidth = Mathf.Clamp(chipPixelWidth * 0.55f, 60f, 100f);
            UISharedFoundation.AddLocalGradientScrim(chip.transform, Vector2.zero, new Vector2(scrimWidth, 36f), UISharedFoundation.GradientDirection.TopToBottom, 0.95f);
            Text chipLabel = UISharedFoundation.CreateText(chip.transform, "Label", label, UITextRole.Caption, TextAnchor.MiddleCenter,
                Color.white, true, new Vector2(200f, 28f));
            // Sized from the chip's real pixel width so a long caption ("MEMORY EXPEDITION") never spills into its neighbour.
            chipLabel.fontSize = Mathf.Clamp(Mathf.FloorToInt(chipPixelWidth * 0.86f / (Mathf.Max(1, label.Length) * 0.60f)), 12, 20);
            chipLabel.resizeTextForBestFit = false;
            // Best-fit alone does not stop Wrap from breaking a long label ("MEMORY EXPEDITION")
            // onto a second line once the strip holds 8 chips - a real OVERFLOW regression
            // (UiGeometryRegressionTests), since the label's fixed StretchFull band is only one
            // line tall. These chip labels are single-line captions by design: Overflow lets
            // best-fit shrink the font to keep them on one line instead of wrapping.
            chipLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            chipLabel.fontStyle = FontStyle.Bold;
            UISharedFoundation.ApplyTextShadow(chipLabel);
            UISharedFoundation.StretchFull(chipLabel.rectTransform);
            chip.AddComponent<InteractionStateController>().Tier = UIDesignTokens.FrameTier.Tier3Utility;
        }

        /// <summary>CC12-MS-EMPIRE-WORLD-VIEWPORT: the approved Empire world backdrop
        /// (Assets/Resources/UI/Backdrops/Zihan_City_NO NAMES.jpg, 3840x2160 - distinct from
        /// Campaign's own backdrop, never reused here). Fixed design-time marker positions in the
        /// backdrop's own native pixel space, adapted from the approved Empire layout reference's
        /// hub-and-spoke relative arrangement (castle at top centre, the remaining buildings
        /// fanning out below it) - not server data, the same class of fixed placement Campaign's
        /// own MeasuredNodeAnchorsPx already uses for its stage nodes. Covers the exact same ten
        /// destinations the old RemainingStructuresStrip covered (GuildHall keeps its existing
        /// separate left-rail "Alliance" entry, unchanged).</summary>
        // Placement sheet APPROVED_ART/EMPIRE/Empire_Terrain_Approved_2026-10-11_PLACEMENT_SHEET.md: per building, the baked medallion centre and
        // the baked label plate (x0,y0,x1,y1), native px of the 5760x3240 terrain, origin top-left. The terrain already draws the ten buildings,
        // their medallions and empty plates; the runtime adds only the tap area and the plate text. GuildHall is not on the terrain.
        private static readonly (EmpireBuildingKind kind, float cx, float cy, float px0, float py0, float px1, float py1)[] EmpireWorldMarkers =
        {
            (EmpireBuildingKind.Castle, 2726f, 549f, 2549f, 625f, 2931f, 704f),
            (EmpireBuildingKind.Academy, 1332f, 791f, 1152f, 869f, 1534f, 946f),
            (EmpireBuildingKind.Quarry, 4019f, 570f, 3818f, 646f, 4216f, 727f),
            (EmpireBuildingKind.Barracks, 1265f, 1376f, 1072f, 1458f, 1467f, 1535f),
            (EmpireBuildingKind.TrainingGrounds, 3971f, 1254f, 3775f, 1340f, 4180f, 1418f),
            (EmpireBuildingKind.Storage, 2408f, 1642f, 2230f, 1722f, 2603f, 1800f),
            (EmpireBuildingKind.Embassy, 4994f, 1619f, 4794f, 1699f, 5197f, 1779f),
            (EmpireBuildingKind.Prison, 3808f, 1987f, 3605f, 2068f, 4004f, 2146f),
            (EmpireBuildingKind.TreeOfKnowledge, 978f, 2117f, 801f, 2208f, 1182f, 2286f),
            (EmpireBuildingKind.Gate, 4698f, 2486f, 4502f, 2563f, 4905f, 2647f),
        };

        private const string EmpireWorldBackdropPath = "Assets/Editor/TestArt/Empire/Empire_Terrain_Approved_5760x3240.png";      // CR-334: the classic map is test-only: the texture lives outside Resources and loads in the editor only
        private const float EmpireWorldBackdropNativeW = 5760f, EmpireWorldBackdropNativeH = 3240f;
        // 1.0 = the approved terrain shown 1:1 in native pixels: 5760x3240 is exactly 3x the 1920x1080 canvas, so the window scrolls (swipe) over
        // x 0..(5760 - viewport width), y 0..(3240 - viewport height).
        private const float EmpireWorldViewportScale = 1f;
        /// <summary>World viewport as normalized (xMin, yMin, xMax, yMax) of EmpireConstructionRoot: canvas px x 220-1546, y 223-872.</summary>
        public static readonly Vector4 EmpireWorldViewportNorm = new Vector4(0f, 0f, 1f, 1f); // the whole working area; built FIRST so every control draws above it
        private const float EmpireWorldMarkerSize = 120f; // >> the 56x56 minimum interactive region.

        /// <summary>A real, bounded, horizontally-pannable Empire world viewport: the approved
        /// backdrop rendered larger than the 1920-wide screen (preserveAspect, never stretched or
        /// squeezed to fit), with one marker per building at a fixed world position, each a single
        /// real hit target opening the exact same destination CreateStructureTile already used
        /// (Academy -> real Research; everything else -> the existing OpenBuildingDetail popup).
        /// The backdrop itself is non-raycast; only the markers take input. No speed-up control of
        /// any kind is added here - markers only open the existing popup, which has none either.</summary>
        private void BuildEmpireWorldViewport(Transform parent)
        {
            GameObject viewportRoot = new GameObject("EmpireWorldViewport", typeof(RectTransform));
            viewportRoot.transform.SetParent(parent, false);
            // Clear of every other actionable region: right of EmpireLeftNav (x < 214), left of VariantStrip (x >= 1570),
            // above CollectConstructionButton (y >= 880). Root spans (32,136,1856,872).
            SetNormalizedRect(viewportRoot.GetComponent<RectTransform>(), EmpireWorldViewportNorm.x, EmpireWorldViewportNorm.y, EmpireWorldViewportNorm.z, EmpireWorldViewportNorm.w);
            viewportRoot.transform.SetAsFirstSibling(); // under the rows, chips and buttons: they keep their taps; empty terrain takes the swipe

            // Same delayed action-band reveal RemainingStructuresStrip already used - carried over
            // unchanged, not a new animation timing.
            CanvasGroup viewportGroup = viewportRoot.AddComponent<CanvasGroup>();
            if (Application.isPlaying)
            {
                StartCoroutine(ScreenTransitionPresentation.DelayedFadeIn(
                    viewportGroup, ScreenTransitionPresentation.ActionBandRevealDelayMs,
                    ScreenTransitionPresentation.ActionBandRevealMs, MotionPolicy.ReduceMotion));
            }

            GameObject scrollGo = new GameObject("EmpireWorldScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(viewportRoot.transform, false);
            UISharedFoundation.StretchFull(scrollGo.GetComponent<RectTransform>());
            Image scrollBg = scrollGo.GetComponent<Image>();
            scrollBg.color = new Color(0f, 0f, 0f, 0.001f); // ScrollRect needs a raycastable Image to receive the drag itself.

            GameObject viewportMask = new GameObject("Viewport", typeof(RectTransform), typeof(Mask), typeof(Image));
            viewportMask.transform.SetParent(scrollGo.transform, false);
            UISharedFoundation.StretchFull(viewportMask.GetComponent<RectTransform>());
            Image maskImg = viewportMask.GetComponent<Image>();
            maskImg.color = Color.white;
            maskImg.raycastTarget = false;
            viewportMask.GetComponent<Mask>().showMaskGraphic = false;

            float contentW = EmpireWorldBackdropNativeW * EmpireWorldViewportScale;
            float contentH = EmpireWorldBackdropNativeH * EmpireWorldViewportScale;
            GameObject content = new GameObject("WorldContent", typeof(RectTransform));
            content.transform.SetParent(viewportMask.transform, false);
            RectTransform contentRect = content.GetComponent<RectTransform>();
            // Anchors and pivot at the centre so the zoomed terrain stays centred where it is smaller than the view (CR-23); children keep their
            // top-left anchors, so every marker's anchoredPosition is still its native terrain px.
            contentRect.anchorMin = new Vector2(0.5f, 0.5f);
            contentRect.anchorMax = new Vector2(0.5f, 0.5f);
            contentRect.pivot = new Vector2(0.5f, 0.5f);
            contentRect.sizeDelta = new Vector2(contentW, contentH);
            // Start with the Castle in view: window = EmpireWorldViewportNorm of the root (32,136,1856,872); offset clamped to the terrain.
            float viewW = (EmpireWorldViewportNorm.z - EmpireWorldViewportNorm.x) * 1856f, viewH = (EmpireWorldViewportNorm.w - EmpireWorldViewportNorm.y) * 872f;
            float offX = StartOffsetClear(2726f * EmpireWorldViewportScale - viewW * 0.5f, viewW, contentW, true);
            float offY = StartOffsetClear(549f * EmpireWorldViewportScale - viewH * 0.4f, viewH, contentH, false);
            _worldContentRect = contentRect;
            _zoomContent = new Vector2(contentW, contentH);
            _zoomView = new Vector2(viewW, viewH);
            _zoomScale = _zoomTarget = EmpireWorldZoom.DetailScale;
            _zoomStop = EmpireZoomStop.Detail;
            UpdateZoomButtons();      // CR-408: the control was first updated before the content size was known, which left ZOOM OUT disabled at DETAIL until the first zoom
            _markerLabelObjects.Clear();
            contentRect.localScale = Vector3.one;
            contentRect.anchoredPosition = EmpireWorldZoom.AnchoredFromOffset(new Vector2(offX, offY), 1f, _zoomContent, _zoomView);

            GameObject backdropGo = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
            backdropGo.transform.SetParent(content.transform, false);
            UISharedFoundation.StretchFull(backdropGo.GetComponent<RectTransform>());
            Image backdropImg = backdropGo.GetComponent<Image>();
#if UNITY_EDITOR
            Sprite backdropSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(EmpireWorldBackdropPath);
#else
            Sprite backdropSprite = null;      // a player build never draws the classic map (the living scene is the Empire); the flat colour below is the fallback
#endif
            if (backdropSprite != null)
            {
                backdropImg.sprite = backdropSprite;
                backdropImg.type = Image.Type.Simple;
                backdropImg.preserveAspect = true; // native aspect is already 16:9 (3840x2160); this guarantees it regardless.
                backdropImg.color = Color.white;
            }
            else
            {
                backdropImg.color = new Color(0.08f, 0.09f, 0.12f, 1f);
#if UNITY_EDITOR
                Debug.LogWarning($"[Empire] Failed to load world viewport backdrop '{EmpireWorldBackdropPath}'.");
#endif
            }
            backdropImg.raycastTarget = false;

            PlayerProfile profile = SaveManager.SaveData;
            // D43: runtime values in the two baked banner wells (placement sheet W1 pickaxe plate, W2 padlock plate; the baked placeholder bars are
            // about x 280..500 at y 876..920 and y 1128..1172). Pickaxe = Materials, padlock = Gold; plain Cinzel text, no new art.
            _wellMaterialsText = CreateWellText(content.transform, "WellText_Materials", 284f, 872f, 504f, 924f);
            _wellGoldText = CreateWellText(content.transform, "WellText_Gold", 284f, 1124f, 504f, 1176f);
            RefreshWellTexts(profile);
            _plates.Clear();
            foreach (var marker in EmpireWorldMarkers)
                CreateEmpireWorldMarker(content.transform, marker.kind, marker.cx, marker.cy, marker.px0, marker.py0, marker.px1, marker.py1, profile);
            RefreshWorldPlates(profile);
            foreach (var activity in EmpireActivityMarkers)
            {
                if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled) continue; // CR-71: no guild / Frontier / expedition marker in a release build
                if (activity.id == "WarRoom" && TacticalPuzzleLibrary.IsEmpty) continue; // CR-85 / D158: no War Room route in ANY build while the library has no definition
#if !MOD_DEMO_DATA
                // CR-49 (N-58): FRONTIER and GUILD HALL follow the same demo gate as the Home rail's WORLD MAP / GUILD.
                if (activity.id == "Frontier" || activity.id == "GuildHall") continue;
#endif
                CreateActivityMarker(content.transform, activity.id, activity.label, activity.glyph, activity.cx, activity.cy);
            }

            ScrollRect scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.content = contentRect;
            scroll.viewport = (RectTransform)viewportMask.transform;
            // The real bounded terrain scroll: both axes, so Castle, Tree of Knowledge and Storage are reachable. Direct drag,
            // no inertia, hard clamp; the detail overlay is a separate canvas and never moves with the terrain.
            BoundedScroll.Configure(scroll, horizontal: true, vertical: true);
            scroll.scrollSensitivity = 0f; // the wheel zooms (below), it does not scroll
            _worldScroll = scroll;
            EmpireWorldZoomInput zoomInput = scrollGo.AddComponent<EmpireWorldZoomInput>();
            zoomInput.OnWheel = direction => ZoomBy(direction > 0 ? EmpireWorldZoom.WheelFactor : 1f / EmpireWorldZoom.WheelFactor);
            zoomInput.OnDoubleTap = ToggleEmpireZoom;
        }

        /// <summary>CR-16: a start offset (as near to <paramref name="desired"/> as possible) at which neither window edge lands inside a building plate, so no
        /// plate shown at the start is cut off ("GARRISON" read "RISON"). Searches outwards in 8 px steps; falls back to the clamped desired value.</summary>
        private static float StartOffsetClear(float desired, float view, float content, bool horizontal)
        {
            float max = Mathf.Max(0f, content - view);
            float s = EmpireWorldViewportScale;
            bool Clear(float off)
            {
                foreach (var m in EmpireWorldMarkers)
                {
                    float a = (horizontal ? m.px0 : m.cy - 99f) * s, b = (horizontal ? m.px1 : m.py1) * s;
                    if (off > a && off < b) return false;
                    if (off + view > a && off + view < b) return false;
                }
                return true;
            }
            float start = Mathf.Clamp(desired, 0f, max);
            for (float d = 0f; d <= 600f; d += 8f)
            {
                float lo = Mathf.Clamp(start - d, 0f, max), hi = Mathf.Clamp(start + d, 0f, max);
                if (Clear(lo)) return lo;
                if (Clear(hi)) return hi;
            }
            return start;
        }

        private Text _wellMaterialsText, _wellGoldText;

        private Text CreateWellText(Transform parent, string name, float left, float top, float right, float bottom)
        {
            float s = EmpireWorldViewportScale;
            Text t = UISharedFoundation.CreateText(parent, name, string.Empty, UITextRole.Body, TextAnchor.MiddleLeft,
                HexColor("#F2E5C9"), true, new Vector2((right - left) * s, (bottom - top) * s));
            Font cinzel = HomeArtBoundLayout.CinzelBold();
            if (cinzel != null) t.font = cinzel;
            t.fontSize = 26;
            t.fontStyle = FontStyle.Bold;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 20;
            t.resizeTextMaxSize = 26;
            UISharedFoundation.ApplyTextShadow(t);
            RectTransform r = t.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.sizeDelta = new Vector2((right - left) * s, (bottom - top) * s);
            r.anchoredPosition = new Vector2(left * s, -top * s);
            return t;
        }

        /// <summary>Real resources only: Gold = PlayerProfile.gold, Materials = PlayerProfile.constructionMaterials (the same two the header pills show).</summary>
        private void RefreshWellTexts(PlayerProfile profile)
        {
            if (_wellMaterialsText != null) _wellMaterialsText.text = StringTable.F("empirepresenter.well_materials", "Materials  {0}", WalletFormat.Number(profile != null ? profile.constructionMaterials : 0));
            if (_wellGoldText != null) _wellGoldText.text = StringTable.F("empirepresenter.well_gold", "Gold  {0}", WalletFormat.Number(profile != null ? profile.gold : 0));
        }

        private void CreateEmpireWorldMarker(Transform parent, EmpireBuildingKind kind, float cx, float cy, float px0, float py0, float px1, float py1, PlayerProfile profile)
        {
            EmpireBuildingDefinition def = EmpireBuildingRoster.Get(kind);
            float s = EmpireWorldViewportScale;
            // One tap area from just above the baked medallion (radius <= 99) down to the bottom of its plate, as wide as the plate.
            float left = px0 * s, right = px1 * s, top = (cy - 99f) * s, bottom = py1 * s;
            GameObject marker = new GameObject("WorldMarker_" + kind, typeof(RectTransform), typeof(Image), typeof(Button));
            marker.transform.SetParent(parent, false);
            RectTransform markerRect = marker.GetComponent<RectTransform>();
            markerRect.anchorMin = new Vector2(0f, 1f);
            markerRect.anchorMax = new Vector2(0f, 1f);
            markerRect.pivot = new Vector2(0.5f, 0.5f);
            markerRect.anchoredPosition = new Vector2((left + right) * 0.5f, -(top + bottom) * 0.5f);
            markerRect.sizeDelta = new Vector2(right - left, bottom - top);

            // Transparent hit region: the terrain already draws the building, its medallion and the plate.
            Image markerImg = marker.GetComponent<Image>();
            markerImg.sprite = null;
            markerImg.color = new Color(0f, 0f, 0f, 0.004f);
            markerImg.raycastTarget = true;
            marker.GetComponent<Button>().targetGraphic = markerImg;
            marker.GetComponent<Button>().transition = Selectable.Transition.None;

            EmpireBuildingKind captured = kind;
            // CC11-MS-EMPIRE-RESEARCH-009's own routing, preserved exactly: Academy opens the real
            // Research surface directly; every other marker opens the existing detail popup.
            if (kind == EmpireBuildingKind.Academy)
                marker.GetComponent<Button>().onClick.AddListener(() =>
                {
                    if (MyriadOfDragons.Metagame.ReleaseFlags.ResearchSandboxEnabled) EmpireResearchPresenter.Open(_canvasObj.transform, RefreshPanel); else if (MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled) OpenCc10FrontierOnResearch(); else OpenBuildingDetail(captured); // CR-71: Research is a Frontier section
                });
            else
                marker.GetComponent<Button>().onClick.AddListener(() => OpenBuildingDetail(captured));

            BuildPlateOverlay(marker.transform, kind, cx, cy, px0, py0, px1, py1, left, top);

            // Runtime text inside the baked plate (the plate interior is about 6-10 px inside its gold border).
            GameObject labelGo = new GameObject("MarkerLabel", typeof(RectTransform));
            labelGo.transform.SetParent(marker.transform, false);
            RectTransform lr = labelGo.GetComponent<RectTransform>();
            lr.anchorMin = Vector2.zero;
            lr.anchorMax = Vector2.one;
            lr.offsetMin = new Vector2(12f, 8f);                                  // plate bottom == marker bottom
            lr.offsetMax = new Vector2(-12f, -((py0 * s - top) + 8f));            // plate top inset from the marker top
            int level = EmpireBuildingLevels.HasStoredLevel(kind) ? EmpireBuildingLevels.LevelOf(profile, kind) : 0;
            string statusLine = EmpireBuildingLevels.HasStoredLevel(kind) ? $"Lv {level}" : string.Empty;
            Text label = UISharedFoundation.CreateText(labelGo.transform, "Name",
                ShortTileLabel(kind, def.DisplayName) + (string.IsNullOrEmpty(statusLine) ? string.Empty : "  " + statusLine),
                UITextRole.Caption, TextAnchor.MiddleCenter, HexColor("#F2E5C9"), true, new Vector2(300f, 56f));
            label.fontSize = 26;
            label.fontStyle = FontStyle.Bold;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 22;
            label.resizeTextMaxSize = 26;
            UISharedFoundation.StretchFull(label.rectTransform);
            if (kind == EmpireBuildingKind.Barracks || kind == EmpireBuildingKind.Gate)
            {
                // Keep the two long Home/Empire marker captions in their own lower plate band;
                // the terrain plates are adjacent in the review crop and full-height labels can
                // visually collide even when their hit regions do not.
                lr.offsetMin = new Vector2(14f, 16f);
                lr.offsetMax = new Vector2(-14f, -16f);
                label.alignment = TextAnchor.MiddleCenter;
            }
            _markerLabelObjects.Add(labelGo);
            if (_plates.TryGetValue(kind, out PlateWidgets widgets))
            {
                widgets.Label = label;
                widgets.BaseName = ShortTileLabel(kind, def.DisplayName);
            }
        }

        // ---- CR-22 (D51): building plate states on the terrain (KIT_EMPIRE_STATES_V1; reference Empire_BuildingPlateStates). Idle keeps the baked plate and
        // medallion; every other state overlays the kit's plate and medallion ring + icon (+ progress bar and timer while building, + the exclaim badge when ready).
        private sealed class PlateWidgets
        {
            public EmpireBuildingKind Kind;
            public GameObject Root;
            public Image Plate, Ring, Icon, Badge, BarTrack, BarFill, TimerPlate;
            public Text Timer, Label, Level;
            public GameObject CostRoot;          // CR-67: the "have/need" chip above the building (Gold, Materials)
            public Text GoldCost, MaterialsCost;
            public string BaseName;
            public float BarFullWidth;
        }

        private readonly System.Collections.Generic.Dictionary<EmpireBuildingKind, PlateWidgets> _plates =
            new System.Collections.Generic.Dictionary<EmpireBuildingKind, PlateWidgets>();
        private static readonly System.Collections.Generic.Dictionary<string, Sprite> StatesPlateCache = new System.Collections.Generic.Dictionary<string, Sprite>();
        private float _nextPlateTick;

        public EmpireBuildingPlateState PlateStateForTests(EmpireBuildingKind kind) =>
            EmpireBuildingPlateStates.Resolve(SaveManager.SaveData, kind);
        public bool HasPlateOverlayForTests(EmpireBuildingKind kind) => _plates.TryGetValue(kind, out PlateWidgets w) && w.Root != null && w.Root.activeSelf;

        private static Sprite StatesKit(string piece) => EmpireBasePlates3D.LoadAny(piece);      // CR-256

        private static Sprite StatesPlate(string piece)
        {
            if (StatesPlateCache.TryGetValue(piece, out Sprite cached) && cached != null) return cached;
            Sprite src = StatesKit(piece);
            if (src == null) return null;
            Sprite sliced = Sprite.Create(src.texture, src.rect, new Vector2(0.5f, 0.5f), src.pixelsPerUnit, 0, SpriteMeshType.FullRect, new Vector4(50f, 14f, 50f, 14f));
            sliced.name = piece + "_sliced";
            StatesPlateCache[piece] = sliced;
            return sliced;
        }

        private static Image PlateImage(Transform parent, string name, float wx, float wy, float ww, float wh, float left, float top)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform r = go.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(wx - left, -(wy - top));
            r.sizeDelta = new Vector2(ww, wh);
            Image img = go.GetComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = true;
            return img;
        }

        private void BuildPlateOverlay(Transform marker, EmpireBuildingKind kind, float cx, float cy, float px0, float py0, float px1, float py1, float left, float top)
        {
            float s = EmpireWorldViewportScale;
            var w = new PlateWidgets { Kind = kind };
            var root = new GameObject("StateOverlay", typeof(RectTransform));
            root.transform.SetParent(marker, false);
            UISharedFoundation.StretchFull(root.GetComponent<RectTransform>());
            w.Root = root;

            // CR-67: the cost chip "have/need" for Gold and Materials (real wallet), above the medallion. Only upgradeable buildings show it (RefreshWorldPlates decides).
            Image chipRoot = PlateImage(marker, "CostChip", cx * s, (cy - 99f - 34f) * s, 400f * s, 44f * s, left, top);
            chipRoot.sprite = null; chipRoot.color = new Color(0.03f, 0.035f, 0.05f, 0.82f); chipRoot.preserveAspect = false;
            w.CostRoot = chipRoot.gameObject;
            Image goldIcon = new GameObject("GoldIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            goldIcon.transform.SetParent(chipRoot.transform, false); goldIcon.sprite = StatesKit("ES_HUD_Gold_CoinIcon"); goldIcon.preserveAspect = true; goldIcon.raycastTarget = false; goldIcon.enabled = goldIcon.sprite != null;
            SetNormalizedRect(goldIcon.rectTransform, 0.01f, 0.08f, 0.11f, 0.92f);
            w.GoldCost = UISharedFoundation.CreateText(chipRoot.transform, "GoldHaveNeed", string.Empty, UITextRole.Caption, TextAnchor.MiddleLeft, HexColor("#F2E5C9"), true, new Vector2(150f, 40f));
            w.GoldCost.fontSize = 24; w.GoldCost.fontStyle = FontStyle.Bold; w.GoldCost.raycastTarget = false; w.GoldCost.horizontalOverflow = HorizontalWrapMode.Overflow;
            SetNormalizedRect(w.GoldCost.rectTransform, 0.12f, 0f, 0.5f, 1f);
            Image matIcon = new GameObject("MaterialsIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            matIcon.transform.SetParent(chipRoot.transform, false); matIcon.sprite = StatesKit("ES_HUD_Materials_IngotIcon"); matIcon.preserveAspect = true; matIcon.raycastTarget = false; matIcon.enabled = matIcon.sprite != null;
            SetNormalizedRect(matIcon.rectTransform, 0.52f, 0.08f, 0.62f, 0.92f);
            w.MaterialsCost = UISharedFoundation.CreateText(chipRoot.transform, "MaterialsHaveNeed", string.Empty, UITextRole.Caption, TextAnchor.MiddleLeft, HexColor("#F2E5C9"), true, new Vector2(150f, 40f));
            w.MaterialsCost.fontSize = 24; w.MaterialsCost.fontStyle = FontStyle.Bold; w.MaterialsCost.raycastTarget = false; w.MaterialsCost.horizontalOverflow = HorizontalWrapMode.Overflow;
            SetNormalizedRect(w.MaterialsCost.rectTransform, 0.63f, 0f, 1f, 1f);
            _markerLabelObjects.Add(w.CostRoot); // counter-scaled with the zoom like the name labels
            w.CostRoot.SetActive(false);

            float plateCx = (px0 + px1) * 0.5f * s, plateCy = (py0 + py1) * 0.5f * s;
            // CR-45: the baked terrain plate stays as the small name tag under the building (no overlay plate over the painted art); the state is a SMALL badge
            // (lock / hammer / up-arrow / level number) on the shoulder of the baked medallion instead of a 222px ring over it.
            w.Plate = PlateImage(root.transform, "StatePlate", plateCx, plateCy, 1f, 1f, left, top);
            w.Plate.enabled = false;
            w.Ring = PlateImage(root.transform, "StateRing", (cx + 92f) * s, (cy + 70f) * s, 112f * s, 112f * s, left, top);
            if (kind == EmpireBuildingKind.Academy)
            {
                // CR-49 (N-30): the Academy marker opens Research (CC11 routing, unchanged); its upgrade ladder is reached from this badge.
                w.Ring.raycastTarget = true;
                Button ringButton = w.Ring.gameObject.AddComponent<Button>();
                ringButton.targetGraphic = w.Ring;
                ringButton.transition = Selectable.Transition.None;
                ringButton.onClick.AddListener(() => { if (MyriadOfDragons.Metagame.ReleaseFlags.ResearchSandboxEnabled) EmpireResearchPresenter.Open(_canvasObj.transform, RefreshPanel); else OpenBuildingDetail(EmpireBuildingKind.Academy); });
            }
            w.Icon = PlateImage(root.transform, "StateIcon", (cx + 92f) * s, (cy + 70f) * s, 72f * s, 72f * s, left, top);
            w.Level = UISharedFoundation.CreateText(w.Ring.transform, "Level", string.Empty, UITextRole.Caption, TextAnchor.MiddleCenter, HexColor("#F2E5C9"), true, new Vector2(100f, 60f));
            w.Level.fontSize = 36; w.Level.fontStyle = FontStyle.Bold; w.Level.raycastTarget = false;
            if (HomeArtBoundLayout.CinzelBold() != null) w.Level.font = HomeArtBoundLayout.CinzelBold();
            UISharedFoundation.StretchFull(w.Level.rectTransform);
            w.Badge = PlateImage(root.transform, "StateBadge", (cx + 74f) * s, (cy - 78f) * s, 86f * s, 86f * s, left, top);
            w.BarTrack = PlateImage(root.transform, "StateBarTrack", plateCx, (py1 + 28f) * s, (px1 - px0) * s, 32f * s, left, top);
            w.BarTrack.type = Image.Type.Sliced;
            w.BarTrack.preserveAspect = false;
            w.BarFullWidth = (px1 - px0 - 24f) * s;
            w.BarFill = PlateImage(root.transform, "StateBarFill", plateCx, (py1 + 28f) * s, w.BarFullWidth, 14f * s, left, top);
            w.BarFill.preserveAspect = false;
            w.BarFill.color = new Color(0.95f, 0.72f, 0.28f, 1f);
            RectTransform fillRect = w.BarFill.rectTransform; // grows from the track's left end
            fillRect.pivot = new Vector2(0f, 0.5f);
            fillRect.anchoredPosition = new Vector2(plateCx - w.BarFullWidth * 0.5f - left, -((py1 + 28f) * s - top));
            w.TimerPlate = PlateImage(root.transform, "StateTimerPlate", plateCx, (py1 + 78f) * s, 300f * s, 62f * s, left, top);
            w.TimerPlate.type = Image.Type.Sliced;
            w.TimerPlate.preserveAspect = false;
            w.Timer = UISharedFoundation.CreateText(w.TimerPlate.transform, "Timer", string.Empty, UITextRole.Caption, TextAnchor.MiddleCenter,
                HexColor("#F2E5C9"), true, new Vector2(240f, 40f));
            w.Timer.fontSize = 24; w.Timer.fontStyle = FontStyle.Bold; w.Timer.raycastTarget = false;
            if (HomeArtBoundLayout.CinzelBold() != null) w.Timer.font = HomeArtBoundLayout.CinzelBold();
            RectTransform tr = w.Timer.rectTransform;
            tr.anchorMin = new Vector2(0.18f, 0f); tr.anchorMax = new Vector2(0.96f, 1f); tr.offsetMin = tr.offsetMax = Vector2.zero;
            root.SetActive(false);
            _plates[kind] = w;
        }

        private static string PlatePiece(EmpireBuildingPlateState state)
        {
            switch (state)
            {
                case EmpireBuildingPlateState.UpgradeAvailable: return "UpgradeAvailable";
                case EmpireBuildingPlateState.Construction: return "Construction";
                case EmpireBuildingPlateState.ReadyToCollect: return "ReadyToCollect";
                case EmpireBuildingPlateState.InsufficientResources: return "InsufficientResources";
                case EmpireBuildingPlateState.MaxLevel: return "MaxLevel";
                default: return "Idle";
            }
        }

        private static string PlateIcon(EmpireBuildingPlateState state)
        {
            switch (state)
            {
                case EmpireBuildingPlateState.UpgradeAvailable: return "ES_MedallionIcon_UpgradeArrow_Red";
                case EmpireBuildingPlateState.Construction: return "ES_MedallionIcon_Hammers";
                case EmpireBuildingPlateState.ReadyToCollect: return "ES_MedallionIcon_CollectBox";
                case EmpireBuildingPlateState.MaxLevel: return "ES_MedallionIcon_Star_Laurel";
                default: return null; // Idle / InsufficientResources: the level number (or the lock when the Castle prerequisite is unmet)
            }
        }

        /// <summary>CR-67: "have/need" for an upgradeable building: the real wallet (Gold = profile.gold, Materials = profile.constructionMaterials) over the quote's cost; a figure
        /// the wallet cannot cover is red. Hidden for buildings that cannot be upgraded now (max level, Castle prerequisite, a running or finished project).</summary>
        private void UpdateCostChip(PlateWidgets w, PlayerProfile profile, EmpireBuildingKind kind, EmpireBuildingPlateState state)
        {
            if (w.CostRoot == null) return;
            bool show = profile != null && EmpireBuildingRoster.Get(kind).HasUpgradeLadder
                && (state == EmpireBuildingPlateState.Idle || state == EmpireBuildingPlateState.UpgradeAvailable || state == EmpireBuildingPlateState.InsufficientResources);
            EmpireUpgradeQuote quote = show ? EmpireUpgradeQuote.For(profile, kind) : default;
            if (show && (quote.Block == EmpireUpgradeBlock.MaxLevel || EmpireUpgradeQuote.IsRequirementBlock(quote.Block) || quote.Block == EmpireUpgradeBlock.NotYetAvailable)) show = false;
            w.CostRoot.SetActive(show);
            if (!show) return;
            Color ok = HexColor("#F2E5C9"), bad = new Color(1f, 0.42f, 0.36f);
            w.GoldCost.text = EmpireBuildingDisplay.HaveNeed(profile.gold, quote.GoldCost);
            w.GoldCost.color = EmpireBuildingDisplay.IsShort(profile.gold, quote.GoldCost) ? bad : ok;
            w.MaterialsCost.text = EmpireBuildingDisplay.HaveNeed(profile.constructionMaterials, quote.MaterialsCost);
            w.MaterialsCost.color = EmpireBuildingDisplay.IsShort(profile.constructionMaterials, quote.MaterialsCost) ? bad : ok;
        }

        private void RefreshWorldPlates(PlayerProfile profile)
        {
            long now = EmpireConstructionTimer.UtcNowMs;
            foreach (var kv in _plates)
            {
                PlateWidgets w = kv.Value;
                if (w == null || w.Root == null) continue;
                EmpireBuildingKind kind = kv.Key;
                EmpireBuildingPlateState state = EmpireBuildingPlateStates.Resolve(profile, kind);
                int level = EmpireBuildingLevels.HasStoredLevel(kind) ? EmpireBuildingLevels.LevelOf(profile, kind) : 0;
                bool locked = state == EmpireBuildingPlateState.Idle && EmpireBuildingRoster.Get(kind).HasUpgradeLadder
                    && EmpireUpgradeQuote.IsRequirementBlock(EmpireUpgradeQuote.For(profile, kind).Block);
                float demoProgress = -1f; int demoSeconds = 0;
#if MOD_DEMO_DATA
                if (EmpireDemoBuildings.TryGet(kind, out EmpireDemoBuildings.Entry demo))
                {
                    state = demo.State; level = demo.Level; locked = demo.Locked;
                    demoProgress = state == EmpireBuildingPlateState.Construction ? demo.Progress : -1f; demoSeconds = demo.SecondsLeft;
                }
#endif
                UpdateCostChip(w, profile, kind, state);
                bool overlay = state != EmpireBuildingPlateState.Idle || locked || (level > 0 && (EmpireBuildingRoster.Get(kind).HasUpgradeLadder || demoProgress >= 0f || locked));
                w.Root.SetActive(overlay);

                // CR-74 (D112): the label is the building name and level only; the state is a badge (icon + short word), never glued to the name.
                if (w.Label != null) w.Label.text = EmpireCopyD112.MapLabel(w.BaseName, level);
                if (!overlay) continue;

                string piece = state == EmpireBuildingPlateState.InsufficientResources || state == EmpireBuildingPlateState.Idle ? "Idle" : PlatePiece(state);
                w.Ring.sprite = StatesKit("ES_Medallion_" + piece + "_Ring_Empty");
                w.Ring.enabled = w.Ring.sprite != null;
                string iconPiece = PlateIcon(state);
                w.Icon.sprite = locked ? Resources.Load<Sprite>("UI/Icons3D/Icon_Locked") : iconPiece != null ? StatesKit(iconPiece) : null;
                w.Icon.enabled = w.Icon.sprite != null;
                w.Level.gameObject.SetActive(w.Icon.sprite == null);
                w.Level.text = level > 0 ? level.ToString() : string.Empty;
                w.Badge.sprite = StatesKit("ES_CollectBadge_Exclaim");
                w.Badge.enabled = state == EmpireBuildingPlateState.ReadyToCollect && w.Badge.sprite != null;

                bool building = state == EmpireBuildingPlateState.Construction;
                w.BarTrack.sprite = StatesPlate("ES_ProgressBar_Track_Empty");
                w.BarTrack.enabled = building && w.BarTrack.sprite != null;
                w.BarFill.enabled = building;
                w.BarFill.rectTransform.sizeDelta = new Vector2(w.BarFullWidth * (demoProgress >= 0f ? demoProgress : EmpireBuildingPlateStates.Progress(profile, kind, now)), w.BarFill.rectTransform.sizeDelta.y);
                w.TimerPlate.sprite = StatesPlate("ES_TimerPlate_Empty");
                bool badged = building || state == EmpireBuildingPlateState.ReadyToCollect || state == EmpireBuildingPlateState.MaxLevel;
                w.TimerPlate.enabled = badged && w.TimerPlate.sprite != null;
                w.Timer.gameObject.SetActive(badged && EmpireWorldZoom.PlateTextVisible(_zoomScale));
                w.Timer.text = EmpireCopyD112.BadgeWord(state, building ? EmpireConstructionTimer.FormatDuration(demoProgress >= 0f ? demoSeconds : EmpireBuildingPlateStates.SecondsRemaining(profile, kind, now)) : null);
            }
        }

        // ---- CR-67: ambient layer (engine only until AE-21's strips are approved: the spot table is empty, nothing is drawn at a guessed place) ----
        private readonly EmpireAmbientEngine _ambient = new EmpireAmbientEngine();
        private bool _ambientConfigured;

        /// <summary>CR-74: AE-21's approved loops (Torch_Flicker, Empire_Banner_Flutter, Birds_Crossing) at native terrain px: torches beside the building plates, banners above the Castle, Barracks and Gate, birds across the sky.</summary>
        public static System.Collections.Generic.List<EmpireAmbientEngine.Spot> DefaultAmbientSpots()
        {
            const string torch = "UI/Empire/Ambient/Torch_Flicker_loop_8", banner = "UI/Empire/Ambient/Empire_Banner_Flutter_loop_8", birds = "UI/Empire/Ambient/Birds_Crossing_loop_8";
            var list = new System.Collections.Generic.List<EmpireAmbientEngine.Spot>();
            int n = 0;
            foreach (var m in EmpireWorldMarkers)
            {
                list.Add(new EmpireAmbientEngine.Spot { SheetBase = torch, TerrainPos = new Vector2(m.px0 - 40f, m.py0 - 70f), Size = 140f, Fps = 12f, PeriodSeconds = 0.1f, StartOffset = 0.13f * n });
                list.Add(new EmpireAmbientEngine.Spot { SheetBase = torch, TerrainPos = new Vector2(m.px1 + 40f, m.py0 - 70f), Size = 140f, Fps = 12f, PeriodSeconds = 0.1f, StartOffset = 0.13f * n + 0.07f });
                if (m.kind == EmpireBuildingKind.Castle || m.kind == EmpireBuildingKind.Barracks || m.kind == EmpireBuildingKind.Gate)
                    list.Add(new EmpireAmbientEngine.Spot { SheetBase = banner, TerrainPos = new Vector2(m.cx, m.cy - 330f), Size = 220f, Fps = 10f, PeriodSeconds = 0.1f, StartOffset = 0.2f * n });
                n++;
            }
            list.Add(new EmpireAmbientEngine.Spot { SheetBase = birds, TerrainPos = new Vector2(1900f, 260f), Size = 420f, Fps = 8f, PeriodSeconds = 9f, StartOffset = 2f });
            list.Add(new EmpireAmbientEngine.Spot { SheetBase = birds, TerrainPos = new Vector2(4300f, 200f), Size = 420f, Fps = 8f, PeriodSeconds = 13f, StartOffset = 6f });
            // CR-82: AE-25's activity loops (Road_Walk_East is held: head cropped). Positions are native terrain px (centre), estimated from the building placement table until a
            // measured road/yard rect exists: a walker on the road between Barracks and Storage, sparring beside the Training Grounds plate, workers at the Quarry.
            list.Add(new EmpireAmbientEngine.Spot { SheetBase = "UI/Empire/Ambient/Road_Walk_West_loop_8", TerrainPos = new Vector2(1836f, 1509f), Size = 200f, Fps = 10f, PeriodSeconds = 6f, StartOffset = 1f });
            list.Add(new EmpireAmbientEngine.Spot { SheetBase = "UI/Empire/Ambient/Road_Walk_West_loop_8", TerrainPos = new Vector2(1780f, 1565f), Size = 200f, Fps = 10f, PeriodSeconds = 6f, StartOffset = 4f, FlipX = true }); // D153: East = West mirrored
            list.Add(new EmpireAmbientEngine.Spot { SheetBase = "UI/Empire/Ambient/Training_Sparring_loop_8", TerrainPos = new Vector2(3640f, 1300f), Size = 260f, Fps = 10f, PeriodSeconds = 1f, StartOffset = 0.5f });
            list.Add(new EmpireAmbientEngine.Spot { SheetBase = "UI/Empire/Ambient/Quarry_Workers_loop_8", TerrainPos = new Vector2(3770f, 640f), Size = 260f, Fps = 8f, PeriodSeconds = 1f, StartOffset = 0.9f });
            return list;
        }
        public EmpireAmbientEngine AmbientEngineForTests => _ambient;

        private void TickAmbient()
        {
            if (!_ambientConfigured) { _ambient.Configure(DefaultAmbientSpots()); _ambientConfigured = true; }
            if (_worldContentRect == null || _ambient.Count == 0 || MotionPolicy.ReduceMotion || !Application.isPlaying) return; // off under Reduced Motion
            foreach (int i in _ambient.Tick(Time.unscaledDeltaTime))
            {
                EmpireAmbientEngine.Spot spot = _ambient.SpotAt(i);
                var go = new GameObject("Ambient_" + spot.SheetBase, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_worldContentRect, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(spot.Size, spot.Size);
                if (spot.FlipX) rt.localScale = new Vector3(-1f, 1f, 1f); // CR-82: east-bound = the West strip mirrored (same frames and timing)
                rt.anchoredPosition = new Vector2(spot.TerrainPos.x, -spot.TerrainPos.y);
                Image img = go.GetComponent<Image>();
                img.raycastTarget = false; img.preserveAspect = true;
                Sprite[] frames = SpriteStrip.Load(spot.SheetBase);
                if (frames != null && frames.Length > 0)
                {
                    img.sprite = frames[0];
                    StartCoroutine(CombatFx.PlayStrip(go, img, frames, spot.Fps));
                }
                else
                {
                    // static fallback while the sheet is missing: a soft warm glow for a moment (never animated)
                    img.sprite = CombatFx.Glow(); img.color = new Color(1f, 0.82f, 0.45f, 0.35f);
                    TransientUiDestroy.Now(go, 1.5f);
                }
            }
        }

        private void Update()
        {
#if MOD_DEMO_DATA
            if (_living != null && _canvasObj != null && Input.GetKeyDown(KeyCode.F9)) { Transform dbgChip = _canvasObj.transform.Find("Btn_LivingDebug"); if (dbgChip != null) dbgChip.gameObject.SetActive(!dbgChip.gameObject.activeSelf); }
#endif
            if (_living != null) { TickLiving(); return; } // EMP-2
            TickAmbient();
            // The running project's plate counts down once a second; the tick that finishes it hands over to the normal refresh (Collect lane + plate).
            UpdateZoom();
            if (_plates.Count == 0 || Time.unscaledTime < _nextPlateTick) return;
            _nextPlateTick = Time.unscaledTime + 1f;
            PlayerProfile profile = SaveManager.SaveData;
            if (profile == null || !EmpireConstructionSlots.AnyBuilding(profile)) return;
            if (EmpireConstructionService.AdvanceIfDue(profile)) RefreshPanel();
            else RefreshWorldPlates(profile);
        }

        /// <summary>The five buildings that had no UI presence at all until now.</summary>
        private static readonly EmpireBuildingKind[] RemainingStructures =
        {
            EmpireBuildingKind.Storage,
            EmpireBuildingKind.TrainingGrounds,
            EmpireBuildingKind.Quarry,
            EmpireBuildingKind.Academy,
            EmpireBuildingKind.TreeOfKnowledge,
        };


        /// <summary>Tile-only label, separate from `def.DisplayName` (register 3aede59) -
        /// DisplayName stays the full building name everywhere else (detail popup, etc.), never
        /// touched here. Two names wrap to two lines at 24px bold in this ~72px tile and overflow
        /// the geometry gate by 15.8px even after the tile/band were already grown as far as this
        /// strip allows (see CreateStructureTile's own SetNormalizedRect comment) - shortened
        /// instead of shrinking below the font floor or growing the tile further. Every other
        /// building's real name already fits on one line, so it passes through unchanged.</summary>
        private static string ShortTileLabel(EmpireBuildingKind kind, string displayName)
        {
            switch (kind)
            {
                case EmpireBuildingKind.Academy: return "RESEARCH"; // DUP-6: the plate opens Research, so it says so
                case EmpireBuildingKind.TrainingGrounds: return "TRAINING";
                case EmpireBuildingKind.TreeOfKnowledge: return "KNOWLEDGE";
                default: return displayName.ToUpperInvariant();
            }
        }


        /// <summary>CC12-MS-EMPIRE-WORLD-VIEWPORT: counts the five "had no UI presence at all"
        /// buildings' world markers specifically (Storage/TrainingGrounds/Quarry/Academy/
        /// TreeOfKnowledge) - same semantics as the retired "Structure_" prefix, now
        /// "WorldMarker_" shared with the other five buildings, so this filters by name rather
        /// than by prefix alone.</summary>
        private static readonly string[] FormerlyUnreachedBuildingTileNames =
        {
            "WorldMarker_Storage", "WorldMarker_TrainingGrounds", "WorldMarker_Quarry",
            "WorldMarker_Academy", "WorldMarker_TreeOfKnowledge",
        };

        public int StructureTileCountForTests =>
            _canvasObj == null ? 0 : _canvasObj.GetComponentsInChildren<Button>(true)
                .Count(b => FormerlyUnreachedBuildingTileNames.Contains(b.name));

        private void CreateBuildingRow(Transform parent, string rowName, string buttonName,
            EmpireBuildingKind kind, float bottom, float top, UnityEngine.Events.UnityAction onUpgrade)
        {
            GameObject row = new GameObject(rowName, typeof(RectTransform), typeof(Image), typeof(Button));
            row.transform.SetParent(parent, false);
            Image rowBg = row.GetComponent<Image>();
            rowBg.raycastTarget = true;
            Button rowButton = row.GetComponent<Button>();
            rowButton.targetGraphic = rowBg;
            rowButton.transition = Selectable.Transition.None;
            EmpireBuildingKind captured = kind;
            rowButton.onClick.AddListener(() => OpenBuildingDetail(captured));
            SetNormalizedRect(row.GetComponent<RectTransform>(), 0.03f, bottom, 0.97f, top);
            // Flat strip, not a repeated bordered box per row (UIUX handoff: "no repeated row boxes").
            Color rowPlate = UIFrozenTokens.ColorHeader;
            rowBg.color = new Color(rowPlate.r, rowPlate.g, rowPlate.b, 0.5f);
            row.AddComponent<InteractionStateController>().Tier = UIDesignTokens.FrameTier.Tier2Section;

            Text rowText = UISharedFoundation.CreateText(row.transform, "RowSummary", "",
                UITextRole.Body, TextAnchor.MiddleLeft, HexColor("#F2E5C9"), true, new Vector2(900f, 80f));
            rowText.fontSize = 24;
            rowText.fontStyle = FontStyle.Bold;
            rowText.horizontalOverflow = HorizontalWrapMode.Wrap;
            rowText.verticalOverflow = VerticalWrapMode.Overflow;
            rowText.raycastTarget = false;
            SetNormalizedRect(rowText.rectTransform, 0.02f, 0.08f, 0.72f, 0.92f);

            CreateActionButton(row.transform, buttonName, "UPGRADE", 0.74f, 0.1f, 0.98f, 0.9f, onUpgrade);
        }

        private static GameObject CreateActionButton(Transform parent, string name, string label,
            float left, float bottom, float right, float top, UnityEngine.Events.UnityAction onClick,
            bool primary = false)
        {
            GameObject buttonRoot = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            buttonRoot.transform.SetParent(parent, false);
            Image bg = buttonRoot.GetComponent<Image>();
            Button button = buttonRoot.GetComponent<Button>();
            if (primary)
            {
                HomeV3UiLibrary.ApplyPrimaryActionButton(button, bg);
            }
            else
            {
                bg.color = HexColor("#0F1A24");
                HomeV3UiLibrary.ApplyNavTileButton(button, bg);
            }
            button.onClick.AddListener(onClick);
            SetNormalizedRect(buttonRoot.GetComponent<RectTransform>(), left, bottom, right, top);
            UISharedFoundation.AddLocalGradientScrim(buttonRoot.transform, Vector2.zero, new Vector2(200f, 50f), UISharedFoundation.GradientDirection.TopToBottom, 0.95f);

            Text buttonLabel = UISharedFoundation.CreateText(buttonRoot.transform, "ActionLabel", label,
                UITextRole.Display, TextAnchor.MiddleCenter, Color.white, true, new Vector2(220f, 36f));
            buttonLabel.fontSize = 28;
            buttonLabel.fontStyle = FontStyle.Bold;
            UISharedFoundation.ApplyTextShadow(buttonLabel);
            UISharedFoundation.StretchFull(buttonLabel.rectTransform);
            buttonRoot.AddComponent<InteractionStateController>().Tier =
                primary ? UIDesignTokens.FrameTier.Tier1Hero : UIDesignTokens.FrameTier.Tier2Section;
            return buttonRoot;
        }

        private static void SetNormalizedRect(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static Color HexColor(string hex, float alpha = 1f)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
            {
                c.a = alpha;
                return c;
            }

            return Color.white;
        }

        public void TeardownUI()
        {
            _terrain = null;      // CR-537: its objects go with the canvas
            if (_world3d != null) { _world3d = null; EmpireWorldPilot.Close(); }      // CR-406: the 3D Home goes with its screen
            // Port CR Empire nested presenter teardown: Empire can host sibling presenters while
            // its shell remains alive (World Map/Frontier, Guild Hall, Memory/Tactical expedition
            // popups). Tear their roots down synchronously so no stale raycaster survives a route
            // change out of Empire - the exact "single-owner raycasts, no hidden legacy canvas"
            // requirement; previously only EmpireBuildingDetailPresenter was covered.
            DestroyNestedPresenter<Cc10FrontierPresenter>();
            DestroyNestedPresenter<GuildHallEntryPresenter>();
            DestroyNestedPresenter<MemoryExpeditionPresenter>();
            DestroyNestedPresenter<TacticalPuzzlePresenter>();

            EmpireBuildingDetailPresenter detail = GetComponent<EmpireBuildingDetailPresenter>();
            if (detail != null)
            {
                detail.TeardownUI();
                if (Application.isPlaying) Destroy(detail);
                else DestroyImmediate(detail);
            }

            _rootCanvasGroup = null;
            _living = null;
            _homeChrome = null;
            _chapterPanel = null;
            _worldContentRect = null;
            _worldScroll = null;
            _zoomInButton = _zoomOutButton = null;
            _empireScrollRect = null;
            _empireCanvasRectMask = null;
            _constructionStateOverlay = null;
            _collectStateOverlay = null;
            if (_canvasObj == null) return;
            if (Application.isPlaying)
            {
                // Destroy() lands at the end of the frame: hide the outgoing Empire canvas NOW so
                // Back/Avatar handoff never leaves it (and its raycast targets) live beside the
                // next screen for one frame - same fix already applied to CampaignMapPresenter,
                // DeckBuilderPresenter, EmpireExpeditionPresenter and EmpireBuildingDetailPresenter.
                _canvasObj.SetActive(false);
                Destroy(_canvasObj);
            }
            else DestroyImmediate(_canvasObj);
            _canvasObj = null;
        }

        private void DestroyNestedPresenter<T>() where T : Component
        {
            T nested = GetComponent<T>();
            if (nested == null) return;
            if (nested is GuildHallEntryPresenter guildHall) guildHall.TeardownUI();
            else if (nested is MemoryExpeditionPresenter expedition) expedition.TeardownUI();
            else if (nested is TacticalPuzzlePresenter puzzle) puzzle.TeardownUI();
            if (Application.isPlaying) Destroy(nested);
            else DestroyImmediate(nested);
        }

        private void OnDestroy() { Debug.Log("[CR-596] EmpirePresenter destroyed (canvasWasBuilt=" + (_canvasObj != null) + ") | " + CampaignMapPresenter.CallerSummary()); TeardownUI(); }
    }
}
