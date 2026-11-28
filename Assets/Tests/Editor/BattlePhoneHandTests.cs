using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using MyriadOfDragons.UI.GuidedTutorial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-1988 (P2253, chunk 2b): the phone path of the battle scene. With the force flag on: the column frame, the rail glow, the tray frame, the old reserve-rail art, the two hand dock backgrounds and the tray cradle are inactive or transparent in BOTH phases;
    /// reinforcement cards exist only while a window is open and only for cards in hand; a nine-card hand is a row of five fully visible 126 px cells inside x 324..1002 with the sixth peeking and the rest scrollable. With the flag off those pieces keep today's state.
    /// </summary>
    public sealed class BattlePhoneHandTests
    {
        private const float Tol = 1.5f;
        private static readonly string[] HiddenOnPhone = { "ArenaHandRail", "HandRailGlow", "TrayFrame", "ReserveRailArt", "HandDockRightBackground", "HandAndPlacementPanelBackground", "TrayCradle" };
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratch;

        [SetUp]
        public void SetUp()
        {
            GameBootstrap.ForcePhoneLayoutForTests = false; BattleArenaV3Layout.SetPhone(null); GameBootstrap.ForcePhoneSpellCountForTests = 4;      // P2317c: these tests pin the 4-cell strip; a level-1 player now has 3 slots, so the count is forced, as BattlePhoneSpellCountTests does
            _scratch = Path.Combine(Path.GetTempPath(), "MyriadPhoneHand_" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_scratch);
            SaveSystem.OverrideRootDirectoryForTests(_scratch); SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            GameBootstrap.ForcePhoneLayoutForTests = false; BattleArenaV3Layout.SetPhone(null); GameBootstrap.ForcePhoneSpellCountForTests = 0;
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear(); SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (_scratch != null && Directory.Exists(_scratch)) Directory.Delete(_scratch, true);
        }

        private GameBootstrap Spawn()
        {
            var bootGo = new GameObject("PhoneHandBoot"); _spawned.Add(bootGo);
            GameBootstrap boot = bootGo.AddComponent<GameBootstrap>(); boot.Initialize();
            foreach (string rootName in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject sceneRoot in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) if (sceneRoot.name == rootName && !_spawned.Contains(sceneRoot)) _spawned.Add(sceneRoot);
            GameObject.Find("Canvas").GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            boot.StartApprovedTutorialBattle(); boot.SkipAllCinematicsForTests();
            Relayout();
            return boot;
        }

        private static void Relayout()
        {
            foreach (RectTransform layoutRt in GameObject.Find("Canvas").GetComponentsInChildren<RectTransform>(true).OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length)) LayoutRebuilder.ForceRebuildLayoutImmediate(layoutRt);
        }

        private static void PlaceAllAndStart(GameBootstrap boot)
        {
            BattleController ctl = boot.Battle;
            boot.HandCardPressedForTests(ctl.PlayerState.Hand.First(x => x.Id == "warrior")); boot.LanePressedForTests(Lane.Front);
            boot.HandCardPressedForTests(ctl.PlayerState.Hand.First(x => x.Id == "novice_knight")); boot.LanePressedForTests(Lane.Middle);
            boot.HandCardPressedForTests(ctl.PlayerState.Hand.First(x => x.Id == "goblin_caster")); boot.LanePressedForTests(Lane.Back);
            boot.StartBattleForTests();
            Relayout();
        }

        private static Rect Px(RectTransform target)
        {
            var canvasRt = (RectTransform)GameObject.Find("Canvas").transform;
            var corners = new Vector3[4]; target.GetWorldCorners(corners);
            Vector2[] pts = corners.Select(v => (Vector2)canvasRt.InverseTransformPoint(v)).ToArray();
            Rect cr = canvasRt.rect;
            return Rect.MinMaxRect(pts.Min(v => v.x) - cr.xMin, cr.yMax - pts.Max(v => v.y), pts.Max(v => v.x) - cr.xMin, cr.yMax - pts.Min(v => v.y));
        }

        private static List<Transform> Named(string objectName) => GameObject.Find("Canvas").GetComponentsInChildren<Transform>(true).Where(t => t.name == objectName).ToList();

        /// <summary>Not drawn: inactive in the hierarchy, or a disabled or fully transparent graphic, or a transparent canvas group above it.</summary>
        private static bool NotDrawn(Transform target)
        {
            if (!target.gameObject.activeInHierarchy) return true;
            Graphic graphic = target.GetComponent<Graphic>();
            if (graphic != null && (!graphic.enabled || graphic.color.a <= 0.001f)) return true;
            foreach (CanvasGroup group in target.GetComponentsInParent<CanvasGroup>(false)) if (group.alpha <= 0.001f) return true;
            return false;
        }

        private static void AssertPhoneHidden(string phaseName)
        {
            Assert.IsNotEmpty(Named("ArenaHandRail"), phaseName + ": the column frame must exist to be hidden");
            foreach (string hiddenName in HiddenOnPhone) foreach (Transform found in Named(hiddenName)) Assert.IsTrue(NotDrawn(found), phaseName + ": " + hiddenName + " must not be drawn on the phone");
        }

        [Test]
        public void OnThePhone_TheFramesAndBackgroundsAreNotDrawn_InTheFormationPhase()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap boot = Spawn();
            Assert.IsTrue(boot.PhoneLayoutActiveForTests);
            AssertPhoneHidden("formation");
        }

        [Test]
        public void OnThePhone_TheFramesAndBackgroundsAreNotDrawn_InTheCombatPhase()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap boot = Spawn(); PlaceAllAndStart(boot);
            Assert.AreEqual(BattlePhase.Combat, boot.Battle.Phase);
            AssertPhoneHidden("combat");
        }

        [Test]
        public void WithoutAPhoneLayout_TheColumnFrameAndGlowKeepTodaysState()
        {
            GameBootstrap boot = Spawn();
            Assert.IsFalse(boot.PhoneLayoutActiveForTests);
            Assert.IsTrue(Named("ArenaHandRail").All(t => t.gameObject.activeSelf), "the column frame object stays active");
            Assert.IsTrue(Named("HandRailGlow").All(t => t.gameObject.activeSelf), "the glow object stays active");
            Assert.IsEmpty(Named("PhoneHandViewport"), "no phone hand exists");
            // Today's state, from the code that is the same before and after chunk 2b (GameBootstrap, the arena skin: "B2: the old hand-strip border and cradle"): HandAndPlacementPanelBackground, TrayCradle and HandDockRightBackground are SetActive(false) on Windows; ReserveRailArt is not touched.
            foreach (string offName in new[] { "HandDockRightBackground", "HandAndPlacementPanelBackground", "TrayCradle" })
                foreach (Transform offDock in Named(offName)) Assert.IsFalse(offDock.gameObject.activeSelf, offName + " is switched off by the arena skin on Windows, as before chunk 2b");
            foreach (Transform reserveArt in Named("ReserveRailArt")) Assert.IsTrue(reserveArt.gameObject.activeSelf, "ReserveRailArt keeps the state it is built in");
        }

        [Test]
        public void OnThePhone_ReinforcementCardsExistOnlyWhileAWindowIsOpen_AndOnlyForCardsInHand()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap boot = Spawn(); Card handTemplate = boot.Battle.PlayerState.Hand[0]; PlaceAllAndStart(boot);
            BattleController ctl = boot.Battle;
            Assert.IsFalse(ctl.IsReinforcementWindowOpen, "after the first clash no window is open");
            boot.RefreshAllForTests();
            BattleArenaV3View view = boot.ArenaViewForTests;
            Assert.IsNotNull(view);
            foreach (RectTransform closedCell in view.PhoneReinforceCells) Assert.IsFalse(closedCell.gameObject.activeSelf && closedCell.childCount > 0, "no reinforcement card while the window is closed");
            int guard = 0;
            while (ctl.Phase == BattlePhase.Combat && !ctl.IsReinforcementWindowOpen && guard++ < BattleController.MaxCombatTicks) ctl.AdvanceCombatTick();
            Assume.That(ctl.IsReinforcementWindowOpen && ctl.Phase == BattlePhase.Combat, "the tutorial match reached a reinforcement window");
            while (ctl.PlayerState.Hand.Count > 2) ctl.PlayerState.Hand.RemoveAt(ctl.PlayerState.Hand.Count - 1);
            while (ctl.PlayerState.Hand.Count < 2) ctl.PlayerState.Hand.Add(handTemplate);
            boot.RefreshAllForTests(); Relayout();
            BattleTouchLayout.Layout combatLayout = BattleTouchLayout.Compute(true, 1080f, 420f, true, 4, true);      // the open window: FR's open layout (Speed and Skip omitted, Reinforce1-3 then DONE)
            Rect[] reinforceRects = { combatLayout.Reinforce1, combatLayout.Reinforce2, combatLayout.Reinforce3 };
            for (int cellIndex = 0; cellIndex < 3; cellIndex++)
            {
                RectTransform cell = view.PhoneReinforceCells[cellIndex];
                bool inHand = cellIndex < ctl.PlayerState.Hand.Count;
                Assert.AreEqual(inHand, cell.gameObject.activeSelf && cell.childCount > 0, "cell " + cellIndex + " is drawn exactly when a card is in hand");
                Assert.AreEqual(reinforceRects[cellIndex].xMin, Px(cell).xMin, Tol, "cell " + cellIndex + " x"); Assert.AreEqual(reinforceRects[cellIndex].yMin, Px(cell).yMin, Tol, "cell " + cellIndex + " y");
            }
            ctl.AdvanceCombatTick();
            boot.RefreshAllForTests();
            if (!ctl.IsReinforcementWindowOpen && ctl.Phase == BattlePhase.Combat) foreach (RectTransform shutCell in view.PhoneReinforceCells) Assert.IsFalse(shutCell.gameObject.activeSelf && shutCell.childCount > 0, "the cards are gone when the window closes");
        }

        [Test]
        public void OnThePhone_ANineCardHand_IsAFiveCellRowInsideTheHandRegion_WithTheSixthPeeking_AndTheRestScrollable()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap boot = Spawn();
            PlayerBattleState state = boot.Battle.PlayerState;
            Card template = state.Hand[0];
            while (state.Hand.Count < BattleArenaV3Layout.TrayCount) state.Hand.Add(template);
            boot.RefreshAllForTests(); Relayout();
            BattleArenaV3View view = boot.ArenaViewForTests;
            BattleTouchLayout.Layout formationLayout = BattleTouchLayout.Compute(true, 1080f, 420f, false);
            Rect region = Rect.MinMaxRect(formationLayout.Hand1.xMin, formationLayout.Hand1.yMin, formationLayout.Hand5.xMax, formationLayout.Hand5.yMax);
            Assert.AreEqual(324f, region.xMin, Tol); Assert.AreEqual(1002f, region.xMax, Tol);
            Assert.GreaterOrEqual(view.PhoneHandCells.Count, BattleArenaV3Layout.TrayCount, "a cell for each of the nine cards");
            for (int fullIndex = 0; fullIndex < 5; fullIndex++)
            {
                Rect fullRect = Px(view.PhoneHandCells[fullIndex]);
                Assert.GreaterOrEqual(fullRect.xMin, region.xMin - Tol, "cell " + fullIndex + " left"); Assert.LessOrEqual(fullRect.xMax, region.xMax + Tol, "cell " + fullIndex + " right");
                Assert.AreEqual(126f, fullRect.width, Tol, "cell " + fullIndex + " is 126 px wide");
                Assert.IsTrue(view.PhoneHandCells[fullIndex].childCount > 0, "cell " + fullIndex + " holds a card");
            }
            Rect peek = Px(view.PhoneHandCells[5]);
            Assert.Less(peek.xMin, region.xMax - 30f, "the sixth card starts about 40 px inside the region"); Assert.Greater(peek.xMax, region.xMax, "and runs past it: it is clipped, not complete");
            Rect seventh = Px(view.PhoneHandCells[6]);
            Assert.GreaterOrEqual(seventh.xMin, region.xMax - Tol, "the seventh card is wholly past the region: reached by scrolling");
            Assert.IsTrue(view.PhoneHandScroll.horizontal); Assert.IsFalse(view.PhoneHandScroll.vertical);
            Assert.Greater(view.PhoneHandContent.rect.width, view.PhoneHandViewport.rect.width, "the content is wider than the viewport: a scrollable remainder");
            Assert.IsEmpty(Named("TrayFrame").Where(t => !NotDrawn(t)).ToList(), "no frame behind the row");
        }

        [Test]
        public void OnThePhone_TheTutorialAnchorsFollowThePhoneCells()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap boot = Spawn();
            BattleTouchLayout.Layout formationLayout = BattleTouchLayout.Compute(true, 1080f, 420f, false);
            Rect handAnchor = Px(Named("TutorialAnchor_Hand").First() as RectTransform), energyAnchor = Px(Named("TutorialAnchor_Energy").First() as RectTransform);
            Assert.AreEqual(formationLayout.Hand1.xMin, handAnchor.xMin, Tol); Assert.AreEqual(formationLayout.Hand5.xMax, handAnchor.xMax, Tol); Assert.AreEqual(formationLayout.Hand1.yMin, handAnchor.yMin, Tol);
            Assert.AreEqual(formationLayout.Energy.xMin, energyAnchor.xMin, Tol); Assert.AreEqual(formationLayout.Energy.yMin, energyAnchor.yMin, Tol);
            Assert.IsNotNull(boot);
        }

        // ---- the tutorial controls (AD-67), by state: closed, open, tutorial closed, tutorial open, formation tutorial ----

        private static bool IsStripCell(Rect candidate, BattleTouchLayout.Layout layout)
        {
            if (candidate.width <= 0f || Mathf.Abs(candidate.width - layout.Leave.width) > 0.01f || Mathf.Abs(candidate.y - layout.Leave.y) > 0.01f) return false;
            float pitch = layout.Leave.width + layout.GapUsed, steps = (candidate.x - layout.Leave.x) / pitch;
            return Mathf.Abs(steps - Mathf.Round(steps)) < 0.001f && steps >= 0f;
        }

        private static void AssertNoOverlapBetween(Rect[] rects, string stateName)
        {
            for (int first = 0; first < rects.Length; first++) for (int second = first + 1; second < rects.Length; second++) Assert.IsFalse(rects[first].Overlaps(rects[second]), stateName + ": rects " + first + " and " + second + " overlap");
        }

        [Test]
        public void TheTutorialCombatClosedState_HasContinueOnAStripCell_AndNoSpeedNorSkip()
        {
            BattleTouchLayout.Layout tutorialClosed = BattleTouchLayout.Compute(true, 1080f, 420f, true, 4, false, true);
            Assert.AreEqual(BattleTouchLayout.Mode.TutorialClosed, tutorialClosed.Mode);
            BattleArenaV3Layout.SetPhone(tutorialClosed);
            Rect continueCell = BattleArenaV3Layout.ContinueR(true);
            Assert.AreEqual(tutorialClosed.ContinueCell, continueCell); Assert.IsTrue(IsStripCell(continueCell, tutorialClosed), "CONTINUE is a strip cell");
            Assert.AreEqual(876f, continueCell.x, 0.01f, "AD-67: 4 spells, x 876");
            Assert.AreEqual(0f, tutorialClosed.SpeedPause.width, "Speed/Pause is omitted throughout guided combat"); Assert.AreEqual(0f, tutorialClosed.Skip.width, "Skip is omitted throughout guided combat");
            AssertNoOverlapBetween(tutorialClosed.ActiveRects(), "tutorial closed");
            Assert.IsTrue(tutorialClosed.ActiveRects().Contains(continueCell));
        }

        [Test]
        public void TheTutorialCombatOpenState_HasDoneAfterReinforce3_AsTheOneControl()
        {
            BattleTouchLayout.Layout tutorialOpen = BattleTouchLayout.Compute(true, 1080f, 420f, true, 4, true, true);
            Assert.AreEqual(BattleTouchLayout.Mode.TutorialOpen, tutorialOpen.Mode);
            BattleArenaV3Layout.SetPhone(tutorialOpen);
            Rect doneCell = BattleArenaV3Layout.DoneR;
            Assert.IsTrue(IsStripCell(doneCell, tutorialOpen), "DONE is a strip cell");
            Assert.AreEqual(tutorialOpen.Reinforce3.xMax + tutorialOpen.GapUsed, doneCell.x, 0.01f, "the cell after Reinforce3");
            Assert.AreEqual(876f, tutorialOpen.Reinforce1.x, 0.01f); Assert.AreEqual(1014f, tutorialOpen.Reinforce2.x, 0.01f); Assert.AreEqual(1152f, tutorialOpen.Reinforce3.x, 0.01f); Assert.AreEqual(1290f, doneCell.x, 0.01f, "AD-67: 4 spells, Reinforce at 876 / 1014 / 1152, DONE at 1290");
            Assert.AreEqual(0f, tutorialOpen.ContinueCell.width, "DONE is the Continue: there is no second control"); Assert.AreEqual(0f, tutorialOpen.SpeedPause.width); Assert.AreEqual(0f, tutorialOpen.Skip.width);
            AssertNoOverlapBetween(tutorialOpen.ActiveRects(), "tutorial open");
        }

        [Test]
        public void TheNormalCombatClosedAndOpenStates_HaveNoOverlap_AndOnlyTheOpenStateHasDone()
        {
            BattleTouchLayout.Layout normalClosed = BattleTouchLayout.Compute(true, 1080f, 420f, true, 4), normalOpen = BattleTouchLayout.Compute(true, 1080f, 420f, true, 4, true);
            AssertNoOverlapBetween(normalClosed.ActiveRects(), "closed"); AssertNoOverlapBetween(normalOpen.ActiveRects(), "open");
            Assert.AreEqual(0f, normalClosed.DoneCell.width, "no DONE while the window is closed"); Assert.IsTrue(IsStripCell(normalOpen.DoneCell, normalOpen), "DONE is a strip cell in the open state");
            Assert.AreEqual(0f, normalOpen.SpeedPause.width, "the open window omits Speed"); Assert.AreEqual(0f, normalOpen.Skip.width, "and Skip");
        }

        [Test]
        public void TheFormationTutorial_HasContinueOnTheConfirmCell_AndNoSkipTutorialPlate()
        {
            BattleTouchLayout.Layout formationLayout = BattleTouchLayout.Compute(true, 1080f, 420f, false, 4, false, true);
            BattleArenaV3Layout.SetPhone(formationLayout);
            Assert.AreEqual(formationLayout.Confirm, BattleArenaV3Layout.ContinueR(false), "CONTINUE replaces CONFIRM in its cell");
            Assert.AreEqual(1290f, formationLayout.Confirm.x, 0.01f, "AD-67: x 1290");
            Assert.AreEqual(0f, GuidedTutorialOverlay.SkipRectNow.width, "no SKIP TUTORIAL plate on the phone");
            AssertNoOverlapBetween(formationLayout.ActiveRects(), "formation");
        }

        [Test]
        public void OnWindows_DoneAndContinueKeepTheirRects()
        {
            BattleArenaV3Layout.SetPhone(null);
            Assert.AreEqual(new Rect(1746f, 921f, 126f, 126f), BattleArenaV3Layout.DoneR);
            Rect windowsContinue = BattleArenaV3Layout.ContinueR(true);
            Assert.AreEqual(768f, windowsContinue.xMin, 0.01f); Assert.AreEqual(1152f, windowsContinue.xMax, 0.01f); Assert.AreEqual(918f, windowsContinue.yMin, 0.5f);
            Assert.AreEqual(GuidedTutorialOverlay.ContinueRect, GuidedTutorialOverlay.ContinueRectNow, "the overlay keeps its own plate on Windows");
        }
    }
}
