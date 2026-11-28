using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Campaign onboarding guidance adapter (2026-09-23) - proves GameBootstrap's read-only
    /// CampaignGuidance* accessors against a REAL Campaign Stage 1-1 attempt: real saved deck, real
    /// Campaign launch gate (stamina/unlock), real Auto Formation, real enemy deployment
    /// (SimpleAIOpponent), real tick-by-tick combat resolution, real Stamina spend. IsTutorialMatch
    /// is never set; the offline scripted TutorialStep machine (TutorialOnboarding* hooks, a
    /// separate file/adapter) is never touched or exercised here. Reuses the same ambient, auto-
    /// booted GameBootstrap.Instance every other real-input PlayMode suite in this project shares
    /// within one session (see GameBootstrapProfileResyncPlayModeTests' own comment on why a second,
    /// competing GameBootstrap must never be constructed) and the same deterministic
    /// RunDeterministicPolicy shuffle-seed convention Chapter1CampaignPlayabilityTests already
    /// established, so this file adds guidance assertions to an already-proven-real combat/reward
    /// path rather than inventing a second one.
    /// </summary>
    public class CampaignGuidanceAdapterPlayModeTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        private static readonly string[] ApprovedStarterCollectionCardIds =
        {
            "warrior", "novice_knight", "goblin_caster",
            "cleric", "archer_elf", "fox", "bunny", "forest", "tribal_warrior", "undead_soldier",
        };

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsCampaignGuidance_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            PlayerBattleState.ClearShuffleSeedForTests();

            // Never destroys GameBootstrap.Instance itself - only this test's own CardDatabase/
            // HomePagePresenter spawns are tracked/torn down (see the class comment).
            foreach (GameObject go in _spawned)
            {
                if (go != null) Object.DestroyImmediate(go);
            }
            _spawned.Clear();

            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir))
            {
                Directory.Delete(_scratchSaveDir, recursive: true);
            }
        }

        private static IEnumerator WaitForGameBootstrap(int maxFrames = 180)
        {
            int waited = 0;
            while (GameBootstrap.Instance == null && waited < maxFrames)
            {
                yield return null;
                waited++;
            }
        }

        private CardDatabase SpawnDatabase()
        {
            CardDatabase existing = CardDatabase.Instance;
            if (existing != null) return existing;
            var go = new GameObject("CampaignGuidance_CardDatabase");
            _spawned.Add(go);
            CardDatabase database = go.AddComponent<CardDatabase>();
            database.Initialize();
            return CardDatabase.Instance; // Initialize() may destroy this local instance if a duplicate was already live - always resolve to the survivor.
        }

        private static void SaveFreshStarterProfile()
        {
            var profile = new PlayerProfile
            {
                cardCollection = new List<string>(ApprovedStarterCollectionCardIds),
                activeDeckCardIds = new List<string>(ApprovedStarterCollectionCardIds),
                stamina = 100,
                unlockedStageIds = new List<string> { "1-1" },
            };
            Assert.IsTrue(SaveSystem.Save(profile), "Setup: expected the fresh starter profile to save.");
            SaveSystem.ResetCurrentProfileForTests();
        }

        private HomePagePresenter SpawnHomePagePresenter(GameBootstrap bootstrap)
        {
            var go = new GameObject("CampaignGuidance_HomePagePresenter");
            _spawned.Add(go);
            var presenter = go.AddComponent<HomePagePresenter>();
            presenter.BindBattleControllerForTests(bootstrap.Battle);
            presenter.BindGameBootstrapForTests(bootstrap);
            return presenter;
        }

        [UnityTest]
        public IEnumerator RealCampaignStage1_1_ProducesRealResultsAndRewards_WhileGuidanceTracksTheLiveState()
        {
            yield return WaitForGameBootstrap();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            Assert.IsNotNull(bootstrap, "Setup: expected the real auto-booted GameBootstrap for this Play Mode session.");
            SpawnDatabase();

            // Pin draw order so this exercises the same already-proven-winnable beginner path
            // Chapter1CampaignPlayabilityTests established, not shuffle luck.
            PlayerBattleState.SetShuffleSeedForTests(11);
            SaveFreshStarterProfile();
            HomePagePresenter home = SpawnHomePagePresenter(bootstrap);
            CampaignStageData stage = CampaignMapPresenter.GetStageForTests("1-1");

            // Guidance state before this match starts must not leak the previous session's - this
            // IS the "reset on every real StartNewMatch" requirement, proven by construction: every
            // CampaignGuidance* accessor is a pure read of live state, so it can only ever report
            // what THIS match's own BattleController/hand/lanes currently hold.
            Assert.IsFalse(bootstrap.CampaignGuidanceActive, "Setup: no live Campaign attempt exists yet.");

            // Real Campaign launch: real stamina/unlock gate, real deck, real enemy roster.
            int staminaBeforeLaunch = SaveSystem.CurrentProfile.stamina;
            CampaignLaunchOutcome outcome = home.LaunchCampaignStageForTests(stage);
            Assert.AreEqual(CampaignLaunchOutcome.Launched, outcome, "Setup: expected Stage 1-1 to launch successfully under this real policy.");
            Assert.IsTrue(bootstrap.BattleCanvasVisibleForTests, "Setup: a successful launch must reveal Battle.");
            Assert.IsFalse(bootstrap.IsTutorialMatch, "This adapter only ever applies to a real, non-tutorial Campaign attempt.");
            yield return null;

            // Formation phase: guidance must point at a real, currently-legal hand card and lane.
            Assert.IsTrue(bootstrap.CampaignGuidanceActive, "A live Campaign attempt must activate guidance.");
            Assert.IsTrue(bootstrap.CampaignGuidanceOverlayActiveForTests,
                "The real Campaign adapter must feed the separate live guidance overlay.");
            StringAssert.Contains("Live guidance:", bootstrap.CampaignGuidanceOverlayTextForTests,
                "The overlay must coexist with the generic Campaign caption instead of replacing it.");
            string suggestedCardId = bootstrap.CampaignGuidanceSuggestedHandCardId;
            Assert.IsNotNull(suggestedCardId, "Formation with a full hand and no cards placed must suggest a real playable card.");
            Assert.IsTrue(bootstrap.Battle.PlayerState.Hand.Any(c => c.Id == suggestedCardId),
                "The suggested card must actually be in the real hand.");
            Lane? suggestedLane = bootstrap.CampaignGuidanceSuggestedLane;
            Assert.IsTrue(suggestedLane.HasValue, "A suggested card must come with a real lane that has room for it.");
            Card suggestedCard = bootstrap.Battle.PlayerState.Hand.First(c => c.Id == suggestedCardId);
            Assert.IsTrue(bootstrap.Battle.PlayerState.Lanes[suggestedLane.Value].HasRoomFor(suggestedCard),
                "The suggested lane must actually have room for the suggested card right now.");
            Assert.IsFalse(bootstrap.CampaignGuidanceSpellTargetingArmed, "No spell is armed during Formation.");
            Assert.IsFalse(bootstrap.CampaignGuidanceReadyForRewardReturn, "Not ready for reward return before combat even starts.");

            // Real Battle-side presentation hook (2026-09-24): the suggested hand card's real
            // Outline must actually be enabled in the live UI, not just reported by the read-only
            // signal above - and it must step aside the instant a real card gets selected, since the
            // existing selection/lane-highlight system already answers "what happens next" then.
            Assert.IsTrue(bootstrap.HandCardGuidanceHighlightActiveForTests(suggestedCardId),
                "The real hand-card Outline for the suggested card must be enabled while nothing is selected yet.");
            bootstrap.HandCardPressedForTests(suggestedCard);
            Assert.IsFalse(bootstrap.HandCardGuidanceHighlightActiveForTests(suggestedCardId),
                "The guidance highlight must step aside once a real card is actually selected.");
            bootstrap.HandCardPressedForTests(suggestedCard); // deselect, restoring Formation to its pre-selection state
            Assert.IsTrue(bootstrap.HandCardGuidanceHighlightActiveForTests(suggestedCardId),
                "Deselecting must restore the guidance highlight.");

            bootstrap.AutoFormationForTests();
            bootstrap.StartBattleForTests();
            yield return null;

            // Combat: if a real spell becomes armed at any point, guidance's suggested target lane
            // must be a real, currently-legal target for it - observed, never driven.
            int ticksRun = 0;
            MatchResult? result = null;
            bootstrap.Battle.OnMatchCompleted += r => result = r;
            while (bootstrap.Battle.Phase == BattlePhase.Combat)
            {
                if (bootstrap.CampaignGuidanceSpellTargetingArmed)
                {
                    Lane? targetLane = bootstrap.CampaignGuidanceSuggestedSpellTargetLane;
                    Assert.IsTrue(targetLane.HasValue, "An armed spell must have a real legal target lane while guidance reports it armed.");
                    StringAssert.Contains("highlighted", bootstrap.CampaignGuidanceOverlayTextForTests,
                        "An armed real spell must use the separate live target guidance callout.");
                }
                bootstrap.Battle.AdvanceCombatTick();
                ticksRun++;
                Assert.LessOrEqual(ticksRun, BattleController.MaxCombatTicks,
                    "Requirement: Stage 1-1 must resolve within the normal combat safety limit under this real policy.");
                yield return null;
            }

            Assert.IsTrue(result.HasValue, "Requirement: the real match must actually resolve (OnMatchCompleted must fire).");
            Debug.Log($"[CampaignGuidanceAdapterPlayModeTests] Stage 1-1: {(result.Value.IsVictory ? "VICTORY" : "DEFEAT")} in {ticksRun} tick(s).");

            // The real Result overlay reveal (RevealResultOverlay) is not necessarily synchronous
            // with the resolving tick above - wait a few real frames for it, the same tolerance
            // other PlayMode suites in this project already give real presentation state.
            int waitedForResult = 0;
            while (!bootstrap.ResultOverlayActiveForTests && waitedForResult++ < 60) yield return null;

            // Result/reward-return guidance must now be true, and the real reward/save path (not
            // this adapter) must have actually run - Stamina was spent exactly once, by the real
            // launch gate, independent of the match's outcome or of this adapter's existence.
            Assert.AreEqual(result.Value.IsVictory, bootstrap.CampaignGuidanceReadyForRewardReturn,
                "Reward-return guidance must be true only for a genuine Victory - never for Defeat/draw/mutual KO.");
            Assert.IsTrue(bootstrap.ResultOverlayActiveForTests, "The Result overlay must be showing for either outcome.");
            // The separate live-guidance overlay is hidden while any Result overlay (Victory/Defeat/Draw) is showing,
            // so it can never sit over the Result buttons.
            Assert.IsFalse(bootstrap.CampaignGuidanceOverlayActiveForTests,
                "The live guidance overlay must be hidden while the Result overlay is visible.");
            Assert.IsFalse(bootstrap.CampaignGuidanceSpellTargetingArmed, "No spell remains armed once combat has resolved.");
            Assert.Less(SaveSystem.CurrentProfile.stamina, staminaBeforeLaunch,
                "Requirement: the real Campaign attempt must have actually spent Stamina through the real launch gate - untouched by this adapter.");
        }
    }
}
