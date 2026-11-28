using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-385 (CC13 decision): the one shared rule behind every Chapter*FullDepth winnability test. A stage is "winnable by a fresh player" when it is won on at least
    /// <see cref="Needed"/> of the <see cref="Seeds"/> (42, 7, 19, 31, 58) with the approved starter collection, a valid saved deck and Auto Formation. Each seed pins both the shuffle and the AI spell-cast stream.
    /// The caller initialises the CardDatabase once and owns the save-directory override (the fixtures already do both).
    /// </summary>
    public static class StageWinRule
    {
        public static readonly int[] Seeds = { 42, 7, 19, 31, 58 };
        public const int Needed = 3;

        public static readonly string[] Starter = { "warrior", "novice_knight", "goblin_caster", "cleric", "archer_elf", "fox", "bunny", "forest", "tribal_warrior", "undead_soldier" };

        public sealed class Result
        {
            public string StageId; public int Wins; public readonly List<int> LostSeeds = new List<int>(); public readonly List<int> Ticks = new List<int>();
            public bool Passes => Wins >= Needed;
            public override string ToString() => StageId + " " + Wins + "/" + Seeds.Length + (LostSeeds.Count > 0 ? " (lost seeds " + string.Join(",", LostSeeds) + ")" : string.Empty);
        }

        /// <summary>One fresh-player attempt at a stage under one seed. A new bootstrap and Home each time; everything it created is destroyed again.</summary>
        /// <summary>CR-516: wall-clock seconds one attempt may take (build the bootstrap, launch, play at most MaxCombatTicks ticks). The combat loop itself is bounded (12 ticks), so a longer attempt means a blocking call (a bootstrap build, a telemetry flush): it is reported with the step it was in instead of hanging unnoticed. It cannot interrupt a call that never returns.</summary>
        public const double AttemptSecondsBudget = 90.0;

        private static void Guard(System.Diagnostics.Stopwatch clock, string stageId, int seed, string step)
        {
            if (clock.Elapsed.TotalSeconds > AttemptSecondsBudget)
                throw new System.TimeoutException("StageWinRule " + stageId + " seed " + seed + " took " + clock.Elapsed.TotalSeconds.ToString("0") + " s (budget " + AttemptSecondsBudget + " s), slow step: " + step);
        }

        public static bool PlayOnce(CampaignStageData stage, int seed, out int ticks)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var before = new HashSet<GameObject>(UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects());
            var all = CampaignMapPresenter.GetAllStagesForTests().Where(s => s != null && s.stageId != null).Select(s => s.stageId).ToList();
            int dash = stage.stageId.IndexOf('-'); int chapter = int.Parse(stage.stageId.Substring(0, dash));
            SaveSystem.ResetCurrentProfileForTests();
            var profile = new PlayerProfile { cardCollection = new List<string>(Starter), activeDeckCardIds = new List<string>(Starter), stamina = 100, unlockedStageIds = all };
            GateTestSupport.EnsureGateAllowsChapter(profile, chapter);
            SaveSystem.Save(profile); SaveSystem.ResetCurrentProfileForTests();
            PlayerBattleState.SetShuffleSeedForTests(seed);
            var bootGo = new GameObject("WinRule_Boot"); GameBootstrap bootstrap = bootGo.AddComponent<GameBootstrap>(); bootstrap.Initialize(); bootstrap.SetBattleCanvasVisible(false);
            Guard(clock, stage.stageId, seed, "GameBootstrap.Initialize");
            var homeGo = new GameObject("WinRule_Home"); HomePagePresenter home = homeGo.AddComponent<HomePagePresenter>();
            home.BindBattleControllerForTests(bootstrap.Battle); home.BindGameBootstrapForTests(bootstrap);
            CampaignLaunchOutcome launch = home.LaunchCampaignStageForTests(stage);
            Guard(clock, stage.stageId, seed, "LaunchCampaignStageForTests");
            if (launch != CampaignLaunchOutcome.Launched)
                throw new System.InvalidOperationException("StageWinRule refused " + stage.stageId + " with " + launch + "; no battle was started.");
            bootstrap.Battle.SetAiSpellCastRngSeedForTests(seed);
            bootstrap.AutoFormationForTests(); bootstrap.StartBattleForTests();
            Guard(clock, stage.stageId, seed, "AutoFormation + StartBattle");
            if (bootstrap.Battle.Phase != BattlePhase.Combat)
                throw new System.InvalidOperationException("StageWinRule launched " + stage.stageId + " but Battle did not enter Combat.");
            MatchResult? result = null; bootstrap.Battle.OnMatchCompleted += r => result = r;
            int t = 0; while (bootstrap.Battle.Phase == BattlePhase.Combat && t < BattleController.MaxCombatTicks + 2) { bootstrap.Battle.AdvanceCombatTick(); t++; }
            if (bootstrap.Battle.Phase == BattlePhase.Combat)
                throw new System.TimeoutException("StageWinRule did not resolve " + stage.stageId + " within " + (BattleController.MaxCombatTicks + 2) + " ticks.");
            ticks = t;
            bool won = result.HasValue && result.Value.IsVictory;
            Object.DestroyImmediate(bootGo); Object.DestroyImmediate(homeGo);
            foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(root) && root != null && (root.name == "Canvas" || root.name == "EventSystem" || root.name == "BattleController")) Object.DestroyImmediate(root);
            return won;
        }

        public static Result Measure(CampaignStageData stage)
        {
            var r = new Result { StageId = stage.stageId };
            foreach (int seed in Seeds)
            {
                bool won = PlayOnce(stage, seed, out int ticks);
                if (won) r.Wins++; else r.LostSeeds.Add(seed);
                r.Ticks.Add(ticks);
            }
            PlayerBattleState.SetShuffleSeedForTests(42);      // what the fixtures pin in their SetUp
            return r;
        }

        /// <summary>The stages that fail the rule, as report lines ("4-22 1/5 (lost seeds 42,7,19,31)"). The CardDatabase must already be initialised.</summary>
        public static List<string> Failing(IEnumerable<string> stageIds)
        {
            var failing = new List<string>();
            foreach (string id in stageIds)
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(id);
                if (stage == null) { failing.Add(id + " (no such stage)"); continue; }
                Result r = Measure(stage);
                if (!r.Passes) failing.Add(r.ToString());
            }
            return failing;
        }
    }
}
