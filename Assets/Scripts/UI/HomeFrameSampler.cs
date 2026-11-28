using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>The numbers of a frame-time sample (milliseconds). Plain data and plain functions so EditMode can test them.</summary>
    public readonly struct FrameStats
    {
        public readonly int Count; public readonly float AverageMs, P95Ms, MaxMs, MinMs;
        public FrameStats(int count, float avg, float p95, float max, float min) { Count = count; AverageMs = avg; P95Ms = p95; MaxMs = max; MinMs = min; }
        public float AverageFps => AverageMs > 0f ? 1000f / AverageMs : 0f;

        /// <summary>Average and the 95th percentile (nearest rank: the value below which 95 percent of the frames fall) of the frame times.</summary>
        public static FrameStats Compute(IList<float> frameMs)
        {
            if (frameMs == null || frameMs.Count == 0) return new FrameStats(0, 0f, 0f, 0f, 0f);
            var sorted = new List<float>(frameMs); sorted.Sort();
            double sum = 0; foreach (float v in sorted) sum += v;
            int rank = Math.Max(1, (int)Math.Ceiling(0.95 * sorted.Count));
            return new FrameStats(sorted.Count, (float)(sum / sorted.Count), sorted[rank - 1], sorted[sorted.Count - 1], sorted[0]);
        }

        public string Line(string label) => string.Format(System.Globalization.CultureInfo.InvariantCulture, "[HomeFrameTime] {0}: frames={1} avg={2:0.00} ms ({3:0.0} fps) p95={4:0.00} ms max={5:0.00} ms min={6:0.00} ms", label, Count, AverageMs, AverageFps, P95Ms, MaxMs, MinMs);
    }

    /// <summary>
    /// CR-459: a lightweight frame-time sampler for the Home, DEVELOPMENT BUILDS ONLY (Debug.isDebugBuild). Samples <see cref="Time.unscaledDeltaTime"/> for <see cref="SampleSeconds"/> seconds after a short warm-up and writes the average and the 95th percentile to the log (Logcat on Android, tag Unity)
    /// and to a text file in Application.persistentDataPath (home_frametime_&lt;label&gt;.txt). Nothing here runs in a release build; it holds no reference to the Home and costs one list append per frame.
    /// </summary>
    public sealed class HomeFrameSampler : MonoBehaviour
    {
        public const float SampleSeconds = 20f; public const int WarmupFrames = 30;

        /// <summary>Whether to sample: a development build only.</summary>
        public static bool ShouldRun(bool developmentBuild) => developmentBuild;

        private string _label; private readonly List<float> _ms = new List<float>(1500); private float _elapsed; private int _skipped; private bool _done;

        /// <summary>Starts one sample for the screen named <paramref name="label"/> ("home3d" / "home2d"); a second call while one runs is ignored.</summary>
        public static void Begin(string label)
        {
            if (!ShouldRun(Debug.isDebugBuild) || !Application.isPlaying || FindFirstObjectByType<HomeFrameSampler>() != null) return;
            var go = new GameObject("HomeFrameSampler"); DontDestroyOnLoad(go);
            go.AddComponent<HomeFrameSampler>()._label = label;
        }

        private void Update()
        {
            if (_done) return;
            if (_skipped < WarmupFrames) { _skipped++; return; }
            float dt = Time.unscaledDeltaTime; _ms.Add(dt * 1000f); _elapsed += dt;
            if (_elapsed >= SampleSeconds) Finish();
        }

        private void Finish()
        {
            _done = true;
            FrameStats s = FrameStats.Compute(_ms);
            string line = s.Line(_label);
            var sb = new StringBuilder(line).AppendLine();
            sb.AppendLine("device: " + SystemInfo.deviceModel + " | " + SystemInfo.operatingSystem + " | ram " + SystemInfo.systemMemorySize + " MB | gpu mem " + SystemInfo.graphicsMemorySize + " MB | " + SystemInfo.graphicsDeviceName + " | cores " + SystemInfo.processorCount
                + " | tier " + DeviceTiers.Current + " | screen " + Screen.width + "x" + Screen.height + " | target fps " + Application.targetFrameRate + " | quality " + QualitySettings.names[QualitySettings.GetQualityLevel()] + " | msaa " + QualitySettings.antiAliasing);
            Debug.Log(line);
            try { File.WriteAllText(Path.Combine(Application.persistentDataPath, "home_frametime_" + _label + ".txt"), sb.ToString()); Debug.Log("[HomeFrameTime] written to " + Path.Combine(Application.persistentDataPath, "home_frametime_" + _label + ".txt")); }
            catch (Exception ex) { Debug.LogWarning("[HomeFrameTime] could not write the file: " + ex.Message); }
            Destroy(gameObject);
        }
    }
}
