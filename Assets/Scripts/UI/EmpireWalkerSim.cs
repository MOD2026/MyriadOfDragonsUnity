using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    public enum WalkerKind { Villager, Worker, Soldier, Merchant, Cart, Scholar }

    public sealed class Walker
    {
        public WalkerKind Kind;
        public Vector2 Pos;            // scene pixels (feet)
        public Vector2 Heading = Vector2.down;
        public int Node, Prev, Next;   // graph node ids: where it is / came from / is walking to
        public float Speed;            // scene px per second
        public bool Working, Stationary;
        public float WorkLeft;         // seconds left of the work loop
        public string WorkAnim;        // "Worker_Hammering" ...
        public float AnimTime;         // drives the frame (walk cycle or work loop)
        public float Ramp = 1f;        // 0..1 speed ramp after a work stop (ease-out of the stop, ease-in of the departure)
        public float Alpha = 1f;       // EMP-6b: fades to 0 / 0.5 while the walker is under an occluder (120 ms each way)
    }

    /// <summary>
    /// EMP-2: the plain, testable walker simulation of the living Empire scene. It builds a graph from the paths file (road polylines, junction nodes inserted into the roads they join, one dead-end
    /// "spur" node per building work spot), spawns a budget of walkers and moves them with <see cref="Update"/>: each follows an edge at its type's speed, chooses the next edge at every node
    /// (never straight back unless it is a dead end) from a seeded random, and workers / soldiers / scholars stop for 3-6 s at a compatible work spot to play their work loop. No Unity scene objects
    /// and no allocations per update (arrays and preallocated walkers); a thin MonoBehaviour only supplies the clock and draws.
    /// </summary>
    public sealed class EmpireWalkerSim
    {
        public const float MergeRadius = 6f, SnapToRoadRadius = 18f, SpurRadius = 120f;
        public const float WorkMinSeconds = 3f, WorkMaxSeconds = 6f;

        public readonly List<Vector2> Nodes = new List<Vector2>();
        public readonly List<List<int>> Adjacent = new List<List<int>>();
        public readonly List<string> NodeBuilding = new List<string>();   // work-spot nodes name their building; road nodes are null
        public Walker[] Walkers = new Walker[0];
        public EmpireOccluderMap Occluders;                         // EMP-6b: optional; null = no under-fade
        private struct EdgeInfo { public int Road; public int A; public float TA, TB; }
        private readonly Dictionary<long, EdgeInfo> _edges = new Dictionary<long, EdgeInfo>();
        private readonly List<int> _nodeRoad = new List<int>();     // the road a node belongs to (spur nodes inherit their road node's), -1 = none
        private readonly List<float> _nodeT = new List<float>();    // that node's arclength fraction along its road
        private static long EdgeKey(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
        private readonly System.Random _rng;

        public EmpireWalkerSim(LivingPaths paths, int seed)
        {
            _rng = new System.Random(seed);
            if (paths != null) BuildGraph(paths);
        }

        // ---------------------------------------------------------------- graph
        private int AddNode(Vector2 p, bool merge, string building = null)
        {
            if (merge)
                for (int i = 0; i < Nodes.Count; i++)
                    if (NodeBuilding[i] == null && (Nodes[i] - p).sqrMagnitude <= MergeRadius * MergeRadius) return i;
            Nodes.Add(p); Adjacent.Add(new List<int>(3)); NodeBuilding.Add(building); _nodeRoad.Add(-1); _nodeT.Add(0f);
            return Nodes.Count - 1;
        }

        private void Connect(int a, int b)
        {
            if (a == b || Adjacent[a].Contains(b)) return;
            Adjacent[a].Add(b); Adjacent[b].Add(a);
        }

        /// <summary>The road's points with every junction that lists the road inserted at its nearest segment (within <see cref="SnapToRoadRadius"/>), so crossing roads really share a node.</summary>
        private static List<Vector2> WithJunctions(LivingRoad road, List<LivingJunction> junctions)
        {
            var pts = new List<Vector2>(road.Points);
            foreach (LivingJunction j in junctions)
            {
                if (!j.Roads.Contains(road.Name)) continue;
                float best = SnapToRoadRadius * SnapToRoadRadius; int seg = -1;
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    float d = SqDistToSegment(j.At, pts[i], pts[i + 1]);
                    if (d < best) { best = d; seg = i; }
                }
                if (seg < 0) continue;
                if ((pts[seg] - j.At).sqrMagnitude <= MergeRadius * MergeRadius || (pts[seg + 1] - j.At).sqrMagnitude <= MergeRadius * MergeRadius) continue; // already a vertex there
                pts.Insert(seg + 1, j.At);
            }
            return pts;
        }

        public static float SqDistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a; float len = ab.sqrMagnitude;
            float t = len < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / len);
            return (a + ab * t - p).sqrMagnitude;
        }

        private void BuildGraph(LivingPaths paths)
        {
            for (int roadIndex = 0; roadIndex < paths.Roads.Count; roadIndex++)
            {
                LivingRoad road = paths.Roads[roadIndex];
                List<Vector2> pts = WithJunctions(road, paths.Junctions);
                float total = 0f; for (int i = 1; i < pts.Count; i++) total += (pts[i] - pts[i - 1]).magnitude;
                float cum = 0f; int prev = -1; float prevT = 0f;
                for (int i = 0; i < pts.Count; i++)
                {
                    if (i > 0) cum += (pts[i] - pts[i - 1]).magnitude;
                    float tHere = total > 0f ? cum / total : 0f;
                    int id = AddNode(pts[i], true);
                    if (_nodeRoad[id] < 0) { _nodeRoad[id] = roadIndex; _nodeT[id] = tHere; }
                    if (prev >= 0 && prev != id)
                    {
                        Connect(prev, id);
                        long key = EdgeKey(prev, id);
                        if (!_edges.ContainsKey(key)) _edges[key] = new EdgeInfo { Road = roadIndex, A = prev, TA = prevT, TB = tHere };
                    }
                    prev = id; prevT = tHere;
                }
            }
            int roadNodes = Nodes.Count;
            foreach (var kv in paths.Buildings)
                foreach (Vector2 spot in kv.Value.WorkSpots)
                {
                    int nearest = -1; float best = SpurRadius * SpurRadius;
                    for (int i = 0; i < roadNodes; i++)
                    {
                        float d = (Nodes[i] - spot).sqrMagnitude;
                        if (d < best) { best = d; nearest = i; }
                    }
                    if (nearest < 0) continue;
                    int spur = AddNode(spot, false, kv.Key);
                    Connect(nearest, spur);
                    _nodeRoad[spur] = _nodeRoad[nearest]; _nodeT[spur] = _nodeT[nearest];     // a work stop shares its road node's occlusion
                }
        }

        // ---------------------------------------------------------------- rules (plain, testable)
        // EMP-3: walk speed matched to the stride: one 8-frame walk cycle at 12 fps covers 40 scene px (the sheet's stride), so the feet do not skate.
        public const float StridePx = 22f * 1.6f, WalkFps = 12f, FramesPerCycle = 8f;   // EMP-6a: the stride shrank with the figures (40 x 0.55), so speed drops by the same factor and the feet do not slide
        public const float BaseSpeed = StridePx * WalkFps / FramesPerCycle;   // 60 px/s
        /// <summary>CR-475: config multiplier on every walker speed (empire_ambient.json npc.speed).</summary>
        public static float SpeedScale = 1f;

        public static float SpeedFor(WalkerKind kind)
        {
            switch (kind)
            {
                case WalkerKind.Worker: return BaseSpeed * 0.85f;
                case WalkerKind.Soldier: return BaseSpeed * 1.1f;
                case WalkerKind.Merchant: return BaseSpeed * 0.9f;
                case WalkerKind.Cart: return BaseSpeed * 1.2f;
                case WalkerKind.Scholar: return 0f;
                default: return BaseSpeed;
            }
        }

        /// <summary>The work loop a kind plays at a building's work spot, or null when it does not work there (walkers that cannot work never enter a spur).</summary>
        public static string WorkAnimFor(WalkerKind kind, string building, System.Random rng)
        {
            switch (kind)
            {
                case WalkerKind.Soldier: return building == "Barracks" || building == "TrainingGrounds" || building == "Gate" ? "Soldier_Drilling" : null;
                case WalkerKind.Worker:
                    if (building == "Quarry" || building == "Storage") return rng.Next(2) == 0 ? "Worker_CarryingCrate" : "Worker_Hammering";
                    if (building == "Barracks" || building == "Gate" || building == "Embassy" || building == "GuildHall" || building == "Prison") return "Worker_Hammering";
                    return null;
                default: return null;
            }
        }

        /// <summary>Row of a 4-direction sheet from a heading in scene pixels (y down): 0 down-left, 1 down-right, 2 up-left, 3 up-right (the order the AE-27 sheets were made in; CC12 verified on the merchant sheet: rows 0-1 show faces, rows 2-3 show the pack from behind).</summary>
        public static int DirectionRow(Vector2 heading) => (heading.y < 0f ? 2 : 0) + (heading.x < 0f ? 0 : 1);

        /// <summary>Single-row sheets (Worker_Walk) face one way: mirror them when the heading goes the other way.</summary>
        public static bool MirrorSingleRow(Vector2 heading) => heading.x < 0f;

        // ---------------------------------------------------------------- walkers
        /// <summary>Creates <paramref name="count"/> walkers (a mix of villagers, workers, soldiers, merchants and the odd cart) at random places on the road graph, plus the stationary scholars at the Academy / Tree.</summary>
        public void Spawn(int count, LivingPaths paths)
        {
            var list = new List<Walker>();
            if (Nodes.Count > 1)
                for (int i = 0; i < count; i++)
                {
                    WalkerKind kind = PickKind(i);
                    int start = RandomRoadNode(); if (start < 0) break;
                    var w = new Walker { Kind = kind, Node = start, Prev = start, Speed = SpeedFor(kind) * (0.9f + 0.2f * (float)_rng.NextDouble()), Pos = Nodes[start], AnimTime = (float)_rng.NextDouble() * 4f };
                    PickNext(w);
                    if (w.Next != w.Node) { w.Pos = Vector2.Lerp(Nodes[w.Node], Nodes[w.Next], (float)_rng.NextDouble()); w.Heading = (Nodes[w.Next] - Nodes[w.Node]).normalized; }
                    list.Add(w);
                }
            if (paths != null)
                foreach (string key in new[] { "Academy", "TreeOfKnowledge" })
                    if (paths.Buildings.TryGetValue(key, out LivingBuilding b) && b.WorkSpots.Length > 0)
                        list.Add(new Walker { Kind = WalkerKind.Scholar, Stationary = true, Working = true, WorkAnim = "Scholar_Reading", Pos = b.WorkSpots[0], AnimTime = (float)_rng.NextDouble() * 4f });
            Walkers = list.ToArray();
        }

        private WalkerKind PickKind(int i)
        {
            if (i % 9 == 8) return WalkerKind.Cart;
            switch (i % 5) { case 0: return WalkerKind.Villager; case 1: return WalkerKind.Worker; case 2: return WalkerKind.Soldier; case 3: return WalkerKind.Merchant; default: return WalkerKind.Villager; }
        }

        private int RandomRoadNode()
        {
            for (int tries = 0; tries < 32; tries++)
            {
                int n = _rng.Next(Nodes.Count);
                if (NodeBuilding[n] == null && Adjacent[n].Count > 0) return n;
            }
            return -1;
        }

        private bool CanEnter(Walker w, int node)
        {
            string b = NodeBuilding[node];
            return b == null || WorkAnimFor(w.Kind, b, _rng) != null;
        }

        private void PickNext(Walker w)
        {
            List<int> adj = Adjacent[w.Node];
            int count = 0, pick = -1;
            for (int i = 0; i < adj.Count; i++)           // reservoir pick among the edges that lead somewhere new (no allocation)
            {
                int n = adj[i];
                if (n == w.Prev && adj.Count > 1) continue;
                if (!CanEnter(w, n)) continue;
                count++;
                if (_rng.Next(count) == 0) pick = n;
            }
            if (pick < 0)                                  // dead end (or only the way back): turn around
            {
                pick = w.Prev != w.Node && CanEnter(w, w.Prev) ? w.Prev : (adj.Count > 0 ? adj[0] : w.Node);
            }
            w.Next = pick;
        }

        private void Arrive(Walker w)
        {
            w.Prev = w.Node; w.Node = w.Next;
            string b = NodeBuilding[w.Node];
            if (b != null)
            {
                string anim = WorkAnimFor(w.Kind, b, _rng);
                if (anim != null)
                {
                    w.Working = true; w.WorkAnim = anim; w.AnimTime = 0f;
                    w.WorkLeft = WorkMinSeconds + (WorkMaxSeconds - WorkMinSeconds) * (float)_rng.NextDouble();
                    return;
                }
            }
            PickNext(w);
        }

        /// <summary>EMP-6b: the alpha a walker should have right now: where it is along its current road (an edge's arclength fractions, interpolated by progress; a work stop uses its road node's fraction).</summary>
        public float TargetAlpha(Walker w)
        {
            if (Occluders == null || w.Stationary) return 1f;
            int road; float t;
            if (!w.Working && w.Next != w.Node && _edges.TryGetValue(EdgeKey(w.Node, w.Next), out EdgeInfo e))
            {
                float len = (Nodes[w.Next] - Nodes[w.Node]).magnitude, u = len > 1e-4f ? Mathf.Clamp01((w.Pos - Nodes[w.Node]).magnitude / len) : 0f;
                float tFrom = w.Node == e.A ? e.TA : e.TB, tTo = w.Node == e.A ? e.TB : e.TA;
                road = e.Road; t = Mathf.Lerp(tFrom, tTo, u);
            }
            else { road = _nodeRoad[w.Node]; t = _nodeT[w.Node]; }
            return road < 0 ? 1f : Occluders.AlphaAt(road, t);
        }

        public void Update(float dt)
        {
            for (int i = 0; i < Walkers.Length; i++)
            {
                Walker w = Walkers[i];
                w.AnimTime += dt;
                w.Alpha = Mathf.MoveTowards(w.Alpha, TargetAlpha(w), dt / 0.12f);               // 120 ms fade out / in
                if (w.Stationary) continue;
                if (w.Working)
                {
                    w.WorkLeft -= dt;
                    if (w.WorkLeft <= 0f) { w.Working = false; w.WorkAnim = null; w.Ramp = 0f; PickNext(w); }
                    continue;
                }
                if (w.Ramp < 1f) w.Ramp = Mathf.Min(1f, w.Ramp + dt / 0.5f);
                if (w.Next == w.Node) { PickNext(w); continue; }
                Vector2 target = Nodes[w.Next], d = target - w.Pos;
                float dist = d.magnitude;
                float ease = Mathf.Lerp(0.3f, 1f, w.Ramp);                                   // ease in after a work stop
                if (NodeBuilding[w.Next] != null && dist < 40f) ease *= Mathf.Lerp(0.35f, 1f, dist / 40f); // ease out into a work stop
                float step = w.Speed * SpeedScale * ease * dt;
                if (dist <= step) { w.Pos = target; Arrive(w); }
                else { Vector2 h = d / dist; w.Pos += h * step; w.Heading = h; }
            }
        }

        // ---------------------------------------------------------------- keeping the screen populated (EMP-3)
        private bool InRect(Vector2 p, Rect r) => p.x >= r.xMin && p.x <= r.xMax && p.y >= r.yMin && p.y <= r.yMax;

        private int RandomRoadNodeIn(Rect window, bool inside)
        {
            for (int tries = 0; tries < 60; tries++)
            {
                int n = _rng.Next(Nodes.Count);
                if (NodeBuilding[n] == null && Adjacent[n].Count > 0 && InRect(Nodes[n], window) == inside) return n;
            }
            return -1;
        }

        /// <summary>CR-374: walkers are spread along the road, not clumped: a new placement keeps at least this many scene px from every other moving walker (best effort).</summary>
        public const float MinSpacing = 130f;

        private bool Crowded(Vector2 p, Walker self)
        {
            if (Walkers == null) return false;
            float r2 = MinSpacing * MinSpacing;
            for (int i = 0; i < Walkers.Length; i++) { Walker o = Walkers[i]; if (o == null || o == self || o.Stationary) continue; if ((o.Pos - p).sqrMagnitude < r2) return true; }
            return false;
        }

        private int SpreadNodeIn(Rect window, Walker self)
        {
            int best = -1;
            for (int tries = 0; tries < 14; tries++)
            {
                int n = RandomRoadNodeIn(window, true); if (n < 0) break;
                if (!Crowded(Nodes[n], self)) return n;
            }
            return -1;      // no free spot: fewer walkers on screen rather than a clump
        }

        private void PlaceAt(Walker w, int node)
        {
            w.Node = w.Prev = w.Next = node; w.Pos = Nodes[node]; w.Working = false; w.WorkAnim = null; w.Ramp = 1f;
            PickNext(w);
            if (w.Next != w.Node) w.Heading = (Nodes[w.Next] - Nodes[node]).normalized;
        }

        /// <summary>Counts the walkers inside <paramref name="window"/>; when fewer than <paramref name="min"/> are there, moves walkers from outside onto road nodes inside it; when more than <paramref name="max"/>, moves the extras away. Returns the count after.</summary>
        public int EnsureVisible(Rect window, int min, int max)
        {
            for (int i = 0; i < Walkers.Length; i++)      // CR-374: a visible walker that stands on top of an earlier one is moved to a free spot (or out of the window): no clumps
            {
                Walker w = Walkers[i];
                if (w.Stationary || !InRect(w.Pos, window)) continue;
                bool crowded = false;
                for (int j = 0; j < i && !crowded; j++) { Walker o = Walkers[j]; if (!o.Stationary && InRect(o.Pos, window) && (o.Pos - w.Pos).sqrMagnitude < MinSpacing * MinSpacing) crowded = true; }
                if (!crowded) continue;
                int n = SpreadNodeIn(window, w); if (n < 0) n = RandomRoadNodeIn(window, false); if (n >= 0) PlaceAt(w, n);
            }
            int inside = 0;
            for (int i = 0; i < Walkers.Length; i++) if (!Walkers[i].Stationary && InRect(Walkers[i].Pos, window)) inside++;
            for (int i = 0; i < Walkers.Length && inside < min; i++)
            {
                Walker w = Walkers[i];
                if (w.Stationary || InRect(w.Pos, window)) continue;
                int n = SpreadNodeIn(window, w); if (n < 0) break;
                PlaceAt(w, n); inside++;
            }
            for (int i = 0; i < Walkers.Length && inside > max; i++)
            {
                Walker w = Walkers[i];
                if (w.Stationary || !InRect(w.Pos, window)) continue;
                int n = RandomRoadNodeIn(window, false); if (n < 0) break;
                PlaceAt(w, n); inside--;
            }
            return inside;
        }
    }
}
