using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-108: one effect layer of one building (a row of Config/empire_building_fx.json). Anchors are FRACTIONS of the building's bounds, so the effect follows the building when it moves.</summary>
    public sealed class EmpireFxEntry
    {
        public string Effect = "strip";                  // strip | sheet | pulse | motes | puffs
        public string Res;                               // resource path (strip / sheet)
        public string Fallback;                          // for a sheet that is not in the project yet: pulse | motes | puffs | none
        public float Ax = 0.5f, Ay = 0.5f;               // anchor as fractions of the building bounds (0,0 = top-left)
        public float Size = 48f, Fps = 8f;               // px height of a frame; frames per second
        public float Period = 2.4f, Min = 0.25f, Max = 0.7f;   // pulse / puff cycle seconds and alpha range
        public int Count = 6; public float Spread = 60f; // motes / puffs
        public Color Tint = Color.white;
    }

    /// <summary>CR-108: the building -> effects table (Assets/Resources/Config/empire_building_fx.json). Plain data: at most <see cref="MaxLayersPerBuilding"/> layers per building are ever used, and <see cref="GlobalCap"/> layers animate at once.</summary>
    public sealed class EmpireBuildingFxTable
    {
        public int MaxLayersPerBuilding = 3, GlobalCap = 24;
        public readonly Dictionary<string, List<EmpireFxEntry>> Buildings = new Dictionary<string, List<EmpireFxEntry>>();

        public static EmpireBuildingFxTable Parse(string json)
        {
            var t = new EmpireBuildingFxTable();
            var root = EmpireJson.Obj(string.IsNullOrEmpty(json) ? null : EmpireJson.Parse(json));
            if (root == null) return t;
            if (root.TryGetValue("maxLayersPerBuilding", out object m)) t.MaxLayersPerBuilding = Mathf.Max(1, (int)EmpireJson.Num(m));
            if (root.TryGetValue("globalCap", out object g)) t.GlobalCap = Mathf.Max(1, (int)EmpireJson.Num(g));
            var bs = EmpireJson.Obj(root.TryGetValue("buildings", out object b) ? b : null);
            if (bs == null) return t;
            foreach (var kv in bs)
            {
                var list = new List<EmpireFxEntry>(); var arr = EmpireJson.Arr(kv.Value);
                if (arr == null) continue;
                foreach (object o in arr)
                {
                    var e = EmpireJson.Obj(o); if (e == null) continue;
                    var fx = new EmpireFxEntry();
                    if (e.TryGetValue("effect", out object v)) fx.Effect = v as string ?? fx.Effect;
                    if (e.TryGetValue("res", out v)) fx.Res = v as string;
                    if (e.TryGetValue("fallback", out v)) fx.Fallback = v as string;
                    if (e.TryGetValue("ax", out v)) fx.Ax = EmpireJson.Num(v);
                    if (e.TryGetValue("ay", out v)) fx.Ay = EmpireJson.Num(v);
                    if (e.TryGetValue("size", out v)) fx.Size = EmpireJson.Num(v);
                    if (e.TryGetValue("fps", out v)) fx.Fps = EmpireJson.Num(v);
                    if (e.TryGetValue("period", out v)) fx.Period = Mathf.Max(0.2f, EmpireJson.Num(v));
                    if (e.TryGetValue("min", out v)) fx.Min = EmpireJson.Num(v);
                    if (e.TryGetValue("max", out v)) fx.Max = EmpireJson.Num(v);
                    if (e.TryGetValue("count", out v)) fx.Count = Mathf.Clamp((int)EmpireJson.Num(v), 1, 12);
                    if (e.TryGetValue("spread", out v)) fx.Spread = EmpireJson.Num(v);
                    if (e.TryGetValue("tint", out v)) { var c = EmpireJson.Arr(v); if (c != null && c.Count >= 3) fx.Tint = new Color(EmpireJson.Num(c[0]), EmpireJson.Num(c[1]), EmpireJson.Num(c[2]), c.Count > 3 ? EmpireJson.Num(c[3]) : 1f); }
                    list.Add(fx);
                    if (list.Count >= t.MaxLayersPerBuilding) break;                    // never more than the per-building cap
                }
                t.Buildings[kv.Key] = list;
            }
            return t;
        }

        public bool Has(string building, string effect)
        {
            if (!Buildings.TryGetValue(building, out List<EmpireFxEntry> l)) return false;
            foreach (EmpireFxEntry e in l) if (e.Effect == effect || e.Res != null && e.Res.Contains(effect)) return true;
            return false;
        }
    }

    /// <summary>CR-108: the plain maths of the building effects (no Unity objects): anchors, per-effect phase offsets, frame / pulse curves, mote and puff motion, and the on-screen / global-cap selection.</summary>
    public static class EmpireFxMath
    {
        public static Vector2 Anchor(Rect bounds, float ax, float ay) => new Vector2(bounds.xMin + ax * bounds.width, bounds.yMin + ay * bounds.height);

        /// <summary>A stable 0..1 offset per (building, layer): FNV-1a of the name, so neighbouring effects never run in sync and the value is the same every run.</summary>
        public static float PhaseOf(string building, int index)
        {
            uint h = 2166136261u;
            foreach (char c in building ?? string.Empty) { h ^= c; h *= 16777619u; }
            h ^= (uint)(index + 1) * 2654435761u; h *= 16777619u;
            return (h & 0xFFFFFF) / (float)0x1000000;
        }

        public static int Frame(float time, float phase, float fps, int frames) =>
            StandeeAnimMath.FrameIndex(time + phase * (frames / Mathf.Max(0.01f, fps)), fps, frames, true);

        public static float PulseAlpha(float time, float phase, float period, float min, float max)
        {
            float s = 0.5f + 0.5f * Mathf.Sin((time / Mathf.Max(0.2f, period) + phase) * Mathf.PI * 2f);
            return Mathf.Lerp(min, max, s);
        }

        /// <summary>Offset (px) of mote <paramref name="i"/> of <paramref name="count"/>: a slow closed wander inside a <paramref name="spread"/> disc, each mote on its own phase.</summary>
        public static Vector2 MoteOffset(float time, float phase, int i, int count, float spread)
        {
            float p = (i + phase) / Mathf.Max(1, count);
            float a = (time * 0.35f + p) * Mathf.PI * 2f + i * 1.7f;
            return new Vector2(Mathf.Sin(a * 1.0f) * spread, Mathf.Cos(a * 0.7f + i) * spread * 0.6f - Mathf.Sin(time * 0.5f + p * 6f) * 6f);
        }

        /// <summary>One smoke puff: progress u 0..1 (rise and fade), offset (rises, drifts right), size factor and alpha.</summary>
        public static void Puff(float time, float phase, int i, int count, float period, float spread, out Vector2 offset, out float size, out float alpha)
        {
            float u = Mathf.Repeat(time / Mathf.Max(0.5f, period) + phase + i / (float)Mathf.Max(1, count), 1f);
            offset = new Vector2(Mathf.Sin(u * 3f + i) * 6f + u * spread * 0.3f, -u * spread);
            size = 0.5f + u; alpha = Mathf.Sin(u * Mathf.PI) * 0.45f;
        }

        /// <summary>Which layers animate: only those whose anchor is inside <paramref name="window"/> (grown by <paramref name="margin"/>), nearest the window centre first, at most <paramref name="cap"/>.</summary>
        public static bool[] SelectActive(IList<Vector2> anchors, Rect window, float margin, int cap)
        {
            var result = new bool[anchors.Count];
            Rect w = new Rect(window.xMin - margin, window.yMin - margin, window.width + 2f * margin, window.height + 2f * margin);
            var order = new List<int>();
            for (int i = 0; i < anchors.Count; i++) if (w.Contains(anchors[i])) order.Add(i);
            Vector2 c = window.center;
            order.Sort((a, b) => (anchors[a] - c).sqrMagnitude.CompareTo((anchors[b] - c).sqrMagnitude));
            for (int k = 0; k < order.Count && k < cap; k++) result[order[k]] = true;
            return result;
        }
    }

    /// <summary>
    /// CR-108: the drawn building effect layers. One <see cref="Layer"/> per table row (at most 3 per building); strips and sheets, soft code pulses, motes and smoke puffs, all positioned from the building's CURRENT
    /// bounds (so a moved building keeps its effects). Only layers inside the visible window and within the global cap animate. Reduced Motion: strips and sheets show their first frame, pulses a steady alpha,
    /// motes and puffs are hidden. A sheet that is not in the project yet degrades to its <c>fallback</c> code effect (or nothing).
    /// </summary>
    public sealed class EmpireBuildingFxLayer
    {
        private sealed class Layer
        {
            public string Building; public EmpireFxEntry Fx; public int Index; public float Phase;
            public Sprite[] Frames; public Image[] Imgs; public string Kind; public bool Active; public Vector2 Anchor;
        }

        private readonly RectTransform _root;
        private readonly List<Layer> _layers = new List<Layer>();
        private readonly EmpireBuildingFxTable _table;
        private float _selectTimer;

        public int LayerCount => _layers.Count;
        public int ActiveCount { get { int n = 0; foreach (Layer l in _layers) if (l.Active) n++; return n; } }

        private static Vector2 ToLocal(Vector2 p) => new Vector2(p.x - LivingPaths.SceneW * 0.5f, LivingPaths.SceneH * 0.5f - p.y);

        public EmpireBuildingFxLayer(RectTransform root, EmpireBuildingFxTable table)
        {
            _root = root; _table = table;
            foreach (var kv in table.Buildings)
                for (int i = 0; i < kv.Value.Count && i < table.MaxLayersPerBuilding; i++) AddLayer(kv.Key, kv.Value[i], i);
        }

        private void AddLayer(string building, EmpireFxEntry fx, int index)
        {
            var l = new Layer { Building = building, Fx = fx, Index = index, Phase = EmpireFxMath.PhaseOf(building, index), Kind = fx.Effect };
            if (fx.Effect == "strip" || fx.Effect == "sheet")
            {
                l.Frames = LoadFrames(fx);
                if (l.Frames == null) { l.Kind = fx.Effect == "sheet" && !string.IsNullOrEmpty(fx.Fallback) ? fx.Fallback : "none"; }
            }
            int images = l.Kind == "strip" || l.Kind == "sheet" || l.Kind == "pulse" ? 1 : l.Kind == "motes" || l.Kind == "puffs" ? fx.Count : 0;
            if (images == 0) return;
            l.Imgs = new Image[images];
            for (int i = 0; i < images; i++)
            {
                var go = new GameObject("BFx_" + building + "_" + index + "_" + i, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_root, false);
                var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
                if (l.Kind == "sheet") r.pivot = new Vector2(0.5f, 0f);      // AN sheets: the anchor is the BASE of the effect (flame foot, chimney top, emitter), bottom-centre
                Image im = go.GetComponent<Image>(); im.raycastTarget = false; im.enabled = false;
                im.sprite = l.Frames != null ? l.Frames[0] : CombatFx.Glow();
                im.color = fx.Tint;
                l.Imgs[i] = im;
            }
            _layers.Add(l);
        }

        /// <summary>Frames of a strip (8 equal frames, centre pivot) or a sheet (grid from its sidecar JSON, fps in the JSON wins); null when the resource is not in the project.</summary>
        private static Sprite[] LoadFrames(EmpireFxEntry fx)
        {
            if (string.IsNullOrEmpty(fx.Res)) return null;
            TextAsset json = Resources.Load<TextAsset>(fx.Res);
            Texture2D tex = Resources.Load<Texture2D>(fx.Res);
            if (tex == null) return null;
            if (json == null) return SpriteStrip.Load(fx.Res);                          // a plain 8-frame strip
            StandeeSheetInfo info = JsonUtility.FromJson<StandeeSheetInfo>(json.text);
            if (info == null || info.frames < 1 || info.cols < 1 || info.rows < 1) return SpriteStrip.Load(fx.Res);
            fx.Fps = info.fps > 0f ? info.fps : fx.Fps;
            var s = new Sprite[info.frames];
            for (int i = 0; i < s.Length; i++)
            {
                Rect uv = StandeeAnimMath.FrameUv(i, info.cols, info.rows);
                s[i] = Sprite.Create(tex, new Rect(uv.x * tex.width, uv.y * tex.height, uv.width * tex.width, uv.height * tex.height), new Vector2(0.5f, 0f), 100f, 0u, SpriteMeshType.FullRect);
            }
            return s;
        }

        /// <summary>Advances and draws. <paramref name="boundsOf"/> returns a building's CURRENT bounds in scene px (false = unknown / hidden building).</summary>
        public void Tick(float dt, float time, bool reduceMotion, Rect window, System.Func<string, (bool ok, Rect bounds)> boundsOf)
        {
            _selectTimer -= dt;
            bool reselect = _selectTimer <= 0f;
            if (reselect)
            {
                _selectTimer = 0.25f;
                var anchors = new Vector2[_layers.Count];
                for (int i = 0; i < anchors.Length; i++)
                {
                    var b = boundsOf(_layers[i].Building);
                    anchors[i] = b.ok ? EmpireFxMath.Anchor(b.bounds, _layers[i].Fx.Ax, _layers[i].Fx.Ay) : new Vector2(-9999f, -9999f);
                }
                bool[] active = EmpireFxMath.SelectActive(anchors, window, 80f, _table.GlobalCap);
                for (int i = 0; i < _layers.Count; i++) { _layers[i].Active = active[i]; _layers[i].Anchor = anchors[i]; }
            }
            for (int i = 0; i < _layers.Count; i++)
            {
                Layer l = _layers[i];
                if (!l.Active) { if (reselect) foreach (Image im in l.Imgs) if (im.enabled) im.enabled = false; continue; }
                var b = boundsOf(l.Building);
                if (b.ok) l.Anchor = EmpireFxMath.Anchor(b.bounds, l.Fx.Ax, l.Fx.Ay);          // follows a moved building every frame
                Draw(l, time, reduceMotion);
            }
        }

        private void Draw(Layer l, float time, bool reduced)
        {
            EmpireFxEntry fx = l.Fx;
            switch (l.Kind)
            {
                case "strip":
                case "sheet":
                {
                    Image im = l.Imgs[0]; im.enabled = true;
                    int f = reduced ? 0 : EmpireFxMath.Frame(time, l.Phase, fx.Fps, l.Frames.Length);
                    if (im.sprite != l.Frames[f]) im.sprite = l.Frames[f];
                    Sprite s = l.Frames[f]; float aspect = s.rect.width / Mathf.Max(1f, s.rect.height);
                    Place(im, l.Anchor, new Vector2(fx.Size * aspect, fx.Size));
                    break;
                }
                case "pulse":
                {
                    Image im = l.Imgs[0]; im.enabled = true;
                    float a = reduced ? 0.5f * (fx.Min + fx.Max) : EmpireFxMath.PulseAlpha(time, l.Phase, fx.Period, fx.Min, fx.Max);
                    im.color = new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, a * fx.Tint.a);
                    Place(im, l.Anchor, new Vector2(fx.Size, fx.Size));
                    break;
                }
                case "motes":
                    for (int i = 0; i < l.Imgs.Length; i++)
                    {
                        Image im = l.Imgs[i]; im.enabled = !reduced; if (reduced) continue;
                        Place(im, l.Anchor + EmpireFxMath.MoteOffset(time, l.Phase, i, l.Imgs.Length, fx.Spread), new Vector2(fx.Size, fx.Size));
                        im.color = new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, fx.Tint.a * (0.35f + 0.35f * Mathf.Sin(time * 1.3f + i * 2.1f + l.Phase * 6f)));
                    }
                    break;
                case "puffs":
                    for (int i = 0; i < l.Imgs.Length; i++)
                    {
                        Image im = l.Imgs[i]; im.enabled = !reduced; if (reduced) continue;
                        EmpireFxMath.Puff(time, l.Phase, i, l.Imgs.Length, fx.Period, fx.Spread, out Vector2 off, out float size, out float alpha);
                        Place(im, l.Anchor + off, new Vector2(fx.Size * size, fx.Size * size));
                        im.color = new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, fx.Tint.a * alpha);
                    }
                    break;
            }
        }

        private static void Place(Image im, Vector2 scenePos, Vector2 size)
        {
            RectTransform r = im.rectTransform; r.sizeDelta = size; r.anchoredPosition = ToLocal(scenePos);
        }

        /// <summary>Everything hidden (Reduced Motion is handled per layer in Tick; this is for tearing the layer down).</summary>
        public void HideAll() { foreach (Layer l in _layers) foreach (Image im in l.Imgs) im.enabled = false; }
    }
}
