using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;

/// <summary>CR-200b: five more fail-proof checks (positivity, overflow headroom, soft locks, spell availability, tier affordability).</summary>
public static partial class Checks
{
    public static readonly List<string> SpellRows = new List<string>();

    public static void Extra(List<Card> pool)
    {
        // 1. nothing is zero or negative where it must be positive
        var bad = new List<string>();
        foreach (Card c in pool) { if (c.Attack <= 0) bad.Add("card " + c.Id + " attack " + c.Attack); if (c.Health <= 0) bad.Add("card " + c.Id + " health " + c.Health); if (c.ResourceCost <= 0) bad.Add("card " + c.Id + " cost " + c.ResourceCost); }
        var magEffects = new[] { SpellEffect.LaneDamage, SpellEffect.LaneHeal, SpellEffect.LaneAttackBuff, SpellEffect.AvatarStrike, SpellEffect.LaneShield, SpellEffect.CrossLaneDamage, SpellEffect.AllLaneDamage, SpellEffect.AllLaneAttackBuff };
        foreach (var sp in AvatarSpell.CreateCatalog())
        {
            if (sp.EnergyCost <= 0) bad.Add("spell " + sp.Id + " cost " + sp.EnergyCost);
            if (sp.CooldownTicks <= 0) bad.Add("spell " + sp.Id + " cooldown " + sp.CooldownTicks);
            if (magEffects.Contains(sp.Effect) && sp.Magnitude <= 0) bad.Add("spell " + sp.Id + " magnitude " + sp.Magnitude);
        }
        foreach (var st in SheetAB.Steps) { if (st.Seconds <= 0) bad.Add(st.Building + " " + st.From + "->" + st.To + " timer " + st.Seconds); if (st.Gold < 0 || st.Materials < 0) bad.Add(st.Building + " " + st.From + " negative cost"); }
        foreach (var r in SheetAB.Avatar) { if (r.Hp <= 0 || r.AiHp <= 0 || r.Cap <= 0 || r.Turn1 <= 0) bad.Add("avatar level " + r.Level + " hp/ai/cap " + r.Hp + "/" + r.AiHp + "/" + r.Cap); }
        foreach (var st in SimData.Stages) { if (st.goldReward <= 0) bad.Add("stage " + st.stageId + " gold " + st.goldReward); if (st.materialsReward <= 0) bad.Add("stage " + st.stageId + " materials " + st.materialsReward); if (st.gemReward < 0) bad.Add("stage " + st.stageId + " gems " + st.gemReward); }
        Add(bad.Count == 0, "No zero or negative HP, damage, cost, timer or reward anywhere (cards, spells, buildings, Avatar levels 1-100, 513 stages)", bad.Count == 0 ? "0 violations" : bad.Count + " violations, first: " + string.Join("; ", bad.Take(6)));

        // 2. integer-overflow headroom, heavy cohort, 180 days
        var heavy = ProgressionSimulationBs53.Run(ProgressionSimulationBs53.Cohorts.First(c => c.Name.StartsWith("heavy")), ProgressionSimulationBs53.RuleSet.Current());
        long maxEarned = Math.Max(heavy.Base.GoldEarned, heavy.Base.MaterialsEarned);
        bool intFields = typeof(MyriadOfDragons.Save.PlayerProfile).GetField("gold").FieldType == typeof(int);
        double headroom = (double)int.MaxValue / Math.Max(1, maxEarned);
        Add(headroom >= 10, "Integer overflow headroom over 180 days, heavy cohort (gold is a " + (intFields ? "32-bit int" : "wider integer") + ")", "Gold earned " + heavy.Base.GoldEarned.ToString("N0") + ", Materials earned " + heavy.Base.MaterialsEarned.ToString("N0") + " against int.MaxValue 2,147,483,647: headroom " + headroom.ToString("0.0") + "x (needs 10x or more)");

        // 3. no soft lock
        var c0 = new BattleController();
        var allStages = SimData.Stages.Select(x => x.stageId).ToList();
        var locks = new List<string>();
        for (int lv = 1; lv <= 100; lv++)
        {
            var lo = SpellLoadoutAutoEquip.AutoEquip(lv, allStages);
            if (lo.Count == 0) locks.Add("level " + lv + ": empty loadout");
            else if (lo.Min(x => x.EnergyCost) > c0.MaxEnergy) locks.Add("level " + lv + ": cheapest spell costs " + lo.Min(x => x.EnergyCost) + " > cap " + c0.MaxEnergy);
        }
        var fresh = SpellLoadoutAutoEquip.AutoEquip(1, new[] { "1-1" });
        if (fresh.Count == 0 || fresh.Min(x => x.EnergyCost) > c0.MaxEnergy) locks.Add("fresh profile (level 1, stage 1-1 only): no castable spell");
        if (c0.EnergyPerTick <= 0) locks.Add("Energy does not grow (" + c0.EnergyPerTick + " a clash)");
        Add(locks.Count == 0, "No state where no spell can be cast AND Energy cannot grow (auto-equip loadouts for Avatar levels 1-100 plus the fresh profile)", locks.Count == 0 ? "Energy +" + c0.EnergyPerTick + " a clash up to " + c0.MaxEnergy + "; the cheapest equipped spell is always castable at full Energy" : string.Join("; ", locks.Take(5)));

        // 4. every spell: first Avatar level it can be cast at
        SpellRows.Clear();
        int never = 0;
        var bookStage = new Dictionary<string, string>();
        foreach (var f in typeof(SpellBookGrant).GetFields(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
            if (f.GetValue(null) is Dictionary<string, string[]> d) foreach (var kv in d) foreach (string id in kv.Value) bookStage[id] = kv.Key;
        foreach (var sp in AvatarSpell.CreateCatalog())
        {
            int first = 0, firstFresh = 0;
            for (int lv = 1; lv <= 100 && first == 0; lv++) if (SpellUnlockResolver.ResolveUnlockedSpells(lv, allStages).Any(x => x.Id == sp.Id)) first = lv;
            for (int lv = 1; lv <= 100 && firstFresh == 0; lv++) if (SpellUnlockResolver.ResolveUnlockedSpells(lv, new[] { "1-1" }).Any(x => x.Id == sp.Id)) firstFresh = lv;
            bool energyOk = sp.EnergyCost <= c0.MaxEnergy, matchOk = sp.EnergyCost <= c0.EnergyPerTick * BattleController.MaxCombatTicks;
            bool viaBook = bookStage.TryGetValue(sp.Id, out string bookAt);
            bool ok = (first > 0 || viaBook) && energyOk && matchOk;
            if (!ok) never++;
            string label = SpellUnlockResolver.UnlockRequirementLabel(sp);
            string how = label == "Spell book" ? (viaBook ? "Spell book: first clear of finale " + bookAt + " (Chapter " + bookAt.Split('-')[0] + ")" : "**Spell book with no book**") : label == "Later update" ? "**No channel**" : label.StartsWith("Stage ") ? "First clear of stage " + label.Substring(6) : label == "Starter" ? "Starter (owned from the first launch)" : label.Replace("Avatar L", "Avatar level ");
            SpellRows.Add("| " + sp.Name + " | " + sp.EnergyCost + " | " + how + " | " + (energyOk ? "yes" : "**no**") + " | " + (matchOk ? "yes" : "**no**") + " | " + (ok ? "PASS" : "**FAIL**") + " |");
        }
        Add(never == 0, "Every one of the 36 spells is castable: unlocked at some Avatar level, EnergyCost <= the Energy cap (" + c0.MaxEnergy + ") and reachable inside a match", never == 0 ? "36 of 36 (table below)" : never + " spell(s) never castable");

        // 5. no tier costs more than a cohort can ever earn by day 180
        foreach (var c in ProgressionSimulationBs53.Cohorts)
        {
            var r = ProgressionSimulationBs53.Run(c, ProgressionSimulationBs53.RuleSet.Current());
            long needG = 0, needM = 0; string worst = "";
            foreach (var g in SheetAB.Steps.Where(x => x.Building == "Castle" || x.Building == "Barracks" || x.Building == "Gate").GroupBy(x => x.Building))
            {
                long gg = g.Sum(x => (long)x.Gold), mm = g.Sum(x => (long)x.Materials); needG += gg; needM += mm;
                if (gg > r.Base.GoldEarned || mm > r.Base.MaterialsEarned) worst += g.Key + " alone (" + gg.ToString("N0") + " Gold / " + mm.ToString("N0") + " Materials) ";
            }
            bool ok = worst == "" && needG <= r.Base.GoldEarned && needM <= r.Base.MaterialsEarned;
            Add(ok, "No tier costs more than the cohort can earn by day 180: " + c.Name, "Castle + Barracks + Gate to 30 need " + needG.ToString("N0") + " Gold and " + needM.ToString("N0") + " Materials; earned " + r.Base.GoldEarned.ToString("N0") + " Gold, " + r.Base.MaterialsEarned.ToString("N0") + " Materials" + (worst != "" ? "; unaffordable: " + worst : ""));
        }
    }
}
