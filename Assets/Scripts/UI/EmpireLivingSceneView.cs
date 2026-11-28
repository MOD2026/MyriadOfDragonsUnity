using System;
using System.Collections.Generic;
using MyriadOfDragons.Data;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// EMP-2: the LIVING Empire scene: ONE full-bleed painted scene (UX109, 1920x1080) that pans by drag and zooms 1x-2x (clamped to the scene), with a budget of walkers on the roads
    /// (<see cref="EmpireWalkerSim"/>), looping ambient strips at fixed anchors, invisible building tap areas (the paths file's polygons), a tiny status badge per building and one name plate shown only
    /// on tap. Legacy uGUI, procedural: built by <see cref="Build"/>, driven by this MonoBehaviour's Update (timing and drawing only; the walk logic is the plain sim). Reduced Motion: no walkers,
    /// every strip frozen on frame 1, no zoom smoothing. Debug overlay (MOD_DEMO_DATA builds only) draws roads, nodes, work bands and tap polygons.
    /// </summary>
    public sealed partial class EmpireLivingSceneView : MonoBehaviour
    {
        public const string SceneResource = "UI/Empire/Living/EmpireScene_1920x1080";
        public const string PathsResource = "Config/empire_paths";
        public const int WalkerBudget = 80;           // EMP-8: about 25-30 of them inside the default-zoom window (about 44 percent of the scene)
        public const float MinZoom = 1.2f, MaxZoom = 1.6f, DefaultZoom = 1.5f, FocusZoom = 1.6f, GlideSeconds = 0.35f, TapMoveLimit = 12f;
        public const float BaseTorchSize = 40f;       // CR-147: the 256 px frame drawn at 0.25x (a flame core is 20-40 px wide)
        public const float WalkerScale = 0.45f;   // EMP-6a default (config "walkerScale" overrides): a person reads about 36 px tall at 1x on the 1920 scene (cell 96 px, figure 56-76 px) = about 55 px at the 1.5x default zoom
        private const float WalkerBoost = 2.24f;      // CR-361: 1.6x; CR-371: another 1.4x (about 2.24x the base scale)
        private float _walkerScale = WalkerScale * WalkerBoost, _cartScale = 1f;
        public static readonly Vector2 DefaultCenterFraction = new Vector2(0.5f, 0.35f);   // the Castle / Gate area
        /// <summary>CR-379: the walker budgets for this device tier (High keeps the authored numbers).</summary>
        public static int WalkerPoolNow => DeviceTiers.WalkerPool(DeviceTiers.Current);
        public static int WalkersOnScreenMaxNow => DeviceTiers.Current == DeviceTier.High ? HighWalkersMax : DeviceTiers.WalkersOnScreenMax(DeviceTiers.Current);
        public static int WalkersOnScreenMinNow => DeviceTiers.Current == DeviceTier.High ? HighWalkersMin : DeviceTiers.WalkersOnScreenMin(DeviceTiers.Current);
        /// <summary>CR-475: the High-tier walker window; the authored consts until empire_ambient.json "npc" min/max replace them (10 to 14 shipped).</summary>
        public static int HighWalkersMin = MinVisibleWalkers, HighWalkersMax = MaxVisibleWalkers;
        public const int MaxTorches = 4, MaxBaseTorches = 24, MaxBirds = 2, MinVisibleWalkers = 18, MaxVisibleWalkers = 26;

        public Action<EmpireBuildingKind> OnBuildingTapped;
        public LivingPaths Paths { get; private set; }
        public EmpireWalkerSim Sim { get; private set; }
        public float Zoom => _scale;
        public int WalkerCount => Sim != null ? Sim.Walkers.Length : 0;

        private RectTransform _viewport, _content, _walkerLayer, _badgeLayer, _plate;
        private Text _plateText;
        private float _scale = 1f, _plateUntil;
        private bool _pressed, _moved; private Vector2 _pressScreen, _lastScreen;
        private float _pinchStart; private float _pinchStartScale;
        private Image[] _walkerImgs = new Image[0];
        private int[] _order = new int[0], _rank = new int[0];
        private float _sortTimer;
        private readonly Dictionary<string, Sprite[][]> _sheets = new Dictionary<string, Sprite[][]>();
        private readonly List<Strip> _strips = new List<Strip>();
        private readonly Dictionary<string, Badge> _badges = new Dictionary<string, Badge>();
        private Camera _cam; private bool _lastReduced;
        // EMP-7: ambient + activity layer (data in Config/empire_ambient.json)
        private EmpireAmbientData _ambient = new EmpireAmbientData();
        private EmpireAmbientLayer _ambientLayer;
        private RectTransform _stationLayer;
        private sealed class StationVisual { public Image Img; public string Sheet; public Vector2 Pos; public float Phase; }
        private readonly List<StationVisual> _stations = new List<StationVisual>();
        // CR-100: weather, tap glow / ripple, upgrade burst, timer bubbles
        private int _seed;
        // CR-109: the bare-land scene (3D building sprites, state plates, resource HUD)
        private bool _baseMode;
        private float ZMin => _baseMode ? EmpireMapCamera.MinZoom : MinZoom;                  // CR-112/141: the bare-land scene fits the screen at zoom 1 (the whole base visible, never blank), up to 2
        private float ZDefault => _baseMode ? EmpireMapCamera.DefaultZoom : DefaultZoom;     // CR-141: 1.35, the base is larger than the screen
        private Vector2 _velocity; private float _lastTapTime = -10f; private string _lastTapKey;
        private bool _plateDirty = true; private float _plateTimer;
        private readonly Dictionary<string, EmpirePlotGraphic> _plots = new Dictionary<string, EmpirePlotGraphic>();
        private EmpireBaseMap _baseMap;
        private EmpireGrid _baseGrid;
        private readonly Dictionary<string, Vector2Int> _baseAnchors = new Dictionary<string, Vector2Int>();
        private readonly Dictionary<string, Image> _baseSprites = new Dictionary<string, Image>();
        private readonly Dictionary<string, EmpirePlateUi> _plateUis = new Dictionary<string, EmpirePlateUi>();
        private EmpireResourceHud _hud;
        public bool BaseMode => _baseMode;
        // CR-108: per-building effect layers (Config/empire_building_fx.json)
        private EmpireBuildingFxTable _buildingFx = new EmpireBuildingFxTable();
        private EmpireBuildingFxLayer _buildingFxLayer;
        // CR-101: build / move mode
        private EmpireBuildMode _build;
        private InMemoryEmpirePlacementStore _placements;
        private EmpireBasePlacementStore _baseStore;
        private EmpireBuildModeLayer _buildLayer;
        private readonly Dictionary<string, LivingBuilding> _paintedBuildings = new Dictionary<string, LivingBuilding>();   // the painting's own anchors (never edited)
        private readonly Dictionary<string, Vector2Int> _paintedAnchors = new Dictionary<string, Vector2Int>();
        private GameObject _btnBuild, _btnConfirm, _btnCancel; private Text _btnBuildLabel;
        private bool _buildCandidate, _ghostDrag; private string _candKind; private float _candStart; private Vector2 _candScreen; private Vector2Int _dragOffset;
        public const float LongPressSeconds = 0.45f;
        public EmpireBuildMode BuildMode => _build;
        private EmpireWeatherLayer _weather;
        private RectTransform _fxLayer;
        private sealed class FxItem { public Image Img; public Text Txt; public float Age, Life; public int Kind; public Vector2 Pos, BaseSize; public Sprite[] Frames; public bool Instant; }
        private readonly List<FxItem> _fx = new List<FxItem>();
        private const int FxGlow = 0, FxRipple = 1, FxBurst = 2, FxFloat = 3;
        /// <summary>Master weather intensity 0..1 (rain, dust motes, ember sparks).</summary>
        public float WeatherIntensity { get => _weather != null ? _weather.Sim.Intensity : 0f; set { if (_weather != null) _weather.Sim.Intensity = Mathf.Clamp01(value); } }
#if MOD_DEMO_DATA
        private GameObject _debug;
#endif

        private const int GroupTorch = 0, GroupBird = 1, GroupWaterfall = 2, GroupWork = 3, GroupBanner = 4;
        private sealed class Strip { public Image Img; public Sprite[] Frames; public float Fps, Offset; public int Group; public Rect Bounds; public Vector2 Center; public bool Active = true; }
        private sealed class Badge { public RectTransform Root; public Image Icon; public Text Label; public bool Counting; public Vector2 Offset; }

        // ---- EMP-3: sheets are CONFIG-DRIVEN (Resources/Config/empire_npc_sheets.json): cell size, fps and scale per sheet name, which sheet each walker kind / work loop plays. Frames per row and rows come from the
        // texture itself (width / cell, height / cell), so a 16-24 frame, 192x192 cell, one-row-per-heading sheet drops in by editing the JSON only. These are the defaults when the file or an entry is missing.
        private sealed class SheetInfo { public Vector2Int Cell = new Vector2Int(96, 96); public float Fps = 12f, Scale = 1f, Feet = 8f / 96f; }
        private readonly Dictionary<string, SheetInfo> _sheetInfo = new Dictionary<string, SheetInfo>();
        private readonly Dictionary<WalkerKind, string> _walkSheets = new Dictionary<WalkerKind, string>
        {
            { WalkerKind.Villager, "NPC_Villager_Walk_96x96" }, { WalkerKind.Worker, "NPC_Worker_Walk_96x96" }, { WalkerKind.Soldier, "NPC_Soldier_Walk_96x96" },
            { WalkerKind.Merchant, "NPC_Merchant_Walk_96x96" }, { WalkerKind.Cart, "NPC_CartHorse_Walk_128x96" },
        };
        private readonly Dictionary<string, string> _workSheets = new Dictionary<string, string>
        {
            { "Worker_Hammering", "NPC_Worker_Hammering_96x96" }, { "Worker_CarryingCrate", "NPC_Worker_CarryingCrate_96x96" },
            { "Soldier_Drilling", "NPC_Soldier_Drilling_96x96" }, { "Scholar_Reading", "NPC_Scholar_Reading_96x96" },
        };

        private void LoadSheetConfig()
        {
            _sheetInfo["NPC_CartHorse_Walk_128x96"] = new SheetInfo { Cell = new Vector2Int(128, 96) };
            TextAsset ta = Resources.Load<TextAsset>("Config/empire_npc_sheets");
            var root = ta != null ? EmpireJson.Obj(EmpireJson.Parse(ta.text)) : null;
            if (root == null) return;
            if (root.TryGetValue("walkerScale", out object wsc)) _walkerScale = EmpireJson.Num(wsc) * WalkerBoost;   // EMP-6a: walker and work-loop figures share this scale
            if (root.TryGetValue("cartScale", out object csc)) _cartScale = EmpireJson.Num(csc);       // multiplier on top of the cart sheet's own (larger) cell
            var walk = EmpireJson.Obj(root.TryGetValue("walk", out object w) ? w : null);
            if (walk != null) foreach (var kv in walk) if (Enum.TryParse(kv.Key, out WalkerKind k) && kv.Value is string s) _walkSheets[k] = s;
            var work = EmpireJson.Obj(root.TryGetValue("work", out object wk) ? wk : null);
            if (work != null) foreach (var kv in work) if (kv.Value is string s) _workSheets[kv.Key] = s;
            var sheets = EmpireJson.Obj(root.TryGetValue("sheets", out object sh) ? sh : null);
            if (sheets != null)
                foreach (var kv in sheets)
                {
                    var o = EmpireJson.Obj(kv.Value); if (o == null) continue;
                    var info = new SheetInfo();
                    if (o.TryGetValue("cell", out object c)) { Vector2 cv = EmpireJson.Vec(c); info.Cell = new Vector2Int((int)cv.x, (int)cv.y); }
                    if (o.TryGetValue("fps", out object f)) info.Fps = EmpireJson.Num(f);
                    if (o.TryGetValue("scale", out object sc)) info.Scale = EmpireJson.Num(sc);
                    if (o.TryGetValue("feet", out object ft)) info.Feet = EmpireJson.Num(ft);
                    _sheetInfo[kv.Key] = info;
                }
        }

        private SheetInfo InfoFor(string sheet)
        {
            if (!_sheetInfo.TryGetValue(sheet, out SheetInfo i)) { i = new SheetInfo(); _sheetInfo[sheet] = i; }
            return i;
        }

        // ---- fixed ambient anchors (scene px): estimated from the UX109 painting (torches and flags sit where the painting draws them) ----
        private static readonly Vector2[] TorchAnchors = { new Vector2(90f, 180f), new Vector2(193f, 158f), new Vector2(122f, 405f), new Vector2(72f, 430f), new Vector2(1085f, 523f), new Vector2(1139f, 533f),
            new Vector2(1243f, 508f), new Vector2(1283f, 484f), new Vector2(1437f, 507f), new Vector2(1334f, 549f), new Vector2(1460f, 604f), new Vector2(1218f, 795f) };
        private static readonly Vector2[] BannerAnchors = { new Vector2(338f, 98f), new Vector2(845f, 56f), new Vector2(1060f, 132f), new Vector2(1640f, 196f), new Vector2(1075f, 425f), new Vector2(1232f, 418f) };
        private static readonly Vector2[] BirdAnchors = { new Vector2(480f, 70f), new Vector2(1480f, 48f), new Vector2(900f, 150f) };

        public static bool Available() => EmpireBaseSceneFlag.Active(out _) || (Resources.Load<Texture2D>(SceneResource) != null && Resources.Load<TextAsset>(PathsResource) != null);

        /// <summary>CR-122: one line at build: which ground is drawn and its scale to the scene (the data frame keeps its own scale).</summary>
        private static void LogGround(string res, Sprite sprite)
        {
            float w = sprite != null && sprite.texture != null ? sprite.texture.width : 0f;
            string name = res.Substring(res.LastIndexOf('/') + 1);
            Debug.Log("[EmpireHome] base=" + name + " scale=" + EmpireBaseMap.GroundScale(w).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture));
        }

        // ================================================================= build
        public static EmpireLivingSceneView Build(Transform canvas, Font font, Font display, int seed)
        {
            TextAsset json = Resources.Load<TextAsset>(PathsResource);
            Sprite scene = Resources.Load<Sprite>(SceneResource);
            bool baseMode = EmpireBaseSceneFlag.Active(out EmpireBaseMap baseMap);              // CR-109: behind a flag; the painted scene stays the default
            if (baseMode) { string groundRes = baseMap.ResolveGroundRes(p => Resources.Load<Texture2D>(p) != null); scene = EmpireSpriteLoader.Load(groundRes); baseMode = scene != null; if (baseMode) LogGround(groundRes, scene); if (!baseMode) Debug.LogWarning("[EmpireHome] the base image could not be turned into a sprite: " + baseMap.BaseRes); }
            if (!baseMode && (json == null || scene == null)) return null;

            var root = new GameObject("EmpireLivingScene", typeof(RectTransform), typeof(RectMask2D));
            root.transform.SetParent(canvas, false);
            var rt = (RectTransform)root.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            EmpireLivingSceneView v = root.AddComponent<EmpireLivingSceneView>();
            v._viewport = rt;
            v._baseMode = baseMode;
            if (baseMode) { v._baseMap = baseMap; v.InitBaseLayout(); }
            else v.Paths = LivingPaths.Parse(json.text);

            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(rt, false);
            v._content = (RectTransform)content.transform;
            v._content.anchorMin = v._content.anchorMax = v._content.pivot = new Vector2(0.5f, 0.5f);
            v._content.sizeDelta = new Vector2(LivingPaths.SceneW, LivingPaths.SceneH);

            Image art = v.NewImage(v._content, "SceneArt", scene, new Rect(0f, 0f, LivingPaths.SceneW, LivingPaths.SceneH));
            art.raycastTarget = false;
            if (baseMode) v.BuildTerrainKitGround(art);

            v.LoadSheetConfig();
            TextAsset ambientJson = Resources.Load<TextAsset>("Config/empire_ambient");
            v._ambient = EmpireAmbientData.Parse(ambientJson != null ? ambientJson.text : null);
            v._ambient.NpcWindow(DeviceTier.High, out HighWalkersMin, out HighWalkersMax); EmpireWalkerSim.SpeedScale = Mathf.Clamp(v._ambient.NpcSpeedScale, 0.25f, 3f);      // CR-475
            v._seed = seed;
            TextAsset bfxJson = Resources.Load<TextAsset>("Config/empire_building_fx");
            v._buildingFx = EmpireBuildingFxTable.Parse(bfxJson != null ? bfxJson.text : null);
            v.InitBuildMode();
            if (baseMode) v.BuildWaterfalls();      // CR-195b: the bare-land ground has its own falls (empire_paths.json baseMode)
            if (!baseMode)
            {
                v.BuildWaterfalls();
                v.BuildStrips();
                // walkers between the scene and the HUD: their own layer, then the badges above them
                v._buildingFxLayer = new EmpireBuildingFxLayer(v.NewLayer("BuildingEffects"), v._buildingFx);     // CR-108: below the walkers and the occluders, follows moved buildings
                v._stationLayer = v.NewLayer("Stations");     // EMP-7: fixed work stations, under the road walkers
                v.BuildStations();
                v._walkerLayer = v.NewLayer("Walkers");
                v.BuildWalkers(seed);
                v.BuildOccluders();      // EMP-6b: ABOVE the walkers and the strips, BELOW the badges and the HUD
            }
            else
            {
                // CR-109: ONE depth-sorted layer holds the building sprites, the stations and the walkers (sorted by the y of their feet / base), so walkers pass behind buildings
                v.BuildPlots();                                  // CR-112 (D358): the plots first, under everything
                v.BuildTerrainKit();                             // FR-360: approved edge, plots, paths, shadows and props
                v._walkerLayer = v.NewLayer("Walkers");
                v.BuildBaseSprites();
                v.BuildPlotMarkers();      // CR-368: a dim "+" construction-site marker on the fixed plot of every unbuilt building
                v.BuildStations();
                v.BuildWalkers(seed);
                v._buildingFxLayer = new EmpireBuildingFxLayer(v.NewLayer("BuildingEffects"), v._buildingFx);     // CR-108 effects on the new sprites, above them
                // The scattered "verified" torch flames (_ambient.Torches3D) are not drawn: the terrain has no torch posts at those points, so they floated over bare ground.
                for (int bi = 0; bi < Mathf.Min(MaxBirds, BirdAnchors.Length); bi++) v.AddStrip("UI/Empire/Ambient/Birds_Crossing_loop_8", BirdAnchors[bi], 60f, 5f, bi * 0.9f, GroupBird, null, 0.9f);     // CR-145: the existing birds also cross the bare-land sky
            }
            v._ambientLayer = new EmpireAmbientLayer(v.NewLayer("SkyAmbient"), v._ambient, seed);
            if (baseMode) v.BuildCityMood();      // CR-368: warm key from the upper left + 12 percent vignette     // EMP-7: mist, clouds, dragon fly-by
            v._weather = new EmpireWeatherLayer(v.NewLayer("Weather"), new EmpireWeather(v._ambient, baseMode ? new List<Vector2>() : v._ambient.Torches.Count > 0 ? (IList<Vector2>)v._ambient.Torches : TorchAnchors, seed + 51, v._ambient.PrecipFor(EmpireAmbientData.ChapterOfProgress(SaveManager.SaveData != null ? SaveManager.SaveData.unlockedStageIds : null)), DeviceTiers.ParticleScaleNow));   // CR-100: under the badges and the HUD, never over their text
            v._fxLayer = v.NewLayer("BuildingFx");
            v._buildLayer = new EmpireBuildModeLayer(v.NewLayer("BuildMode"), v._build);        // CR-101: grid + ghost, above the occluders, below the badges and the HUD
            v._badgeLayer = v.NewLayer("Badges");
            if (baseMode) v.BuildPlates(display != null ? display : font); else v.BuildBadges(font, display);
            v.BuildPlate(display != null ? display : font);
#if MOD_DEMO_DATA
            v.BuildDebug();
#endif
            v.BuildResetButton();
            v.BuildBuildModeHud(display != null ? display : font);
            v.ResetView(false);
            if (baseMode) v.UpdatePlateLayout();      // CR-370: resolve the floating tags once at build (two tags never print over each other)
            return v;
        }

        private RectTransform NewLayer(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_content, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(LivingPaths.SceneW, LivingPaths.SceneH);
            return r;
        }

        /// <summary>Scene px (top-left origin, y down) to content-local position (centre origin, y up).</summary>
        private static Vector2 ToLocal(Vector2 scenePx) => new Vector2(scenePx.x - LivingPaths.SceneW * 0.5f, LivingPaths.SceneH * 0.5f - scenePx.y);

        private Image NewImage(Transform parent, string name, Sprite sprite, Rect scenePxRect)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = scenePxRect.size; r.anchoredPosition = ToLocal(scenePxRect.center);
            Image im = go.GetComponent<Image>(); im.sprite = sprite; im.raycastTarget = false; im.preserveAspect = false; im.enabled = sprite != null;
            return im;
        }

        private void AddStrip(string resourcePath, Vector2 center, float size, float fps, float offset, int group, Rect? rect = null, float alpha = 1f)
        {
            Sprite[] frames = SpriteStrip.Load(resourcePath);
            if (frames == null || frames.Length == 0) return;
            Rect r = rect ?? new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size);
            Image im = NewImage(_content, "Strip_" + resourcePath.Substring(resourcePath.LastIndexOf('/') + 1), frames[0], r);
            im.color = new Color(1f, 1f, 1f, alpha);
            _strips.Add(new Strip { Img = im, Frames = frames, Fps = fps, Offset = offset, Group = group, Bounds = r, Center = r.center });
        }

        private static Sprite[] _shimmerFrames;

        /// <summary>8 frames of soft white vertical streaks sliding down (generated once): the shipped NPC_Waterfall_Shimmer / NPC_Water_Ripple sheets turned out to hold soldier frames, so they are not used.</summary>
        private static Sprite[] ShimmerFrames()
        {
            if (_shimmerFrames != null) return _shimmerFrames;
            const int w = 32, h = 128, n = 8;
            _shimmerFrames = new Sprite[n];
            for (int f = 0; f < n; f++)
            {
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float col = Mathf.Sin(x * 1.9f) * 0.5f + 0.5f;
                        float streak = Mathf.Sin((y + f * (h / (float)n)) * (2f * Mathf.PI / (h / 2f)) + x * 0.7f) * 0.5f + 0.5f;
                        float edge = Mathf.Clamp01(Mathf.Min(x, w - 1 - x) / 6f) * Mathf.Clamp01(Mathf.Min(y, h - 1 - y) / 10f);
                        float a = Mathf.Pow(streak, 4f) * (0.35f + 0.65f * col) * edge * 0.6f;
                        tex.SetPixel(x, y, new Color(0.92f, 0.97f, 1f, a));
                    }
                tex.Apply(false, false);
                _shimmerFrames[f] = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f);
            }
            return _shimmerFrames;
        }

        private static Sprite[] _flowFrames; private static bool _flowTried;

        /// <summary>CR-423: the waterfall sheet is cut by literal SOURCE-pixel cells (341x192, 6 columns, 38 frames), so its importer cap must stay at the source size (CardArtImportSettings.IsPixelCellSheet).</summary>
        public const string WaterfallSheetResource = "UI/Empire/Fx/waterfall_flow_sheet";
        public const int WaterfallFrames = 38, WaterfallCols = 6, WaterfallCellW = 341, WaterfallCellH = 192;
        public static Rect WaterfallFrameRect(int f, int texHeight) { int cx = f % WaterfallCols, cy = f / WaterfallCols; return new Rect(cx * WaterfallCellW, texHeight - (cy + 1) * WaterfallCellH, WaterfallCellW, WaterfallCellH); }

        /// <summary>CR-195: the 38-frame photo-real waterfall loop from AN (waterfall_flow_sheet, 341x192 cells, 6 columns); null when the sheet is missing (the procedural streaks stay the fallback).</summary>
        private static Sprite[] WaterfallFlowFrames()
        {
            if (_flowTried && (_flowFrames == null || _flowFrames[0] != null)) return _flowFrames;
            _flowTried = true;
            Texture2D tex = Resources.Load<Texture2D>(WaterfallSheetResource);
            if (tex == null) return _flowFrames = null;
            _flowFrames = new Sprite[WaterfallFrames];
            for (int f = 0; f < WaterfallFrames; f++) _flowFrames[f] = Sprite.Create(tex, WaterfallFrameRect(f, tex.height), new Vector2(0.5f, 0.5f), 100f);
            return _flowFrames;
        }

        private List<Rect> WaterfallRects()
        {
            if (!_baseMode) return Paths.Waterfalls;
            TextAsset pj = Resources.Load<TextAsset>("Config/empire_paths");
            return pj != null ? LivingPaths.Parse(pj.text).BaseWaterfalls : new List<Rect>();
        }

        private void BuildWaterfalls()
        {
            List<Rect> falls = WaterfallRects();
            Sprite[] flow = MotionPolicy.ReduceMotion ? null : WaterfallFlowFrames();
            if (flow != null)
            {
                for (int i = 0; i < falls.Count; i++)
                {
                    Rect wr = falls[i];
                    Image clip = NewImage(_content, "WaterfallClip_" + i, null, wr); clip.enabled = false;      // a RectMask2D holder at the painted fall's rect: the close-up loop never draws outside it
                    clip.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(12, 12);      // 12 px feathered clip edge: no rectangle edge shows
                    float scale = Mathf.Max(wr.width / 341f, wr.height / 192f);      // cover the rect, scaled DOWN from the photo-real cell, never full screen
                    Image im = NewImage(clip.transform, "Waterfall_" + i, flow[0], wr);
                    var imr = (RectTransform)im.transform; imr.anchoredPosition = Vector2.zero; imr.sizeDelta = new Vector2(341f * scale, 192f * scale);      // centred in the clip, cover-fit
                    im.color = new Color(1f, 1f, 1f, 0.2f);
                    _strips.Add(new Strip { Img = im, Frames = flow, Fps = 12f, Offset = i * 0.37f, Group = GroupWaterfall, Bounds = wr, Center = wr.center });
                }
                return;
            }
            Sprite[] frames = ShimmerFrames();
            for (int i = 0; i < falls.Count; i++)
            {
                Image im = NewImage(_content, "Waterfall_" + i, frames[0], falls[i]); // stretched to the rect, low alpha, never a figure
                im.color = new Color(1f, 1f, 1f, 0.7f);
                _strips.Add(new Strip { Img = im, Frames = frames, Fps = 6f, Offset = i * 0.37f, Group = GroupWaterfall, Bounds = falls[i], Center = falls[i].center });
            }
        }

        private void BuildStrips()
        {
            // EMP-3 clutter limits: torches (at most 4 drawn, only inside the visible window), NO floating banner flags, at most 2 birds, the work strips only while visible
            IList<Vector2> torches = _ambient.Torches.Count > 0 ? (IList<Vector2>)_ambient.Torches : TorchAnchors;
            for (int i = 0; i < torches.Count; i++) AddStrip("UI/Empire/Ambient/Torch_Flicker_loop_8", torches[i] + new Vector2(0f, -6f), 30f, 12f, i * 0.13f, GroupTorch);
            int bi = 0;
            for (int i = 0; i < _ambient.Banners.Count; i++) AddStrip("UI/Empire/Ambient/Empire_Banner_Flutter_loop_8", _ambient.Banners[i], 60f, 9f, bi++ * 0.31f, GroupBanner);
            if (_ambient.Banners.Count == 0 && _buildingFx.Buildings.Count == 0)     // CR-108: the building table now drives banners, torches and work loops
            foreach (string key in new[] { "Castle", "Gate", "Academy" })   // CR-94: at most 3 banners, about 60 px tall, placed beside the roofline anchors of the paths file
                if (Paths.Buildings.TryGetValue(key, out LivingBuilding bb)) AddStrip("UI/Empire/Ambient/Empire_Banner_Flutter_loop_8", BannerAnchor(bb), 60f, 9f, bi++ * 0.31f, GroupBanner);
            for (int i = 0; i < Mathf.Min(MaxBirds, BirdAnchors.Length); i++) AddStrip("UI/Empire/Ambient/Birds_Crossing_loop_8", BirdAnchors[i], 60f, 5f, i * 0.9f, GroupBird, null, 0.9f);
            if (_buildingFx.Buildings.Count == 0 && Paths.Buildings.TryGetValue("TrainingGrounds", out LivingBuilding tg) && tg.HasWorkRect) AddStrip("UI/Empire/Ambient/Training_Sparring_loop_8", tg.WorkRect.center + new Vector2(0f, -8f), 70f, 8f, 0f, GroupWork);
            if (_buildingFx.Buildings.Count == 0 && Paths.Buildings.TryGetValue("Quarry", out LivingBuilding q) && q.HasWorkRect) AddStrip("UI/Empire/Ambient/Quarry_Workers_loop_8", q.WorkRect.center + new Vector2(0f, -10f), 80f, 8f, 0.3f, GroupWork);
        }

        /// <summary>EMP-8: a banner hangs from the building's own roofline / arch: the horizontal middle of the tap polygon's topmost points, just under that edge (not beside the badge, where it floated).</summary>
        public static Vector2 BannerAnchor(LivingBuilding b)
        {
            if (b.TapPolygon == null || b.TapPolygon.Length == 0) return b.Badge + new Vector2(0f, -40f);
            float minY = float.MaxValue; foreach (Vector2 p in b.TapPolygon) if (p.y < minY) minY = p.y;
            float sx = 0f; int n = 0; foreach (Vector2 p in b.TapPolygon) if (p.y < minY + 18f) { sx += p.x; n++; }
            return new Vector2(sx / Mathf.Max(1, n), minY + 34f);
        }

        /// <summary>CR-108: a building's CURRENT bounds in scene px (its tap polygon, which a confirmed move shifts), for the effect anchors.</summary>
        private (bool ok, Rect bounds) BuildingBounds(string key)
        {
            if (_baseMode && _baseGrid != null && _baseAnchors.ContainsKey(key)) return (true, FootprintScene(key));      // CR-264: in the bare-land layout a building's effects follow its grid footprint, not the old painting's tap polygon
            return Paths.Buildings.TryGetValue(key, out LivingBuilding b) && b.TapPolygon != null && b.TapPolygon.Length > 0 ? (true, PolygonBounds(b.TapPolygon)) : (false, default);
        }

        // ================================================================= CR-109 bare-land scene
        private void InitBaseLayout()
        {
            TextAsset gj = Resources.Load<TextAsset>("Config/empire_grid");
            _baseGrid = EmpireGrid.Parse(gj != null ? gj.text : null);
            _baseMap.ApplyFootprints(_baseGrid);
            _baseMap.Register3D(path => { Texture2D tex = Resources.Load<Texture2D>(path); return tex != null ? new Vector2(tex.width, tex.height) : (Vector2?)null; });
            PlayerProfile pf = SaveManager.SaveData;
            bool brandNew = pf == null || pf.buildingPlacements == null || pf.buildingPlacements.Length == 0;       // CR-131: no saved placements at all = the default layout; otherwise the saved ones are authoritative
            foreach (var kv in _baseMap.Resolve(_baseGrid, brandNew ? null : EmpireBasePlacementStore.ReadSaved(pf))) _baseAnchors[kv.Key] = kv.Value;
            int placed3D = 0; foreach (string placedKind in _baseAnchors.Keys) if (_baseMap.Uses3D(placedKind)) placed3D++;
            Debug.Log("[EmpireHome] buildings3D=" + placed3D);
            Paths = EmpireBaseLayout.BuildPaths(_baseMap, _baseGrid, _baseAnchors);
        }

        /// <summary>The 11 BuildingsV2 sprites at their cells; the sprite's base anchor lands on the footprint centre. They live in the walker layer (depth-sorted).</summary>
        private void BuildBaseSprites()
        {
            foreach (var kv in _baseAnchors)
            {
                Sprite s = EmpireSpriteLoader.Load(_baseMap.SpriteResFor(kv.Key, BuildingLevelOf(kv.Key)));     // CR-124: the 3D sprite when it exists, else BuildingsV2
                if (s == null) { Debug.LogWarning("[EmpireHome] no sprite for building " + kv.Key); continue; }
                Image im = NewImage(_walkerLayer, "BuildingSprite_" + kv.Key, s, _baseMap.SpriteRect(_baseGrid, kv.Key, kv.Value));
                im.raycastTarget = false; im.preserveAspect = false;
                _baseSprites[kv.Key] = im;
                MotionKitScene.AttachBuilding(im, kv.Key, BuildingLevelOf(kv.Key));      // CR-357: torches, windows, smoke, banners from building_ambience.json
            }
        }

        private const string TerrainPieceRoot = "UI/EmpireTerrain3DV1/pieces/";

        private Sprite TerrainPiece(string name)
        {
            return EmpireSpriteLoader.Load(TerrainPieceRoot + name);
        }

        private Image TerrainImage(Transform parent, string name, string piece, Rect rect, bool preserve = true)
        {
            Sprite sprite = TerrainPiece(piece);
            if (sprite == null)
            {
                Debug.LogWarning("[EmpireHome] terrain kit piece missing: " + piece);
                return null;
            }
            Image image = NewImage(parent, name, sprite, rect);
            image.raycastTarget = false;
            image.preserveAspect = preserve;
            return image;
        }

        private void BuildTerrainKitGround(Image oldArt)
        {
            Sprite tile = EmpireSpriteLoader.Load("UI/WorldMapGround/WorldMap_Ground_Tile");
            if (tile == null)
            {
                Debug.LogWarning("[EmpireHome] terrain ground tile missing: UI/WorldMapGround/WorldMap_Ground_Tile");
                return;
            }
            Image ground = NewImage(_content, "TerrainKitGround", tile, new Rect(0f, 0f, LivingPaths.SceneW, LivingPaths.SceneH));
            ground.type = Image.Type.Tiled;
            ground.preserveAspect = false;
            ground.color = new Color(0.34f, 0.37f, 0.30f, 1f);
            ground.raycastTarget = false;
            ground.transform.SetSiblingIndex(0);
            if (oldArt != null) oldArt.enabled = false;
        }

        private void BuildTerrainKit()
        {
            RectTransform layer = NewLayer("TerrainKit");
            BuildTerrainKitEdges(layer);
            BuildTerrainKitPlots(layer);
            BuildTerrainKitPaths(layer);
            BuildTerrainKitProps(layer);
        }

        private void BuildTerrainKitEdges(Transform layer)
        {
            TerrainImage(layer, "EdgeCliffLeft", "ET_Edge_Cliff", new Rect(-90f, 150f, 260f, 760f));
            TerrainImage(layer, "EdgeCliffRight", "ET_Edge_Cliff", new Rect(1750f, 150f, 260f, 760f));
            TerrainImage(layer, "EdgeBeach", "ET_Edge_Beach", new Rect(180f, 850f, 1560f, 230f));
            TerrainImage(layer, "EdgeTreeRing", "ET_Edge_TreeRing", new Rect(180f, 70f, 1560f, 220f));
            TerrainImage(layer, "EdgeMistTop", "ET_Edge_Mist", new Rect(100f, 0f, 1720f, 170f));
            TerrainImage(layer, "EdgeMistBottom", "ET_Edge_Mist", new Rect(100f, 900f, 1720f, 180f));
        }

        private void BuildTerrainKitPlots(Transform layer)
        {
            if (_baseGrid == null) return;
            foreach (var kv in _baseAnchors)
            {
                Rect footprint = _baseGrid.ScenePx(_baseGrid.Footprint(kv.Key, kv.Value));
                string size = footprint.width >= 260f || footprint.height >= 260f ? "L" : footprint.width >= 170f || footprint.height >= 170f ? "M" : "S";
                Rect skirt = new Rect(footprint.xMin - 26f, footprint.yMin - 20f, footprint.width + 52f, footprint.height + 46f);
                Rect shadow = new Rect(footprint.xMin + footprint.width * 0.08f, footprint.yMax - 28f, footprint.width * 0.84f, Mathf.Max(34f, footprint.height * 0.24f));
                TerrainImage(layer, "Skirt_" + kv.Key, "ET_Skirt_" + size, skirt);
                TerrainImage(layer, "Plot_" + kv.Key, "ET_Plot_" + size, footprint);
                TerrainImage(layer, "Shadow_" + kv.Key, "ET_Shadow_" + size, shadow);
            }
        }

        private void BuildTerrainKitPaths(Transform layer)
        {
            if (_baseGrid == null || _baseAnchors == null) return;
            Vector2 gate = _baseGrid.FootprintCentre("Gate", _baseAnchors.ContainsKey("Gate") ? _baseAnchors["Gate"] : new Vector2Int(11, 8));
            Vector2 castle = _baseGrid.FootprintCentre("Castle", _baseAnchors.ContainsKey("Castle") ? _baseAnchors["Castle"] : new Vector2Int(3, 1));
            PlaceTerrainPath(layer, "GateCastle", gate, castle, "ET_Path_Straight");
            foreach (var kv in _baseAnchors)
            {
                if (kv.Key == "Gate" || kv.Key == "Castle") continue;
                PlaceTerrainPath(layer, "Gate_" + kv.Key, gate, _baseGrid.FootprintCentre(kv.Key, kv.Value), "ET_Path_Branch");
            }
        }

        private void PlaceTerrainPath(Transform layer, string name, Vector2 a, Vector2 b, string piece)
        {
            Vector2 delta = b - a; float length = delta.magnitude;
            if (length < 1f) return;
            Rect rect = new Rect((a.x + b.x) * 0.5f - length * 0.5f, (a.y + b.y) * 0.5f - 34f, length, 68f);
            Image image = TerrainImage(layer, name, piece, rect, false);
            if (image != null) image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }

        private void BuildTerrainKitProps(Transform layer)
        {
            if (_baseGrid == null) return;
            var blocked = new List<Rect>();
            foreach (var kv in _baseAnchors) blocked.Add(Expand(_baseGrid.ScenePx(_baseGrid.Footprint(kv.Key, kv.Value)), kv.Key == "Castle" ? 70f : 30f));
            Vector2[] positions = { new Vector2(110f, 180f), new Vector2(280f, 120f), new Vector2(470f, 120f), new Vector2(730f, 130f), new Vector2(1080f, 120f), new Vector2(1410f, 120f), new Vector2(1780f, 190f), new Vector2(160f, 470f), new Vector2(1780f, 500f), new Vector2(250f, 760f), new Vector2(520f, 900f), new Vector2(900f, 930f), new Vector2(1320f, 920f), new Vector2(1680f, 820f) };
            string[] edge = { "ET_Prop_Tree_1", "ET_Prop_Tree_2", "ET_Prop_Tree_3", "ET_Prop_Tree_4" };
            string[] middle = { "ET_Prop_Boulder_1", "ET_Prop_Boulder_2", "ET_Prop_Rocks", "ET_Prop_Bush_1" };
            string[] nearPath = { "ET_Prop_Tuft_1", "ET_Prop_Tuft_2", "ET_Prop_Tuft_3", "ET_Prop_Flower_1", "ET_Prop_Flower_2", "ET_Prop_Pebbles" };
            for (int i = 0; i < positions.Length; i++)
            {
                Rect r = new Rect(positions[i].x - 44f, positions[i].y - 44f, 88f, 88f); bool hit = false;
                foreach (Rect b in blocked) if (b.Overlaps(r)) { hit = true; break; }
                if (hit) continue;
                string[] tier = i < 8 ? edge : i < 11 ? middle : nearPath;
                TerrainImage(layer, "Prop_" + i, tier[i % tier.Length], r);
            }
        }

        private static Rect Expand(Rect r, float amount)
        {
            return new Rect(r.xMin - amount, r.yMin - amount, r.width + amount * 2f, r.height + amount * 2f);
        }

        private static int BuildingLevelOf(string kind)
        {
            if (!System.Enum.TryParse(kind, out MyriadOfDragons.Empire.EmpireBuildingKind k)) return 10;
            int l = MyriadOfDragons.Empire.EmpireBuildingLevels.LevelOf(SaveManager.SaveData, k); return l > 0 ? l : 1;
        }

        /// <summary>CR-315: re-picks each building's tier art from its level; a changed tier cross-fades over 0.25 s (instant under Reduced Motion). Same rect, so nothing shifts.</summary>
        public void RefreshBuildingTiers()
        {
            foreach (var kv in _baseSprites)
            {
                Image im = kv.Value; if (im == null) continue;
                Sprite s = EmpireSpriteLoader.Load(_baseMap.SpriteResFor(kv.Key, BuildingLevelOf(kv.Key)));
                if (s == null || im.sprite == s) continue;
                if (Application.isPlaying && !MotionPolicy.ReduceMotion)
                {
                    var old = new GameObject("TierFade", typeof(RectTransform), typeof(Image)); old.transform.SetParent(im.transform.parent, false);
                    var r = (RectTransform)old.transform; var src = im.rectTransform; r.anchorMin = src.anchorMin; r.anchorMax = src.anchorMax; r.pivot = src.pivot; r.sizeDelta = src.sizeDelta; r.anchoredPosition = src.anchoredPosition; r.SetSiblingIndex(im.transform.GetSiblingIndex() + 1);
                    Image oi = old.GetComponent<Image>(); oi.sprite = im.sprite; oi.raycastTarget = false; oi.preserveAspect = false; old.AddComponent<TierCrossFade>();
                }
                im.sprite = s;
                MotionKitScene.AttachBuilding(im, kv.Key, BuildingLevelOf(kv.Key));      // CR-357: the new tier's anchors
            }
        }

        private float BaseDepth(string kind) => _baseMap.BaseCentre(_baseGrid, kind, _baseAnchors[kind]).y;

        private readonly List<KeyValuePair<float, Transform>> _depth = new List<KeyValuePair<float, Transform>>();

        /// <summary>Y-sort of everything in the walker layer: buildings by the y of their base centre, walkers and stations by their feet. A walker above a building's base draws behind it.</summary>
        private void SortDepth()
        {
            _depth.Clear();
            foreach (var kv in _baseSprites) if (kv.Value != null && _baseAnchors.ContainsKey(kv.Key)) _depth.Add(new KeyValuePair<float, Transform>(BaseDepth(kv.Key), kv.Value.transform));
            if (Sim != null) for (int i = 0; i < Sim.Walkers.Length && i < _walkerImgs.Length; i++) if (_walkerImgs[i] != null) _depth.Add(new KeyValuePair<float, Transform>(Sim.Walkers[i].Pos.y, _walkerImgs[i].transform));
            foreach (StationVisual sv in _stations) if (sv.Img != null) _depth.Add(new KeyValuePair<float, Transform>(sv.Pos.y, sv.Img.transform));
            foreach (var kv in _buildFx) if (kv.Value != null && _baseAnchors.ContainsKey(kv.Key)) _depth.Add(new KeyValuePair<float, Transform>(BaseDepth(kv.Key) - 0.5f, kv.Value));
            foreach (var pr in _cityProps) if (pr.Value != null) _depth.Add(pr);      // CR-377: the props sort with everything else by their feet      // CR-154: the construction effects sit just BEHIND their building
            _depth.Sort((a, b) => a.Key.CompareTo(b.Key));
            for (int i = 0; i < _depth.Count; i++) if (_depth[i].Value.GetSiblingIndex() != i) _depth[i].Value.SetSiblingIndex(i);
        }

        /// <summary>A confirmed move in the bare-land scene: the sprite, tap polygon, plate anchor and walker anchors follow the new cell; the walker road graph is rebuilt between the approach points.</summary>
        private void ApplyBaseMove(string kind, Vector2Int anchor)
        {
            bool added = !_baseSprites.ContainsKey(kind);      // CR-370: a first placement (from a plot marker) creates the building; a move only repositions it
            _baseAnchors[kind] = anchor;
            LivingPaths np = EmpireBaseLayout.BuildPaths(_baseMap, _baseGrid, _baseAnchors);
            foreach (var kv in np.Buildings) Paths.Buildings[kv.Key] = kv.Value;
            Paths.Roads.Clear(); Paths.Roads.AddRange(np.Roads);
            if (added) AddBaseBuilding(kind, anchor);
            if (_plots.TryGetValue(kind, out EmpirePlotGraphic movedPlot)) PlacePlot(movedPlot.rectTransform, kind, anchor);
            _plateDirty = true;
            if (_baseSprites.TryGetValue(kind, out Image im) && im != null) { Rect r = _baseMap.SpriteRect(_baseGrid, kind, anchor); im.rectTransform.sizeDelta = r.size; im.rectTransform.anchoredPosition = ToLocal(r.center); }
            if (_buildFx.ContainsKey(kind)) { ApplyConstructionFx(kind, An12Effects.Change.StopConstruction); ApplyConstructionFx(kind, An12Effects.Change.StartConstruction); }      // CR-154: follows the move
            RebuildWalkers();
            if (Paths.Buildings.TryGetValue(kind, out LivingBuilding moved) && moved.TapPolygon.Length > 0) PlayTapFx(moved, PolygonBounds(moved.TapPolygon).center);
        }

        /// <summary>CR-112: one pass of the plate overlap resolver at the current zoom: shifts later plates up in 12 px steps, falls back to the medallion alone.</summary>
        /// <summary>CR-374: where a building's floating tag hangs (scene px). In the bare-land Home it is the foot of the building's own sprite at its placed cell, so the tag always reads as that building's; otherwise the authored badge point.</summary>
        private Vector2 TagScene(string key)
        {
            if (_baseMode && _baseGrid != null && _baseMap != null && _baseAnchors.TryGetValue(key, out Vector2Int a))
            {
                Rect r = _baseMap.SpriteRect(_baseGrid, key, a);
                return new Vector2(r.center.x, r.yMax + 4f);
            }
            return Paths.Buildings.TryGetValue(key, out LivingBuilding b) ? b.Badge : Vector2.zero;
        }

        private void UpdatePlateLayout()
        {
            var keys = new List<string>(_plateUis.Keys);
            if (_baseMode)      // CR-371: a plot that is still empty shows no floating tag (its "+" marker carries the locked hint when tapped)
            {
                for (int i = keys.Count - 1; i >= 0; i--)
                {
                    bool built = _baseAnchors.ContainsKey(keys[i]);
                    if (_plateUis[keys[i]].Root != null) _plateUis[keys[i]].Root.gameObject.SetActive(built);
                    if (!built) keys.RemoveAt(i);
                }
            }
            var boxes = new List<EmpirePlateBox>(keys.Count);
            foreach (string k in keys) boxes.Add(new EmpirePlateBox { Anchor = TagScene(k), Building = _plateUis[k].Building });
            var off = new float[keys.Count]; var showName = new bool[keys.Count];
            EmpirePlateLayout.Resolve(boxes, _scale, off, showName);
            for (int i = 0; i < keys.Count; i++)
            {
                if (_badges.TryGetValue(keys[i], out Badge bd)) bd.Offset = new Vector2(0f, -off[i]);        // scene y is down, content-local y is up
                _plateUis[keys[i]].SetShowName(showName[i]);
            }
            ClampBadges();
            // CR-361: the tags are small floating labels now; a tag that still overlaps a higher-priority one (Castle first) is dropped, so two labels never print over each other
            var kept = new List<Rect>();
            keys.Sort((a, b) => a == "Castle" ? -1 : b == "Castle" ? 1 : string.CompareOrdinal(a, b));
            foreach (string k in keys)
            {
                EmpirePlateUi ui = _plateUis[k];
                if (!ui.TryTagWorldRect(out Rect tr)) continue;
                bool hit = false; foreach (Rect o in kept) if (tr.Overlaps(o)) { hit = true; break; }
                if (hit) ui.SetShowName(false); else kept.Add(tr);
            }
        }

        /// <summary>CR-112 (D358): the diamond PLOT under every building, in its own layer below the sprites; it follows a moved building.</summary>
        private void BuildPlots()
        {
            if (!EmpireHomeStyle.LayeredPieces) return;      // CR-383: no dark plot diamonds under the buildings
            RectTransform layer = NewLayer("Plots");
            foreach (var kv in _baseAnchors)
            {
                var go = new GameObject("Plot_" + kv.Key, typeof(RectTransform), typeof(CanvasRenderer), typeof(EmpirePlotGraphic));     // CR-130: explicit CanvasRenderer (a custom Graphic does not require it)
                go.transform.SetParent(layer, false);
                EmpirePlotGraphic pg = go.GetComponent<EmpirePlotGraphic>(); pg.raycastTarget = false;
                _plots[kv.Key] = pg;
                PlacePlot(pg.rectTransform, kv.Key, kv.Value);
            }
        }

        private void PlacePlot(RectTransform r, string kind, Vector2Int anchor)
        {
            Rect fp = _baseGrid.ScenePx(_baseGrid.Footprint(kind, anchor));
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(fp.width * 1.12f, fp.height * 1.12f); r.anchoredPosition = ToLocal(fp.center);
        }

        private void BuildPlates(Font font)
        {
            foreach (var kv in Paths.Buildings)
            {
                EmpirePlateUi ui = EmpirePlateUi.Create(_badgeLayer, kv.Key, font);
                ui.Root.anchoredPosition = ToLocal(kv.Value.Badge);
                _plateUis[kv.Key] = ui;
                _badges[kv.Key] = new Badge { Root = ui.Root };           // reuses the badge machinery: counter-scaled with the zoom, clamped inside the safe area
            }
        }

        /// <summary>The state plate of one building (from the profile), updated by the presenter every second.</summary>
        public void SetPlate(string buildingKey, EmpirePlateData data)
        {
            if (_plateUis.TryGetValue(buildingKey, out EmpirePlateUi ui))
            {
                _lockedKinds[buildingKey] = data.Locked;      // CR-371: the "+" of a locked kind shows the hint instead of starting a placement
                if (_baseMode) ApplyBubble(buildingKey, data);      // CR-377: ready bubble / construction timer over the building
                bool was = ui.Building; ui.Apply(data);
                if (was != ui.Building) _plateDirty = true;
                if (_baseMode) ApplyConstructionFx(buildingKey, An12Effects.Decide(was, ui.Building));      // CR-154
            }
        }

        // ---------------------------------------------------------------- CR-154: AN-12 build effects on the footprint
        private readonly Dictionary<string, RectTransform> _buildFx = new Dictionary<string, RectTransform>();
        public bool HasConstructionFx(string key) => _buildFx.ContainsKey(key);

        private Rect FootprintScene(string key) => _baseGrid.ScenePx(_baseGrid.Footprint(key, _baseAnchors[key]));

        private void ApplyConstructionFx(string key, An12Effects.Change change)
        {
            if (change == An12Effects.Change.None || _walkerLayer == null || _baseGrid == null || !_baseAnchors.ContainsKey(key)) return;
            if (_buildFx.TryGetValue(key, out RectTransform old)) { if (old != null) Destroy(old.gameObject); _buildFx.Remove(key); }
            if (change != An12Effects.Change.StartConstruction) return;
            var holder = new GameObject("BuildFx_" + key, typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(_walkerLayer, false);
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(0.5f, 0.5f); holder.sizeDelta = Vector2.zero;
            Rect fp = FootprintScene(key);
            foreach (An12Effects.Layer l in An12Effects.ConstructionLayers())
            {
                Rect r = An12Effects.ScaledRect(fp, l.Scale);
                An7bPlayer.PlayOnce(holder, ToLocal(r.center), r.size, l.Clip, l.Alpha);
            }
            _buildFx[key] = holder;
        }

        /// <summary>The build or upgrade completed: the flash plays once on the footprint at 1.6x (it bleeds past the frame), additive, then removes itself. Reduced Motion: one still frame, held briefly.</summary>
        public void PlayBuildCompleteFlash(string key)
        {
            if (_fxLayer == null || _baseGrid == null || !_baseAnchors.ContainsKey(key)) return;
            Rect r = An12Effects.ScaledRect(FootprintScene(key), An12Effects.FlashScale);
            An7bPlayer.PlayOnce(_fxLayer, ToLocal(r.center), r.size, An12Effects.CompletionFlash, An12Effects.FlashAlpha);
            // CR-245 (CR-241 item 7): the coin burst at the building with the flash (scene px, top-left anchored layer); Reduced Motion shows one still
            RewardFxPlayer.Play(_fxLayer, r.center, new[] { new RewardFxLayer(RewardFxPlan.BurstCoin, new Vector2(200f, 200f), Vector2.zero, 0.1f) });
        }

        public void BuildHud(Font font, System.Action onQuarry) { if (_hud == null) _hud = EmpireResourceHud.Create(_viewport, font, onQuarry); }
        public void RefreshHud(PlayerProfile profile) { if (_hud != null) _hud.Refresh(profile); RefreshBuildingTiers(); }

        // ================================================================= CR-101 build / move mode
        private void InitBuildMode()
        {
            if (_baseMode)
            {
                var store = new EmpireBasePlacementStore();
                foreach (var kv in _baseAnchors) store.Seed(kv.Key, kv.Value);
                _baseStore = store;
                _build = new EmpireBuildMode(_baseGrid, store) { Buildable = fp => _baseMap.Buildable(_baseGrid, fp) };
                _build.Confirmed = OnBuildConfirmed;
                return;
            }
            TextAsset gj = Resources.Load<TextAsset>("Config/empire_grid");
            EmpireGrid grid = EmpireGrid.Parse(gj != null ? gj.text : null);
            _placements = new InMemoryEmpirePlacementStore();
            foreach (var kv in Paths.Buildings)
            {
                if (kv.Value.TapPolygon == null || kv.Value.TapPolygon.Length == 0) continue;
                _paintedBuildings[kv.Key] = EmpireLayoutMath.Offset(kv.Value, Vector2.zero);       // a private copy of the painted layout
                Vector2Int anchor = grid.AnchorUnder(kv.Key, PolygonBounds(kv.Value.TapPolygon).center);
                _paintedAnchors[kv.Key] = anchor; _placements.Seed(kv.Key, anchor);
            }
            _build = new EmpireBuildMode(grid, _placements);
            _build.Confirmed = OnBuildConfirmed;
        }

        /// <summary>CR-167: the Home chrome owns the one BUILD / DONE button (bottom hub); this scene's own toggle is hidden so there are not two.</summary>
        public void HideBuildToggleButton() { if (_btnBuild != null) _btnBuild.SetActive(false); }

        public void SetBuildMode(bool on)
        {
            if (_build == null) return;
            _build.SetEnabled(on); _buildCandidate = _ghostDrag = false;
            if (_btnBuildLabel != null) _btnBuildLabel.text = on ? "DONE" : "BUILD";
        }

        public bool ConfirmBuild() => _build != null && _build.Confirm();
        public void CancelBuild() { if (_build != null) _build.Cancel(); _ghostDrag = false; }

        /// <summary>A confirmed move: the building's tap polygon, badge, name plate and work spots follow its new cell (the painting does not move yet), then the walker graph is rebuilt from the new approach anchors.</summary>
        private void OnBuildConfirmed(string kind, Vector2Int anchor)
        {
            if (_baseMode) { ApplyBaseMove(kind, anchor); return; }
            if (!_paintedBuildings.TryGetValue(kind, out LivingBuilding baseline)) return;
            Paths.Buildings[kind] = EmpireLayoutMath.Offset(baseline, EmpireLayoutMath.Delta(_build.Grid, _paintedAnchors[kind], anchor));
            RebuildWalkers();
            if (Paths.Buildings.TryGetValue(kind, out LivingBuilding moved) && moved.TapPolygon.Length > 0) PlayTapFx(moved, PolygonBounds(moved.TapPolygon).center);   // reads Reduced Motion itself
        }

        /// <summary>Rebuilds the walker road graph (spur nodes at the buildings' work spots) and the fixed stations from the current building anchors; the existing EmpireWalkerSim is reused as is.</summary>
        private void RebuildWalkers()
        {
            if (_walkerLayer == null) return;
            for (int i = _walkerLayer.childCount - 1; i >= 0; i--) if (_walkerLayer.GetChild(i).name.StartsWith("Walker_")) DestroyImmediate(_walkerLayer.GetChild(i).gameObject);     // CR-109: the layer also holds building sprites and stations
            BuildWalkers(_seed);
            Sim.Occluders = Occluders;
            for (int i = _stations.Count - 1; i >= 0; i--) if (_stations[i].Img != null) DestroyImmediate(_stations[i].Img.gameObject);
            _stations.Clear(); BuildStations();
#if MOD_DEMO_DATA
            if (_debug != null) _debug.GetComponent<EmpireLivingDebugGraphic>().Set(Paths, Sim, Occluders);
#endif
        }

        private bool BuildInput()
        {
            if (_build == null || !_build.Enabled) return false;
            if (Input.GetKeyDown(KeyCode.Escape)) { if (_build.State != BuildModeState.Idle) CancelBuild(); else SetBuildMode(false); }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) ConfirmBuild();
            Vector2 mouse = Input.mousePosition;
            if (Input.GetMouseButtonDown(0) && !OverUi())
            {
                if (_build.State != BuildModeState.Idle) { _ghostDrag = true; _dragOffset = _build.Ghost - _build.Grid.AnchorUnder(_build.Kind, ScreenToScene(mouse)); DragGhost(mouse); _pressed = false; return true; }
                LivingBuilding hit = HitBuilding(mouse);
                _buildCandidate = hit != null && !EmpireGrid.IsFixed(hit.Key); _candKind = hit != null ? hit.Key : null; _candStart = Time.unscaledTime; _candScreen = mouse;
                return false;
            }
            if (_ghostDrag)
            {
                if (Input.GetMouseButton(0)) DragGhost(mouse); else _ghostDrag = false;
                _pressed = false; return true;
            }
            if (!_buildCandidate) return false;
            if (!Input.GetMouseButton(0)) { _buildCandidate = false; return false; }
            float moved = (mouse - _candScreen).magnitude;
            if (moved > TapMoveLimit && Input.touchCount > 0) { _buildCandidate = false; return false; }              // a touch drag pans the camera
            bool mouseDrag = Input.touchCount == 0 && moved > TapMoveLimit;                                           // PC: click-drag picks the building up
            bool longPress = moved <= TapMoveLimit && Time.unscaledTime - _candStart >= LongPressSeconds;            // touch: long-press picks it up
            if (!mouseDrag && !longPress) return false;
            _buildCandidate = false;
            if (!_build.BeginMoving(_candKind)) return false;
            _ghostDrag = true; _dragOffset = _build.Ghost - _build.Grid.AnchorUnder(_build.Kind, ScreenToScene(mouse));   // keep the grab point: the ghost does not jump to the pointer
            _pressed = false; _moved = true; return true;
        }

        private void DragGhost(Vector2 mouse) => _build.SetGhostAnchor(_build.Grid.AnchorUnder(_build.Kind, ScreenToScene(mouse)) + _dragOffset);

        private void TickBuildMode(bool reduced, float t)
        {
            if (_build == null) return;
            if (_buildLayer != null) _buildLayer.Tick(reduced, t, k => (_baseMode ? (IEmpirePlacementStore)_baseStore : _placements).TryGet(k, out Vector2Int a) ? (true, a) : (false, new Vector2Int()));
            bool picked = _build.Enabled && _build.State != BuildModeState.Idle;
            if (_btnConfirm != null) { if (_btnConfirm.activeSelf != picked) _btnConfirm.SetActive(picked); if (picked) { Button cb = _btnConfirm.GetComponent<Button>(); bool can = _build.CanConfirm; if (cb.interactable != can) { cb.interactable = can; _btnConfirm.GetComponent<Image>().color = can ? new Color(0.1f, 0.35f, 0.18f, 0.95f) : new Color(0.12f, 0.12f, 0.14f, 0.8f); } } }
            if (_btnCancel != null && _btnCancel.activeSelf != picked) _btnCancel.SetActive(picked);
        }

        private GameObject HudButton(string name, string label, Font font, Vector2 anchor, Vector2 pivot, Vector2 size, Vector2 pos, Color plate, UnityEngine.Events.UnityAction onClick, out Text text)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(_viewport, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.sizeDelta = size; r.anchoredPosition = pos;
            go.GetComponent<Image>().color = plate;
            var ol = go.AddComponent<Outline>(); ol.effectColor = new Color(0.95f, 0.8f, 0.4f, 1f); ol.effectDistance = new Vector2(2f, -2f);
            go.GetComponent<Button>().onClick.AddListener(onClick);
            text = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(go.transform, false); StretchFull(text.rectTransform);
            text.font = font; text.fontSize = 24; text.fontStyle = FontStyle.Bold; text.alignment = TextAnchor.MiddleCenter; text.color = new Color(1f, 0.95f, 0.78f); text.text = label; text.raycastTarget = false;
            return go;
        }

        private void BuildBuildModeHud(Font font)
        {
            _btnBuild = HudButton("Btn_BuildMode", "BUILD", font, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(150f, 64f), new Vector2(-136f, 56f), new Color(0.05f, 0.07f, 0.12f, 0.9f), () => SetBuildMode(!_build.Enabled), out _btnBuildLabel);
            _btnConfirm = HudButton("Btn_BuildConfirm", "CONFIRM", font, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(210f, 64f), new Vector2(120f, 56f), new Color(0.1f, 0.35f, 0.18f, 0.95f), () => ConfirmBuild(), out _);
            _btnCancel = HudButton("Btn_BuildCancel", "CANCEL", font, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(210f, 64f), new Vector2(-120f, 56f), new Color(0.3f, 0.1f, 0.1f, 0.95f), () => CancelBuild(), out _);
            var rg = new GameObject("BuildReason", typeof(RectTransform), typeof(Text));
            rg.transform.SetParent(_viewport, false);
            var rr = (RectTransform)rg.transform; rr.anchorMin = rr.anchorMax = new Vector2(0.5f, 0f); rr.pivot = new Vector2(0.5f, 0f); rr.sizeDelta = new Vector2(760f, 40f); rr.anchoredPosition = new Vector2(0f, 130f);
            Text reason = rg.GetComponent<Text>(); reason.font = font; reason.fontSize = 26; reason.fontStyle = FontStyle.Bold; reason.alignment = TextAnchor.MiddleCenter; reason.color = new Color(1f, 0.6f, 0.55f); reason.raycastTarget = false;
            var rol = rg.AddComponent<Outline>(); rol.effectColor = new Color(0f, 0f, 0f, 0.95f); rol.effectDistance = new Vector2(2f, -2f);
            if (_buildLayer != null) _buildLayer.Reason = reason;
            _btnConfirm.SetActive(false); _btnCancel.SetActive(false);
        }

        // ================================================================= CR-100 micro-motion
        private static Rect PolygonBounds(Vector2[] poly)
        {
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (Vector2 p in poly) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private FxItem AddFx(int kind, Sprite sprite, Vector2 scenePos, Vector2 size, Color color, float life, bool instant = false)
        {
            Image im = NewImage(_fxLayer, "Fx" + kind, sprite, new Rect(scenePos - size * 0.5f, size));
            im.color = color;
            var it = new FxItem { Img = im, Kind = kind, Life = life, Pos = scenePos, BaseSize = size, Instant = instant };
            _fx.Add(it); return it;
        }

        /// <summary>Building tap: a warm glow over the polygon (0.25 s up, 0.35 s down) and a small ripple at the touch point. Reduced Motion: the glow is an instant highlight (fixed alpha, no ramp), no ripple.</summary>
        public void PlayTapFx(LivingBuilding b, Vector2 touchScene)
        {
            if (_fxLayer == null || b == null || b.TapPolygon == null || b.TapPolygon.Length == 0) return;
            Rect r = PolygonBounds(b.TapPolygon);
            bool reduced = MotionPolicy.ReduceMotion;
            AddFx(FxGlow, CombatFx.Glow(), r.center, new Vector2(r.width * 1.25f, r.height * 1.25f), new Color(1f, 0.86f, 0.52f, 0f), EmpirePulse.GlowSeconds, reduced);
            bool an7bRipple = An7bPlayer.PlayOnce(_fxLayer, ToLocal(touchScene), new Vector2(240f, 135f), An7bEffects.TapRipple, 0.9f) != null;      // CR-152: the AN-7B tap ripple at the touch point (a still frame under Reduced Motion); the old ring stays only as the fallback
            if (!reduced && !an7bRipple) AddFx(FxRipple, CombatFx.Ring(), touchScene, new Vector2(110f, 110f), new Color(1f, 0.95f, 0.8f, 0f), EmpirePulse.RippleSeconds);
        }

        /// <summary>Upgrade complete on a building: a RewardFx burst strip on the building plus a floating text that rises 40 px and fades in 0.7 s. Off under Reduced Motion.</summary>
        public void PlayUpgradeComplete(string buildingKey, string floatText)
        {
            PlayBuildCompleteFlash(buildingKey);      // CR-154: AN-12 completion flash (a still frame under Reduced Motion)
            if (_fxLayer == null || MotionPolicy.ReduceMotion || !Paths.Buildings.TryGetValue(buildingKey, out LivingBuilding b) || b.TapPolygon == null || b.TapPolygon.Length == 0) return;
            Rect r = PolygonBounds(b.TapPolygon);
            // CR-147: rune ring + shaft + burst from the existing RewardFx sheets, anchored on the building's base (the plan is RewardFxPlan.For(BuildComplete))
            Vector2 anchor = new Vector2(r.center.x, r.yMax - r.height * 0.15f);
            An7bPlayer.PlayOnce(_fxLayer, ToLocal(anchor) + new Vector2(0f, 60f), new Vector2(480f, 270f), An7bEffects.UpgradeDust, An7bEffects.UpgradeDustAlpha);      // CR-152: upgrade dust at 60 percent
            foreach (RewardFxLayer layer in RewardFxPlan.For(RewardFxMoment.BuildComplete))
            {
                Sprite[] frames = SpriteStrip.Load(layer.Sheet);
                if (frames == null || frames.Length == 0) continue;
                FxItem it = AddFx(FxBurst, frames[0], anchor + layer.Offset, layer.Size, Color.white, SpriteStrip.Duration(frames.Length, DeviceTiers.FxFpsNow(EmpirePulse.BurstFps)));
                it.Frames = frames;
            }
            if (string.IsNullOrEmpty(floatText) || _plateText == null) return;
            var go = new GameObject("FxFloat", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(_fxLayer, false);
            var tr = (RectTransform)go.transform; tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0.5f, 0.5f); tr.sizeDelta = new Vector2(220f, 40f);
            Text tx = go.GetComponent<Text>(); tx.font = _plateText.font; tx.fontSize = 28; tx.fontStyle = FontStyle.Bold; tx.alignment = TextAnchor.MiddleCenter; tx.raycastTarget = false; tx.text = floatText;
            tx.color = new Color(1f, 0.95f, 0.6f, 1f); tx.horizontalOverflow = HorizontalWrapMode.Overflow; tx.verticalOverflow = VerticalWrapMode.Overflow;
            var ol = go.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.95f); ol.effectDistance = new Vector2(2f, -2f);
            _fx.Add(new FxItem { Txt = tx, Kind = FxFloat, Life = EmpirePulse.FloatSeconds, Pos = new Vector2(r.center.x, r.yMin) });
        }

        private void TickMicroMotion(bool reduced, float t)
        {
            if (_weather != null) _weather.Tick(Time.unscaledDeltaTime, reduced, _window);
            foreach (Badge bd in _badges.Values)                                      // timer bubbles breathe while counting
                if (bd.Counting) { float s = reduced ? 1f : EmpirePulse.TimerScale(t); if (bd.Root.localScale.x != s) bd.Root.localScale = new Vector3(s, s, 1f); }
            for (int i = _fx.Count - 1; i >= 0; i--)
            {
                FxItem f = _fx[i]; f.Age += Time.unscaledDeltaTime;
                if (f.Age >= f.Life) { Destroy(f.Img != null ? f.Img.gameObject : f.Txt.gameObject); _fx.RemoveAt(i); continue; }
                switch (f.Kind)
                {
                    case FxGlow: { float a = f.Instant ? EmpirePulse.InstantHighlight : 0.55f * EmpirePulse.Glow(f.Age); f.Img.color = new Color(1f, 0.86f, 0.52f, a); break; }
                    case FxRipple: { float s = EmpirePulse.RippleScale(f.Age); f.Img.rectTransform.sizeDelta = f.BaseSize * s; f.Img.color = new Color(1f, 0.95f, 0.8f, EmpirePulse.RippleAlpha(f.Age)); break; }
                    case FxBurst: f.Img.sprite = f.Frames[SpriteStrip.FrameIndex(f.Age, DeviceTiers.FxFpsNow(EmpirePulse.BurstFps), f.Frames.Length)]; break;
                    default:
                        f.Txt.rectTransform.anchoredPosition = ToLocal(f.Pos) + new Vector2(0f, EmpirePulse.FloatRise(f.Age));
                        f.Txt.color = new Color(1f, 0.95f, 0.6f, EmpirePulse.FloatAlpha(f.Age)); break;
                }
            }
        }

        /// <summary>EMP-7: one fixed worker / guard / driller per configured station, looping its work sheet beside the road walkers (positions = a building's work spot + offset, from the ambient JSON).</summary>
        private void BuildStations()
        {
            for (int i = 0; i < _ambient.Stations.Count; i++)
            {
                AmbientStation st = _ambient.Stations[i];
                if (st.Building == null || !Paths.Buildings.TryGetValue(st.Building, out LivingBuilding b) || b.WorkSpots == null || b.WorkSpots.Length == 0) continue;
                string sheet = WorkSheetName(st.Anim);
                if (Sheet(sheet) == null) continue;
                SheetInfo info = InfoFor(sheet);
                Vector2 pos = b.WorkSpots[Mathf.Clamp(st.Spot, 0, b.WorkSpots.Length - 1)] + st.Offset;
                var go = new GameObject("Station_" + st.Building + "_" + i, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_baseMode ? _walkerLayer : _stationLayer, false);
                var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.pivot = new Vector2(0.5f, info.Feet);
                r.sizeDelta = new Vector2(info.Cell.x, info.Cell.y) * (info.Scale * _walkerScale); r.anchoredPosition = ToLocal(pos);
                Image im = go.GetComponent<Image>(); im.raycastTarget = false; im.enabled = false;
                _stations.Add(new StationVisual { Img = im, Sheet = sheet, Pos = pos, Phase = i * 0.37f });
            }
        }

        private void TickStations(bool reduced, Rect win)
        {
            if (_stationLayer != null && _stationLayer.gameObject.activeSelf == reduced) _stationLayer.gameObject.SetActive(!reduced);
            if (reduced) { if (_baseMode) foreach (StationVisual sv in _stations) if (sv.Img != null && sv.Img.enabled) sv.Img.enabled = false; return; }
            float t = Time.unscaledTime;
            for (int i = 0; i < _stations.Count; i++)
            {
                StationVisual s = _stations[i];
                bool vis = win.Contains(s.Pos);
                if (s.Img.enabled != vis) s.Img.enabled = vis;
                if (!vis) continue;
                Sprite[] frames = Sheet(s.Sheet)[0];
                s.Img.sprite = frames[((int)((t + s.Phase) * InfoFor(s.Sheet).Fps)) % frames.Length];
            }
        }

        private Sprite[][] Sheet(string name)
        {
            if (_sheets.TryGetValue(name, out Sprite[][] s)) return s;
            Texture2D tex = Resources.Load<Texture2D>("UI/Empire/Living/" + name);
            if (tex == null) { _sheets[name] = null; return null; }
            SheetInfo info = InfoFor(name); Vector2Int cell = info.Cell;
            int rows = Mathf.Max(1, tex.height / cell.y), cols = Mathf.Max(1, tex.width / cell.x);   // any number of frames per row (8, 16, 24 ...) and rows (one per heading)
            s = new Sprite[rows][];
            for (int r = 0; r < rows; r++)
            {
                s[r] = new Sprite[cols];
                for (int c = 0; c < cols; c++)
                {
                    s[r][c] = Sprite.Create(tex, new Rect(c * cell.x, tex.height - (r + 1) * cell.y, cell.x, cell.y), new Vector2(0.5f, info.Feet), 100f, 0u, SpriteMeshType.FullRect);
                    s[r][c].name = name + "_" + r + "_" + c;
                }
            }
            _sheets[name] = s; return s;
        }

        private void BuildWalkers(int seed)
        {
            Sim = new EmpireWalkerSim(Paths, seed);
            Sim.Spawn(WalkerPoolNow, Paths);      // CR-379: fewer walkers on Mid and Low devices
            int n = Sim.Walkers.Length;
            _walkerImgs = new Image[n]; _order = new int[n]; _rank = new int[n];
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject("Walker_" + i, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_walkerLayer, false);
                var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.pivot = new Vector2(0.5f, 8f / 96f);
                r.sizeDelta = new Vector2(96f, 96f) * _walkerScale;
                Image im = go.GetComponent<Image>(); im.raycastTarget = false; im.preserveAspect = false; im.enabled = false;
                var shadow = new GameObject("ContactShadow", typeof(RectTransform), typeof(Image)); shadow.transform.SetParent(go.transform, false); shadow.transform.SetAsFirstSibling(); shadow.SetActive(false);      // CR-361: a soft contact shadow under the feet
                var sr = (RectTransform)shadow.transform; sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 8f / 96f); sr.pivot = new Vector2(0.5f, 0.5f); sr.sizeDelta = new Vector2(56f, 14f) * _walkerScale; sr.anchoredPosition = Vector2.zero;
                Image shi = shadow.GetComponent<Image>(); shi.sprite = ArcaneUiSprites.Disc(); shi.color = new Color(0f, 0f, 0f, 0.35f); shi.raycastTarget = false;
                _walkerImgs[i] = im; _order[i] = i; _rank[i] = i;
            }
        }

        private static readonly string[] OccluderNames = { "occ_gate_bridges", "occ_walls_stairs", "occ_canopies", "occ_building_fronts" };

        /// <summary>The four full-scene occluder images (same rect as the scene, no taps, pan and zoom with it) and the under-ranges that fade walkers behind them.</summary>
        private void BuildOccluders()
        {
            foreach (string n in OccluderNames)
            {
                Sprite s = Resources.Load<Sprite>("UI/Empire/Living/Occluders/" + n);
                if (s == null) continue;
                Image im = NewImage(_content, "Occluder_" + n, s, new Rect(0f, 0f, LivingPaths.SceneW, LivingPaths.SceneH));
                im.raycastTarget = false;
            }
            TextAsset ta = Resources.Load<TextAsset>("Config/empire_occluders");
            if (ta == null || Sim == null) return;
            var names = new List<string>();
            foreach (LivingRoad r in Paths.Roads) names.Add(r.Name);
            Occluders = EmpireOccluderMap.Parse(ta.text, names);
            Sim.Occluders = Occluders;
        }

        public EmpireOccluderMap Occluders { get; private set; }

        private void BuildBadges(Font font, Font display)
        {
            foreach (LivingBuilding b in Paths.Buildings.Values)
            {
                var go = new GameObject("Badge_" + b.Key, typeof(RectTransform));
                go.transform.SetParent(_badgeLayer, false);
                var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(52f, 52f); r.anchoredPosition = ToLocal(b.Badge);
                Image icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                icon.transform.SetParent(go.transform, false); StretchFull(icon.rectTransform); icon.preserveAspect = true; icon.raycastTarget = false;
                Text label = new GameObject("Time", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                label.transform.SetParent(go.transform, false);
                var lr = label.rectTransform; lr.anchorMin = new Vector2(0.5f, 0f); lr.anchorMax = new Vector2(0.5f, 0f); lr.pivot = new Vector2(0.5f, 1f); lr.sizeDelta = new Vector2(140f, 30f); lr.anchoredPosition = new Vector2(0f, -2f);
                label.font = display != null ? display : font; label.fontSize = 24; label.fontStyle = FontStyle.Bold; label.alignment = TextAnchor.UpperCenter; label.color = new Color(1f, 0.95f, 0.78f); label.raycastTarget = false;
                label.horizontalOverflow = HorizontalWrapMode.Overflow; label.verticalOverflow = VerticalWrapMode.Overflow;
                var ol = label.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.95f); ol.effectDistance = new Vector2(2f, -2f);
                go.SetActive(false);
                _badges[b.Key] = new Badge { Root = r, Icon = icon, Label = label };
            }
        }

        private void BuildPlate(Font font)
        {
            var go = new GameObject("NamePlate", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_content, false);
            _plate = (RectTransform)go.transform; _plate.anchorMin = _plate.anchorMax = _plate.pivot = new Vector2(0.5f, 0.5f); _plate.sizeDelta = new Vector2(330f, 64f);
            Image img = go.GetComponent<Image>(); img.sprite = Resources.Load<Sprite>("UI/EmpireStatesKit/ES_TimerPlate_Empty"); img.preserveAspect = false; img.raycastTarget = false;
            if (img.sprite == null) img.enabled = false;
            _plateText = new GameObject("Name", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            _plateText.transform.SetParent(go.transform, false); StretchFull(_plateText.rectTransform);
            _plateText.font = font; _plateText.fontSize = 28; _plateText.fontStyle = FontStyle.Bold; _plateText.alignment = TextAnchor.MiddleCenter; _plateText.color = new Color(1f, 0.95f, 0.78f); _plateText.raycastTarget = false;
            _plateText.resizeTextForBestFit = true; _plateText.resizeTextMinSize = 22; _plateText.resizeTextMaxSize = 28;
            var ol = _plateText.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.95f); ol.effectDistance = new Vector2(2f, -2f);
            go.SetActive(false);
        }

        private static void StretchFull(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

        // ================================================================= data in
        /// <summary>Sets one building's badge: an icon (upgrade arrow, hammer, lock, collect box) and, while building, the remaining time; icon null = no badge.</summary>
        public void SetBadge(string buildingKey, Sprite icon, string timeText)
        {
            if (!_badges.TryGetValue(buildingKey, out Badge b) || b.Icon == null) return;
            b.Icon.sprite = icon; b.Icon.enabled = icon != null;
            b.Label.text = timeText ?? string.Empty;
            b.Counting = icon != null && !string.IsNullOrEmpty(timeText);
            if (!b.Counting) b.Root.localScale = Vector3.one;
            b.Root.gameObject.SetActive(icon != null);
        }

        public void ShowName(string buildingKey, string displayName)
        {
            if (_plate == null || !Paths.Buildings.TryGetValue(buildingKey, out LivingBuilding b)) return;
            _plateText.text = displayName.ToUpperInvariant();
            _plate.anchoredPosition = ToLocal(b.NamePlate);
            _plate.gameObject.SetActive(true); _plate.SetAsLastSibling();
            _plateUntil = Time.unscaledTime + 2.5f;
            _plate.localScale = Vector3.one / _scale;
        }

#if MOD_DEMO_DATA
        public bool DebugVisible => _debug != null && _debug.activeSelf;
        public void ToggleDebug() { if (_debug != null) _debug.SetActive(!_debug.activeSelf); }

        private void BuildDebug()
        {
            _debug = new GameObject("DebugOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(EmpireLivingDebugGraphic));
            _debug.transform.SetParent(_content, false);
            var r = (RectTransform)_debug.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(LivingPaths.SceneW, LivingPaths.SceneH);
            _debug.GetComponent<EmpireLivingDebugGraphic>().Set(Paths, Sim, Occluders);
            _debug.SetActive(false);
        }
#endif

        // ================================================================= per frame
        private float _visTimer, _popTimer;
        private Rect _window;

        /// <summary>Capture seam (CR-264): runs the building-effects layer twice so a still shows which Fx_* sheets draw.</summary>
        public int TickBuildingFxForTests()
        {
            if (_buildingFxLayer == null) return -1;
            _window = new Rect(0f, 0f, LivingPaths.SceneW, LivingPaths.SceneH);      // the whole scene: a capture has no real camera
            UnityEngine.Debug.Log("[EmpireFx] layers " + _buildingFxLayer.LayerCount + " bounds Castle " + BuildingBounds("Castle") + " Barracks " + BuildingBounds("Barracks"));
            _buildingFxLayer.Tick(0.3f, 1f, false, _window, BuildingBounds); _buildingFxLayer.Tick(0.3f, 1.3f, false, _window, BuildingBounds);
            return _buildingFxLayer.ActiveCount;
        }

        private void Update()
        {
            TickPlotMarkers(); TickHexActions(); TickBubbles();
            bool reduced = MotionPolicy.ReduceMotion;
            if (reduced != _lastReduced)
            {
                _lastReduced = reduced; if (_walkerLayer != null) _walkerLayer.gameObject.SetActive(!reduced);
                for (int i = 0; i < _strips.Count; i++) if (_strips[i].Img != null) _strips[i].Img.gameObject.SetActive(!reduced);     // EMP-7: Reduced Motion turns every ambient strip off
            }
            HandleInput();
            StepGlide();
            StepInertiaPan();
            if (_plate != null && _plate.gameObject.activeSelf && Time.unscaledTime > _plateUntil) _plate.gameObject.SetActive(false);

            _window = VisibleWindow(0f);
            _visTimer -= Time.unscaledDeltaTime;
            if (_visTimer <= 0f) { _visTimer = 0.25f; RefreshVisibility(); }

            float t = Time.unscaledTime;
            TickStations(reduced, _window);
            TickMicroMotion(reduced, t);
            if (_baseMode) { _plateTimer -= Time.unscaledDeltaTime; if (_plateDirty && _plateTimer <= 0f) { _plateTimer = 0.2f; _plateDirty = false; UpdatePlateLayout(); } }
            if (_buildingFxLayer != null) _buildingFxLayer.Tick(Time.unscaledDeltaTime, t, reduced, _window, BuildingBounds);
            TickBuildMode(reduced, t);
            if (_ambientLayer != null) _ambientLayer.Tick(Time.unscaledDeltaTime, reduced, t);
            for (int i = 0; i < _strips.Count; i++)
            {
                Strip s = _strips[i];
                if (!s.Active) continue;
                int f = reduced ? 0 : ((int)((t + s.Offset) * s.Fps)) % s.Frames.Length;
                if (s.Img.sprite != s.Frames[f]) s.Img.sprite = s.Frames[f];
            }
            if (reduced || Sim == null) return;
            Sim.Update(Time.unscaledDeltaTime);
            _popTimer -= Time.unscaledDeltaTime;
            if (_popTimer <= 0f) { _popTimer = 1f; Sim.EnsureVisible(VisibleWindow(0f), WalkersOnScreenMinNow, WalkersOnScreenMaxNow); }   // EMP-8: 25-30 walkers always on screen
            DrawWalkers();
        }

        /// <summary>The visible part of the scene in scene pixels (top-left origin), grown by <paramref name="margin"/>.</summary>
        public Rect VisibleWindow(float margin)
        {
            Vector2 vs = _viewport.rect.size; if (vs.x < 1f) vs = new Vector2(1920f, 1080f);
            Vector2 c = -_content.anchoredPosition / _scale;                       // content-local point at the viewport centre (y up)
            float hw = vs.x / (2f * _scale) + margin, hh = vs.y / (2f * _scale) + margin;
            float cx = c.x + LivingPaths.SceneW * 0.5f, cy = LivingPaths.SceneH * 0.5f - c.y;
            return new Rect(cx - hw, cy - hh, hw * 2f, hh * 2f);
        }

        /// <summary>Clutter limits: ambient strips only inside the visible window; at most <see cref="MaxTorches"/> torches (nearest the centre), at most <see cref="MaxBirds"/> birds, shimmer only where visible.</summary>
        private void RefreshVisibility()
        {
            Rect win = _window; Vector2 centre = win.center;
            for (int i = 0; i < _strips.Count; i++)
            {
                Strip s = _strips[i];
                if (s.Group == GroupTorch) { s.Active = false; continue; }
                s.Active = s.Bounds.Overlaps(win);
                s.Img.enabled = s.Active;
            }
            int torchLimit = _baseMode ? MaxBaseTorches : MaxTorches;        // CR-147: the bare-land scene shows every torch inside the window (24 verified positions)
            for (int k = 0; k < torchLimit; k++)
            {
                int best = -1; float bd = float.MaxValue;
                for (int i = 0; i < _strips.Count; i++)
                {
                    Strip s = _strips[i];
                    if (s.Group != GroupTorch || s.Active || !s.Bounds.Overlaps(win)) continue;
                    float d = (s.Center - centre).sqrMagnitude; if (d < bd) { bd = d; best = i; }
                }
                if (best < 0) break;
                _strips[best].Active = true;
            }
            for (int i = 0; i < _strips.Count; i++) if (_strips[i].Group == GroupTorch) _strips[i].Img.enabled = _strips[i].Active;
        }

        private void DrawWalkers()
        {
            Walker[] ws = Sim.Walkers;
            Rect win = VisibleWindow(120f);                                         // walkers only inside the visible window plus a margin
            for (int i = 0; i < ws.Length; i++)
            {
                Walker w = ws[i]; Image im = _walkerImgs[i];
                if (!win.Contains(w.Pos)) { if (im.enabled) im.enabled = false; SetShadow(im, false, Vector2.zero, 0.5f); continue; }
                string sheetName; int row = 0;
                if (w.Working) sheetName = WorkSheetName(w.WorkAnim);
                else
                {
                    if (!_walkSheets.TryGetValue(w.Kind, out sheetName)) sheetName = _walkSheets[WalkerKind.Villager];
                    row = EmpireWalkerSim.DirectionRow(w.Heading);
                }
                Sprite[][] sheet = Sheet(sheetName);
                if (sheet == null) { im.enabled = false; SetShadow(im, false, Vector2.zero, 0.5f); continue; }
                SheetInfo info = InfoFor(sheetName);
                Sprite[] frames = sheet[Mathf.Min(row, sheet.Length - 1)];
                int f = ((int)(w.AnimTime * info.Fps)) % frames.Length;
                im.enabled = true; im.sprite = frames[f];
                if (im.color.a != w.Alpha) im.color = new Color(1f, 1f, 1f, w.Alpha);                // EMP-6b: under-fade
                RectTransform r = im.rectTransform;
                Vector2 sz = new Vector2(info.Cell.x, info.Cell.y) * (info.Scale * _walkerScale * (w.Kind == WalkerKind.Cart && !w.Working ? _cartScale : 1f));
                if (r.sizeDelta != sz) r.sizeDelta = sz;
                if (!Mathf.Approximately(r.pivot.y, info.Feet)) r.pivot = new Vector2(0.5f, info.Feet);
                SetShadow(im, true, sz, info.Feet);
                r.anchoredPosition = ToLocal(w.Pos);                                // positions advance every frame (continuous, never snapped)
            }
            _sortTimer -= Time.unscaledDeltaTime;
            if (_sortTimer <= 0f) { _sortTimer = 0.2f; SortByFeet(); }
        }

        /// <summary>CR-361: the walker's soft contact shadow follows its visibility and its feet.</summary>
        private static void SetShadow(Image im, bool on, Vector2 figureSize, float feet)
        {
            if (im == null || im.transform.childCount == 0) return;
            Transform t = im.transform.GetChild(0); if (t.name != "ContactShadow") return;
            if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
            if (!on) return;
            var sr = (RectTransform)t; sr.anchorMin = sr.anchorMax = new Vector2(0.5f, feet); sr.sizeDelta = new Vector2(figureSize.x * 0.42f, figureSize.x * 0.1f); sr.anchoredPosition = Vector2.zero;
        }

        private string WorkSheetName(string anim) => anim != null && _workSheets.TryGetValue(anim, out string s) ? s : "NPC_Worker_Hammering_96x96";

        /// <summary>Y-sort by feet: walkers lower on the screen draw in front (insertion sort over the order array: nearly sorted each time, no allocation).</summary>
        private void SortByFeet()
        {
            if (_baseMode) { SortDepth(); return; }
            for (int i = 1; i < _order.Length; i++)
            {
                int key = _order[i]; float ky = Sim.Walkers[key].Pos.y; int j = i - 1;
                while (j >= 0 && Sim.Walkers[_order[j]].Pos.y > ky) { _order[j + 1] = _order[j]; j--; }
                _order[j + 1] = key;
            }
            for (int r = 0; r < _order.Length; r++)
                if (_rank[_order[r]] != r) { _rank[_order[r]] = r; _walkerImgs[_order[r]].rectTransform.SetSiblingIndex(r); }
        }

        // ================================================================= input: drag pan, wheel / pinch zoom, tap
        private bool OverUi() => EventSystem.current != null && (EventSystem.current.IsPointerOverGameObject() || (Input.touchCount > 0 && EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId)));

        private Vector2 ScreenToViewport(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_viewport, screen, _cam, out Vector2 local);
            return local; // centre origin, canvas units
        }

        private void HandleInput()
        {
            if (_cam == null) { Canvas c = GetComponentInParent<Canvas>(); _cam = c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null; }
            if (Input.touchCount >= 2)
            {
                Vector2 a = Input.GetTouch(0).position, b = Input.GetTouch(1).position; float dist = (a - b).magnitude;
                if (_pinchStart <= 0f) { _pinchStart = dist; _pinchStartScale = _scale; }
                else if (_pinchStart > 1f) ZoomAbout(ScreenToViewport((a + b) * 0.5f), Mathf.Clamp(_pinchStartScale * dist / _pinchStart, ZMin, MaxZoom));
                _pressed = false; return;
            }
            _pinchStart = 0f;
            if (BuildInput()) return;                                                // CR-101: build mode owns the pointer while a building is picked up

            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.01f && !OverUi()) ZoomAbout(ScreenToViewport(Input.mousePosition), Mathf.Clamp(_scale * Mathf.Pow(1.12f, wheel), ZMin, MaxZoom));

            if (Input.GetMouseButtonDown(0))
            {
                _pressed = !OverUi(); _moved = false; _pressScreen = _lastScreen = Input.mousePosition; _velocity = Vector2.zero;
            }
            else if (_pressed && Input.GetMouseButton(0))
            {
                Vector2 now = Input.mousePosition;
                if (!_moved && EmpireMapCamera.IsDrag(_pressScreen, now, EmpireMapCamera.DragThreshold(Screen.dpi))) _moved = true;
                if (_moved)
                {
                    _gliding = false;
                    Vector2 d = ScreenToViewport(now) - ScreenToViewport(_lastScreen);
                    _content.anchoredPosition += d; ApplyClamp();
                    _velocity = EmpireMapCamera.BlendVelocity(_velocity, d, Time.unscaledDeltaTime);       // CR-141: the throw on release
                }
                _lastScreen = now;
            }
            else if (_pressed && Input.GetMouseButtonUp(0))
            {
                _pressed = false;
                if (!_moved) { _velocity = Vector2.zero; Tap(Input.mousePosition); }
                else if (!MotionPolicy.ReduceMotion) _inertia = true;
            }
        }

        private bool _inertia;
        /// <summary>CR-141: after a drag is released the map keeps gliding and slows to a stop; a new press, a glide or a pinch cancels it; the clamp stops it at the edge.</summary>
        private void StepInertiaPan()
        {
            if (!_inertia) return;
            if (_pressed || _gliding || Input.touchCount >= 2) { _inertia = false; _velocity = Vector2.zero; return; }
            Vector2 vs = _viewport.rect.size; if (vs.x < 1f) vs = new Vector2(1920f, 1080f);
            Vector2 pos = _content.anchoredPosition;
            EmpireMapCamera.StepInertia(ref pos, ref _velocity, Time.unscaledDeltaTime, _scale, vs, new Vector2(LivingPaths.SceneW, LivingPaths.SceneH));
            _content.anchoredPosition = pos; ApplyClamp();
            if (_velocity == Vector2.zero) _inertia = false;
        }

        private void ZoomAbout(Vector2 viewportPoint, float newScale)
        {
            if (Mathf.Approximately(newScale, _scale)) return;
            Vector2 u = (viewportPoint - _content.anchoredPosition) / _scale;   // the content point under the pointer
            _scale = newScale;
            _content.anchoredPosition = viewportPoint - u * _scale;
            ApplyClamp();
        }

        /// <summary>Clamps the zoom to 1x-2x and the pan so the scene always covers the viewport; counter-scales badges and the plate so they keep their screen size.</summary>
        private Vector2 ClampPos(Vector2 p, float scale)
        {
            Vector2 vs = _viewport.rect.size; if (vs.x < 1f) vs = new Vector2(1920f, 1080f);
            return EmpireMapCamera.ClampPan(p, scale, vs, new Vector2(LivingPaths.SceneW, LivingPaths.SceneH));
        }

        public void ApplyClamp()
        {
            _scale = Mathf.Clamp(_scale, ZMin, MaxZoom);
            _plateDirty = true;
            _content.anchoredPosition = ClampPos(_content.anchoredPosition, _scale);
            _content.localScale = new Vector3(_scale, _scale, 1f);
            Vector3 inv = Vector3.one / _scale;
            foreach (Badge b in _badges.Values) b.Root.localScale = inv;
            ClampBadges();
            if (_plate != null) _plate.localScale = inv;
        }

        /// <summary>CR-94: a badge keeps its building's anchor but is pulled back inside the safe area (48,32)-(1872,1048) and below the header row (about 150 px), allowing for its icon (26 px half width) and its timer line underneath, so it never sits over the header controls.</summary>
        private void ClampBadges()
        {
            Vector2 vs = _viewport.rect.size; if (vs.x < 1f) vs = new Vector2(1920f, 1080f);
            float halfW = vs.x * 0.5f, halfH = vs.y * 0.5f;
            float minX = -halfW + 48f + 40f, maxX = halfW - 48f - 40f;                // centre-origin, y up
            float minY = -halfH + 32f + 40f, maxY = halfH - 156f - 26f;
            foreach (var kv in _badges)
            {
                if (!Paths.Buildings.TryGetValue(kv.Key, out LivingBuilding b)) continue;
                Vector2 local = ToLocal(TagScene(kv.Key));
                Vector2 screen = _content.anchoredPosition + local * _scale;
                if (!_baseMode) { screen.x = Mathf.Clamp(screen.x, minX, maxX); screen.y = Mathf.Clamp(screen.y, minY, maxY); }
                else if (screen.x > 540f && screen.y < -190f) screen.y = -190f;      // CR-374: a tag never hangs under the BUILD button (bottom right)
                // CR-374: in the bare-land Home a tag stays with its building (a clamped tag drifted off to the middle of the map)
                kv.Value.Root.anchoredPosition = (screen - _content.anchoredPosition) / _scale + kv.Value.Offset;
            }
        }

        /// <summary>A tap at a screen point: the building whose polygon holds it (null = empty ground).</summary>
        public LivingBuilding HitBuilding(Vector2 screen)
        {
            Vector2 vp = ScreenToViewport(screen);
            Vector2 content = (vp - _content.anchoredPosition) / _scale;                  // content-local, centre origin, y up
            return Paths.HitTest(new Vector2(content.x + LivingPaths.SceneW * 0.5f, LivingPaths.SceneH * 0.5f - content.y));
        }

        private Vector2 ScreenToScene(Vector2 screen)
        {
            Vector2 content = (ScreenToViewport(screen) - _content.anchoredPosition) / _scale;
            return new Vector2(content.x + LivingPaths.SceneW * 0.5f, LivingPaths.SceneH * 0.5f - content.y);
        }

        private void Tap(Vector2 screen)
        {
            LivingBuilding b = HitBuilding(screen);
            if (b == null) { HideHexActions(); return; }
            if (_build != null && _build.Enabled) return;                              // CR-101: in build mode a tap never opens a detail panel
            if (!Enum.TryParse(b.Key, out EmpireBuildingKind kind)) return;
            PlayTapFx(b, ScreenToScene(screen));                                      // CR-100: soft glow on the polygon + ripple at the touch point
            bool doubleTap = EmpireMapCamera.IsDoubleTap(_lastTapTime, _lastTapKey, Time.unscaledTime, b.Key);
            _lastTapTime = Time.unscaledTime; _lastTapKey = doubleTap ? null : b.Key;
            GlideTo(PolygonCentre(b.TapPolygon), FocusZoom);                         // the camera glides to the building (a double tap only focuses: the detail is already open from the first tap)
            if (!doubleTap) { if (HexActions && _baseMode) ShowHexActions(b, kind); else OnBuildingTapped?.Invoke(kind); }      // CR-370: a tap shows three hexagon actions; Info opens the detail as a tap did
        }

        private static Vector2 PolygonCentre(Vector2[] poly)
        {
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (Vector2 p in poly) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            return (min + max) * 0.5f;
        }

        // ---------------------------------------------------------------- camera (EMP-3)
        private bool _gliding; private float _glideT; private Vector2 _glideFromPos, _glideToPos; private float _glideFromScale, _glideToScale;

        /// <summary>The anchored position that puts a scene point at the viewport centre at the given scale (clamped to the scene).</summary>
        public Vector2 PositionFor(Vector2 scenePx, float scale) => ClampPos(-ToLocal(scenePx) * scale, scale);

        /// <summary>Back to the default view: about 1.8x, centred on the Castle / Gate area (scene x 0.5, y 0.35). Animated (350 ms ease-out) unless Reduced Motion or <paramref name="animate"/> is false.</summary>
        public void ResetView(bool animate = true)
        {
            Vector2 centre = new Vector2(DefaultCenterFraction.x * LivingPaths.SceneW, DefaultCenterFraction.y * LivingPaths.SceneH);
            if (animate) GlideTo(centre, ZDefault);
            else { _gliding = false; _scale = ZDefault; _content.anchoredPosition = PositionFor(centre, _scale); ApplyClamp(); }
        }

        public void GlideTo(Vector2 sceneCentre, float scale)
        {
            scale = Mathf.Clamp(scale, ZMin, MaxZoom);
            if (MotionPolicy.ReduceMotion) { _gliding = false; _scale = scale; _content.anchoredPosition = PositionFor(sceneCentre, scale); ApplyClamp(); return; }
            _gliding = true; _glideT = 0f;
            _glideFromPos = _content.anchoredPosition; _glideFromScale = _scale;
            _glideToScale = scale; _glideToPos = PositionFor(sceneCentre, scale);
        }

        private void StepGlide()
        {
            if (!_gliding) return;
            _glideT += Time.unscaledDeltaTime / GlideSeconds;
            float u = Mathf.Clamp01(_glideT), e = 1f - (1f - u) * (1f - u) * (1f - u);   // ease-out cubic
            _scale = Mathf.Lerp(_glideFromScale, _glideToScale, e);
            _content.anchoredPosition = Vector2.Lerp(_glideFromPos, _glideToPos, e);
            ApplyClamp();
            if (u >= 1f) _gliding = false;
        }

        public const string ResetButtonPlatePiece = "UI/Empire3DV1/pieces/Medallion_Empty";
        /// <summary>CR-469: the plate piece of the Home reset-view button, or null when the art is missing (the caller keeps the flat disc).</summary>
        public static Sprite ResetButtonPlate(Func<string, Sprite> load) { if (load == null) return null; try { return load(ResetButtonPlatePiece); } catch (Exception) { return null; } }

        private void BuildResetButton()
        {
            var go = new GameObject("Btn_ResetView", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(_viewport, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(1f, 0f); r.pivot = new Vector2(1f, 0f); r.sizeDelta = new Vector2(64f, 64f); r.anchoredPosition = new Vector2(-168f, 280f);      /* P2475: 112 px further left: the right column is the map zoom stack (MapRecentre 1768-1856), and the old x (1800-1864) sat on top of it */      // above the BUILD orb (its tap area is 232 x 230 at the corner), never inside it
            Image plate = go.GetComponent<Image>(); plate.sprite = ArcaneUiSprites.Disc(); plate.color = new Color(0.05f, 0.07f, 0.12f, 0.88f);
            Sprite medallion = ResetButtonPlate(EmpireSpriteLoader.Load);      // CR-469: the Empire3DV1 round medallion (dark well, gold ring) instead of the flat disc; a missing piece keeps the disc and its colour
            if (medallion != null) { plate.sprite = medallion; plate.color = Color.white; plate.preserveAspect = true; }
            Image ring = new GameObject("Ring", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            ring.transform.SetParent(go.transform, false); ring.sprite = ArcaneUiSprites.Disc(); ring.color = new Color(0.95f, 0.8f, 0.4f, 1f); ring.raycastTarget = false;
            var rr = ring.rectTransform; rr.anchorMin = rr.anchorMax = rr.pivot = new Vector2(0.5f, 0.5f); rr.sizeDelta = new Vector2(34f, 34f); rr.anchoredPosition = Vector2.zero;
            Image hole = new GameObject("Hole", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            hole.transform.SetParent(go.transform, false); hole.sprite = ArcaneUiSprites.Disc(); hole.color = new Color(0.05f, 0.07f, 0.12f, 1f); hole.raycastTarget = false;
            var hr = hole.rectTransform; hr.anchorMin = hr.anchorMax = hr.pivot = new Vector2(0.5f, 0.5f); hr.sizeDelta = new Vector2(22f, 22f); hr.anchoredPosition = Vector2.zero;
            Image dot = new GameObject("Dot", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            dot.transform.SetParent(go.transform, false); dot.sprite = ArcaneUiSprites.Disc(); dot.color = new Color(0.95f, 0.8f, 0.4f, 1f); dot.raycastTarget = false;
            var dr = dot.rectTransform; dr.anchorMin = dr.anchorMax = dr.pivot = new Vector2(0.5f, 0.5f); dr.sizeDelta = new Vector2(8f, 8f); dr.anchoredPosition = Vector2.zero;
            go.GetComponent<Button>().onClick.AddListener(() => ResetView(true));
        }
    }

#if MOD_DEMO_DATA
    /// <summary>EMP-2 debug overlay (MOD_DEMO_DATA builds): roads (red), nodes (white), spur / work nodes (green), work bands (cyan) and tap polygons (yellow), so a capture can show that no walker crosses a wall.</summary>
    public sealed class EmpireLivingDebugGraphic : MaskableGraphic
    {
        private LivingPaths _paths; private EmpireWalkerSim _sim; private EmpireOccluderMap _occ;
        public void Set(LivingPaths paths, EmpireWalkerSim sim, EmpireOccluderMap occ = null) { _paths = paths; _sim = sim; _occ = occ; raycastTarget = false; SetVerticesDirty(); }

        /// <summary>Draws the part of a road between arclength fractions t0 and t1 (EMP-6b: under_hidden magenta, under_partial orange).</summary>
        private void RangeLine(VertexHelper vh, Vector2[] pts, float t0, float t1, Color c)
        {
            float total = 0f; for (int i = 1; i < pts.Length; i++) total += (pts[i] - pts[i - 1]).magnitude;
            if (total <= 0f) return;
            float cum = 0f;
            for (int i = 1; i < pts.Length; i++)
            {
                float seg = (pts[i] - pts[i - 1]).magnitude, a = cum / total, b = (cum + seg) / total; cum += seg;
                float lo = Mathf.Max(a, t0), hi = Mathf.Min(b, t1);
                if (hi <= lo || seg <= 0f) continue;
                Vector2 p0 = Vector2.Lerp(pts[i - 1], pts[i], (lo - a) / (b - a)), p1 = Vector2.Lerp(pts[i - 1], pts[i], (hi - a) / (b - a));
                Line(vh, L(p0), L(p1), c, 6f);
            }
        }

        private static Vector2 L(Vector2 scenePx) => new Vector2(scenePx.x - LivingPaths.SceneW * 0.5f, LivingPaths.SceneH * 0.5f - scenePx.y);

        private void Line(VertexHelper vh, Vector2 a, Vector2 b, Color c, float w)
        {
            Vector2 d = (b - a).normalized, n = new Vector2(-d.y, d.x) * w * 0.5f;
            int i = vh.currentVertCount;
            vh.AddVert(a - n, c, Vector2.zero); vh.AddVert(a + n, c, Vector2.zero); vh.AddVert(b + n, c, Vector2.zero); vh.AddVert(b - n, c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2); vh.AddTriangle(i, i + 2, i + 3);
        }

        private void Dot(VertexHelper vh, Vector2 p, Color c, float s) => Line(vh, p - new Vector2(s, 0f), p + new Vector2(s, 0f), c, s * 2f);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_paths == null) return;
            foreach (LivingRoad r in _paths.Roads)
                for (int i = 0; i + 1 < r.Points.Length; i++) Line(vh, L(r.Points[i]), L(r.Points[i + 1]), new Color(1f, 0.2f, 0.2f, 0.9f), 3f);
            if (_occ != null)
                for (int ri = 0; ri < _paths.Roads.Count; ri++)
                {
                    IReadOnlyList<Vector2> partial = _occ.Partial(ri), hidden = _occ.Hidden(ri);
                    if (partial != null) foreach (Vector2 r in partial) RangeLine(vh, _paths.Roads[ri].Points, r.x, r.y, new Color(1f, 0.55f, 0.1f, 0.95f));   // under_partial: orange
                    if (hidden != null) foreach (Vector2 r in hidden) RangeLine(vh, _paths.Roads[ri].Points, r.x, r.y, new Color(1f, 0.1f, 0.9f, 0.95f));    // under_hidden: magenta
                }
            if (_sim != null)
                for (int i = 0; i < _sim.Nodes.Count; i++) Dot(vh, L(_sim.Nodes[i]), _sim.NodeBuilding[i] != null ? new Color(0.2f, 1f, 0.3f, 1f) : Color.white, 4f);
            foreach (LivingBuilding b in _paths.Buildings.Values)
            {
                for (int i = 0, j = b.TapPolygon.Length - 1; i < b.TapPolygon.Length; j = i++) Line(vh, L(b.TapPolygon[j]), L(b.TapPolygon[i]), new Color(1f, 0.9f, 0.1f, 0.85f), 2f);
                if (b.HasWorkRect)
                {
                    Rect w = b.WorkRect; Vector2 a = L(new Vector2(w.xMin, w.yMin)), c = L(new Vector2(w.xMax, w.yMin)), d = L(new Vector2(w.xMax, w.yMax)), e = L(new Vector2(w.xMin, w.yMax));
                    Color cy = new Color(0.1f, 0.9f, 1f, 0.9f); Line(vh, a, c, cy, 2f); Line(vh, c, d, cy, 2f); Line(vh, d, e, cy, 2f); Line(vh, e, a, cy, 2f);
                }
            }
        }

    }
#endif

    /// <summary>CR-315: fades the previous tier art out over 0.25 s and removes itself.</summary>
    public sealed class TierCrossFade : MonoBehaviour
    {
        private float _t; private Image _img;
        private void Awake() { _img = GetComponent<Image>(); }
        private void Update() { _t += Time.unscaledDeltaTime; if (_img != null) { Color c = _img.color; c.a = Mathf.Clamp01(1f - _t / 0.25f); _img.color = c; } if (_t >= 0.25f) Destroy(gameObject); }
    }
}
