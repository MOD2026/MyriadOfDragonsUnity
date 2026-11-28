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
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// The readable Battle action sequence: camera / rail emphasis ordered by BattleSequencePlan,
    /// made single-fire by BattleBeatLedger, applied to scenery layers and the clipped rail stage only.
    /// Presentation only - combat results, tick timing, targeting, damage, rewards and Save are neither
    /// read for decisions nor changed. The plan and ledger are pure, so these tests are deterministic.
    /// </summary>
    public class BattleSequenceTests
    {
        private static readonly BattleSequenceEvent[] AllEvents = (BattleSequenceEvent[])System.Enum.GetValues(typeof(BattleSequenceEvent));

        /// <summary>The combat tick is 2.2 s (GameBootstrap.CombatTickSeconds); a sequence must end well inside it.</summary>
        private const int CombatTickMs = 2200;

        private static string Describe(IReadOnlyList<SequenceStep> steps) =>
            string.Join(";", steps.Select(s => $"{s.Kind}@{s.DelayMs}>{s.Target}"));

        // ---------- pure plan ----------

        [Test]
        public void ReducedMotion_PlaysNoEmphasis_ForAnyEvent()
        {
            foreach (BattleSequenceEvent evt in AllEvents)
                foreach (bool heavy in new[] { false, true })
                    CollectionAssert.IsEmpty(BattleSequencePlan.For(evt, heavy, reduceMotion: true), $"{evt} heavy={heavy}");
        }

        [Test]
        public void EverySequence_IsOrdered_AndEndsInsideTheBudget_FarBelowOneCombatTick()
        {
            Assert.Less(BattleSequencePlan.MaxSequenceMs, CombatTickMs, "The budget is a fraction of one combat tick.");
            foreach (BattleSequenceEvent evt in AllEvents)
            {
                foreach (bool heavy in new[] { false, true })
                {
                    IReadOnlyList<SequenceStep> steps = BattleSequencePlan.For(evt, heavy, false);
                    for (int i = 1; i < steps.Count; i++)
                        Assert.GreaterOrEqual(steps[i].DelayMs, steps[i - 1].DelayMs, $"{evt}: steps run in order.");
                    Assert.LessOrEqual(BattleSequencePlan.TotalMs(steps), BattleSequencePlan.MaxSequenceMs, $"{evt} heavy={heavy} ends inside the budget.");
                    foreach (SequenceStep step in steps) Assert.GreaterOrEqual(step.DelayMs, 0);
                }
            }
        }

        [Test]
        public void EveryEvent_HasEmphasis_ExceptAnOrdinaryClash()
        {
            foreach (BattleSequenceEvent evt in AllEvents)
            {
                bool light = evt == BattleSequenceEvent.Clash;
                Assert.AreEqual(!light, BattleSequencePlan.For(evt, false, false).Count > 0, $"{evt} (ordinary)");
                Assert.Greater(BattleSequencePlan.For(evt, true, false).Count, 0, $"{evt} (heavy) always has emphasis.");
            }
        }

        [Test]
        public void CameraSteps_TargetOnlyTheScenery_AndRailSteps_OnlyTheRailStage()
        {
            foreach (BattleSequenceEvent evt in AllEvents)
            {
                foreach (SequenceStep step in BattleSequencePlan.For(evt, true, false))
                {
                    bool camera = step.Kind == BattleMotionKind.CameraPunch || step.Kind == BattleMotionKind.CameraPunchHeavy;
                    bool rail = step.Kind == BattleMotionKind.RailEmphasis;
                    Assert.IsTrue(camera || rail, $"{evt}: a sequence carries only emphasis steps, not {step.Kind}.");
                    Assert.AreEqual(camera ? SequenceTarget.CameraLayers : SequenceTarget.RailStage, step.Target, $"{evt} {step.Kind}");
                }
            }
        }

        [Test]
        public void SpellCast_ReadsOnTheRailFirst_ThenTheSceneryPunchesAtImpact()
        {
            IReadOnlyList<SequenceStep> steps = BattleSequencePlan.For(BattleSequenceEvent.SpellCast, false, false);

            Assert.AreEqual(2, steps.Count);
            Assert.AreEqual(BattleMotionKind.RailEmphasis, steps[0].Kind);
            Assert.AreEqual(0, steps[0].DelayMs);
            Assert.AreEqual(BattleMotionKind.CameraPunch, steps[1].Kind);
            Assert.Greater(steps[1].DelayMs, steps[0].DelayMs, "The impact punch follows the cast readout.");
        }

        [Test]
        public void HeavyEvents_PunchHarderThanOrdinaryOnes_ButNeverMoreThanFourPercent()
        {
            BattleMotionStep light = BattleMotionPlan.For(BattleMotionKind.CameraPunch, false);
            BattleMotionStep heavy = BattleMotionPlan.For(BattleMotionKind.CameraPunchHeavy, false);
            BattleMotionStep rail = BattleMotionPlan.For(BattleMotionKind.RailEmphasis, false);

            Assert.Greater(heavy.PeakScale, light.PeakScale);
            Assert.Greater(light.PeakScale, 1f);
            foreach (BattleMotionStep step in new[] { light, heavy, rail })
            {
                Assert.LessOrEqual(step.PeakScale, 1.04f, "Emphasis is a nudge, never a layout change.");
                Assert.AreEqual(1f, BattleMotionPlan.EvaluateScale(step, 1f), 0f, "Settles at exactly rest size.");
                Assert.AreEqual(1f, BattleMotionPlan.EvaluateScale(step, 2f), 0f);
            }

            Assert.AreEqual(BattleMotionKind.CameraPunchHeavy,
                BattleSequencePlan.For(BattleSequenceEvent.SpellCast, true, false)[1].Kind, "A heavy cast uses the heavy punch.");
            Assert.AreEqual(BattleMotionKind.CameraPunchHeavy,
                BattleSequencePlan.For(BattleSequenceEvent.Clash, true, false)[0].Kind);
            Assert.AreEqual(BattleMotionKind.CameraPunchHeavy,
                BattleSequencePlan.For(BattleSequenceEvent.Result, false, false)[0].Kind, "A result is always a heavy beat.");
        }

        [Test]
        public void Plan_IsDeterministic_SameInputsSameSequence()
        {
            foreach (BattleSequenceEvent evt in AllEvents)
                foreach (bool heavy in new[] { false, true })
                    foreach (bool reduce in new[] { false, true })
                        Assert.AreEqual(Describe(BattleSequencePlan.For(evt, heavy, reduce)), Describe(BattleSequencePlan.For(evt, heavy, reduce)),
                            $"{evt} heavy={heavy} reduce={reduce}");

            Assert.AreEqual(Describe(BattleSequencePlan.For(BattleSequenceEvent.BattleStart, false, false)),
                Describe(BattleSequencePlan.For(BattleSequenceEvent.BattleStart, true, false)), "Battle Start has no heavy variant.");
        }

        // ---------- single-fire ledger ----------

        [Test]
        public void Ledger_FiresEachKeyOnce_UntilReset()
        {
            var ledger = new BattleBeatLedger();

            Assert.IsTrue(ledger.TryFire("start"));
            Assert.IsFalse(ledger.TryFire("start"), "A duplicate callback / refresh must not fire again.");
            Assert.IsTrue(ledger.TryFire("clash:1"), "A different key is independent.");
            Assert.IsTrue(ledger.TryFire("clash:2"));
            Assert.IsFalse(ledger.TryFire("clash:1"));
            Assert.AreEqual(3, ledger.Count);
            Assert.IsTrue(ledger.HasFired("clash:2"));

            ledger.Reset();

            Assert.AreEqual(0, ledger.Count);
            Assert.IsFalse(ledger.HasFired("start"));
            Assert.IsTrue(ledger.TryFire("start"), "After a reset (new match) the same key fires again.");
        }

        [Test]
        public void Ledger_RejectsEmptyKeys_AndIsDeterministicForAKeySequence()
        {
            var ledger = new BattleBeatLedger();
            Assert.IsFalse(ledger.TryFire(null));
            Assert.IsFalse(ledger.TryFire(string.Empty));
            Assert.AreEqual(0, ledger.Count);

            string[] keys = { "a", "b", "a", "c", "b", "a", "d" };
            string Run()
            {
                var l = new BattleBeatLedger();
                return string.Join("", keys.Select(k => l.TryFire(k) ? "F" : "s"));
            }
            Assert.AreEqual("FFsFssF", Run());
            Assert.AreEqual(Run(), Run());
        }

        // ---------- runtime lifecycle ----------

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;
        private bool _reduceMotionBefore;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDBattleSequence_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            _reduceMotionBefore = MotionPolicy.ReduceMotion;
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceMotionBefore;
            foreach (GameObject go in _spawned)
                if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir))
                Directory.Delete(_scratchSaveDir, recursive: true);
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

        private static void SaveValidDeckForNormalMatch()
        {
            var databaseGo = new GameObject("BattleSequence_CardDatabase");
            CardDatabase database = databaseGo.AddComponent<CardDatabase>();
            database.Initialize();
            database = CardDatabase.Instance;

            var sizingProfile = new PlayerProfile();
            sizingProfile.ApplyDataToEmpire();
            int deckSize = sizingProfile.Empire.DeckSlotCount;
            List<string> deckIds = database.AllCards.Select(c => c.Id)
                .Where(id => id != "warrior" && id != "novice_knight" && id != "goblin_caster")
                .Take(deckSize).ToList();
            Assert.AreEqual(deckSize, deckIds.Count, "Setup: enough real cards for a full deck.");

            var profile = new PlayerProfile
            {
                cardCollection = new List<string>(deckIds),
                activeDeckCardIds = new List<string>(deckIds),
            };
            Assert.IsTrue(SaveSystem.Save(profile), "Setup: persist the confirmed deck.");
            SaveSystem.ResetCurrentProfileForTests();
            Object.DestroyImmediate(databaseGo);
        }

        [Test]
        public void CameraTargets_AreSceneryOnly_NeverAControlOrAPanel_AndRailTargetIsTheClippedStage()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Sequence_Targets");

            IReadOnlyList<Transform> camera = bootstrap.SequenceTargetsForTests(SequenceTarget.CameraLayers);
            Assert.GreaterOrEqual(camera.Count, 2, "Backdrop layers and the state atmosphere are the camera.");
            var allowed = new[] { "FoundationBackdrop", "Background", "StateAtmosphere" };
            foreach (Transform target in camera)
            {
                CollectionAssert.Contains(allowed, target.name, "Only scenery layers are camera targets.");
                Assert.IsNull(target.GetComponentInChildren<Selectable>(true), $"{target.name} holds no control.");
                foreach (Graphic graphic in target.GetComponentsInChildren<Graphic>(true))
                    Assert.IsFalse(graphic.raycastTarget, $"{target.name} must never take input.");
            }

            IReadOnlyList<Transform> rail = bootstrap.SequenceTargetsForTests(SequenceTarget.RailStage);
            Assert.AreEqual(1, rail.Count);
            Assert.AreSame(bootstrap.RailStageForTests, rail[0], "The rail emphasis is the activity rail's clipped combat-resolution stage.");
            Assert.IsNotNull(rail[0].GetComponent<RectMask2D>());
        }

        [Test]
        public void Sequence_FiresOncePerKey_AndAResetRearmsIt_InBothMotionModes()
        {
            foreach (bool reduce in new[] { false, true })
            {
                MotionPolicy.ReduceMotion = reduce;
                SaveValidDeckForNormalMatch();
                GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Sequence_Once_" + reduce);
                bootstrap.AutoFormationForTests();
                bootstrap.StartBattleForTests(); // fires the Battle Start sequence itself
                Assert.IsTrue(bootstrap.BeatFiredForTests("start"), $"Start Battle fired its sequence (reduceMotion={reduce}).");

                Assert.IsFalse(bootstrap.PlaySequenceForTests(BattleSequenceEvent.BattleStart, false, "start"), "A duplicate never re-fires.");
                Assert.IsTrue(bootstrap.PlaySequenceForTests(BattleSequenceEvent.SpellCast, false, "cast:1"));
                Assert.IsFalse(bootstrap.PlaySequenceForTests(BattleSequenceEvent.SpellCast, false, "cast:1"));
                int fired = bootstrap.BeatLedgerCountForTests;
                Assert.GreaterOrEqual(fired, 2);

                bootstrap.RefreshBattleArtForTests(); // refreshes are not events
                Assert.AreEqual(fired, bootstrap.BeatLedgerCountForTests, "Refreshing never fires a sequence.");
            }
        }

        [Test]
        public void ResultSequence_FiresOnce_AndRetryReplayAndReturn_EachResetTheLedgerAndTheScenery()
        {
            MotionPolicy.ReduceMotion = false;
            foreach (string exit in new[] { "retry", "replay", "return" })
            {
                SaveValidDeckForNormalMatch();
                GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Sequence_Exit_" + exit);
                bootstrap.AutoFormationForTests();
                bootstrap.StartBattleForTests();
                BattleController controller = bootstrap.Battle;
                controller.PlayerState.AvatarHealth = 1;
                int guard = 0;
                while (controller.Phase == BattlePhase.Combat && guard++ < BattleController.MaxCombatTicks)
                    controller.AdvanceCombatTick();
                Assert.IsTrue(bootstrap.ResultOverlayActiveForTests, $"Setup ({exit}): a result is showing.");
                Assert.IsTrue(bootstrap.BeatFiredForTests("result"), "The result sequence fired.");
                Assert.IsFalse(bootstrap.PlaySequenceForTests(BattleSequenceEvent.Result, true, "result"), "...exactly once.");

                // a scenery layer caught mid-punch when the player leaves
                Transform scenery = bootstrap.SequenceTargetsForTests(SequenceTarget.CameraLayers)[0];
                bootstrap.ApplyMotionSampleForTests(scenery, BattleMotionKind.CameraPunchHeavy, BattleMotionPlan.PeakAt);
                Assert.Greater(scenery.localScale.x, 1f, "Setup: mid-punch.");

                LogAssert.ignoreFailingMessages = true; // edit-mode Destroy() log from unrelated shared cleanup
                try
                {
                    if (exit == "retry") bootstrap.RetryForTests();
                    else if (exit == "replay") bootstrap.PlayAgainForTests();
                    else bootstrap.ReturnToCityForTests();
                }
                finally
                {
                    LogAssert.ignoreFailingMessages = false;
                }

                Assert.AreEqual(1f, scenery.localScale.x, 0f, $"{exit}: an interrupted punch returns the scenery to rest.");
                Assert.AreEqual(0, bootstrap.MotionTargetCountForTests, $"{exit}: no stale motion.");
                Assert.AreEqual(0, bootstrap.BeatLedgerCountForTests, $"{exit}: the ledger resets so the next match can fire again.");
                Assert.IsFalse(bootstrap.BeatFiredForTests("result"));
                Assert.IsFalse(bootstrap.BeatFiredForTests("start"));
            }
        }

        [Test]
        public void Sequences_ReadCombatState_NeverWriteIt_SoResultsTimingTargetingAndDamageAreUnaffected()
        {
            SaveValidDeckForNormalMatch();
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Sequence_NoCombatEffect");
            bootstrap.AutoFormationForTests();
            bootstrap.StartBattleForTests();
            BattleController controller = bootstrap.Battle;
            int playerHealth = controller.PlayerState.AvatarHealth;
            int enemyHealth = controller.EnemyState.AvatarHealth;
            int tick = controller.TickCount;
            int energy = controller.Energy;
            int casts = controller.SpellCastLog.Count;

            foreach (BattleSequenceEvent evt in AllEvents)
                foreach (bool heavy in new[] { false, true })
                    bootstrap.PlaySequenceForTests(evt, heavy, $"probe:{evt}:{heavy}");

            Assert.AreEqual(playerHealth, controller.PlayerState.AvatarHealth);
            Assert.AreEqual(enemyHealth, controller.EnemyState.AvatarHealth);
            Assert.AreEqual(tick, controller.TickCount);
            Assert.AreEqual(energy, controller.Energy);
            Assert.AreEqual(casts, controller.SpellCastLog.Count);
            Assert.AreEqual(BattlePhase.Combat, controller.Phase);
        }
    }
}
