using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.AI;
using MyriadOfDragons.Cards;

namespace MyriadOfDragons.Battle
{
    /// <summary>
    /// CR-1988 (P2028): plays one deterministic tutorial encounter from its <see cref="TutorialEncounterPlan"/> (deck, deployed cards, reserve, enemy Avatar HP, integer seed) so VS can replay the three encounters from the data.
    /// The three deployed cards go to Front, Middle, Back in file order; the reserve (1-3 only) stays in the hand for the reinforcement lesson; the enemy deploys with the production AI rule. It decides no combat rule (the controller does) and is a
    /// harness/route helper, not fingerprinted combat code.
    /// </summary>
    public static class TutorialEncounterRunner
    {
        public static readonly Lane[] DeployLanes = { Lane.Front, Lane.Middle, Lane.Back };

        public sealed class Outcome
        {
            public bool Started, Won; public int Clashes, PlayerHpLeft, EnemyHpLeft; public string Note = string.Empty;
            /// <summary>P2353: what the player did under the guided policy (0 and false in the no-cast baseline).</summary>
            public int PlayerCasts; public bool ReserveDeployed; public int ReserveClash;      // P2461: the clash number the reserve was deployed at (0 = never)
            public override string ToString() => "started=" + Started + " won=" + Won + " clashes=" + Clashes + " playerHp=" + PlayerHpLeft + " enemyHp=" + EnemyHpLeft + (Note.Length > 0 ? " note=" + Note : string.Empty);
        }

        /// <summary>Starts the match on <paramref name="c"/> (deal, deploy, confirm); the caller then ticks it (or calls <see cref="PlayToEnd"/>).</summary>
        public static Outcome Start(BattleController c, TutorialEncounterPlan plan, BattleController.MatchEconomy playerEconomy, int avatarLevel = 1)
        {
            var o = new Outcome();
            if (plan == null) { o.Note = "no plan"; return o; }
            var enemyEconomy = new BattleController.MatchEconomy(playerEconomy.ResourceCap, playerEconomy.Turn1Resource, plan.EnemyAvatarHp);
            c.StartMatch(plan.PlayerDeck(), plan.EnemyDeck.ToList(), playerEconomy, enemyEconomy, avatarLevel, null, null, null, plan.Seed, plan.Seed);      // P2452: exactly the live tutorial start (GameBootstrap tutorial StartMatch): no enemy tier, so the default book
            c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
            for (int i = 0; i < plan.PlayerDeployed.Count && i < DeployLanes.Length; i++)
            {
                Card card = c.PlayerState.Hand.FirstOrDefault(h => h.Id == plan.PlayerDeployed[i].Id);
                if (card == null || !c.TryPlayCard(c.PlayerState, card, DeployLanes[i])) { o.Note = "could not deploy " + plan.PlayerDeployed[i].Id; return o; }
            }
            plan.ApplyPlayerCardScaling(c);      // P2461: the temporary tutorial protection of the deployed squad (the reserve is still in the hand): the same call as the live PreplaceAuthoredSquad
            SimpleAIOpponent.TakeTurn(c, AIArchetype.Balanced);
            plan.ApplyEnemyCardScaling(c);      // the authored enemy card percentages of the stage (tutorial data only)
            if (!c.ConfirmFormation()) { o.Note = "formation not accepted"; return o; }
            o.Started = true; return o;
        }

        /// <summary>P2433 (BS P2430): the tutorial runs the FINAL rules: the V2 rules on (cooldown-only spells, one spell per side per clash, the Back lane's Resource, Perfect +2) with the classic geometry (cap 12, windows 4 and 8). The statics are restored on Dispose.</summary>
        public sealed class TutorialRules : IDisposable
        {
            private readonly bool _geometry, _rules, _adaptive;
            public TutorialRules() { _geometry = BattleRules.V2; _rules = BattleRules.V2Rules; _adaptive = BattleRules.AdaptiveLength; BattleRules.SetAdaptiveLength(false); BattleRules.SetV2Geometry(false); BattleRules.SetV2Rules(true); }
            public void Dispose() { BattleRules.SetV2Geometry(_geometry); BattleRules.SetV2Rules(_rules); BattleRules.SetAdaptiveLength(_adaptive); }
        }

        public static Outcome PlayToEnd(BattleController c, TutorialEncounterPlan plan, BattleController.MatchEconomy playerEconomy, int avatarLevel = 1)
        {
            using (new TutorialRules()) return PlayToEndCore(c, plan, playerEconomy, avatarLevel);
        }

