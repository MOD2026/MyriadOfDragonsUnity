using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using MyriadOfDragons.UI;

/// <summary>CR-198 number sheet, parts C (spells), E (economy) and F (campaign pace).</summary>
public static class SheetCEF
{
    public sealed class SpellRow
    {
        public AvatarSpell S; public string Family; public double PerTarget, TotalAt3, PerEnergy; public int CastsPerMatch, EnergyCasts, CooldownCasts, Targets;
        public double UnitHpFractionCh1, UnitHpFractionCh5, UnitHpFractionCh10; public bool IsDamage, IsHeal, IsShield;
    }
    public static List<SpellRow> Spells = new List<SpellRow>();
    public static Dictionary<int, double> UnitHpByChapter = new Dictionary<int, double>();

    public static int ChapterOf(string stageId) => int.Parse(stageId.Split('-')[0]);

    public static void ChapterUnitHp(List<Card> pool)
    {
        foreach (var g in SimData.Stages.GroupBy(s => ChapterOf(s.stageId)))
        {
            var hp = new List<int>();
            foreach (var s in g) if (s.enemyDeckCardIds != null) foreach (string id in s.enemyDeckCardIds) { var c = pool.FirstOrDefault(p => p.Id == id); if (c != null) hp.Add(c.Health); }
            if (hp.Count > 0) UnitHpByChapter[g.Key] = hp.Average();
        }
    }

