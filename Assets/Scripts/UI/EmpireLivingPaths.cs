using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>EMP-2: a tiny recursive-descent JSON reader (objects -> Dictionary, arrays -> List, numbers -> double). JsonUtility cannot read the paths file's keyed objects.</summary>
    public static class EmpireJson
    {
        public static object Parse(string json)
        {
            int i = 0;
            object v = Value(json, ref i);
            return v;
        }

        private static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        private static object Value(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) return null;
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>(); i++;
                Ws(s, ref i);
                if (s[i] == '}') { i++; return d; }
                while (true)
                {
                    Ws(s, ref i); string k = Str(s, ref i); Ws(s, ref i); i++; // ':'
                    d[k] = Value(s, ref i); Ws(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    i++; return d; // '}'
                }
            }
            if (c == '[')
            {
                var l = new List<object>(); i++;
                Ws(s, ref i);
                if (s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(s, ref i)); Ws(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    i++; return l; // ']'
                }
            }
            if (c == '"') return Str(s, ref i);
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (s.Length - i >= 5 && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int st = i;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '-' || s[i] == '+' || s[i] == '.' || s[i] == 'e' || s[i] == 'E')) i++;
            return double.Parse(s.Substring(st, i - st), CultureInfo.InvariantCulture);
        }

        private static string Str(string s, ref int i)
        {
            var sb = new StringBuilder(); i++; // opening quote
            while (s[i] != '"')
            {
                if (s[i] == '\\')
                {
                    i++;
                    switch (s[i]) { case 'n': sb.Append('\n'); break; case 't': sb.Append('\t'); break; case 'u': sb.Append((char)System.Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; break; default: sb.Append(s[i]); break; }
                }
                else sb.Append(s[i]);
                i++;
            }
            i++; return sb.ToString();
        }

        public static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;
        public static List<object> Arr(object o) => o as List<object>;
        public static float Num(object o) => o is double d ? (float)d : 0f;
        public static Vector2 Vec(object o) { var a = Arr(o); return a != null && a.Count >= 2 ? new Vector2(Num(a[0]), Num(a[1])) : Vector2.zero; }
        public static Rect RectOf(object o) { var a = Arr(o); return a != null && a.Count >= 4 ? Rect.MinMaxRect(Num(a[0]), Num(a[1]), Num(a[2]), Num(a[3])) : default; }
    }

    public sealed class LivingRoad { public string Name; public Vector2[] Points; }
    public sealed class LivingJunction { public string Id; public Vector2 At; public List<string> Roads = new List<string>(); }
    public sealed class LivingBuilding
    {
        public string Key; public Vector2[] TapPolygon; public Vector2 Badge, NamePlate; public Vector2[] WorkSpots; public Rect WorkRect;
        public bool HasWorkRect;
    }

    /// <summary>
    /// EMP-2: the Empire paths file (Assets/Resources/Config/empire_paths.json, UX109 scene, fractions of 1920x1080): roads (polylines), junction nodes, buildings (tap polygon, badge and name-plate anchors,
    /// work spots, work rect) and waterfall rectangles. Plain data: the scene, the walkers and the debug overlay all read it; nothing is hard-coded in code.
    /// </summary>
    public sealed class LivingPaths
    {
        public const float SceneW = 1920f, SceneH = 1080f;
        public readonly List<LivingRoad> Roads = new List<LivingRoad>();
        public readonly List<LivingJunction> Junctions = new List<LivingJunction>();
        public readonly Dictionary<string, LivingBuilding> Buildings = new Dictionary<string, LivingBuilding>();
        public readonly List<Rect> Waterfalls = new List<Rect>();
        /// <summary>CR-195b: the waterfalls of the bare-land ground (empire_paths.json "baseMode"), scene px.</summary>
        public readonly List<Rect> BaseWaterfalls = new List<Rect>();

        public static Vector2 ToPx(Vector2 f) => new Vector2(f.x * SceneW, f.y * SceneH);

        public static LivingPaths Parse(string json)
        {
            var p = new LivingPaths();
            var root = EmpireJson.Obj(EmpireJson.Parse(json));
            if (root == null) return p;
            var roads = EmpireJson.Obj(root.TryGetValue("roads", out object ro) ? ro : null);
            if (roads != null)
                foreach (var kv in roads)
                {
                    var r = EmpireJson.Obj(kv.Value); var pts = EmpireJson.Arr(r != null && r.TryGetValue("points", out object pp) ? pp : null);
                    if (pts == null) continue;
                    var road = new LivingRoad { Name = kv.Key, Points = new Vector2[pts.Count] };
                    for (int i = 0; i < pts.Count; i++) road.Points[i] = ToPx(EmpireJson.Vec(pts[i]));
                    p.Roads.Add(road);
                }
            var jn = EmpireJson.Arr(root.TryGetValue("junctions", out object jo) ? jo : null);
            if (jn != null)
                foreach (object o in jn)
                {
                    var j = EmpireJson.Obj(o); if (j == null) continue;
                    var jj = new LivingJunction { Id = j["id"] as string, At = ToPx(EmpireJson.Vec(j["at"])) };
                    var cp = EmpireJson.Arr(j.TryGetValue("connects_polylines", out object c) ? c : null);
                    if (cp != null) foreach (object n in cp) jj.Roads.Add(n as string);
                    p.Junctions.Add(jj);
                }
            var bs = EmpireJson.Obj(root.TryGetValue("buildings", out object bo) ? bo : null);
            if (bs != null)
                foreach (var kv in bs)
                {
                    var b = EmpireJson.Obj(kv.Value); if (b == null) continue;
                    var lb = new LivingBuilding { Key = kv.Key };
                    var poly = EmpireJson.Arr(b.TryGetValue("tap_polygon", out object tp) ? tp : null);
                    lb.TapPolygon = new Vector2[poly != null ? poly.Count : 0];
                    for (int i = 0; i < lb.TapPolygon.Length; i++) lb.TapPolygon[i] = ToPx(EmpireJson.Vec(poly[i]));
                    lb.Badge = ToPx(EmpireJson.Vec(b.TryGetValue("badge_anchor", out object ba) ? ba : null));
                    lb.NamePlate = ToPx(EmpireJson.Vec(b.TryGetValue("name_plate_anchor", out object na) ? na : null));
                    var ws = EmpireJson.Arr(b.TryGetValue("work_spots", out object wo) ? wo : null);
                    lb.WorkSpots = new Vector2[ws != null ? ws.Count : 0];
                    for (int i = 0; i < lb.WorkSpots.Length; i++) lb.WorkSpots[i] = ToPx(EmpireJson.Vec(ws[i]));
                    var wr = EmpireJson.Obj(b.TryGetValue("work_rect", out object wro) ? wro : null);
                    if (wr != null && wr.TryGetValue("rect", out object rr))
                    {
                        Rect f = EmpireJson.RectOf(rr);
                        lb.WorkRect = Rect.MinMaxRect(f.xMin * SceneW, f.yMin * SceneH, f.xMax * SceneW, f.yMax * SceneH); lb.HasWorkRect = true;
                    }
                    p.Buildings[kv.Key] = lb;
                }
            var bm = EmpireJson.Obj(root.TryGetValue("baseMode", out object bmo) ? bmo : null);
            var bwf = EmpireJson.Arr(bm != null && bm.TryGetValue("waterfalls", out object bwo) ? bwo : null);
            if (bwf != null)
                foreach (object o in bwf)
                {
                    var w = EmpireJson.Obj(o); if (w == null || !w.TryGetValue("rect", out object r)) continue;
                    Rect f = EmpireJson.RectOf(r);
                    p.BaseWaterfalls.Add(Rect.MinMaxRect(f.xMin * SceneW, f.yMin * SceneH, f.xMax * SceneW, f.yMax * SceneH));
                }
            var wf = EmpireJson.Arr(root.TryGetValue("waterfalls", out object wfo) ? wfo : null);
            if (wf != null)
                foreach (object o in wf)
                {
                    var w = EmpireJson.Obj(o); if (w == null || !w.TryGetValue("rect", out object r)) continue;
                    Rect f = EmpireJson.RectOf(r);
                    p.Waterfalls.Add(Rect.MinMaxRect(f.xMin * SceneW, f.yMin * SceneH, f.xMax * SceneW, f.yMax * SceneH));
                }
            return p;
        }

        /// <summary>Point-in-polygon (even-odd) in scene pixels.</summary>
        public static bool Contains(Vector2[] poly, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) inside = !inside;
            return inside;
        }

        /// <summary>The building whose tap polygon holds the scene point (smallest polygon wins when they overlap); null when none.</summary>
        public LivingBuilding HitTest(Vector2 scenePx)
        {
            LivingBuilding best = null; float bestArea = float.MaxValue;
            foreach (LivingBuilding b in Buildings.Values)
            {
                if (b.TapPolygon.Length < 3 || !Contains(b.TapPolygon, scenePx)) continue;
                float a = Area(b.TapPolygon);
                if (a < bestArea) { bestArea = a; best = b; }
            }
            return best;
        }

        public static float Area(Vector2[] poly)
        {
            float a = 0f;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++) a += (poly[j].x + poly[i].x) * (poly[j].y - poly[i].y);
            return Mathf.Abs(a) * 0.5f;
        }
    }
}
