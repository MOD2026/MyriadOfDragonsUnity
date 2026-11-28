using UnityEngine;
using System.Collections.Generic;

namespace MyriadOfDragons.UI
{
    public enum DeviceTier { High, Mid, Lite, Low }      // CR-1605: Lite = the 3D Home without real-time shadows, weather, fog or post-processing (3400 to 4999 MB reported)

    /// <summary>
    /// BS-9: one shared hardware tier selector. Low is under 6 GB or at/below 720p, Medium is the middle band, and High is 8 GB or more.
    /// Reduced Motion is a separate player setting and always wins: a tier only ever REDUCES decoration, it never turns motion on.
    /// </summary>
    public static class DeviceTiers
    {
        // CR-1605: the thresholds are DATA (Config/device_tiers.json "thresholds"); these read them (the same values apply as defaults when the file is missing)
        public static int LowGraphicsBelowMb => Config.thresholds.graphicsFloorMb;
        public static int LowMemoryBelowMb => Config.thresholds.lowBelowMb;
        public static int LiteMemoryBelowMb => Config.thresholds.liteBelowMb;
        public static int HighMemoryAtLeastMb => Config.thresholds.highAtLeastMb;
        public static int LowMaxHeightPx => Config.thresholds.lowMaxHeightPx;

        [System.Serializable]
        public sealed class TierSettings
        {
            public int maxAnimatedFigures, concurrentParticles, characterTextureMax, targetFps;
            public int walkerPool, walkersOnScreenMax, walkersOnScreenMin;
            /// <summary>Real-time shadow casters among the buildings: -1 all, 0 none, 1 the Castle only.</summary>
            public int shadowCasters;
            public bool weather, fog, postFx;
            /// <summary>CR-1617: ambient life on the Home: how many extra buildings get a banner, smoke or torch, and how many birds cross.</summary>
            public int ambientBuildings, birds;
        }

        [System.Serializable]
        public sealed class Thresholds
        {
            public int lowBelowMb = 3400, liteBelowMb = 5000, highAtLeastMb = 7000, lowMaxHeightPx = 720, graphicsFloorMb = 512;
        }

        [System.Serializable]
        private sealed class TierConfig
        {
            public Thresholds thresholds = new Thresholds();
            public TierSettings low, lite, medium, high;
        }

        private static readonly TierConfig Defaults = new TierConfig
        {
            low = new TierSettings { maxAnimatedFigures = 9, concurrentParticles = 2, characterTextureMax = 512, targetFps = 30, walkerPool = 16, walkersOnScreenMax = 6, walkersOnScreenMin = 4, shadowCasters = 0, ambientBuildings = 0, birds = 0 },
            lite = new TierSettings { maxAnimatedFigures = 9, concurrentParticles = 2, characterTextureMax = 512, targetFps = 30, walkerPool = 12, walkersOnScreenMax = 8, walkersOnScreenMin = 6, shadowCasters = 0, ambientBuildings = 1, birds = 0 },
            medium = new TierSettings { maxAnimatedFigures = 18, concurrentParticles = 6, characterTextureMax = 1024, targetFps = 30, walkerPool = 30, walkersOnScreenMax = 12, walkersOnScreenMin = 8, shadowCasters = 1, weather = true, fog = true, postFx = true, ambientBuildings = 3, birds = 1 },
            high = new TierSettings { maxAnimatedFigures = 18, concurrentParticles = 8, characterTextureMax = 1024, targetFps = 60, walkerPool = 80, walkersOnScreenMax = 26, walkersOnScreenMin = 18, shadowCasters = -1, weather = true, fog = true, postFx = true, ambientBuildings = 5, birds = 3 },
        };
        private static TierConfig _config;
        private static bool _logged;
        private static DeviceTier? _sessionTier;
        private struct PerfSample { public float Ms, Seconds; public PerfSample(float ms, float seconds) { Ms = ms; Seconds = seconds; } }
        private static readonly Queue<PerfSample> PerfWindow = new Queue<PerfSample>();
        private static float PerfWindowSeconds, PerfWindowSum, OverTargetSeconds;
        private static bool _lastFocused = true;
        private static float _focusCooldownUntil;

