using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.UI;

/// <summary>CR-198 step 1: the signed facts, reproduced from the real game classes, and the in-engine combat baselines re-run on the real BattleController.</summary>
public static class Facts
{
    public sealed class Fact { public string Name, Expected, Got; public bool Pass; }
    public static readonly List<Fact> All = new List<Fact>();

    private static void F(string name, object expected, object got)
    {
        string e = Convert.ToString(expected, System.Globalization.CultureInfo.InvariantCulture), g = Convert.ToString(got, System.Globalization.CultureInfo.InvariantCulture);
        All.Add(new Fact { Name = name, Expected = e, Got = g, Pass = e == g });
    }
    private static void Range(string name, string expected, double got, Func<double, bool> ok) =>
        All.Add(new Fact { Name = name, Expected = expected, Got = got.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), Pass = ok(got) });

    private static T Priv<T>(Type t, string name) => (T)t.GetField(name, BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public).GetValue(null);

    public static void RunConstants()
    {
        F("Turn1ResourceFraction", 0.6f, PlayerEmpireData.Turn1ResourceFraction);
        F("Avatar damage multiplier, ticks 1-6", 4, LaneBattleResolver.AvatarDamageMultiplierForTick(1) == LaneBattleResolver.AvatarDamageMultiplierForTick(6) ? LaneBattleResolver.AvatarDamageMultiplierForTick(1) : -1);
        F("Avatar damage multiplier, ticks 7-9", 6, LaneBattleResolver.AvatarDamageMultiplierForTick(7) == LaneBattleResolver.AvatarDamageMultiplierForTick(9) ? LaneBattleResolver.AvatarDamageMultiplierForTick(7) : -1);
        F("Avatar damage multiplier, ticks 10-12", 8, LaneBattleResolver.AvatarDamageMultiplierForTick(10) == LaneBattleResolver.AvatarDamageMultiplierForTick(12) ? LaneBattleResolver.AvatarDamageMultiplierForTick(10) : -1);
        F("Exposed-avatar siege fraction", 0.06f, LaneBattleResolver.DefaultExposedAvatarSiegeFraction);
        F("Siege starts at tick", 7, LaneBattleResolver.SiegeStartTick);
        F("Siege enabled by default", true, LaneBattleResolver.ExposedAvatarSiegeEnabled);
        F("Combat tick cap", 12, BattleController.MaxCombatTicks);
        F("Back-lane Energy per card per clash", 2, BattleController.BackLaneEnergyPerCard);
        var l1 = Empire(1, 1); var l4 = Empire(4, 1); var l5 = Empire(5, 1); var l25 = Empire(25, 15); var l30 = Empire(30, 30);
        F("Level 1 Resource cap", 20, l1.ResourceCap); F("Level 1 Turn-1 Resource", 12, l1.Turn1Resource);
        F("Level 1 starting HP (100 base + 100 onboarding)", 200, l1.StartingAvatarHealth);
        F("Level 5 starting HP (CR-201: the first tier bonus is absorbed by the taper)", 200, l5.StartingAvatarHealth);
        F("Starting HP never falls, levels 1-60", true, Enumerable.Range(2, 59).All(l => Empire(l, 1).StartingAvatarHealth >= Empire(l - 1, 1).StartingAvatarHealth));
        F("Starting HP flat 200 through level 29, 220 at level 30", "200/200/220", Empire(1, 1).StartingAvatarHealth + "/" + Empire(29, 1).StartingAvatarHealth + "/" + Empire(30, 1).StartingAvatarHealth);
        F("Mid profile (Avatar 25, Castle 15) starting HP", 260, l25.StartingAvatarHealth);
        F("Max profile (Avatar 30, Castle 30) starting HP", 340, l30.StartingAvatarHealth);
        F("Onboarding bonus (CR-201), level 1 / 5 / 10 / 15 / 20 / 25 / 30", "100/80/60/40/20/0/0", string.Join("/", new[] { 1, 5, 10, 15, 20, 25, 30 }.Select(Onboarding)));
        F("Resource cap Avatar 30, Castle 30 = 20 + 30 + 30", 80, l30.ResourceCap);
        F("Avatar Resource bonus caps at level 30 (levels 30 and 100 equal)", Empire(30, 1).ResourceCap, Empire(100, 1).ResourceCap);
        F("Castle Resource bonus at level 30", 30, PlayerEmpireData.CastleResourceBonusForLevel(30));
        F("Max Castle level", 30, PlayerEmpireData.MaxCastleLevel);
        F("Energy per clash / cap (BattleController)", "18 / 100", EnergyFact());
    }

    private static string EnergyFact()
    {
        var c = new BattleController();
        return c.EnergyPerTick + " / " + c.MaxEnergy;
    }

    private static int Onboarding(int level) => (int)typeof(PlayerEmpireData).GetMethod("OnboardingBonusFor", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { level });

    public static PlayerEmpireData Empire(int avatar, int castle, int barracks = 25)
    {
        var e = new PlayerEmpireData(); e.SetLevelsForTesting(avatar, castle, barracks); e.InitializeTCGModifiers(); return e;
    }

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

    public sealed class Sim { public int Matches, Knockouts, CapDecided; public double AvgTicks; public double Ko => Matches == 0 ? 0 : (double)Knockouts / Matches; }

    /// <summary>The BalanceSimulationTests.Simulate loop: both sides get the same economy and the Balanced archetype; real BattleController, real resolver, real card database.</summary>
    public static Sim Simulate(List<Card> pool, int avatar, int castle, int count, int seed = 20261017)
    {
        UnityEngine.Random.InitState(seed);
        PlayerEmpireData empire = Empire(avatar, castle);
        var economy = new BattleController.MatchEconomy(empire.ResourceCap, empire.Turn1Resource, empire.StartingAvatarHealth);
        int ko = 0, cap = 0, ticks = 0;
        for (int i = 0; i < count; i++)
        {
            var c = new BattleController();
            List<Card> pd = pool.OrderBy(_ => UnityEngine.Random.value).Take(empire.DeckSlotCount).ToList();
            List<Card> ed = pool.OrderBy(_ => UnityEngine.Random.value).Take(empire.DeckSlotCount).ToList();
            c.StartMatch(pd, ed, economy, economy);
            c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
            Deploy(c, c.PlayerState);
            SimpleAIOpponent.TakeTurn(c, AIArchetype.Balanced);
            if (!c.ConfirmFormation()) continue;
            while (c.Phase == BattlePhase.Combat) c.AdvanceCombatTick();
            ticks += c.TickCount;
            if (c.PlayerState.IsDefeated || c.EnemyState.IsDefeated) ko++; else cap++;
        }
        int n = ko + cap;
        return new Sim { Matches = n, Knockouts = ko, CapDecided = cap, AvgTicks = n == 0 ? 0 : (double)ticks / n };
    }

    public static readonly string[] Starter = { "warrior", "novice_knight", "goblin_caster", "cleric", "archer_elf", "fox", "bunny", "forest", "tribal_warrior", "undead_soldier" };

    public sealed class StageRun { public string Stage; public int Wins, Runs, MinTicks, MaxTicks; public double AvgTicks; }

    /// <summary>Chapter 1 stages 1-1..1-3 with a level-1 profile (200 HP, Resource 20), the starter collection as the deck, the stage's own enemy deck and the SoloAI-scaled enemy economy; full legal formation (cheapest card first) like Chapter1CombatBalanceAuditTests. Approximation: the bootstrap's own deck building is not re-run.</summary>
    public static List<StageRun> Chapter1(List<Card> pool, int runs)
    {
        var res = new List<StageRun>();
        PlayerEmpireData empire = Empire(1, 1, 1);
        AIBattleProfile ai = new SoloAIScalingSystem().GenerateAIOpponent(empire);
        var pe = new BattleController.MatchEconomy(empire.ResourceCap, empire.Turn1Resource, empire.StartingAvatarHealth);
        var ee = new BattleController.MatchEconomy(ai.StartingResourceCap, ai.Turn1Resource, ai.MaxAvatarHealth);
        foreach (string id in new[] { "1-1", "1-2", "1-3" })
        {
            CampaignStageData st = SimData.Stages.First(s => s.stageId == id);
            var sr = new StageRun { Stage = id, MinTicks = int.MaxValue };
            for (int r = 0; r < runs; r++)
            {
                UnityEngine.Random.InitState(id.GetHashCode() + r);
                var c = new BattleController();
                List<Card> pd = Starter.Select(x => pool.First(p => p.Id == x)).ToList();
                List<Card> ed = st.enemyDeckCardIds.Select(x => pool.First(p => p.Id == x)).ToList();
                c.StartMatch(pd, ed, pe, ee);
                c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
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
                SimpleAIOpponent.TakeTurn(c, ai.Archetype);
                if (!c.ConfirmFormation()) continue;
                while (c.Phase == BattlePhase.Combat) c.AdvanceCombatTick();
                sr.Runs++; if (c.EnemyState.IsDefeated || (!c.PlayerState.IsDefeated && c.EnemyState.AvatarHealth <= c.PlayerState.AvatarHealth)) sr.Wins++;
                sr.AvgTicks += c.TickCount; sr.MinTicks = Math.Min(sr.MinTicks, c.TickCount); sr.MaxTicks = Math.Max(sr.MaxTicks, c.TickCount);
            }
            if (sr.Runs > 0) sr.AvgTicks /= sr.Runs;
            res.Add(sr);
        }
        return res;
    }
}
