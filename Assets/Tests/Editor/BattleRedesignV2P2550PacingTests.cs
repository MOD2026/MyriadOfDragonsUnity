using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2550 part 3: pacing of the 3-minute battle loop for chapters 1-3, READ from the economy code (stage rewards, stamina cost per attempt, stamina cap) and the measured fight lengths (frozen rows). No economy value is changed.</summary>
    public partial class BattleRedesignV2Tests
    {
        [Test, Explicit("P2550"), Timeout(600000)]
        public void P2550_Pacing()
        {
            var sb = new StringBuilder("# P2550 part 3 - stamina and reward pacing of the 3-minute loop, chapters 1-3 (read from the code, measured fight lengths)" + Environment.NewLine + Environment.NewLine);
            const double ClashSeconds = 4.5;
            sb.AppendLine($"Read from code: campaign attempt cost = {GameBootstrap.CampaignStaminaCostPerAttempt} Stamina (GameBootstrap.CampaignStaminaCostPerAttempt); Stamina cap {new PlayerProfile().maxStamina}, a new profile starts full ({new PlayerProfile().stamina}). Campaign gold and gems are paid on the FIRST CLEAR only (HomePagePresenter.ApplyFirstClearRewards; a repeat win pays nothing). Clash = {ClashSeconds} s (docs/BATTLE_V2_FROZEN_CONFIG_2026-11-25.md).").AppendLine();
            var rows = new List<R50>(); foreach (int ch in new[] { 1, 2, 3 }) rows.AddRange(L50("frozen", ch));
            sb.AppendLine().AppendLine("| chapter | stages (incl. 1-1..1-3 tutorial band) | bosses | first-clear gold total | first-clear gems total | mean fight (standard, clashes) | mean fight (minimum saver / stress) | standard win | weak win |").AppendLine("|---|---|---|---|---|---|---|---|---|");
            var stages = CampaignMapPresenter.GetAllStagesForTests().Where(s => s != null && s.stageId != null).ToList();
            double totalSec = 0, totalGold = 0, totalGems = 0; int totalAttempts = 0;
            foreach (int ch in new[] { 1, 2, 3 })
            {
                var cs = stages.Where(s => s.stageId.StartsWith(ch + "-")).ToList();
                var std = rows.Where(r => r.Ch == ch && r.Style == "spend").ToList(); var weak = rows.Where(r => r.Ch == ch && (r.Style == "minsave" || r.Style == "save3")).ToList();
                double mc = std.Count == 0 ? double.NaN : std.Average(r => r.Clashes), wc = weak.Count == 0 ? double.NaN : weak.Average(r => r.Clashes);
                double wStd = std.Count == 0 ? double.NaN : std.Count(r => r.Won) / (double)std.Count, wWeak = weak.Count == 0 ? double.NaN : weak.Count(r => r.Won) / (double)weak.Count;
                int gold = cs.Sum(s => s.goldReward), gems = cs.Sum(s => s.gemReward);
                sb.AppendLine($"| {ch} | {cs.Count} | {cs.Count(s => s.isBoss)} | {gold} | {gems} | {F99(mc)} | {F99(wc)} | {F99(100 * wStd, "0.0")}% | {F99(100 * wWeak, "0.0")}% |");
                double attempts = cs.Count / Math.Max(0.01, wStd); double sec = attempts * mc * ClashSeconds;
                totalSec += sec; totalGold += gold; totalGems += gems; totalAttempts += (int)Math.Ceiling(attempts);
                sb.AppendLine();
                sb.AppendLine($"Chapter {ch}: a first run of all {cs.Count} stages needs {F99(attempts, "0.0")} attempts at the standard win rate = {F99(attempts * GameBootstrap.CampaignStaminaCostPerAttempt, "0")} Stamina and {F99(sec / 60, "0")} minutes of battle time (excluding formation and menus); first-clear income {gold} gold, {gems} gems -> {F99(gold / (sec / 3600), "0")} gold/hour and {F99(gems / (sec / 3600), "0")} gems/hour while progressing; a repeat clear pays 0.").AppendLine();
                sb.AppendLine("(per-stage rewards: " + string.Join(", ", cs.OrderBy(s => int.Parse(s.stageId.Substring(s.stageId.IndexOf('-') + 1))).Select(s => s.stageId + " " + s.goldReward + "g/" + s.gemReward + "gem" + (s.isBoss ? " boss" : ""))) + ")").AppendLine();
            }
            sb.AppendLine($"## Chapters 1-3 together: {totalAttempts} attempts = {totalAttempts * GameBootstrap.CampaignStaminaCostPerAttempt} Stamina against a cap of 100 ({F99(100.0 * totalAttempts * GameBootstrap.CampaignStaminaCostPerAttempt / 100, "0")}% of one full bar), {F99(totalSec / 60, "0")} minutes ({F99(totalSec / 3600, "0.0")} hours) of battle time; {F99(totalGold, "0")} gold and {F99(totalGems, "0")} gems over the whole first run ({F99(totalGold / (totalSec / 3600), "0")} gold/hour, {F99(totalGems / (totalSec / 3600), "0")} gems/hour).");
            sb.AppendLine().AppendLine($"Fights per Stamina bar: 100 / {GameBootstrap.CampaignStaminaCostPerAttempt} = {100 / GameBootstrap.CampaignStaminaCostPerAttempt} attempts = {F99(100.0 / GameBootstrap.CampaignStaminaCostPerAttempt * 3 / 60, "0.0")} hours of 3-minute fights per full bar. No time-based Stamina regeneration exists in the code (a grep of Assets/Scripts found only Restore calls from the Shop potion, VIP / Loyalty claims, Daily login (+5, DailyLoginQuestsService.LoginStamina in the source), Daily quests (+3 each) and the Memory Expedition).");
            File.WriteAllText(D99("P2550_PACING_2026-11-26.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
