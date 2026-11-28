using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Season;
using MyriadOfDragons.Save;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.UI;

/// <summary>CR-198 step 3: fail-proof checks over the tables produced by SheetAB / SheetCEF. Every line is PASS or FAIL with the evidence.</summary>
public static partial class Checks
{
    public static readonly List<(bool pass, string name, string detail)> All = new List<(bool, string, string)>();
    private static void Add(bool pass, string name, string detail) => All.Add((pass, name, detail));

    public static void Run(List<Card> pool)
    {
        All.Clear();
        var av = SheetAB.Avatar;
        // ---- Avatar table
        Add(av.Zip(av.Skip(1), (a, b) => b.Cap >= a.Cap).All(x => x), "Avatar Resource cap never falls with level (1-100)", "levels " + av.First().Level + "-" + av.Last().Level);
        var hpDrops = av.Zip(av.Skip(1), (a, b) => (a, b)).Where(p => p.b.Hp < p.a.Hp).Select(p => p.a.Level + "->" + p.b.Level + " (" + p.a.Hp + "->" + p.b.Hp + ")").ToList();
        Add(hpDrops.Count == 0, "Player starting HP never falls with level", hpDrops.Count == 0 ? "monotonic" : "falls at " + string.Join(", ", hpDrops) + ": the onboarding bonus tapers away faster than the first tier bonus arrives");
        var aiDrops = av.Zip(av.Skip(1), (a, b) => (a, b)).Where(p => p.b.AiHp < p.a.AiHp).Select(p => p.a.Level + "->" + p.b.Level + " (" + p.a.AiHp + "->" + p.b.AiHp + ")").ToList();
        Add(aiDrops.Count == 0, "AI Avatar HP never falls with level", aiDrops.Count == 0 ? "monotonic" : "falls at " + string.Join(", ", aiDrops));
        int lastGrowth = av.Where((r, i) => i > 0 && (r.Cap != av[i - 1].Cap || r.Hp != av[i - 1].Hp)).Last().Level;
        var dead = av.Where(r => r.Level > lastGrowth && r.Level >= 2).Select(r => r.Level).ToList();
        int deadNoAiChange = av.Where((r, i) => i > 0 && r.Level > lastGrowth && r.Tier == av[i - 1].Tier).Count();
        Add(dead.Count == 0, "No dead Avatar level (a level that grants the player nothing)", "levels " + (lastGrowth + 1) + "-100 grant no Resource cap and no HP (" + dead.Count + " levels); the only effect left is the AI tier: Master at 51-80, Titan at 81+ (" + (dead.Count - deadNoAiChange) + " tier changes after level " + lastGrowth + ")");
        int inTier = av.Count(r => r.Level >= 5 && r.Level <= lastGrowth && r.Cap == av[r.Level - 2].Cap && r.Hp == av[r.Level - 2].Hp);
        Add(true, "Info: levels inside a 5-level tier (6-9, 11-14, ...) give nothing by design", inTier + " such levels between 5 and " + lastGrowth);
        Add(av.All(r => r.Turn1 <= r.Cap && r.Turn1 > 0), "Turn-1 Resource is positive and never above the cap", "all 100 levels");
        int daysTo30 = 29 / 8 + 1;
        Add(false, "Avatar level 30 (the last growth level) is not reached in under a week", "at 8 wins a day (the BS-53 regular cohort) the last growth level is reached on day " + daysTo30 + "; every later win only raises the AI tier");

        // ---- Empire
        foreach (var g in SheetAB.Steps.GroupBy(s => s.Building))
        {
            var l = g.ToList();
            Add(l.Zip(l.Skip(1), (a, b) => b.Gold >= a.Gold).All(x => x), g.Key + ": Gold cost never falls step to step", l.Count + " steps");
            { var cuts = l.Zip(l.Skip(1), (a, b) => (a, b)).Where(q => q.b.Seconds < q.a.Seconds * 0.75).Select(q => q.a.From + "->" + q.b.To + " (" + q.a.Seconds + "s -> " + q.b.Seconds + "s)").ToList();
                Add(cuts.Count == 0, g.Key + ": no build time more than 25 percent below the previous step", cuts.Count == 0 ? l.Count + " steps" : "drops: " + string.Join(", ", cuts)); }
            Add(l.Zip(l.Skip(1), (a, b) => b.To > a.To).All(x => x) && l.All(s => s.To > s.From), g.Key + ": every step raises the level", l.First().From + " to " + l.Last().To);
            Add(l.All(s => s.Gold > 0 || s.Materials > 0), g.Key + ": no free step (zero Gold and zero Materials)", l.Count(s => s.Gold == 0 && s.Materials == 0) + " free steps");
        }
        Add(SheetAB.Steps.Where(s => s.Building == "Castle").All(s => s.Gold > 0), "Castle: every step costs Gold", "29 steps");
        var matOnly = SheetAB.Steps.Where(s => s.Building != "Castle" && s.Building != "Barracks" && s.Building != "Gate").ToList();
        Add(matOnly.All(s => s.Gold == 0), "Info: the seven Materials-only buildings cost no Gold", matOnly.Count + " steps, Materials only (EMPIRE_SCHEMA_LOCK D51)");
        int maxMat = SheetAB.Steps.Max(s => s.Materials);
        Add(true, "Largest single Materials cost", maxMat.ToString("N0"));
        Add(SheetAB.Steps.Where(s => s.Building == "Castle").Last().To == PlayerEmpireData.MaxCastleLevel, "Castle ladder reaches the Castle cap", "30");

        // ---- Spells
        var sp = SheetCEF.Spells;
        Add(sp.All(r => r.S.EnergyCost > 0 && r.S.EnergyCost <= 100), "Every spell costs between 1 and the Energy cap (100)", sp.Count + " spells; max cost " + sp.Max(r => r.S.EnergyCost));
        Add(sp.All(r => r.CastsPerMatch >= 1), "Every spell can be cast at least once in a 12-clash match", "min " + sp.Min(r => r.CastsPerMatch) + " casts");
        var dmg = sp.Where(r => r.IsDamage && r.S.Effect != SpellEffect.AvatarStrike).ToList();
        foreach (var school in dmg.GroupBy(r => r.Family))
        {
            double median = Median(school.Select(r => r.PerEnergy).ToList());
            var bad = school.Where(r => r.PerEnergy > 3 * median).ToList();
            Add(bad.Count == 0, "Lane damage per Energy within 3x the " + school.Key + " school median", "median " + median.ToString("0.00") + ", max " + school.Max(r => r.PerEnergy).ToString("0.00") + (bad.Count > 0 ? "; over: " + string.Join(", ", bad.Select(b => b.S.Name)) : ""));
        }
        double allMedian = Median(dmg.Select(r => r.PerEnergy).ToList());
        var overAll = dmg.Where(r => r.PerEnergy > 3 * allMedian).ToList();
        Add(overAll.Count == 0, "Lane damage per Energy within 3x the median of all damage spells", "median " + allMedian.ToString("0.00") + (overAll.Count > 0 ? "; over: " + string.Join(", ", overAll.Select(b => b.S.Name)) : "; max " + dmg.Max(r => r.PerEnergy).ToString("0.00")));
        var heal = sp.Where(r => r.IsHeal).ToList();
        if (heal.Count > 0) { double hm = Median(heal.Select(r => r.PerEnergy).ToList()); Add(heal.All(r => r.PerEnergy <= 3 * hm), "Heal per Energy within 3x the heal median", "median " + hm.ToString("0.00")); }
        var shield = sp.Where(r => r.IsShield).ToList();
        if (shield.Count > 0) { double shm = Median(shield.Select(r => r.PerEnergy).ToList()); Add(shield.All(r => r.PerEnergy <= 3 * shm), "Shield per Energy within 3x the shield median", "median " + shm.ToString("0.00")); }
        int minAvatarHpCh1 = new[] { SheetAB.Avatar.Take(9).Min(r => r.AiHp), SheetAB.Avatar.Take(9).Min(r => r.Hp) }.Min();
        var strikes = sp.Where(r => r.S.Effect == SpellEffect.AvatarStrike).ToList();
        int maxStrike = strikes.Count == 0 ? 0 : strikes.Max(r => r.S.Magnitude);
        Add(maxStrike < minAvatarHpCh1, "No spell one-shots an Avatar at chapter 1 (levels 1-9)", "largest Avatar Strike " + maxStrike + " against the lowest Avatar HP " + minAvatarHpCh1);
        var oneShotUnit = sp.Where(r => r.IsDamage && r.S.Effect != SpellEffect.AvatarStrike && r.S.Magnitude >= 12).ToList();
        Add(oneShotUnit.Count == 0, "No lane spell does 12+ damage per unit (the highest card HP)", oneShotUnit.Count + " spells");
        Add(sp.Where(r => r.IsDamage && r.S.Effect != SpellEffect.AvatarStrike).All(r => r.UnitHpFractionCh1 >= 0), "Info: lane-damage share of an average chapter 1 unit's HP", "firestorm-class spells deal " + (sp.Where(r => r.S.Id == "firestorm").Select(r => r.UnitHpFractionCh1).FirstOrDefault() * 100).ToString("0") + "% of it per hit");

        // ---- Cards
        bool monoAtk = true, monoHp = true;
        double prevA = 0, prevH = 0;
        for (int r = 1; r <= 7; r++) { var cs = pool.Where(c => c.Rarity == r).ToList(); if (cs.Count == 0) continue; double a = cs.Average(c => c.Attack), h = cs.Average(c => c.Health); if (a < prevA) monoAtk = false; if (h < prevH) monoHp = false; prevA = a; prevH = h; }
        Add(monoAtk && monoHp, "Average card ATK and HP never fall with rarity (1-7)", "monotonic");
        Add(pool.All(c => c.ResourceCost == c.Rarity), "Card cost equals rarity", "all " + pool.Count + " cards");
        Add(pool.All(c => c.ResourceCost <= SheetAB.Avatar[0].Turn1), "Every card is playable on turn 1 at level 1 (cost <= Turn-1 Resource 12)", "max cost " + pool.Max(c => c.ResourceCost));
        Add(pool.Max(c => Math.Max(c.Attack, c.Health)) <= EvolutionStatBonus.StatMax, "No card stat above the stat cap (12)", "max " + pool.Max(c => Math.Max(c.Attack, c.Health)));
        var evoDead = new List<int>(); for (int step = 1; step <= CollectionEvolutionRules.MaxEvolutionStep; step++) { bool any = false; foreach (Card c in pool) { var b = EvolutionStatBonus.BonusFor(c.Attack, c.Health, step); if (b.attack + b.health > 0) any = true; } if (!any) evoDead.Add(step); }
        Add(evoDead.Count == 0, "Every evolution step gives a stat", "steps " + string.Join(", ", evoDead) + " give nothing (the +1 arrives only at step " + EvolutionStatBonus.BonusStep + ")");

        // ---- Combat
        Add(LaneBattleResolver.AvatarDamageMultiplierForTick(1) < LaneBattleResolver.AvatarDamageMultiplierForTick(7) && LaneBattleResolver.AvatarDamageMultiplierForTick(7) < LaneBattleResolver.AvatarDamageMultiplierForTick(10), "Overflow multiplier rises x4 -> x6 -> x8", "ticks 1 / 7 / 10");
        Add(Enumerable.Range(2, 11).All(t => LaneBattleResolver.AvatarDamageMultiplierForTick(t) >= LaneBattleResolver.AvatarDamageMultiplierForTick(t - 1)), "Overflow multiplier never falls inside a match", "ticks 1-12");

        // ---- Economy
        double staminaIn = DailyLoginQuestsService.LoginStamina + 3 * DailyLoginQuestsService.QuestStamina;
        int clears = EmpireExpeditionOpenValues.DailyExpeditionGoldCap.Value / EmpireExpeditionOpenValues.BaseGoldPerClear.Value;
        double staminaOut = 8 * GameBootstrap.CampaignStaminaCostPerAttempt + clears * EmpireExpeditionOpenValues.StaminaCostPerClear.Value;
        Add(staminaIn >= staminaOut, "Stamina faucet covers the regular cohort's daily sink without Gems", "free income " + staminaIn + " a day against " + staminaOut + " (8 attempts + " + clears + " Expedition clears at " + EmpireExpeditionOpenValues.StaminaCostPerClear + "); the " + ShopStaminaCatalog.StaminaGrantPerPotion + " Stamina potion costs " + ShopStaminaCatalog.GemCosts[0] + " Gems and up");
        Add(EmpireExpeditionOpenValues.StaminaCostPerClear.Value <= new MyriadOfDragons.Save.PlayerProfile().maxStamina, "An Expedition clear costs no more Stamina than the cap", EmpireExpeditionOpenValues.StaminaCostPerClear + " of " + new MyriadOfDragons.Save.PlayerProfile().maxStamina);
        Add(ShopStaminaCatalog.StaminaGrantPerPotion <= new MyriadOfDragons.Save.PlayerProfile().maxStamina, "A potion grant fits the Stamina cap", ShopStaminaCatalog.StaminaGrantPerPotion + " of " + new MyriadOfDragons.Save.PlayerProfile().maxStamina);

        // ---- Campaign pace and sinks (BS-53 cohorts, current rules)
        foreach (var c in ProgressionSimulationBs53.Cohorts)
        {
            var r = ProgressionSimulationBs53.Run(c, ProgressionSimulationBs53.RuleSet.Current());
            long gE = r.Base.GoldEarned, gS = r.Base.GoldSpent, mE = r.Base.MaterialsEarned, mS = r.Base.MaterialsSpent;
            int[] lv = r.Base.LevelsAt.TryGetValue(180, out int[] v) ? v : new[] { 0, 0, 0 };
            Add(gE >= gS && mE >= mS, "Faucet >= sink (180 days) for: " + c.Name, "Gold " + gE.ToString("N0") + " in / " + gS.ToString("N0") + " out; Materials " + mE.ToString("N0") + " in / " + mS.ToString("N0") + " out");
            bool all30 = lv[0] >= 30 && lv[1] >= 30 && lv[2] >= 30;
            Add(all30, "Castle, Barracks and Gate all reach 30 by day 180 for: " + c.Name, "Castle " + lv[0] + ", Barracks " + lv[1] + ", Gate " + lv[2]);
        }
        var perfect = ProgressionSimulationBs53.Run(ProgressionSimulationBs53.Cohorts[0], ProgressionSimulationBs53.RuleSet.Current());
        int deckAt180 = PlayerEmpireData.DeckSlotsForBarracksLevel(perfect.Base.LevelsAt[180][1]);
        int cleared = perfect.Base.StagesAt.Values.Max(s => s[0]);
        int chapterReached = SheetCEF.ChapterOf(SimData.Stages[Math.Min(cleared, SimData.Stages.Count) - 1].stageId);
        Add(false, "Deck slots 7-15 are reached by chapter 10", "the deck is " + string.Join(" / ", new[] { 1, 5, 10, 15, 20, 25, 30 }.Select(b => PlayerEmpireData.DeckSlotsForBarracksLevel(b))) + " slots at Barracks 1 / 5 / 10 / 15 / 20 / 25 / 30 (cap " + PlayerEmpireData.MaxDeckSlotCount + ", never 7), so the 7-15 curve does not exist in code; the best BS-53 cohort (perfect attendance, current rules) has cleared " + cleared + " stages = chapter " + chapterReached + " by day 150; deck slots at day 180: " + deckAt180);
        var chapterGates = Enumerable.Range(1, 18).Select(PlayerEmpireData.MinimumGateLevelForChapter).ToList();
        Add(chapterGates.Zip(chapterGates.Skip(1), (a, b) => b >= a).All(x => x), "Gate level needed per chapter never falls", string.Join(" / ", chapterGates));
        Add(SimData.Stages.Zip(SimData.Stages.Skip(1), (a, b) => SheetCEF.ChapterOf(b.stageId) >= SheetCEF.ChapterOf(a.stageId)).All(x => x), "Campaign stages are in chapter order", SimData.Stages.Count + " stages");
        var goldPerCh = SimData.Stages.GroupBy(s => SheetCEF.ChapterOf(s.stageId)).OrderBy(g => g.Key).Select(g => g.Sum(s => (long)s.goldReward)).ToList();
        Add(goldPerCh.Zip(goldPerCh.Skip(1), (a, b) => b >= a).All(x => x), "Campaign Gold per chapter never falls", "chapter 1 " + goldPerCh[0].ToString("N0") + " to chapter 18 " + goldPerCh.Last().ToString("N0"));
        long materialsCh1 = SimData.Stages.Where(s => SheetCEF.ChapterOf(s.stageId) == 1).Sum(s => (long)s.materialsReward), materialsCh2 = SimData.Stages.Where(s => SheetCEF.ChapterOf(s.stageId) == 2).Sum(s => (long)s.materialsReward);
        Add(materialsCh2 >= materialsCh1, "Campaign Materials per chapter never fall (chapter 1 to 2)", "chapter 1 " + materialsCh1.ToString("N0") + ", chapter 2 " + materialsCh2.ToString("N0") + ": the Materials faucet drops after chapter 1");
    }

