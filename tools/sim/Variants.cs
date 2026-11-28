using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.UI;

/// <summary>CR-200 knobs. Every hook is the identity at its default, so default behaviour = the real game code. The patched copies that call these live in obj/patched (see patch_sources.ps1).</summary>
public static class SimHooks
{
    /// <summary>0 = off (real rule). Otherwise an Avatar Strike deals at most this fraction of the TARGET's max Avatar HP.</summary>
    public static double StrikeCapFraction = 0;
    /// <summary>-1 = the real PlayerEmpireData.BarracksUpgradeScale.</summary>
    public static float BarracksScale = -1f;
    public static double GoldScale = 1, MaterialsScale = 1, TimerScale = 1;

    public static int StrikeCap(PlayerBattleState target) => StrikeCapFraction <= 0 ? int.MaxValue : Math.Max(1, (int)Math.Floor(target.MaxAvatarHealth * StrikeCapFraction));
    public static int G(int v) => GoldScale == 1 ? v : (int)Math.Round(v * GoldScale);
    public static int M(int v) => MaterialsScale == 1 ? v : (int)Math.Round(v * MaterialsScale);
    public static int T(int v) => TimerScale == 1 ? v : Math.Max(1, (int)Math.Round(v * TimerScale));
}

/// <summary>CR-200 (1): the three Avatar-HP rules and what they do to the AI and to Chapter 1.</summary>
public static class HpVariants
{
    public static readonly string[] Names = { "A (BS: 200 to level 5, then +20 per 5 levels)", "B (minimal: HP never falls, ends at today's level-30 value)", "C (before CR-201)" };

    /// <summary>The Avatar-side starting HP at Castle 1 (no Castle bonus), by variant.</summary>
    public static int Hp(int variant, int level)
    {
        int cur = Facts.Empire(level, 1).StartingAvatarHealth;      // the real class: since CR-201 this IS variant B
        switch (variant)
        {
            case 0: { int l = Math.Min(level, PlayerEmpireData.MaxAvatarBonusLevel); return l <= 5 ? 200 : 200 + 20 * ((l - 1) / 5); }
            case 1: return Math.Max(200, cur);      // = onboarding taper that drops only by the tier bonus arriving: 200 flat until the formula overtakes it (level 30)
            default: return 100 + PlayerEmpireData.AvatarHealthBonusForLevel(level) + OldOnboarding(level);      // the rule before CR-201 (linear taper 100 -> 0 over levels 1-5)
        }
    }

    private static int OldOnboarding(int level) { int span = PlayerEmpireData.AvatarLevelsPerTier - 1; int progress = Math.Max(0, Math.Min(level - 1, span)); return (int)Math.Round(100 * (1f - progress / (float)span), MidpointRounding.AwayFromZero); }

    private static readonly FieldInfo HpField = typeof(PlayerEmpireData).GetField("_startingAvatarHealth", BindingFlags.NonPublic | BindingFlags.Instance);

    /// <summary>The AI profile the real SoloAIScalingSystem builds when the player's HP is <paramref name="hp"/>.</summary>
    public static AIBattleProfile Ai(int level, int hp, int castle = 1, string stageId = null)
    {
        PlayerEmpireData e = Facts.Empire(level, castle, 1);
        HpField.SetValue(e, hp);
        return stageId == null ? new SoloAIScalingSystem().GenerateAIOpponent(e) : new SoloAIScalingSystem().GenerateAIOpponentForStage(e, stageId);      // CR-202: the real stage-bound path
    }

    public sealed class StageResult { public int Wins, Runs; public double AvgTicks; public double Rate => Runs == 0 ? 0 : (double)Wins / Runs; }

