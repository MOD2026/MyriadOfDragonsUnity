using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// EMP-6b: the per-road "under the occluder" ranges (Assets/Resources/Config/empire_occluders.json): for each road, arclength-fraction ranges [t0, t1] where a walker is hidden (under_hidden) or half
    /// hidden (under_partial) by the occluder layers drawn above the walkers. Plain data and a pure query: <see cref="AlphaAt"/>. The hidden share of a road is capped at <see cref="MaxHiddenShare"/> (60 percent):
    /// several roads were traced over building bodies, so beyond that share the extra ranges only count as partial.
    /// </summary>
    public sealed class EmpireOccluderMap
    {
        public const float MaxHiddenShare = 0.6f, HiddenAlpha = 0f, PartialAlpha = 0.5f;

        private readonly List<Vector2>[] _hidden, _partial;
        public int RoadCount => _hidden.Length;

        public EmpireOccluderMap(int roadCount)
        {
            _hidden = new List<Vector2>[roadCount]; _partial = new List<Vector2>[roadCount];
            for (int i = 0; i < roadCount; i++) { _hidden[i] = new List<Vector2>(); _partial[i] = new List<Vector2>(); }
        }

        /// <summary>Reads occluders.json; <paramref name="roadNames"/> is the road order of <see cref="LivingPaths.Roads"/> (the file is keyed by road name).</summary>
        public static EmpireOccluderMap Parse(string json, IList<string> roadNames)
        {
            var map = new EmpireOccluderMap(roadNames.Count);
            var root = EmpireJson.Obj(EmpireJson.Parse(json));
            var roads = EmpireJson.Obj(root != null && root.TryGetValue("roads", out object r) ? r : null);
            if (roads == null) return map;
            for (int i = 0; i < roadNames.Count; i++)
            {
                if (!roads.TryGetValue(roadNames[i], out object ro)) continue;
                var road = EmpireJson.Obj(ro); if (road == null) continue;
                map.Set(i, ReadRanges(road, "under_hidden"), ReadRanges(road, "under_partial"));
            }
            return map;
        }

        private static List<Vector2> ReadRanges(Dictionary<string, object> road, string key)
        {
            var list = new List<Vector2>();
            var arr = EmpireJson.Arr(road.TryGetValue(key, out object o) ? o : null);
            if (arr != null) foreach (object e in arr) { Vector2 v = EmpireJson.Vec(e); if (v.y > v.x) list.Add(v); }
            list.Sort((a, b) => a.x.CompareTo(b.x));
            return list;
        }

        /// <summary>Stores a road's ranges, applying the 60 percent cap: hidden ranges are kept in order until their total reaches the cap; the part beyond it becomes partial.</summary>
        public void Set(int roadIndex, List<Vector2> hidden, List<Vector2> partial)
        {
            _hidden[roadIndex].Clear(); _partial[roadIndex].Clear();
            float used = 0f;
            foreach (Vector2 h in hidden)
            {
                float len = h.y - h.x, room = MaxHiddenShare - used;
                if (room <= 0f) { _partial[roadIndex].Add(h); continue; }
                if (len <= room) { _hidden[roadIndex].Add(h); used += len; }
                else { _hidden[roadIndex].Add(new Vector2(h.x, h.x + room)); _partial[roadIndex].Add(new Vector2(h.x + room, h.y)); used = MaxHiddenShare; }
            }
            _partial[roadIndex].AddRange(partial);
        }

        /// <summary>The target alpha of a walker at arclength fraction <paramref name="t"/> (0..1) of road <paramref name="roadIndex"/>: 0 under_hidden, 0.5 under_partial, otherwise 1. Unknown roads give 1.</summary>
        public float AlphaAt(int roadIndex, float t)
        {
            if (roadIndex < 0 || roadIndex >= _hidden.Length) return 1f;
            List<Vector2> h = _hidden[roadIndex];
            for (int i = 0; i < h.Count; i++) if (t >= h[i].x && t <= h[i].y) return HiddenAlpha;
            List<Vector2> p = _partial[roadIndex];
            for (int i = 0; i < p.Count; i++) if (t >= p[i].x && t <= p[i].y) return PartialAlpha;
            return 1f;
        }

        public IReadOnlyList<Vector2> Hidden(int roadIndex) => roadIndex >= 0 && roadIndex < _hidden.Length ? _hidden[roadIndex] : null;
        public IReadOnlyList<Vector2> Partial(int roadIndex) => roadIndex >= 0 && roadIndex < _partial.Length ? _partial[roadIndex] : null;
    }
}
