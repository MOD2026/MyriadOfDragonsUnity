using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2308h: one self-contained measurement of the onboarding band on the integration tree. REPORT ONLY: nothing here asserts a balance number; the tests assert that the data exists and that every run completed, and write the numbers to
    /// docs/ONBOARDING_MEASURED_2026-11-24.md. Two [Explicit] tests: <see cref="OnboardingHeadline_Measured"/> (authored 1-1 to 1-3 plus normal 1-4, 2-1, 2-2, 2-3, 100 seeds, adaptive health ON and OFF) and
    /// <see cref="OnboardingCause_Measured"/> (normal 1-1 to 1-4, 50 seeds, enemy spells ON/OFF x adaptive ON/OFF). PROFILE on every table: the fresh approved 10-card starter profile; the rewards of clearing 1-1 to 1-3 are NOT modelled.
    /// Everything it needs is private to this file (prefix Om); it changes no shared class.
    /// </summary>
    public class OnboardingMeasurementTests : CampaignFullDepthTestBase
    {
        private static readonly string[] OmStarter = { "warrior", "novice_knight", "goblin_caster", "cleric", "archer_elf", "fox", "bunny", "forest", "tribal_warrior", "undead_soldier" };
        private const string OmProfileLine = "Profile on this table: the FRESH approved 10-card starter profile (collection and deck = the starter ten, Avatar 1 / Castle 1 as a new profile). The rewards of clearing 1-1 to 1-3 (card XP, Gold, Avatar progress) are NOT modelled.";

        private sealed class OmOutcome { public bool Win, Draw; public int Ticks, PlayerHp, PlayerCasts, EnemyCasts; }

        private sealed class OmCell
        {
            public int Wins, Draws, Losses; public readonly List<int> TickList = new List<int>(), HpList = new List<int>(), PlayerCastList = new List<int>(), EnemyCastList = new List<int>();
            public void Add(OmOutcome o) { if (o.Win) Wins++; else if (o.Draw) Draws++; else Losses++; TickList.Add(o.Ticks); HpList.Add(o.PlayerHp); PlayerCastList.Add(o.PlayerCasts); EnemyCastList.Add(o.EnemyCasts); }
            public int N => Wins + Draws + Losses;
            private static double Median(List<int> l) { if (l.Count == 0) return 0; var o = l.OrderBy(x => x).ToList(); return o.Count % 2 == 1 ? o[o.Count / 2] : (o[o.Count / 2 - 1] + o[o.Count / 2]) / 2.0; }
            private static double Mean(List<int> l) => l.Count == 0 ? 0 : l.Average();
            public string Row() => $"{Wins}/{N} ({(N == 0 ? 0 : 100.0 * Wins / N):0}%) | {Draws} | {Losses} | {Median(TickList):0.#} | {Median(HpList):0.#} | {Mean(PlayerCastList):0.0} / {Median(PlayerCastList):0.#} | {Mean(EnemyCastList):0.0} / {Median(EnemyCastList):0.#}";
        }

        private static readonly StringBuilder OmDoc = new StringBuilder();
        private string _omSaveDir; private GameObject _omDbGo; private CardDatabase _omDb;
        private readonly List<GameObject> _omControllers = new List<GameObject>();

        [SetUp]
        public void OmSetUp()
        {
            _omSaveDir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_omSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_omSaveDir); SaveSystem.ResetCurrentProfileForTests();
            _omDbGo = new GameObject("OmCardDatabase"); _omDb = _omDbGo.AddComponent<CardDatabase>(); _omDb.Initialize();
        }

        [TearDown]
        public void OmTearDown()
        {
            ReleaseFlags.SetAdaptiveEnemyHpForTests(null); ReleaseFlags.SetTutorialEncountersV2ForTests(null);
            foreach (GameObject controllerGo in _omControllers) if (controllerGo != null) UnityEngine.Object.DestroyImmediate(controllerGo);
            _omControllers.Clear();
            if (_omDbGo != null) UnityEngine.Object.DestroyImmediate(_omDbGo);
            SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (_omSaveDir != null && Directory.Exists(_omSaveDir)) Directory.Delete(_omSaveDir, recursive: true);
        }

        // P2468: the OBSERVED problem of the long run was the log spam (BattlePlateSlots.LogPlateFit: 18 lines with a stack trace per battle UI build, a 462 MB log), not memory. The unload below stays as a cheap precaution only.
        private int _omFightsPlayed;
        /// <summary>P2462: Unity died after about 76 s inside OnboardingCause_Measured (last frame BattlePlateSlots.AddFloor creating an Image) with no error CS: a native-memory crash after hundreds of fights. Every fight builds a whole bootstrap (canvas, sprites, textures) and DestroyImmediate frees the GameObjects but NOT the loaded sprites and textures, so they pile up. Unloading the unused assets every ten fights keeps the editor alive. UNVERIFIED (no Unity here): the hypothesis is the cause, not a proven one.</summary>
        private void OmReleaseNativeMemoryEveryTenFights()
        {
            if (++_omFightsPlayed % 10 != 0) return;
            GC.Collect(); UnityEditor.EditorUtility.UnloadUnusedAssetsImmediate();
        }

        // ---------- one NORMAL stage through the game path: fresh starter profile, cleared lineup (base class), Auto Formation, resolve combat ----------
        private OmOutcome OmPlayNormalStage(CampaignStageData stage, int seed, bool enemySpellsOff)
        {
            var before = new HashSet<GameObject>(UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects());
            List<string> allStageIds = CampaignMapPresenter.GetAllStagesForTests().Where(s => s != null && s.stageId != null).Select(s => s.stageId).ToList();
            int chapterNo = int.Parse(stage.stageId.Substring(0, stage.stageId.IndexOf('-')));
            SaveSystem.ResetCurrentProfileForTests();
            var freshProfile = new PlayerProfile { cardCollection = new List<string>(OmStarter), activeDeckCardIds = new List<string>(OmStarter), stamina = 100, unlockedStageIds = allStageIds };
            GateTestSupport.EnsureGateAllowsChapter(freshProfile, chapterNo);
            SaveSystem.Save(freshProfile); SaveSystem.ResetCurrentProfileForTests();
            PlayerBattleState.SetShuffleSeedForTests(seed);
            var bootGo = new GameObject("OmBoot"); GameBootstrap bootstrap = bootGo.AddComponent<GameBootstrap>(); bootstrap.Initialize(); bootstrap.SetBattleCanvasVisible(false);
            var homeGo = new GameObject("OmHome"); HomePagePresenter home = homeGo.AddComponent<HomePagePresenter>();
            home.BindBattleControllerForTests(bootstrap.Battle); home.BindGameBootstrapForTests(bootstrap);
            CampaignLaunchOutcome launchOutcome = home.LaunchCampaignStageForTests(stage);
            if (launchOutcome != CampaignLaunchOutcome.Launched) throw new InvalidOperationException("Onboarding measurement: " + stage.stageId + " was refused with " + launchOutcome);
            bootstrap.Battle.SetAiSpellCastRngSeedForTests(seed);
            if (enemySpellsOff) bootstrap.Battle.SetMirroredEnemySpellsEnabledForTests(false);
            bootstrap.AutoFormationForTests(); bootstrap.StartBattleForTests();
            if (bootstrap.Battle.Phase != BattlePhase.Combat) throw new InvalidOperationException("Onboarding measurement: " + stage.stageId + " did not enter Combat.");
            MatchResult? matchResult = null; bootstrap.Battle.OnMatchCompleted += mr => matchResult = mr;
            int tickCounter = 0;
            while (bootstrap.Battle.Phase == BattlePhase.Combat && tickCounter < BattleController.MaxCombatTicks + 2) { bootstrap.Battle.AdvanceCombatTick(); tickCounter++; }
            if (bootstrap.Battle.Phase == BattlePhase.Combat || !matchResult.HasValue) throw new TimeoutException("Onboarding measurement: " + stage.stageId + " did not resolve.");
            var outcome = new OmOutcome { Win = matchResult.Value.IsVictory, Ticks = tickCounter, PlayerHp = matchResult.Value.PlayerHealthRemaining, PlayerCasts = bootstrap.Battle.SpellCastLog.Count(r => r.CastByPlayer), EnemyCasts = bootstrap.Battle.SpellCastLog.Count(r => !r.CastByPlayer) };
            outcome.Draw = !outcome.Win && matchResult.Value.PlayerHealthRemaining > 0 && matchResult.Value.EnemyHealthRemaining > 0;
            UnityEngine.Object.DestroyImmediate(bootGo); UnityEngine.Object.DestroyImmediate(homeGo);
            foreach (GameObject sceneRoot in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(sceneRoot) && sceneRoot != null && (sceneRoot.name == "Canvas" || sceneRoot.name == "EventSystem" || sceneRoot.name == "BattleController")) UnityEngine.Object.DestroyImmediate(sceneRoot);
            OmReleaseNativeMemoryEveryTenFights();      // P2462
            return outcome;
        }

        // ---------- one AUTHORED tutorial encounter: the plan from Config/beta_stage_data.json, the tutorial player policy (3 deployed Front/Middle/Back, Firestorm after clash 1, the reserve at clash 4) ----------
        private OmOutcome OmPlayAuthored(TutorialEncounterPlan plan, int seed)
        {
            var battleGo = new GameObject("OmAuthoredBattle");
            try
            {
                BattleController ctl = battleGo.AddComponent<BattleController>();
                var tutorialEmpire = new PlayerEmpireData(); tutorialEmpire.SetLevels(avatarLevel: 1, castleLevel: 1, barracksLevel: 1); tutorialEmpire.InitializeTCGModifiers();
                var playerEco = new BattleController.MatchEconomy(tutorialEmpire.ResourceCap, tutorialEmpire.Turn1Resource, tutorialEmpire.StartingAvatarHealth);
                var enemyEco = new BattleController.MatchEconomy(tutorialEmpire.ResourceCap, tutorialEmpire.Turn1Resource, plan.EnemyAvatarHp);
                ctl.StartMatch(plan.PlayerDeck(), plan.EnemyDeck.ToList(), playerEco, enemyEco, 1, null, new[] { "firestorm" }, null, seed, seed);      // P2452: the live tutorial start (no enemy tier, no mirrored enemy caster)
                ctl.DealFormationHand(ctl.PlayerState); ctl.DealFormationHand(ctl.EnemyState);
                Lane[] deployLanes = { Lane.Front, Lane.Middle, Lane.Back };
                for (int di = 0; di < plan.PlayerDeployed.Count && di < deployLanes.Length; di++)
                {
                    Card deployCard = ctl.PlayerState.Hand.FirstOrDefault(h => h.Id == plan.PlayerDeployed[di].Id);
                    if (deployCard == null || !ctl.TryPlayCard(ctl.PlayerState, deployCard, deployLanes[di])) throw new InvalidOperationException("Onboarding measurement: could not deploy " + plan.PlayerDeployed[di].Id + " on " + plan.StageId);
                }
                SimpleAIOpponent.TakeTurn(ctl, AIArchetype.Balanced);
                if (!ctl.ConfirmFormation()) throw new InvalidOperationException("Onboarding measurement: formation not accepted on " + plan.StageId);
                bool matchEnded = false, playerWon = false; ctl.OnMatchEnded += endedWin => { matchEnded = true; playerWon = endedWin; };
                bool spellDone = false, reserveDone = false;
                while (ctl.Phase == BattlePhase.Combat && ctl.TickCount < BattleController.MaxCombatTicks)
                {
                    if (!spellDone && ctl.TickCount >= 1)
                    {
                        spellDone = true;
                        if (ctl.Spellbook.Count > 0)
                        {
                            ctl.SetEnergyForTests(ctl.Spellbook[0].EnergyCost);
                            Lane spellLane = Lane.Front; int bestEnemyHp = -1;
                            foreach (Lane lane in deployLanes) foreach (BattleCardInstance enemyUnit in ctl.EnemyState.Lanes[lane].Cards) if (enemyUnit != null && enemyUnit.IsAlive && enemyUnit.CurrentHealth > bestEnemyHp) { bestEnemyHp = enemyUnit.CurrentHealth; spellLane = lane; }
                            ctl.TryCastSpell(0, spellLane, out int spellDamage);
                        }
                    }
                    if (!reserveDone && plan.Reserve != null && ctl.IsReinforcementWindowOpen && ctl.TickCount >= 4)
                    {
                        reserveDone = true;
                        Card reserveCard = ctl.PlayerState.Hand.FirstOrDefault(h => h.Id == plan.Reserve.Id);
                        if (reserveCard != null) foreach (Lane lane2 in deployLanes) if (ctl.TryDeployReinforcement(reserveCard, lane2)) break;
                    }
                    ctl.AdvanceCombatTick();
                }
                var outcome = new OmOutcome { Win = matchEnded && playerWon, Ticks = ctl.TickCount, PlayerHp = ctl.PlayerState.AvatarHealth, PlayerCasts = ctl.SpellCastLog.Count(r => r.CastByPlayer), EnemyCasts = ctl.SpellCastLog.Count(r => !r.CastByPlayer) };
                outcome.Draw = !outcome.Win && ctl.PlayerState.AvatarHealth > 0 && ctl.EnemyState.AvatarHealth > 0;
                return outcome;
            }
            finally { UnityEngine.Object.DestroyImmediate(battleGo); }
        }

        private BattleController OmNewController()
        {
            var controllerGo = new GameObject("OmTutorialController") { hideFlags = HideFlags.HideAndDontSave };
            _omControllers.Add(controllerGo);
            return controllerGo.AddComponent<BattleController>();
        }

        private static List<int> OmSeeds(int count) { var l = new List<int>(); for (int i = 0; i < count; i++) l.Add(1000 + i * 17); return l; }

        private void OmWriteDoc()
        {
            File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "ONBOARDING_MEASURED_2026-11-24.md")),
                "# Onboarding measurement (P2308h) - integration tree" + Environment.NewLine + Environment.NewLine + "Tests: OnboardingMeasurementTests.OnboardingHeadline_Measured and OnboardingCause_Measured. Flags: the SHIPPED Config/release_flags.json through CampaignFullDepthTestBase (adaptive_enemy_hp, card_skills, tutorial_encounters_v2 as shipped, max_chapter raised to 18 for the run); the adaptive and tutorial flags are overridden only where a table says so. Seeds 1000 + 17 i. Report only: no balance number was changed or asserted." + Environment.NewLine + Environment.NewLine + OmDoc, new UTF8Encoding(false));
        }

        [Test, Explicit("P2308h: a MEASUREMENT of hundreds of fights, never a regression test. Run it by name on its own: Unity Test Runner, tick Run Selected on this test (an [Explicit] test never runs in a default, filtered-by-class or all-tests run), Unity otherwise closed."), Category("Measurement"), Timeout(1200000)]
        public void OnboardingHeadline_Measured()
        {
            const int HeadlineSeeds = 100;
            var section = new StringBuilder();
            section.AppendLine("## 1. Headline (" + HeadlineSeeds + " seeds)"); section.AppendLine(); section.AppendLine(OmProfileLine); section.AppendLine();

            // authored 1-1 to 1-3 through the IN-GAME seam TutorialEncounterRunner.PlayToEnd on the plan from the data. The real first session is DETERMINISTIC (fixed seed, deck, enemy Avatar HP, tutorial placement), so (a) is what a first-time player gets;
            // (b) replaces the plan Seed by other seeds and is only a robustness diagnostic. The enemy Avatar HP is fixed, so adaptive_enemy_hp does not apply (IsTutorialMatch skips it).
            // Economy = the one the game gives the tutorial (a new Avatar 1 / Castle 1 / Barracks 1 empire), see GameBootstrap.
            var tutorialEmpireForRunner = new PlayerEmpireData(); tutorialEmpireForRunner.SetLevels(avatarLevel: 1, castleLevel: 1, barracksLevel: 1); tutorialEmpireForRunner.InitializeTCGModifiers();
            var runnerEconomy = new BattleController.MatchEconomy(tutorialEmpireForRunner.ResourceCap, tutorialEmpireForRunner.Turn1Resource, tutorialEmpireForRunner.StartingAvatarHealth);
            section.AppendLine("### Authored encounters through TutorialEncounterRunner.PlayToEnd (the in-game seam)"); section.AppendLine();
            section.AppendLine("The real first session is deterministic: fixed seed, deck, enemy Avatar HP and tutorial placement. So (a) is what a first-time player gets; (b) is only a robustness diagnostic (the same plan with other shuffle seeds). Adaptive health does not apply to the authored encounter (fixed enemy Avatar HP). Player economy: Resource cap " + runnerEconomy.ResourceCap + ", turn-1 Resource " + runnerEconomy.Turn1Resource + ", Avatar HP " + runnerEconomy.StartingAvatarHealth + ".");
            section.AppendLine();
            section.AppendLine("**(a) AUTHORITATIVE: one run on the plan as shipped (fixed seed)**"); section.AppendLine();
            section.AppendLine("| stage | enemy Avatar HP | fixed seed | started | won | clashes | player Avatar HP left | enemy Avatar HP left | expected clashes | MeetsAcceptance | player spell casts | enemy spell casts | fixed inputs and routing (seed, enemy Avatar HP, reserve, route 1-1 > 1-2 > 1-3, checked against the data and TutorialRoute) |"); section.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            var robustness = new StringBuilder();
            robustness.AppendLine("**(b) ROBUSTNESS diagnostic: the same PlayToEnd with the plan Seed replaced by " + HeadlineSeeds + " other seeds (new TutorialEncounterPlan with the same data and a different Seed)**"); robustness.AppendLine();
            robustness.AppendLine("| stage | win | draw (stall: tick cap, both Avatars alive) | loss | median clashes | median Avatar HP left | player spell casts (mean / median) | enemy spell casts (mean / median) | MeetsAcceptance (win in the expected clash range) |"); robustness.AppendLine("|---|---|---|---|---|---|---|---|---|");
            var secondary = new StringBuilder();
            secondary.AppendLine("**(c) SECONDARY diagnostic, not the gate: my own tutorial player policy driving a bare controller (3 deployed, Firestorm after clash 1, reserve at clash 4), the fixed seed plus " + HeadlineSeeds + " others**"); secondary.AppendLine();
            secondary.AppendLine("| stage | fixed seed | win | draw (stall: tick cap, both Avatars alive) | loss | median clashes | median Avatar HP left | player spell casts (mean / median) | enemy spell casts (mean / median) |"); secondary.AppendLine("|---|---|---|---|---|---|---|---|---|");
            foreach (string authoredId in new[] { "1-1", "1-2", "1-3" })
            {
                TutorialEncounterPlan plan = BetaStageData.BuildTutorialPlan(authoredId, cid => _omDb.GetCard(cid));
                Assert.IsNotNull(plan, "no authored encounter for " + authoredId + " in Config/beta_stage_data.json");
                BattleController shippedController = OmNewController();
                TutorialEncounterRunner.Outcome shipped = TutorialEncounterRunner.PlayToEnd(shippedController, plan, runnerEconomy);
                Assert.IsTrue(shipped.Started, "the authored encounter " + authoredId + " did not start: " + shipped);
                BetaTutorialEncounter dataRow = BetaStageData.Current.tutorial.First(t => t != null && t.stageId == authoredId);
                bool seedHeld = plan.Seed == dataRow.seed, hpHeld = plan.EnemyAvatarHp == dataRow.enemyAvatarHp && shippedController.EnemyState.MaxAvatarHealth == dataRow.enemyAvatarHp;
                bool reserveHeld = (string.IsNullOrEmpty(dataRow.reserve) ? plan.Reserve == null : plan.Reserve != null && plan.Reserve.Id == dataRow.reserve);
                bool routeHeld = TutorialRoute.IsRouteStage(authoredId) && TutorialRoute.NextStage(authoredId) == (authoredId == "1-1" ? "1-2" : authoredId == "1-2" ? "1-3" : null);
                int shippedPlayerCasts = shippedController.SpellCastLog.Count(r => r.CastByPlayer), shippedEnemyCasts = shippedController.SpellCastLog.Count(r => !r.CastByPlayer);
                section.AppendLine($"| {authoredId} | {plan.EnemyAvatarHp} | {plan.Seed} | {shipped.Started} | {shipped.Won} | {shipped.Clashes} | {shipped.PlayerHpLeft} | {shipped.EnemyHpLeft} | {plan.ExpectedClashesMin}-{plan.ExpectedClashesMax} | {TutorialEncounterRunner.MeetsAcceptance(shipped, plan)} | {shippedPlayerCasts} | {shippedEnemyCasts} | seed {(seedHeld ? "held" : "CHANGED")}, enemy Avatar HP {(hpHeld ? "held" : "CHANGED")}, reserve {(reserveHeld ? "held" : "CHANGED")}, route {(routeHeld ? "held" : "CHANGED")} |");

                var robustCell = new OmCell(); int meets = 0;
                foreach (int s in OmSeeds(HeadlineSeeds))
                {
                    var seeded = plan.WithSeed(s);
                    BattleController seededController = OmNewController();
                    TutorialEncounterRunner.Outcome seededOutcome = TutorialEncounterRunner.PlayToEnd(seededController, seeded, runnerEconomy);
                    robustCell.Add(new OmOutcome { Win = seededOutcome.Won, Draw = !seededOutcome.Won && seededOutcome.PlayerHpLeft > 0 && seededOutcome.EnemyHpLeft > 0, Ticks = seededOutcome.Clashes, PlayerHp = seededOutcome.PlayerHpLeft, PlayerCasts = seededController.SpellCastLog.Count(r => r.CastByPlayer), EnemyCasts = seededController.SpellCastLog.Count(r => !r.CastByPlayer) });
                    if (TutorialEncounterRunner.MeetsAcceptance(seededOutcome, seeded)) meets++;
                }
                Assert.AreEqual(HeadlineSeeds, robustCell.N, "every robustness run must complete");
                robustness.AppendLine($"| {authoredId} | {robustCell.Row()} | {meets}/{robustCell.N} |");

                OmOutcome fixedRun = OmPlayAuthored(plan, plan.Seed);
                var policyCell = new OmCell();
                foreach (int s2 in OmSeeds(HeadlineSeeds)) policyCell.Add(OmPlayAuthored(plan, s2));
                Assert.AreEqual(HeadlineSeeds, policyCell.N, "every own-policy run must complete");
                secondary.AppendLine($"| {authoredId} | {(fixedRun.Win ? "WIN" : fixedRun.Draw ? "DRAW" : "LOSS")} in {fixedRun.Ticks} clashes, Avatar HP left {fixedRun.PlayerHp} | {policyCell.Row()} |");
            }
            section.AppendLine(); section.AppendLine(robustness.ToString()); section.AppendLine(secondary.ToString());

            // normal stages through the game path, adaptive health ON (shipped) and OFF
            section.AppendLine(); section.AppendLine("### Normal stages, Auto Formation, enemy spells as shipped"); section.AppendLine();
            section.AppendLine("| stage | adaptive health | win | draw (stall: tick cap, both Avatars alive) | loss | median clashes | median Avatar HP left | player spell casts (mean / median) | enemy spell casts (mean / median) |"); section.AppendLine("|---|---|---|---|---|---|---|---|---|");
            foreach (string normalId in new[] { "1-4", "2-1", "2-2", "2-3" })
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(normalId);
                Assert.IsNotNull(stage, "no stage " + normalId);
                foreach (bool adaptiveOn in new[] { true, false })
                {
                    ReleaseFlags.SetAdaptiveEnemyHpForTests(adaptiveOn);
                    var normalCell = new OmCell();
                    foreach (int s in OmSeeds(HeadlineSeeds)) normalCell.Add(OmPlayNormalStage(stage, s, false));
                    Assert.AreEqual(HeadlineSeeds, normalCell.N, "every run must complete");
                    section.AppendLine($"| {normalId} | {(adaptiveOn ? "ON" : "OFF")} | {normalCell.Row()} |");
                }
            }
            ReleaseFlags.SetAdaptiveEnemyHpForTests(null);
            OmDoc.AppendLine(section.ToString()); OmWriteDoc();
        }

        [Test, Explicit("P2308h: a MEASUREMENT of hundreds of fights, never a regression test. Run it by name on its own: Unity Test Runner, tick Run Selected on this test (an [Explicit] test never runs in a default, filtered-by-class or all-tests run), Unity otherwise closed."), Category("Measurement"), Timeout(1200000)]
        public void OnboardingCause_Measured()
        {
            const int CauseSeeds = 50;
            var section = new StringBuilder();
            section.AppendLine("## 2. Cause matrix (" + CauseSeeds + " seeds): the NORMAL stages 1-1 to 1-4 (tutorial_encounters_v2 forced OFF so 1-1..1-3 are the normal stages), Auto Formation"); section.AppendLine(); section.AppendLine(OmProfileLine); section.AppendLine();
            section.AppendLine("| stage | enemy spells (mirrored AI) | adaptive health | win | draw (stall: tick cap, both Avatars alive) | loss | median clashes | median Avatar HP left | player spell casts (mean / median) | enemy spell casts (mean / median) |"); section.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            ReleaseFlags.SetTutorialEncountersV2ForTests(false);
            foreach (string causeId in new[] { "1-1", "1-2", "1-3", "1-4" })
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(causeId);
                Assert.IsNotNull(stage, "no stage " + causeId);
                foreach (bool spellsOff in new[] { false, true })
                    foreach (bool adaptiveOn in new[] { true, false })
                    {
                        ReleaseFlags.SetAdaptiveEnemyHpForTests(adaptiveOn);
                        var causeCell = new OmCell();
                        foreach (int s in OmSeeds(CauseSeeds)) causeCell.Add(OmPlayNormalStage(stage, s, spellsOff));
                        Assert.AreEqual(CauseSeeds, causeCell.N, "every run must complete");
                        section.AppendLine($"| {causeId} | {(spellsOff ? "OFF" : "ON")} | {(adaptiveOn ? "ON" : "OFF")} | {causeCell.Row()} |");
                    }
            }
            ReleaseFlags.SetAdaptiveEnemyHpForTests(null); ReleaseFlags.SetTutorialEncountersV2ForTests(null);
            OmDoc.AppendLine(section.ToString()); OmWriteDoc();
        }
    }
}