    /// <summary>One Chapter 1 stage, Auto-Formation exactly as GameBootstrap.PerformAutoFormation (one card per lane, single-slot first, then highest cost, Attack, Id), the stage's own 3-card enemy deck, the player's economy for both sides, AI HP from the real scaling system, mirrored AI spells on.</summary>
    public static StageResult Stage(List<Card> pool, int variant, int level, string stageId, int seeds, bool tierByStage = false, bool manual = false, int deckSize = 10)
    {
        CampaignStageData st = SimData.Stages.First(s => s.stageId == stageId);
        PlayerEmpireData empire = Facts.Empire(level, 1, 1);
        int hp = Hp(variant, level);
        AIBattleProfile ai = Ai(level, hp, 1, tierByStage ? stageId : null);
        var pe = new BattleController.MatchEconomy(empire.ResourceCap, empire.Turn1Resource, hp);
        var ee = new BattleController.MatchEconomy(empire.ResourceCap, empire.Turn1Resource, ai.MaxAvatarHealth);
        var unlocked = SimData.Stages.TakeWhile(s => s.stageId != stageId).Select(s => s.stageId).Concat(new[] { stageId }).ToList();
        var res = new StageResult();
        long ticks = 0;
        for (int seed = 0; seed < seeds; seed++)
        {
            PlayerBattleState.SetShuffleSeedForTests(seed);
            var c = new BattleController();
            List<Card> pd = Facts.Starter.Take(deckSize).Select(x => pool.First(p => p.Id == x)).ToList();
            List<Card> ed = st.enemyDeckCardIds.Select(x => pool.First(p => p.Id == x)).ToList();
            bool? victory = null; c.OnMatchCompleted += r => victory = r.IsVictory;
            c.StartMatch(pd, ed, pe, ee, level, unlocked, null, ai.DifficultyTier);
            c.EnableMirroredEnemySpellsForPvE();
            c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
            if (manual)
            {
                // the Chapter 1 audit's "full legal formation": cheapest first, filling the lanes until nothing fits
                bool played;
                do
                {
                    played = false;
                    foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    {
                        Card cand = c.PlayerState.Hand.Where(x => x.ResourceCost <= c.PlayerState.Resource && c.PlayerState.Lanes[lane].HasRoomFor(x)).OrderBy(x => x.ResourceCost).ThenBy(x => x.SlotWeight).ThenBy(x => x.Id).FirstOrDefault();
                        if (cand != null && c.TryPlayCard(c.PlayerState, cand, lane)) played = true;
                    }
                } while (played);
            }
            else
            foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
            {
                Card cand = c.PlayerState.Hand.Where(x => x.ResourceCost <= c.PlayerState.Resource && c.PlayerState.Lanes[lane].HasRoomFor(x))
                    .OrderBy(x => x.SlotWeight).ThenByDescending(x => x.ResourceCost).ThenByDescending(x => x.Attack).ThenBy(x => x.Id).FirstOrDefault();
                if (cand != null) c.TryPlayCard(c.PlayerState, cand, lane);
            }
            SimpleAIOpponent.TakeTurn(c, ai.Archetype);
            if (!c.ConfirmFormation()) continue;
            while (c.Phase == BattlePhase.Combat) c.AdvanceCombatTick();
            res.Runs++; if (victory == true) res.Wins++; ticks += c.TickCount;
        }
        PlayerBattleState.ClearShuffleSeedForTests();
        res.AvgTicks = res.Runs == 0 ? 0 : (double)ticks / res.Runs;
        return res;
    }
}

/// <summary>CR-200 (2): the Avatar Strike cap on the mirrored-AI matrix (a port of MirroredAiSimulationMatrixTests.RunScenario's core: same decks, economy, tier spellbook, whole-squad deploy, mirrored AI spells, symmetric player casting).</summary>
public static class StrikeCapRuns
{
    public sealed class Row { public string Group; public bool PlayerSpells; public int Trials, PlayerWins, AiWins, Undecided, EarlyKo, AiCastTrials, AiStrikeCasts, PlayerStrikeCasts; public long Ticks; public double AvgTicks => Trials == 0 ? 0 : (double)Ticks / Trials; }

    public static (int avatar, int castle, AIDifficultyTier tier) Group(string g) => g switch { "Novice" => (10, 10, AIDifficultyTier.Novice), "Apprentice" => (25, 15, AIDifficultyTier.Apprentice), _ => (50, 30, AIDifficultyTier.Veteran) };

