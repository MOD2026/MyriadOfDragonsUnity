using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;

/// <summary>CR-207: first-session economy smoke for a fresh profile and the review-build demo profile (real quote, construction service, loadout and battle code).</summary>
public static class Smoke
{
    private static readonly EmpireBuildingId[] Buildings = { EmpireBuildingId.Castle, EmpireBuildingId.Barracks, EmpireBuildingId.Gate, EmpireBuildingId.Storage, EmpireBuildingId.TrainingGrounds, EmpireBuildingId.Quarry };

    private static string Startable(PlayerProfile p)
    {
        foreach (var b in Buildings)
        {
            var q = EmpireUpgradeQuote.For(p, b);
            if (q.Startable) return b + " " + q.CurrentLevel + "->" + q.TargetLevel + " (" + q.GoldCost.ToString("N0") + " Gold, " + q.MaterialsCost.ToString("N0") + " Materials, " + q.DurationSeconds + " s)";
        }
        return null;
    }

    /// <summary>First clash at which a real TryCastSpell of an equipped spell succeeds.</summary>
    private static int FirstCastableClash(List<Card> pool, PlayerProfile p, string stageId, out string spell)
    {
        spell = "none";
        var empire = Facts.Empire(Math.Max(1, p.avatarLevel), Math.Max(1, p.castleLevel), 1);
        var economy = new BattleController.MatchEconomy(empire.ResourceCap, empire.Turn1Resource, empire.StartingAvatarHealth);
        CampaignStageData st = SimData.Stages.First(s => s.stageId == stageId);
        var c = new BattleController();
        List<Card> pd = Facts.Starter.Select(x => pool.First(q => q.Id == x)).ToList(), ed = st.enemyDeckCardIds.Select(x => pool.First(q => q.Id == x)).ToList();
        c.StartMatch(pd, ed, economy, economy, p.avatarLevel, p.unlockedStageIds, p.equippedSpellIds, SoloAIScalingSystem.TierForChapter(SoloAIScalingSystem.ChapterOfStage(stageId)));
        c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
        foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
        {
            Card cand = c.PlayerState.Hand.Where(x => x.ResourceCost <= c.PlayerState.Resource && c.PlayerState.Lanes[lane].HasRoomFor(x)).OrderBy(x => x.SlotWeight).ThenByDescending(x => x.ResourceCost).ThenByDescending(x => x.Attack).ThenBy(x => x.Id).FirstOrDefault();
            if (cand != null) c.TryPlayCard(c.PlayerState, cand, lane);
        }
        SimpleAIOpponent.TakeTurn(c, AIArchetype.Balanced);
        if (!c.ConfirmFormation()) return -1;
        while (c.Phase == BattlePhase.Combat)
        {
            c.AdvanceCombatTick();
            if (c.Phase != BattlePhase.Combat) break;
            for (int i = 0; i < c.Spellbook.Count; i++)
                foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    if (c.TryCastSpell(i, lane, out _, null)) { spell = c.Spellbook[i].Name; return c.TickCount; }
        }
        return -1;
    }

    public static string Run(List<Card> pool, Action<bool, string> verdict)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("## 8. First-session economy smoke (CR-207): fresh profile and the review-build demo profile");
        sb.AppendLine();
        sb.AppendLine("Real quote, construction service, spell loadout and battle code; stage 1-1 / 10-1 with the starter deck for the win rate; first castable = the first clash at which a real `TryCastSpell` of an equipped spell succeeds.");
        sb.AppendLine();

