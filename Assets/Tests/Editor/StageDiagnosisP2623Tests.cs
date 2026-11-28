using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2623: diagnosis of the P2622 outliers (2-2, 3-21, 3-29, plus the chapter 1 tutorial stages on the campaign path) and the pacing-offset sensitivity. Test code only: no balance number changes.</summary>
    public class StageDiagnosisP2623Tests : BattleSkillsAndFullBattleP2618Tests
    {
        private static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static readonly CultureInfo F = CultureInfo.InvariantCulture;
        private static readonly Func<Card, Lane[]> Prefs = card => card.Id == "warrior" || card.Id == "novice_knight" ? new[] { Lane.Front, Lane.Middle, Lane.Back } : card.Id == "goblin_caster" || card.Id == "archer_elf" ? new[] { Lane.Back, Lane.Middle, Lane.Front } : new[] { Lane.Middle, Lane.Front, Lane.Back };

        private static string Dump(object o)
        {
            if (o == null) return "null"; Type t = o.GetType();
            if (o is string || t.IsPrimitive || t.IsEnum) return Convert.ToString(o, F);
            if (o is IEnumerable en) return "[" + string.Join("; ", en.Cast<object>().Select(Dump)) + "]";
            return "{" + string.Join(", ", t.GetFields(BindingFlags.Public | BindingFlags.Instance).Select(f => f.Name + "=" + (f.FieldType == typeof(Card) ? ((Card)f.GetValue(o))?.Id : Dump(f.GetValue(o))))) + "}";
        }

        [Test, Explicit("P2623"), Timeout(3000000)]
        public void P2623_Diagnose()
        {
            var all = BetaStageData.Current.stages.Select(s => s.stageId).ToList(); var sb = new StringBuilder("# P2623 diagnosis rows" + Environment.NewLine + Environment.NewLine); var rows = new StringBuilder();
            foreach (string id in new[] { "1-1", "1-2", "1-3", "2-1", "2-2", "2-3", "3-20", "3-21", "3-22", "3-28", "3-29", "3-30" })
            {
                int idx = all.IndexOf(id) + 1; var (lvl, cl, sl) = BetaStageBalanceP2622Tests.Pace(idx); BetaStageRow row = BetaStageData.Stage(id); CampaignStageData st = CampaignMapPresenter.GetStageForTests(id);
                BattleRules.SetV2(true); BattleV2Config.ApplyForMatch(id); string band = Dump(BattleV2Config.Active); string trickle = Dump(EnemyTrickle.ForStage(id));
                sb.AppendLine($"## {id} (file index {idx}, pace level {lvl})").AppendLine();
                sb.AppendLine($"- beta_stage_data row: bandTemplate {row.bandTemplate}, targetClashes {row.targetClashes}, isMajor {row.isMajor}, isBoss {row.isBoss}, wave2 {row.wave2}, enemySkillLevel {row.enemySkillLevel} (effective {BetaStageData.EnemySkillLevelFor(id)})");
                sb.AppendLine($"- stage: \"{st.title}\" / {st.enemyName}; enemy deck (static list in CampaignMapPresenter, {st.enemyDeckCardIds.Count()} cards): " + string.Join(", ", st.enemyDeckCardIds.Select(cid => { Card c = CardDatabase.Instance.GetCard(cid); string a = CardSkillCatalog.ArchetypeOf(cid); return $"{cid} {c.Attack}/{c.Health} cost {c.ResourceCost} rarity {c.Rarity}{(string.IsNullOrEmpty(a) ? "" : " skill " + a + " L" + BetaStageData.EnemySkillLevelFor(id))}"; })));
                sb.AppendLine($"- band (BattleV2Config.Active): {band}"); sb.AppendLine($"- trickle schedule: {trickle}").AppendLine();
                for (int seed = 1; seed <= 40; seed++)
                {
                    Match m = PlayMatch(id, seed, StarterDeck, StarterDeck, Prefs, _ => (cl, sl), false, lvl, lvl, lvl);
                    rows.AppendLine(string.Join("\t", id, seed, m.Result.IsVictory ? 1 : 0, m.Clashes, m.Stars, m.PlayerHp, m.PlayerMax, m.EnemyMax, m.AdaptivePath, m.AdaptiveFallback ? 1 : 0, m.AdaptiveHp0, m.AdaptiveProbe, m.AdaptiveFactor.ToString("0.00", F), m.PlayerDeployedIds, m.EnemyDeployedIds, "\"" + m.AdaptiveReason.Replace("\t", " ") + "\""));
                }
            }
            Directory.CreateDirectory(Path.Combine(Root, "docs", "p2623_rows"));
            File.WriteAllText(Path.Combine(Root, "docs", "p2623_rows", "diag.tsv"), rows.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(Root, "docs", "p2623_rows", "diag_stages.md"), sb.ToString(), new UTF8Encoding(false));
        }

        [Test, Explicit("P2623"), Timeout(3000000)]
        public void P2623_Sensitivity()
        {
            var all = BetaStageData.Current.stages.Select(s => s.stageId).ToList(); var rows = new StringBuilder();
            foreach (int off in new[] { -2, 0, 2 })
                foreach (string id in new[] { "1-3", "2-1", "2-2", "2-3", "3-20", "3-21", "3-22", "3-29" })
                {
                    int idx = all.IndexOf(id) + 1; var (lvl0, cl, sl) = BetaStageBalanceP2622Tests.Pace(idx); int lvl = Math.Max(1, lvl0 + off);
                    for (int seed = 1; seed <= 40; seed++)
                    {
                        Match m = PlayMatch(id, seed, StarterDeck, StarterDeck, Prefs, _ => (cl, sl), false, lvl, lvl, lvl);
                        rows.AppendLine(string.Join("\t", off, id, lvl, seed, m.Result.IsVictory ? 1 : 0, m.Clashes, m.Stars, m.PlayerHp, m.PlayerMax, m.EnemyMax));
                    }
                }
            Directory.CreateDirectory(Path.Combine(Root, "docs", "p2623_rows"));
            File.WriteAllText(Path.Combine(Root, "docs", "p2623_rows", "sens.tsv"), rows.ToString(), new UTF8Encoding(false));
        }

        [Test, Explicit("P2623"), Timeout(3000000)]
        public void P2623_Trace()
        {
            var all = BetaStageData.Current.stages.Select(s => s.stageId).ToList(); var rows = new StringBuilder(); var runs = new List<string>();
            AdaptiveEnemyHp.DryRunFinishedForTests = c => runs.Add($"{c.EnemyState.MaxAvatarHealth}:{c.TickCount}:{(c.EnemyState.IsDefeated && !c.PlayerState.IsDefeated ? "W" : "L")}");
            try
            {
                foreach (string id in new[] { "1-3", "2-1", "2-2", "2-3", "3-21", "3-29" })
                {
                    int idx = all.IndexOf(id) + 1; var (lvl, cl, sl) = BetaStageBalanceP2622Tests.Pace(idx);
                    for (int seed = 1; seed <= 40; seed++)
                    {
                        runs.Clear(); Match m = PlayMatch(id, seed, StarterDeck, StarterDeck, Prefs, _ => (cl, sl), false, lvl, lvl, lvl);
                        rows.AppendLine(string.Join("	", id, seed, m.Result.IsVictory ? 1 : 0, m.Clashes, m.EnemyMax, m.AdaptiveReason.Replace("	", " "), string.Join(" | ", runs)));
                    }
                }
            }
            finally { AdaptiveEnemyHp.DryRunFinishedForTests = null; }
            Directory.CreateDirectory(Path.Combine(Root, "docs", "p2623_rows"));
            File.WriteAllText(Path.Combine(Root, "docs", "p2623_rows", "trace.tsv"), rows.ToString(), new UTF8Encoding(false));
        }
    }
}