    public static Row Run(List<Card> pool, string group, bool playerSpells, int trials, int baseSeed)
    {
        var (avatar, castle, tier) = Group(group);
        PlayerEmpireData empire = Facts.Empire(avatar, castle, 25);
        var economy = new BattleController.MatchEconomy(empire.ResourceCap, empire.Turn1Resource, empire.StartingAvatarHealth);
        List<string> ids = AIEnemySpellbookResolver.ResolveSpellbook(tier).Select(s => s.Id).ToList();
        var row = new Row { Group = group, PlayerSpells = playerSpells };
        for (int i = 0; i < trials; i++)
        {
            int seed = baseSeed + i;
            PlayerBattleState.SetShuffleSeedForTests(seed);
            UnityEngine.Random.InitState(seed);
            var c = new BattleController();
            List<Card> pd = pool.OrderBy(_ => UnityEngine.Random.value).Take(empire.DeckSlotCount).ToList();
            List<Card> ed = pool.OrderBy(_ => UnityEngine.Random.value).Take(empire.DeckSlotCount).ToList();
            c.StartMatch(pd, ed, economy, economy, avatar, null, ids, tier, seed);
            c.EnableMirroredEnemySpellsForPvE();
            c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
            Deploy(c, c.PlayerState);
            SimpleAIOpponent.TakeTurn(c, AIArchetype.Balanced);
            if (!c.ConfirmFormation()) continue;
            while (c.Phase == BattlePhase.Combat)
            {
                c.AdvanceCombatTick();
                if (playerSpells && c.Phase == BattlePhase.Combat && AISpellCaster.TrySelectCast(c.Spellbook, c.Energy, c.TickCount, c.PlayerState, c.EnemyState, out int idx, out Lane lane, out RepositionTarget rt))
                    c.TryCastSpell(idx, lane, out _, rt);
            }
            row.Trials++; row.Ticks += c.TickCount;
            bool resolved = c.PlayerState.IsDefeated || c.EnemyState.IsDefeated;
            if (resolved && c.TickCount < BattleController.MinimumCombatTickForAvatarStrike) row.EarlyKo++;
            if (c.EnemyState.IsDefeated && !c.PlayerState.IsDefeated) row.PlayerWins++; else if (c.PlayerState.IsDefeated && !c.EnemyState.IsDefeated) row.AiWins++; else row.Undecided++;
            var aiCasts = c.SpellCastLog.Where(x => !x.CastByPlayer).ToList();
            if (aiCasts.Count > 0) row.AiCastTrials++;
            row.AiStrikeCasts += aiCasts.Count(x => IsStrike(x.SpellName));
            row.PlayerStrikeCasts += c.SpellCastLog.Count(x => x.CastByPlayer && IsStrike(x.SpellName));
        }
        PlayerBattleState.ClearShuffleSeedForTests();
        return row;
    }

    private static readonly HashSet<string> StrikeNames = new HashSet<string>(AvatarSpell.CreateCatalog().Where(s => s.Effect == SpellEffect.AvatarStrike).Select(s => s.Name));
    private static bool IsStrike(string name) => StrikeNames.Contains(name);

    private static void Deploy(BattleController c, PlayerBattleState side)
    {
        bool placed = true;
        while (placed)
        {
            placed = false;
            foreach (Card card in side.Hand.OrderByDescending(x => x.Attack + x.Health).ToList())
            {
                if (card.ResourceCost > side.Resource) continue;
                foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                {
                    if (!side.Lanes[lane].HasRoomFor(card)) continue;
                    if (c.TryPlayCard(side, card, lane)) { placed = true; break; }
                }
                if (placed) break;
            }
        }
    }
}

/// <summary>CR-206: a campaign stage at an explicit level / Castle / tier / deck, Auto-Formation or the audit's manual full formation.</summary>
public static class StageLab
{
    private static readonly MethodInfo BuildAi = typeof(SoloAIScalingSystem).GetMethod("Build", BindingFlags.NonPublic | BindingFlags.Instance);

