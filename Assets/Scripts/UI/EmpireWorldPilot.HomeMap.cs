using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// P2509 (BS P2505 section 1, docs/ROUND3_DESIGN_SPEC_2026-11-25.md): the plan of the Empire Home map in SCREEN pixels of the 1920 x 1080 default camera. Pure data and geometry (no scene): the district centres of the 11 building kinds, the one main road (72 px wide) with its 42 px branches,
    /// the forest and cliff border, and the filler lattice that keeps every unoccupied band under 180 px. The scene builders (EmpireWorldPilot.BuildHomeMapLayout) convert these screen points to the ground through the camera (HomeScreenTargetToGround: a ray from the default
    /// camera onto the ground plane), the same conversion the buildings use, so a road ends at the door of the building it serves.
    /// </summary>
    public static class EmpireHomeMapPlan
    {
        public static readonly Rect Playable = new Rect(48f, 78f, 1824f, 922f);
        public const float MainRoadWidth = 72f, BranchWidth = 42f, MaxEmptyBand = 180f, BorderBand = 120f;

        /// <summary>The 11 districts: building kind to its centre on the default camera (the spec table).</summary>
        public static readonly KeyValuePair<string, Vector2>[] Districts =
        {
            new KeyValuePair<string, Vector2>("Castle", new Vector2(960f, 500f)),
            new KeyValuePair<string, Vector2>("Barracks", new Vector2(610f, 470f)), new KeyValuePair<string, Vector2>("Gate", new Vector2(420f, 650f)),
            new KeyValuePair<string, Vector2>("Storage", new Vector2(1280f, 440f)), new KeyValuePair<string, Vector2>("Quarry", new Vector2(1510f, 600f)),
            new KeyValuePair<string, Vector2>("Academy", new Vector2(850f, 260f)), new KeyValuePair<string, Vector2>("TreeOfKnowledge", new Vector2(1120f, 250f)),
            new KeyValuePair<string, Vector2>("TrainingGrounds", new Vector2(710f, 760f)), new KeyValuePair<string, Vector2>("Prison", new Vector2(1010f, 790f)),
            new KeyValuePair<string, Vector2>("Embassy", new Vector2(1370f, 780f)), new KeyValuePair<string, Vector2>("GuildHall", new Vector2(1640f, 690f)),
        };

        /// <summary>Clear radius of a building on the screen (px): the Castle footprint is 260 x 220, the rest are smaller.</summary>
        public static float ClearRadius(string kind) => kind == "Castle" ? 150f : 105f;

        public static Vector2 CentreOf(string kind) { foreach (var kv in Districts) if (kv.Key == kind) return kv.Value; return Vector2.zero; }

        /// <summary>The closest point of a polyline to <paramref name="p"/>.</summary>
        public static Vector2 NearestOnPolyline(Vector2[] line, Vector2 p)
        {
            Vector2 best = line[0]; float bestD = float.MaxValue;
            for (int i = 0; i + 1 < line.Length; i++)
            {
                Vector2 a = line[i], b = line[i + 1], ab = b - a; float t = ab.sqrMagnitude < 0.0001f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                Vector2 q = a + ab * t; float d = (q - p).sqrMagnitude; if (d < bestD) { bestD = d; best = q; }
            }
            return best;
        }

        /// <summary>P2664: one road segment of the grid layout (screen px, y down): its two ends and width. <see cref="Clip"/> segments are cut where they pass under another building's pad (they never cross a building); a branch ends at its building's centre.</summary>
        public readonly struct RoadSeg
        {
            public readonly Vector2 A, B; public readonly float Width; public readonly bool Clip;
            public RoadSeg(Vector2 a, Vector2 b, float width, bool clip) { A = a; B = b; Width = width; Clip = clip; }
        }

        /// <summary>P2664: the road layout. A rectangular PLAZA RING round the Castle (the main avenue, 60 px), four axis-aligned spokes from its side centres (west and east along y 500, north and south along x 960; 60 px), and a short straight 40 px branch from the ring or a spoke to the centre of every other building: every segment is horizontal or vertical, none ends in empty ground (a spoke ends at a junction or a building centre).</summary>
        public static readonly RoadSeg[] Roads = BuildRoads();
        private static RoadSeg[] BuildRoads()
        {
            const float av = MainRoadWidth, br = BranchWidth; var r = new List<RoadSeg>();
            Vector2 c = CentreOf("Castle"); float x0 = c.x - 190f, x1 = c.x + 190f, y0 = c.y - 160f, y1 = c.y + 160f;
            r.Add(new RoadSeg(new Vector2(x0, y0), new Vector2(x1, y0), av, false)); r.Add(new RoadSeg(new Vector2(x1, y0), new Vector2(x1, y1), av, false));
            r.Add(new RoadSeg(new Vector2(x1, y1), new Vector2(x0, y1), av, false)); r.Add(new RoadSeg(new Vector2(x0, y1), new Vector2(x0, y0), av, false));
            Vector2 gate = CentreOf("Gate"), guild = CentreOf("GuildHall"), academy = CentreOf("Academy"), tree = CentreOf("TreeOfKnowledge"), prison = CentreOf("Prison");
            // P2671: no spoke runs under a pad any more (the old clipped spokes left stubs either side of Barracks and Storage): west and east spokes END at their building (an L into its centre) and the Gate and Guild Hall hang off the ring / Quarry
            Vector2 barracks = CentreOf("Barracks"), storage = CentreOf("Storage");
            r.Add(new RoadSeg(new Vector2(x0, c.y), new Vector2(barracks.x, c.y), av, false)); r.Add(new RoadSeg(new Vector2(barracks.x, c.y), barracks, av, false));      // west spoke: ring -> Barracks
            r.Add(new RoadSeg(new Vector2(x1, c.y), new Vector2(storage.x, c.y), av, false)); r.Add(new RoadSeg(new Vector2(storage.x, c.y), storage, av, false));      // east spoke: ring -> Storage
            r.Add(new RoadSeg(new Vector2(c.x, y0), new Vector2(c.x, Mathf.Min(academy.y, tree.y) - 5f), av, false));      // north spoke: to the Academy / Tree junction
            r.Add(new RoadSeg(new Vector2(c.x, y1), new Vector2(c.x, prison.y), av, false));       // south spoke: to the Prison row
            r.Add(new RoadSeg(new Vector2(c.x, academy.y), academy, br, false)); r.Add(new RoadSeg(new Vector2(c.x, tree.y), tree, br, false));
            r.Add(new RoadSeg(new Vector2(c.x, prison.y), prison, br, false));
            r.Add(new RoadSeg(new Vector2(x0, gate.y), gate, br, false));      // Gate: straight west off the ring's west side
            Vector2 quarry = CentreOf("Quarry"); r.Add(new RoadSeg(new Vector2(x1, quarry.y), quarry, br, false));      // Quarry: straight east off the ring's east side
            r.Add(new RoadSeg(quarry, new Vector2(guild.x, quarry.y), br, false)); r.Add(new RoadSeg(new Vector2(guild.x, quarry.y), guild, br, false));      // Guild Hall: on from the Quarry, then straight down
            Vector2 train = CentreOf("TrainingGrounds"), emb = CentreOf("Embassy");
            r.Add(new RoadSeg(new Vector2(x0, y1), new Vector2(x0, train.y), br, false)); r.Add(new RoadSeg(new Vector2(x0, train.y), train, br, false));      // SW: down the ring's west side, then straight in
            r.Add(new RoadSeg(new Vector2(x1, y1), new Vector2(x1, emb.y), br, false)); r.Add(new RoadSeg(new Vector2(x1, emb.y), emb, br, false));            // SE: the same on the east side
            return r.ToArray();
        }

        /// <summary>The visible parts of a road segment: a <see cref="RoadSeg.Clip"/> segment loses the stretches under any pad other than the Castle's.</summary>
        public static List<KeyValuePair<Vector2, Vector2>> VisibleParts(RoadSeg seg)
        {
            var cuts = new List<Vector2>();
            if (seg.Clip)
                foreach (var kv in Districts)
                {
                    if (kv.Key == "Castle") continue;
                    Vector2 d = seg.B - seg.A, f = seg.A - kv.Value; float rad = ClearRadius(kv.Key) * 0.95f, a = Vector2.Dot(d, d), b = 2f * Vector2.Dot(f, d), cc = Vector2.Dot(f, f) - rad * rad, disc = b * b - 4f * a * cc;
                    if (a < 0.0001f || disc <= 0f) continue; float sq = Mathf.Sqrt(disc); float t0 = (-b - sq) / (2f * a), t1 = (-b + sq) / (2f * a);
                    if (t1 <= 0f || t0 >= 1f) continue; cuts.Add(new Vector2(Mathf.Clamp01(t0), Mathf.Clamp01(t1)));
                }
            cuts.Sort((l, r) => l.x.CompareTo(r.x));
            var parts = new List<KeyValuePair<Vector2, Vector2>>(); float cur = 0f;
            foreach (Vector2 cut in cuts) { if (cut.x > cur + 0.001f) parts.Add(new KeyValuePair<Vector2, Vector2>(Vector2.Lerp(seg.A, seg.B, cur), Vector2.Lerp(seg.A, seg.B, cut.x))); cur = Mathf.Max(cur, cut.y); }
            if (cur < 0.999f) parts.Add(new KeyValuePair<Vector2, Vector2>(Vector2.Lerp(seg.A, seg.B, cur), seg.B));
            return parts;
        }

        /// <summary>Distance from a point to a segment.</summary>
        public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a; float t = ab.sqrMagnitude < 0.0001f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude); return (a + ab * t - p).magnitude;
        }

        /// <summary>True when the point is covered by a building, a road or one of the extra circles (x, y = centre, z = radius).</summary>
        public static bool Occupied(Vector2 p, float margin, IList<Vector3> extra)
        {
            foreach (var kv in Districts) if ((p - kv.Value).magnitude < ClearRadius(kv.Key) + margin) return true;
            foreach (RoadSeg seg in Roads) if (DistanceToSegment(p, seg.A, seg.B) < seg.Width * 0.5f + margin) return true;
            if (extra != null) foreach (Vector3 c in extra) if ((p - new Vector2(c.x, c.y)).magnitude < c.z + margin) return true;
            return false;
        }

        /// <summary>The filler lattice: prop centres on a jittered grid (spacing under the empty-band limit) over the playable area, skipping what is already occupied. Deterministic.</summary>
        public static List<Vector2> FillerPoints(float spacing = 150f)
        {
            var pts = new List<Vector2>();
            int ix = 0;
            for (float x = Playable.xMin + spacing * 0.5f; x < Playable.xMax; x += spacing, ix++)
            {
                int iy = 0;
                for (float y = Playable.yMin + spacing * 0.5f; y < Playable.yMax; y += spacing, iy++)
                {
                    Vector2 p = new Vector2(x + (Hash(ix, iy, 1) - 0.5f) * spacing * 0.35f, y + (Hash(ix, iy, 2) - 0.5f) * spacing * 0.35f);
                    if (!Occupied(p, 36f, null)) pts.Add(p);
                }
            }
            return pts;
        }

        /// <summary>The widest unoccupied band, in px: the largest side of a square (grid sampled at 10 px) inside the playable area that touches no building, road, water or prop (radius <paramref name="propRadius"/> around each point). The plan keeps it at or under <see cref="MaxEmptyBand"/>.</summary>
        public static float LargestEmptySquare(IList<Vector2> props, float propRadius)
        {
            const float step = 10f; int nx = Mathf.FloorToInt(Playable.width / step), ny = Mathf.FloorToInt(Playable.height / step);
            var extra = new List<Vector3>(); foreach (Vector2 q in props) extra.Add(new Vector3(q.x, q.y, propRadius));
            var free = new bool[nx, ny];
            for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) free[i, j] = !Occupied(new Vector2(Playable.xMin + (i + 0.5f) * step, Playable.yMin + (j + 0.5f) * step), 0f, extra);
            var dp = new int[nx, ny]; int best = 0;
            for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++)
            {
                if (!free[i, j]) { dp[i, j] = 0; continue; }
                dp[i, j] = (i == 0 || j == 0) ? 1 : 1 + Mathf.Min(dp[i - 1, j], Mathf.Min(dp[i, j - 1], dp[i - 1, j - 1]));
                if (dp[i, j] > best) best = dp[i, j];
            }
            return best * step;
        }

        public static float Hash(int i, int j, int salt) { float v = Mathf.Sin(i * 12.9898f + j * 78.233f + salt * 37.719f) * 43758.5453f; return v - Mathf.Floor(v); }
    }

    public sealed partial class EmpireWorldPilot
    {
        private static readonly string[] HomeMapTrees = { "ET_Prop_Tree_1", "ET_Prop_Tree_2", "ET_Prop_Tree_3" };
        private static readonly string[] HomeMapExtra = { "ET_Prop_Tree_4", "ET_Prop_Tree_2", "ET_Prop_Bush_2", "ET_Prop_Tree_3", "ET_Prop_Boulder_2", "ET_Prop_Bush_3", "ET_Prop_Tree_1", "ET_Prop_Fence_1" };
        private static readonly string[] HomeMapRocks = { "ET_Prop_Boulder_1", "ET_Prop_Boulder_2", "ET_Prop_Rocks" };
        public int HomeMapRoadSegments { get; private set; }
        public int HomeMapProps { get; private set; }
        public float HomeMapLargestEmptyPx { get; private set; }
        private Material _roadEdgeMaterial;

        /// <summary>P2509: the whole map plan on the ground: the road network (one 72 px main road, 42 px branches), the forest and cliff border and the filler props. Called after the buildings stand; it never moves a building and never touches a tap target.</summary>
        private void BuildHomeMapLayout(Transform root)
        {
            var map = new GameObject("HomeMapLayout").transform; map.SetParent(root, false);
            HomeMapRoadSegments = BuildHomeRoadNetwork(map);
            {   // P2541: a second ground tone: a soft lighter grass patch around every district and a sandy pad under its building (the ground was one flat olive)
                Material padMat = HomeTintedKitMaterial("UI/HomeMapKit/Building_Pad", new Color(0.78f, 0.74f, 0.60f, 0.78f), "PadSoft");      // P2687: a little translucent and cooler, so it sits in the ground
                Material softDirt = HomeSoftDiscMaterial(new Color(0.30f, 0.22f, 0.12f, 0.95f)), softShadow = HomeSoftDiscMaterial(new Color(0.02f, 0.02f, 0.03f, 0.62f)), softVerge = HomeSoftDiscMaterial(new Color(0.33f, 0.34f, 0.18f, 0.85f));
                // P2598: the light-green district patches are removed
                foreach (KeyValuePair<string, Vector2> d in EmpireHomeMapPlan.Districts)
                {
                    float clear = EmpireHomeMapPlan.ClearRadius(d.Key);
                    AddHomeKitQuad(map, "Skirt_" + d.Key, d.Value, clear * 2.05f, 0.030f, softDirt);      // P2664: a feathered dirt skirt (soft alpha edge) so the pad grows out of the ground
                    AddHomeKitQuad(map, "Contact_" + d.Key, d.Value + new Vector2(0f, 10f), clear * 1.30f, 0.032f, softShadow);      // P2664: a soft dark contact shadow under the building
                    AddHomeKitQuad(map, "Pad_" + d.Key, d.Value, clear * 0.95f * 1.15f, 0.034f, padMat);      // P2597: the kit pad, 1.15 x the footprint
                    AddHomeKitQuad(map, "Verge_" + d.Key, d.Value, clear * 1.45f, 0.036f, softVerge);      // P2687: a feathered ground-coloured verge OVER the pad's rim, so the pad's edge dissolves into the field instead of reading as a dirt disc
                }
                // P2687: ground cover round every pad (bushes, rocks, boulders at 1.25-1.5 x the footprint, never on a road), so the pads grow out of the field
                int cover = 0;
                foreach (KeyValuePair<string, Vector2> d in EmpireHomeMapPlan.Districts)
                {
                    float clear = EmpireHomeMapPlan.ClearRadius(d.Key);
                    for (int k = 0; k < 9; k++)
                    {
                        float ang = (k + EmpireHomeMapPlan.Hash(cover, k, 41) * 0.5f) * (Mathf.PI * 2f / 9f), rad = clear * (1.22f + 0.28f * EmpireHomeMapPlan.Hash(k, cover, 43));
                        Vector2 p = d.Value + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * 0.8f) * rad;
                        if (p.x < EmpireHomeMapPlan.Playable.xMin || p.x > EmpireHomeMapPlan.Playable.xMax || p.y < EmpireHomeMapPlan.Playable.yMin || p.y > EmpireHomeMapPlan.Playable.yMax) continue;
                        bool blocked = false;
                        foreach (EmpireHomeMapPlan.RoadSeg seg in EmpireHomeMapPlan.Roads) if (EmpireHomeMapPlan.DistanceToSegment(p, seg.A, seg.B) < seg.Width * 0.5f + 22f) { blocked = true; break; }
                        if (!blocked) foreach (KeyValuePair<string, Vector2> o in EmpireHomeMapPlan.Districts) if (o.Key != d.Key && (p - o.Value).magnitude < EmpireHomeMapPlan.ClearRadius(o.Key) * 1.1f) { blocked = true; break; }
                        if (blocked) continue;
                        string[] set = EmpireHomeMapPlan.Hash(cover, k, 47) > 0.55f ? HomeMapRocks : HomeMapExtra; string piece = set[(cover + k) % set.Length];
                        float size = 46f + 20f * EmpireHomeMapPlan.Hash(k, cover, 53);
                        if (CreateHomeTerrainPiece(map, "PadCover_" + d.Key + "_" + k, piece, new Rect(p.x - size * 0.5f, p.y - size * 0.5f, size, size), 0.040f)) cover++;
                    }
                }
            }
            int props = 0; var placed = new List<Vector2>();
            // the forest border: upper left and upper right (outer 120 px band and the corners), the cliff edge down both sides
            props += PlaceHomeMapRing(map, "Forest", HomeMapTrees, new Rect(48f, 78f, 440f, 260f), 110f, 118f, placed);
            props += PlaceHomeMapRing(map, "Forest", HomeMapTrees, new Rect(1432f, 78f, 440f, 260f), 110f, 118f, placed);
            props += PlaceHomeMapRing(map, "Cliff", HomeMapRocks, new Rect(48f, 340f, 120f, 420f), 140f, 112f, placed);
            props += PlaceHomeMapRing(map, "Cliff", HomeMapRocks, new Rect(1752f, 340f, 120f, 660f), 140f, 112f, placed);
            // P2598: the right third and the top left carry a denser mixed ring (trees, bushes, boulders, fences)
            props += PlaceHomeMapRing(map, "ExtraR1", HomeMapExtra, new Rect(1440f, 250f, 330f, 380f), 88f, 120f, placed);
            props += PlaceHomeMapRing(map, "ExtraR2", HomeMapExtra, new Rect(1500f, 640f, 260f, 400f), 88f, 120f, placed);
            props += PlaceHomeMapRing(map, "ExtraTR", HomeMapExtra, new Rect(1100f, 90f, 640f, 150f), 88f, 120f, placed);      // P2634: the empty top right
            props += PlaceHomeMapRing(map, "ExtraL", HomeMapExtra, new Rect(200f, 590f, 190f, 130f), 88f, 120f, placed);      // P2642: the freed spot at the middle left gets plain ground and a prop or two
            props += PlaceHomeMapRing(map, "ExtraTL", HomeMapExtra, new Rect(40f, 90f, 420f, 300f), 88f, 120f, placed);
            // the filler lattice: every other unoccupied gap
            List<Vector2> fillers = EmpireHomeMapPlan.FillerPoints(150f); int fi = 0;
            foreach (Vector2 p in fillers)
            {
                bool nearPlaced = false; foreach (Vector2 q in placed) if ((q - p).magnitude < 96f) { nearPlaced = true; break; }
                if (nearPlaced) continue;
                bool rock = EmpireHomeMapPlan.Hash(fi, 3, 9) > 0.62f; string[] set = rock ? HomeMapRocks : HomeMapTrees; string piece = set[fi % set.Length]; float size = rock ? 84f : 104f;
                if (CreateHomeTerrainPiece(map, "MapFill_" + fi, piece, new Rect(p.x - size * 0.5f, p.y - size * 0.5f, size, size), 0.029f)) { props++; placed.Add(p); }
                fi++;
            }
            HomeMapProps = props; HomeMapLargestEmptyPx = EmpireHomeMapPlan.LargestEmptySquare(placed, 52f);
            Debug.Log("[HOMEMAP] roads=" + HomeMapRoadSegments + " props=" + props + " largestEmptySquare=" + HomeMapLargestEmptyPx.ToString("0") + "px (limit " + EmpireHomeMapPlan.MaxEmptyBand + ") camera=default yaw " + PilotCameraMath.YawDegrees + " pitch " + PilotCameraMath.PitchDegrees + " fov " + PilotCameraMath.Fov);
        }

        private int PlaceHomeMapRing(Transform map, string tag, string[] pieces, Rect area, float spacing, float size, List<Vector2> placed)
        {
            int n = 0, k = 0;
            for (float y = area.yMin + spacing * 0.5f; y < area.yMax; y += spacing)
                for (float x = area.xMin + spacing * 0.5f; x < area.xMax; x += spacing, k++)
                {
                    Vector2 p = new Vector2(x + (EmpireHomeMapPlan.Hash(k, 1, 5) - 0.5f) * 36f, y + (EmpireHomeMapPlan.Hash(k, 2, 5) - 0.5f) * 36f);
                    if (EmpireHomeMapPlan.Occupied(p, 30f, null) || p.x < EmpireHomeMapPlan.Playable.xMin || p.x > EmpireHomeMapPlan.Playable.xMax) continue;
                    if (CreateHomeTerrainPiece(map, "Map" + tag + "_" + k, pieces[k % pieces.Length], new Rect(p.x - size * 0.5f, p.y - size * 0.5f, size, size), 0.029f)) { n++; placed.Add(p); }
                }
            return n;
        }

        // ---------------------------------------------------------------- roads
        private int BuildHomeRoadNetwork(Transform map)
        {
            var roads = new GameObject("HomeRoads").transform; roads.SetParent(map, false);
            int n = 0, k = 0;
            foreach (EmpireHomeMapPlan.RoadSeg seg in EmpireHomeMapPlan.Roads)
                foreach (var part in EmpireHomeMapPlan.VisibleParts(seg)) { CreateHomeRoadStrip(roads, "Road_" + k++, part.Key, part.Value, seg.Width); n++; }
            return n;
        }

        /// <summary>A flat road strip of <paramref name="widthPx"/> screen px between two screen points, laid on the ground (a darker kerb strip 10 px wider underneath). The four corners go through the camera, so the road keeps its screen width and ends where the building door is.</summary>
        private void CreateHomeRoadStrip(Transform root, string name, Vector2 a, Vector2 b, float widthPx)
        {
            Vector2 d = b - a; if (d.magnitude < 0.5f) return; Vector2 nrm = new Vector2(-d.y, d.x).normalized;
            Vector2 half = nrm * (widthPx * 0.5f);
            Vector3 p0 = HomeScreenTargetToGround(a - half), p1 = HomeScreenTargetToGround(a + half), p2 = HomeScreenTargetToGround(b - half), p3 = HomeScreenTargetToGround(b + half);
            float y = Mathf.Max(Mathf.Max(TerrainHeight(p0.x, p0.z), TerrainHeight(p1.x, p1.z)), Mathf.Max(TerrainHeight(p2.x, p2.z), TerrainHeight(p3.x, p3.z))) + 0.07f; p0.y = p1.y = p2.y = p3.y = y;
            float along = d.magnitude / (widthPx * 4f);      // P2597: the strip is 4:1 (1024 x 256), so one repeat is four widths long; V runs across the road
            {      // P2671: the darker kerb: the same kit strip, 12 px wider, tinted dark and laid just under the road, so the road has a defined edge
                Vector2 kh = nrm * (widthPx * 0.5f + 6f);
                Vector3 k0 = HomeScreenTargetToGround(a - kh), k1 = HomeScreenTargetToGround(a + kh), k2 = HomeScreenTargetToGround(b - kh), k3 = HomeScreenTargetToGround(b + kh);
                k0.y = k1.y = k2.y = k3.y = y - 0.012f;
                AddHomeUvQuad(root, name + "_Kerb", k0, k1, k2, k3, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(along, 0f), new Vector2(along, 1f), HomeTintedKitMaterial("UI/HomeMapKit/Road_Strip_Seamless", new Color(0.22f, 0.15f, 0.09f, 1f), "RoadKerb"));
            }
            AddHomeUvQuad(root, name, p0, p1, p2, p3, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(along, 0f), new Vector2(along, 1f), HomeKitMaterial("UI/HomeMapKit/Road_Strip_Seamless", new Color(0.78f, 0.6f, 0.4f, 1f)));      // the kit's own road texture at its natural colour
        }

        private void AddHomeUvQuad(Transform root, string name, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3, Material mat)
        {
            var mesh = new Mesh { name = name, vertices = new[] { p0, p1, p2, p3 }, uv = new[] { u0, u1, u2, u3 }, triangles = new[] { 0, 2, 1, 1, 2, 3 } }; mesh.RecalculateBounds(); _owned.Add(mesh);
            var go = new GameObject(name); go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; go.layer = root.gameObject.layer;
        }

        /// <summary>P2597: a kit sprite quad on the ground: a square of 2 x halfPx screen px around the centre, through the camera (the same conversion the buildings use).</summary>
        private void AddHomeKitQuad(Transform root, string name, Vector2 centrePx, float halfPx, float lift, Material mat)
        {
            Vector3 p0 = HomeScreenTargetToGround(centrePx + new Vector2(-halfPx, -halfPx)), p1 = HomeScreenTargetToGround(centrePx + new Vector2(halfPx, -halfPx)), p2 = HomeScreenTargetToGround(centrePx + new Vector2(-halfPx, halfPx)), p3 = HomeScreenTargetToGround(centrePx + new Vector2(halfPx, halfPx));
            float y = Mathf.Max(Mathf.Max(TerrainHeight(p0.x, p0.z), TerrainHeight(p1.x, p1.z)), Mathf.Max(TerrainHeight(p2.x, p2.z), TerrainHeight(p3.x, p3.z))) + lift; p0.y = p1.y = p2.y = p3.y = y;
            AddHomeUvQuad(root, name, p0, p1, p2, p3, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f), mat);
        }

        private Texture2D _softDiscTex;
        /// <summary>P2664: a plain material with a radial alpha falloff (solid centre, zero at the rim): contact shadows and dirt skirts with no hard edge.</summary>
        private Material HomeSoftDiscMaterial(Color tint)
        {
            if (_softDiscTex == null)
            {
                const int N = 64; _softDiscTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; _owned.Add(_softDiscTex);
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f; float d = Mathf.Sqrt(dx * dx + dy * dy); float a = 1f - Mathf.SmoothStep(0.35f, 1f, d); _softDiscTex.SetPixel(x, y, new Color(1f, 1f, 1f, a)); }
                _softDiscTex.Apply();
            }
            var m = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard")) { color = tint, mainTexture = _softDiscTex }; _owned.Add(m); return m;
        }

        private readonly Dictionary<string, Material> _homeKitMaterials = new Dictionary<string, Material>();
        /// <summary>P2671: the same kit texture with its own tint (HomeKitMaterial ignores the colour once the texture loads), cached under <paramref name="key"/>.</summary>
        private Material HomeTintedKitMaterial(string resource, Color tint, string key)
        {
            if (_homeKitMaterials.TryGetValue(key, out Material cached)) return cached;
            Texture2D tex = Resources.Load<Texture2D>(resource);
            var m = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard")) { color = tint }; if (tex != null) m.mainTexture = tex;
            _owned.Add(m); _homeKitMaterials[key] = m; return m;
        }

        private Material HomeKitMaterial(string resource, Color fallback)
        {
            if (_homeKitMaterials.TryGetValue(resource, out Material cached)) return cached;
            Texture2D tex = Resources.Load<Texture2D>(resource);
            var m = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard")) { color = tex != null ? Color.white : fallback }; if (tex != null) m.mainTexture = tex;
            _owned.Add(m); _homeKitMaterials[resource] = m; return m;
        }

        private void AddHomeRoadQuad(Transform root, string name, Vector2 a, Vector2 b, Vector2 half, float lift, Material mat)
        {
            Vector3 p0 = HomeScreenTargetToGround(a - half), p1 = HomeScreenTargetToGround(a + half), p2 = HomeScreenTargetToGround(b - half), p3 = HomeScreenTargetToGround(b + half);
            float y = Mathf.Max(Mathf.Max(TerrainHeight(p0.x, p0.z), TerrainHeight(p1.x, p1.z)), Mathf.Max(TerrainHeight(p2.x, p2.z), TerrainHeight(p3.x, p3.z))) + lift; p0.y = p1.y = p2.y = p3.y = y;
            var mesh = new Mesh { name = name, vertices = new[] { p0, p1, p2, p3 }, uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one }, triangles = new[] { 0, 2, 1, 1, 2, 3 } }; mesh.RecalculateBounds(); _owned.Add(mesh);
            var go = new GameObject(name); go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; go.layer = root.gameObject.layer;
        }

        private void CreateHomeRoadDisc(Transform root, string name, Vector2 centrePx, float radiusPx)
        {
            AddHomeDisc(root, name + "_Kerb", centrePx, radiusPx + 5f, 0.064f, RoadEdgeMaterial());
            AddHomeDisc(root, name, centrePx, radiusPx, 0.07f, RoadMaterial());
        }

        private void AddHomeDisc(Transform root, string name, Vector2 centrePx, float radiusPx, float lift, Material mat)
        {
            const int seg = 16; var v = new Vector3[seg + 1]; var tris = new int[seg * 3]; v[0] = HomeScreenTargetToGround(centrePx); float y = TerrainHeight(v[0].x, v[0].z) + lift; v[0].y = y;
            for (int i = 0; i < seg; i++)
            {
                float ang = i * Mathf.PI * 2f / seg; Vector3 q = HomeScreenTargetToGround(centrePx + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * radiusPx); q.y = y; v[i + 1] = q;
                int t = i * 3; tris[t] = 0; tris[t + 1] = i + 1; tris[t + 2] = i == seg - 1 ? 1 : i + 2;
            }
            var mesh = new Mesh { name = name, vertices = v, triangles = tris }; mesh.RecalculateBounds(); _owned.Add(mesh);
            var go = new GameObject(name); go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; go.layer = root.gameObject.layer;
        }

        private Material RoadEdgeMaterial()
        {
            if (_roadEdgeMaterial != null) return _roadEdgeMaterial;
            _roadEdgeMaterial = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard")) { color = new Color(0.20f, 0.14f, 0.09f, 0.98f) }; _owned.Add(_roadEdgeMaterial); return _roadEdgeMaterial;
        }
    }
}
