using System.Collections.Generic;
using MyriadOfDragons.Data;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-109: one building sprite of Assets/Resources/UI/Empire/BuildingsV2 (docs/EMPIRE_BUILDINGS_V2_MAP_2026-10-14.md): pixel size, the base-centre anchor inside the sprite (image px, y down) and the footprint in grid cells.</summary>
    public sealed class EmpireSpriteInfo { public float W = 1000f, H = 800f, Ax = 500f, Ay = 500f; public int Fw = 2, Fh = 2; }

    /// <summary>
    /// CR-109: the bare-land scene as plain data (Assets/Resources/Config/empire_base_map.json, docs/EMPIRE_BASE_MAP_2026-10-14.md): the base image and its size, the sprite table, the fixed Castle / Gate spots,
    /// and the buildable plazas (the mask). Coordinates in the file are BASE-IMAGE pixels (1672x941); every method returns SCENE pixels (1920x1080).
    /// </summary>
    public sealed class EmpireBaseMap
    {
        public const string DefaultOrder = "Barracks,Storage,TrainingGrounds,Quarry,Academy,Embassy,Prison,TreeOfKnowledge,GuildHall";
        public string BaseRes = "UI/Empire/BareLandBase";
        public Vector2 BaseSize = new Vector2(1672f, 941f);
        public float PlazaMargin = 25f, MinCoverage = 1f, SpriteFill = 1.05f;
        public readonly Dictionary<string, EmpireSpriteInfo> Sprites = new Dictionary<string, EmpireSpriteInfo>();
        public readonly Dictionary<string, Vector2> FixedSpots = new Dictionary<string, Vector2>();      // base px
        public readonly List<Rect> PlazasBase = new List<Rect>();                                       // base px
        public string[] PlaceOrder = DefaultOrder.Split(',');

        /// <summary>Base DATA px to scene px. The map json (fixed spots, plazas) is measured in the 1672x941 frame of the first base image (BaseSize); that frame is stretched to the 1920x1080 scene. This stays true whatever
        /// ground is drawn, so the plots, walker paths, occluders and the build overlay do not move when the ground changes (CR-122).</summary>
        public float Scale => LivingPaths.SceneW / BaseSize.x;

        /// <summary>CR-122 (D383): the ground actually drawn, 1920x1080 and stretched to the same scene. It replaces <see cref="BaseRes"/> only for display; BaseRes stays as the fallback when the new texture is missing.</summary>
        public const string Ground3DRes = "UI/Empire/BareLandBase3D";

        /// <summary>CR-141: the 2x ground from UX-152 (3840x2160, the same composition) is picked up by name when it lands; it is drawn into the SAME 1920x1080 scene frame, so the data frame never changes.</summary>
        public const string Ground3D2xRes = "UI/Empire/BareLandBase3D_2x";

        public string ResolveGroundRes(System.Func<string, bool> exists)
        {
            if (exists == null) return BaseRes;
            if (exists(Ground3D2xRes)) return Ground3D2xRes;
            return exists(Ground3DRes) ? Ground3DRes : BaseRes;
        }

        /// <summary>Ground pixels to scene pixels for a ground image of this width (1.000 for the 1920 wide 3D ground, about 1.148 for the old 1672 wide one). Applies to the ground only, never to the data.</summary>
        public static float GroundScale(float groundWidthPx) => LivingPaths.SceneW / Mathf.Max(1f, groundWidthPx);

        public static EmpireBaseMap Parse(string json)
        {
            var m = new EmpireBaseMap();
            var root = EmpireJson.Obj(string.IsNullOrEmpty(json) ? null : EmpireJson.Parse(json));
            if (root == null) return m;
            var b = EmpireJson.Obj(root.TryGetValue("base", out object bo) ? bo : null);
            if (b != null) { if (b.TryGetValue("res", out object r)) m.BaseRes = r as string ?? m.BaseRes; if (b.TryGetValue("w", out object w) && b.TryGetValue("h", out object h)) m.BaseSize = new Vector2(EmpireJson.Num(w), EmpireJson.Num(h)); }
            if (root.TryGetValue("plazaMargin", out object pm)) m.PlazaMargin = EmpireJson.Num(pm);
            if (root.TryGetValue("minCoverage", out object mc)) m.MinCoverage = Mathf.Clamp01(EmpireJson.Num(mc));
            if (root.TryGetValue("spriteFill", out object sf)) m.SpriteFill = Mathf.Max(0.5f, EmpireJson.Num(sf));
            if (root.TryGetValue("placeOrder", out object po) && po is string ps && ps.Length > 0) m.PlaceOrder = ps.Split(',');
            var sprites = EmpireJson.Obj(root.TryGetValue("sprites", out object so) ? so : null);
            if (sprites != null)
                foreach (var kv in sprites)
                {
                    var s = EmpireJson.Obj(kv.Value); if (s == null) continue;
                    var info = new EmpireSpriteInfo();
                    if (s.TryGetValue("w", out object v)) info.W = EmpireJson.Num(v);
                    if (s.TryGetValue("h", out v)) info.H = EmpireJson.Num(v);
                    if (s.TryGetValue("ax", out v)) info.Ax = EmpireJson.Num(v);
                    if (s.TryGetValue("ay", out v)) info.Ay = EmpireJson.Num(v);
                    if (s.TryGetValue("fw", out v)) info.Fw = Mathf.Max(1, (int)EmpireJson.Num(v));
                    if (s.TryGetValue("fh", out v)) info.Fh = Mathf.Max(1, (int)EmpireJson.Num(v));
                    m.Sprites[kv.Key] = info;
                }
            var fixedSpots = EmpireJson.Obj(root.TryGetValue("fixed", out object fo) ? fo : null);
            if (fixedSpots != null) foreach (var kv in fixedSpots) m.FixedSpots[kv.Key] = EmpireJson.Vec(kv.Value);
            var plazas = EmpireJson.Arr(root.TryGetValue("plazas", out object plo) ? plo : null);
            if (plazas != null) foreach (object p in plazas) m.PlazasBase.Add(EmpireJson.RectOf(p));
            return m;
        }

        public EmpireSpriteInfo SpriteOf(string kind) =>
            Sprites3D.TryGetValue(kind, out EmpireSpriteInfo three) ? three : Sprites.TryGetValue(kind, out EmpireSpriteInfo i) ? i : new EmpireSpriteInfo();

        // ------------------------------------------------------------------ CR-124: the 3D buildings (square slab bases), BuildingsV2 as the fallback
        public const string Buildings3DFolder = "UI/Empire/Buildings3D/";
        public const string BuildingsV2Folder = "UI/Empire/BuildingsV2/";
        /// <summary>The buildings delivered in 3D so far (GUI-94 batch 1); the other seven stay on BuildingsV2 until UX delivers batches 2 and 3.</summary>
        public static readonly string[] Kinds3D = { "Castle", "Barracks", "Gate", "Storage", "TrainingGrounds", "Quarry", "Academy", "TreeOfKnowledge", "Embassy", "Prison" };      // CR-315: all ten, each in three tiers
        public readonly Dictionary<string, EmpireSpriteInfo> Sprites3D = new Dictionary<string, EmpireSpriteInfo>();

        /// <summary>Registers the 3D sprite of every kind in <see cref="Kinds3D"/> whose texture exists (<paramref name="textureSize"/> returns its pixel size, or null when missing). The FOOTPRINT (Fw x Fh) is the data truth and is
        /// copied from the BuildingsV2 row; the sprite is bottom-centre pivoted (anchor = the middle of its bottom edge), because its square slab base fills the sprite's width. Returns how many 3D sprites are in use.</summary>
        public int Register3D(System.Func<string, Vector2?> textureSize)
        {
            Sprites3D.Clear();
            foreach (string kind in Kinds3D)
            {
                Vector2? size = textureSize != null ? textureSize(Buildings3DFolder + kind) : null;
                if (!size.HasValue || size.Value.x < 1f || size.Value.y < 1f) continue;
                EmpireSpriteInfo v2 = Sprites.TryGetValue(kind, out EmpireSpriteInfo found) ? found : new EmpireSpriteInfo();
                Sprites3D[kind] = new EmpireSpriteInfo { W = size.Value.x, H = size.Value.y, Ax = size.Value.x * 0.5f, Ay = size.Value.y, Fw = v2.Fw, Fh = v2.Fh };
            }
            return Sprites3D.Count;
        }

        public bool Uses3D(string kind) => Sprites3D.ContainsKey(kind);
        /// <summary>CR-315: the art tier of a building level: levels 1-9 the "_T1" file, 10-19 the plain file (tier 2), 20-30 the "_T3" file. All three share one canvas and its bottom anchor, so a tier change never moves the building.</summary>
        /// <summary>CR-444: the same tiers as <see cref="TierSuffix"/> as a number: levels 1-9 tier 1 ("_T1"), 10-19 tier 2 (the plain file), 20-30 tier 3 ("_T3"). The 3D Home picks its Barracks and Gate model by this.</summary>
        public static int TierOf(int level) => level >= 20 ? 3 : level >= 10 ? 2 : 1;
        public static string TierSuffix(int level) => level >= 20 ? "_T3" : level >= 10 ? string.Empty : "_T1";
        public string SpriteResFor(string kind, int level) => Uses3D(kind) ? Buildings3DFolder + kind + TierSuffix(level) : BuildingsV2Folder + kind;
        public string SpriteResFor(string kind) => (Uses3D(kind) ? Buildings3DFolder : BuildingsV2Folder) + kind;

        /// <summary>Where the sprite's anchor lands: the footprint's FRONT-BOTTOM edge middle for a 3D sprite (its slab base sits on the footprint, the sprite rises behind it), the footprint centre for a BuildingsV2 sprite (unchanged).</summary>
        public Vector2 SpritePivot(EmpireGrid g, string kind, Vector2Int anchor)
        {
            Vector2 c = BaseCentre(g, kind, anchor);
            if (!Uses3D(kind)) return c;
            RectInt fp = g.Footprint(kind, anchor);
            return new Vector2(c.x, c.y + fp.height * g.CellHeight * 0.5f);
        }

        /// <summary>Puts the sprite footprints (in cells) into the grid, so the grid, the build mode and the placement all use the same sizes.</summary>
        public void ApplyFootprints(EmpireGrid g)
        {
            // CR-131: empire_grid.json is the data truth for the footprints; the sprite table only fills a kind the grid file does not list
            foreach (var kv in Sprites) if (!g.Footprints.ContainsKey(kv.Key)) g.Footprints[kv.Key] = new Vector2Int(kv.Value.Fw, kv.Value.Fh);
        }

        // ------------------------------------------------------------------ buildable mask
        private bool CentreBuildable(Vector2 scenePx)
        {
            float s = Scale;
            foreach (Rect p in PlazasBase)
                if (scenePx.x >= (p.xMin - PlazaMargin) * s && scenePx.x <= (p.xMax + PlazaMargin) * s && scenePx.y >= (p.yMin - PlazaMargin) * s && scenePx.y <= (p.yMax + PlazaMargin) * s) return true;
            return false;
        }

        /// <summary>True when at least <see cref="MinCoverage"/> of the footprint's cell centres lie inside the (margin-grown) plazas. The plazas are measured by eye and over-cover their corners, so this is guidance, not a survey.</summary>
        public bool Buildable(EmpireGrid g, RectInt footprint)
        {
            if (g.HasMask) return g.IsBuildable(footprint);              // D353: the grid json's own mask is the single source of truth; the plazas below are only the fallback
            int total = 0, ok = 0;
            for (int x = footprint.xMin; x < footprint.xMax; x++)
                for (int y = footprint.yMin; y < footprint.yMax; y++)
                {
                    total++;
                    if (CentreBuildable(g.CellMin(new Vector2Int(x, y)) + new Vector2(g.CellSize, g.CellHeight) * 0.5f)) ok++;
                }
            return total > 0 && ok / (float)total >= MinCoverage - 1e-4f;
        }

        // ------------------------------------------------------------------ layout
        public Vector2Int FixedAnchor(EmpireGrid g, string kind) =>
            g.DefaultAnchors.TryGetValue(kind, out Vector2Int da) && EmpireGrid.IsFixed(kind) ? da : FixedSpots.TryGetValue(kind, out Vector2 p) ? g.AnchorUnder(kind, p * Scale) : Vector2Int.zero;

        /// <summary>The starting layout: the fixed Castle and Gate on their spots, then each placeable building (in <see cref="PlaceOrder"/>) on the first free buildable cell, scanning rows top to bottom. A building that fits nowhere is left out of the result.</summary>
        public Dictionary<string, Vector2Int> DefaultLayout(EmpireGrid g)
        {
            var layout = new Dictionary<string, Vector2Int>();
            if (g.DefaultAnchors.Count > 0)
            {
                // CR-131 (D394): a new profile has only what the grid file lists (Castle, Gate, Barracks); the other eight are not drawn until the player places them
                foreach (var kv in g.DefaultAnchors) layout[kv.Key] = kv.Value;
                return layout;
            }
            var taken = new List<RectInt>();
            foreach (string k in EmpireGrid.FixedKinds) { Vector2Int a = FixedAnchor(g, k); layout[k] = a; taken.Add(g.Footprint(k, a)); }
            foreach (string kind in PlaceOrder)
            {
                if (layout.ContainsKey(kind) || !Sprites.ContainsKey(kind)) continue;
                for (int y = 0; y < g.Rows; y++)
                {
                    bool done = false;
                    for (int x = 0; x < g.Cols && !done; x++)
                    {
                        var a = new Vector2Int(x, y); RectInt fp = g.Footprint(kind, a);
                        if (!g.InGrid(fp) || !Buildable(g, fp) || Overlaps(fp, taken)) continue;
                        layout[kind] = a; taken.Add(fp); done = true;
                    }
                    if (done) break;
                }
            }
            return layout;
        }

        private static bool Overlaps(RectInt r, List<RectInt> others) { foreach (RectInt o in others) if (EmpireGrid.Overlaps(r, o)) return true; return false; }

        /// <summary>
        /// The buildings to draw. SAVED PLACEMENTS ARE AUTHORITATIVE (CR-131): with a saved list (<paramref name="saved"/> not null) the layout is the fixed Castle and Gate plus every saved placement that is still valid
        /// (in the grid, buildable, no overlap), whichever building it is and whether or not that building is upgradeable in this build; the default layout is never re-applied and nothing is moved. With no saved list at all (a
        /// brand-new profile) the layout is the default one. A grid file without a "defaultLayout" keeps the previous behaviour (default scan, saved anchors overlaid).
        /// </summary>
        public Dictionary<string, Vector2Int> Resolve(EmpireGrid g, IDictionary<string, Vector2Int> saved)
        {
            if (g.DefaultAnchors.Count == 0) return ResolveLegacy(g, saved);
            if (saved == null) return DefaultLayout(g);
            var layout = new Dictionary<string, Vector2Int>();
            foreach (string k in EmpireGrid.FixedKinds) layout[k] = FixedAnchor(g, k);
            foreach (var kv in saved)
            {
                if (EmpireGrid.IsFixed(kv.Key) || !Sprites.ContainsKey(kv.Key)) continue;
                RectInt fp = g.Footprint(kv.Key, kv.Value);
                if (!g.InGrid(fp) || !Buildable(g, fp)) continue;
                bool clash = false;
                foreach (var other in layout) if (EmpireGrid.Overlaps(fp, g.Footprint(other.Key, other.Value))) { clash = true; break; }
                if (!clash) layout[kv.Key] = kv.Value;
            }
            return layout;
        }

        private Dictionary<string, Vector2Int> ResolveLegacy(EmpireGrid g, IDictionary<string, Vector2Int> saved)
        {
            Dictionary<string, Vector2Int> layout = DefaultLayout(g);
            if (saved == null) return layout;
            foreach (var kv in saved)
            {
                if (EmpireGrid.IsFixed(kv.Key) || !layout.ContainsKey(kv.Key)) continue;
                RectInt fp = g.Footprint(kv.Key, kv.Value);
                if (!g.InGrid(fp) || !Buildable(g, fp)) continue;
                bool clash = false;
                foreach (var other in layout) if (other.Key != kv.Key && EmpireGrid.Overlaps(fp, g.Footprint(other.Key, other.Value))) { clash = true; break; }
                if (!clash) layout[kv.Key] = kv.Value;
            }
            return layout;
        }

        // ------------------------------------------------------------------ sprite placement (scene px)
        /// <summary>The centre of the building's footprint on the ground: where the sprite's base centre is put.</summary>
        public Vector2 BaseCentre(EmpireGrid g, string kind, Vector2Int anchor) => g.FootprintCentre(kind, anchor);

        /// <summary>Displayed width of the sprite = footprint width x cell width x <see cref="SpriteFill"/>; the sprite's own base anchor lands on <see cref="BaseCentre"/>.</summary>
        public const float ScreenMargin = 48f;

        /// <summary>CR-112: the footprint-based scale, limited so the WHOLE sprite stays inside the screen with a 48 px margin at the default camera (a building near an edge is drawn smaller rather than cut).</summary>
        public float SpriteScale(EmpireGrid g, string kind, Vector2Int anchor)
        {
            EmpireSpriteInfo i = SpriteOf(kind);
            float s = g.FootprintOf(kind).x * g.CellSize * SpriteFill / Mathf.Max(1f, i.W);     // CR-131: the grid file's footprint, not the sprite table's
            Vector2 c = SpritePivot(g, kind, anchor);
            s = Mathf.Min(s, (c.y - ScreenMargin) / Mathf.Max(1f, i.Ay), (LivingPaths.SceneH - ScreenMargin - c.y) / Mathf.Max(1f, i.H - i.Ay),
                (c.x - ScreenMargin) / Mathf.Max(1f, i.Ax), (LivingPaths.SceneW - ScreenMargin - c.x) / Mathf.Max(1f, i.W - i.Ax));
            return Mathf.Max(0.05f, s);
        }

        public Rect SpriteRect(EmpireGrid g, string kind, Vector2Int anchor)
        {
            EmpireSpriteInfo i = SpriteOf(kind); float s = SpriteScale(g, kind, anchor); Vector2 c = SpritePivot(g, kind, anchor);
            return new Rect(c.x - i.Ax * s, c.y - i.Ay * s, i.W * s, i.H * s);
        }
    }

    /// <summary>CR-109: builds the walker road graph and the tap / badge / work anchors of the bare-land scene from the CURRENT building anchors (plain, deterministic, no Unity objects beyond Vector2/Rect).</summary>
    public static class EmpireBaseLayout
    {
        public static LivingBuilding BuildOne(EmpireBaseMap map, EmpireGrid g, string kind, Vector2Int anchor)
        {
            Rect r = map.SpriteRect(g, kind, anchor); Vector2 c = map.SpritePivot(g, kind, anchor);
            RectInt fp = g.Footprint(kind, anchor);
            float insetX = r.width * 0.14f, top = r.yMin + r.height * 0.06f, bottom = c.y + g.CellHeight * 0.4f;
            var b = new LivingBuilding
            {
                Key = kind,
                TapPolygon = new[] { new Vector2(r.xMin + insetX, top), new Vector2(r.xMax - insetX, top), new Vector2(r.xMax - insetX, bottom), new Vector2(r.xMin + insetX, bottom) },
                Badge = new Vector2(c.x, top),                                 // CR-112: the plate hangs from the building's TOP centre
                NamePlate = new Vector2(c.x, top - 30f),
            };
            Vector2 approach = Approach(g, kind, anchor);
            b.WorkSpots = new[] { approach + new Vector2(-56f, 8f), approach + new Vector2(56f, 8f) };
            b.WorkRect = new Rect(approach.x - 90f, approach.y - 14f, 180f, 44f); b.HasWorkRect = true;
            return b;
        }

        /// <summary>The road node of a building: just in front of the footprint's bottom edge (the side the camera sees).</summary>
        public static Vector2 Approach(EmpireGrid g, string kind, Vector2Int anchor)
        {
            Vector2 c = g.FootprintCentre(kind, anchor); RectInt fp = g.Footprint(kind, anchor);
            return new Vector2(c.x, c.y + fp.height * g.CellHeight * 0.5f + 16f);
        }

        /// <summary>Roads: a minimum spanning tree over the buildings' approach points (everything connected) plus each building's two nearest neighbours (loops), as straight two-point roads that share their end nodes.</summary>
        public static LivingPaths BuildPaths(EmpireBaseMap map, EmpireGrid g, IDictionary<string, Vector2Int> anchors)
        {
            var paths = new LivingPaths();
            var keys = new List<string>(anchors.Keys); keys.Sort(System.StringComparer.Ordinal);
            var pts = new List<Vector2>();
            foreach (string k in keys) { paths.Buildings[k] = BuildOne(map, g, k, anchors[k]); pts.Add(Approach(g, k, anchors[k])); }
            var edges = new HashSet<long>();
            // Prim's MST
            var inTree = new bool[keys.Count]; if (keys.Count == 0) return paths;
            inTree[0] = true;
            for (int step = 1; step < keys.Count; step++)
            {
                int bi = -1, bj = -1; float best = float.MaxValue;
                for (int i = 0; i < keys.Count; i++)
                    if (inTree[i]) for (int j = 0; j < keys.Count; j++) if (!inTree[j]) { float d = (pts[i] - pts[j]).sqrMagnitude; if (d < best) { best = d; bi = i; bj = j; } }
                inTree[bj] = true; edges.Add(Key(bi, bj, keys.Count));
            }
            // two nearest neighbours each
            for (int i = 0; i < keys.Count; i++)
            {
                var order = new List<int>(); for (int j = 0; j < keys.Count; j++) if (j != i) order.Add(j);
                order.Sort((a, b) => (pts[i] - pts[a]).sqrMagnitude.CompareTo((pts[i] - pts[b]).sqrMagnitude));
                for (int n = 0; n < 2 && n < order.Count; n++) edges.Add(Key(i, order[n], keys.Count));
            }
            var blocks = new List<Rect>();
            foreach (string k in keys) blocks.Add(g.ScenePx(g.Footprint(k, anchors[k])));
            foreach (long e in edges)
            {
                int i = (int)(e / keys.Count), j = (int)(e % keys.Count);
                paths.Roads.Add(new LivingRoad { Name = "R_" + keys[i] + "_" + keys[j], Points = Route(pts[i], pts[j], blocks) });
            }
            return paths;
        }

        // ---- CR-131: a road never crosses a building footprint (every placed building keeps a clear approach)
        public static bool SegmentCrosses(Vector2 a, Vector2 b, Rect r)
        {
            int steps = Mathf.Max(2, Mathf.CeilToInt((b - a).magnitude / 4f));
            for (int s = 0; s <= steps; s++)
            {
                Vector2 p = Vector2.Lerp(a, b, s / (float)steps);
                if (p.x > r.xMin + 0.5f && p.x < r.xMax - 0.5f && p.y > r.yMin + 0.5f && p.y < r.yMax - 0.5f) return true;
            }
            return false;
        }

        public static bool PathCrosses(IList<Vector2> pts, IList<Rect> blocks)
        {
            for (int s = 0; s + 1 < pts.Count; s++) foreach (Rect r in blocks) if (SegmentCrosses(pts[s], pts[s + 1], r)) return true;
            return false;
        }

        /// <summary>The straight road when it is clear; else an elbow (horizontal then vertical, or the other way); else a detour along the clear lane below every footprint. Never changes the end points.</summary>
        public static Vector2[] Route(Vector2 a, Vector2 b, IList<Rect> blocks)
        {
            var straight = new[] { a, b };
            if (!PathCrosses(straight, blocks)) return straight;
            var e1 = new[] { a, new Vector2(b.x, a.y), b };
            if (!PathCrosses(e1, blocks)) return e1;
            var e2 = new[] { a, new Vector2(a.x, b.y), b };
            if (!PathCrosses(e2, blocks)) return e2;
            // a detour around the footprint corners (one or two waypoints, the shortest clear path)
            var corners = new List<Vector2>();
            foreach (Rect r in blocks)
            {
                corners.Add(new Vector2(r.xMin - 24f, r.yMin - 24f)); corners.Add(new Vector2(r.xMax + 24f, r.yMin - 24f));
                corners.Add(new Vector2(r.xMin - 24f, r.yMax + 24f)); corners.Add(new Vector2(r.xMax + 24f, r.yMax + 24f));
            }
            Vector2[] best = null; float bestLen = float.MaxValue;
            foreach (Vector2 w in corners)
            {
                var one = new[] { a, w, b }; float len = (w - a).magnitude + (b - w).magnitude;
                if (len < bestLen && !PathCrosses(one, blocks)) { best = one; bestLen = len; }
            }
            foreach (Vector2 w1 in corners)
                foreach (Vector2 w2 in corners)
                {
                    float len = (w1 - a).magnitude + (w2 - w1).magnitude + (b - w2).magnitude;
                    if (len >= bestLen) continue;
                    var two = new[] { a, w1, w2, b };
                    if (!PathCrosses(two, blocks)) { best = two; bestLen = len; }
                }
            if (best != null) return best;
            float low = 0f; foreach (Rect r in blocks) low = Mathf.Max(low, r.yMax);
            low += 24f;
            return new[] { a, new Vector2(a.x, low), new Vector2(b.x, low), b };
        }

        private static long Key(int a, int b, int n) => a < b ? (long)a * n + b : (long)b * n + a;
    }

    /// <summary>CR-114: what the bare-land scene needs, measured once (assets are fixed for the session): the flag, the map json, and the two textures that prove the art is in the build.</summary>
    public struct EmpireBaseSceneStatus
    {
        public bool FlagOn, MapJson, BaseTexture, CastleTexture;
        public EmpireBaseMap Map;
        /// <summary>CR-122: the Resources path of the ground that exists (the 3D ground, else the old base image); null when neither does.</summary>
        public string GroundRes;
        public bool Ready => FlagOn && MapJson && BaseTexture && CastleTexture;
        public override string ToString() => "flag=" + FlagOn + " mapJson=" + MapJson + " baseTexture=" + BaseTexture + " castleTexture=" + CastleTexture;
    }

    /// <summary>CR-109: the flag of the new bare-land scene. The old painted scene stays until the owner accepts the new one: on only when Config/empire_flags.json says "baseScene": true, or in a MOD_DEMO_DATA build (captures) unless "baseSceneInDemo": false. Also needs the base image, the map file and the Castle art (checked as TEXTURES: a sprite import quirk must not switch the scene off; <see cref="EmpireSpriteLoader"/> builds the sprite itself when needed).</summary>
    public static class EmpireBaseSceneFlag
    {
        private static EmpireBaseSceneStatus _status; private static bool _measured;

        public static EmpireBaseSceneStatus Inspect()
        {
            if (_measured) return _status;
            var s = new EmpireBaseSceneStatus();
            bool on = false, inDemo = true;
            TextAsset flags = Resources.Load<TextAsset>("Config/empire_flags");
            try
            {
                var root = EmpireJson.Obj(flags != null ? EmpireJson.Parse(flags.text) : null);
                if (root != null)
                {
                    if (root.TryGetValue("baseScene", out object b)) on = b is bool bb ? bb : EmpireJson.Num(b) > 0f;
                    if (root.TryGetValue("baseSceneInDemo", out object d)) inDemo = d is bool db ? db : EmpireJson.Num(d) > 0f;
                }
            }
            catch (System.Exception e) { Debug.LogWarning("[EmpireHome] empire_flags.json could not be read: " + e.Message); }
#if MOD_DEMO_DATA
            on |= inDemo;
#endif
            s.FlagOn = on;
            TextAsset mj = Resources.Load<TextAsset>("Config/empire_base_map");
            s.MapJson = mj != null;
            if (mj != null)
            {
                try { s.Map = EmpireBaseMap.Parse(mj.text); }
                catch (System.Exception e) { s.MapJson = false; Debug.LogWarning("[EmpireHome] empire_base_map.json could not be parsed: " + e.Message); }
            }
            if (s.Map != null)
            {
                s.GroundRes = s.Map.ResolveGroundRes(p => Resources.Load<Texture2D>(p) != null);
                s.BaseTexture = Resources.Load<Texture2D>(s.GroundRes) != null;                    // the 3D ground, or the old base image as the fallback
            }
            s.CastleTexture = Resources.Load<Texture2D>("UI/Empire/BuildingsV2/Castle") != null;
            _status = s; _measured = true;
            return s;
        }

        public static bool Active(out EmpireBaseMap map)
        {
            EmpireBaseSceneStatus s = Inspect();
            map = s.Ready ? s.Map : null;
            return s.Ready;
        }
    }

    /// <summary>CR-114: a Sprite for a Resources path even when the importer did not make one (a texture with a missing or odd sprite import): the Sprite import when it exists, else a sprite built from the Texture2D (full rect, bottom-centre pivot). Cached.</summary>
    public static class EmpireSpriteLoader
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        /// <summary>CR-398: drop the cached sprites (low memory); each one rebuilds on its next Load.</summary>
        public static void ClearCache() { Cache.Clear(); }
        public static int CachedCount => Cache.Count;

        public static Sprite Load(string path)
        {
            if (Cache.TryGetValue(path, out Sprite c) && c != null) return c;
            Sprite s = Resources.Load<Sprite>(path);
            if (s == null)
            {
                Texture2D tex = Resources.Load<Texture2D>(path);
                if (tex != null) { s = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0f), 100f, 0u, SpriteMeshType.FullRect); s.name = path + "_built"; }
            }
            if (s != null) Cache[path] = s;
            return s;
        }
    }

    /// <summary>
    /// CR-109: the profile-backed placement store (D310, VS-C <c>PlayerProfile.buildingPlacements</c>): a session dictionary seeded from the resolved layout, written through to the profile record of the building (and saved) ONLY by
    /// <see cref="Set"/>, which the build mode calls on Confirm. The record's gridX / gridY hold the footprint's top-left cell. The fixed Castle and Gate are never written (the save keeps its own fixed cells).
    /// </summary>
    public sealed class EmpireBasePlacementStore : IEmpirePlacementStore
    {
        private readonly Dictionary<string, Vector2Int> _map = new Dictionary<string, Vector2Int>();
        public int SetCount { get; private set; }
        public bool TryGet(string kind, out Vector2Int anchor) => _map.TryGetValue(kind, out anchor);
        public IReadOnlyCollection<string> Kinds => _map.Keys;
        public void Seed(string kind, Vector2Int anchor) => _map[kind] = anchor;

        public void Set(string kind, Vector2Int anchor)
        {
            _map[kind] = anchor; SetCount++;
            if (!EmpireGrid.IsFixed(kind)) WriteProfile(SaveManager.SaveData, kind, anchor);
        }

        /// <summary>The non-fixed placements a profile holds (empty when none), as footprint anchors.</summary>
        public static Dictionary<string, Vector2Int> ReadSaved(PlayerProfile profile)
        {
            var d = new Dictionary<string, Vector2Int>();
            if (profile?.buildingPlacements == null) return d;
            foreach (EmpireBuildingPlacement p in profile.buildingPlacements)
                if (p != null && !EmpireGrid.IsFixed(p.buildingId.ToString())) d[p.buildingId.ToString()] = new Vector2Int(p.gridX, p.gridY);
            return d;
        }

        public static void WriteProfile(PlayerProfile profile, string kind, Vector2Int anchor)
        {
            if (profile == null || !System.Enum.TryParse(kind, out EmpireBuildingKind id)) return;
            var list = new List<EmpireBuildingPlacement>(profile.buildingPlacements ?? new EmpireBuildingPlacement[0]);
            EmpireBuildingPlacement rec = list.Find(p => p != null && p.buildingId == id);
            if (rec == null) { rec = new EmpireBuildingPlacement(id, anchor.x, anchor.y); list.Add(rec); }
            else { rec.gridX = anchor.x; rec.gridY = anchor.y; }
            profile.buildingPlacements = list.ToArray();
            SaveManager.Save();
        }
    }
}
