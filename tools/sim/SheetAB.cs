using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;

/// <summary>CR-198 number sheet, parts A (avatar), B (empire) and D (cards). Everything is read from the real game classes; reflection is used only to READ private constants.</summary>
public static class SheetAB
{
    public static readonly List<string> Checks = new List<string>();
    public static void Check(string name, bool pass, string detail = "") => Checks.Add((pass ? "PASS" : "FAIL") + " | " + name + (detail.Length > 0 ? " | " + detail : ""));

    private static int OnboardingBonus(int level)
    {
        MethodInfo m = typeof(PlayerEmpireData).GetMethod("OnboardingBonusFor", BindingFlags.NonPublic | BindingFlags.Static);
        return (int)m.Invoke(null, new object[] { level });
    }

    public sealed class AvatarRow { public int Level, Cap, Turn1, Hp, Onboarding, AiHp, AiCap; public AIDifficultyTier Tier; }
    public static List<AvatarRow> Avatar = new List<AvatarRow>();

    public static string A()
    {
        var sb = new StringBuilder();
        sb.AppendLine("## A. Avatar level 1 to 100 (Castle 1, Barracks 1, Gate 1)");
        sb.AppendLine();
        sb.AppendLine("Read from `PlayerEmpireData.InitializeTCGModifiers` and `SoloAIScalingSystem.GenerateAIOpponent`. Wins needed = level - 1 (MVP constitution: +1 Avatar level per win, +0 per loss).");
        sb.AppendLine();
        sb.AppendLine("| Level | Energy cap (Resource cap) | Turn-1 Resource | Starting HP | Onboarding bonus in HP | AI tier | AI HP | AI Resource cap | Wins from level 1 |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
        var ai = new SoloAIScalingSystem();
        for (int l = 1; l <= 100; l++)
        {
            var e = new PlayerEmpireData(); e.SetLevels(l, 1, 1, 1); e.InitializeTCGModifiers();
            AIBattleProfile p = ai.GenerateAIOpponent(e);
            var row = new AvatarRow { Level = l, Cap = e.ResourceCap, Turn1 = e.Turn1Resource, Hp = e.StartingAvatarHealth, Onboarding = OnboardingBonus(l), AiHp = p.MaxAvatarHealth, AiCap = p.StartingResourceCap, Tier = p.DifficultyTier };
            Avatar.Add(row);
            bool show = l <= 35 || l % 5 == 0;
            if (show) sb.AppendLine("| " + l + " | " + row.Cap + " | " + row.Turn1 + " | " + row.Hp + " | " + row.Onboarding + " | " + row.Tier + " | " + row.AiHp + " | " + row.AiCap + " | " + (l - 1) + " |");
        }
        sb.AppendLine();
        sb.AppendLine("Levels 36-100 are shown every 5th level; every level is checked below.");
        sb.AppendLine();
        sb.AppendLine("### Castle contribution (Avatar 1)");
        sb.AppendLine();
        sb.AppendLine("| Castle level | Resource bonus | HP bonus |");
        sb.AppendLine("|---|---|---|");
        for (int c = 1; c <= 30; c++) sb.AppendLine("| " + c + " | " + PlayerEmpireData.CastleResourceBonusForLevel(c) + " | " + PlayerEmpireData.CastleHealthBonusForLevel(c) + " |");
        sb.AppendLine();
        return sb.ToString();
    }

    public sealed class BuildStep { public string Building; public int From, To, Gold, Materials, Seconds, Castle; public string Requirement; }
    public static List<BuildStep> Steps = new List<BuildStep>();

    public static string B()
    {
        var sb = new StringBuilder();
        sb.AppendLine("## B. Empire: every upgrade step (EmpireUpgradeQuote, the same quote the Empire screen shows)");
        sb.AppendLine();
        foreach (EmpireBuildingId id in new[] { EmpireBuildingId.Castle, EmpireBuildingId.Barracks, EmpireBuildingId.Gate, EmpireBuildingId.Storage, EmpireBuildingId.TrainingGrounds, EmpireBuildingId.Quarry, EmpireBuildingId.Academy, EmpireBuildingId.TreeOfKnowledge, EmpireBuildingId.Embassy, EmpireBuildingId.Prison })
        {
            EmpireBuildingKind kind = EmpireBuildingIdMap.KindOf(id).Value;
            var profile = new PlayerProfile();
            int level = 1;
            long cg = 0, cm = 0, cs = 0;
            sb.AppendLine("### " + id);
            sb.AppendLine();
            sb.AppendLine("| From | To | Gold | Materials | Timer | Needs Castle | Requirement | Cumulative gold | Cumulative materials |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
            for (int guard = 0; guard < 40; guard++)
            {
                EmpireBuildingLevels.SetLevel(profile, kind, level);
                if (id != EmpireBuildingId.Castle) EmpireBuildingLevels.SetLevel(profile, EmpireBuildingKind.Castle, 30);
                EmpireUpgradeQuote q = EmpireUpgradeQuote.For(profile, id);
                if (q.TargetLevel == 0) break;
                cg += q.GoldCost; cm += q.MaterialsCost; cs += q.DurationSeconds;
                Steps.Add(new BuildStep { Building = id.ToString(), From = level, To = q.TargetLevel, Gold = q.GoldCost, Materials = q.MaterialsCost, Seconds = q.DurationSeconds, Castle = q.RequiredCastleLevel, Requirement = q.Requirement });
                sb.AppendLine("| " + level + " | " + q.TargetLevel + " | " + q.GoldCost.ToString("N0") + " | " + q.MaterialsCost.ToString("N0") + " | " + Dur(q.DurationSeconds) + " | " + q.RequiredCastleLevel + " | " + (q.Requirement ?? "") + " | " + cg.ToString("N0") + " | " + cm.ToString("N0") + " |");
                level = q.TargetLevel;
            }
            sb.AppendLine();
            sb.AppendLine("Cumulative to max: " + cg.ToString("N0") + " Gold, " + cm.ToString("N0") + " Materials, " + Dur((int)Math.Min(cs, int.MaxValue)) + " of build time (single slot, back to back). Max level reached: " + level + ".");
            sb.AppendLine();
        }
        sb.AppendLine("### Barracks deck-slot milestones");
        sb.AppendLine();
        sb.AppendLine("| Barracks level | Deck slots |");
        sb.AppendLine("|---|---|");
        foreach (int lv in new[] { 1, 5, 10, 15, 20, 25, 30 }) sb.AppendLine("| " + lv + " | " + PlayerEmpireData.DeckSlotsForBarracksLevel(lv) + " |");
        sb.AppendLine();
        sb.AppendLine("### Gate level needed per Campaign chapter");
        sb.AppendLine();
        sb.AppendLine("| Chapter | Gate level | Castle needed for that Gate |");
        sb.AppendLine("|---|---|---|");
        for (int ch = 1; ch <= 18; ch++) { int g = PlayerEmpireData.MinimumGateLevelForChapter(ch); sb.AppendLine("| " + ch + " | " + g + " | " + PlayerEmpireData.MinimumCastleForGateLevel(g) + " |"); }
        sb.AppendLine();
        return sb.ToString();
    }

    private static string Dur(int s)
    {
        if (s < 3600) return (s / 60) + " min";
        if (s < 86400) return (s / 3600) + " h " + ((s % 3600) / 60) + " min";
        return (s / 86400) + " d " + ((s % 86400) / 3600) + " h";
    }

    public static List<Card> AllCards;

    public static string D()
    {
        var db = new CardDatabase(); db.Initialize();
        AllCards = db.AllCards.ToList();
        var sb = new StringBuilder();
        sb.AppendLine("## D. Cards (`card_data.json` through `Card.FromData`)");
        sb.AppendLine();
        sb.AppendLine("Cards in the database: " + AllCards.Count + ".");
        sb.AppendLine();
        sb.AppendLine("| Rarity | Cards | Cost | ATK min / median / max | HP min / median / max | Slots |");
        sb.AppendLine("|---|---|---|---|---|---|");
        for (int r = 1; r <= 7; r++)
        {
            var cs = AllCards.Where(c => c.Rarity == r).ToList();
            if (cs.Count == 0) { sb.AppendLine("| " + r + " | 0 | | | | |"); continue; }
            sb.AppendLine("| " + r + " | " + cs.Count + " | " + string.Join("/", cs.Select(c => c.ResourceCost).Distinct().OrderBy(x => x)) + " | " + MMM(cs.Select(c => c.Attack)) + " | " + MMM(cs.Select(c => c.Health)) + " | " + cs[0].SlotWeight + " |");
        }
        sb.AppendLine();
        sb.AppendLine("### Evolution stat bonus (`EvolutionStatBonus.BonusFor`): ATK / HP added at each step");
        sb.AppendLine();
        sb.AppendLine("| Rarity | Base ATK/HP (median card) | Step 1 | Step 2 | Step 3 |");
        sb.AppendLine("|---|---|---|---|---|");
        for (int r = 1; r <= 7; r++)
        {
            var cs = AllCards.Where(c => c.Rarity == r).OrderBy(c => c.Attack + c.Health).ToList();
            if (cs.Count == 0) continue;
            Card m = cs[cs.Count / 2];
            string s(int step) { var b = EvolutionStatBonus.BonusFor(m.Attack, m.Health, step); return "+" + b.attack + " / +" + b.health; }
            sb.AppendLine("| " + r + " | " + m.Attack + " / " + m.Health + " | " + s(1) + " | " + s(2) + " | " + s(3) + " |");
        }
        sb.AppendLine();
        return sb.ToString();
    }

    private static string MMM(IEnumerable<int> v)
    {
        var l = v.OrderBy(x => x).ToList();
        return l[0] + " / " + l[l.Count / 2] + " / " + l[l.Count - 1];
    }
}
