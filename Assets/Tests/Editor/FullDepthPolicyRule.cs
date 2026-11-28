using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-1988 (P2151, P2160): the rule of the FullDepth gate. CHAPTER 1 (the player IS a starter-collection player): the stage is played with the SAME player policy as the adaptive dry run and AdaptiveStageWinTests (AdaptiveEnemyHp.ApplyPlayerPolicy: reinforce at an open window, the human-like spell choice) through the real game path
    /// (Campaign launch, Auto Formation, Start Battle), and passes with AT LEAST 2 wins on 3 seeds. CHAPTERS 2 AND 3 do NOT assert winnability (a starter collection is not their beta player): each stage must run to a result inside the tick cap and its adaptive record must be consistent (<see cref="AdaptiveRecordProblems"/>).
    /// A stage that really wins p of its matches fails the chapter 1 rule with probability 3 p'^2 p + p'^3 (p' = 1 - p): 1.6 percent at p = 92.5 percent, 0.1 percent at p = 97 percent.
    /// Seeds: 42, 7 and 1000 deal DIFFERENT hands (the 10-card starter deck deals 9: the card left out is the last element of the seeded shuffle, 6, 3 and 1 for these seeds). The earlier 42, 7, 19 gave 6, 3 and 6: the seeds 42 and 19 played identical matches on every stage (CU p2159), so the rule had two samples, not three.
    /// </summary>
    public static class FullDepthPolicyRule
    {
        public static readonly int[] Seeds = { 42, 7, 1000 };
        public const int RequiredWins = 2;

        /// <summary>One line: stage, seed, winner, clashes, remaining Avatar HP of both sides, the stage's enemy deck and the adaptive record of THIS match (path, hp0, enemy HP used, fallback reason).</summary>
        public static string Describe(CampaignStageData stage, int seed, MatchResult r)
        {
            AdaptiveEnemyHp.Result a = GameBootstrap.LastAdaptiveResult;
            return stage.stageId + "#" + seed + " " + (r.IsVictory ? "WIN" : "LOSS") + " clashes=" + r.TicksTaken + " playerHp=" + r.PlayerHealthRemaining + "/" + r.PlayerMaxHealth + " enemyHp=" + r.EnemyHealthRemaining + "/" + r.EnemyMaxHealth
                + " enemyDeck=[" + string.Join(",", stage.enemyDeckCardIds ?? new string[0]) + "] adaptive=" + (a == null ? "off or no record" : "path=" + a.Path + " hp0=" + a.Hp0 + " hpUsed=" + a.EnemyMaxHp + " tierHp=" + a.TierHp + " target=" + a.TargetTicks + (a.UsedFallback ? " fallback=" + a.Reason : string.Empty));
        }

        public static string Verdict(string stageId, int wins, IEnumerable<string> records) =>
            "Stage " + stageId + " must be winnable by a fresh starter-collection player (a valid saved deck, Auto Formation, the adaptive dry run's own player policy: reinforce at a window, the human-like spell choice): at least " + RequiredWins + " of " + Seeds.Length + " seeds, got " + wins + ". Records: " + string.Join(" | ", records);

        /// <summary>
        /// The consistency of one adaptive record (empty = consistent): present when the adaptive flag is on, no negative or NaN number, a positive enemy HP, the floor and the rules of its path: an adaptive result is inside [floor, 30 x tier HP] with the correction factor in [0.5, 2];
        /// a lost calibration is at most max(floor, 1.5 x tier HP) and at least the floor; any other fallback is exactly the fallback HP.
        /// </summary>
        public static IReadOnlyList<string> AdaptiveRecordProblems(string stageId, int seed, AdaptiveEnemyHp.Result r, bool adaptiveFlagOn)
        {
            var p = new List<string>(); string who = stageId + "#" + seed + ": ";
            if (r == null) { if (adaptiveFlagOn) p.Add(who + "the adaptive flag is on but there is no adaptive record"); return p; }
            if (r.EnemyMaxHp <= 0) p.Add(who + "enemy HP " + r.EnemyMaxHp);
            if (r.Hp0 < 0 || r.TierHp <= 0 || r.FallbackHp < 0 || r.TargetTicks <= 0) p.Add(who + "a negative or zero field: hp0=" + r.Hp0 + " tier=" + r.TierHp + " fallback=" + r.FallbackHp + " target=" + r.TargetTicks);
            if (float.IsNaN(r.Output) || float.IsInfinity(r.Output) || float.IsNaN(r.Factor) || float.IsInfinity(r.Factor) || r.Output < 0f) p.Add(who + "output=" + r.Output + " factor=" + r.Factor);
            int floor = System.Math.Max(AdaptiveEnemyHp.MinEnemyHp, r.TierHp);
            if (!r.UsedFallback)
            {
                if (r.EnemyMaxHp < floor || r.EnemyMaxHp > System.Math.Max(floor, AdaptiveEnemyHp.CeilMultiplier * r.TierHp)) p.Add(who + "adaptive HP " + r.EnemyMaxHp + " outside [" + floor + ", " + AdaptiveEnemyHp.CeilMultiplier * r.TierHp + "]");
                if (r.Factor < AdaptiveEnemyHp.MinFactor - 0.001f || r.Factor > AdaptiveEnemyHp.MaxFactor + 0.001f) p.Add(who + "factor " + r.Factor + " outside the clamp");
            }
            else if (r.Reason != null && r.Reason.Contains("lost the calibration battle"))
            {
                if (r.EnemyMaxHp < floor || r.EnemyMaxHp > System.Math.Max(floor, UnityEngine.Mathf.RoundToInt(AdaptiveEnemyHp.LostRunCapFactor * r.TierHp))) p.Add(who + "lost-run HP " + r.EnemyMaxHp + " outside [" + floor + ", " + System.Math.Max(floor, UnityEngine.Mathf.RoundToInt(AdaptiveEnemyHp.LostRunCapFactor * r.TierHp)) + "]");
            }
            else if (r.EnemyMaxHp != r.FallbackHp) p.Add(who + "fallback HP " + r.EnemyMaxHp + " is not the fallback HP " + r.FallbackHp + " (reason: " + r.Reason + ")");
            return p;
        }
    }
}