    private static double Median(List<double> v) { v.Sort(); return v.Count == 0 ? 0 : v[v.Count / 2]; }

    public static string Render()
    {
        var sb = new StringBuilder();
        sb.AppendLine("## Fail-proof checks");
        sb.AppendLine();
        sb.AppendLine("**" + All.Count(c => c.pass) + " PASS, " + All.Count(c => !c.pass) + " FAIL** of " + All.Count + " checks.");
        sb.AppendLine();
        sb.AppendLine("| Result | Check | Evidence |");
        sb.AppendLine("|---|---|---|");
        foreach (var c in All.OrderBy(c => c.pass)) sb.AppendLine("| " + (c.pass ? "PASS" : "**FAIL**") + " | " + c.name + " | " + c.detail.Replace("|", "/") + " |");
        sb.AppendLine();
        if (SpellRows.Count > 0)
        {
            sb.AppendLine("### How the player obtains each of the 36 spells (CR-207)");
            sb.AppendLine();
            sb.AppendLine("From `SpellUnlockResolver` (starter, stage first clear, Avatar level) and `SpellBookGrant` (a chapter finale book, first clear only). Castable = EnergyCost within the Energy cap (100) and reachable inside a 12-clash match at +18 a clash.");
            sb.AppendLine();
            sb.AppendLine("| Spell | Energy cost | How the player obtains it | Within cap | Reachable in a match | Result |");
            sb.AppendLine("|---|---|---|---|---|---|");
            foreach (string r in SpellRows) sb.AppendLine(r);
            sb.AppendLine();
        }
        return sb.ToString();
    }
}
