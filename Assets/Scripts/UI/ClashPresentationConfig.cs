using System;
using System.Collections.Generic;
using MyriadOfDragons.Battle;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Presentation-only timing loaded from Config/clash_presentation.json.</summary>
    [Serializable]
    public sealed class ClashPresentationConfig
    {
        public int introMs = 3000;
        public int[] clashMs = { 2600, 2600, 2800, 3200, 2900, 2900, 3000, 3200, 2900, 2900, 3100, 4200 };
        public bool repeatCompressionEnabled = true;
        public int[] repeatClashMs = { 2050, 2050, 2150, 2250, 2150, 2150, 2200, 2250, 2150, 2150, 2200, 2250 };
        public int laneStaggerMs = 200;
        public int victoryMs = 4000;
        public int finalBlowSlowMotionMs = 200;
        public float finalBlowTimeScale = 0.35f;

        private static ClashPresentationConfig _current;

        public static ClashPresentationConfig Current
        {
            get
            {
                if (_current != null) return _current;
                TextAsset asset = Resources.Load<TextAsset>("Config/clash_presentation");
                try { _current = asset == null ? new ClashPresentationConfig() : JsonUtility.FromJson<ClashPresentationConfig>(asset.text); }
                catch (Exception) { _current = new ClashPresentationConfig(); }
                if (_current == null) _current = new ClashPresentationConfig();
                if (_current.clashMs == null || _current.clashMs.Length == 0) _current.clashMs = new ClashPresentationConfig().clashMs;
                return _current;
            }
        }

        public int DurationMs(int clashNumber)
        {
            if (BattleRules.V2) return 4500;      // P2510: a Battle V2 clash is 4.5 s (the choreography of ClashPhaseScheduleConfig.V2Choreography sums to 4500); the classic geometry keeps its table
            bool repeat = repeatCompressionEnabled && PlayerPrefs.GetInt("FR445_FirstCompletedBattle", 0) != 0;
            int[] source = repeat && repeatClashMs != null && repeatClashMs.Length > 0 ? repeatClashMs : clashMs;
            int index = Mathf.Clamp(clashNumber - 1, 0, source.Length - 1);
            return Mathf.Max(0, source[index]);
        }

        /// <summary>P2521: under Battle V2 the lanes start 100 ms apart (0, 100, 200): with the last phase of the choreography as the lane read the last lane still ends inside the 4500 ms of the clash.</summary>
        public int LaneDelayMs(int lane) => Mathf.Max(0, lane) * (BattleRules.V2 ? 100 : Mathf.Max(0, laneStaggerMs));

        public int TotalMs(int completedClashes)
        {
            int total = Mathf.Max(0, introMs) + Mathf.Max(0, victoryMs);
            int count = Mathf.Clamp(completedClashes, 0, clashMs.Length);
            for (int i = 1; i <= count; i++) total += DurationMs(i);
            return total;
        }

        public void LogClash(int clashNumber)
        {
            Debug.Log("[CLASHPRES] clash=" + clashNumber + " startMs=" + (TotalMs(clashNumber - 1) - victoryMs) + " durationMs=" + DurationMs(clashNumber) + " front=0 middle=" + LaneDelayMs(1) + " back=" + LaneDelayMs(2));
        }

        public void LogBattleTime(int completedClashes)
        {
            int clashes = TotalMs(completedClashes) - Mathf.Max(0, introMs) - Mathf.Max(0, victoryMs);
            Debug.Log("[BATTLETIME] introMs=" + Mathf.Max(0, introMs) + " clashesMs=" + clashes + " victoryMs=" + Mathf.Max(0, victoryMs) + " totalMs=" + TotalMs(completedClashes));
        }

        public void LogMeasuredBattleTime(IList<int> clashDurationsMs, float skillSeconds, float elapsedSeconds, int speed)
        {
            int totalClashes = 0;
            if (clashDurationsMs != null) foreach (int duration in clashDurationsMs) totalClashes += Mathf.Max(0, duration);
            Debug.Log("[BATTLETIME] measuredClashesMs=" + totalClashes + " clashDurationsMs=" + (clashDurationsMs == null ? string.Empty : string.Join(",", clashDurationsMs)) + " totalAt" + speed + "xMs=" + Mathf.RoundToInt(elapsedSeconds * 1000f) + " skillTimeMs=" + Mathf.RoundToInt(skillSeconds * 1000f));
        }

        public static void ResetForTests() { _current = null; }
    }
}
