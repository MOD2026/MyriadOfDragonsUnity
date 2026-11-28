using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Headless, save-free fresh-player probe. It is entered only by -mod-fresh-battle &lt;outDir&gt;.</summary>
    public static class FreshBattleProbe
    {
        private static readonly string[] Stages = { "1-1", "1-2", "1-3" };
        private static readonly int[] Seeds = { 42, 7, 19, 31, 58 };
        private static readonly string[] Starter = { "warrior", "novice_knight", "goblin_caster" };

        public static bool TryRun(string[] args = null)
        {
            string output = ParseOutput(args ?? Environment.GetCommandLineArgs());
            if (string.IsNullOrEmpty(output)) return false;
            Run(output, HasFlag(args ?? Environment.GetCommandLineArgs(), "-mod-fresh-battle-sweep"));
            return true;
        }

        private static bool HasFlag(string[] args, string flag)
        {
            if (args == null) return false;
            foreach (string arg in args) if (string.Equals(arg, flag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static string ParseOutput(string[] args)
        {
            if (args == null) return null;
            for (int i = 0; i + 1 < args.Length; i++)
                if ((string.Equals(args[i], "-mod-fresh-battle", StringComparison.OrdinalIgnoreCase) || string.Equals(args[i], "-mod-fresh-battle-sweep", StringComparison.OrdinalIgnoreCase)) && !args[i + 1].StartsWith("-", StringComparison.Ordinal)) return args[i + 1];
            return null;
        }

        private static void Run(string output, bool sweep)
        {
            GameObject dbObject = new GameObject("FreshBattleProbeDatabase");
            CardDatabase database = dbObject.AddComponent<CardDatabase>();
            database.Initialize();
            PlayerEmpireData empire = new PlayerEmpireData();
            empire.SetLevelsForTesting(1, 1, 1);
            empire.InitializeTCGModifiers();
            List<Card> playerDeck = Starter.Select(database.GetCard).Where(c => c != null).ToList();
            SoloAIScalingSystem scaling = new SoloAIScalingSystem();
            foreach (string stageId in Stages)
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(stageId);
                if (stage == null)
                {
                    Debug.Log("[FRESHBATTLE] stage=" + stageId + " ERROR missing");
                    continue;
                }
                List<Card> enemyDeck = stage.enemyDeckCardIds == null ? new List<Card>() : stage.enemyDeckCardIds.Select(database.GetCard).Where(c => c != null).ToList();
                if (enemyDeck.Count == 0)
                {
                    Debug.Log("[FRESHBATTLE] stage=" + stageId + " ERROR missing");
                    continue;
                }
                if (sweep) RunSweep(empire, scaling, stageId, enemyDeck, playerDeck);
                else for (int i = 0; i < Seeds.Length; i++) RunOne(empire, scaling, stageId, enemyDeck, playerDeck, Seeds[i], null, true);
            }
            if (!string.IsNullOrEmpty(output)) Debug.Log("[FRESHBATTLE] output=" + output);
            PlayerEmpireData.SetOnboardingBonusOverrideForTests(null);
            UnityEngine.Object.Destroy(dbObject);
            Application.Quit(0);
        }

        private struct ProbeResult { public int Clashes, PlayerCardsLost, EnemyCardsLost, AvatarHpLeft, DeployedTotal, ReinforcementsUsed, SpellsUsed; public bool Won; }

        private static void RunSweep(PlayerEmpireData empire, SoloAIScalingSystem scaling, string stageId, List<Card> enemyDeck, List<Card> playerDeck)
        {
            PlayerEmpireData.SetOnboardingBonusOverrideForTests(true);
            float original = SoloAIScalingSystem.StageHpScaleOf(stageId);
            int required = stageId == "1-1" ? 8 : 8;
            float chosen = original; int chosenWins = -1; int chosenClashes = -1; bool foundValid = false;
            float fallbackScale = 0.9f; int fallbackWins = -1; int fallbackClashes = -1;
            for (int step = 0; step <= 15; step++)
            {
                float scale = 0.9f + step * 0.1f; int wins = 0; int totalClashes = 0;
                bool everyLevelValid = true;
                for (int level = 1; level <= 5; level++)
                {
                    empire.SetLevelsForTesting(level, 1, 1);
                    empire.InitializeTCGModifiers();
                    int levelWins = 0, levelClashes = 0;
                    for (int i = 0; i < Seeds.Length; i++)
                    {
                        SoloAIScalingSystem.SetStageHpScaleForTests(stageId, scale);
                        ProbeResult result = RunOne(empire, scaling, stageId, enemyDeck, playerDeck, Seeds[i], scale, false, level);
                        if (result.Won) { levelWins++; wins++; }
                        levelClashes += result.Clashes; totalClashes += result.Clashes;
                        Debug.Log("[FRESHSWEEP] stage=" + stageId + " level=" + level + " hpScale=" + scale.ToString("0.0") + " clashes=" + result.Clashes + " won=" + result.Won + " avatarHpLeft=" + result.AvatarHpLeft + " deployedTotal=" + result.DeployedTotal + " reinforcements=" + result.ReinforcementsUsed + " spells=" + result.SpellsUsed);
                    }
                    if (levelWins < 4 || levelClashes / Seeds.Length < required) everyLevelValid = false;
                }
                int averageClashes = totalClashes / (Seeds.Length * 5);
                if (wins > fallbackWins || (wins == fallbackWins && averageClashes > fallbackClashes)) { fallbackScale = scale; fallbackWins = wins; fallbackClashes = averageClashes; }
                if (everyLevelValid && (!foundValid || scale > chosen)) { chosen = scale; chosenWins = wins; chosenClashes = averageClashes; foundValid = true; }
            }
            if (!foundValid) { chosen = fallbackScale; chosenWins = fallbackWins; chosenClashes = fallbackClashes; }
            SoloAIScalingSystem.SetStageHpScaleForTests(stageId, chosen);
            Debug.Log("[FRESHSWEEP] selected stage=" + stageId + " hpScale=" + chosen.ToString("0.0") + " wins=" + chosenWins + "/25 averageClashes=" + chosenClashes + " requiredClashes=" + required + " everyLevel=" + foundValid);
            if (Mathf.Approximately(chosen, original)) SoloAIScalingSystem.SetStageHpScaleForTests(stageId, original);
        }

        private static ProbeResult RunOne(PlayerEmpireData empire, SoloAIScalingSystem scaling, string stageId, List<Card> enemyDeck, List<Card> playerDeck, int seed, float? hpScaleOverride, bool log, int level = 1)
        {
            if (hpScaleOverride.HasValue) SoloAIScalingSystem.SetStageHpScaleForTests(stageId, hpScaleOverride.Value);
            List<Card> shuffledEnemy = enemyDeck.ToList();
            System.Random random = new System.Random(seed);
            for (int i = shuffledEnemy.Count - 1; i > 0; i--) { int j = random.Next(i + 1); Card swap = shuffledEnemy[i]; shuffledEnemy[i] = shuffledEnemy[j]; shuffledEnemy[j] = swap; }
            AIBattleProfile ai = scaling.GenerateAIOpponentForStage(empire, stageId, AIArchetype.Balanced);
            GameObject go = new GameObject("FreshBattleProbeController");
            BattleController controller = go.AddComponent<BattleController>();
            controller.StartMatch(new List<Card>(playerDeck), shuffledEnemy,
                new BattleController.MatchEconomy(empire.ResourceCap, empire.Turn1Resource, empire.StartingAvatarHealth),
                new BattleController.MatchEconomy(ai.StartingResourceCap, ai.Turn1Resource, ai.MaxAvatarHealth),
                1, null, null, ai.DifficultyTier, seed);
            controller.DealFormationHand(controller.PlayerState);
            controller.DealFormationHand(controller.EnemyState);
            AutoFormation.Deploy(controller, controller.PlayerState);
            int deployedTotal = DeployedCount(controller.PlayerState), reinforcementsUsed = 0;
            Debug.Log("[FRESHBATTLE] deployed front=" + controller.PlayerState.Lanes[Lane.Front].Cards.Count + " middle=" + controller.PlayerState.Lanes[Lane.Middle].Cards.Count + " back=" + controller.PlayerState.Lanes[Lane.Back].Cards.Count);
            foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                foreach (BattleCardInstance card in controller.PlayerState.Lanes[lane].Cards)
                    Debug.Log("[FRESHBATTLE] placement stage=" + stageId + " seed=" + seed + " card=" + card.Definition.Id + " lane=" + lane);
            SimpleAIOpponent.TakeTurn(controller, AIArchetype.Balanced);
            controller.ConfirmFormation();
            int playerLost = 0, enemyLost = 0;
            while (controller.Phase == BattlePhase.Combat && controller.TickCount < 60)
            {
                controller.AdvanceCombatTick();
                if (controller.IsReinforcementWindowOpen)
                {
                    int beforeDeploy = DeployedCount(controller.PlayerState);
                    AutoFormation.Deploy(controller, controller.PlayerState);
                    int afterDeploy = DeployedCount(controller.PlayerState);
                    reinforcementsUsed += Mathf.Max(0, afterDeploy - beforeDeploy);
                    deployedTotal = afterDeploy;
                }
                if (controller.CombatLedger.Count > 0)
                {
                    CombatTickRecord record = controller.CombatLedger[controller.CombatLedger.Count - 1];
                    int multiplier = LaneBattleResolver.AvatarDamageMultiplierForTick(record.TickNumber);
                    if (record.LaneResults != null) foreach (LaneClashResult lane in record.LaneResults)
                        Debug.Log("[FRESHBATTLE] stage=" + stageId + " level=" + level + " seed=" + seed + " clash=" + record.TickNumber + " lane=" + lane.Lane + " enemyAvatarDamage=" + (lane.OverflowToA * multiplier));
                }
                playerLost = controller.PlayerState.Lanes.Values.SelectMany(l => l.Cards).Count(c => !c.IsAlive);
                enemyLost = controller.EnemyState.Lanes.Values.SelectMany(l => l.Cards).Count(c => !c.IsAlive);
            }
            bool won = controller.EnemyState.IsDefeated && !controller.PlayerState.IsDefeated;
            int spellsUsed = controller.SpellCastLog.Count(s => s.CastByPlayer);
            if (log)
            {
                Debug.Log("[FRESHBATTLE] stage=" + stageId + " seed=" + seed + " clashes=" + controller.TickCount + " won=" + won + " playerCardsLost=" + playerLost + " enemyCardsLost=" + enemyLost + " hpScale=" + SoloAIScalingSystem.StageHpScaleOf(stageId) + " deployedTotal=" + deployedTotal + " reinforcements=" + reinforcementsUsed + " spells=" + spellsUsed);
                Debug.Log("[FRESHBATTLE] outcome stage=" + stageId + " seed=" + seed + " endClash=" + controller.TickCount + " lossAttribution=" + (controller.PlayerState.IsDefeated ? "playerAvatarOrCards" : controller.EnemyState.IsDefeated ? "enemyCards" : "timeout") + " skillTriggeredBeforeOutcome=" + (spellsUsed > 0) + " duration1xMs=" + (controller.TickCount * 3800) + " duration2xMs=" + (controller.TickCount * 1900));
            }
            UnityEngine.Object.Destroy(go);
            return new ProbeResult { Clashes = controller.TickCount, Won = won, PlayerCardsLost = playerLost, EnemyCardsLost = enemyLost, AvatarHpLeft = controller.PlayerState.AvatarHealth, DeployedTotal = deployedTotal, ReinforcementsUsed = reinforcementsUsed, SpellsUsed = spellsUsed };
        }

        private static int DeployedCount(PlayerBattleState side) => side.Lanes.Values.Sum(lane => lane.Cards.Count);

    }
}
