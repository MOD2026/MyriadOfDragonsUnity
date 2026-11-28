using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>EMP-7: one activity station of the living Empire: a fixed spot (a building's work spot plus an offset) where a worker / guard / driller plays a work loop beside the road walkers.</summary>
    public struct AmbientStation { public string Building; public int Spot; public string Anim; public Vector2 Offset; }

    /// <summary>
    /// EMP-7: the ambient layer's DATA (Assets/Resources/Config/empire_ambient.json, scene pixels): torch and banner positions, activity stations, the mist / cloud drift parameters and the spectacle
    /// interval. Plain data with built-in defaults, so the scene never needs hard-coded positions in code and a missing file still gives a living scene.
    /// </summary>
    public sealed class EmpireAmbientData
    {
        public readonly List<Vector2> Torches = new List<Vector2>();
        /// <summary>CR-147: the 24 verified torch positions of the bare-land (BareLandBase3D) scene.</summary>
        public readonly List<Vector2> Torches3D = new List<Vector2>();
        public readonly List<Vector2> Banners = new List<Vector2>();
        public readonly List<AmbientStation> Stations = new List<AmbientStation>();
        public int MistCount = 6, CloudCount = 4;
        public float MistMinSpeed = 4f, MistMaxSpeed = 10f, MistMinAlpha = 0.10f, MistMaxAlpha = 0.18f;
        public float CloudMinSpeed = 3f, CloudMaxSpeed = 6f, CloudMinAlpha = 0.16f, CloudMaxAlpha = 0.26f;
        public float WeatherIntensity = 0.85f, RainAlpha = 0.3f;      // CR-100: master intensity 0..1 and the rain streak opacity (CR-475: 0.6 / 0.12 were not readable in a capture)
        public string RainStrip = "rain_light_8f_512", SnowStrip = "snow_small_8f_512";
        public string MistGroundStrip = "mist_ground_8f_1024x256", MistDriftStrip = "mist_drift_8f_1024x256", MistHazeStrip = "mist_haze_8f_1024x256";
        public string SmokeStrip = "chimney_smoke_8f_256", ForgeStrip = "forge_glow_8f_256", TorchStrip = "torch_flicker_8f_256", FlagStrip = "flag_sway_8f_256";
        public int RainMax = 90, DustMax = 20, EmberMax = 20;          // slot budgets (their total is capped at 150); RainMax is the PRECIPITATION budget: snow or rain, see PrecipKind
        /// <summary>CR-475: "snow" (default) or "rain"; a chapter listed in <see cref="RainChapters"/> gets rain. SnowAlpha is the flake opacity; ReducedFlakeFraction the share of flakes a Reduced Motion screen shows (frozen).</summary>
        public string PrecipKind = "snow"; public readonly List<int> RainChapters = new List<int>(); public float SnowAlpha = 0.85f, ReducedFlakeFraction = 0.35f;
        /// <summary>CR-475: the village people on screen (walkers drawn on the roads): how many, how fast, and how often one walks into a building door and comes out again.</summary>
        public int NpcMin = 10, NpcMax = 14; public float NpcSpeedScale = 1f, NpcWorldHeight = 0.5f;      // CR-487: NpcWorldHeight = how tall a walker stands on the 3D Home, in metres
        /// <summary>CR-476: the 3D Home's building effects (the Life layer): particles per chimney and per torch, the share of the 150-slot cap they may use together with the weather, the flag sway strength and the window glow pulse. All off under Reduced Motion.</summary>
        public int EffSmokeParticles = 20, EffEmberParticles = 6; public float EffFlagSway = 0.45f, EffGlowPulse = 0.12f, EffCoolFill = 0.25f, EffWindowLight = 0.25f;      // CR-482: EffWindowLight = the peak intensity of a window light at full dusk (0 = no window lights)      // CR-479: EffCoolFill = how far the ambient light cools toward blue at full dusk (0 = off)
        public float SpectacleMinSeconds = 40f, SpectacleMaxSeconds = 90f, SpectacleFlightSeconds = 16f;

        public static EmpireAmbientData Parse(string json)
        {
            var d = new EmpireAmbientData();
            var root = EmpireJson.Obj(string.IsNullOrEmpty(json) ? null : EmpireJson.Parse(json));
            if (root == null) return d;
            ReadPoints(root, "torches", d.Torches); ReadPoints(root, "torches3D", d.Torches3D); ReadPoints(root, "banners", d.Banners);
            var st = EmpireJson.Arr(root.TryGetValue("stations", out object so) ? so : null);
            if (st != null)
                foreach (object o in st)
                {
                    var s = EmpireJson.Obj(o); if (s == null) continue;
                    d.Stations.Add(new AmbientStation
                    {
                        Building = s.TryGetValue("building", out object b) ? b as string : null,
                        Spot = s.TryGetValue("spot", out object sp) ? (int)EmpireJson.Num(sp) : 0,
                        Anim = s.TryGetValue("anim", out object an) ? an as string : "Worker_Hammering",
                        Offset = new Vector2(s.TryGetValue("dx", out object dx) ? EmpireJson.Num(dx) : 0f, s.TryGetValue("dy", out object dy) ? EmpireJson.Num(dy) : 0f),
                    });
                }
            var mist = EmpireJson.Obj(root.TryGetValue("mist", out object mo) ? mo : null);
            if (mist != null) { Get(mist, "count", ref d.MistCount); Get(mist, "minSpeed", ref d.MistMinSpeed); Get(mist, "maxSpeed", ref d.MistMaxSpeed); Get(mist, "minAlpha", ref d.MistMinAlpha); Get(mist, "maxAlpha", ref d.MistMaxAlpha); }
            var clouds = EmpireJson.Obj(root.TryGetValue("clouds", out object co) ? co : null);
            if (clouds != null) { Get(clouds, "count", ref d.CloudCount); Get(clouds, "minSpeed", ref d.CloudMinSpeed); Get(clouds, "maxSpeed", ref d.CloudMaxSpeed); Get(clouds, "minAlpha", ref d.CloudMinAlpha); Get(clouds, "maxAlpha", ref d.CloudMaxAlpha); }
            var wx = EmpireJson.Obj(root.TryGetValue("weather", out object wo) ? wo : null);
            if (wx != null)
            {
                Get(wx, "intensity", ref d.WeatherIntensity); Get(wx, "rainAlpha", ref d.RainAlpha); Get(wx, "rainMax", ref d.RainMax); Get(wx, "dustMax", ref d.DustMax); Get(wx, "emberMax", ref d.EmberMax);
                if (wx.TryGetValue("kind", out object kd) && kd is string ks && ks.Length > 0) d.PrecipKind = ks.ToLowerInvariant();
                Get(wx, "snowAlpha", ref d.SnowAlpha); Get(wx, "reducedFlakeFraction", ref d.ReducedFlakeFraction);
                if (wx.TryGetValue("rainStrip", out object rs) && rs is string rsv) d.RainStrip = rsv;
                if (wx.TryGetValue("snowStrip", out object ss) && ss is string ssv) d.SnowStrip = ssv;
                var rc = EmpireJson.Arr(wx.TryGetValue("rainChapters", out object rco) ? rco : null);
                if (rc != null) foreach (object c in rc) d.RainChapters.Add((int)EmpireJson.Num(c));
            }
            var npc = EmpireJson.Obj(root.TryGetValue("npc", out object npo) ? npo : null);
            if (npc != null) { Get(npc, "min", ref d.NpcMin); Get(npc, "max", ref d.NpcMax); Get(npc, "speed", ref d.NpcSpeedScale); Get(npc, "worldHeight", ref d.NpcWorldHeight); }
            var fx = EmpireJson.Obj(root.TryGetValue("effects", out object fxo) ? fxo : null);
            if (fx != null) { Get(fx, "smokeParticles", ref d.EffSmokeParticles); Get(fx, "emberParticles", ref d.EffEmberParticles); Get(fx, "flagSway", ref d.EffFlagSway); Get(fx, "glowPulse", ref d.EffGlowPulse); Get(fx, "coolFill", ref d.EffCoolFill); Get(fx, "windowLight", ref d.EffWindowLight); }
            var sp2 = EmpireJson.Obj(root.TryGetValue("spectacle", out object spo) ? spo : null);
            if (sp2 != null) { Get(sp2, "minSeconds", ref d.SpectacleMinSeconds); Get(sp2, "maxSeconds", ref d.SpectacleMaxSeconds); Get(sp2, "flightSeconds", ref d.SpectacleFlightSeconds); }
            return d;
        }

        /// <summary>CR-475: the precipitation of a chapter: rain for the chapters listed in the config, otherwise the configured default (snow).</summary>
        public string PrecipFor(int chapter) => RainChapters.Contains(chapter) ? "rain" : PrecipKind;

        /// <summary>CR-475: the highest chapter among a profile's unlocked stages ("3-12" gives 3); 1 when there is none.</summary>
        public static int ChapterOfProgress(System.Collections.Generic.IEnumerable<string> unlockedStageIds)
        {
            int best = 1;
            if (unlockedStageIds != null) foreach (string id in unlockedStageIds) best = Mathf.Max(best, BattleArenaV3View.ChapterOfStage(id));
            return best;
        }

        /// <summary>CR-475: how many walkers a tier shows on screen: the configured 10 to 14 on High, fewer on Mid and Low (never more than the configured values).</summary>
        public void NpcWindow(DeviceTier tier, out int min, out int max)
        {
            min = tier == DeviceTier.High ? NpcMin : Mathf.Min(NpcMin, DeviceTiers.WalkersOnScreenMin(tier));      // CR-1605: the walker counts of the other tiers are in Config/device_tiers.json
            max = tier == DeviceTier.High ? NpcMax : Mathf.Min(NpcMax, DeviceTiers.WalkersOnScreenMax(tier));
            max = Mathf.Max(max, min);
        }

        private static void ReadPoints(Dictionary<string, object> root, string key, List<Vector2> into)
        {
            var arr = EmpireJson.Arr(root.TryGetValue(key, out object o) ? o : null);
            if (arr != null) foreach (object p in arr) into.Add(EmpireJson.Vec(p));
        }

        private static void Get(Dictionary<string, object> o, string key, ref float v) { if (o.TryGetValue(key, out object x)) v = EmpireJson.Num(x); }
        private static void Get(Dictionary<string, object> o, string key, ref int v) { if (o.TryGetValue(key, out object x)) v = (int)EmpireJson.Num(x); }
    }

    public struct DriftItem { public Vector2 Pos, Size; public float Speed, Alpha; public int Variant; }

    /// <summary>EMP-7: plain drifting layer (mist or clouds): items slide right at their own speed and wrap around the bounds. Seeded, allocation-free per update.</summary>
    public sealed class EmpireDriftField
    {
        public readonly DriftItem[] Items;
        private readonly Rect _bounds;

        public EmpireDriftField(int count, Rect bounds, float minSpeed, float maxSpeed, float minAlpha, float maxAlpha, int variants, Vector2 minSize, Vector2 maxSize, int seed)
        {
            _bounds = bounds; Items = new DriftItem[count];
            var rng = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float u() => (float)rng.NextDouble();
                var size = new Vector2(Mathf.Lerp(minSize.x, maxSize.x, u()), Mathf.Lerp(minSize.y, maxSize.y, u()));
                Items[i] = new DriftItem
                {
                    Size = size, Speed = Mathf.Lerp(minSpeed, maxSpeed, u()), Alpha = Mathf.Lerp(minAlpha, maxAlpha, u()), Variant = rng.Next(Mathf.Max(1, variants)),
                    Pos = new Vector2(Mathf.Lerp(bounds.xMin, bounds.xMax, u()), Mathf.Lerp(bounds.yMin, bounds.yMax, (i + 0.5f) / count)),
                };
            }
        }

        public void Update(float dt)
        {
            for (int i = 0; i < Items.Length; i++)
            {
                DriftItem it = Items[i];
                it.Pos.x += it.Speed * dt;
                if (it.Pos.x - it.Size.x * 0.5f > _bounds.xMax) it.Pos.x = _bounds.xMin - it.Size.x * 0.5f;     // wrap
                Items[i] = it;
            }
        }
    }

    /// <summary>
    /// EMP-7: the scheduler of the periodic SPECTACLE (a dragon / titan fly-by): a seeded random wait of 40-90 s, then a flight of about 16 s across the scene (left to right, then right to left), with a gentle
    /// vertical wave. Plain: <see cref="Update"/> advances time, <see cref="Active"/> / <see cref="Pose"/> read the state. The driver never calls it under Reduced Motion.
    /// </summary>
    public sealed class EmpireSpectacle
    {
        private readonly System.Random _rng;
        private readonly float _min, _max, _flight;
        private float _wait; private float _flightT = -1f; private bool _leftToRight = true;

        public EmpireSpectacle(float minSeconds, float maxSeconds, float flightSeconds, int seed)
        {
            _min = minSeconds; _max = Mathf.Max(minSeconds, maxSeconds); _flight = Mathf.Max(1f, flightSeconds);
            _rng = new System.Random(seed); _wait = NextWait();
        }

        public bool Active => _flightT >= 0f;
        public float Progress => Active ? Mathf.Clamp01(_flightT / _flight) : 0f;
        public float NextWaitForTests => _wait;
        private float NextWait() => _min + (_max - _min) * (float)_rng.NextDouble();

        public void Update(float dt)
        {
            if (Active)
            {
                _flightT += dt;
                if (_flightT >= _flight) { _flightT = -1f; _wait = NextWait(); _leftToRight = !_leftToRight; }
                return;
            }
            _wait -= dt;
            if (_wait <= 0f) _flightT = 0f;
        }

        /// <summary>Scene-pixel position, facing (+1 right / -1 left), size factor and alpha at the current progress: it enters off-screen, crosses, leaves; the wave and a slow size swell give depth.</summary>
        public void Pose(out Vector2 pos, out float facing, out float scale, out float alpha)
        {
            float p = Progress;
            float x = _leftToRight ? Mathf.Lerp(-260f, LivingPaths.SceneW + 260f, p) : Mathf.Lerp(LivingPaths.SceneW + 260f, -260f, p);
            float y = 200f + 90f * Mathf.Sin(p * Mathf.PI * 2f) - 60f * Mathf.Sin(p * Mathf.PI);
            pos = new Vector2(x, y); facing = _leftToRight ? 1f : -1f;
            scale = 0.9f + 0.25f * Mathf.Sin(p * Mathf.PI);
            alpha = Mathf.Clamp01(Mathf.Min(p, 1f - p) * 10f);                       // fades in and out at the scene edges
        }
    }
}