    public static AIBattleProfile AiAtTier(PlayerEmpireData e, AIDifficultyTier tier) => (AIBattleProfile)BuildAi.Invoke(new SoloAIScalingSystem(), new object[] { e, tier, AIArchetype.Balanced });

    /// <summary>The 10 strongest cards (attack + health, ties by id) of rarity 4 or lower: a stand-in for a regular player's mid-game deck.</summary>
    public static Func<int, List<Card>> Fixed(List<Card> d) => _ => new List<Card>(d);
    /// <summary>A different random 10-card deck from the whole pool per seed (the BalanceSimulationTests deck rule).</summary>
    public static Func<int, List<Card>> RandomDeck(List<Card> pool) => seed => { var r = new System.Random(seed * 7919 + 13); return pool.OrderBy(_ => r.Next()).Take(10).ToList(); };
    public static List<Card> MidDeck(List<Card> pool) => pool.Where(c => c.Rarity <= 4).OrderByDescending(c => c.Attack + c.Health).ThenBy(c => c.Id).Take(10).ToList();

    public static double WinRate(List<Card> pool, Func<int, List<Card>> deckFor, int level, int castle, string stageId, AIDifficultyTier tier, bool manual, int seeds, out double avgTicks)
    {
        CampaignStageData st = SimData.Stages.First(s => s.stageId == stageId);
        PlayerEmpireData empire = Facts.Empire(level, castle, 25);
        AIBattleProfile ai = AiAtTier(empire, tier);
        var pe = new BattleController.MatchEconomy(empire.ResourceCap, empire.Turn1Resource, empire.StartingAvatarHealth);
        var ee = new BattleController.MatchEconomy(empire.ResourceCap, empire.Turn1Resource, ai.MaxAvatarHealth);
        var unlocked = SimData.Stages.TakeWhile(s => s.stageId != stageId).Select(s => s.stageId).Concat(new[] { stageId }).ToList();
        int wins = 0, runs = 0; long ticks = 0;
        for (int seed = 0; seed < seeds; seed++)
        {
            PlayerBattleState.SetShuffleSeedForTests(seed);
            var c = new BattleController();
            List<Card> ed = st.enemyDeckCardIds.Select(x => pool.First(p => p.Id == x)).ToList();
            bool? victory = null; c.OnMatchCompleted += r => victory = r.IsVictory;
            c.StartMatch(deckFor(seed), ed, pe, ee, level, unlocked, null, tier);
            c.EnableMirroredEnemySpellsForPvE();
            c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
            if (manual)
            {
                bool played;
                do
                {
                    played = false;
                    foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    {
                        Card cand = c.PlayerState.Hand.Where(x => x.ResourceCost <= c.PlayerState.Resource && c.PlayerState.Lanes[lane].HasRoomFor(x)).OrderBy(x => x.ResourceCost).ThenBy(x => x.SlotWeight).ThenBy(x => x.Id).FirstOrDefault();
                        if (cand != null && c.TryPlayCard(c.PlayerState, cand, lane)) played = true;
                    }
                } while (played);
            }
            else
                foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                {
                    Card cand = c.PlayerState.Hand.Where(x => x.ResourceCost <= c.PlayerState.Resource && c.PlayerState.Lanes[lane].HasRoomFor(x)).OrderBy(x => x.SlotWeight).ThenByDescending(x => x.ResourceCost).ThenByDescending(x => x.Attack).ThenBy(x => x.Id).FirstOrDefault();
                    if (cand != null) c.TryPlayCard(c.PlayerState, cand, lane);
                }
            SimpleAIOpponent.TakeTurn(c, ai.Archetype);
            if (!c.ConfirmFormation()) continue;
            while (c.Phase == BattlePhase.Combat) c.AdvanceCombatTick();
            runs++; if (victory == true) wins++; ticks += c.TickCount;
        }
        PlayerBattleState.ClearShuffleSeedForTests();
        avgTicks = runs == 0 ? 0 : (double)ticks / runs;
        return runs == 0 ? 0 : (double)wins / runs;
    }
}

