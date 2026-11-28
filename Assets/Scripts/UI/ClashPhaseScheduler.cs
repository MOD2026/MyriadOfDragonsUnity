using System;
using System.Collections.Generic;
using MyriadOfDragons.Battle;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    [Serializable] public sealed class ClashPhaseScheduleConfig
    {
        // BS P1531: active lane budget is 3500 ms at 1x. These are presentation beats only;
        // combat has already resolved all lanes before this schedule is created.
        public int anticipationMs = 250, runOutMs = 450, attackMs = 850, supportMs = 0, impactMs = 300, damageNumberMs = 250, reactionMs = 450, deathHoldMs = 400, recoveryMs = 350, laneReadMs = 200;
        /// <summary>P2510 (docs/ROUND3_DESIGN_SPEC_2026-11-25.md section 3): the 4.5 s Battle V2 clash choreography: approach 900 | anticipation 450 | strike 650 | impact 500 | damage number and health drain 500 | return 900 | lane-result read 600 (the sum is 4500). The reaction and the death hold run INSIDE the impact and damage windows (0 of their own), so a death never adds time.</summary>
        public static ClashPhaseScheduleConfig V2Choreography => new ClashPhaseScheduleConfig { anticipationMs = 450, runOutMs = 900, attackMs = 650, supportMs = 0, impactMs = 500, damageNumberMs = 500, reactionMs = 0, deathHoldMs = 0, recoveryMs = 900, laneReadMs = 400 };      // P2521: the lane read is 600 ms for the first lane and ends with the clash for the others (lanes start 100 ms apart: 600, 500, 400): the whole clash is 4500 ms
        public static ClashPhaseScheduleConfig Default => BattleRules.V2 ? V2Choreography : new ClashPhaseScheduleConfig();
    }
    public readonly struct ClashPhaseSchedule
    {
        public readonly struct LaneWindow { public readonly int StartMs, EndMs; public LaneWindow(int startMs, int endMs) { StartMs = startMs; EndMs = endMs; } }
        public readonly int AnticipationMs, RunOutMs, AttackMs, SupportMs, ImpactMs, DamageNumberMs, ReactionMs, DeathHoldMs, RecoveryMs, LaneReadMs;
        public ClashPhaseSchedule(ClashPhaseScheduleConfig c, float speed, bool emptyLane, bool decisive)
        { float k = 1f / Mathf.Max(1f, speed); AnticipationMs = Mathf.RoundToInt(c.anticipationMs * k); RunOutMs = emptyLane || decisive ? 0 : Mathf.RoundToInt(c.runOutMs * k); AttackMs = emptyLane ? 0 : Mathf.RoundToInt(c.attackMs * k); SupportMs = emptyLane || decisive ? 0 : Mathf.RoundToInt(c.supportMs * k); ImpactMs = emptyLane ? 0 : Mathf.RoundToInt(c.impactMs * k); DamageNumberMs = emptyLane ? 0 : Mathf.RoundToInt(c.damageNumberMs * k); ReactionMs = emptyLane ? 0 : Mathf.RoundToInt(c.reactionMs * k); DeathHoldMs = emptyLane || !decisive ? 0 : Mathf.RoundToInt(c.deathHoldMs * k); RecoveryMs = emptyLane || decisive ? 0 : Mathf.RoundToInt(c.recoveryMs * k); LaneReadMs = Mathf.Min(1000, Mathf.RoundToInt(c.laneReadMs * k)); }
        public int AuthoredMs => AnticipationMs + RunOutMs + AttackMs + SupportMs + ImpactMs + DamageNumberMs + ReactionMs + DeathHoldMs + RecoveryMs + LaneReadMs;
        public static ClashPhaseSchedule Build(float speed, bool emptyLane, bool decisive) => new ClashPhaseSchedule(ClashPhaseScheduleConfig.Default, speed, emptyLane, decisive);
        public static bool ShouldSkipPresentation(bool skipPressed) => skipPressed;
        public const int ActiveLaneBudgetMs = 3500;
        public static readonly int[] LaneOrder = { 0, 1, 2 };
        public static List<int> ActiveLaneOrder(bool frontActive, bool middleActive, bool backActive)
        {
            var result = new List<int>(3);
            if (frontActive) result.Add(0);
            if (middleActive) result.Add(1);
            if (backActive) result.Add(2);
            return result;
        }
        public static int TotalPresentationMs(int activeLaneCount, float speed)
            => Mathf.RoundToInt(Mathf.Max(0, activeLaneCount) * ActiveLaneBudgetMs / Mathf.Max(1f, speed));
        public static LaneWindow[] BuildLaneWindows(int activeLaneCount, float speed)
        {
            int count = Mathf.Max(0, activeLaneCount), budget = Mathf.RoundToInt(ActiveLaneBudgetMs / Mathf.Max(1f, speed));
            var windows = new LaneWindow[count];
            for (int i = 0; i < count; i++) windows[i] = new LaneWindow(i * budget, (i + 1) * budget);
            return windows;
        }
    }
}
