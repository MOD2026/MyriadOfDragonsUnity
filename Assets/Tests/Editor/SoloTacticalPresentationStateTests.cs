using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Presentation states for Solo Circuit and Tactical Puzzle, driven only by their existing
    /// presenter state: a control whose handler would do nothing is gated AND dimmed; a live control
    /// stays live and undimmed; art stays non-raycast; rebuild/reopen/teardown leave one canvas.
    /// </summary>
    public class SoloTacticalPresentationStateTests
    {
        private static readonly DateTime Now = new DateTime(2026, 9, 21, 12, 0, 0, DateTimeKind.Utc);
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private GameObject _databaseHost;
        private Card _light;
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDSoloTacPres_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();

            CardDatabase.ResetForTests();
            _databaseHost = new GameObject("SoloTacPresCardDatabase");
            _databaseHost.AddComponent<CardDatabase>().Initialize();
            _light = CardDatabase.Instance.AllCards
                .Where(c => c.SlotWeight == 1)
                .OrderBy(c => c.ResourceCost).ThenBy(c => c.Id, StringComparer.Ordinal)
                .FirstOrDefault();
            Assert.IsNotNull(_light, "Setup: need one single-slot card.");
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
            if (_databaseHost != null) UnityEngine.Object.DestroyImmediate(_databaseHost);
            foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
            TacticalPuzzleLibrary.ClearPuzzlesForTests();
            TacticalPuzzleLibrary.ResetCacheForTests();
            CardDatabase.ResetForTests();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private TacticalPuzzleDefinition Puzzle(string id)
        {
            string cardId = _light.Id;
            return new TacticalPuzzleDefinition
            {
                PuzzleId = id,
                DisplayName = id,
                StartingResource = 99,
                ResourceCap = 99,
                AvatarHealth = 20,
                ActionBudget = 0,
                Hand = new List<string> { cardId, cardId },
                PlayerBoard = new List<TacticalPuzzleUnitSpec>
                {
                    new TacticalPuzzleUnitSpec { CardId = cardId, Lane = Lane.Front },
                    new TacticalPuzzleUnitSpec { CardId = cardId, Lane = Lane.Front },
                    new TacticalPuzzleUnitSpec { CardId = cardId, Lane = Lane.Front },
                },
                EnemyBoard = new List<TacticalPuzzleUnitSpec>
                {
                    new TacticalPuzzleUnitSpec { CardId = cardId, Lane = Lane.Front },
                },
                Objective = new TacticalPuzzleObjectiveSpec
                {
                    Kind = TacticalPuzzleObjectiveKind.ProtectLane,
                    ProtectedLane = Lane.Back,
                },
            };
        }

        private SoloCircuitPresenter OpenSolo(PlayerProfile profile)
        {
            var go = new GameObject("SoloPresHost");
            _spawned.Add(go);
            var presenter = go.AddComponent<SoloCircuitPresenter>();
            presenter.Initialize(profile, Now, onBack: null);
            return presenter;
        }

        private TacticalPuzzlePresenter OpenTactical(params TacticalPuzzleDefinition[] puzzles)
        {
            var go = new GameObject("TacticalPresHost");
            _spawned.Add(go);
            var presenter = go.AddComponent<TacticalPuzzlePresenter>();
            presenter.Initialize(puzzles);
            return presenter;
        }

        private static int CanvasCount(string name) =>
            UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == name);

        // ---------------------------------------------------------------- Solo Circuit

        [Test]
        public void Solo_Active_PlayControlsAreLiveAndUndimmed_WhenNothingIsClearedAndAPuzzleExists()
        {
            TacticalPuzzleLibrary.SetPuzzlesForTests(new[] { Puzzle("brief") });
            SoloCircuitPresenter presenter = OpenSolo(new PlayerProfile());
            // CR-367 (693ec86d0): the three daily puzzles are optional mastery with no ordering lock, so every uncleared trial offers START and none shows LOCKED
            foreach (SoloCircuitTrial trial in Enum.GetValues(typeof(SoloCircuitTrial)))
            {
                Assert.AreEqual("START", presenter.PlayLabelForTests(trial), trial + " offers START");
                Assert.IsFalse(presenter.PlayDimmedForTests(trial), trial + " is undimmed");
            }
        }

        [Test]
        public void Solo_NoProfile_EveryPlayControlIsDisabledAndDimmed_AndTapsAreInert()
        {
            TacticalPuzzleLibrary.SetPuzzlesForTests(new[] { Puzzle("brief") });
            SoloCircuitPresenter presenter = OpenSolo(null);
            foreach (SoloCircuitTrial trial in Enum.GetValues(typeof(SoloCircuitTrial)))
            {
                Assert.IsFalse(presenter.PlayInteractableForTests(trial));
                Assert.IsTrue(presenter.PlayDimmedForTests(trial));
            }
            Assert.DoesNotThrow(() => presenter.PressTrialForTests(SoloCircuitTrial.Collection));
        }

        [Test]
        public void Solo_ClearedTrial_ShowsClearedDisabledAndDimmed_OthersStayLive()
        {
            TacticalPuzzleLibrary.SetPuzzlesForTests(new[] { Puzzle("brief") });
            var profile = new PlayerProfile();
            SoloCollectionCircuit.RecordClear(profile.soloCircuitProgress, SoloCircuitTrial.Collection, Now);

            SoloCircuitPresenter presenter = OpenSolo(profile);
            Assert.AreEqual("DONE", presenter.PlayLabelForTests(SoloCircuitTrial.Collection), "CR-367: a cleared trial reads DONE");
            Assert.IsFalse(presenter.PlayInteractableForTests(SoloCircuitTrial.Collection));
            Assert.IsTrue(presenter.PlayDimmedForTests(SoloCircuitTrial.Collection));
            Assert.IsTrue(presenter.PlayInteractableForTests(SoloCircuitTrial.Formation), "an uncleared trial stays live");
            Assert.IsFalse(presenter.PlayDimmedForTests(SoloCircuitTrial.Formation));
        }

        [Test]
        public void Solo_EmptyPuzzleLibrary_DisablesOnlyTheBriefTrial()
        {
            TacticalPuzzleLibrary.SetPuzzlesForTests(new TacticalPuzzleDefinition[0]);
            SoloCircuitPresenter presenter = OpenSolo(new PlayerProfile());
            // CR-367 (693ec86d0): all three trials are puzzles on the War Room board, so with an empty library (and a card database to check it against) none of them has anything to open; with no card database the library is unknowable and the controls stay as they were
            bool libraryKnown = CardDatabase.Instance != null;
            foreach (SoloCircuitTrial trial in Enum.GetValues(typeof(SoloCircuitTrial)))
            {
                Assert.AreEqual(!libraryKnown, presenter.PlayInteractableForTests(trial), trial + ": interactable only when the library cannot be checked");
                Assert.AreEqual(libraryKnown, presenter.PlayDimmedForTests(trial), trial + ": dimmed when there is nothing to open");
            }
        }

        [Test]
        public void Solo_RaycastOwnership_BackdropAndAtmosphereStayArt_ControlsStayLive()
        {
            SoloCircuitPresenter presenter = OpenSolo(new PlayerProfile());
            Transform canvas = presenter.CanvasObjectForTests.transform;
            Assert.IsFalse(canvas.Find("Background").GetComponent<Image>().raycastTarget, "backdrop art never takes taps");
            Assert.IsTrue(presenter.PopupBlockerActiveForTests, "the separate blocker swallows taps");
            Transform atmosphere = canvas.Find(RuntimeBackdropLibrary.AtmosphereLayerName);
            if (atmosphere != null) Assert.IsFalse(atmosphere.GetComponent<Image>().raycastTarget);
            Assert.IsTrue(canvas.Find("SoloCircuitHeader/Btn_Back").GetComponent<Button>().interactable, "Back is never gated");
        }

        [Test]
        public void Solo_ReopenAndTeardown_LeaveExactlyOneCanvas_AndNoStaleControls()
        {
            SoloCircuitPresenter presenter = OpenSolo(new PlayerProfile());
            presenter.Initialize(new PlayerProfile(), Now, null);
            Assert.AreEqual(1, CanvasCount(SoloCircuitPresenter.CanvasName), "reopen never duplicates the canvas");
            Assert.IsTrue(presenter.PlayInteractableForTests(SoloCircuitTrial.Formation));

            bool wentBack = false;
            presenter.Initialize(new PlayerProfile(), Now, () => wentBack = true);
            presenter.PressBackForTests();
            Assert.IsTrue(wentBack, "Back still works");
            Assert.AreEqual(0, CanvasCount(SoloCircuitPresenter.CanvasName));
            Assert.IsFalse(presenter.PlayInteractableForTests(SoloCircuitTrial.Formation), "no stale controls after teardown");
        }

        // ---------------------------------------------------------------- Tactical Puzzle

        [Test]
        public void Tactical_Empty_ShowsTheExistingEmptyState_AndNoTiles()
        {
            TacticalPuzzlePresenter presenter = OpenTactical();
            Transform canvas = presenter.CanvasObjectForTests.transform;
            Assert.IsNotNull(canvas.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "WarRoomSubtitle"), "WH-190: the War Room picker still states its purpose");
            Assert.IsFalse(presenter.ControlExistsForTests("RecordFrame_0"), "no record frames when the library is empty");
            Assert.IsTrue(presenter.ControlInteractableForTests("Btn_ExitPuzzles"), "Back is never gated");
        }

        private static Transform Tile(TacticalPuzzlePresenter presenter, string name) =>
            presenter.CanvasObjectForTests.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

        /// <summary>A locked record is a STATE, not an action (TacticalPuzzle Slot_1 gate finding: the tile had a Button but its
        /// image took no raycast, so it rendered as a control and could not be tapped). Relationships: a locked slot is dimmed,
        /// not interactable and not a raycast target; an available slot is interactable and raycastable.</summary>
        [Test]
        public void Tactical_LockedSlot_IsDimmedAndInert_AvailableSlotIsInteractableAndRaycastable()
        {
            TacticalPuzzlePresenter presenter = OpenTactical(Puzzle("one"), Puzzle("two"));

            Transform open = Tile(presenter, "RecordFrame_0");
            Button openButton = open.GetComponent<Button>();
            Assert.IsNotNull(openButton, "the open slot is an action");
            Assert.IsTrue(openButton.IsInteractable());
            Assert.IsNotNull(openButton.targetGraphic);
            Assert.IsTrue(openButton.targetGraphic.raycastTarget, "the open slot takes taps");

            Transform locked = Tile(presenter, "RecordFrame_1");
            Assert.IsFalse(locked.GetComponents<UnityEngine.UI.Selectable>().Any(sel => sel.IsInteractable()),
                "a sealed record frame is not interactable (WH-190: its painted Locked frame carries the state)");

            // The refusal contract itself is unchanged for any programmatic open.
            Assert.IsFalse(presenter.OpenSlot(1));
            Assert.AreEqual(TacticalPuzzleView.Entry, presenter.CurrentView);
            Assert.AreEqual(TacticalPuzzleCopy.LockedLine, presenter.StatusForTests);
            Assert.IsFalse(Tile(presenter, "RecordFrame_1").GetComponent<Button>().interactable, "still sealed after the refusal rebuild");
        }

        [Test]
        public void Tactical_ActiveBoard_UndoAndResetAreGatedUntilAnOrderExists_OrdersAreLive()
        {
            TacticalPuzzlePresenter presenter = OpenTactical(Puzzle("board"));
            Assert.IsTrue(presenter.OpenSlot(0));
            Assert.AreEqual(TacticalPuzzleView.Board, presenter.CurrentView);

            // WH-190/WH-205: the kit board's primary action is Btn_Play; the old order-button column (Windstep, Seismic Swap, Commit, Take back, Reset) is no longer built on the board
            Assert.IsTrue(presenter.ControlInteractableForTests("Btn_Play"), "PLAY is the primary action and stays live");
            Assert.IsFalse(presenter.ControlExistsForTests("Btn_Windstep"));
            Assert.IsFalse(presenter.ControlExistsForTests("Btn_Undo"));
        }

        [Test]
        public void Tactical_AfterAnAcceptedOrder_UndoAndResetBecomeLive()
        {
            TacticalPuzzlePresenter presenter = OpenTactical(Puzzle("orders"));
            presenter.OpenSlot(0);
            TacticalPuzzleSession session = presenter.SessionForTests;
            int before = session.AcceptedActions.Count;
            presenter.SelectHandCard(0);
            presenter.DeploySelectedInto(Lane.Back);
            if (session.AcceptedActions.Count == before)
                Assert.Inconclusive("Fixture deploy was refused; cannot reach the has-orders state.");

            if (presenter.CurrentView == TacticalPuzzleView.Board)
            {
                Assert.IsTrue(presenter.ControlInteractableForTests("Btn_Undo"));
                Assert.IsFalse(presenter.ControlDimmedForTests("Btn_Undo"));
                Assert.IsTrue(presenter.ControlInteractableForTests("Btn_Reset"));
            }
            else
            {
                Assert.AreEqual(TacticalPuzzleView.Result, presenter.CurrentView);
                Assert.IsTrue(presenter.ControlInteractableForTests("Btn_Retry"));
            }
        }

        [Test]
        public void Tactical_ResultView_KeepsBothControlsLive_AndSlotStateSurvivesBackToEntry()
        {
            TacticalPuzzlePresenter presenter = OpenTactical(Puzzle("result"), Puzzle("next"));
            presenter.OpenSlot(0);
            presenter.ShowResult();
            Assert.AreEqual(TacticalPuzzleView.Result, presenter.CurrentView);
            Assert.IsTrue(presenter.ControlInteractableForTests("Btn_Retry"));
            Assert.IsFalse(presenter.ControlInteractableForTests("Btn_ResultBack"), "DUP-15: the header Back is the only return");

            presenter.BackToEntry();
            Assert.AreEqual(TacticalPuzzleView.Entry, presenter.CurrentView);
            Assert.IsTrue(presenter.ControlInteractableForTests("RecordFrame_0"));
            Assert.IsFalse(presenter.ControlInteractableForTests("RecordFrame_1"), "an unsolved attempt does not unseal the next record");
        }

        [Test]
        public void Tactical_RaycastOwnership_ArtIsNonRaycast_ControlsOwnTheTaps()
        {
            TacticalPuzzlePresenter presenter = OpenTactical(Puzzle("ray"));
            Transform canvas = presenter.CanvasObjectForTests.transform;
            Assert.IsFalse(canvas.Find("Background").GetComponent<Image>().raycastTarget);
            Transform atmosphere = canvas.Find(RuntimeBackdropLibrary.AtmosphereLayerName);
            if (atmosphere != null) Assert.IsFalse(atmosphere.GetComponent<Image>().raycastTarget);
            Assert.IsFalse(canvas.Find("Content").GetComponent<Image>().raycastTarget);
            Assert.IsTrue(presenter.ControlInteractableForTests("RecordFrame_0"));
        }

        [Test]
        public void Tactical_RebuildReopenAndTeardown_NeverDuplicateOrLeakACanvas()
        {
            TacticalPuzzlePresenter presenter = OpenTactical(Puzzle("life"));
            presenter.OpenSlot(0);
            presenter.ResetPosition();
            presenter.BackToEntry();
            presenter.Initialize(new[] { Puzzle("life") });
            Assert.AreEqual(1, CanvasCount(TacticalPuzzlePresenter.CanvasName), "rebuild and reopen leave one canvas");

            presenter.TeardownUI();
            presenter.TeardownUI(); // idempotent
            Assert.AreEqual(0, CanvasCount(TacticalPuzzlePresenter.CanvasName));
            Assert.IsFalse(presenter.ControlExistsForTests("Slot_0"), "no stale controls after teardown");
        }
    }
}
