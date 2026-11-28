using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-101: the logical snapped grid of the Empire (scene pixels, top-left origin, y down). Cell size, origin, size and per-building footprints are read from Assets/Resources/Config/empire_grid.json,
    /// so the UX tile size can change them without code. Plain data and pure methods; hidden outside build mode (the view decides when to draw it).
    /// </summary>
    public sealed class EmpireGrid
    {
        public float CellSize = 64f, CellHeight = 64f;          // CR-109: cells may be flattened (an isometric land: 120 x 60); CellHeight defaults to CellSize
        public Vector2 Origin = Vector2.zero;
        public int Cols = 30, Rows = 17;
        public Vector2Int DefaultFootprint = new Vector2Int(2, 2);
        public readonly Dictionary<string, Vector2Int> Footprints = new Dictionary<string, Vector2Int>();
        /// <summary>CR-131 (D394): the default layout of a NEW profile, from the json "defaultLayout" (top-left anchor cells): only Castle, Gate and Barracks. Empty = the grid file has none (the old scan is used).</summary>
        public readonly Dictionary<string, Vector2Int> DefaultAnchors = new Dictionary<string, Vector2Int>();
        /// <summary>CR-109 (D353): the BUILDABLE cells, from the "mask" list of cell rects [x0,y0,x1,y1] (x1,y1 exclusive) in the same json. Empty = no mask (every cell is buildable). One source of truth for the build mode, the default layout and the save migration.</summary>
        public readonly HashSet<Vector2Int> Mask = new HashSet<Vector2Int>();
        public bool HasMask => Mask.Count > 0;
        public bool IsBuildableCell(int x, int y) => !HasMask || Mask.Contains(new Vector2Int(x, y));
        public bool IsBuildable(RectInt fp) { for (int x = fp.xMin; x < fp.xMax; x++) for (int y = fp.yMin; y < fp.yMax; y++) if (!IsBuildableCell(x, y)) return false; return true; }
        public static readonly string[] FixedKinds = { "Castle", "Gate" };

        public static bool IsFixed(string kind) => kind == "Castle" || kind == "Gate";

        public static EmpireGrid Parse(string json)
        {
            var g = new EmpireGrid();
            var root = EmpireJson.Obj(string.IsNullOrEmpty(json) ? null : EmpireJson.Parse(json));
            if (root == null) return g;
            if (root.TryGetValue("cellSize", out object cs)) g.CellSize = g.CellHeight = Mathf.Max(8f, EmpireJson.Num(cs));
            if (root.TryGetValue("cellHeight", out object ch)) g.CellHeight = Mathf.Max(8f, EmpireJson.Num(ch));
            if (root.TryGetValue("origin", out object o)) g.Origin = EmpireJson.Vec(o);
            if (root.TryGetValue("cols", out object c)) g.Cols = Mathf.Max(1, (int)EmpireJson.Num(c));
            if (root.TryGetValue("rows", out object r)) g.Rows = Mathf.Max(1, (int)EmpireJson.Num(r));
            var mask = EmpireJson.Arr(root.TryGetValue("mask", out object mk) ? mk : null);
            if (mask != null)
                foreach (object maskRect in mask)
                {
                    Rect mr = EmpireJson.RectOf(maskRect);
                    for (int mx = Mathf.RoundToInt(mr.xMin); mx < Mathf.RoundToInt(mr.xMax); mx++) for (int my = Mathf.RoundToInt(mr.yMin); my < Mathf.RoundToInt(mr.yMax); my++) g.Mask.Add(new Vector2Int(mx, my));
                }
            var dl = EmpireJson.Obj(root.TryGetValue("defaultLayout", out object dlo) ? dlo : null);
            if (dl != null) foreach (var kv in dl) { Vector2 v = EmpireJson.Vec(kv.Value); g.DefaultAnchors[kv.Key] = new Vector2Int(Mathf.RoundToInt(v.x), Mathf.RoundToInt(v.y)); }
            var fp = EmpireJson.Obj(root.TryGetValue("footprints", out object f) ? f : null);
            if (fp != null)
                foreach (var kv in fp)
                {
                    Vector2 v = EmpireJson.Vec(kv.Value); var cells = new Vector2Int(Mathf.Max(1, (int)v.x), Mathf.Max(1, (int)v.y));
                    if (kv.Key == "default") g.DefaultFootprint = cells; else g.Footprints[kv.Key] = cells;
                }
            return g;
        }

        public Vector2Int FootprintOf(string kind) => Footprints.TryGetValue(kind, out Vector2Int f) ? f : DefaultFootprint;
        public Vector2Int CellOf(Vector2 scenePx) => new Vector2Int(Mathf.FloorToInt((scenePx.x - Origin.x) / CellSize), Mathf.FloorToInt((scenePx.y - Origin.y) / CellHeight));
        public Vector2 CellMin(Vector2Int cell) => Origin + new Vector2(cell.x * CellSize, cell.y * CellHeight);
        public bool InGrid(RectInt r) => r.xMin >= 0 && r.yMin >= 0 && r.xMax <= Cols && r.yMax <= Rows;

        /// <summary>The footprint rectangle (in cells) of <paramref name="kind"/> whose top-left cell is <paramref name="anchor"/>.</summary>
        public RectInt Footprint(string kind, Vector2Int anchor) { Vector2Int f = FootprintOf(kind); return new RectInt(anchor.x, anchor.y, f.x, f.y); }

        /// <summary>The anchor that centres the footprint under a scene point (snapped: the result is always a whole cell).</summary>
        public Vector2Int AnchorUnder(string kind, Vector2 scenePx)
        {
            Vector2Int f = FootprintOf(kind), c = CellOf(scenePx);
            return new Vector2Int(c.x - f.x / 2, c.y - f.y / 2);
        }

        public Rect ScenePx(RectInt cells) => new Rect(CellMin(new Vector2Int(cells.xMin, cells.yMin)), new Vector2(cells.width * CellSize, cells.height * CellHeight));
        public Vector2 FootprintCentre(string kind, Vector2Int anchor) => ScenePx(Footprint(kind, anchor)).center;

        public static bool Overlaps(RectInt a, RectInt b) => a.xMin < b.xMax && b.xMin < a.xMax && a.yMin < b.yMax && b.yMin < a.yMax;
    }

    /// <summary>CR-100/101: where the buildings stand, as a top-left anchor cell per building kind. The profile-backed implementation is a TODO (see <see cref="InMemoryEmpirePlacementStore"/>).</summary>
    public interface IEmpirePlacementStore
    {
        bool TryGet(string kind, out Vector2Int anchor);
        void Set(string kind, Vector2Int anchor);
        IReadOnlyCollection<string> Kinds { get; }
    }

    /// <summary>
    /// CR-101: in-memory placement store. TODO (profile-backed): a PlayerProfile.buildingPlacements implementation (VS-C landed that array, but its grid is a provisional 16x16 with one cell per building and a
    /// legacy table that does not match the painted layout) - wiring it is blocked on the UX grid / tile size decision; until then placement lives for the session only.
    /// </summary>
    public sealed class InMemoryEmpirePlacementStore : IEmpirePlacementStore
    {
        private readonly Dictionary<string, Vector2Int> _map = new Dictionary<string, Vector2Int>();
        public int SetCount { get; private set; }                                    // writes since creation (a test reads it: drag must not write)
        public bool TryGet(string kind, out Vector2Int anchor) => _map.TryGetValue(kind, out anchor);
        public void Set(string kind, Vector2Int anchor) { _map[kind] = anchor; SetCount++; }
        public IReadOnlyCollection<string> Kinds => _map.Keys;
        /// <summary>Seeds the starting layout without counting as a save.</summary>
        public void Seed(string kind, Vector2Int anchor) => _map[kind] = anchor;
    }

    public enum BuildModeState { Idle, Placing, Moving }
    public enum PlacementCheck { Ok, OutOfGrid, Overlap, OnFixed, FixedBuilding, NotPlaceable, NotBuildable }

    /// <summary>
    /// CR-101: the build / move state machine. Idle, Placing(kind) (a building that has no cell yet) or Moving(kind) (a placed building picked up). The ghost anchor follows the pointer but NOTHING is saved
    /// until <see cref="Confirm"/>, and an invalid ghost cannot be confirmed. Castle and Gate are fixed. Placement never grants or charges anything: this class has no wallet, level or timer access at all.
    /// </summary>
    public sealed class EmpireBuildMode
    {
        public readonly EmpireGrid Grid;
        private readonly IEmpirePlacementStore _store;
        public bool Enabled { get; private set; }
        public BuildModeState State { get; private set; } = BuildModeState.Idle;
        public string Kind { get; private set; }
        public Vector2Int Ghost { get; private set; }
        private Vector2Int _origin;                                                  // where a Moving building stood when picked up
        /// <summary>CR-109: optional land mask: a footprint (in cells) must satisfy it, otherwise the placement is <see cref="PlacementCheck.NotBuildable"/>. Null = every cell is buildable.</summary>
        public System.Func<RectInt, bool> Buildable;
        public System.Action<string, Vector2Int> Confirmed;                          // fired after the save (kind, new anchor)

        public EmpireBuildMode(EmpireGrid grid, IEmpirePlacementStore store) { Grid = grid; _store = store; }

        public void SetEnabled(bool on) { if (!on) Cancel(); Enabled = on; }

        public PlacementCheck Check(string kind, Vector2Int anchor)
        {
            if (kind == null) return PlacementCheck.NotPlaceable;
            if (EmpireGrid.IsFixed(kind)) return PlacementCheck.FixedBuilding;
            RectInt fp = Grid.Footprint(kind, anchor);
            if (!Grid.InGrid(fp)) return PlacementCheck.OutOfGrid;
            if (Buildable != null && !Buildable(fp)) return PlacementCheck.NotBuildable;
            PlacementCheck result = PlacementCheck.Ok;
            foreach (string other in _store.Kinds)
            {
                if (other == kind || !_store.TryGet(other, out Vector2Int oa)) continue;
                if (!EmpireGrid.Overlaps(fp, Grid.Footprint(other, oa))) continue;
                if (EmpireGrid.IsFixed(other)) return PlacementCheck.OnFixed;       // the Castle / Gate cells win over an ordinary overlap
                result = PlacementCheck.Overlap;
            }
            return result;
        }

        public PlacementCheck GhostCheck => State == BuildModeState.Idle ? PlacementCheck.NotPlaceable : Check(Kind, Ghost);
        public bool CanConfirm => State != BuildModeState.Idle && GhostCheck == PlacementCheck.Ok;

        /// <summary>Starts placing a building that has no cell yet (not fixed, not already placed).</summary>
        public bool BeginPlacing(string kind, Vector2Int startAnchor)
        {
            if (!Enabled || State != BuildModeState.Idle || EmpireGrid.IsFixed(kind) || _store.TryGet(kind, out _)) return false;
            State = BuildModeState.Placing; Kind = kind; Ghost = startAnchor; return true;
        }

        /// <summary>Picks up a placed, non-fixed building. The building keeps its saved cell until Confirm.</summary>
        public bool BeginMoving(string kind)
        {
            if (!Enabled || State != BuildModeState.Idle || EmpireGrid.IsFixed(kind) || !_store.TryGet(kind, out Vector2Int a)) return false;
            State = BuildModeState.Moving; Kind = kind; _origin = a; Ghost = a; return true;
        }

        /// <summary>The ghost follows a scene point, snapped to whole cells. Never saves.</summary>
        public void MoveGhostTo(Vector2 scenePx) { if (State != BuildModeState.Idle) Ghost = Grid.AnchorUnder(Kind, scenePx); }
        public void SetGhostAnchor(Vector2Int anchor) { if (State != BuildModeState.Idle) Ghost = anchor; }

        /// <summary>Saves (the ONLY write) and returns to Idle, only when the ghost is valid; an invalid ghost returns false and changes nothing.</summary>
        public bool Confirm()
        {
            if (!CanConfirm) return false;
            string kind = Kind; Vector2Int at = Ghost;
            _store.Set(kind, at); State = BuildModeState.Idle; Kind = null;
            Confirmed?.Invoke(kind, at);
            return true;
        }

        /// <summary>Drops the ghost; a Moving building stays where it was. No write.</summary>
        public void Cancel() { State = BuildModeState.Idle; Kind = null; }

        public Vector2Int OriginAnchor => _origin;
    }

    /// <summary>CR-101: pure helper - the building's anchors shifted by a delta, so a confirmed move carries its tap polygon, badge, name plate, work spots and work rect (the walker approach anchors).</summary>
    public static class EmpireLayoutMath
    {
        public static LivingBuilding Offset(LivingBuilding b, Vector2 d)
        {
            var c = new LivingBuilding { Key = b.Key, Badge = b.Badge + d, NamePlate = b.NamePlate + d, HasWorkRect = b.HasWorkRect };
            c.TapPolygon = new Vector2[b.TapPolygon != null ? b.TapPolygon.Length : 0];
            for (int i = 0; i < c.TapPolygon.Length; i++) c.TapPolygon[i] = b.TapPolygon[i] + d;
            c.WorkSpots = new Vector2[b.WorkSpots != null ? b.WorkSpots.Length : 0];
            for (int i = 0; i < c.WorkSpots.Length; i++) c.WorkSpots[i] = b.WorkSpots[i] + d;
            c.WorkRect = new Rect(b.WorkRect.position + d, b.WorkRect.size);
            return c;
        }

        /// <summary>The scene-pixel delta of a building between its painted anchor and its current anchor (cell difference x cell size).</summary>
        public static Vector2 Delta(EmpireGrid g, Vector2Int painted, Vector2Int current) => new Vector2((current.x - painted.x) * g.CellSize, (current.y - painted.y) * g.CellHeight);
    }
}
