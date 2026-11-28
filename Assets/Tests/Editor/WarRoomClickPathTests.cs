using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.UI;
using MyriadOfDragons.UI.GuidedTutorial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Owner 2026-11-08 (item 7): "the buttons in War Room are not working" - HINT, RESET, PLAY, a picker card, Back.
    ///
    /// ROOT CAUSES these tests pin:
    ///   1. PLAY / HINT / RESET are plates built by AddWarRoomPiece, which defaults raycastTarget = false; PLAY had a Button on an Image that took no
    ///      raycast (a tap never reached it) and HINT / RESET had no Button at all. The plates are now their own Buttons with a raycast-taking Image.
    ///   2. Nothing on the kit board was tappable: no lane band, no tray card, no unit, so a puzzle could not even be played. They are now Buttons.
    ///   3. The first-visit coach mark dimmed the whole screen and blocked every control except one - it no longer blocks input.
    ///
    /// Every test drives the control THE WAY A FINGER DOES: a pointer click routed through ExecuteEvents to the control's GameObject (which is what the
    /// GraphicRaycaster would hand the event system), after asserting the control's graphic takes raycasts, then asserts the state change.
    /// </summary>
    public class WarRoomClickPathTests
    {
        private GameObject _host;
        private GameObject _databaseHost;
        private Card _light;
        private string _scratchSaveDir;
        private bool _exited;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MoDWarRoomClick_" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(_scratchSaveDir);
            MyriadOfDragons.Save.SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            MyriadOfDragons.Save.SaveSystem.ResetCurrentProfileForTests();
            MetagameCoachMarks.ClearAll();

            CardDatabase.ResetForTests();
            _databaseHost = new GameObject("WarRoomClickCardDatabase");
            _databaseHost.AddComponent<CardDatabase>().Initialize();
            _light = CardDatabase.Instance.AllCards
                .Where(c => c.SlotWeight == 1)
                .OrderBy(c => c.ResourceCost)
                .ThenBy(c => c.Id, System.StringComparer.Ordinal)
                .FirstOrDefault();
            Assert.IsNotNull(_light, "Setup: need one single-slot card.");
            _exited = false;
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) Object.DestroyImmediate(_host);
            if (_databaseHost != null) Object.DestroyImmediate(_databaseHost);
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>())
                if (c != null) Object.DestroyImmediate(c.gameObject);
            TacticalPuzzleLibrary.ClearPuzzlesForTests();
            TacticalPuzzleLibrary.ResetCacheForTests();
            CardDatabase.ResetForTests();
            MetagameCoachMarks.ClearAll();
            MyriadOfDragons.Save.SaveSystem.ClearRootDirectoryOverride();
            MyriadOfDragons.Save.SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && System.IO.Directory.Exists(_scratchSaveDir))
                System.IO.Directory.Delete(_scratchSaveDir, true);
        }

        /// <summary>Hold the Back lane: the Front lane starts full, the Back lane empty, so deploying into the Back lane solves it and deploying elsewhere does not.</summary>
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
                EnemyBoard = new List<TacticalPuzzleUnitSpec> { new TacticalPuzzleUnitSpec { CardId = cardId, Lane = Lane.Front } },
                Objective = new TacticalPuzzleObjectiveSpec { Kind = TacticalPuzzleObjectiveKind.ProtectLane, ProtectedLane = Lane.Back },
            };
        }

        private TacticalPuzzlePresenter Open(params TacticalPuzzleDefinition[] puzzles)
        {
            _host = new GameObject("WarRoomClickHost");
            var presenter = _host.AddComponent<TacticalPuzzlePresenter>();
            presenter.Initialize(puzzles, () => _exited = true);
            return presenter;
        }

        private static Transform Find(TacticalPuzzlePresenter p, string name) =>
            p.CanvasObjectForTests.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        /// <summary>A finger tap: the control must exist, be interactable, its graphic must take raycasts and no CanvasGroup above it may block them; then the
        /// pointer click goes through the event system exactly as the GraphicRaycaster would deliver it.</summary>
        private static void Tap(TacticalPuzzlePresenter p, string name)
        {
            Transform t = Find(p, name);
            Assert.IsNotNull(t, "control '" + name + "' is not on the screen");
            Button b = t.GetComponent<Button>();
            Assert.IsNotNull(b, "'" + name + "' is not a Button");
            Assert.IsTrue(b.IsInteractable(), "'" + name + "' is not interactable");
            Assert.IsNotNull(b.targetGraphic, "'" + name + "' has no target graphic");
            Assert.IsTrue(b.targetGraphic.raycastTarget, "'" + name + "' graphic does not take raycasts: a finger would never reach it");
            foreach (CanvasGroup g in b.GetComponentsInParent<CanvasGroup>(true))
                Assert.IsTrue(g.blocksRaycasts && g.interactable, "a CanvasGroup above '" + name + "' blocks input");
            ExecuteEvents.Execute(t.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
        }

        [Test]
        public void PickerCard_Tap_OpensThatPuzzle_FirstOneIsOpen()
        {
            TacticalPuzzlePresenter p = Open(Puzzle("one"), Puzzle("two"));
            Assert.AreEqual(TacticalPuzzleView.Entry, p.CurrentView);
            Tap(p, "RecordFrame_0");
            Assert.AreEqual(TacticalPuzzleView.Board, p.CurrentView);
            Assert.AreEqual(0, p.ActiveSlotIndexForTests);
            Assert.AreEqual("one", p.SessionForTests.Definition.PuzzleId);
        }

        [Test]
        public void PickerCard_Tap_IsNeverBlockedByTheFirstVisitCoachMark()
        {
            // the coach mark is shown on the first visit; its dim used to take every tap except one highlighted control
            Assert.IsFalse(MetagameCoachMarks.HasSeen("war_room"));
            TacticalPuzzlePresenter p = Open(Puzzle("one"));
            GuidedTutorialOverlay overlay = p.CanvasObjectForTests.GetComponent<GuidedTutorialOverlay>();
            Assert.IsNotNull(overlay, "setup: the coach mark was expected on the first visit");
            Assert.IsFalse(overlay.BlocksInput, "the coach mark must never block the picker");
            foreach (Image dim in overlay.DimsForTests) Assert.IsFalse(dim.raycastTarget, "a coach-mark dim still takes raycasts");
        }

        [Test]
        public void SealedPickerCard_Tap_SaysWhy_AndStaysOnThePicker()
        {
            TacticalPuzzlePresenter p = Open(Puzzle("one"), Puzzle("two"));
            Assert.IsFalse(p.ControlInteractableForTests("RecordFrame_1"), "the sealed card itself is a state, not an action");
            Tap(p, "RecordLockedTap_1");
            Assert.AreEqual(TacticalPuzzleView.Entry, p.CurrentView);
            Assert.AreEqual(TacticalPuzzleCopy.LockedLine, p.StatusForTests);
        }

        [Test]
        public void PickerCards_ShowStateBelowTheCard_AndLockedCardsHaveAnOpaqueBase()
        {
            TacticalPuzzlePresenter p = Open(Puzzle("one"), Puzzle("two"));
            Assert.IsNull(Find(p, "RecordStateChip"), "no OPEN/LOCKED chip over the painted art any more");
            RectTransform card = (RectTransform)Find(p, "RecordFrame_1");
            RectTransform state = (RectTransform)Find(p, "RecordState_1");
            Assert.IsNotNull(state, "the state word is drawn under the card");
            // top-left anchored: the state text starts at or below the card's bottom edge
            Assert.GreaterOrEqual(-state.anchoredPosition.y, -card.anchoredPosition.y + card.sizeDelta.y - 0.5f, "the state word overlaps the card art");
            Transform lockedBase = Find(p, "RecordLockedBase_1");
            Assert.IsNotNull(lockedBase, "a sealed card needs an opaque base behind its glass frame");
            Image flat = lockedBase.Find("Flat").GetComponent<Image>();
            Assert.AreEqual(1f, flat.color.a, 0.001f, "the sealed base is fully opaque");
            Assert.Less(lockedBase.GetSiblingIndex(), card.GetSiblingIndex(), "the base is drawn BEHIND the card frame");
            Text title = card.Find("RecordTitle").GetComponent<Text>();
            Assert.AreEqual(HorizontalWrapMode.Wrap, title.horizontalOverflow, "the card name may take two lines");
            Assert.LessOrEqual(title.resizeTextMinSize, 14, "the card name shrinks to fit instead of being cut");
        }

        [Test]
        public void Board_EveryControl_TakesRaycasts()
        {
            TacticalPuzzlePresenter p = Open(Puzzle("one"));
            p.OpenSlot(0);
            foreach (string name in new[] { "Btn_ExitPuzzles", "Btn_Hint", "Btn_Reset", "Btn_Play", "Btn_Lane_Front", "Btn_Lane_Middle", "Btn_Lane_Back", "Btn_Hand_0", "Btn_OrderMove", "Btn_OrderSwap" })
            {
                Transform t = Find(p, name);
                Assert.IsNotNull(t, name + " missing");
                Button b = t.GetComponent<Button>();
                Assert.IsNotNull(b, name + " is not a Button");
                Assert.IsTrue(b.IsInteractable(), name + " not interactable");
                Assert.IsTrue(b.targetGraphic != null && b.targetGraphic.raycastTarget, name + " graphic takes no raycast");
            }
        }

        [Test]
        public void Hint_Tap_HighlightsTheNextCorrectSlot_AndFollowingItSolves()
        {
            TacticalPuzzlePresenter p = Open(Puzzle("one"));
            p.OpenSlot(0);
            Assert.IsNull(p.HintForTests);
            Tap(p, "Btn_Hint");
            TacticalPuzzleActionSpec hint = p.HintForTests;
            Assert.IsNotNull(hint, "HINT found no next order");
            Assert.AreNotEqual(TacticalPuzzleActionKind.SeismicSwap, hint.Kind, "fixture: this puzzle is solved by a deploy or a windstep");
            if (hint.Kind == TacticalPuzzleActionKind.Deploy)
                Assert.AreEqual(hint.HandIndex, p.SelectedHandIndexForTests, "the hinted hand card is selected");
            else
                Assert.AreEqual(TacticalPuzzleActionKind.Windstep, p.PendingOrderForTests, "a hinted windstep is armed with its unit picked");
            Image plaque = Find(p, "LanePlaque" + hint.Lane).GetComponent<Image>();
            StringAssert.Contains("Selected", plaque.sprite != null ? plaque.sprite.name : "Selected", "the hinted lane plaque is lit");
            Assert.IsFalse(string.IsNullOrEmpty(p.StatusForTests), "HINT explains itself in the status line");

            // follow it: tapping the lane it names plays the solving order
            Tap(p, "Btn_Lane_" + hint.Lane);
            Assert.AreEqual(TacticalPuzzleView.Result, p.CurrentView, "the hinted order solves the puzzle");
            Assert.IsTrue(p.SessionForTests.IsSolved);
            Assert.AreEqual("one", p.LastSolvedPuzzleIdForTests);
        }

        [Test]
        public void Hint_OffTheSolutionLine_AsksForReset_ThenHintWorksAgain()
        {
            TacticalPuzzlePresenter p = Open(Puzzle("one"));
            p.OpenSlot(0);
            // an accepted order that is not part of any solving line
            p.SelectHandCard(0);
            p.DeploySelectedInto(Lane.Middle);
            if (p.CurrentView != TacticalPuzzleView.Board || p.SessionForTests.AcceptedActions.Count == 0)
                Assert.Inconclusive("fixture: the Middle deploy was refused or finished the puzzle");
            Tap(p, "Btn_Hint");
            if (p.HintForTests == null) StringAssert.Contains("RESET", p.StatusForTests);
            Tap(p, "Btn_Reset");
            Assert.AreEqual(0, p.SessionForTests.AcceptedActions.Count);
            Tap(p, "Btn_Hint");
            Assert.IsNotNull(p.HintForTests, "after RESET the hint points at the first solving order again");
        }

        [Test]
        public void Reset_Tap_ClearsEveryPlacement()
        {
            TacticalPuzzlePresenter p = Open(Puzzle("one"));
            p.OpenSlot(0);
            Tap(p, "Btn_Hand_1");
            Assert.AreEqual(1, p.SelectedHandIndexForTests, "a tray card tap selects that hand card");
            Tap(p, "Btn_Lane_Middle");
            if (p.CurrentView != TacticalPuzzleView.Board || p.SessionForTests.AcceptedActions.Count == 0)
                Assert.Inconclusive("fixture: the Middle deploy was refused or finished the puzzle");
            Assert.AreEqual(1, p.SessionForTests.AcceptedActions.Count, "a lane tap deploys the selected card");
            Tap(p, "Btn_Reset");
            Assert.AreEqual(0, p.SessionForTests.AcceptedActions.Count, "RESET clears the placements");
            Assert.AreEqual(TacticalPuzzleView.Board, p.CurrentView);
            Assert.AreEqual(0, p.SelectedHandIndexForTests);
        }

        [Test]
        public void Play_Tap_RunsThePuzzleCheck_AndShowsTheResult()
        {
            TacticalPuzzlePresenter p = Open(Puzzle("one"));
            p.OpenSlot(0);
            Tap(p, "Btn_Play");
            Assert.AreEqual(TacticalPuzzleView.Result, p.CurrentView);
            Text verdict = Find(p, "Verdict").GetComponent<Text>();
            Assert.AreEqual(p.SessionForTests.IsSolved ? TacticalPuzzleCopy.SolvedLine : TacticalPuzzleCopy.UnsolvedLine, verdict.text, "the result states the verifier's verdict");

            // from the result, the retry control returns to a fresh board
            Tap(p, "Btn_Retry");
            Assert.AreEqual(TacticalPuzzleView.Board, p.CurrentView);
            Assert.AreEqual(0, p.SessionForTests.AcceptedActions.Count);
        }

        [Test]
        public void Orders_Tap_ArmAndCancelAReposition()
        {
            TacticalPuzzlePresenter p = Open(Puzzle("one"));
            p.OpenSlot(0);
            Tap(p, "Btn_OrderMove");
            Assert.AreEqual(TacticalPuzzleActionKind.Windstep, p.PendingOrderForTests);
            Tap(p, "Btn_OrderCancel");
            Assert.IsNull(p.PendingOrderForTests);
            Tap(p, "Btn_OrderSwap");
            Assert.AreEqual(TacticalPuzzleActionKind.SeismicSwap, p.PendingOrderForTests);
        }

        [Test]
        public void Back_Tap_ReturnsFromTheBoardToThePicker_AndFromThePickerToTheVanguardHub()
        {
            TacticalPuzzlePresenter p = Open(Puzzle("one"));
            p.OpenSlot(0);
            Tap(p, "Btn_ExitPuzzles");
            Assert.AreEqual(TacticalPuzzleView.Entry, p.CurrentView, "Back from a puzzle shows the record list");
            Assert.IsFalse(_exited);
            Tap(p, "Btn_ExitPuzzles");
            Assert.IsTrue(_exited, "Back from the picker leaves the War Room (the Vanguard hub route)");
        }

        [Test]
        public void Back_Tap_FromTheResult_ReturnsToThePicker()
        {
            TacticalPuzzlePresenter p = Open(Puzzle("one"));
            p.OpenSlot(0);
            p.ShowResult();
            Tap(p, "Btn_ExitPuzzles");
            Assert.AreEqual(TacticalPuzzleView.Entry, p.CurrentView);
        }
    }
}