        var fresh = new PlayerProfile();
        sb.AppendLine("### Fresh profile (Gold " + fresh.gold + ", Gems " + fresh.gems + ", Materials " + fresh.constructionMaterials + ", Avatar " + fresh.avatarLevel + ", stage 1-1 open)");
        sb.AppendLine();
        string atStart = Startable(fresh);
        sb.AppendLine("- Upgrade startable on the first launch: " + (atStart ?? "**none** (every step needs Materials and the profile starts with 0)"));
        int clears = 0; long gold = 0, mats = 0;
        foreach (CampaignStageData s in SimData.Stages)
        {
            if (Startable(fresh) != null || clears > 60) break;
            fresh.gold += s.goldReward; fresh.gems += s.gemReward; fresh.constructionMaterials += s.materialsReward; gold += s.goldReward; mats += s.materialsReward; clears++;
        }
        string first = Startable(fresh);
        sb.AppendLine("- First upgrade affordable after **" + clears + " stage clear(s)** (+" + gold.ToString("N0") + " Gold, +" + mats.ToString("N0") + " Materials): " + (first ?? "never within 60 clears"));
        bool started = EmpireConstructionService.TryStart(fresh, EmpireBuildingId.Castle, "smoke-fresh", out string err);
        sb.AppendLine("- First construction (Castle) starts: " + (started ? "yes" : "**no** (" + err + ")"));
        verdict(first != null, "Smoke, fresh profile: a first upgrade becomes affordable (after " + clears + " stage clears)");
        verdict(started, "Smoke, fresh profile: the first construction starts" + (started ? "" : " (" + err + ")"));
        var freshP = new PlayerProfile();
        int tick = FirstCastableClash(pool, freshP, "1-1", out string spell);
        sb.AppendLine("- First spell castable: **clash " + tick + "** (" + spell + "; equipped: " + string.Join(", ", freshP.equippedSpellIds) + ")");
        verdict(tick > 0, "Smoke, fresh profile: a spell is castable in the first match (clash " + tick + ", " + spell + ")");
        var r = HpVariants.Stage(pool, 1, 1, "1-1", 25, true, false);
        sb.AppendLine("- Stage 1-1 clearable: Auto-Formation " + (r.Rate * 100).ToString("0") + "% over 25 seeds (level 1).");
        verdict(r.Rate >= 0.72, "Smoke, fresh profile: stage 1-1 is clearable (" + (r.Rate * 100).ToString("0") + "%)");
        sb.AppendLine();

        var demo = new PlayerProfile { gold = 100000, gems = 1650, constructionMaterials = 50000, avatarLevel = 30, level = 30, castleLevel = 28, gateLevel = 24, barracksLevel = 1 };
        var all = SimData.Stages.Where(s => SoloAIScalingSystem.ChapterOfStage(s.stageId) <= 10).ToList();
        demo.unlockedStageIds = all.Select(s => s.stageId).ToList();
        demo.claimedStageRewardIds = all.Where(s => SoloAIScalingSystem.ChapterOfStage(s.stageId) < 10).Select(s => s.stageId).ToList();
        sb.AppendLine("### Demo profile (Gold 100,000, Gems 1,650, Materials 50,000, Avatar 30, Castle 28, Gate 24, " + demo.unlockedStageIds.Count + " stages open, 4 spells)");
        sb.AppendLine();
        string dq = Startable(demo);
        sb.AppendLine("- First upgrade affordable now: " + (dq ?? "**none**"));
        bool dStart = EmpireConstructionService.TryStart(demo, EmpireBuildingId.Castle, "smoke-demo", out string derr);
        sb.AppendLine("- Construction starts (Castle): " + (dStart ? "yes" : "**no** (" + derr + ")"));
        verdict(dq != null, "Smoke, demo profile: an upgrade is affordable on the first launch");
        verdict(dStart, "Smoke, demo profile: a construction starts" + (dStart ? "" : " (" + derr + ")"));
        var demoP = new PlayerProfile { avatarLevel = 30, castleLevel = 28, unlockedStageIds = demo.unlockedStageIds };
        int dt = FirstCastableClash(pool, demoP, "10-1", out string dspell);
        sb.AppendLine("- First spell castable on 10-1: **clash " + dt + "** (" + dspell + "; equipped: " + string.Join(", ", demoP.equippedSpellIds) + ")");
        verdict(dt > 0, "Smoke, demo profile: a spell is castable on stage 10-1 (clash " + dt + ", " + dspell + ")");
        var starter = StageLab.Fixed(Facts.Starter.Select(x => pool.First(q => q.Id == x)).ToList());
        double a = StageLab.WinRate(pool, starter, 30, 28, "10-1", AIDifficultyTier.Titan, false, 25, out _);
        double m = StageLab.WinRate(pool, starter, 30, 28, "10-1", AIDifficultyTier.Titan, true, 25, out _);
        sb.AppendLine("- Stage 10-1 clearable with the saved 10-card deck (the starter squad): Auto-Formation " + (a * 100).ToString("0") + "%, manual " + (m * 100).ToString("0") + "%.");
        verdict(Math.Max(a, m) >= 0.72, "Smoke, demo profile: stage 10-1 is clearable (Auto " + (a * 100).ToString("0") + "%, manual " + (m * 100).ToString("0") + "%)");
        sb.AppendLine();
        return sb.ToString();
    }
}
