using System;
using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Data;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>P1322: pure camera rules for the 3x Empire overview. Runtime input/coroutines may feed these values, but all geometry stays deterministic and rotation-free.</summary>
    public static class EmpireWorldCameraMath
    {
        public const float WorldWidth = 5760f, WorldHeight = 3240f, ViewWidth = 1920f, ViewHeight = 1080f;
        public const float ZoomOut = 0.67f, ZoomDefault = 1f, ZoomIn = 1.45f;
        public static readonly float[] ZoomLevels = { ZoomOut, ZoomDefault, ZoomIn };

        public static float ClampZoom(float zoom) => Mathf.Clamp(zoom, ZoomOut, ZoomIn);
        public static int NearestZoomIndex(float zoom)
        {
            int best = 0; float distance = Mathf.Abs(zoom - ZoomLevels[0]);
            for (int i = 1; i < ZoomLevels.Length; i++) { float candidate = Mathf.Abs(zoom - ZoomLevels[i]); if (candidate < distance) { best = i; distance = candidate; } }
            return best;
        }
        public static Vector2 ClampOffset(Vector2 offset, float zoom)
        {
            float scaledWidth = ViewWidth / Mathf.Max(0.01f, zoom), scaledHeight = ViewHeight / Mathf.Max(0.01f, zoom);
            float maxX = Mathf.Max(0f, (WorldWidth - scaledWidth) * 0.5f), maxY = Mathf.Max(0f, (WorldHeight - scaledHeight) * 0.5f);
            return new Vector2(Mathf.Clamp(offset.x, -maxX, maxX), Mathf.Clamp(offset.y, -maxY, maxY));
        }
        public static Vector2 InertiaStep(Vector2 velocity, float dt, bool reducedMotion) => reducedMotion ? Vector2.zero : velocity * Mathf.Exp(-7f * Mathf.Max(0f, dt));
        public static Vector2 Glide(Vector2 current, Vector2 target, float elapsed, float duration, bool reducedMotion)
        {
            if (reducedMotion || duration <= 0f) return target;
            float t = Mathf.Clamp01(elapsed / duration); t = t * t * (3f - 2f * t); return Vector2.LerpUnclamped(current, target, t);
        }
        public static Vector2 CentreOffset(Vector2 anchor, float zoom) => ClampOffset(anchor - new Vector2(WorldWidth, WorldHeight) * 0.5f, zoom);
    }

    /// <summary>
    /// CR-406: the pure mapping of the live 2D Home onto the 3D scene (docs/EMPIRE3D_HOME_DESIGN.md). The Home logic (layout, saved placements, levels, taps) is unchanged; only where a building stands and how it is hit changes.
    /// A building's footprint centre in scene pixels (Config/empire_grid.json) maps onto the terrain so that, seen from the pilot's fixed camera, it lands where the 2D scene drew it.
    /// </summary>
    public static class EmpireWorld3DMapping
    {
        // FR-419: the previous fit pass left the Home heroes visually isolated. These
        // factors enlarge the displayed models while the existing camera framing and
        // screen-slot safe-area logic keep their tap targets on the Home surface.
        public const float HomeHeroScale = 0.5f;      // P2363: was 0.806 (castle / others 1.58); now 1.10 / 0.92 = 1.20
        public const float HomeCastleScale = 0.55f;      // P2537: both scaled by about 0.68: at 0.92 / 1.10 the 11 buildings were 300-420 px wide on district centres 300 px apart and stood on top of each other (owner view PNG)
        /// <summary>P2509 (docs/ROUND3_DESIGN_SPEC_2026-11-25.md section 1): the district centres on the 1920 x 1080 default camera. The scene places every building by a ray from that camera through these screen points (HomeScreenTargetToGround), so they ARE the screen plan.
        /// The same table is EmpireHomeMapPlan.Districts (the road network, the water and the filler lattice are built around it).</summary>
        public static readonly Dictionary<string, Vector2> HomeScreenSlots = new Dictionary<string, Vector2>
        {
            { "Castle", new Vector2(960f, 500f) }, { "Barracks", new Vector2(610f, 470f) }, { "Gate", new Vector2(420f, 650f) },
            { "Storage", new Vector2(1280f, 440f) }, { "Quarry", new Vector2(1510f, 600f) }, { "Academy", new Vector2(850f, 260f) },
            { "TreeOfKnowledge", new Vector2(1120f, 250f) }, { "TrainingGrounds", new Vector2(710f, 760f) }, { "Prison", new Vector2(1010f, 790f) },
            { "Embassy", new Vector2(1370f, 780f) }, { "GuildHall", new Vector2(1640f, 690f) }
        };
        public const float SceneW = 1920f, SceneH = 1080f, WorldWidth = 44f;
        public const float WorldPerPx = WorldWidth / SceneW;
        public static readonly Vector2 HomeCentre = new Vector2(0f, 2f);

        /// <summary>Scene pixels (top-left origin, y down) to a ground point: screen-right is the camera's right axis, screen-up the camera's forward axis stretched by 1 / sin(pitch) because the fixed pitch foreshortens the ground.</summary>
        public static Vector3 ScenePxToWorld(Vector2 scenePx, float groundY = 0f)
        {
            PilotCameraMath.GroundAxes(out Vector2 right, out Vector2 forward);
            float dx = (scenePx.x - SceneW * 0.5f) * WorldPerPx;
            float dy = -(scenePx.y - SceneH * 0.5f) * WorldPerPx / Mathf.Sin(PilotCameraMath.PitchDegrees * Mathf.Deg2Rad);
            Vector2 g = HomeCentre + right * dx + forward * dy;
            return new Vector3(g.x, groundY, g.y);
        }

        /// <summary>
        /// CR-486: the painted ground (Resources/UI/Empire/BareLandBase3D, 1920 x 1080 = the scene frame) is laid on the ground with THIS mapping, so a scene px of the picture and a scene px of a building footprint are the same world point.
        /// Scale: <see cref="WorldPerPx"/> = 44 m / 1920 px = 0.0229 m per px across the screen-right axis, and 0.0229 / sin(pitch) m per px along the depth axis (the fixed pitch foreshortens the ground). The 2x picture (3840 x 2160) is drawn into the same frame.
        /// </summary>
        public static Vector3[] GroundCorners(float y)
            => new[] { ScenePxToWorld(new Vector2(0f, 0f), y), ScenePxToWorld(new Vector2(SceneW, 0f), y), ScenePxToWorld(new Vector2(SceneW, SceneH), y), ScenePxToWorld(new Vector2(0f, SceneH), y) };

        /// <summary>The world rectangle (XZ) the camera target may move in: the bounds of the painted ground, pulled in by <paramref name="inset"/> metres on every side.</summary>
        public static Rect GroundClampRect(float inset)
        {
            Vector3[] c = GroundCorners(0f);
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (Vector3 p in c) { x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z); }
            float w = Mathf.Max(0.01f, x1 - x0 - 2f * inset), h = Mathf.Max(0.01f, z1 - z0 - 2f * inset);
            return new Rect(x0 + inset, z0 + inset, w, h);
        }

        public const float FitFactor = 1.8f, DepthRatio = 0.55f;
        /// <summary>The widest a building model may stand: its pad (the footprint width in scene px, in metres) times <see cref="FitFactor"/> for the overhang of the art.</summary>
        public static float FitWidth(float footprintWidthPx) => footprintWidthPx * WorldPerPx * FitFactor;

        /// <summary>A building's ground box in the camera's ground axes (x = screen-right, y = depth, metres): the centre of its footprint and the fit width by the fit width times <see cref="DepthRatio"/>.</summary>
        public static Rect GroundBox(Vector2 footprintCentrePx, float footprintWidthPx)
        {
            float w = FitWidth(footprintWidthPx), d = w * DepthRatio;
            float cx = (footprintCentrePx.x - SceneW * 0.5f) * WorldPerPx, cy = -(footprintCentrePx.y - SceneH * 0.5f) * WorldPerPx / Mathf.Sin(PilotCameraMath.PitchDegrees * Mathf.Deg2Rad);
            return new Rect(cx - w * 0.5f, cy - d * 0.5f, w, d);
        }

        /// <summary>World height of a building: the three with models keep the pilot's heights; the others follow their footprint.</summary>
        public static float HeightOf(string kind, Vector2Int footprint)
        {
            switch (kind)
            {
                case "Castle": return EmpireWorldPilot.ModelHeights[0];
                case "Barracks": return EmpireWorldPilot.ModelHeights[1];
                case "Gate": return EmpireWorldPilot.ModelHeights[2];
                default: return 2.6f + 1.2f * Mathf.Max(footprint.x, footprint.y);
            }
        }

        /// <summary>
        /// K-5 (owner 2026-11-08): the 11 buildings of the roster all stand on the 3D Home (the design has 11; D394's "only three drawn" applied to the 2D city). Default slot per kind, top-left anchor cell on the 16 x 16 grid
        /// (cell 120 x 60 scene px). Castle and Gate keep their fixed cells. Checked: every pair of pads has at least 120 px between them and the nearest centres are 240 px apart on the 1920 x 1080 frame (see the tests).
        /// Centres in scene px: Castle 600,210  TrainingGrounds 1380,210  GuildHall 420,420  Quarry 1020,420  Embassy 1620,390  Academy 300,630  TreeOfKnowledge 900,630  Gate 1500,600  Prison 600,780  Barracks 1200,780  Storage 1680,780. Nearest two centres are 241 px apart; the ground boxes (fit width x 1.4) do not overlap even with a 0.5 m margin.
        /// </summary>
        public static readonly KeyValuePair<string, Vector2Int>[] HomeSlots =
        {
            new KeyValuePair<string, Vector2Int>("Castle", new Vector2Int(6, 6)),
            new KeyValuePair<string, Vector2Int>("Gate", new Vector2Int(7, 11)),
            new KeyValuePair<string, Vector2Int>("TrainingGrounds", new Vector2Int(11, 6)),
            new KeyValuePair<string, Vector2Int>("GuildHall", new Vector2Int(2, 7)),
            new KeyValuePair<string, Vector2Int>("Quarry", new Vector2Int(2, 3)),
            new KeyValuePair<string, Vector2Int>("Embassy", new Vector2Int(12, 1)),
            new KeyValuePair<string, Vector2Int>("Academy", new Vector2Int(2, 10)),
            new KeyValuePair<string, Vector2Int>("TreeOfKnowledge", new Vector2Int(7, 2)),
            new KeyValuePair<string, Vector2Int>("Prison", new Vector2Int(12, 4)),
            new KeyValuePair<string, Vector2Int>("Barracks", new Vector2Int(11, 10)),
            new KeyValuePair<string, Vector2Int>("Storage", new Vector2Int(5, 9)),
        };

        /// <summary>The scene-px rectangle the camera target may roam in (the span of the slot centres plus a margin of at least 40 px): every building is reachable by panning, and the view never travels past the land.</summary>
        public static readonly Rect PanSceneRect = new Rect(160f, 150f, 1600f, 790f);      // P2363: the buildings now stand across the playable area (see Config/empire_world_camera.json): the pan rectangle is their span plus a margin of at least 40 px

        /// <summary>Inverse of <see cref="ScenePxToWorld"/> (ground XZ to scene px).</summary>
        public static Vector2 WorldToScenePx(Vector2 xz)
        {
            PilotCameraMath.GroundAxes(out Vector2 right, out Vector2 forward);
            Vector2 d = xz - HomeCentre;
            return new Vector2(SceneW * 0.5f + Vector2.Dot(d, right) / WorldPerPx, SceneH * 0.5f - Vector2.Dot(d, forward) * Mathf.Sin(PilotCameraMath.PitchDegrees * Mathf.Deg2Rad) / WorldPerPx);
        }

        /// <summary>The camera target held inside <see cref="PanSceneRect"/> (in scene px, so the bound follows the land's own diamond on the ground, not a world-axis box).</summary>
        public static Vector2 ClampTargetToLand(Vector2 xz)
        {
            Vector2 px = WorldToScenePx(xz);
            Vector2 c = new Vector2(Mathf.Clamp(px.x, PanSceneRect.xMin, PanSceneRect.xMax), Mathf.Clamp(px.y, PanSceneRect.yMin, PanSceneRect.yMax));
            if ((c - px).sqrMagnitude < 0.0001f) return xz;
            Vector3 w = ScenePxToWorld(c); return new Vector2(w.x, w.z);
        }

        private static bool SlotFree(EmpireGrid g, Dictionary<string, Vector2Int> layout, string kind, Vector2Int at, int margin)
        {
            RectInt fp = g.Footprint(kind, at); if (!g.InGrid(fp)) return false;
            if (margin > 0) fp = new RectInt(fp.x - margin, fp.y - margin, fp.width + 2 * margin, fp.height + 2 * margin);
            foreach (var other in layout) if (EmpireGrid.Overlaps(fp, g.Footprint(other.Key, other.Value))) return false;
            return true;
        }

        /// <summary>The free anchor nearest to the kind's own slot: first with a one-cell gap around it and its centre inside <see cref="PanSceneRect"/>, then without the gap.</summary>
        private static bool FindFreeAnchor(EmpireGrid g, Dictionary<string, Vector2Int> layout, string kind, out Vector2Int best)
        {
            Vector2Int home = Vector2Int.zero; foreach (var kv in HomeSlots) if (kv.Key == kind) home = kv.Value;
            best = home;
            for (int margin = 1; margin >= 0; margin--)
            {
                float bestD = float.MaxValue; bool found = false;
                for (int x = 0; x < g.Cols; x++) for (int y = 0; y < g.Rows; y++)
                {
                    var at = new Vector2Int(x, y);
                    if (!PanSceneRect.Contains(g.FootprintCentre(kind, at)) || !SlotFree(g, layout, kind, at, margin)) continue;
                    float d = (at - home).sqrMagnitude; if (d < bestD) { bestD = d; best = at; found = true; }
                }
                if (found) return true;
            }
            return false;
        }

        /// <summary>The buildings to stand, kind to top-left anchor cell: the fixed Castle and Gate, the saved placements (authoritative, in the grid), then every other kind of the roster on its default slot (skipped when a saved building already covers it).</summary>
        public static Dictionary<string, Vector2Int> Layout(EmpireGrid g, IDictionary<string, Vector2Int> saved)
        {
            var layout = new Dictionary<string, Vector2Int>();
            foreach (var kv in HomeSlots) if (EmpireGrid.IsFixed(kv.Key)) layout[kv.Key] = kv.Value;
            if (saved != null)
                foreach (var kv in saved)
                {
                    if (EmpireGrid.IsFixed(kv.Key)) continue;
                    if (!g.InGrid(g.Footprint(kv.Key, kv.Value))) continue;
                    layout[kv.Key] = kv.Value;
                }
            foreach (var kv in HomeSlots)
            {
                if (layout.ContainsKey(kv.Key)) continue;
                Vector2Int at = kv.Value;
                if (!SlotFree(g, layout, kv.Key, at, 0) && !FindFreeAnchor(g, layout, kv.Key, out at)) continue;      // a saved or legacy placement covers the slot: the building takes the nearest free spot instead of vanishing
                layout[kv.Key] = at;
            }
            return layout;
        }
    }

    /// <summary>Marks the invisible pick box of a Home building: a ray that hits it is a tap on that building.</summary>
    public sealed class HomeBuildingTag : MonoBehaviour { public EmpireBuildingKind Kind; public string KindName; }

    public sealed partial class EmpireWorldPilot
    {
        /// <summary>CR-406: the pilot scene serves as the 3D Home (no pilot HUD, buildings from the Home layout, taps go to the Home's own building route).</summary>
        public bool HomeMode;
        public Action<EmpireBuildingKind> OnHomeBuildingTapped;
        public readonly List<HomeBuildingTag> HomeTags = new List<HomeBuildingTag>();
        private readonly List<KeyValuePair<Text, Vector3>> _homeLabels = new List<KeyValuePair<Text, Vector3>>();
        private sealed class HomeBubble { public EmpireBuildingKind Kind; public GameObject Root; public Text Label; public Image Back; }
        private readonly List<HomeBubble> _homeBubbles = new List<HomeBubble>();
        private int _homeTagsClamped;
        private string _homeTagsHiddenUnder;
        private EmpireBuildingKind? _selectedTagKind;
        private float _bubbleClock = 1f;
        private float _lastBuildingTapTime = -10f;
        private EmpireBuildingKind? _lastBuildingTapKind;
        private readonly Dictionary<Text, Vector3> _homeRoofs = new Dictionary<Text, Vector3>();      // K-5: the roof point each label is joined to
        private readonly Dictionary<string, Vector3> _displayedRoofs = new Dictionary<string, Vector3>();
        private Dictionary<string, Vector2> _homeScreenSlots;
        private bool _homeSlotsFromOverride;
        private readonly Dictionary<Text, RectTransform> _homeStems = new Dictionary<Text, RectTransform>();
        private int _homeTextOverflowCount;
        private int _lastPlateLayoutHash;
        private float _lastPlateLayoutLogTime = -10f;
        private bool _hasPlateLayoutLog;
        private readonly Dictionary<Text, Vector2> _homePlateSizes = new Dictionary<Text, Vector2>();
        private readonly Dictionary<Text, RectTransform> _homePlates = new Dictionary<Text, RectTransform>();      // CR-482: the plate behind each name chip (a sibling drawn first)
        private readonly Dictionary<string, HomeBubbleKind> _lastMarkerKinds = new Dictionary<string, HomeBubbleKind>();
        private readonly HashSet<string> _shadowLogIds = new HashSet<string>();
        private readonly Dictionary<string, bool> _lastPlateShown = new Dictionary<string, bool>();
        private Text _homeNextAction;
        private Image _homeUpgradeProgress;
        private Coroutine _resourcePopupRoutine;
        private Light _homeCastleGlow;
        private Vector2 _pressPos; private bool _pressOverUi, _pressTracked;
        public const float TapMovePx = 14f;

        /// <summary>CR-407: the castle stage (1 to 5) this scene stands. The pilot default is the top stage; the Home sets it from the player's castle level.</summary>
        public int CastleStage = CastleStages.StageCount;

        /// <summary>The castle model of a stage that fits the triangle budget: the stage's own file, else the stage-5 file (stage 5 is built first for every stage), else the lightest castle.</summary>
        public static GameObject PickCastle(GameObject[] models, int stage, int budget)
        {
            string bakedCastle = "Castle_S" + Mathf.Clamp(stage, 1, 4);      // P2538: the baked castle of the stage (the one the building detail shows) leads: the raw tencent_v31 mesh drew a white stretched sheet and a hollow ring on the Home (bisect: only the Buildings/Castle MeshRenderer clears the sheet)
            foreach (GameObject baked in models) if (baked != null && baked.name == bakedCastle + "_hero") return baked;      // the baked templates are named Castle_S<n>_hero (BakedHomeModels): the stage 5 castle uses the stage 4 piece (no stage 5 is baked)
            var fit = new List<GameObject>(); GameObject lightest = null; int lightN = int.MaxValue;
            foreach (GameObject m in models)
            {
                if (m == null || !m.name.StartsWith("Castle") || HomePerf.IsLodName(m.name)) continue;
                int n = TriangleCount(m);
                if (n <= budget) fit.Add(m);
                if (n < lightN) { lightest = m; lightN = n; }
            }
            return CastleStages.PickModel(fit, g => g.name, stage) ?? lightest;
        }

        /// <summary>The spin a model gets in the scene (the Impostor tool renders with the same rule, so the map and the Empire show the same castle).</summary>
        public static Quaternion ModelRotation(string modelName) => IsCleanModel(modelName) ? Quaternion.Euler(CleanModelPitchDegrees, CleanModelYawDegrees, 0f) : Quaternion.Euler(0f, BuildingYawDegrees, 0f);

        /// <summary>A lit-building material for a model renderer's source material: the first texture on the building shader, no tip clean-up (used by the Editor impostor tool).</summary>
        public static Material ModelMaterial(Material source, bool clean)
        {
            Shader sh = Shader.Find("MyriadOfDragons/PilotBuilding");
            var m = new Material(sh != null ? sh : Shader.Find("Standard"));
            Texture t = FirstTexture(source); if (t != null) m.mainTexture = t;
            if (clean) WithTextureTransform(m, source);
            if (m.HasProperty("_TipStart")) { m.SetFloat("_TipStart", 100000f); m.SetFloat("_TipEnd", 100001f); m.SetFloat("_TipCut", 100002f); }
            return m;
        }

        public static EmpireWorldPilot OpenHome(Action<EmpireBuildingKind> onTap)
        {
            MyriadOfDragons.Diagnostics.RuntimeBreadcrumb.Mark("EmpireWorldHome.OpenHome");
            Close();
            var go = new GameObject(RootName);
            var p = go.AddComponent<EmpireWorldPilot>();
            p.HomeMode = true; p.OnHomeBuildingTapped = onTap; p.DriftDay = false; p.DuskSlider = 0.15f;
            PlayerProfile castleProfile = SaveManager.SaveData;
            p.CastleStage = CastleStages.StageOf(castleProfile != null ? castleProfile.castleLevel : 1);      // CR-407: the player's castle shows the stage model of its level
            Instance = p; p.Build();
            return p;
        }

        /// <summary>
        /// CR-486: the painted terrain of the 2D Home as the 3D ground: one mesh (a 4 x 4 grid) laid with <see cref="EmpireWorld3DMapping.ScenePxToWorld"/>, unlit (Sprites/Default) so the painted colours, paths, cliffs and river show as painted. The outer ring of the grid
        /// fades to transparent, so the picture melts into the flat ground and the haze around it (no hard edge). The camera target is clamped to the ground inset by 8 m.
        /// </summary>
        private static Texture2D ContinuousHomeGround()
        {
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "HomeContinuousGround", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float patch = Mathf.Sin(x * 0.075f + y * 0.031f) * Mathf.Sin(y * 0.11f - x * 0.047f);
                float n = 0.5f + 0.30f * patch + 0.10f * Mathf.Sin((x + y) * 0.41f);
                pixels[y * size + x] = new Color(0.30f + n * 0.18f, 0.35f + n * 0.16f, 0.18f + n * 0.10f, 1f);
            }
            texture.SetPixels(pixels); texture.Apply(false, true); return texture;
        }

        private void BuildHomeGround(Transform root)
        {
            if (EmpireWorldPilot.RealGroundHome)
            {
                PilotCameraMath.GroundClamp = EmpireWorld3DMapping.GroundClampRect(8f); PilotCameraMath.ViewClamp = EmpireWorld3DMapping.ClampTargetToLand;      // the camera pan and zoom limits are the land's, as with the painted ground
                Debug.Log("[GROUND] real 3D terrain: no painted ground picture");
                return;
            }      // CR-1595 (P1595): the ground is the pilot's real terrain (the diorama splat material), not painted pictures on a flat mesh
            if (BuildHomeWorldTiles(root)) return;
            Texture2D tex = ContinuousHomeGround(); _owned.Add(tex);
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) return;
            // K-5: the picture is not a tile with a hard rim: an 11 x 11 vertex grid whose alpha falls off with an ELLIPTICAL distance from the picture centre (opaque inside 62%, zero at 100%), so the painted land melts into the diorama's own grass on every side.
            // In the diorama the unlit picture is also pulled toward the ground shader's dusk tint, so its grass and the surrounding grass read as one surface.
            const int N = 11; const float solid = 0.90f;
            var verts = new Vector3[N * N]; var uv = new Vector2[N * N]; var col = new Color[N * N]; var tris = new int[(N - 1) * (N - 1) * 6];
            Color tint = Diorama ? DioramaLook.PaintedGroundTint : Color.white;
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
            {
                int k = j * N + i; float u = i / (float)(N - 1), v = j / (float)(N - 1);
                verts[k] = EmpireWorld3DMapping.ScenePxToWorld(new Vector2(u * EmpireWorld3DMapping.SceneW, v * EmpireWorld3DMapping.SceneH), 0.03f);
                uv[k] = new Vector2(u * 8f, (1f - v) * 5f);      // FR-373: continuous tile, not the old pasted island picture
                float ex = (u - 0.5f) * 2f, ey = (v - 0.5f) * 2f, e = Mathf.Sqrt(ex * ex + ey * ey) / 1.2f;      // 0 at the centre, 1 at the edge-middles and past 1 in the corners
                float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(solid, 1f, e));
                if (i == 0 || j == 0 || i == N - 1 || j == N - 1) a = 0f;      // soft vignette edge around the continuous ground
                col[k] = new Color(tint.r, tint.g, tint.b, a);
            }
            int t = 0;
            for (int j = 0; j < N - 1; j++) for (int i = 0; i < N - 1; i++) { int a = j * N + i, b = a + 1, c = a + N, d = c + 1; tris[t++] = a; tris[t++] = b; tris[t++] = c; tris[t++] = b; tris[t++] = d; tris[t++] = c; }
            var mesh = new Mesh { name = "HomePaintedGround", vertices = verts, uv = uv, colors = col, triangles = tris }; mesh.RecalculateBounds(); _owned.Add(mesh);
            var go = new GameObject("HomePaintedGround"); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(sh) { mainTexture = tex }; _owned.Add(mat);
            WorldGradeConfig.Apply(mat, "Home");
            mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            PilotCameraMath.GroundClamp = EmpireWorld3DMapping.GroundClampRect(8f);
            PilotCameraMath.ViewClamp = EmpireWorld3DMapping.ClampTargetToLand;      // K-5: pan stays on the land (all 11 buildings reachable)
        }

        private bool BuildHomeWorldTiles(Transform root)
        {
            Texture2D first = LoadWorldTile(0);
            if (first == null) return false;
            int loaded = 0;
            for (int tile = 0; tile < 9; tile++)
            {
                Texture2D texture = LoadWorldTile(tile); if (texture == null) continue;
                int col = tile % 3, row = tile / 3;
                Vector2 min = new Vector2(col * 640f, row * 360f), max = min + new Vector2(640f, 360f);
                Vector3[] corners = { EmpireWorld3DMapping.ScenePxToWorld(new Vector2(min.x, min.y), 0.035f), EmpireWorld3DMapping.ScenePxToWorld(new Vector2(max.x, min.y), 0.035f), EmpireWorld3DMapping.ScenePxToWorld(new Vector2(min.x, max.y), 0.035f), EmpireWorld3DMapping.ScenePxToWorld(new Vector2(max.x, max.y), 0.035f) };
                Mesh mesh = new Mesh { name = "EmpireWorldTile_T" + (tile + 1) }; mesh.vertices = corners; mesh.uv = new[] { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f) }; mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 }; mesh.RecalculateBounds(); _owned.Add(mesh);
                GameObject go = new GameObject("EmpireWorldTile_T" + (tile + 1)); go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; MeshRenderer renderer = go.AddComponent<MeshRenderer>(); Material material = new Material(Shader.Find("Sprites/Default")) { mainTexture = texture }; _owned.Add(material); renderer.sharedMaterial = material; renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; renderer.receiveShadows = false; loaded++;
            }
            Texture2D occluder = Resources.Load<Texture2D>("UI/Empire/World/Foreground_Occluders_TreeCanopies_BridgeArches_WallFronts");
            if (occluder != null) BuildWorldOverlay(root, occluder, "EmpireWorldForegroundOccluders", 0.055f);
            Debug.Log("[EMPIREWORLD] tiles=" + loaded + " occluder=" + (occluder != null));
            PilotCameraMath.GroundClamp = EmpireWorld3DMapping.GroundClampRect(8f); PilotCameraMath.ViewClamp = EmpireWorld3DMapping.ClampTargetToLand;
            return loaded > 0;
        }

        private static Texture2D LoadWorldTile(int index)
        {
            string n = "T" + (index + 1); return Resources.Load<Texture2D>("UI/Empire/World/Ground/" + n) ?? Resources.Load<Texture2D>("UI/Empire/World/Ground/Ground_" + n) ?? Resources.Load<Texture2D>("UI/Empire/World/Ground/tile_" + n.ToLowerInvariant());
        }

        private void BuildWorldOverlay(Transform root, Texture2D texture, string name, float y)
        {
            Vector3[] corners = { EmpireWorld3DMapping.ScenePxToWorld(Vector2.zero, y), EmpireWorld3DMapping.ScenePxToWorld(new Vector2(1920f, 0f), y), EmpireWorld3DMapping.ScenePxToWorld(new Vector2(0f, 1080f), y), EmpireWorld3DMapping.ScenePxToWorld(new Vector2(1920f, 1080f), y) };
            Mesh mesh = new Mesh { name = name }; mesh.vertices = corners; mesh.uv = new[] { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f) }; mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 }; mesh.RecalculateBounds(); _owned.Add(mesh);
            GameObject go = new GameObject(name); go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; MeshRenderer renderer = go.AddComponent<MeshRenderer>(); Material material = new Material(Shader.Find("Sprites/Default")) { mainTexture = texture }; _owned.Add(material); renderer.sharedMaterial = material; renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; renderer.receiveShadows = false;
        }

        private void BuildHomeBuildings(Transform root, GameObject[] models)
        {
            MyriadOfDragons.Diagnostics.RuntimeBreadcrumb.Mark("EmpireWorldHome.BuildHomeBuildings");
            _shadowLogIds.Clear();
            _homeScreenSlots = LoadHomeScreenSlots();
            Debug.Log("[FR-378] slots " + (_homeSlotsFromOverride ? "from override file" : "from table"));
            BuildHomeGround(root);      // CR-486
            TextAsset gridJson = Resources.Load<TextAsset>("Config/empire_grid");
            EmpireGrid g = EmpireGrid.Parse(gridJson != null ? gridJson.text : null);
            PlayerProfile profile = SaveManager.SaveData;
            Dictionary<string, Vector2Int> saved = profile != null ? EmpireBasePlacementStore.ReadSaved(profile) : null;
            Dictionary<string, Vector2Int> layout = EmpireWorld3DMapping.Layout(g, saved);
            BuildHomeTerrainKit(root, g, layout);
            MyriadOfDragons.Diagnostics.RuntimeBreadcrumb.Mark("EmpireWorldHome.ResourcesLoadBatch");
            DeviceTier tier = DeviceTiers.Current; models = AddBakedHomeFallbacks(root, models, tier); int nonCastle = 0;
            var builtBounds = new List<KeyValuePair<string, Bounds>>();
            HomePerfStats.Reset();
            int buildingShadowCount = 0;
            foreach (var kv in layout)
            {
                if (!Enum.TryParse(kv.Key, out EmpireBuildingKind kind)) continue;
                Vector2 targetPx = _homeScreenSlots.TryGetValue(kv.Key, out Vector2 target) ? target : EmpireWorld3DMapping.HomeScreenSlots[kv.Key];
                Vector3 wp = HomeScreenTargetToGround(targetPx);
                Vector2Int fp = g.FootprintOf(kv.Key);
                float height = EmpireWorld3DMapping.HeightOf(kv.Key, fp);
                int modelIndex = Array.IndexOf(BuildingNames, kv.Key);
                int buildingLevel = profile != null ? Mathf.Max(1, EmpireBuildingLevels.LevelOf(profile, kind)) : 1;
                int buildingTier = EmpireBuildingTierConfig.TierFor(kv.Key, buildingLevel);
                GameObject src = modelIndex < 0 ? null : modelIndex == 0 ? PickCastle(models, CastleStage, TriangleBudget(DeviceTiers.Current)) : (BakedHomeModels.PickByTier(models, kv.Key, buildingTier) ?? PickModel(models, kv.Key, TriangleBudget(DeviceTiers.Current)));      // P1344: production tier thresholds are config-driven
                GameObject extra = modelIndex < 0 ? PickExtraModel(models, kv.Key, profile != null ? Mathf.Max(1, EmpireBuildingLevels.LevelOf(profile, kind)) : 1) : null;      // CR-492: Academy / Storage / TrainingGrounds / Quarry stand as baked models when they exist, else their billboard
                if (src == null && extra == null) Debug.Log("[EMPIREWORLD] missing-piece building=" + kv.Key + " tier=" + buildingTier + " fallback=old-art");
                bool has3D = src != null || extra != null;
                float cameraDistance = Cam != null ? Vector3.Distance(Cam.transform.position, wp) : -1f;
                float lodDistance = HomeMode ? PilotCameraMath.MaxDistance - 2f : HomePerf.LodDistance;
                Debug.Log("[FR-370] " + kv.Key + " 3D=" + (has3D ? "yes" : "no") + " reason=" + (src != null ? "hero prefab" : extra != null ? "baked extra prefab" : tier == DeviceTier.Low ? "low-tier sprite policy" : "prefab missing") + " lodDistance=" + lodDistance + " cameraDistance=" + cameraDistance);
                Debug.Log("[FR-373] " + kv.Key + " 3D=" + (has3D ? "yes" : "no") + " prefab=" + (src != null ? src.name : extra != null ? extra.name : "none"));
                bool isCastle = kv.Key == "Castle";      // CR-409: the player's castle gets the real-time shadow budget first; the rest cast a soft blob quad on Mid
                bool casts = HomePerf.CastsRealShadow(tier, isCastle, isCastle ? 0 : nonCastle); if (!isCastle) nonCastle++;
                float heroScale = kv.Key == "Castle" ? EmpireWorld3DMapping.HomeCastleScale : EmpireWorld3DMapping.HomeHeroScale * (kv.Key == "Quarry" ? 0.72f : kv.Key == "Embassy" ? 0.82f : 1f);      // P2541: the Quarry and the Embassy (districts 228 px apart) are the two widest models: smaller so their footprints do not touch and a road shows between them
                float fitW = EmpireWorld3DMapping.FitWidth(g.ScenePx(g.Footprint(kv.Key, kv.Value)).width);
                Bounds bounds = src != null ? PlaceHomeModel(root, src, modelIndex, wp, casts, models, fitW, heroScale) : extra != null ? PlaceHomeExtraModel(root, extra, kv.Key, wp, casts, fitW, height, heroScale) : kv.Key == "Quarry" ? PlaceQuarryRockYard(root, wp, fitW, heroScale) : PlaceHomeBillboard(root, kv.Key, wp, height, fitW, heroScale);
                if (bounds.size == Vector3.zero) continue;      // no model and no art for this kind: nothing to stand
                _displayedRoofs[kv.Key] = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
                Debug.Log("[FR-380] roof key=" + kv.Key + " found=" + _displayedRoofs.ContainsKey(kv.Key) + " worldY=" + _displayedRoofs[kv.Key].y);
                if (src == null) RegisterBillboard(kv.Key, bounds);      // CR-479b: a billboard building gets its fraction life anchors
                HomePerfStats.Buildings++; if (casts && (src != null || extra != null)) HomePerfStats.ShadowCasters++;
                if (!(EmpireWorldPilot.RealGroundHome && casts)) AddBlobShadow(root, bounds, "ContactShadow", 0.78f);      // CR-1595: a real-time shadow caster needs no blob under it      // FR-419: one restrained contact shadow per footprint, never a cluster blob
                buildingShadowCount++;
                AddFoundationSkirt(root, bounds, kv.Key == "Castle" ? 1.5f : 1.35f);
                if (!_hasHomeBounds) { _homeBounds = bounds; _hasHomeBounds = true; } else _homeBounds.Encapsulate(bounds);
                builtBounds.Add(new KeyValuePair<string, Bounds>(kv.Key, bounds));
                var pick = new GameObject("Pick_" + kv.Key); pick.transform.SetParent(root, false);
                pick.transform.position = bounds.center; pick.transform.localScale = bounds.size;
                var box = pick.AddComponent<BoxCollider>(); box.size = Vector3.one;
                var tag = pick.AddComponent<HomeBuildingTag>(); tag.Kind = kind; tag.KindName = kv.Key; HomeTags.Add(tag);
                Debug.Log("[ALIGN] " + kv.Key + " heroScale=" + heroScale.ToString("0.###") + " tappable=true safeArea=Home");
            }
            LogHomeBuildingOverlaps(builtBounds, g, layout);
            Debug.Log($"[GROUND] buildings={HomePerfStats.Buildings} shadows={buildingShadowCount}");
            BuildHomeWalkers(root, g, layout);      // FR-371: use the existing CR-487 walker system
            EnsureHomeAmbientLoops();
            UsesRealModels = _models.Count > 0;
            RefreshHomeStats();
            if (_hasHomeBounds)
            {
                // CR-3D-HOME-LIVE / K-5: open on ALL the buildings (the 11 of the roster), not only the ones with a model: the camera aims at the middle of the placed set and backs off as far as the zoom range allows
                Bounds all = _homeBounds;
                Target = PilotCameraMath.ClampTarget(new Vector2(all.center.x, all.center.z));
                Distance = _zoomGoal = _dioramaCam ? Mathf.Clamp(Mathf.Max(all.size.x, all.size.z) * 0.95f + 9f, DioramaMinDistance, DioramaMaxDistance) : PilotCameraMath.ClampDistance(Mathf.Max(all.size.x, all.size.z) * 1.8f + 16f);
                ApplyCamera();
            }
        }

        private void EnsureHomeAmbientLoops()
        {
            // Build() creates the shared banner system before Home buildings, then hides
            // it for the legacy Home composition. Re-enable that existing animated cloth
            // and add the existing smoke particle loop; walkers were built above.
            Transform bannerRoot = transform.Find("Banners");
            if (bannerRoot != null) bannerRoot.gameObject.SetActive(false);      // P2598: the four pink flag markers broke the scale; the Home keeps them hidden
            if (Smoke == null) BuildSmoke();
            if (Torches.Count == 0) BuildTorches();
            if (_homeCastleGlow == null)
            {
                GameObject glow = new GameObject("CastleFocalGlow"); glow.transform.SetParent(transform, false); glow.transform.position = HomeScreenTargetToGround(_homeScreenSlots["Castle"]) + Vector3.up * 0.35f;
                _homeCastleGlow = glow.AddComponent<Light>(); _homeCastleGlow.type = LightType.Point; _homeCastleGlow.color = new Color(1f, 0.72f, 0.25f); _homeCastleGlow.intensity = 0.8f; _homeCastleGlow.range = 3.5f; _homeCastleGlow.shadows = LightShadows.None;
            }
            int ambientLoops = 1 + Mathf.Min(4, Banners.Count) + (Smoke != null ? 1 : 0) + Mathf.Min(4, Torches.Count);
            Debug.Log("[HOMEAMBIENT] count=" + ambientLoops + " walkers=" + HomeWalkerCount + " flags=" + Banners.Count + " smoke=" + (Smoke != null) + " torches=" + Torches.Count + " focal=Castle");
        }

        private Dictionary<string, Vector2> LoadHomeScreenSlots()
        {
            var slots = new Dictionary<string, Vector2>(EmpireWorld3DMapping.HomeScreenSlots); _homeSlotsFromOverride = false;
            EmpireWorldCameraAnchors.ApplyToScreenSlots(slots);
            string path = Path.Combine(Application.persistentDataPath, "home_screen_slots.json");
            if (!File.Exists(path)) return slots;
            try
            {
                var root = EmpireJson.Obj(EmpireJson.Parse(File.ReadAllText(path)));
                if (root == null) return slots;
                foreach (var kv in root) slots[kv.Key] = EmpireJson.Vec(kv.Value);
                _homeSlotsFromOverride = true;
            }
            catch (Exception e) { Debug.LogWarning("[FR-378] slot override ignored: " + e.Message); }
            return slots;
        }

        /// <summary>P2537: the pixel size the Home camera really renders at (its own pixel rect / render target). The slot table is in 1920 x 1080 scene px and was scaled by Screen.width / Screen.height: when the camera renders into a target of another size than the window (the capture harness, any render-texture view) every building landed at the wrong place (only 3 of 11 in the frame). On a plain window the two are equal.</summary>
        private float ViewW => Cam != null && Cam.pixelWidth > 0 ? Cam.pixelWidth : Screen.width;
        private float ViewH => Cam != null && Cam.pixelHeight > 0 ? Cam.pixelHeight : Screen.height;

        private Vector3 HomeScreenTargetToGround(Vector2 referencePx)
        {
            if (Cam == null) return EmpireWorld3DMapping.ScenePxToWorld(referencePx);
            Ray ray = Cam.ViewportPointToRay(new Vector3(referencePx.x / EmpireWorld3DMapping.SceneW, 1f - referencePx.y / EmpireWorld3DMapping.SceneH, 0f));      // P2537: a viewport ray (size independent), same result as the window-pixel ray on a plain window
            Plane ground = new Plane(Vector3.up, 0f);
            if (!ground.Raycast(ray, out float distance)) return EmpireWorld3DMapping.ScenePxToWorld(referencePx);
            Vector3 hit = ray.GetPoint(distance); hit.y = TerrainHeight(hit.x, hit.z); return hit;
        }

        private GameObject[] AddBakedHomeFallbacks(Transform root, GameObject[] models, DeviceTier tier)
        {
            if (tier == DeviceTier.Low) return models;
            var holder = new GameObject("HomeBakedModelSources"); holder.transform.SetParent(root, false);
            GameObject[] baked = BakedHomeModels.BuildTemplates(n => Resources.Load<GameObject>(BakedHomeModels.ResourceFolder + "/" + n), tier, holder.transform, out string[] missing);
            holder.SetActive(false);
            if (baked == null || baked.Length == 0) return models;
            var all = new List<GameObject>(models ?? new GameObject[0]);
            for (int i = 0; i < baked.Length; i++)
            {
                bool present = false;
                for (int j = 0; j < all.Count; j++) if (all[j] != null && all[j].name == baked[i].name) { present = true; break; }
                if (!present) all.Add(baked[i]);
            }
            return all.ToArray();
        }

        private Rect HomeScreenBounds(Bounds b)
        {
            if (Cam == null) return new Rect();
            Vector3[] corners = { new Vector3(b.min.x, b.min.y, b.min.z), new Vector3(b.min.x, b.min.y, b.max.z), new Vector3(b.min.x, b.max.y, b.min.z), new Vector3(b.min.x, b.max.y, b.max.z), new Vector3(b.max.x, b.min.y, b.min.z), new Vector3(b.max.x, b.min.y, b.max.z), new Vector3(b.max.x, b.max.y, b.min.z), new Vector3(b.max.x, b.max.y, b.max.z) };
            Vector3 first = Cam.WorldToScreenPoint(corners[0]); float xMin = first.x, xMax = first.x, yMin = first.y, yMax = first.y;
            for (int i = 1; i < corners.Length; i++) { Vector3 p = Cam.WorldToScreenPoint(corners[i]); xMin = Mathf.Min(xMin, p.x); xMax = Mathf.Max(xMax, p.x); yMin = Mathf.Min(yMin, p.y); yMax = Mathf.Max(yMax, p.y); }
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        private Rect HomeFootprintScreenBounds(Bounds b)
        {
            if (Cam == null) return new Rect();
            Vector3[] corners = { new Vector3(b.min.x, b.min.y, b.min.z), new Vector3(b.min.x, b.min.y, b.max.z), new Vector3(b.max.x, b.min.y, b.min.z), new Vector3(b.max.x, b.min.y, b.max.z) };
            Vector3 first = Cam.WorldToScreenPoint(corners[0]); float xMin = first.x, xMax = first.x, yMin = first.y, yMax = first.y;
            for (int i = 1; i < corners.Length; i++) { Vector3 p = Cam.WorldToScreenPoint(corners[i]); xMin = Mathf.Min(xMin, p.x); xMax = Mathf.Max(xMax, p.x); yMin = Mathf.Min(yMin, p.y); yMax = Mathf.Max(yMax, p.y); }
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        private static float OverlapPixels(Rect a, Rect b)
        {
            if (!a.Overlaps(b)) return 0f;
            return Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin) > Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin)
                ? Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin)
                : Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
        }

        private void LogHomeBuildingOverlaps(List<KeyValuePair<string, Bounds>> builtBounds, EmpireGrid grid, Dictionary<string, Vector2Int> layout)
        {
            int overlaps = 0;
            for (int i = 0; i < builtBounds.Count; i++) for (int j = i + 1; j < builtBounds.Count; j++)
            {
                Rect a = HomeFootprintScreenBounds(builtBounds[i].Value), b = HomeFootprintScreenBounds(builtBounds[j].Value);
                float overlapPx = OverlapPixels(a, b);
                if (overlapPx > 0f) { overlaps++; Debug.Log("[FR-383] building overlap " + builtBounds[i].Key + " x " + builtBounds[j].Key + " " + overlapPx + "px bounds=" + a + " / " + b); }
            }
            for (int i = 0; i < builtBounds.Count; i++)
            {
                string name = builtBounds[i].Key; Vector2Int slot = layout[name]; Vector2Int fp = grid.FootprintOf(name);
                Rect screen = HomeFootprintScreenBounds(builtBounds[i].Value); var overlapNames = new List<string>();
                for (int j = 0; j < builtBounds.Count; j++) if (j != i && screen.Overlaps(HomeFootprintScreenBounds(builtBounds[j].Value))) overlapNames.Add(builtBounds[j].Key);
                float applied = Mathf.Max(builtBounds[i].Value.size.x, builtBounds[i].Value.size.z) / Mathf.Max(0.01f, EmpireWorld3DMapping.FitWidth(grid.ScenePx(grid.Footprint(name, slot)).width));
                Debug.Log("[FR-377] " + name + " slotTiles=" + fp.x + "x" + fp.y + " screenBounds=" + screen + " overlapsWith=" + string.Join(",", overlapNames.ToArray()));
            }
            int plateOverlaps = 0, plateBuildingOverlaps = 0;
            var plates = new List<KeyValuePair<string, Rect>>();
            for (int i = 0; i < builtBounds.Count; i++)
            {
                string key = builtBounds[i].Key;
                Vector3 roof = _displayedRoofs[key]; Vector3 screen = Cam.WorldToScreenPoint(roof);
                Vector2 centre = new Vector2(screen.x, screen.y) * (1920f / Mathf.Max(1f, ViewW));
                Rect plate = new Rect(centre - HomeTagLook.PlateSize * 0.5f + Vector2.up * (HomeTagLook.PlateSize.y * 0.5f + 12f), HomeTagLook.PlateSize);
                plates.Add(new KeyValuePair<string, Rect>(key, plate));
                for (int j = 0; j < builtBounds.Count; j++)
                {
                    Rect building = HomeFootprintScreenBounds(builtBounds[j].Value);
                    if (plate.Overlaps(building)) { plateBuildingOverlaps++; Debug.Log("[FR-383] plate-building overlap " + key + " x " + builtBounds[j].Key + " " + OverlapPixels(plate, building) + "px plate=" + plate + " building=" + building); }
                }
            }
            for (int i = 0; i < plates.Count; i++) for (int j = i + 1; j < plates.Count; j++) if (plates[i].Value.Overlaps(plates[j].Value)) { plateOverlaps++; Debug.Log("[FR-383] plate overlap " + plates[i].Key + " x " + plates[j].Key + " " + OverlapPixels(plates[i].Value, plates[j].Value) + "px bounds=" + plates[i].Value + " / " + plates[j].Value); }
            Debug.Log("[FR-386] overlap building-building=" + overlaps + " plate-plate=" + plateOverlaps + " plate-building=" + plateBuildingOverlaps);
        }

        private const string TerrainKitRoot = "UI/EmpireTerrain3DV1/pieces/";

        private static Sprite HomeTerrainPiece(string piece) => EmpireSpriteLoader.Load(TerrainKitRoot + piece);

        private static Vector2 HomeTerrainWorldSize(Rect sceneRect)
        {
            Vector3 x0 = EmpireWorld3DMapping.ScenePxToWorld(new Vector2(sceneRect.xMin, sceneRect.center.y));
            Vector3 x1 = EmpireWorld3DMapping.ScenePxToWorld(new Vector2(sceneRect.xMax, sceneRect.center.y));
            Vector3 y0 = EmpireWorld3DMapping.ScenePxToWorld(new Vector2(sceneRect.center.x, sceneRect.yMin));
            Vector3 y1 = EmpireWorld3DMapping.ScenePxToWorld(new Vector2(sceneRect.center.x, sceneRect.yMax));
            return new Vector2(Mathf.Max(0.01f, Vector2.Distance(new Vector2(x0.x, x0.z), new Vector2(x1.x, x1.z))), Mathf.Max(0.01f, Vector2.Distance(new Vector2(y0.x, y0.z), new Vector2(y1.x, y1.z))));
        }

        private void BuildHomeTerrainKit(Transform root, EmpireGrid grid, Dictionary<string, Vector2Int> layout)
        {
            MyriadOfDragons.Diagnostics.RuntimeBreadcrumb.Mark("EmpireWorldHome.BuildHomeTerrainKit");
            ReportHomePathArtAvailability();
            int paths = 0, plots = 0, shadows = 0, terrainProps = 0, failed = 0;
            // The terrain kit is a ground layer only: all building transforms and HomeTags remain owned by BuildHomeBuildings.
            foreach (KeyValuePair<string, Vector2Int> kv in layout)
            {
                Rect footprint = grid.ScenePx(grid.Footprint(kv.Key, kv.Value));
                string size = footprint.width >= 260f || footprint.height >= 260f ? "L" : footprint.width >= 170f || footprint.height >= 170f ? "M" : "S";
                bool realGround = EmpireWorldPilot.RealGroundHome;      // CR-1595: on the real terrain the plinth is a faint plot (no skirt) and the painted black blob shadow is gone: the buildings cast real shadows (High) or a soft contact shadow (below)
                if (!realGround && !CreateHomeTerrainPiece(root, "Skirt_" + kv.Key, "ET_Skirt_" + size, ExpandTerrainRect(footprint, 26f, 20f), 0.01f)) failed++;
                if (CreateHomeTerrainPiece(root, "Plot_" + kv.Key, "ET_Plot_" + size, footprint, 0.015f, 0f, realGround ? 0.35f : 1f)) plots++; else failed++;
                Rect shadow = new Rect(footprint.xMin + footprint.width * 0.08f, footprint.yMax - Mathf.Max(34f, footprint.height * 0.24f), footprint.width * 0.84f, Mathf.Max(34f, footprint.height * 0.24f));
                if (realGround) continue;
                if (CreateHomeTerrainPiece(root, "Shadow_" + kv.Key, "ET_Shadow_" + size, shadow, 0.018f)) shadows++; else failed++;
            }

            // FR-421: the approved terrain kit supplies the readable outer zones; these
            // sit at the edge of the Home screen and never compete with building plates.
            if (!CreateHomeTerrainPiece(root, "EdgeCliffLeft", "ET_Edge_Cliff", new Rect(-80f, 180f, 230f, 720f), 0.02f)) failed++;
            if (!CreateHomeTerrainPiece(root, "EdgeCliffRight", "ET_Edge_Cliff", new Rect(1770f, 180f, 230f, 720f), 0.02f)) failed++;
            // P2598: EdgeBeach removed (the false-colour pass named it as the white streak)
            // P2598: EdgeTreeRing removed (the false-colour pass named it as the long diagonal hedge strip)
            // P2598: EdgeMist removed (the false-colour pass named it as the white streak)

            Vector2[] terrainPropPx = { new Vector2(120f, 180f), new Vector2(300f, 120f), new Vector2(720f, 105f), new Vector2(1200f, 110f), new Vector2(1620f, 125f), new Vector2(1810f, 240f), new Vector2(1810f, 650f), new Vector2(160f, 700f), new Vector2(470f, 920f), new Vector2(930f, 940f), new Vector2(1400f, 930f), new Vector2(1780f, 850f) };
            string[] terrainPropPieces = { "ET_Prop_Tree_1", "ET_Prop_Tree_2", "ET_Prop_Boulder_1", "ET_Prop_Bush_1", "ET_Prop_Tree_3", "ET_Prop_Boulder_2", "ET_Prop_Rocks", "ET_Prop_Bush_1", "ET_Prop_Tuft_1", "ET_Prop_Flower_1", "ET_Prop_Tuft_2", "ET_Prop_Pebbles" };
            for (int i = 0; i < terrainPropPx.Length; i++)
                if (CreateHomeTerrainPiece(root, "TerrainKitProp_" + i, terrainPropPieces[i], new Rect(terrainPropPx[i].x - 42f, terrainPropPx[i].y - 42f, 84f, 84f), 0.029f)) terrainProps++; else failed++;

            int props = 0, patches = 0, roadEdges = 0;
            BuildHomeMapLayout(root);      // P2509: the road network (a 72 px main road, 42 px branches), the water, the forest and cliff border and the filler props replace the stretched path sprites (the pink blobs) between the buildings
            paths += HomeMapRoadSegments;

            Vector2[] patchPx = { new Vector2(280f, 400f), new Vector2(620f, 380f), new Vector2(980f, 180f), new Vector2(1320f, 410f), new Vector2(1580f, 600f), new Vector2(900f, 820f), new Vector2(420f, 300f), new Vector2(1500f, 760f), new Vector2(740f, 760f), new Vector2(1180f, 760f), new Vector2(180f, 760f), new Vector2(1760f, 740f), new Vector2(260f, 180f), new Vector2(1660f, 260f), new Vector2(520f, 170f), new Vector2(1400f, 180f), new Vector2(80f, 500f), new Vector2(1840f, 500f) };
            string[] patchNames = { "patch_r0c0", "patch_r0c1", "patch_r0c3", "patch_r1c0", "patch_r2c1", "patch_r3c1", "patch_r0c0", "patch_r0c3", "patch_r1c0", "patch_r2c1", "patch_r3c1", "patch_r2c1", "patch_r0c3", "patch_r1c0", "patch_r0c1", "patch_r3c1", "patch_r0c0", "patch_r2c1" };
            for (int i = 0; i < patchPx.Length; i++) if (!EmpireWorldPilot.RealGroundHome && CreateHomeArtPiece(root, "GroundPatch_" + i, patchNames[i], new Rect(patchPx[i].x - 221f, patchPx[i].y - 221f, 442f, 442f), false)) patches++;
            Vector2[] propPx = { new Vector2(130f, 180f), new Vector2(330f, 115f), new Vector2(710f, 125f), new Vector2(1190f, 120f), new Vector2(1710f, 190f), new Vector2(160f, 500f), new Vector2(1760f, 520f), new Vector2(260f, 850f), new Vector2(620f, 930f), new Vector2(1180f, 930f), new Vector2(1690f, 830f), new Vector2(1840f, 350f), new Vector2(500f, 220f), new Vector2(700f, 240f), new Vector2(900f, 170f), new Vector2(1100f, 170f), new Vector2(1350f, 220f), new Vector2(1550f, 300f), new Vector2(300f, 700f), new Vector2(560f, 850f), new Vector2(1380f, 850f), new Vector2(1600f, 760f), new Vector2(1750f, 650f) };
            string[] propNames = { "prop_00_255x447", "prop_01_334x297", "prop_02_252x294", "prop_03_275x260", "prop_04_182x258", "prop_05_172x249", "prop_06_239x359", "prop_07_201x139", "prop_08_182x115", "prop_09_165x112", "prop_10_161x105", "prop_11_134x88", "prop_12_106x62", "prop_13_119x237", "prop_14_82x205", "prop_15_80x180", "prop_16_295x130", "prop_17_279x139", "prop_18_256x134", "prop_19_259x270", "prop_20_314x249", "prop_21_373x223", "prop_22_355x202" };
            int propsOnPlates = 0, propsRejectedOnPlates = 0;
            for (int i = 0; i < propPx.Length; i++)
            {
                float propSize = i < 6 ? 132f : 88f;
                Rect propRect = new Rect(propPx[i].x - propSize * 0.5f, propPx[i].y - propSize * 0.5f, propSize, propSize);
                if (HomeArtOverlapsPlate(propRect)) { propsRejectedOnPlates++; continue; }
                if (CreateHomeArtPiece(root, "HomeProp_" + i, propNames[i], propRect, true)) props++;
            }
            Debug.Log($"[GROUND] props={props} patches={patches} propsOnPlates={propsOnPlates} rejectedOnPlates={propsRejectedOnPlates} placed under plates={propsOnPlates} roadEdges={roadEdges}");
            Debug.Log("[HOMEART] paths=" + paths + " plots=" + plots + " shadows=" + shadows + " props=" + terrainProps + " failed=" + failed);
        }

        private bool HomeArtOverlapsPlate(Rect art)
        {
            foreach (KeyValuePair<string, Vector2> kv in _homeScreenSlots)
            {
                Rect plate = new Rect(kv.Value.x - HomeTagLook.PlateSize.x * 0.5f, kv.Value.y - HomeTagLook.PlateSize.y - 24f, HomeTagLook.PlateSize.x, HomeTagLook.PlateSize.y);
                if (art.Overlaps(plate)) return true;
            }
            return false;
        }

        private void CreateHomeRoadEdge(Transform root, string name, Vector2 centre, int side)
        {
            Vector2 d = _homeScreenSlots["Castle"] - centre; Vector2 n = d.sqrMagnitude > 0.01f ? new Vector2(-d.y, d.x).normalized * side * 28f : Vector2.right * side * 28f;
            CreateHomeTerrainPiece(root, name, "ET_Prop_Pebbles", new Rect(centre.x + n.x - 18f, centre.y + n.y - 12f, 36f, 24f), 0.029f);
        }

        private static Sprite HomeArtPiece(string name)
        {
            string path = "UI/HomeWorldArt/" + name;
            Sprite sprite = Resources.Load<Sprite>(path); if (sprite != null) return sprite;
            Texture2D texture = Resources.Load<Texture2D>(path); if (texture == null) { Debug.LogWarning("[GROUND] art missing " + name + " (no Sprite or Texture2D)"); return null; }
            return Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), Mathf.Max(1f, texture.width / 256f));
        }

        private bool CreateHomeArtPiece(Transform root, string name, string piece, Rect sceneRect, bool prop)
        {
            Sprite source = HomeArtPiece(piece); if (source == null) return false;
            Sprite sprite = source;
            if (prop && source.texture != null)
            {
                Rect crop = new Rect(source.rect.x, source.rect.y, source.rect.width, source.rect.height * 0.82f);
                sprite = Sprite.Create(source.texture, crop, new Vector2(0.5f, 0f), source.pixelsPerUnit, 0, SpriteMeshType.Tight);
            }
            Vector3 centre = EmpireWorld3DMapping.ScenePxToWorld(sceneRect.center);
            centre.y = TerrainHeight(centre.x, centre.z) + 0.06f;
            Vector2 size = HomeTerrainWorldSize(sceneRect);
            var go = new GameObject(name, typeof(SpriteRenderer)); go.transform.SetParent(root, false); go.transform.position = centre; go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            float fit = Mathf.Min(size.x / Mathf.Max(0.01f, sprite.bounds.size.x), size.y / Mathf.Max(0.01f, sprite.bounds.size.y)); go.transform.localScale = new Vector3(fit, fit, 1f);
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingOrder = prop ? 6 : 1; sr.color = prop ? Color.white : new Color(1f, 1f, 1f, 0.9f); go.layer = root.gameObject.layer;
            Debug.Log("[GROUND] art " + piece + " object=" + name + " sorting=" + sr.sortingOrder + " alpha=" + sr.color.a);
            return true;
        }

        private static Rect ExpandTerrainRect(Rect source, float x, float y) => new Rect(source.xMin - x, source.yMin - y, source.width + 2f * x, source.height + 2f * y);

        private static Vector2 RoadDoorPoint(EmpireGrid grid, string kind, Vector2Int anchor, Vector2 toward)
        {
            Vector2 centre = grid.FootprintCentre(kind, anchor); Vector2 direction = (toward - centre).normalized; Vector2 footprint = grid.ScenePx(grid.Footprint(kind, anchor)).size;
            float edge = Mathf.Max(24f, Mathf.Min(footprint.x, footprint.y) * 0.48f); return centre + direction * edge;
        }

        private Vector3 HomeScreenDoorPoint(string kind, Vector3 centre, Vector3 toward, EmpireGrid grid, IDictionary<string, Vector2Int> layout)
        {
            Vector3 direction = toward - centre; direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return centre;
            Vector2Int anchor = layout.ContainsKey(kind) ? layout[kind] : Vector2Int.zero;
            Vector2 footprint = grid.ScenePx(grid.Footprint(kind, anchor)).size;
            float edgePx = Mathf.Max(24f, Mathf.Min(footprint.x, footprint.y) * 0.48f);
            float edgeWorld = edgePx * EmpireWorld3DMapping.WorldPerPx;
            return centre + direction.normalized * edgeWorld;
        }

        private bool CreateHomeTerrainPiece(Transform root, string name, string piece, Rect sceneRect, float yOffset, float rotationDegrees = 0f, float alpha = 1f, bool stretchToRect = false)
        {
            Sprite sprite = HomeTerrainPiece(piece);
            if (sprite == null) { Debug.LogWarning("[EmpireHome] terrain kit piece missing: " + piece); return false; }
            Vector3 centre = EmpireWorld3DMapping.ScenePxToWorld(sceneRect.center);
            Vector3 c0 = EmpireWorld3DMapping.ScenePxToWorld(new Vector2(sceneRect.xMin, sceneRect.yMin));
            Vector3 c1 = EmpireWorld3DMapping.ScenePxToWorld(new Vector2(sceneRect.xMax, sceneRect.yMin));
            Vector3 c2 = EmpireWorld3DMapping.ScenePxToWorld(new Vector2(sceneRect.xMin, sceneRect.yMax));
            Vector3 c3 = EmpireWorld3DMapping.ScenePxToWorld(new Vector2(sceneRect.xMax, sceneRect.yMax));
            float top = Mathf.Max(TerrainHeight(c0.x, c0.z), TerrainHeight(c1.x, c1.z), TerrainHeight(c2.x, c2.z), TerrainHeight(c3.x, c3.z));
            centre.y = top + 0.055f + yOffset;
            Vector2 size = HomeTerrainWorldSize(sceneRect);
            var go = new GameObject(name, typeof(SpriteRenderer));
            go.transform.SetParent(root, false); go.transform.position = centre; go.transform.rotation = Quaternion.Euler(90f, rotationDegrees, 0f);
            Vector2 spriteSize = sprite.bounds.size;
            float fit = Mathf.Min(size.x / Mathf.Max(0.01f, spriteSize.x), size.y / Mathf.Max(0.01f, spriteSize.y));
            go.transform.localScale = stretchToRect ? new Vector3(size.x / Mathf.Max(0.01f, spriteSize.x), size.y / Mathf.Max(0.01f, spriteSize.y), 1f) : new Vector3(fit, fit, 1f);      // P2363: a road piece spans its whole route
            SpriteRenderer renderer = go.GetComponent<SpriteRenderer>(); renderer.sprite = sprite; renderer.sortingOrder = 20; renderer.color = new Color(1f, 1f, 1f, alpha);
            go.layer = root.gameObject.layer;
            Debug.Log("[FR-364] terrain piece " + piece + " at " + go.transform.position + " parent " + root.name + " layer " + go.layer + " active " + go.activeSelf);
            string materialName = renderer.sharedMaterial != null && renderer.sharedMaterial.shader != null ? renderer.sharedMaterial.shader.name : "null";
            Debug.Log("[FR-366] terrain piece " + piece + " bounds " + renderer.bounds + " rotation " + go.transform.eulerAngles + " scale " + go.transform.localScale + " material " + materialName + " alpha " + renderer.color.a);
            return true;
        }

        private bool CreateHomeTerrainPath(Transform root, string name, Vector3 a, Vector3 b, string piece)
        {
            Vector2 aPx = EmpireWorld3DMapping.WorldToScenePx(new Vector2(a.x, a.z));
            Vector2 bPx = EmpireWorld3DMapping.WorldToScenePx(new Vector2(b.x, b.z));
            Vector2 delta = bPx - aPx;
            if (delta.sqrMagnitude < 1f || HomeTerrainPiece(piece) == null) return false;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            Rect route = new Rect((aPx.x + bPx.x) * 0.5f - delta.magnitude * 0.5f, (aPx.y + bPx.y) * 0.5f - 42f, delta.magnitude, 84f);      // P2363: 84 px wide (was 68)
            CreateHomeTerrainPiece(root, name, piece, route, 0.021f, angle, 1f, true);
            return true;
        }

        private void CreateHomeRoadRibbon(Transform root, string name, Vector2 a, Vector2 b)
        {
            Vector2 d = b - a; float length = d.magnitude; if (length < 0.1f) return;
            Vector2 n = new Vector2(-d.y, d.x).normalized * 22f;
            Vector3 p0 = EmpireWorld3DMapping.ScenePxToWorld(a - n, 0.07f), p1 = EmpireWorld3DMapping.ScenePxToWorld(a + n, 0.07f), p2 = EmpireWorld3DMapping.ScenePxToWorld(b - n, 0.07f), p3 = EmpireWorld3DMapping.ScenePxToWorld(b + n, 0.07f);
            var mesh = new Mesh { name = name + "_RoadRibbon", vertices = new[] { p0, p1, p2, p3 }, uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one }, triangles = new[] { 0, 2, 1, 1, 2, 3 } }; mesh.RecalculateBounds(); _owned.Add(mesh);
            var go = new GameObject(name); go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = RoadMaterial(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; go.layer = root.gameObject.layer;
            CreateHomeRoadCap(root, name + "_Start", a);
            CreateHomeRoadCap(root, name + "_End", b);
        }

        private void CreateHomeRoadCap(Transform root, string name, Vector3 centre)
        {
            const int segments = 12; float radius = 22f * EmpireWorld3DMapping.WorldPerPx;
            Vector3[] vertices = new Vector3[segments + 1]; int[] triangles = new int[segments * 3]; vertices[0] = centre;
            float y = TerrainHeight(centre.x, centre.z) + 0.071f; vertices[0].y = y;
            for (int i = 0; i < segments; i++) { float a = i * Mathf.PI * 2f / segments; vertices[i + 1] = new Vector3(centre.x + Mathf.Cos(a) * radius, y, centre.z + Mathf.Sin(a) * radius); int t = i * 3; triangles[t] = 0; triangles[t + 1] = i + 1; triangles[t + 2] = i == segments - 1 ? 1 : i + 2; }
            var mesh = new Mesh { name = name + "_RoadCap", vertices = vertices, triangles = triangles }; mesh.RecalculateNormals(); mesh.RecalculateBounds(); _owned.Add(mesh);
            var go = new GameObject(name); go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = RoadMaterial(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; go.layer = root.gameObject.layer;
        }

        private void CreateHomeRoadRibbonWorld(Transform root, string name, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a; d.y = 0f; float length = d.magnitude; if (length < 0.1f) return;
            Vector3 n = Vector3.Cross(Vector3.up, d.normalized) * (22f * EmpireWorld3DMapping.WorldPerPx);
            Vector3 p0 = a - n; Vector3 p1 = a + n; Vector3 p2 = b - n; Vector3 p3 = b + n;
            float y = Mathf.Max(TerrainHeight(p0.x, p0.z), TerrainHeight(p1.x, p1.z), TerrainHeight(p2.x, p2.z), TerrainHeight(p3.x, p3.z)) + 0.07f;
            p0.y = p1.y = p2.y = p3.y = y;
            var mesh = new Mesh { name = name + "_RoadRibbon" };
            mesh.vertices = new[] { p0, p1, p2, p3 }; mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one }; mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 }; mesh.RecalculateBounds(); _owned.Add(mesh);
            var go = new GameObject(name); go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = RoadMaterial(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; go.layer = root.gameObject.layer;
        }

        private Material _roadMaterial;
        private Material RoadMaterial()
        {
            if (_roadMaterial != null) return _roadMaterial;
            // The approved HomeWorldArt package has no path sprite; keep the existing
            // continuous ribbon fallback, but use a readable cobble/dirt tone.
            _roadMaterial = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard")) { color = new Color(0.42f, 0.29f, 0.16f, 0.98f) }; _owned.Add(_roadMaterial); return _roadMaterial;
        }

        private void ReportHomePathArtAvailability()
        {
            if (HomeTerrainPiece("ET_Path_Straight") == null)
                Debug.LogWarning("[HOMEART] missing terrain-kit path ET_Path_Straight; no procedural road fallback is enabled");
        }

        // ------------------------------------------------------------------ CR-409: the performance budget
        private sealed class HomeLodSlot { public GameObject Hero, Lod1; public Vector3 Centre; public int HeroTris, LodTris; public bool OnLod; }
        private readonly List<HomeLodSlot> _homeLods = new List<HomeLodSlot>();
        private Mesh _blobMesh; private Material _blobMat; private Mesh _skirtMesh; private Material _skirtMat;
        private readonly List<Transform> _homeBillboards = new List<Transform>();      // K-5: painted-building quads: they face the camera yaw, so a pan or orbit never skews them
        private Bounds _homeBounds; private bool _hasHomeBounds;      // K-5: the span of ALL placed buildings (the models list holds only the three with a 3D model)

        /// <summary>A soft dark ellipse on the ground under a building that does not cast a real-time shadow (one cached mesh and material for all of them).</summary>
        private void AddBlobShadow(Transform root, Bounds b, string name = "BlobShadow", float spreadScale = 1f)
        {
            if (_blobMesh == null)
            {
                _blobMesh = new Mesh { name = "HomeBlobShadow" }; _owned.Add(_blobMesh);
                _blobMesh.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f) };
                _blobMesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) }; _blobMesh.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 }; _blobMesh.RecalculateBounds();
                Texture2D dot = SoftDot(64); _owned.Add(dot);
                _blobMat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard")) { mainTexture = dot, color = new Color(0f, 0f, 0f, EmpireWorldPilot.RealGroundHome ? 0.11f : 0.20f) }; _owned.Add(_blobMat);      // CR-1595: softer on the real terrain
            }
            var go = new GameObject(name); go.transform.SetParent(root, false);
            go.transform.position = new Vector3(b.center.x, TerrainHeight(b.center.x, b.center.z) + 0.012f, b.center.z);
            float w = Mathf.Max(b.size.x, b.size.z) * 0.92f * spreadScale; go.transform.localScale = new Vector3(w, 1f, w * 0.46f);
            go.AddComponent<MeshFilter>().sharedMesh = _blobMesh; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = _blobMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            if (_shadowLogIds.Add(name)) Debug.Log("[SHADOW] id=" + name + " screen=Home");
        }

        /// <summary>FR-GUILD-1: a procedural, ground-coloured skirt makes every footprint fade into the existing terrain.</summary>
        private void AddFoundationSkirt(Transform root, Bounds b, float spreadScale)
        {
            if (_skirtMesh == null)
            {
                _skirtMesh = new Mesh { name = "HomeFoundationSkirt" }; _owned.Add(_skirtMesh);
                _skirtMesh.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f) };
                _skirtMesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) }; _skirtMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 }; _skirtMesh.RecalculateBounds();
                Texture2D skirt = new Texture2D(96, 96, TextureFormat.RGBA32, false); _owned.Add(skirt);
                Color[] pixels = new Color[96 * 96];
                for (int y = 0; y < 96; y++) for (int x = 0; x < 96; x++)
                {
                    float dx = (x - 47.5f) / 47.5f, dy = (y - 47.5f) / 47.5f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    float noise = 0.72f + 0.28f * Mathf.Sin(x * 1.71f + y * 0.83f) * Mathf.Sin(y * 1.19f - x * 0.37f);
                    float edge = Mathf.Clamp01((1.02f - r) / 0.30f);
                    Color baseColor = new Color(0.30f, 0.34f, 0.22f, 1f);
                    pixels[y * 96 + x] = new Color(baseColor.r, baseColor.g, baseColor.b, edge * edge * noise * 0.18f);
                }
                skirt.SetPixels(pixels); skirt.Apply(false, true);
                _skirtMat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard")) { mainTexture = skirt, color = Color.white }; _owned.Add(_skirtMat);
            }
            var go = new GameObject("FoundationSkirt"); go.transform.SetParent(root, false);
            go.transform.position = new Vector3(b.center.x, TerrainHeight(b.center.x, b.center.z) + 0.018f, b.center.z);
            float w = Mathf.Max(b.size.x, b.size.z) * 0.60f * spreadScale; go.transform.localScale = new Vector3(w, 1f, w * 0.55f);
            go.AddComponent<MeshFilter>().sharedMesh = _skirtMesh; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = _skirtMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        /// <summary>The overlay counters: triangles of the building meshes drawn now (hero or lod1 per building, 2 for a billboard) and the real-time shadow casters. Recomputed only when a LOD flips.</summary>
        private void RefreshHomeStats()
        {
            int tris = 0, lod1 = 0;
            foreach (HomeLodSlot s in _homeLods) { tris += s.OnLod ? s.LodTris : s.HeroTris; if (s.OnLod) lod1++; }
            tris += LitQuads.Count * 2;
            HomePerfStats.Triangles = tris; HomePerfStats.Lod1 = lod1;
        }

        /// <summary>Swap each building between its hero and _lod1 model by camera distance (no allocation: plain distance compares).</summary>
        private void ApplyHomeLod()
        {
            if (Cam == null) return;
            if (_dioramaCam)
            {
                // K-5: on the diorama a building NEVER swaps to its flat far sprite (that swap, by camera distance, was a building changing shape and scale while the player panned); the camera-facing painted buildings turn with the view
                for (int i = 0; i < _homeLods.Count; i++) { HomeLodSlot ls = _homeLods[i]; if (ls.OnLod) { ls.OnLod = false; if (ls.Hero != null) ls.Hero.SetActive(true); if (ls.Lod1 != null) ls.Lod1.SetActive(false); } }
                Quaternion face = Quaternion.Euler(0f, ViewYaw, 0f);
                for (int i = 0; i < _homeBillboards.Count; i++) if (_homeBillboards[i] != null) _homeBillboards[i].rotation = face;
                return;
            }
            if (_homeLods.Count == 0) return;
            bool changed = false; Vector3 cam = Cam.transform.position;
            for (int i = 0; i < _homeLods.Count; i++)
            {
                HomeLodSlot s = _homeLods[i]; if (s.Lod1 == null) continue;
                float cameraDistance = (cam - s.Centre).magnitude;
                float homeLodDistance = HomeMode ? PilotCameraMath.MaxDistance - 2f : HomePerf.LodDistance;
                bool want = s.OnLod ? cameraDistance > homeLodDistance - HomePerf.LodHysteresis : cameraDistance > homeLodDistance + HomePerf.LodHysteresis;
                if (want == s.OnLod) continue;
                s.OnLod = want; s.Hero.SetActive(!want); s.Lod1.SetActive(want); changed = true;
            }
            if (changed) RefreshHomeStats();
        }

        private Bounds PlaceHomeModel(Transform root, GameObject src, int k, Vector3 wp, bool castsShadow, GameObject[] models, float fitWidth = 0f, float heroScale = 1f)
        {
            bool clean = IsCleanModel(src.name);
            GameObject b = Instantiate(src, root); b.name = BuildingNames[k];
            b.transform.rotation = clean ? Quaternion.Euler(CleanModelPitchDegrees, CleanModelYawDegrees, 0f) : Quaternion.Euler(0f, BuildingYawDegrees, 0f);
            var renderers = b.GetComponentsInChildren<MeshRenderer>(true);
            Bounds bb = BoundsOf(renderers);
            b.transform.localScale *= k == 0 ? CastleStages.WidthOf(CastleStage) / Mathf.Max(0.001f, Mathf.Max(bb.size.x, bb.size.z)) : ModelHeights[k] / Mathf.Max(0.001f, bb.size.y);      // CR-418: the castle grows by stage (width); CR-413: multiply, the dequantised hero carries its own node scale (1/16384)
            bb = BoundsOf(renderers);
            float modelW = Mathf.Max(bb.size.x, bb.size.z);
            if (fitWidth > 0f && modelW > fitWidth) { b.transform.localScale *= fitWidth / modelW; bb = BoundsOf(renderers); }      // CR-486
            b.transform.localScale *= heroScale; bb = BoundsOf(renderers);
            b.transform.position += new Vector3(wp.x - bb.center.x, wp.y - bb.min.y, wp.z - bb.center.z);
            foreach (MeshRenderer r in renderers)
            {
                MeshFilter mf = r.GetComponent<MeshFilter>(); Bounds lb = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds : new Bounds();
                float y0 = lb.min.y, hh = Mathf.Max(0.0001f, lb.size.y);
                Material mat = clean ? WithTextureTransform(BuildingMaterial(FirstTexture(r.sharedMaterial), 100000f, 100001f, 100002f), r.sharedMaterial) : BuildingMaterial(FirstTexture(r.sharedMaterial), y0 + hh * 0.80f, y0 + hh * 0.93f, y0 + hh * TipCutFraction[k]);
                BuildingMaterials.Add(mat); r.sharedMaterial = mat; r.shadowCastingMode = castsShadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = true;
            }
            bb = BoundsOf(renderers);
            Buildings.Add(b.transform);
            _models.Add(new ModelInfo { Root = b.transform, Renderers = renderers, Bounds = bb, CutWorldY = clean ? bb.max.y + 100f : bb.min.y + bb.size.y * TipCutFraction[k], Index = k, Clean = clean });

            // CR-418: no LOD1 models. Beyond the LOD distance the hero gives way to the flat sprite: the castle's stage impostor, any other building's painted BuildingsV2 art
            var slot = new HomeLodSlot { Hero = b, Centre = bb.center, HeroTris = TriangleCount(b) };
            slot.Lod1 = MakeFarSprite(root, k, bb, castsShadow); slot.LodTris = slot.Lod1 != null ? 2 : 0;
            _homeLods.Add(slot);
            return bb;
        }

        /// <summary>CR-492: the baked model of one of the newer buildings (<see cref="HomeModelCatalog.ExtraKinds"/>) for its level, or null (the Home then stands the painted billboard, as before).</summary>
        private static GameObject PickExtraModel(GameObject[] models, string kind, int level)
        {
            if (models == null || Array.IndexOf(HomeModelCatalog.ExtraKinds, kind) < 0) return null;
            var by = new Dictionary<string, GameObject>(); foreach (GameObject m in models) if (m != null && !by.ContainsKey(m.name)) by[m.name] = m;
            string name = HomeModelCatalog.BakedNameFor(kind, level, n => by.ContainsKey(BakedHomeModels.CanonicalName(n)));
            return name != null ? by[BakedHomeModels.CanonicalName(name)] : null;
        }

        /// <summary>CR-492: a newer building as a baked model: the footprint rules of the billboard (height from the kind, never wider than the pad), clean-model material, standing on the ground at <paramref name="wp"/>. It is not one of the pilot's three indexed models (no spire, no model life anchors: it registers as a billboard building, so its fraction anchors apply).</summary>
        private Bounds PlaceHomeExtraModel(Transform root, GameObject src, string kind, Vector3 wp, bool castsShadow, float fitWidth, float height, float heroScale)
        {
            GameObject b = Instantiate(src, root); b.name = kind;
            b.transform.rotation = Quaternion.Euler(CleanModelPitchDegrees, CleanModelYawDegrees, 0f);
            var renderers = b.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length == 0) { DestroyImmediate(b); return new Bounds(); }
            Bounds bb = BoundsOf(renderers);
            b.transform.localScale *= height / Mathf.Max(0.001f, bb.size.y);
            bb = BoundsOf(renderers);
            float modelW = Mathf.Max(bb.size.x, bb.size.z);
            if (fitWidth > 0f && modelW > fitWidth) { b.transform.localScale *= fitWidth / modelW; bb = BoundsOf(renderers); }
            b.transform.localScale *= heroScale; bb = BoundsOf(renderers);
            b.transform.position += new Vector3(wp.x - bb.center.x, wp.y - bb.min.y, wp.z - bb.center.z);
            foreach (MeshRenderer r in renderers)
            {
                Material source = r.sharedMaterial;
                Material mat = WithTextureTransform(BuildingMaterial(FirstTexture(source), 100000f, 100001f, 100002f), source);
                ApplyExtraBuildingTone(mat, kind);
                BuildingMaterials.Add(mat); r.sharedMaterial = mat; r.shadowCastingMode = castsShadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = true;
            }
            bb = BoundsOf(renderers);
            Buildings.Add(b.transform);
            return bb;
        }

        /// <summary>The far stand-in of a Home building: a camera-facing, unlit sprite quad standing on the hero's footprint (hidden until the camera is past the LOD distance). Null when there is no art for it.</summary>
        private GameObject MakeFarSprite(Transform root, int k, Bounds hero, bool unused)
        {
            string path = k == 0 ? CastleStages.ImpostorPath(CastleStage, CastleStages.Team.Own) : "UI/Empire/BuildingsV2/" + BuildingNames[k];
            Texture2D tex = Resources.Load<Texture2D>(path);
            if (tex == null) return null;
            float footprint = Mathf.Max(hero.size.x, hero.size.z);
            float h = hero.size.y * Mathf.Cos(PilotCameraMath.PitchDegrees * Mathf.Deg2Rad) + footprint * 0.7f * Mathf.Sin(PilotCameraMath.PitchDegrees * Mathf.Deg2Rad);      // the hero's height as the game camera projects it
            float w = h * tex.width / Mathf.Max(1, tex.height);
            Mesh quad = LitQuadMesh(w, h); _owned.Add(quad);
            var mat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard")) { mainTexture = tex }; _owned.Add(mat);
            var go = new GameObject(BuildingNames[k] + "_far"); go.transform.SetParent(root, false);
            go.transform.rotation = Quaternion.Euler(0f, PilotCameraMath.YawDegrees, 0f);
            go.transform.position = new Vector3(hero.center.x, hero.min.y, hero.center.z);
            go.AddComponent<MeshFilter>().sharedMesh = quad; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            go.SetActive(false);
            return go;
        }

        private static Bounds BoundsOf(MeshRenderer[] renderers)
        {
            var bb = new Bounds(); bool first = true;
            foreach (MeshRenderer r in renderers) { if (first) { bb = r.bounds; first = false; } else bb.Encapsulate(r.bounds); }
            return bb;
        }

        /// <summary>Keep the newer baked Home buildings readable when a source material has no usable texture.</summary>
        private static void ApplyExtraBuildingTone(Material mat, string kind)
        {
            if (mat == null) return;
            Color tone = kind == "Quarry" ? new Color(0.88f, 0.91f, 0.96f, 1f) : kind == "Storage" ? new Color(0.96f, 0.88f, 0.72f, 1f) : Color.white;
            if (mat.HasProperty("_Tint")) mat.SetColor("_Tint", tone);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tone);
            mat.color = tone;
        }

        /// <summary>A building with no model yet: its painted art (UI/Empire/BuildingsV2/&lt;Kind&gt;) on a camera-facing lit quad. Returns an empty bounds when the art is missing.</summary>
        private Bounds PlaceHomeBillboard(Transform root, string kind, Vector3 wp, float height, float fitWidth = 0f, float heroScale = 1f)
        {
            Shader sh = Shader.Find("MyriadOfDragons/PilotLitSprite");
            Texture2D tex = Resources.Load<Texture2D>("UI/Empire/BuildingsV2/" + kind);
            if (sh == null || !sh.isSupported || tex == null) return new Bounds();
            Color32[] px = ReadPixels(tex, NormalMapMaxSide, out int w, out int h);
            var nm = new Texture2D(w, h, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "HomeNormal_" + kind };
            nm.SetPixels32(NormalsFromLuminance(px, w, h, 3.0f)); nm.Apply(); _owned.Add(nm); _litNormals.Add(nm);
            var mat = new Material(sh) { mainTexture = tex }; mat.SetTexture("_NormalTex", nm); ConfigureBillboardMaterial(mat, kind); _owned.Add(mat); _litMaterials.Add(mat);
            float ww = height * tex.width / tex.height;
            if (fitWidth > 0f && ww > fitWidth) { height *= fitWidth / ww; ww = fitWidth; }      // CR-486
            height *= heroScale; ww *= heroScale;
            Mesh quad = LitQuadMesh(ww, height); _owned.Add(quad);
            var go = new GameObject("Home_" + kind); go.transform.SetParent(root, false);
            go.transform.rotation = Quaternion.Euler(0f, PilotCameraMath.YawDegrees, 0f); go.transform.position = wp + Vector3.up * (height * 0.5f);
            go.AddComponent<MeshFilter>().sharedMesh = quad; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            Buildings.Add(go.transform); LitQuads.Add(go.transform); _homeBillboards.Add(go.transform);
            return new Bounds(new Vector3(wp.x, wp.y + height * 0.5f, wp.z), new Vector3(ww, height, Mathf.Max(1.2f, ww * 0.4f)));
        }

        private Bounds PlaceQuarryRockYard(Transform root, Vector3 wp, float fitWidth, float heroScale)
        {
            Bounds combined = new Bounds(wp, Vector3.zero); bool hasRock = false;
            string[] rocks = { "rock_1", "rock_2", "rock_3" };
            for (int i = 0; i < rocks.Length; i++)
            {
                GameObject source = Resources.Load<GameObject>("Baked3D/" + rocks[i]); if (source == null) continue;
                GameObject rock = Instantiate(source, root); rock.name = "QuarryRock_" + i; rock.transform.position = wp + new Vector3((i - 1) * 0.45f, 0f, (i % 2) * 0.28f);
                rock.transform.localScale *= fitWidth * heroScale / Mathf.Max(0.01f, BoundsOf(rock.GetComponentsInChildren<MeshRenderer>(true)).size.x * 2.6f);
                BakedHomeModels.ApplyHomeMaterials(rock, Shader.Find(BakedHomeModels.HomeShaderName));
                Bounds rb = BoundsOf(rock.GetComponentsInChildren<MeshRenderer>(true)); if (!hasRock) { combined = rb; hasRock = true; } else combined.Encapsulate(rb);
            }
            return hasRock ? combined : PlaceHomeBillboard(root, "Quarry", wp, 2.6f, fitWidth, heroScale);
        }

        private static void ConfigureBillboardMaterial(Material mat, string kind)
        {
            if (mat == null) return;
            Color tint = kind == "Quarry" ? new Color(0.72f, 0.75f, 0.78f, 1f)
                : kind == "Embassy" ? new Color(0.78f, 0.76f, 0.70f, 1f)
                : kind == "Storage" ? new Color(0.84f, 0.80f, 0.72f, 1f)
                : kind == "Prison" ? new Color(0.86f, 0.86f, 0.86f, 1f)
                : Color.white;
            if (mat.HasProperty("_Tint")) mat.SetColor("_Tint", tint);
            if (mat.HasProperty("_Base")) mat.SetFloat("_Base", 0.28f);
            if (mat.HasProperty("_NormalScale")) mat.SetFloat("_NormalScale", 0.85f);
            if (mat.HasProperty("_WindowGlow")) mat.SetFloat("_WindowGlow", 0f);
        }

        // ------------------------------------------------------------------ taps (a short press that did not drag, not over the Home chrome)
        /// <summary>The building under a screen point, by a ray against the pick boxes (the Home's tap hit-areas, replaced).</summary>
        public bool TryPickBuilding(Vector2 screenPos, out EmpireBuildingKind kind)
        {
            kind = default;
            if (Cam == null) return false;
            Physics.SyncTransforms();
            if (!Physics.Raycast(Cam.ScreenPointToRay(screenPos), out RaycastHit hit, 500f)) return false;
            HomeBuildingTag tag = hit.collider != null ? hit.collider.GetComponentInParent<HomeBuildingTag>() : null;
            if (tag == null) return false;
            kind = tag.Kind; return true;
        }

        /// <summary>A completed tap: forwards to the Home's own building route (EmpirePresenter.OnLivingBuildingTapped, which opens EmpireBuildingDetail).</summary>
        public bool TapAt(Vector2 screenPos)
        {
            if (!HomeMode || !TryPickBuilding(screenPos, out EmpireBuildingKind kind)) return false;
            bool doubleTap = _lastBuildingTapKind.HasValue && _lastBuildingTapKind.Value == kind && Time.unscaledTime - _lastBuildingTapTime <= 0.32f;
            _lastBuildingTapKind = kind; _lastBuildingTapTime = Time.unscaledTime;
            _selectedTagKind = kind;
            if (doubleTap) GlideHomeToBuilding(kind);
            PunchBuilding(kind, TapHopMetres);
            OnHomeBuildingTapped?.Invoke(kind); return true;
        }

        public void GlideHomeToBuilding(EmpireBuildingKind kind)
        {
            string key = kind.ToString();
            Vector2 px = _homeScreenSlots != null && _homeScreenSlots.TryGetValue(key, out Vector2 configured) ? configured : EmpireWorld3DMapping.HomeScreenSlots[key];
            if (Cam != null) { Vector3 world = EmpireWorld3DMapping.ScenePxToWorld(px); GlideHomeTo(new Vector2(world.x, world.z)); }
        }

        public void RecenterHomeOnCastle() => GlideHomeToBuilding(EmpireBuildingKind.Castle);

        /// <summary>CR-532: how high a tapped building hops (world units; the Home buildings are 3 to 9 units tall) and a finished project's bigger hop.</summary>
        public const float TapHopMetres = 0.22f, CompleteHopMetres = 0.55f;

        /// <summary>CR-532: the hop of the 3D model that stands on the pick box of <paramref name="kind"/> (the model nearest to it); nothing under Reduced Motion or when the kind is not placed.</summary>
        public void PunchBuilding(EmpireBuildingKind kind, float lift)
        {
            foreach (HomeBuildingTag tag in HomeTags)
            {
                if (tag == null || tag.Kind != kind) continue;
                Transform best = null; float bestD = float.MaxValue;
                foreach (ModelInfo m in _models)
                {
                    if (m.Root == null) continue;
                    float d = (m.Bounds.center - tag.transform.position).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = m.Root; }
                }
                if (best != null && bestD < 4f) EmpireBuildingPunch.Play(best, lift);
                return;
            }
        }

        /// <summary>CR-476 (dev routes): taps the first building by projecting its body to the screen and going through <see cref="TapAt"/>, the real ray pick. False when there is none.</summary>
        public bool TapFirstBuildingForTests()
        {
            if (!HomeMode || Cam == null) return false;
            foreach (HomeBuildingTag t in HomeTags)
            {
                if (t == null) continue;
                Vector3 sp = Cam.WorldToScreenPoint(t.transform.position);
                if (sp.z > 0f && TapAt(new Vector2(sp.x, sp.y))) return true;
            }
            return false;
        }

        /// <summary>CR-476 (dev routes): presses the first bubble that is showing (the button's own click). False when no bubble is up.</summary>
        public bool TapFirstBubbleForTests()
        {
            foreach (HomeBubble b in _homeBubbles)
            {
                if (b.Root == null || !b.Root.activeSelf) continue;
                b.Root.GetComponent<Button>().onClick.Invoke(); return true;
            }
            return false;
        }

        private static bool PointerOverUi()
        {
            if (EventSystem.current == null) return false;
            return Input.touchCount > 0 ? EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId) : EventSystem.current.IsPointerOverGameObject();
        }

        private void HomePress(Vector2 pos, bool overUi) { _pressPos = pos; _pressOverUi = overUi; _pressTracked = true; }
        /// <summary>CR-482: true while a page (Shop, Cards, a building detail, a battle) covers the Home: a tap then never reaches the building pick, even where the page has no raycast graphic under the finger.</summary>
        public static System.Func<bool> PageOpenGuard;
        public static bool TapBlockedByPage(bool pageOpen, bool pointerOverUi) => pageOpen || pointerOverUi;
        private void HomeRelease(Vector2 pos) { bool page = (PageOpenGuard != null && PageOpenGuard()) || HomeInputGate.Shared.IsClosed; if (_pressTracked && !TapBlockedByPage(page, _pressOverUi) && (pos - _pressPos).magnitude <= TapMovePx) { if (!TryTapEncounter(pos)) TapAt(pos); } _pressTracked = false; }

        // ------------------------------------------------------------------ level tags: an icon-free number label projected to the screen, no plate behind it
        private void BuildHomeTags()
        {
            EmpireCollectEvents.CollectedEvent -= OnEmpireCollected;
            EmpireCollectEvents.CollectedEvent += OnEmpireCollected;
            _lastMarkerKinds.Clear();
            _lastPlateShown.Clear();
            var go = new GameObject("HomeTags", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)); go.transform.SetParent(transform, false);
            Hud = go.GetComponent<Canvas>(); Hud.renderMode = RenderMode.ScreenSpaceCamera; Hud.worldCamera = Cam; Hud.planeDistance = 1f; Hud.sortingOrder = 5;
            var sc = go.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 0.5f;
            PlayerProfile profile = SaveManager.SaveData;
            BuildHomeWeather(go.transform, profile);      // CR-475: snow (or rain) over the 3D Home, under the tags
            foreach (HomeBuildingTag t in HomeTags)
            {
                int level = profile != null ? EmpireBuildingLevels.LevelOf(profile, t.Kind) : 1;
                Text label = HudText(go.transform, "Tag_" + t.KindName, HomeTagLook.Text(t.Kind, level), HomeTagLook.FontSize, TextAnchor.MiddleCenter, new Vector2(0f, 0f), Vector2.zero, HomeTagLook.PlateSize);
                label.raycastTarget = false; label.rectTransform.pivot = new Vector2(0.5f, 0.5f);      // K-5: HudText pivots at (0,0): the plate hung to the RIGHT of its building and the text was not centred on it; now both centre on the point
                // CR-455: the tag stands on the existing building plate (EmpireStatesKit ES_BuildingPlate) with the Badge_Level medallion at its left end; the text keeps its own dark outline, so it reads on any ground
                float preferredWidth = Mathf.Max(120f, label.preferredWidth);
                Vector2 plateSize = new Vector2(Mathf.Clamp(preferredWidth + 32f, 120f, 420f), 44f); _homePlateSizes[label] = plateSize;
                var plate = new GameObject("Plate_" + t.KindName, typeof(RectTransform), typeof(Image)); plate.transform.SetParent(go.transform, false); plate.transform.SetSiblingIndex(label.transform.GetSiblingIndex());      // CR-482: a sibling BEFORE the text: as a child it drew over the name and the plates looked empty
                var pr = (RectTransform)plate.transform; pr.anchorMin = label.rectTransform.anchorMin; pr.anchorMax = label.rectTransform.anchorMax; pr.pivot = label.rectTransform.pivot; pr.sizeDelta = plateSize;      // FR-387: measured width keeps the full name visible
                _homePlates[label] = pr; Image pim = plate.GetComponent<Image>(); pim.sprite = Resources.Load<Sprite>(HomeTagLook.PlateResource) ?? ArcaneUiSprites.Disc(); pim.color = Color.white; pim.raycastTarget = false; pim.type = Image.Type.Simple;
                label.rectTransform.sizeDelta = new Vector2(Mathf.Max(80f, plateSize.x - 16f), 38f); label.alignment = TextAnchor.MiddleCenter; label.lineSpacing = 0.9f;
                label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate;      // CR-507: fitted, never wider than the plate
                label.resizeTextForBestFit = true; label.resizeTextMinSize = 20; label.resizeTextMaxSize = Mathf.Max(20, HomeTagLook.FontSize);      // FR-419: readable fitted names in the compact plate
                label.color = HomeTagLook.TextColour;
                var tagOutline = label.gameObject.AddComponent<Outline>(); tagOutline.effectColor = new Color(0f, 0f, 0f, 0.9f); tagOutline.effectDistance = new Vector2(2f, -2f);
                Vector3 roof = _displayedRoofs.TryGetValue(t.KindName, out Vector3 displayedRoof) ? displayedRoof : t.transform.position + Vector3.up * (t.transform.localScale.y * 0.5f);
                Vector3 top = roof + Vector3.up * 0.45f;
                _homeLabels.Add(new KeyValuePair<Text, Vector3>(label, top)); _homeRoofs[label] = roof;
                var stem = new GameObject("Stem_" + t.KindName, typeof(RectTransform), typeof(Image)); stem.transform.SetParent(go.transform, false); stem.transform.SetSiblingIndex(plate.transform.GetSiblingIndex());
                var sr = (RectTransform)stem.transform; sr.anchorMin = sr.anchorMax = Vector2.zero; sr.pivot = new Vector2(0.5f, 0f);
                Image sim = stem.GetComponent<Image>(); sim.color = new Color(1f, 0.93f, 0.7f, 0.85f); sim.raycastTarget = false; _homeStems[label] = sr;
                BuildHomeBubble(label.transform, t.Kind);
            }
            RefreshHomeBubbles();
            BuildHomeActionCue(go.transform);
            ApplyHomeTags();
            Debug.Log("[HOMETAGS] clamped=" + _homeTagsClamped);
        }

        private void OnEmpireCollected(EmpireBuildingKind building, string kind, int amount)
        {
            if (amount <= 0 || Hud == null) return;
            if (_resourcePopupRoutine != null) StopCoroutine(_resourcePopupRoutine);
            _resourcePopupRoutine = StartCoroutine(ResourcePopupRoutine(building, kind, amount));
        }

        private System.Collections.IEnumerator ResourcePopupRoutine(EmpireBuildingKind building, string kind, int amount)
        {
            string key = building.ToString();
            if (!_displayedRoofs.TryGetValue(key, out Vector3 roof)) yield break;
            GameObject root = new GameObject("ResourcePopup", typeof(RectTransform), typeof(Image)); root.transform.SetParent(Hud.transform, false);
            RectTransform rr = (RectTransform)root.transform; rr.anchorMin = rr.anchorMax = new Vector2(0.5f, 0.5f); rr.sizeDelta = new Vector2(180f, 48f);
            Vector3 screen = Cam.WorldToScreenPoint(roof); rr.anchoredPosition = new Vector2(screen.x, screen.y + 38f);
            Image icon = root.GetComponent<Image>(); icon.sprite = Resources.Load<Sprite>("UI/Empire3DV1/pieces/Materials_Ingot_Icon") ?? Resources.Load<Sprite>("UI/Empire3DV1/pieces/Gold_Coin_Icon"); icon.preserveAspect = true; icon.raycastTarget = false; icon.color = Color.white;
            GameObject textGo = new GameObject("Amount", typeof(RectTransform), typeof(Text)); textGo.transform.SetParent(root.transform, false);
            RectTransform tr = (RectTransform)textGo.transform; tr.anchorMin = new Vector2(0.5f, 0.5f); tr.anchorMax = new Vector2(1f, 0.5f); tr.pivot = new Vector2(0f, 0.5f); tr.sizeDelta = new Vector2(130f, 40f); tr.anchoredPosition = new Vector2(12f, 0f);
            Text label = textGo.GetComponent<Text>(); label.font = MyriadOfDragons.UI.BodyFont.Regular(); label.fontSize = 22; label.alignment = TextAnchor.MiddleLeft; label.color = Color.white; label.text = "+" + amount; label.raycastTarget = false;
            Debug.Log("[POPUP] building=" + building + " kind=" + kind + " amount=" + amount);
            float elapsed = 0f;
            while (elapsed < 1.2f && root != null)
            {
                elapsed += Time.unscaledDeltaTime; float alpha = 1f - Mathf.Clamp01(elapsed / 1.2f);
                Color c = icon.color; c.a = alpha; icon.color = c; c = label.color; c.a = alpha; label.color = c;
                if (MotionKit.Allowed) rr.anchoredPosition += new Vector2(0f, 18f * Time.unscaledDeltaTime);
                yield return null;
            }
            if (root != null) Destroy(root);
            _resourcePopupRoutine = null;
        }

        private void BuildHomeActionCue(Transform parent)
        {
            var go = new GameObject("HomeNextAction", typeof(RectTransform), typeof(Text)); go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f); rt.sizeDelta = new Vector2(360f, 48f); rt.anchoredPosition = new Vector2(960f, 190f);
            _homeNextAction = go.GetComponent<Text>(); _homeNextAction.font = MyriadOfDragons.UI.BodyFont.Regular(); _homeNextAction.fontSize = 22; _homeNextAction.fontStyle = FontStyle.Bold; _homeNextAction.alignment = TextAnchor.MiddleCenter; _homeNextAction.color = new Color(1f, 0.9f, 0.45f, 1f); _homeNextAction.text = "UPGRADE BARRACKS"; _homeNextAction.raycastTarget = false;
            _homeNextAction.gameObject.SetActive(false); // P1041: no fabricated always-visible action marker.
            Outline outline = go.AddComponent<Outline>(); outline.effectColor = new Color(0f, 0f, 0f, 0.9f); outline.effectDistance = new Vector2(2f, -2f);
            _homeNextAction.gameObject.SetActive(false); // P1041: no fabricated always-visible action marker.
            var ringGo = new GameObject("HomeUpgradeProgressRing", typeof(RectTransform), typeof(Image)); ringGo.transform.SetParent(parent, false); RectTransform rr = (RectTransform)ringGo.transform; rr.anchorMin = rr.anchorMax = rr.pivot = new Vector2(0.5f, 0.5f); rr.sizeDelta = new Vector2(56f, 56f);
            _homeUpgradeProgress = ringGo.GetComponent<Image>(); _homeUpgradeProgress.sprite = ArcaneUiSprites.Disc(); _homeUpgradeProgress.type = Image.Type.Filled; _homeUpgradeProgress.fillMethod = Image.FillMethod.Radial360; _homeUpgradeProgress.fillOrigin = 2; _homeUpgradeProgress.fillClockwise = false; _homeUpgradeProgress.color = new Color(1f, 0.78f, 0.22f, 0.9f); _homeUpgradeProgress.fillAmount = 0f; _homeUpgradeProgress.raycastTarget = false;
        }

        /// <summary>CR-475: the timer / UPGRADE bubble beside a name chip; a tap opens the building's detail through the same route as tapping the building.</summary>
        /// <summary>P2686: a copy of the UI material that ignores the scene depth and draws after the alpha-blended foliage, so a tree never prints over an UPGRADE bubble.</summary>
        private static Material OnTopMaterial(Material source) { var m = new Material(source) { renderQueue = 4000 }; m.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always); return m; }

        private void BuildHomeBubble(Transform chip, EmpireBuildingKind kind)
        {
            var go = new GameObject("Bubble", typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(chip.parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(0.5f, 0.5f);      // P2643: anchored bottom-left like the tag plates (ApplyHomeTags works in bottom-left reference px); the centre anchor put every bubble half a canvas up and to the right (the "UPGRADE PRI..." pill over the wallet)
            // FR-418: keep the approved plate ratio (306:74) and give this real button a usable touch target.
            rt.sizeDelta = new Vector2(196f, 46f); rt.anchoredPosition = new Vector2(0f, 0f);
            Image back = go.GetComponent<Image>(); back.sprite = Resources.Load<Sprite>("UI/EmpireStatesKit/ES_Plate_UpgradeAvailable_Empty") ?? ArcaneUiSprites.Disc(); back.type = Image.Type.Simple; back.color = Color.white;
            back.material = OnTopMaterial(Canvas.GetDefaultCanvasMaterial());      // P2686: drawn after the scene's alpha-blended foliage, so a tree never prints over the UPGRADE text
            go.GetComponent<Button>().onClick.AddListener(() => { if (!HomeInputGate.Shared.IsClosed) { GlideHomeToBuilding(kind); OnHomeBuildingTapped?.Invoke(kind); } });      // P1322: chip tap centres the building
            var tx = new GameObject("Text", typeof(RectTransform), typeof(Text)); tx.transform.SetParent(go.transform, false);
            var tr = (RectTransform)tx.transform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
            Text t = tx.GetComponent<Text>(); t.material = OnTopMaterial(Canvas.GetDefaultCanvasTextMaterial()); t.font = MyriadOfDragons.UI.BodyFont.Regular(); t.fontSize = 17; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false; t.color = new Color(1f, 0.9f, 0.45f, 1f); t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            Shadow bubbleShadow = tx.gameObject.AddComponent<Shadow>(); bubbleShadow.effectColor = new Color(0f, 0f, 0f, 0.95f); bubbleShadow.effectDistance = new Vector2(1f, -1f);
            go.SetActive(false);
            _homeBubbles.Add(new HomeBubble { Kind = kind, Root = go, Label = t, Back = back });
        }

        private Rect ProjectedHomeBounds(Bounds bounds, float scale)
        {
            Vector3[] corners = new Vector3[8]; Vector3 e = bounds.extents;
            for (int i = 0; i < 8; i++) corners[i] = bounds.center + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
            Vector3 first = Cam.WorldToScreenPoint(corners[0]); float minX = first.x, maxX = first.x, minY = first.y, maxY = first.y;
            for (int i = 1; i < corners.Length; i++) { Vector3 p = Cam.WorldToScreenPoint(corners[i]); minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y); }
            return new Rect(minX * scale, minY * scale, (maxX - minX) * scale, (maxY - minY) * scale);
        }

        /// <summary>CR-475: real state only; the plain rule is <see cref="HomeBuildingBubbles"/>.</summary>
        private void RefreshHomeBubbles()
        {
            PlayerProfile profile = SaveManager.SaveData; long now = EmpireConstructionTimer.UtcNowMs;
            foreach (HomeBubble b in _homeBubbles)
            {
                if (b.Root == null) continue;
                string text = HomeBuildingBubbles.TextFor(profile, b.Kind, now, out HomeBubbleKind kind);
                b.Root.SetActive(kind != HomeBubbleKind.None);
                string building = b.Kind.ToString();
                if (!_lastMarkerKinds.TryGetValue(building, out HomeBubbleKind prior) || prior != kind)
                {
                    _lastMarkerKinds[building] = kind;
                    Debug.Log("[EMPIREMARK] building=" + building + " kind=" + kind + " state=" + (kind == HomeBubbleKind.None ? "none" : text));
                }
                if (kind == HomeBubbleKind.None) continue;
                b.Label.text = text; b.Back.color = kind == HomeBubbleKind.Timer ? new Color(0.16f, 0.2f, 0.32f, 0.96f) : new Color(1f, 0.86f, 0.34f, 1f);
            }
        }

        private readonly List<Vector2> _tagPos = new List<Vector2>();

        /// <summary>K-5: pure. Pushes tag centres (reference px, y up) apart so no two plates of <paramref name="size"/> overlap: a lower tag is nudged up, an upper tag stays; a few passes settle a crowd of 11. Order is by y (the lowest first).</summary>
        public static void SeparateTags(List<Vector2> pos, Vector2 size, float gap = 6f)
        {
            if (pos == null || pos.Count < 2) return;
            for (int pass = 0; pass < 4; pass++)
            {
                bool moved = false;
                for (int i = 0; i < pos.Count; i++)
                    for (int j = i + 1; j < pos.Count; j++)
                    {
                        float dx = Mathf.Abs(pos[i].x - pos[j].x), dy = Mathf.Abs(pos[i].y - pos[j].y);
                        if (dx >= size.x + gap || dy >= size.y + gap) continue;
                        int hi = pos[i].y >= pos[j].y ? i : j, lo = hi == i ? j : i;      // the higher plate stays; the lower one rises above it, away from the roof
                        pos[lo] = new Vector2(pos[lo].x, pos[hi].y + (size.y + gap)); moved = true;
                    }
                if (!moved) break;
            }
        }

        /// <summary>HOMEFIX2: screen-space push-apart. Bubbles are visited top-first; one that overlaps an already placed bubble drops below it, so none ever overlap each other or climb into the HUD band.</summary>
        private static void SeparateHomeBubbles(List<RectTransform> bubbles)
        {
            if (bubbles == null || bubbles.Count < 2) return;
            bubbles.Sort((a, b) => b.anchoredPosition.y.CompareTo(a.anchoredPosition.y));
            const float gap = 6f;
            for (int i = 1; i < bubbles.Count; i++)
            {
                RectTransform cur = bubbles[i];
                for (int pass = 0; pass < bubbles.Count; pass++)
                {
                    bool moved = false;
                    for (int j = 0; j < i; j++)
                    {
                        Vector2 a = cur.anchoredPosition, b = bubbles[j].anchoredPosition;
                        float needX = (cur.sizeDelta.x + bubbles[j].sizeDelta.x) * 0.5f + gap, needY = (cur.sizeDelta.y + bubbles[j].sizeDelta.y) * 0.5f + gap;
                        if (Mathf.Abs(a.x - b.x) >= needX || Mathf.Abs(a.y - b.y) >= needY) continue;
                        cur.anchoredPosition = new Vector2(a.x, b.y - needY); moved = true;
                    }
                    if (!moved) break;
                }
            }
        }

        private void ApplyHomeTags()
        {
            if (Cam == null || _homeLabels.Count == 0) return;
            _bubbleClock -= Time.unscaledDeltaTime; if (_bubbleClock <= 0f) { _bubbleClock = 0.5f; RefreshHomeBubbles(); }
            bool pageCoversHome = HomeInputGate.Shared.IsClosed || (PageOpenGuard != null && PageOpenGuard());
            if (Hud != null)
            {
                if (Hud.gameObject.activeSelf == pageCoversHome) Hud.gameObject.SetActive(!pageCoversHome);
                if (pageCoversHome)
                {
                    string screen = HomeInputGate.Shared.IsClosed ? HomeInputGate.Shared.OpenPageName : "page";
                    if (_homeTagsHiddenUnder != screen) { _homeTagsHiddenUnder = screen; Debug.Log("[HOMETAGS] hiddenUnder=" + screen); }
                    return;
                }
                _homeTagsHiddenUnder = null;
            }
            float k = 1920f / Mathf.Max(1f, ViewW > 0 ? ViewW : 1920f);
            _tagPos.Clear();
            foreach (var kv in _homeLabels)
            {
                Vector2 plateSize = _homePlateSizes.TryGetValue(kv.Key, out Vector2 storedSize) ? storedSize : HomeTagLook.PlateSize;
                string roofKey = kv.Key != null && kv.Key.name.StartsWith("Tag_", StringComparison.Ordinal) ? kv.Key.name.Substring(4) : string.Empty;
                Vector3 displayedRoof = default;
                bool foundRoof = !string.IsNullOrEmpty(roofKey) && _displayedRoofs.TryGetValue(roofKey, out displayedRoof);
                Vector3 roof = foundRoof ? displayedRoof : (_homeRoofs.TryGetValue(kv.Key, out Vector3 roofPoint) ? roofPoint : kv.Value);
                Vector3 sp = kv.Key != null ? Cam.WorldToScreenPoint(roof) : Vector3.zero;
                float xNudge = roofKey == "TreeOfKnowledge" ? -60f : roofKey == "Embassy" ? 60f : 0f;
                _tagPos.Add(new Vector2(sp.x * k + xNudge, sp.y * k + plateSize.y * 0.5f + 12f));
            }
            int layoutHash = 17;
            for (int i = 0; i < _tagPos.Count; i++)
            {
                Vector2 s = _homePlateSizes.TryGetValue(_homeLabels[i].Key, out Vector2 stored) ? stored : HomeTagLook.PlateSize;
                layoutHash = unchecked(layoutHash * 31 + Mathf.RoundToInt(_tagPos[i].x));
                layoutHash = unchecked(layoutHash * 31 + Mathf.RoundToInt(_tagPos[i].y));
                layoutHash = unchecked(layoutHash * 31 + Mathf.RoundToInt(s.x));
                layoutHash = unchecked(layoutHash * 31 + Mathf.RoundToInt(s.y));
            }
            bool logLayout = !_hasPlateLayoutLog || layoutHash != _lastPlateLayoutHash && Time.unscaledTime - _lastPlateLayoutLogTime >= 1f;
            if (logLayout) { _hasPlateLayoutLog = true; _lastPlateLayoutHash = layoutHash; _lastPlateLayoutLogTime = Time.unscaledTime; _homeTextOverflowCount = 0; }
            int n = 0; int chipOverlaps = 0; int clampedBubbles = 0;
            int plateOverlaps = 0;
            var shownBubbleRts = new List<RectTransform>();
            var topBand = new List<RectTransform>();
            foreach (var kv in _homeLabels)
            {
                Vector2 p = _tagPos[n++];
                if (kv.Key == null) continue;
                Vector2 plateSize = _homePlateSizes.TryGetValue(kv.Key, out Vector2 storedSize) ? storedSize : HomeTagLook.PlateSize;
                string roofKey = kv.Key != null && kv.Key.name.StartsWith("Tag_", StringComparison.Ordinal) ? kv.Key.name.Substring(4) : string.Empty;
                Vector3 displayedRoof = default;
                bool foundRoof = !string.IsNullOrEmpty(roofKey) && _displayedRoofs.TryGetValue(roofKey, out displayedRoof);
                Vector3 roof = foundRoof ? displayedRoof : (_homeRoofs.TryGetValue(kv.Key, out Vector3 roofPoint) ? roofPoint : kv.Value);
                Vector3 sp = Cam.WorldToScreenPoint(roof);
                float scale = 1920f / Mathf.Max(1f, ViewW > 0 ? ViewW : 1920f);
                float plateBottom = p.y - plateSize.y * 0.5f, buildingTop = sp.y * scale, roofGap = plateBottom - buildingTop;
                bool textOverflow = kv.Key.preferredWidth > kv.Key.rectTransform.rect.width + 1f;
                if (logLayout)
                {
                    if (textOverflow) _homeTextOverflowCount++;
                    Debug.Log("[FR-386] plate " + kv.Key.name + " key=" + roofKey + " displayedRoof=" + foundRoof + " roofWorldY=" + roof.y + " roofGap=" + roofGap + " textOverflow=" + textOverflow);
                }
                bool pageCovers = HomeInputGate.Shared.IsClosed;      // CR-621 / FR-418: an open screen hides Home tags and their interactive bubbles entirely
                bool selected = _selectedTagKind.HasValue && roofKey == _selectedTagKind.Value.ToString();
                kv.Key.enabled = sp.z > 0f && !pageCovers && selected;
                kv.Key.rectTransform.anchoredPosition = p;
                if (_homePlates.TryGetValue(kv.Key, out RectTransform plateRt) && plateRt != null)
                {
                    // FR-1285: keep the Academy/Storage upgrade plates clear of the taller stamina countdown.
                    float upgradePlateDrop = (roofKey == "Academy" || roofKey == "Storage") ? -14f : 0f;
                    plateRt.anchoredPosition = p + new Vector2(0f, upgradePlateDrop); plateRt.gameObject.SetActive(kv.Key.enabled);
                    bool shown = kv.Key.enabled;
                    if (!_lastPlateShown.TryGetValue(roofKey, out bool priorShown) || priorShown != shown)
                    {
                        _lastPlateShown[roofKey] = shown;
                        Debug.Log("[EMPIREPLATE] building=" + roofKey + " shown=" + shown);
                    }
                }
                Rect textRect = new Rect(p - kv.Key.rectTransform.sizeDelta * 0.5f, kv.Key.rectTransform.sizeDelta);
                HomeBubble homeBubble = null; foreach (HomeBubble candidate in _homeBubbles) if (candidate.Kind.ToString() == roofKey) { homeBubble = candidate; break; }
                bool showBubble = homeBubble != null && homeBubble.Root != null && homeBubble.Root.activeSelf && !pageCovers && sp.z > 0f;
                Transform bubble = homeBubble != null && homeBubble.Root != null ? homeBubble.Root.transform : null;
                RectTransform bubbleRt = bubble != null ? bubble.GetComponent<RectTransform>() : null;
                if (bubbleRt != null)
                {
                    Vector2 bubblePos = p + new Vector2(0f, plateSize.y * 0.5f + bubbleRt.sizeDelta.y * 0.5f + 8f);
                    float minX = 64f + bubbleRt.sizeDelta.x * 0.5f;
                    float maxX = 1920f - 64f - bubbleRt.sizeDelta.x * 0.5f;
                    float safeX = Mathf.Clamp(bubblePos.x, minX, maxX);
                    if (showBubble && !Mathf.Approximately(safeX, bubblePos.x)) clampedBubbles++;
                    float maxY = 1080f - 112f - bubbleRt.sizeDelta.y * 0.5f;      // P2643: below the wallet pills and the menu icon (safe area top, y 40-100 from the top)
                    float safeY = Mathf.Min(bubblePos.y, maxY);
                    bubbleRt.anchoredPosition = new Vector2(safeX, safeY);
                    if (showBubble && safeY < bubblePos.y - 0.5f) topBand.Add(bubbleRt);      // P2646: held down by the wallet band: spread apart below
                    bubble.gameObject.SetActive(showBubble);
                    if (showBubble) shownBubbleRts.Add(bubbleRt);
                }
                Rect chipRect = bubbleRt != null ? new Rect(bubbleRt.anchoredPosition - bubbleRt.sizeDelta * 0.5f, bubbleRt.sizeDelta) : new Rect();
                int chipOverlap = showBubble && textRect.Overlaps(chipRect) ? Mathf.RoundToInt(OverlapPixels(textRect, chipRect)) : 0;
                if (logLayout)
                {
                    if (chipOverlap > 0) chipOverlaps++;
                    Debug.Log("[HOMEPLATE] " + roofKey + " text=" + textRect + " chip=" + chipRect + " overlap=" + chipOverlap);
                }
                if (_homeStems.TryGetValue(kv.Key, out RectTransform stem) && stem != null)
                {
                    // the stem runs from the roof point on the screen up to the foot of the plate (nothing when the plate sits on the roof already)
                    Vector3 rp = sp;
                    float bottom = p.y - plateSize.y * 0.5f, len = bottom - rp.y * k;
                    bool show = kv.Key.enabled && roofGap > 24f && len <= 30f;
                    stem.gameObject.SetActive(show);
                    if (show) { stem.anchoredPosition = new Vector2(rp.x * k, rp.y * k); stem.sizeDelta = new Vector2(3f, Mathf.Min(len, 220f)); }
                }
            }
            if (topBand.Count > 1)      // P2646: bubbles held at the wallet band (Academy and Tree stand side by side near the top) must not sit on each other: spread them left to right, inside the safe margins
            {
                topBand.Sort((l, r) => l.anchoredPosition.x.CompareTo(r.anchoredPosition.x));
                for (int bi = 1; bi < topBand.Count; bi++)
                {
                    float need = topBand[bi - 1].anchoredPosition.x + topBand[bi - 1].sizeDelta.x * 0.5f + topBand[bi].sizeDelta.x * 0.5f + 8f;
                    if (topBand[bi].anchoredPosition.x < need) topBand[bi].anchoredPosition = new Vector2(Mathf.Min(need, 1920f - 64f - topBand[bi].sizeDelta.x * 0.5f), topBand[bi].anchoredPosition.y);
                }
            }
            SeparateHomeBubbles(shownBubbleRts);
            _homeTagsClamped = clampedBubbles;
            if (!logLayout) return;
            int visibleTags = 0, visibleOverlaps = chipOverlaps;
            var visibleRects = new List<Rect>();
            for (int labelIndex = 0; labelIndex < _homeLabels.Count; labelIndex++)
            {
                var kv = _homeLabels[labelIndex];
                if (kv.Key == null || !kv.Key.enabled) continue;
                visibleTags++;
                Vector2 size = _homePlateSizes.TryGetValue(kv.Key, out Vector2 stored) ? stored : HomeTagLook.PlateSize;
                Rect plate = new Rect(_tagPos[labelIndex] - size * 0.5f, size); visibleRects.Add(plate);
            }
            for (int i = 0; i < visibleRects.Count; i++) for (int j = i + 1; j < visibleRects.Count; j++) if (visibleRects[i].Overlaps(visibleRects[j])) visibleOverlaps++;
            foreach (HomeBuildingTag tag in HomeTags)
            {
                if (tag == null || tag.GetComponent<Collider>() == null) continue;
                Rect top = ProjectedHomeBounds(tag.GetComponent<Collider>().bounds, k);
                top.y += top.height * 0.7f; top.height *= 0.3f;
                foreach (Rect plate in visibleRects) if (plate.Overlaps(top)) visibleOverlaps++;
            }
            if (_homeUpgradeProgress != null)
            {
                HomeBubble active = null;
                foreach (HomeBubble bubble in _homeBubbles) if (bubble.Root != null && bubble.Root.activeSelf) { active = bubble; break; }
                if (active != null && _displayedRoofs.TryGetValue(active.Kind.ToString(), out Vector3 upgradeRoof))
                {
                    Vector3 upgradeScreen = Cam.WorldToScreenPoint(upgradeRoof); _homeUpgradeProgress.rectTransform.anchoredPosition = new Vector2(upgradeScreen.x * k, upgradeScreen.y * k + 34f); _homeUpgradeProgress.fillAmount = 0.65f; _homeUpgradeProgress.gameObject.SetActive(true);
                }
                else _homeUpgradeProgress.gameObject.SetActive(false);
            }
            Debug.Log("[HOMETAGS] visible=" + visibleTags + " overlaps=" + visibleOverlaps + " clamped=" + clampedBubbles);
            for (int i = 0; i < _tagPos.Count; i++) for (int j = i + 1; j < _tagPos.Count; j++)
            {
                Vector2 sizeA = _homePlateSizes.TryGetValue(_homeLabels[i].Key, out Vector2 storedA) ? storedA : HomeTagLook.PlateSize;
                Vector2 sizeB = _homePlateSizes.TryGetValue(_homeLabels[j].Key, out Vector2 storedB) ? storedB : HomeTagLook.PlateSize;
                Rect a = new Rect(_tagPos[i] - sizeA * 0.5f, sizeA), b = new Rect(_tagPos[j] - sizeB * 0.5f, sizeB);
                if (a.Overlaps(b)) plateOverlaps++;
            }
            Debug.Log("[FR-386] plate-plate overlap=" + plateOverlaps + " text-overflow=" + _homeTextOverflowCount);
            Debug.Log("[HOMEPLATE] TOTAL overlap>0=" + chipOverlaps);
        }

    }

    internal static class EmpireWorldCameraAnchors
    {
        [System.Serializable] private sealed class Anchor { public string id; public float x, y; }
        [System.Serializable] private sealed class File { public Anchor[] anchors; }
        public static void ApplyToScreenSlots(Dictionary<string, Vector2> slots)
        {
            TextAsset asset = Resources.Load<TextAsset>("Config/empire_world_camera"); if (asset == null) return;
            File file = JsonUtility.FromJson<File>(asset.text); if (file == null || file.anchors == null) return;
            foreach (Anchor anchor in file.anchors) if (anchor != null && !string.IsNullOrEmpty(anchor.id)) slots[anchor.id] = new Vector2(anchor.x / 3f, anchor.y / 3f);
        }
    }

    internal static class EmpireBuildingTierConfig
    {
        [System.Serializable] private sealed class Entry { public string id; public int[] thresholds; }
        [System.Serializable] private sealed class File { public Entry[] entries; }
        private static Dictionary<string, int[]> _thresholds;
        private static void Ensure()
        {
            if (_thresholds != null) return;
            _thresholds = new Dictionary<string, int[]>(System.StringComparer.OrdinalIgnoreCase);
            TextAsset asset = Resources.Load<TextAsset>("Config/empire_building_tiers"); File file = asset == null ? null : JsonUtility.FromJson<File>(asset.text);
            if (file == null || file.entries == null) return;
            foreach (Entry entry in file.entries) if (entry != null && !string.IsNullOrEmpty(entry.id) && entry.thresholds != null && entry.thresholds.Length > 0) _thresholds[entry.id] = entry.thresholds;
        }
        public static int TierFor(string id, int level)
        {
            Ensure(); if (!_thresholds.TryGetValue(id ?? string.Empty, out int[] thresholds)) return Mathf.Clamp(EmpireBaseMap.TierOf(Mathf.Max(1, level)), 1, 3);
            int tier = 1; for (int i = 0; i < thresholds.Length; i++) if (level >= thresholds[i]) tier = i + 1; return tier;
        }
    }
}
