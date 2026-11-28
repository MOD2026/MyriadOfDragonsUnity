using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Samples the frame time for <see cref="SampleSeconds"/> after a short warm-up while 3D figures are live, then writes the average, the 95th percentile and the 1 percent low
    /// (the mean of the slowest 1 percent of frames) with the number of live figures to the log and to battle_frametime_&lt;label&gt;.txt in Application.persistentDataPath. Nothing runs in a release build.
    /// </summary>
    public sealed class BattleFrameSampler : MonoBehaviour
    {
        public const float SampleSeconds = 6f; public const int WarmupFrames = 30;
        public static readonly int[] Buckets = { 0, 6, 12, 18 };

        /// <summary>The 1 percent low: the mean frame time of the slowest 1 percent of the frames (at least one frame).</summary>
        public static float OnePercentLowMs(IList<float> frameMs)
        {
            if (frameMs == null || frameMs.Count == 0) return 0f;
            var sorted = new List<float>(frameMs); sorted.Sort();
            int n = Math.Max(1, (int)Math.Ceiling(sorted.Count * 0.01));
            double sum = 0; for (int i = sorted.Count - n; i < sorted.Count; i++) sum += sorted[i];
            return (float)(sum / n);
        }

        /// <summary>The nearest of 0, 6, 12, 18 live figures (a run is filed under the bucket it was closest to).</summary>
        public static int BucketOf(int live)
        {
            int best = Buckets[0];
            foreach (int b in Buckets) if (Math.Abs(b - live) < Math.Abs(best - live)) best = b;
            return best;
        }

        public static bool ShouldRun(bool developmentBuild) => developmentBuild;

        private readonly List<float> _ms = new List<float>(1500); private float _elapsed; private int _skipped; private bool _done;
        private static BattleFrameSampler Active;
        private static bool SummaryLogged;
        private static float LastAverageMs, LastWorstMs;
        private static int LastAnimatedFigures;

        public static void Begin()
        {
            if (!Application.isPlaying || Active != null || FindFirstObjectByType<BattleFrameSampler>() != null) return;
            SummaryLogged = false; LastAverageMs = 0f; LastWorstMs = 0f; LastAnimatedFigures = 0;
            var go = new GameObject("BattleFrameSampler"); DontDestroyOnLoad(go); Active = go.AddComponent<BattleFrameSampler>();
        }

        public static void FinishAtBattleEnd()
        {
            if (Active != null) Active.Finish();
            if (SummaryLogged) return;
            SummaryLogged = true;
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[PERFSUM] avgMs={0:0.00} worstMs={1:0.00} tier={2} animatedFigures={3} poolHits={4} poolMisses={5} gcBytes={6}",
                LastAverageMs, LastWorstMs, DeviceTiers.Current, LastAnimatedFigures, BattleVfxPool.Hits, BattleVfxPool.Misses, BattleGcAllocationAudit.LastBattleBytes));
        }

        public static void Clear()
        {
            if (Active == null) return;
            BattleFrameSampler sampler = Active;
            Active = null;
            sampler._done = true;
            UnityEngine.Object.Destroy(sampler.gameObject);
        }

        private void Awake() { Active = this; }

        private void Update()
        {
            if (_done) return;
            if (_skipped < WarmupFrames) { _skipped++; return; }
            if (!Application.isFocused || Time.timeScale != 1f) return;
            float dt = Time.unscaledDeltaTime; _ms.Add(dt * 1000f); _elapsed += dt;
            float clampedMs = Mathf.Min(dt * 1000f, 250f);
            _ms[_ms.Count - 1] = clampedMs;
            DeviceTiers.ReportFrameTime(clampedMs, dt);
            if (_elapsed >= SampleSeconds) Finish();
        }

        private void Finish()
        {
            if (_done) return;
            _done = true;
            if (Active == this) Active = null;
            int live = BattleFigureStage.Instance != null ? BattleFigureStage.Instance.LiveCount : 0;
            FrameStats s = FrameStats.Compute(_ms); float low = OnePercentLowMs(_ms);
            int figures = 0, triangles = 0, skinnedMeshes = 0; float textureMb = 0f;
            if (BattleFigureStage.Instance != null) BattleFigureStage.Instance.GetPerformance(out figures, out triangles, out skinnedMeshes, out textureMb);
            LastAverageMs = s.AverageMs; LastWorstMs = s.MaxMs; LastAnimatedFigures = figures;
            string label = "figures" + BucketOf(live);
            string line = string.Format(System.Globalization.CultureInfo.InvariantCulture, "[BattleFrameTime] {0}: live={1} frames={2} avg={3:0.00} ms ({4:0.0} fps) p95={5:0.00} ms 1%low={6:0.00} ms ({7:0.0} fps) max={8:0.00} ms", label, live, s.Count, s.AverageMs, s.AverageFps, s.P95Ms, low, low > 0f ? 1000f / low : 0f, s.MaxMs);
            var sb = new StringBuilder(line).AppendLine();
            sb.AppendLine("device: " + SystemInfo.deviceModel + " | " + SystemInfo.operatingSystem + " | gpu " + SystemInfo.graphicsDeviceName + " | tier " + DeviceTiers.Current + " | screen " + Screen.width + "x" + Screen.height);
            Debug.Log(line);
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[PERF] figures={0} triangles={1} skinnedMeshes={2} textureMB={3:0.00} avgFrameMs={4:0.00} worstFrameMs={5:0.00}", figures, triangles, skinnedMeshes, textureMb, s.AverageMs, s.MaxMs));
            try { File.WriteAllText(Path.Combine(Application.persistentDataPath, "battle_frametime_" + label + ".txt"), sb.ToString()); }
            catch (Exception ex) { Debug.LogWarning("[BattleFrameTime] could not write the file: " + ex.Message); }
            Destroy(gameObject);
        }

        private void OnDestroy() { if (Active == this) Active = null; }
    }
}