    public static string C(List<Card> pool)
    {
        ChapterUnitHp(pool);
        var sb = new StringBuilder();
        List<AvatarSpell> cat = AvatarSpell.CreateCatalog();
        sb.AppendLine("## C. Spells: all " + cat.Count + " in `AvatarSpell.CreateCatalog()`");
        sb.AppendLine();
        sb.AppendLine("Energy income: 18 per clash plus 2 per living Back-lane unit (0 to 6 with a full Back lane), Energy starts at 0 each match and caps at 100. A cast needs its Energy and the spell off cooldown. **Casts per 12-clash match** = the smaller of the Energy-limited count (income over 12 clashes with a full Back lane, 18+6 = 24 per clash = 288, divided by cost) and the cooldown-limited count (one at clash 1, then one every `CooldownTicks`). Targets: a lane effect hits 3 units, an all-lane effect 9, cross-lane 3 + 2 x 3, Avatar Strike 1 (the Avatar). Damage is Magnitude per unit; Avatar Strike takes Magnitude straight off Avatar HP.");
        sb.AppendLine();
        sb.AppendLine("Average enemy unit HP in the Campaign stage rosters: chapter 1 = " + Hp(1) + ", chapter 5 = " + Hp(5) + ", chapter 10 = " + Hp(10) + ".");
        sb.AppendLine();
        sb.AppendLine("| Id | Name | School | Effect | Cost | Cooldown | Magnitude | 2nd | Casts/match (energy / cooldown) | Value per cast (3-unit lane) | Value per Energy | Share of a ch.1 / ch.5 / ch.10 unit's HP per hit |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
        double incomeFull = 18 + 3 * BattleController.BackLaneEnergyPerCard;
        foreach (AvatarSpell s in cat)
        {
            var r = new SpellRow { S = s, Family = s.School.ToString() };
            int targets = 0; double perTarget = s.Magnitude;
            switch (s.Effect)
            {
                case SpellEffect.LaneDamage: targets = 3; r.IsDamage = true; break;
                case SpellEffect.AllLaneDamage: targets = 9; r.IsDamage = true; break;
                case SpellEffect.CrossLaneDamage: targets = 3; r.IsDamage = true; break;
                case SpellEffect.AvatarStrike: targets = 1; r.IsDamage = true; break;
                case SpellEffect.LaneHeal: targets = 3; r.IsHeal = true; break;
                case SpellEffect.LaneShield: targets = 3; r.IsShield = true; break;
                case SpellEffect.LaneAttackBuff: targets = 3; break;
                case SpellEffect.AllLaneAttackBuff: targets = 9; break;
                default: targets = 0; break;
            }
            r.Targets = targets;
            r.PerTarget = perTarget;
            r.TotalAt3 = s.Effect == SpellEffect.CrossLaneDamage ? s.Magnitude * 3 + s.SecondaryMagnitude * 6 : s.Magnitude * targets;
            r.PerEnergy = s.EnergyCost > 0 ? r.TotalAt3 / s.EnergyCost : 0;
            r.EnergyCasts = s.EnergyCost > 0 ? (int)Math.Floor(12 * incomeFull / s.EnergyCost) : 99;
            r.CooldownCasts = 1 + (int)Math.Floor(11.0 / Math.Max(1, s.CooldownTicks));
            r.CastsPerMatch = Math.Min(r.EnergyCasts, r.CooldownCasts);
            r.UnitHpFractionCh1 = Hp1(1) > 0 ? s.Magnitude / Hp1(1) : 0; r.UnitHpFractionCh5 = Hp1(5) > 0 ? s.Magnitude / Hp1(5) : 0; r.UnitHpFractionCh10 = Hp1(10) > 0 ? s.Magnitude / Hp1(10) : 0;
            Spells.Add(r);
            string desc = (s.Description ?? "").Replace("|", "/");
            bool numeric = r.IsDamage || r.IsHeal || r.IsShield;
            sb.AppendLine("| " + s.Id + " | " + s.Name + " | " + s.School + " | " + s.Effect + " | " + s.EnergyCost + " | " + s.CooldownTicks + " | " + s.Magnitude + " | " + s.SecondaryMagnitude + " | " + r.CastsPerMatch + " (" + r.EnergyCasts + " / " + r.CooldownCasts + ") | " + (numeric ? r.TotalAt3.ToString("0.#") : "-") + " | " + (numeric ? r.PerEnergy.ToString("0.00") : "-") + " | " + (numeric && Hp1(1) > 0 ? (r.UnitHpFractionCh1 * 100).ToString("0") + "% / " + (r.UnitHpFractionCh5 * 100).ToString("0") + "% / " + (r.UnitHpFractionCh10 * 100).ToString("0") + "%" : "-") + " |");
        }
        sb.AppendLine();
        sb.AppendLine("Effect text per spell (from `AvatarSpell.Description`):");
        sb.AppendLine();
        foreach (AvatarSpell s in cat) sb.AppendLine("- **" + s.Name + "** (" + s.EnergyCost + " Energy, " + s.CooldownTicks + " cooldown): " + (s.Description ?? "").Replace("\n", " "));
        sb.AppendLine();
        return sb.ToString();
    }

    private static string Hp(int ch) => UnitHpByChapter.TryGetValue(ch, out double v) ? v.ToString("0.0") : "n/a";
    private static double Hp1(int ch) => UnitHpByChapter.TryGetValue(ch, out double v) ? v : 0;

    public static Dictionary<string, CombinedSixMonthEconomySimulation.Ledger> Ledgers = new Dictionary<string, CombinedSixMonthEconomySimulation.Ledger>();

    public static string E()
    {
        var sb = new StringBuilder();
        sb.AppendLine("## E. Economy");
        sb.AppendLine();
        sb.AppendLine("### Constants");
        sb.AppendLine();
        sb.AppendLine("| Item | Value | Source |");
        sb.AppendLine("|---|---|---|");
        sb.AppendLine("| Stamina cap (new profile) | " + new MyriadOfDragons.Save.PlayerProfile().maxStamina + " | `PlayerProfile.maxStamina` |");
        sb.AppendLine("| Stamina per Campaign attempt | " + GameBootstrap.CampaignStaminaCostPerAttempt + " | `GameBootstrap.CampaignStaminaCostPerAttempt` |");
        sb.AppendLine("| Stamina per Expedition clear | " + EmpireExpeditionOpenValues.StaminaCostPerClear + " | `EmpireExpeditionOpenValues` |");
        sb.AppendLine("| Expedition Gold per clear / daily Gold cap | " + EmpireExpeditionOpenValues.BaseGoldPerClear + " / " + EmpireExpeditionOpenValues.DailyExpeditionGoldCap + " | `EmpireExpeditionOpenValues` |");
        sb.AppendLine("| Expedition Materials per clear | " + EmpireExpeditionOpenValues.BaseMaterialsPerClear + " | `EmpireExpeditionOpenValues` |");
        sb.AppendLine("| Stamina regeneration over time | none found | a search of `Assets/Scripts` finds no timed regeneration: Stamina comes only from login, quests, shop potions, VIP, loyalty and Memory Expedition |");
        sb.AppendLine("| Daily login (Gold / Materials / Stamina) | " + DailyLoginQuestsService.LoginGoldBase + " + " + DailyLoginQuestsService.LoginGoldPerTier + " x tier / " + DailyLoginQuestsService.LoginMaterials + " / " + DailyLoginQuestsService.LoginStamina + " | `DailyLoginQuestsService` (6-day tier cycle) |");
        sb.AppendLine("| Daily quests, each of " + DailyLoginQuestsService.QuestSlotCount + " (Gold / Materials / Stamina) | " + DailyLoginQuestsService.QuestGold + " / " + DailyLoginQuestsService.QuestMaterials + " / " + DailyLoginQuestsService.QuestStamina + " | `DailyLoginQuestsService` |");
        sb.AppendLine("| Stamina from login + 3 quests per day | " + (DailyLoginQuestsService.LoginStamina + 3 * DailyLoginQuestsService.QuestStamina) + " | sum of the two lines above |");
        sb.AppendLine("| Energy Potion | +" + ShopStaminaCatalog.StaminaGrantPerPotion + " Stamina, Gem ladder " + string.Join(" / ", ShopStaminaCatalog.GemCosts) + " | `ShopStaminaCatalog` |");
        sb.AppendLine();
        sb.AppendLine("### Campaign first-clear rewards by chapter (the engine's stage table)");
        sb.AppendLine();
        sb.AppendLine("| Chapter | Stages | Gold | Gems | Materials |");
        sb.AppendLine("|---|---|---|---|---|");
        foreach (var g in SimData.Stages.GroupBy(s => ChapterOf(s.stageId)).OrderBy(g => g.Key))
            sb.AppendLine("| " + g.Key + " | " + g.Count() + " | " + g.Sum(s => s.goldReward).ToString("N0") + " | " + g.Sum(s => s.gemReward).ToString("N0") + " | " + g.Sum(s => s.materialsReward).ToString("N0") + " |");
        sb.AppendLine("| all | " + SimData.Stages.Count + " | " + SimData.Stages.Sum(s => s.goldReward).ToString("N0") + " | " + SimData.Stages.Sum(s => s.gemReward).ToString("N0") + " | " + SimData.Stages.Sum(s => s.materialsReward).ToString("N0") + " |");
        sb.AppendLine();
        sb.AppendLine("### Six-month timeline: `CombinedSixMonthEconomySimulation` (" + CombinedSixMonthEconomySimulation.SimulationDays + " days, three personas)");
        sb.AppendLine();
        sb.AppendLine("| Persona | Gems spent | Circuit Gold | Expedition Gold | Battle Pass free Gold | Total repeatable Gold | Empire L30 Gold sink (Castle + Barracks + Gate) | Shop Stamina purchases | Stamina granted by shop | Loyalty Gold |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
        foreach (CombinedSixMonthEconomySimulation.PersonaKind p in Enum.GetValues(typeof(CombinedSixMonthEconomySimulation.PersonaKind)))
        {
            var l = CombinedSixMonthEconomySimulation.Run(p, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            Ledgers[p.ToString()] = l;
            sb.AppendLine("| " + p + " | " + l.GemsSpent.ToString("N0") + " | " + l.SoloCircuitGold.ToString("N0") + " | " + l.ExpeditionGold.ToString("N0") + " | " + l.BattlePassFreeGoldClaimed.ToString("N0") + " | " + l.TotalRepeatableGoldEarned.ToString("N0") + " | " + l.EmpireL30GoldSink.ToString("N0") + " | " + l.ShopStaminaPurchases + " | " + l.ShopStaminaGranted.ToString("N0") + " | " + l.LoyaltyGoldClaimed.ToString("N0") + " |");
        }
        sb.AppendLine();
        return sb.ToString();
    }

    public static string F()
    {
        var sb = new StringBuilder();
        sb.AppendLine("## F. Campaign pace: the three BS-53 cohorts plus their relatives, current rules and the BS-53 package");
        sb.AppendLine();
        sb.AppendLine("From `ProgressionSimulationBs53.Run` (the engine's 180-day simulation, reproduced line for line in the validation file). Avatar level = 1 + wins (+1 per win, +0 per loss; the simulation counts every win a cohort plays each day). Chapter = the chapter of the last first-cleared stage. Stages cleared and open come from the Campaign stage table and the Gate floors.");
        sb.AppendLine();
        sb.AppendLine("| Cohort | Rules | Wins/day | Day 1 | Day 7 | Day 30 | Day 90 | Day 180 |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|");
        foreach (var c in ProgressionSimulationBs53.Cohorts)
            foreach (var rules in new[] { ProgressionSimulationBs53.RuleSet.Current(), ProgressionSimulationBs53.RuleSet.Bs53() })
            {
                var r = ProgressionSimulationBs53.Run(c, rules);
                string cell(int day)
                {
                    int played = Enumerable.Range(0, day).Count(d => c.Plays(d));
                    int level = 1 + played * c.Wins;
                    string chap = "-";
                    if (r.Base.StagesAt.TryGetValue(day, out int[] st) && st[0] > 0 && st[0] <= SimData.Stages.Count) chap = "ch" + ChapterOf(SimData.Stages[st[0] - 1].stageId) + " (" + st[0] + " cleared)";
                    else if (day == 1) chap = "ch1";
                    return "L" + level + ", " + chap;
                }
                sb.AppendLine("| " + c.Name + " | " + rules.Label + " | " + c.Wins + " | " + cell(1) + " | " + cell(7) + " | " + cell(30) + " | " + cell(90) + " | " + cell(180) + " |");
            }
        sb.AppendLine();
        sb.AppendLine("Stage clears are only reported by the engine's simulation at days 30, 60, 90, 120, 150 (`StagesAt`); other cells show the level only.");
        sb.AppendLine();
        return sb.ToString();
    }
}
