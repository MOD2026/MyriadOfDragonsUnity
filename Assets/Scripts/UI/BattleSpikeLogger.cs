using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Development/review-build breadcrumb for frame spikes during a battle.</summary>
    public sealed class BattleSpikeLogger : MonoBehaviour
    {
        private const float SpikeMs = 33f;
        private static BattleSpikeLogger _instance;
        private static string _lastCause = "battle idle";
        private const int SampleCapacity = 128;
        private static readonly SpikeSample[] Samples = new SpikeSample[SampleCapacity];
        private static int _sampleWrite;
        private static int _sampleCount;
        private static float _nextReportAt;

        private struct SpikeSample
        {
            public float Milliseconds;
            public string Cause;
        }
        private bool _battleActive;

        public static void BeginBattle()
        {
            Ensure();
            if (_instance != null) _instance._battleActive = true;
            _sampleWrite = 0;
            _sampleCount = 0;
            _nextReportAt = 0f;
            Mark("battle start");
        }

        public static void EndBattle()
        {
            if (_instance != null) _instance._battleActive = false;
            if (_sampleCount == 0) return;
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < _sampleCount; i++)
            {
                SpikeSample sample = Samples[i];
                if (!counts.TryGetValue(sample.Cause, out int count)) count = 0;
                counts[sample.Cause] = count + 1;
            }

            List<KeyValuePair<string, int>> ranked = new List<KeyValuePair<string, int>>(counts);
            ranked.Sort((a, b) => b.Value.CompareTo(a.Value));
            StringBuilder summary = new StringBuilder("[SPIKESUM] ");
            int limit = Mathf.Min(5, ranked.Count);
            for (int i = 0; i < limit; i++)
            {
                if (i > 0) summary.Append(" | ");
                summary.Append(ranked[i].Key).Append('=').Append(ranked[i].Value);
            }
            Debug.Log(summary.ToString());
        }

        /// <summary>Cheap breadcrumb; string work is done by callers only at phase boundaries.</summary>
        public static void Mark(string cause)
        {
            _lastCause = string.IsNullOrEmpty(cause) ? "unknown" : cause;
        }

        private static void Ensure()
        {
            if (_instance != null) return;
            GameObject go = new GameObject("BattleSpikeLogger");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<BattleSpikeLogger>();
        }

        private void Update()
        {
            if (!_battleActive || !Application.isFocused || Time.timeScale != 1f) return;
            float ms = Time.unscaledDeltaTime * 1000f;
            if (ms <= SpikeMs) return;
            Samples[_sampleWrite] = new SpikeSample { Milliseconds = ms, Cause = _lastCause };
            _sampleWrite = (_sampleWrite + 1) % SampleCapacity;
            if (_sampleCount < SampleCapacity) _sampleCount++;

            if (Time.unscaledTime >= _nextReportAt)
            {
                _nextReportAt = Time.unscaledTime + 1f;
                Debug.Log($"[SPIKE] ms={ms:0.00} cause={_lastCause} buffered={_sampleCount}");
            }
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
