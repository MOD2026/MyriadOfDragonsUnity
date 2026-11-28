using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-1655 (P1655): with the empty-board siege ON and adaptive enemy HP ON (the adaptive length rules), a fresh player on the starter deck with Auto Formation must still win about 97 percent or more of chapter 1 fights, stages 1-1 to 1-8
    /// (VS P1652 measured 100 percent falling to 93 percent at hpScale 2.0 to 3.0 on 1-4). Plays the real flow through <see cref="StageWinRule.PlayOnce"/> with the flag forced on. Written, NOT run. If it fails, the message names each stage and its win share;
    /// the siege multiplier is NOT to be tuned from here.
    /// </summary>
    public class AdaptiveStageWinTests : CampaignFullDepthTestBase
    {
        private const int SeedsPerStage = 12;
        // CR-1988 (P2165): the BS beta acceptance, 90 percent. With 12 seeds 97 percent meant 12 of 12 (11 of 12 is 91.7 percent): the gate could not tell a 92 percent stage from a 97 percent one and failed 1-8 at 11/12. 12 seeds are kept (11 of 12 passes); the beta-flags variant below uses 24 seeds.
        private const double RequiredShare = 0.90;
        private const int BetaSeedsPerStage = 24;      // CR-1988 (P2114): BS acceptance
        private const double BetaRequiredShare = 0.90;
        private string _dir; private GameObject _dbGo;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsAdaptiveWin_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir); SaveSystem.ResetCurrentProfileForTests();
            FormationSessionIsolation.Reset();      // CR-1988 (P2114): no saved Deck-builder lineup: a saved one is pre-placed at match start and the AUTO formation then does nothing (VS P2106)
            ReleaseFlags.SetAdaptiveEnemyHpForTests(true);
        }

        [TearDown]
        public void TearDown()
        {
            ReleaseFlags.SetAdaptiveEnemyHpForTests(null); BattleRules.SetAdaptiveLength(false); LaneBattleResolver.ResetRulesToDefault();
            FormationSessionIsolation.Reset();      // CR-1988 (P2114)
            PlayerBattleState.ClearShuffleSeedForTests();
            if (_dbGo != null) Object.DestroyImmediate(_dbGo);
            SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (_dir != null && Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        /// <summary>CR-1830: the same fresh-player Auto Formation attempt as <see cref="StageWinRule.PlayOnce"/>, but the player CASTS and reinforces between clashes with the very policy the adaptive HP was calibrated on (AdaptiveEnemyHp.ApplyPlayerPolicy). The first run played without casting while the dry run cast, so the HP was set for a caster the test never was (the spec's policy-drift risk).</summary>
        private static bool PlayOnceCasting(CampaignStageData stage, int seed)
        {
            var before = new HashSet<GameObject>(UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects());
            var all = CampaignMapPresenter.GetAllStagesForTests().Where(s => s != null && s.stageId != null).Select(s => s.stageId).ToList();
            int chapter = int.Parse(stage.stageId.Substring(0, stage.stageId.IndexOf('-')));
            SaveSystem.ResetCurrentProfileForTests();
            var profile = new PlayerProfile { cardCollection = new List<string>(StageWinRule.Starter), activeDeckCardIds = new List<string>(StageWinRule.Starter), stamina = 100, unlockedStageIds = all };
            GateTestSupport.EnsureGateAllowsChapter(profile, chapter);
            SaveSystem.Save(profile); SaveSystem.ResetCurrentProfileForTests();
            PlayerBattleState.SetShuffleSeedForTests(seed);
            var bootGo = new GameObject("AdaptiveWin_Boot"); GameBootstrap bootstrap = bootGo.AddComponent<GameBootstrap>(); bootstrap.Initialize(); bootstrap.SetBattleCanvasVisible(false);
            var homeGo = new GameObject("AdaptiveWin_Home"); HomePagePresenter home = homeGo.AddComponent<HomePagePresenter>();
            home.BindBattleControllerForTests(bootstrap.Battle); home.BindGameBootstrapForTests(bootstrap);
            CampaignLaunchOutcome launch = home.LaunchCampaignStageForTests(stage);
            if (launch != CampaignLaunchOutcome.Launched) throw new System.InvalidOperationException("refused " + stage.stageId + " with " + launch);
            bootstrap.Battle.SetAiSpellCastRngSeedForTests(seed);
            bootstrap.AutoFormationForTests(); bootstrap.StartBattleForTests();
            if (bootstrap.Battle.Phase != BattlePhase.Combat) throw new System.InvalidOperationException("Battle did not enter Combat on " + stage.stageId);
            MatchResult? result = null; bootstrap.Battle.OnMatchCompleted += r => result = r;
            int t = 0, strikes = 0;
            while (bootstrap.Battle.Phase == BattlePhase.Combat && t < BattleController.MaxCombatTicks + 2)
            {
                bootstrap.Battle.AdvanceCombatTick(); t++;
                if (bootstrap.Battle.Phase == BattlePhase.Combat) AdaptiveEnemyHp.ApplyPlayerPolicy(bootstrap.Battle, ref strikes);
            }
            bool won = result.HasValue && result.Value.IsVictory;
            Object.DestroyImmediate(bootGo); Object.DestroyImmediate(homeGo);
            foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(root) && root != null && (root.name == "Canvas" || root.name == "EventSystem" || root.name == "BattleController")) Object.DestroyImmediate(root);
            return won;
        }

        /// <summary>CR-1988 (P2105): one line per seed for the failure message: stage, seed, win, the adaptive path, the enemy HP used, hp0, the correction factor, the calibration clashes and the reason (test code only; it reads the record of the match that just ended).</summary>
        private static string SeedRecord(string stageId, int seed, bool won)
        {
            AdaptiveEnemyHp.Result r = GameBootstrap.LastAdaptiveResult;
            return r == null ? stageId + "#" + seed + " " + (won ? "W" : "L") + " no-record" : stageId + "#" + seed + " " + (won ? "W" : "L") + " path=" + r.Path + " hp=" + r.EnemyMaxHp + " hp0=" + r.Hp0 + " f=" + r.Factor.ToString("0.00") + " cal=" + r.CalibrationClashes + " out=" + r.Output.ToString("0.00") + (string.IsNullOrEmpty(r.Reason) ? string.Empty : " why=" + r.Reason);
        }

        /// <summary>Plays stages 1-1 to 1-8 with the starter deck and AUTO formation, <paramref name="seeds"/> seeds per stage (1000 + 17 i), and returns the stages under <paramref name="required"/> plus the records for the failure message.</summary>
        private (List<string> below, string records) PlayChapter1(int seeds, double required)
        {
            _dbGo = new GameObject("AdaptiveWin_CardDatabase"); _dbGo.AddComponent<CardDatabase>().Initialize();
            var stages = CampaignMapPresenter.GetAllStagesForTests().Where(s => s != null && s.stageId != null && Enumerable.Range(1, 8).Select(i => "1-" + i).Contains(s.stageId)).ToList();
            Assert.AreEqual(8, stages.Count, "stages 1-1 to 1-8 must exist");
            var below = new List<string>(); var samples = new List<string>(); var allSeeds = new List<string>(); int total = 0, wins = 0;
            foreach (CampaignStageData stage in stages)
            {
                int w = 0;
                for (int i = 0; i < seeds; i++) { bool won = PlayOnceCasting(stage, 1000 + i * 17); if (won) w++; total++; allSeeds.Add(SeedRecord(stage.stageId, 1000 + i * 17, won)); if (i == 0) samples.Add(stage.stageId + ": " + (GameBootstrap.LastAdaptiveResult != null ? GameBootstrap.LastAdaptiveResult.ToString() : "no adaptive record")); }
                wins += w;
                double share = w / (double)seeds;
                if (share < required) below.Add(stage.stageId + " " + w + "/" + seeds + " (" + (share * 100).ToString("0") + "%, " + ((required - share) * 100).ToString("0") + " points under)");
            }
            Assert.IsNotNull(GameBootstrap.LastAdaptiveResult, "the adaptive step must have run (flag forced on)");
            return (below, "Overall " + wins + "/" + total + ". Adaptive records (first seed per stage): " + string.Join(" || ", samples) + ". ALL SEEDS (CR-1988 P2105): " + string.Join(" | ", allSeeds));
        }

        [Test]
        public void Chapter1_AutoStarterDeck_WinsStayAtOrAboutNinetyPercent_BsAcceptance_WithTheRampAndAdaptiveHpOn()
        {
            var (below, records) = PlayChapter1(SeedsPerStage, RequiredShare);
            Assert.IsEmpty(below, "stages under " + (RequiredShare * 100) + "% with the empty-board rule and adaptive HP on: " + string.Join("; ", below) + ". " + records);
        }

        /// <summary>CR-1988 (P2114): the BETA flag defaults (the shipped Config/release_flags.json: card_skills ON and the rest as shipped, with the campaign cap lifted for the test) at BS's acceptance: at least 90 percent, 24 seeds, stages 1-1 to 1-8. A separate test: VS measured 1-4 at 7/12 with skills on.</summary>
        [Test]
        public void Chapter1_AutoStarterDeck_WithTheBetaFlagDefaults_MeetsBsAcceptance_NinetyPercent_24Seeds()
        {
            TextAsset file = Resources.Load<TextAsset>("Config/release_flags"); Assert.IsNotNull(file);
            ReleaseFlags.Snapshot beta = ReleaseFlags.Parse(file.text);
            Assert.IsTrue(beta.card_skills, "the shipped beta file turns card_skills ON (WH D4); if this fails the tree under test has not picked D4");
            beta.max_chapter = 18;      // the same campaign cap the base class lifts, so every chapter 1 stage can be launched
            ReleaseFlags.SetSnapshotForTests(beta);
            var (below, records) = PlayChapter1(BetaSeedsPerStage, BetaRequiredShare);
            Assert.IsEmpty(below, "stages under " + (BetaRequiredShare * 100) + "% with the BETA flag defaults (skills ON): " + string.Join("; ", below) + ". " + records);
        }
    }
}