        /// <summary>The tier for these numbers. Low: under about 3.5 GB of RAM, 4 cores or fewer, or a tiny graphics budget. High: about 7 GB or more AND 8 or more cores. Everything else is Mid. A value of 0 or less means unknown and is not counted against the device.</summary>
        public static DeviceTier Select(int systemMemoryMb, int processorCount, int graphicsMemoryMb)
            => Select(systemMemoryMb, processorCount, graphicsMemoryMb, 1920, 1080);

        public static DeviceTier Select(int systemMemoryMb, int processorCount, int graphicsMemoryMb, int width, int height)
        {
            if ((systemMemoryMb > 0 && systemMemoryMb < LowMemoryBelowMb) || height > 0 && height <= LowMaxHeightPx) return DeviceTier.Low;
            if (systemMemoryMb >= HighMemoryAtLeastMb) return DeviceTier.High;
            if (systemMemoryMb > 0 && systemMemoryMb < LiteMemoryBelowMb) return DeviceTier.Lite;      // CR-1605: 3400 to 4999 MB
            return DeviceTier.Mid;      // 5000 to 6999 MB; an unknown size (0 or less) stays Mid as before
        }

        private static DeviceTier? _override, _detected;

        /// <summary>The tier in use: a test or debug override, else the detected one (read once from SystemInfo).</summary>
        public static DeviceTier Current
        {
            get
            {
#if UNITY_EDITOR
                if (!_detected.HasValue) _detected = DeviceTier.High;      // the editor and test runs are not a phone: every existing capture and test sees the full scene (a test sets an override to try a tier)
#else
                if (!_detected.HasValue) _detected = Select(SystemInfo.systemMemorySize, SystemInfo.processorCount, SystemInfo.graphicsMemorySize, Application.isMobilePlatform ? Screen.width : 0, Application.isMobilePlatform ? Screen.height : 0);      // P2340: the screen-height Low rule is for phones; a desktop window of 718 px on a 32 GB / RTX machine was Low and so got the sprite Home
#endif
                ApplyRuntimeSettings(_detected.Value);
                return _sessionTier ?? _override ?? _detected.Value;
            }
        }

        public static void OverrideForTests(DeviceTier? tier) { _override = tier; }

        private static TierConfig Config
        {
            get
            {
                if (_config != null) return _config;
                TextAsset asset = Resources.Load<TextAsset>("Config/device_tiers");
                _config = asset != null ? JsonUtility.FromJson<TierConfig>(asset.text) : null;
                if (_config == null) _config = Defaults;
                if (_config.thresholds == null) _config.thresholds = new Thresholds();
                if (_config.low == null) _config.low = Defaults.low;
                if (_config.lite == null) _config.lite = Defaults.lite;
                if (_config.medium == null) _config.medium = Defaults.medium;
                if (_config.high == null) _config.high = Defaults.high;
                return _config;
            }
        }