        private static Outcome PlayToEndCore(BattleController c, TutorialEncounterPlan plan, BattleController.MatchEconomy playerEconomy, int avatarLevel)
        {
            Outcome o = Start(c, plan, playerEconomy, avatarLevel);
            if (!o.Started) return o;
            bool ended = false, won = false; c.OnMatchEnded += w => { ended = true; won = w; };
            while (c.Phase == BattlePhase.Combat && c.TickCount < BattleController.MaxCombatTicks) c.AdvanceCombatTick();
            o.Won = ended && won; o.Clashes = c.TickCount; o.PlayerHpLeft = c.PlayerState.AvatarHealth; o.EnemyHpLeft = c.EnemyState.AvatarHealth;
            return o;
        }

        /// <summary>P2353 (CC14): which player the runner plays. NoCast is the baseline PlayToEnd always was: three cards deployed and nothing else (it proves the board and the data, not the lesson). Guided is the tutorial player
        /// policy the authored figures were measured with (the same as OnboardingMeasurementTests.OmPlayAuthored): the first spell (Firestorm) cast once after clash 1 on the enemy lane holding the sturdiest unit, with the tutorial
        /// Energy grant, and the reserve (1-3) deployed in the first lane that accepts it when the reinforcement window opens at clash 4 or later.</summary>
        public enum PlayerPolicy { NoCast, Guided }

        public static Outcome PlayToEnd(BattleController c, TutorialEncounterPlan plan, BattleController.MatchEconomy playerEconomy, PlayerPolicy policy, int avatarLevel = 1)
        {
            using (new TutorialRules()) return PlayToEndCore(c, plan, playerEconomy, policy, avatarLevel);
        }

        private static Outcome PlayToEndCore(BattleController c, TutorialEncounterPlan plan, BattleController.MatchEconomy playerEconomy, PlayerPolicy policy, int avatarLevel)
        {
            if (policy == PlayerPolicy.NoCast) return PlayToEndCore(c, plan, playerEconomy, avatarLevel);
            Outcome o = Start(c, plan, playerEconomy, avatarLevel);
            if (!o.Started) return o;
            bool ended = false, won = false; c.OnMatchEnded += w => { ended = true; won = w; };
            bool spellDone = false, reserveDone = false;
            while (c.Phase == BattlePhase.Combat && c.TickCount < BattleController.MaxCombatTicks)
            {
                if (!spellDone && c.TickCount >= 1)
                {
                    spellDone = true;
                    if (c.Spellbook.Count > 0)
                    {
                        Lane spellLane = Lane.Front; int sturdiest = -1;
                        foreach (Lane lane in DeployLanes)
                            foreach (BattleCardInstance enemyUnit in c.EnemyState.Lanes[lane].Cards)
                                if (enemyUnit != null && enemyUnit.IsAlive && enemyUnit.CurrentHealth > sturdiest) { sturdiest = enemyUnit.CurrentHealth; spellLane = lane; }
                        c.TryCastSpell(0, spellLane, out int castDamage);
                    }
                }
                if (!reserveDone && plan.Reserve != null && c.IsReinforcementWindowOpen && c.TickCount >= 4)
                {
                    reserveDone = true;
                    Card reserveCard = c.PlayerState.Hand.FirstOrDefault(h => h.Id == plan.Reserve.Id);
                    if (reserveCard != null) foreach (Lane reserveLane in DeployLanes) if (c.TryDeployReinforcement(reserveCard, reserveLane)) { o.ReserveDeployed = true; o.ReserveClash = c.TickCount; break; }
                }
                c.AdvanceCombatTick();
            }
            o.Won = ended && won; o.Clashes = c.TickCount; o.PlayerHpLeft = c.PlayerState.AvatarHealth; o.EnemyHpLeft = c.EnemyState.AvatarHealth;
            o.PlayerCasts = c.SpellCastLog.Count(r => r.CastByPlayer);
            return o;
        }

        /// <summary>The acceptance: a victory inside the encounter's expected clash range.</summary>
        public static bool MeetsAcceptance(Outcome o, TutorialEncounterPlan plan) => o != null && plan != null && o.Started && o.Won && o.Clashes >= plan.ExpectedClashesMin && o.Clashes <= plan.ExpectedClashesMax;
    }

    /// <summary>CR-1988 (P2041): the pure order of the tutorial route: 1-1, then 1-2, then 1-3, then the route ends.</summary>
    public static class TutorialRoute
    {
        public const string FirstStage = "1-1";
        public static readonly string[] Stages = { "1-1", "1-2", "1-3" };
        public static bool IsRouteStage(string stageId) => System.Array.IndexOf(Stages, stageId) >= 0;
        /// <summary>The stage after <paramref name="stageId"/>, or null at the end of the route (and for a stage that is not on it).</summary>
        public static string NextStage(string stageId) { int i = System.Array.IndexOf(Stages, stageId); return i >= 0 && i + 1 < Stages.Length ? Stages[i + 1] : null; }
    }
}
