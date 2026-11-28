using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// The Chapter 1 opening uses the approved gameplay VideoPlayer route, followed by the
    /// additive optional bridge and logo end card. Proves the imported clip and production
    /// duration stay aligned (normal motion only).
    ///
    /// Reduced Motion: rc21 Option A (owner-resolved, tools/seat_reports/LK-RELEASE-042-rc21-
    /// HELD-NOT-FROZEN.md §4) - the cinematic is skipped entirely under Reduced Motion, never
    /// built at all, reinstating CC6-CR-TUTORIAL-COMBAT-ANIMATION-023's original accessibility fix
    /// this lineage never carried. This supersedes the handoff's literal "static hold" reading,
    /// which is what produced two tests here that contradicted an already-shipped skip test on a
    /// sibling line (LK caught it, held rc21, escalated - the owner chose to keep the skip). Skip,
    /// resume-to-Formation, and the return-callback chain are otherwise covered end to end by
    /// ChapterOneCinematicTests.cs and are not re-tested here.
    /// </summary>
    public class ChapterOneOpeningTimingTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;
        private bool _reduceMotionBefore;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDOpeningTiming_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            _reduceMotionBefore = MotionPolicy.ReduceMotion;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            MotionPolicy.ReduceMotion = _reduceMotionBefore;
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir))
                Directory.Delete(_scratchSaveDir, true);
        }

        private GameBootstrap SpawnAndInitializeBootstrap(string name)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            GameBootstrap bootstrap = go.AddComponent<GameBootstrap>();
            bootstrap.Initialize();
            foreach (string spawnedName in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
            {
                foreach (GameObject candidate in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                {
                    if (candidate.name == spawnedName && !_spawned.Contains(candidate))
                        _spawned.Add(candidate);
                }
            }
            return bootstrap;
        }

        private static GameBootstrap StartTutorialToVictoryCinematic(List<GameObject> spawned, string name)
        {
            var go = new GameObject(name);
            spawned.Add(go);
            GameBootstrap bootstrap = go.AddComponent<GameBootstrap>();
            bootstrap.Initialize();
            foreach (string spawnedName in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
            {
                foreach (GameObject candidate in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                {
                    if (candidate.name == spawnedName && !spawned.Contains(candidate))
                        spawned.Add(candidate);
                }
            }

            bootstrap.StartApprovedTutorialBattle(showOpeningCinematic: false);
            BattleController controller = bootstrap.Battle;
            foreach (Card card in controller.PlayerState.Hand.ToList())
            {
                Lane lane = card.Id switch { "warrior" => Lane.Front, "novice_knight" => Lane.Middle, _ => Lane.Back };
                controller.TryPlayCard(controller.PlayerState, card, lane);
            }
            controller.EnemyState.AvatarHealth = 1;
            Assert.IsTrue(controller.ConfirmFormation(), "Setup: the tutorial formation must lock legally.");
            int ticksRun = 0;
            while (controller.Phase == BattlePhase.Combat)
            {
                controller.AdvanceCombatTick();
                ticksRun++;
                Assert.LessOrEqual(ticksRun, BattleController.MaxCombatTicks, "Setup: expected a knockout inside the tick cap.");
            }
            // Caller asserts its own expectation - under Reduced Motion, BeginVictoryCinematic
            // (fired synchronously by the knockout tick above) skips entirely per rc21 Option A, so
            // no cinematic of any kind is ever active here. Under normal motion it must be Victory.
            return bootstrap;
        }

        // CR-397: the Android beta skips the opening video (WH-83, a71fa711b, removed the mp4s from Resources for size). Without the clip the product warns, cancels and goes straight to the Formation.
        private static bool OpeningVideoShips() => Resources.Load<UnityEngine.Video.VideoClip>(GameBootstrap.OpeningGameplayVideoResourcePath) != null;

        private static void AssertOpeningSkipped(GameBootstrap bootstrap)
        {
            Assert.IsFalse(bootstrap.CinematicActiveForTests, "No opening clip: no cinematic is required.");
            Assert.IsNull(bootstrap.CinematicKindForTests);
            Assert.IsNull(GameObject.Find("Chapter1Cinematic"), "No overlay is left behind.");
            Assert.AreEqual(BattlePhase.Formation, bootstrap.Battle.Phase, "The story flow proceeds without the video.");
        }

        // ---------- Locked duration, centralized and drift-guarded ----------

        [Test]
        public void OpeningCinematicDurationDoesNotDriftFromTheApprovedSource()
        {
            UnityEngine.Video.VideoClip approvedClip =
                Resources.Load<UnityEngine.Video.VideoClip>(GameBootstrap.OpeningGameplayVideoResourcePath);
            if (approvedClip == null)      // WH-83: the clip is not shipped; the skip path is asserted instead
            {
                GameBootstrap skipped = SpawnAndInitializeBootstrap("OpeningTiming_DurationSkipped");
                skipped.StartApprovedTutorialBattle();
                AssertOpeningSkipped(skipped);
                return;
            }
            Assert.IsNotNull(approvedClip,
                "The canonical Chapter 1 gameplay opening must be imported at its stable Resources path.");
            Assert.AreEqual(20.041666f, (float)approvedClip.length, 0.001f,
                "The imported canonical gameplay opening duration must remain the approved 20.041666-second source.");

            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("OpeningTiming_Duration");
            bootstrap.StartApprovedTutorialBattle();

            Assert.AreEqual(CinematicKind.Opening, bootstrap.CinematicKindForTests);
            Assert.IsNotNull(bootstrap.CinematicDurationSecondsForTests);
            Assert.AreEqual((float)approvedClip.length, bootstrap.CinematicDurationSecondsForTests.Value, 0.001f,
                "The opening cinematic duration must stay aligned to the imported gameplay clip.");
        }

        // ---------- Reduced Motion: skip entirely (rc21 Option A), never a static hold ----------

        [Test]
        public void ReducedMotion_SkipsTheOpeningVideo_AndHoldsTheTitanVeinStaticFrame()
        {
            MotionPolicy.ReduceMotion = true;
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("OpeningTiming_ReducedMotionOpening");
            bootstrap.StartApprovedTutorialBattle();
            if (!OpeningVideoShips()) { AssertOpeningSkipped(bootstrap); return; }

            // Titan-Vein integration: Reduced Motion never plays the canonical gameplay opening
            // video, but the mandatory Titan-Vein Awakening is held as a static first frame.
            Assert.IsTrue(bootstrap.CinematicActiveForTests,
                "A Reduced Motion player sees the Titan-Vein Awakening as a static hold.");
            Assert.AreEqual(CinematicKind.TitanVeinAwakening, bootstrap.CinematicKindForTests,
                "Reduced Motion skips the opening video and goes straight to Titan-Vein.");
            Assert.IsFalse(bootstrap.TitanVeinAwakeningVideoPlayingForTests,
                "Reduced Motion never plays the Titan-Vein video.");
            // The real Formation state underneath is already fully built regardless of the
            // cinematic (this file's own header comment on the production code) - Reduced Motion
            // reaching it in the same frame is the whole point of the skip.
            Assert.AreEqual(BattlePhase.Formation, bootstrap.Battle.Phase);
        }

        [Test]
        public void OpeningCinematic_ActivatesTheBattleCanvas_SoItsVideoPlayerCanPrepare()
        {
            // Home reveals the battle canvas only after StartApprovedTutorialBattle returns; the
            // cinematic's VideoPlayer parents under it and cannot Prepare while it is inactive
            // (built-player log: "Cannot Prepare a disabled VideoPlayer" - the clip never played).
            MotionPolicy.ReduceMotion = false;
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("OpeningTiming_CanvasActiveForVideo");
            bootstrap.SetBattleCanvasVisible(false);
            Assert.IsFalse(bootstrap.BattleCanvasVisibleForTests, "Setup: Home hides the battle canvas first.");

            bootstrap.StartApprovedTutorialBattle();

            Assert.IsTrue(bootstrap.BattleCanvasVisibleForTests,
                "The battle canvas must be active while the opening cinematic is built.");
            if (!OpeningVideoShips()) AssertOpeningSkipped(bootstrap); else Assert.IsTrue(bootstrap.CinematicActiveForTests);
            bootstrap.SetBattleCanvasVisible(true);
            Assert.IsTrue(bootstrap.IsTutorialMatch, "Home's later reveal must not restart the tutorial as a normal match.");
        }

        [Test]
        public void ReducedMotion_SkipsTheVictoryCinematicEntirely_ReturnToEmpireImmediatelyWorks()
        {
            MotionPolicy.ReduceMotion = true;
            GameBootstrap bootstrap = StartTutorialToVictoryCinematic(_spawned, "OpeningTiming_ReducedMotionVictory");

            Assert.IsFalse(bootstrap.CinematicActiveForTests,
                "rc21 Option A: a Reduced Motion player must never see the victory cinematic either.");
            Assert.IsNull(bootstrap.CinematicKindForTests);
            // The result overlay is built and activated by HandleMatchEnded independent of the
            // cinematic - skipping the cinematic must not also skip or delay it.
            Assert.IsTrue(bootstrap.ResultOverlayActiveForTests,
                "STATE UNREACHED: the result overlay must already be visible with no cinematic covering it.");

            bootstrap.ReturnToCityForTests();
            Assert.IsFalse(bootstrap.ResultOverlayActiveForTests, "Return to Empire must still work immediately, uninterrupted by any cinematic.");
        }

        [Test]
        public void NormalMotion_StillShowsBothCinematics_UnaffectedByTheReducedMotionSkip()
        {
            // Sanity companion: rc21 Option A's skip must be conditioned strictly on
            // MotionPolicy.ReduceMotion - normal motion still gets both cinematics exactly as
            // before this change.
            MotionPolicy.ReduceMotion = false;
            GameBootstrap opening = SpawnAndInitializeBootstrap("OpeningTiming_NormalMotionOpeningStillShows");
            opening.StartApprovedTutorialBattle();
            if (OpeningVideoShips()) Assert.AreEqual(CinematicKind.Opening, opening.CinematicKindForTests); else AssertOpeningSkipped(opening);      // WH-83: the opening is skipped in the beta; the victory cinematic is unaffected

            GameBootstrap victory = StartTutorialToVictoryCinematic(_spawned, "OpeningTiming_NormalMotionVictoryStillShows");
            Assert.AreEqual(CinematicKind.Victory, victory.CinematicKindForTests);
        }

        [Test]
        public void NormalMotion_UsesCanonicalVideoRoute_AndHandsOffToOptionalBridge()
        {
            // The normal-motion opening is the real imported VideoPlayer route; it does not build
            // the legacy layer list, so completion must be checked through the real callback seam.
            MotionPolicy.ReduceMotion = false;
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("OpeningTiming_NormalMotion");
            bootstrap.StartApprovedTutorialBattle();
            if (!OpeningVideoShips()) { AssertOpeningSkipped(bootstrap); return; }

            GameObject overlay = GameObject.Find("Chapter1Cinematic");
            Assert.IsNotNull(overlay, "Normal motion must create the canonical opening overlay.");
            Assert.IsNotNull(overlay.GetComponent<UnityEngine.Video.VideoPlayer>(),
                "The opening overlay must be driven by the imported VideoPlayer route.");
            Assert.AreEqual(GameBootstrap.OpeningGameplayVideoResourcePath,
                bootstrap.OpeningVideoResourcePathForTests);

            bootstrap.CompleteOpeningVideoForTests();

            Assert.IsTrue(bootstrap.OpeningBridgeActiveForTests,
                "The canonical gameplay completion callback must hand off to the optional bridge.");
        }
    }
}