        /// <summary>
        /// CR-1988 (P2304): the pure parse of "-force-tier &lt;value&gt;": the lower-cased value when it is one of low, lite, mid, medium, high, otherwise null (absent, no value after it, or an unknown name). The caller applies it only where ModTour.Allowed() is true.
        /// </summary>
        public static string ParseForceTierArg(string[] args)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (!string.Equals(args[i], "-force-tier", System.StringComparison.OrdinalIgnoreCase)) continue;
                string value = (args[i + 1] ?? string.Empty).Trim().ToLowerInvariant();
                return value == "low" || value == "lite" || value == "mid" || value == "medium" || value == "high" ? value : null;
            }
            return null;
        }

        private static void ApplyRuntimeSettings(DeviceTier detected)
        {
            if (_logged) return;
            string forced = PlayerPrefs.GetString("forceTier", string.Empty).Trim().ToLowerInvariant();
            string argTier = ModTour.Allowed() ? ParseForceTierArg(System.Environment.GetCommandLineArgs()) : null;      // CR-1988 (P2304): -force-tier lite|mid|high, tour / dev / closed-test builds only; wins over the PlayerPrefs value, writes nothing
            if (argTier != null) forced = argTier;
            if (forced == "low") _override = DeviceTier.Low;
            else if (forced == "lite") _override = DeviceTier.Lite;      // CR-1605
            else if (forced == "medium" || forced == "mid") _override = DeviceTier.Mid;
            else if (forced == "high") _override = DeviceTier.High;
            DeviceTier tier = _override ?? detected;
            Application.targetFrameRate = TargetFps(tier);
            Debug.Log(BetaLog.Line("device", "tier=" + tier + " ramMB=" + SystemInfo.systemMemorySize + " gfxMB=" + SystemInfo.graphicsMemorySize));      // CR-1605: for the closed-beta testers
            Debug.Log("[DEVICETIER] tier=" + tier + " ramMB=" + SystemInfo.systemMemorySize + " gpu=" + SystemInfo.graphicsDeviceName + " api=" + SystemInfo.graphicsDeviceType + " resolution=" + Screen.width + "x" + Screen.height + " forceTier=" + (string.IsNullOrEmpty(forced) ? "none" : forced) + (argTier != null ? " source=-force-tier" : ""));
            _logged = true;
        }

        private static TierSettings Settings(DeviceTier tier) => tier == DeviceTier.Low ? Config.low : tier == DeviceTier.Lite ? Config.lite : tier == DeviceTier.High ? Config.high : Config.medium;
        public static int MaxAnimatedFigures(DeviceTier tier) => Mathf.Max(0, Settings(tier).maxAnimatedFigures);
        public static int ConcurrentParticles(DeviceTier tier) => Mathf.Max(0, Settings(tier).concurrentParticles);
        public static int CharacterTextureMax(DeviceTier tier) => Mathf.Max(0, Settings(tier).characterTextureMax);
        public static int TargetFps(DeviceTier tier) => Mathf.Max(1, Settings(tier).targetFps);

        // ---- budgets read by the decorative systems (all only ever fewer or slower than High)
        /// <summary>How many Home walkers exist at all.</summary>
        public static int WalkerPool(DeviceTier t) => Mathf.Max(0, Settings(t).walkerPool);
        /// <summary>The most Home walkers drawn on screen at once (High keeps the authored 26).</summary>
        public static int WalkersOnScreenMax(DeviceTier t) => Mathf.Max(0, Settings(t).walkersOnScreenMax);
        public static int WalkersOnScreenMin(DeviceTier t) => Mathf.Max(0, Settings(t).walkersOnScreenMin);
        /// <summary>CR-1605: real-time shadow casters among the Home buildings (-1 all, 0 none, 1 the Castle only).</summary>
        public static int ShadowCasters(DeviceTier t) => Settings(t).shadowCasters;
        /// <summary>CR-1605: any real-time shadows at all (the sun and the torches).</summary>
        public static bool RealShadows(DeviceTier t) => Settings(t).shadowCasters != 0;
        /// <summary>CR-1617: extra Home buildings dressed with ambient life, and birds crossing (from the tier data).</summary>
        public static int AmbientBuildings(DeviceTier t) => Mathf.Max(0, Settings(t).ambientBuildings);
        public static int Birds(DeviceTier t) => Mathf.Max(0, Settings(t).birds);
        public static bool Weather(DeviceTier t) => Settings(t).weather;
        public static bool Fog(DeviceTier t) => Settings(t).fog;
        public static bool PostFx(DeviceTier t) => Settings(t).postFx;
        public static bool WeatherNow => Weather(Current);
        public static bool FogNow => Fog(Current);
        public static bool PostFxNow => PostFx(Current);
        /// <summary>The figure breathing mesh warp: off on Low (a static sprite is drawn).</summary>
        public static bool MeshWarp(DeviceTier t) => t != DeviceTier.Low;
        /// <summary>Scale on every ambience particle count.</summary>
        public static float ParticleScale(DeviceTier t) => t == DeviceTier.High ? 1f : t == DeviceTier.Mid ? 0.6f : 0.3f;
        /// <summary>The soldiers escorting a World Map march: off on Low.</summary>
        public static bool MarchEscort(DeviceTier t) => t != DeviceTier.Low;
        /// <summary>FX sheet playback rate: halved on Low.</summary>
        public static float FxFps(float fps, DeviceTier t) => t == DeviceTier.Low ? fps * 0.5f : fps;

        // ---- CR-405: the Battle scene's budgets (always fewer or slower than High)
        /// <summary>The most floating damage numbers drawn for one clash tick (the biggest losses win the slots).</summary>
        public static int DamageNumbersMax(DeviceTier t) => t == DeviceTier.High ? 12 : t == DeviceTier.Mid ? 6 : 3;
        /// <summary>The most strip effects (lane pulses, impacts, sweeps) alive at once: the layers of a hit flash.</summary>
        public static int HitFlashLayers(DeviceTier t) => t == DeviceTier.High ? 16 : t == DeviceTier.Mid ? 8 : 4;
        /// <summary>A Battle particle count (embers, ambience) after the tier's scale; at least 1 so a system never reads as broken.</summary>
        public static int BattleParticleCap(int baseCount, DeviceTier t) => Mathf.Min(ConcurrentParticles(t), Mathf.Max(1, Mathf.RoundToInt(baseCount * ParticleScale(t))));
        /// <summary>Battle FX sheet playback rate (the same halving on Low as every other FX strip).</summary>
        public static float BattleFxFps(float fps, DeviceTier t) => FxFps(fps, t);

        public static bool MeshWarpNow => MeshWarp(Current);
        public static float ParticleScaleNow => ParticleScale(Current);
        public static bool MarchEscortNow => MarchEscort(Current);
        public static float FxFpsNow(float fps) => FxFps(fps, Current);

        public static void ReportFrameTime(float frameMs, float deltaSeconds)
        {
            if (frameMs < 0f || deltaSeconds <= 0f) return;
            bool focused = Application.isFocused;
            if (focused && !_lastFocused) _focusCooldownUntil = Time.realtimeSinceStartup + 3f;
            _lastFocused = focused;
            if (!focused || Time.timeScale != 1f || Time.realtimeSinceStartup < _focusCooldownUntil)
            {
                PerfWindow.Clear(); PerfWindowSeconds = 0f; PerfWindowSum = 0f; OverTargetSeconds = 0f;
                return;
            }
            frameMs = Mathf.Min(frameMs, 250f);
            DeviceTier tier = Current;
            if (tier == DeviceTier.Low || tier == DeviceTier.Lite) return;      // CR-1605: Lite is the floor of the 3D Home: nothing below it to step down to
            PerfWindow.Enqueue(new PerfSample(frameMs, deltaSeconds)); PerfWindowSeconds += deltaSeconds; PerfWindowSum += frameMs;
            while (PerfWindowSeconds > 2f && PerfWindow.Count > 1)
            {
                PerfSample sample = PerfWindow.Dequeue();
                PerfWindowSum -= sample.Ms;
                PerfWindowSeconds -= sample.Seconds;
            }
            float average = PerfWindow.Count == 0 ? 0f : PerfWindowSum / PerfWindow.Count;
            float targetMs = 1000f / TargetFps(tier);
            if (average > targetMs * 1.25f) OverTargetSeconds += deltaSeconds;
            else OverTargetSeconds = 0f;
            if (OverTargetSeconds >= 3f) StepDown(tier, average, targetMs);
        }

        private static void StepDown(DeviceTier from, float averageMs, float targetMs)
        {
            DeviceTier to = from == DeviceTier.High ? DeviceTier.Mid : DeviceTier.Lite;      // CR-1605: High to Mid to Lite (a session never drops into the sprite Home)
            _sessionTier = to; OverTargetSeconds = 0f; PerfWindow.Clear(); PerfWindowSeconds = 0f; PerfWindowSum = 0f;
            Debug.Log("[TIERDROP] from=" + from + " to=" + to + " avgMs=" + averageMs.ToString("0.00") + " targetMs=" + targetMs.ToString("0.00") + " session=true");
        }
    }
}
