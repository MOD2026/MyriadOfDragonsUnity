using System;
using System.Collections.Generic;
using MyriadOfDragons.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    public enum TacticalPuzzleView
    {
        Entry,
        Board,
        Result,
    }

    /// <summary>
    /// War-Room Reconstructions screen: the entry list, the playable board, and the result.
    ///
    /// This closes the "nothing was playable" gap - the verifier, the authoring layer and the
    /// session model all existed, and no player could reach any of it.
    ///
    /// IT HOLDS NO RULES. Every legality question goes to <see cref="TacticalPuzzleSession"/>,
    /// which goes to the real verifier. The presenter builds pixels, routes taps and re-renders.
    /// That split is the project's standing rule (MonoBehaviours supply timing only) and it is
    /// also the only way this screen can be tested at all: EditMode runs no Update() and, measured
    /// earlier this session, a GraphicRaycaster resolves nothing without a rendered frame. So every
    /// interaction is a plain method a test can call, and the Buttons merely forward to it.
    ///
    /// NARRATIVE COPY IS NOT INVENTED HERE. It comes from <see cref="TacticalPuzzleCopy"/>, which
    /// carries the locked framing and the deliberately-provisional slot labels.
    ///
    /// ART IS NON-BLOCKING. Sprites are looked up by resource path and every one of them is
    /// optional - a missing sprite falls back to flat colour, exactly like
    /// EmpireBuildingDetailPresenter. Real art drops in later with no second UI pass.
    /// </summary>
    public class TacticalPuzzlePresenter : MonoBehaviour
    {
        public const string CanvasName = "TacticalPuzzleCanvas";

        /// <summary>Owner-approved landscape backdrop (quiet centre, no baked UI). Wired through
        /// CreateFullscreenBackground so a missing load falls back to flat colour visibly.</summary>
        public const string PickerBackdropResourcePath =
            "UI/Backdrops/Underground_Cavern";
        public const string PuzzleBackdropResourcePath =
            "UI/Backdrops/Underground_Cavern";

        /// <summary>Optional art, by role. Backdrop is required for shared chrome; view shells and
        /// tiles remain optional so a missing pack never blanks the screen.</summary>
        private static readonly Dictionary<string, string> ArtResourcePaths = new Dictionary<string, string>
        {
            // Entry no longer full-bleeds the ornate shell (it baked black margins / dead space).
            // Board/result shells stay as featured overlays on the shared landscape backdrop.
            { "board", "UI/UtilityPieces4DV1/WarRoom/WR_Board_Tilted" },
            { "result", "UI/UtilityPieces4DV1/WarRoom/WR_Frame_Brief" },
            { "tile_locked", "UI/UtilityPieces4DV1/WarRoom/WR_Chip_Slot_2" },
            { "tile_available", "UI/UtilityPieces4DV1/WarRoom/WR_Chip_Slot_1" },
            { "tile_completed", "UI/UtilityPieces4DV1/WarRoom/WR_Chip_Slot_3" },
        };

        private GameObject _canvasObj;
        private Transform _viewRoot;
        private Action _onExit;

        private TacticalPuzzleSlate _slate;
        private TacticalPuzzleSession _session;
        private int _activeSlotIndex = -1;
        private int _selectedHandIndex;
        private string _status;
        private string _lastSolvedPuzzleId;

        /// <summary>Which reposition order the player is currently composing, if any.</summary>
        private TacticalPuzzleActionKind? _pendingOrder;

        /// <summary>First unit picked for the pending order, named by its STARTING coordinate.</summary>
        private TacticalPuzzleUnitRef _pendingUnit;

        /// <summary>The next correct order, set by HINT and drawn as a highlight (hand card + lane) until the player acts again.</summary>
        private TacticalPuzzleActionSpec _hint;

        public TacticalPuzzleView CurrentView { get; private set; } = TacticalPuzzleView.Entry;
        public TacticalPuzzleActionSpec HintForTests => _hint;

        // ---- test seams. EditMode cannot tap a Button, so the state a tap would produce is
        // ---- readable and the action a tap would take is callable.
        public GameObject CanvasObjectForTests => _canvasObj;
        public bool HoldsScreenReferencesForTests => _canvasObj != null || _viewRoot != null;
        public TacticalPuzzleSlate SlateForTests => _slate;
        public TacticalPuzzleSession SessionForTests => _session;
        public string LastSolvedPuzzleIdForTests => _lastSolvedPuzzleId;
        public int ActiveSlotIndexForTests => _activeSlotIndex;
        public int SelectedHandIndexForTests => _selectedHandIndex;
        public string StatusForTests => _status;
        public TacticalPuzzleActionKind? PendingOrderForTests => _pendingOrder;
        public TacticalPuzzleUnitRef PendingUnitForTests => _pendingUnit;

        public bool ControlInteractableForTests(string name)
        {
            Button b = FindControl(name);
            return b != null && b.interactable;
        }

        public bool ControlDimmedForTests(string name)
        {
            Button b = FindControl(name);
            return b != null && PresentationControlState.IsDimmed(b.gameObject);
        }

        public bool ControlExistsForTests(string name) => FindControl(name) != null;

        private Button FindControl(string name)
        {
            if (_canvasObj == null) return null;
            foreach (Button b in _canvasObj.GetComponentsInChildren<Button>(true))
                if (b != null && b.name == name) return b;
            return null;
        }

        public void Initialize(IEnumerable<TacticalPuzzleDefinition> puzzles, Action onExit = null)
        {
            _onExit = onExit;
            _slate = new TacticalPuzzleSlate(puzzles);
            // Solved-state now persists (PlayerProfile.tacticalPuzzleRecords). Availability is
            // re-derived from those completions rather than loaded, so the unlock rule stays the
            // single source of truth for old and new saves alike.
            _slate.ApplySavedProgress(MyriadOfDragons.Data.SaveManager.SaveData);
            CurrentView = TacticalPuzzleView.Entry;
            _status = null;
            Build();
            MyriadOfDragons.UI.GuidedTutorial.MetagameCoachMarks.ShowIfFirst(_canvasObj, "war_room");
        }

        // ------------------------------------------------------------------ interactions

        /// <summary>Opens a slot. A locked slot is refused with a reason rather than ignored - a
        /// tap that does nothing at all reads as a broken button.</summary>
        public bool OpenSlot(int index)
        {
            TacticalPuzzleSlot slot = _slate?.SlotAt(index);
            if (slot == null) return false;

            if (slot.State == TacticalPuzzleSlotState.Locked)
            {
                _status = TacticalPuzzleCopy.LockedLine;
                Build();
                return false;
            }

            _activeSlotIndex = index;
            _session = new TacticalPuzzleSession(slot.Definition);
            _selectedHandIndex = 0;
            _pendingOrder = null;
            _pendingUnit = null;
            _status = null;
            CurrentView = TacticalPuzzleView.Board;
            Build();
            ShowWarRoomIntroOnce();      // P2349 (BS P2334): the first puzzle of a profile opens behind a one-screen explanation
            return true;
        }

        // ---- P2349: the one-screen War Room explanation (objective, the pieces, how to win), once per profile ----
        public const string IntroChapterId = "war_room_intro", IntroName = "WarRoomIntro";

        /// <summary>True when this profile has not read the War Room explanation yet. The marker is the profile's existing seenChapters list (no new save field, the same pattern as the tutorial completion).</summary>
        public static bool IntroPending()
        {
            MyriadOfDragons.Save.PlayerProfile profile = MyriadOfDragons.Data.SaveManager.SaveData;
            return profile != null && !profile.HasSeenChapter(IntroChapterId);
        }

        public bool WarRoomIntroVisibleForTests => _canvasObj != null && _canvasObj.transform.Find(IntroName) != null;
        public void DismissWarRoomIntroForTests() => DismissWarRoomIntro();

        private void ShowWarRoomIntroOnce()
        {
            if (_canvasObj == null || !IntroPending() || _canvasObj.transform.Find(IntroName) != null) return;
            var scrim = new GameObject(IntroName, typeof(RectTransform), typeof(Image));
            scrim.transform.SetParent(_canvasObj.transform, false);
            RectTransform scrimRect = (RectTransform)scrim.transform; SetNorm(scrimRect, 0f, 0f, 1f, 1f);
            Image scrimImage = scrim.GetComponent<Image>(); scrimImage.color = new Color(0f, 0f, 0f, 0.78f); scrimImage.raycastTarget = true;      // swallows taps meant for the board below
            var panel = new GameObject("IntroPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(scrim.transform, false);
            SetNorm((RectTransform)panel.transform, 0.18f, 0.16f, 0.82f, 0.86f);
            Image panelImage = panel.GetComponent<Image>(); panelImage.color = GuildKit.PanelFill; panelImage.raycastTarget = false;
            GuildKit.AddRing(panelImage, GuildKit.PanelRing, Color.white);
            Text title = UISharedFoundation.CreateText(panel.transform, "IntroTitle", StringTable.T("tacticalpuzzlepresenter.intro_title", "HOW THE WAR ROOM WORKS"), UITextRole.Title, TextAnchor.MiddleCenter, GuildKit.Gold, true, new Vector2(900f, 60f));
            SetNorm(title.rectTransform, 0.06f, 0.82f, 0.94f, 0.96f); title.resizeTextForBestFit = true; title.resizeTextMinSize = 24; title.resizeTextMaxSize = 40; title.raycastTarget = false;
            string[] lines =
            {
                StringTable.T("tacticalpuzzlepresenter.intro_objective", "THE GOAL: every record shows an objective at the top: survive the clashes, defeat a target, hold a lane or stay under budget. Read it first."),
                StringTable.T("tacticalpuzzlepresenter.intro_pieces", "THE PIECES: pick a unit from the tray, then tap a lane slot to place it. Tap a placed unit to swap or remove it. Each order spends your Orders budget."),
                StringTable.T("tacticalpuzzlepresenter.intro_win", "HOW TO WIN: press PLAY and watch the clashes. Meet the objective to solve the record. If not, RESET and try another formation."),
            };
            for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
            {
                Text line = UISharedFoundation.CreateText(panel.transform, "IntroLine_" + (lineIndex + 1), lines[lineIndex], UITextRole.Body, TextAnchor.MiddleLeft, GuildKit.Ivory, true, new Vector2(900f, 90f));
                line.fontSize = 24; line.horizontalOverflow = HorizontalWrapMode.Wrap; line.verticalOverflow = VerticalWrapMode.Truncate; line.raycastTarget = false;
                line.resizeTextForBestFit = true; line.resizeTextMinSize = 22; line.resizeTextMaxSize = 26;
                float top = 0.78f - lineIndex * 0.22f;
                SetNorm(line.rectTransform, 0.07f, top - 0.19f, 0.93f, top);
            }
            Button gotIt = UISharedFoundation.CreateButton(panel.transform, "Btn_IntroGotIt", StringTable.T("tacticalpuzzlepresenter.intro_got_it", "GOT IT"), new Vector2(320f, 64f), new Color(0.20f, 0.32f, 0.40f), DismissWarRoomIntro);
            SetNorm(gotIt.GetComponent<RectTransform>(), 0.34f, 0.03f, 0.66f, 0.15f);
            HomeV3UiLibrary.ApplyNeutralActionButton(gotIt, gotIt.GetComponent<Image>());
            scrim.transform.SetAsLastSibling();
        }

        private void DismissWarRoomIntro()
        {
            Transform intro = _canvasObj != null ? _canvasObj.transform.Find(IntroName) : null;
            if (intro != null) { if (Application.isPlaying) Destroy(intro.gameObject); else DestroyImmediate(intro.gameObject); }
            MyriadOfDragons.Save.PlayerProfile profile = MyriadOfDragons.Data.SaveManager.SaveData;
            if (profile != null && !profile.HasSeenChapter(IntroChapterId)) { profile.MarkChapterSeen(IntroChapterId); profile.Save(); }
        }

        // Capture-only seam: renders an authored board even when the saved demo slate has
        // already locked that record. Live taps continue through OpenSlot's availability gate.
        public bool OpenSlotForTests(int index)
        {
            TacticalPuzzleSlot slot = _slate?.SlotAt(index);
            if (slot == null || slot.Definition == null) return false;
            _activeSlotIndex = index;
            _session = new TacticalPuzzleSession(slot.Definition);
            _selectedHandIndex = 0;
            _pendingOrder = null;
            _pendingUnit = null;
            _status = null;
            CurrentView = TacticalPuzzleView.Board;
            Build();
            return true;
        }

        public void SelectHandCard(int handIndex)
        {
            // Picking a card is a DEPLOY intent, so it abandons any half-composed reposition -
            // otherwise the next lane tap would complete an order the player had moved on from.
            _selectedHandIndex = handIndex;
            _pendingOrder = null;
            _pendingUnit = null;
            Build();
        }

        /// <summary>Deploys the selected card into a lane. The session decides whether that is
        /// allowed; a refusal leaves the position untouched and explains itself.</summary>
        public TacticalPuzzleIssueOutcome DeploySelectedInto(Lane lane)
        {
            if (_session == null) return TacticalPuzzleIssueOutcome.RejectedIllegal;

            TacticalPuzzleIssueReport report = _session.TryIssue(new TacticalPuzzleActionSpec
            {
                Kind = TacticalPuzzleActionKind.Deploy,
                HandIndex = _selectedHandIndex,
                Lane = lane,
            });

            _status = report.Message;

            if (report.Accepted)
            {
                AudioService.PlayWarRoomClack(UnityEngine.Random.Range(1, 3));
                // Keep the selection pointing at something real: a deploy removes the card from
                // the hand, so the old index would otherwise name a different card or nothing.
                int handSize = _session.Board != null ? _session.Board.PlayerSide.Hand.Count : 0;
                if (_selectedHandIndex >= handSize) _selectedHandIndex = Mathf.Max(0, handSize - 1);

                if (_session.IsFinished) ShowResult();
                else Build();
            }
            else
            {
                Build();
            }

            return report.Outcome;
        }

        // ---- Reposition orders.
        //
        // Windstep and Seismic Swap were reachable by the verifier and the session from the start,
        // and had NO route through the UI - a player could only Deploy. That made two of the three
        // legal actions, and the mode's core verb, unplayable.
        //
        // The flow deliberately mirrors the live battle's RepositionSelectionState: choose the
        // order FIRST, then its unit(s). Overloading a lane tap to sometimes mean "move this unit"
        // would be shorter but would teach an interaction the real battle does not use.

        /// <summary>Begins composing a Windstep. Cancels any half-built order rather than merging
        /// two intents.</summary>
        public void BeginWindstepOrder() => BeginOrder(TacticalPuzzleActionKind.Windstep);

        public void BeginSeismicSwapOrder() => BeginOrder(TacticalPuzzleActionKind.SeismicSwap);

        private void BeginOrder(TacticalPuzzleActionKind kind)
        {
            if (_session == null || _session.IsFinished) return;
            _pendingOrder = kind;
            _pendingUnit = null;
            _status = kind == TacticalPuzzleActionKind.Windstep
                ? StringTable.T("tacticalpuzzlepresenter.select_the_unit_to_reposition_then_i", "Select the unit to reposition, then its destination lane.")
                : StringTable.T("tacticalpuzzlepresenter.select_the_first_unit_then_the_unit", "Select the first unit, then the unit to swap it with.");
            Build();
        }

        public void CancelOrder()
        {
            _pendingOrder = null;
            _pendingUnit = null;
            _status = null;
            Build();
        }

        /// <summary>
        /// Taps a friendly unit. Meaning depends on the pending order: it is the mover for a
        /// Windstep, or one half of a Seismic Swap. With no pending order it does nothing but say
        /// so - a silent no-op reads as a broken tile.
        /// </summary>
        public TacticalPuzzleIssueOutcome? SelectBoardUnit(TacticalPuzzleUnitRef unitRef)
        {
            if (_session == null || unitRef == null) return null;

            if (_pendingOrder == null)
            {
                _status = StringTable.T("tacticalpuzzlepresenter.choose_an_order_first", "Choose an order first.");
                Build();
                return null;
            }

            if (_pendingOrder == TacticalPuzzleActionKind.Windstep)
            {
                _pendingUnit = unitRef;
                _status = StringTable.T("tacticalpuzzlepresenter.now_select_a_destination_lane", "Now select a destination lane.");
                Build();
                return null;
            }

            // Seismic Swap needs two distinct units.
            if (_pendingUnit == null)
            {
                _pendingUnit = unitRef;
                _status = StringTable.T("tacticalpuzzlepresenter.now_select_the_unit_to_swap_with", "Now select the unit to swap with.");
                Build();
                return null;
            }

            if (SameUnit(_pendingUnit, unitRef))
            {
                _status = StringTable.T("tacticalpuzzlepresenter.a_unit_cannot_swap_with_itself", "A unit cannot swap with itself.");
                Build();
                return null;
            }

            return IssueOrder(new TacticalPuzzleActionSpec
            {
                Kind = TacticalPuzzleActionKind.SeismicSwap,
                UnitA = _pendingUnit,
                UnitB = unitRef,
            });
        }

        private static bool SameUnit(TacticalPuzzleUnitRef a, TacticalPuzzleUnitRef b) =>
            a != null && b != null && a.Side == b.Side && a.Lane == b.Lane &&
            a.IndexInLane == b.IndexInLane;

        /// <summary>Routes a lane tap: it completes a pending Windstep, or otherwise deploys the
        /// selected hand card.</summary>
        public TacticalPuzzleIssueOutcome TapLane(Lane lane)
        {
            if (_pendingOrder == TacticalPuzzleActionKind.Windstep && _pendingUnit != null)
            {
                return IssueOrder(new TacticalPuzzleActionSpec
                {
                    Kind = TacticalPuzzleActionKind.Windstep,
                    UnitA = _pendingUnit,
                    Lane = lane,
                });
            }

            return DeploySelectedInto(lane);
        }

        private TacticalPuzzleIssueOutcome IssueOrder(TacticalPuzzleActionSpec spec)
        {
            TacticalPuzzleIssueReport report = _session.TryIssue(spec);
            _status = report.Message;

            // Clear the composed order either way: a refused reposition should not leave a
            // half-armed state the next tap silently completes.
            _pendingOrder = null;
            _pendingUnit = null;

            if (report.Accepted)
            {
                AudioService.PlayWarRoomClack(UnityEngine.Random.Range(1, 3));
                if (_session.IsFinished) ShowResult();
            }
            else Build();

            return report.Outcome;
        }

        public void UndoLastOrder()
        {
            if (_session == null || !_session.Undo()) return;
            _status = null;
            Build();
        }

        public void ResetPosition()
        {
            if (_session == null) return;
            _session.Reset();
            _selectedHandIndex = 0;
            _pendingOrder = null;
            _pendingUnit = null;
            _status = null;
            CurrentView = TacticalPuzzleView.Board;
            Build();
        }

        /// <summary>Ends the attempt and shows the verdict. Recording is the slate's call - only a
        /// solved attempt completes a slot.</summary>
        public void ShowResult()
        {
            if (_session == null) return;
            if (_session.IsSolved && _session.Definition != null)
                _lastSolvedPuzzleId = _session.Definition.PuzzleId;
            _slate?.RecordAttempt(_activeSlotIndex, _session.Current);

            // Only a solved attempt writes anything - WriteProgress no-ops otherwise, so walking
            // away from an unsolved position never touches the save.
            if (_session.IsSolved)
            {
                MyriadOfDragons.Save.PlayerProfile profile = MyriadOfDragons.Data.SaveManager.SaveData;
                if (profile != null)
                {
                    _slate?.WriteProgress(_activeSlotIndex, profile, _session.Current,
                        System.DateTime.UtcNow.ToString("yyyy-MM-dd"));
                    MyriadOfDragons.Data.SaveManager.Save();
                }
            }

            CurrentView = TacticalPuzzleView.Result;
            Build();
        }

        /// <summary>CR-372: set by the Command Circuit, whose trial opens straight on the board: Back (header and Escape) closes the whole puzzle canvas and returns to the circuit instead of showing the one-puzzle record list.</summary>
        public bool BackExitsFromBoard;

        public void BackToEntry()
        {
            if (BackExitsFromBoard && CurrentView != TacticalPuzzleView.Entry) { Exit(); return; }
            CurrentView = TacticalPuzzleView.Entry;
            _session = null;
            _activeSlotIndex = -1;
            _pendingOrder = null;
            _pendingUnit = null;
            _status = null;
            Build();
        }

        public void Exit()
        {
            TeardownUI();
            _onExit?.Invoke();
        }

        // ------------------------------------------------------------------ building

        private void Build()
        {
            BuildScreen();
            ScreenInputGuard.Apply(_canvasObj);
        }

        /// <summary>Android back and Escape follow the same route as the visible header button:
        /// puzzle board/result returns to the record list, and the list returns to Vanguard.</summary>
        private void Update()
        {
            if (!Input.GetKeyDown(KeyCode.Escape)) return;
            if (CurrentView == TacticalPuzzleView.Entry || BackExitsFromBoard) Exit();
            else BackToEntry();
        }

        private void BuildScreen()
        {
            TeardownUI();

            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            canvas.sortingOrder = 45;
            GuildKitSkin.Attach(_canvasObj); // WH-22: Cinzel 22px+, kit-framed panels

            // Shared landscape backdrop first — fills the former black dead margins. Opaque
            // fallback if the sprite fails to load (same CreateFullscreenBackground contract).
            Image backdrop = UISharedFoundation.CreateFullscreenBackground(
                _canvasObj.transform,
                CurrentView == TacticalPuzzleView.Board ? PuzzleBackdropResourcePath : PickerBackdropResourcePath,
                new Color(0.07f, 0.07f, 0.09f, 1f));
            // GUI-155 supplies the complete WarRoom backdrop; do not let the legacy runtime
            // backdrop resolver replace it with the old aerial hall plate.
            backdrop.raycastTarget = false;
            backdrop.preserveAspect = false;
            {   // P2653: COVER scaling (the sprite is narrower than 16:9; preserveAspect left black bars at x 0-375 and 1545-1920): it envelopes the canvas and crops the overflow
                AspectRatioFitter cover = backdrop.gameObject.AddComponent<AspectRatioFitter>(); cover.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                cover.aspectRatio = backdrop.sprite != null && backdrop.sprite.rect.height > 0f ? backdrop.sprite.rect.width / backdrop.sprite.rect.height : 16f / 9f;
            }

            // SoloCircuit pattern: header shell + nav-skinned BACK, then content below.
            RectTransform header = UISharedFoundation.CreateHeaderShell(
                _canvasObj.transform, "TacticalPuzzleHeader", CurrentView == TacticalPuzzleView.Board ? 136f : 110f, null, UIFrozenTokens.ColorHeader);
            if (CurrentView == TacticalPuzzleView.Entry)
            {
                // UX41 has no dark strip behind the picker title; leave the title text and
                // back affordance over the supplied hall plate instead.
                Image headerPlate = header.GetComponent<Image>();
                if (headerPlate != null) headerPlate.enabled = false;
            }
            else if (CurrentView == TacticalPuzzleView.Board)
            {
                Image band = header.GetComponent<Image>();      // UX: the board backdrop carries the puzzle header; no opaque overlay band.
                if (band != null) { band.enabled = false; band.raycastTarget = false; }
            }
            Text title = UISharedFoundation.CreateText(
                header, "Title", TacticalPuzzleCopy.ScreenTitle, UITextRole.Display,
                TextAnchor.MiddleCenter, UIFrozenTokens.ColorTextPrimary, true, new Vector2(900f, 48f));
            title.font = HomeArtBoundLayout.CinzelBold(); // Cinzel, not the default Arial
            title.fontSize = 28;
            title.verticalOverflow = VerticalWrapMode.Overflow;
            SetNorm(title.rectTransform, 0.18f, 0.08f, 0.82f, 0.74f);

            // The one shared Back (48,32 160x96); the header's top-left corner is the canvas corner. In a puzzle view it returns to the
            // records list, from the list it leaves War Room.
            UiBackButton.Create(header,
                CurrentView == TacticalPuzzleView.Entry ? (UnityEngine.Events.UnityAction)Exit : BackToEntry,
                "Btn_ExitPuzzles");

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(Image));
            content.transform.SetParent(_canvasObj.transform, false);
            // Content stays above the backdrop AND its non-raycast atmosphere overlay, below nothing else.
            bool hasAtmosphere = _canvasObj.transform.Find(RuntimeBackdropLibrary.AtmosphereLayerName) != null;
            content.transform.SetSiblingIndex(hasAtmosphere ? 2 : 1);
            Image contentBg = content.GetComponent<Image>();
            contentBg.raycastTarget = false;
            // Semi-transparent grouping (border rule): not a heavy frame, not floating content.
            contentBg.color = new Color(
                UIFrozenTokens.ColorPanel.r, UIFrozenTokens.ColorPanel.g,
                UIFrozenTokens.ColorPanel.b, 0.12f);
            RectTransform contentRect = content.GetComponent<RectTransform>();
            bool boardLayout = CurrentView == TacticalPuzzleView.Board; // UX78: the board view owns the whole canvas (its norms below are canvas norms)
            contentRect.anchorMin = boardLayout ? Vector2.zero : new Vector2(0.04f, 0.04f);
            contentRect.anchorMax = boardLayout ? Vector2.one : new Vector2(0.96f, 0.88f);
            if (boardLayout) contentBg.color = Color.clear;
            contentRect.offsetMin = Vector2.zero;
            contentRect.offsetMax = Vector2.zero;

            // Board/result featured shell art sits inside content (not fullscreen) so the
            // landscape backdrop stays visible around it.
            if (CurrentView != TacticalPuzzleView.Entry && !boardLayout)
            {
                ApplyOptionalArt(contentBg, CurrentView == TacticalPuzzleView.Result ? "result" : "board");
            }

            _viewRoot = content.transform;

            switch (CurrentView)
            {
                case TacticalPuzzleView.Entry: BuildEntryView(); break;
                case TacticalPuzzleView.Board: BuildBoardView(); break;
                case TacticalPuzzleView.Result: BuildResultView(); break;
            }

            BuildStatusLine();
            VanguardHowTo.Attach(_canvasObj.transform, VanguardMode.WarRoom);      // CR-584
        }

        /// <summary>Applies art if it exists. A missing sprite is the EXPECTED case right now and
        /// must never blank the element - the flat colour already set stays.</summary>
        private static void ApplyOptionalArt(Image target, string role)
        {
            if (target == null || !ArtResourcePaths.TryGetValue(role, out string path)) return;
            Sprite art = Resources.Load<Sprite>(path);
            if (art == null) return;
            target.sprite = art;
            target.color = Color.white;
        }

        public static bool HasArtPathForTests(string role) => ArtResourcePaths.ContainsKey(role);

        /// <summary>Test seam: resolves a role to its sprite exactly as the screen does. Lets a
        /// test prove the art actually LOADS, which a reserved-path check cannot.</summary>
        public static Sprite LoadArtForTests(string role) =>
            ArtResourcePaths.TryGetValue(role, out string path) ? Resources.Load<Sprite>(path) : null;

        public static IEnumerable<string> ArtRolesForTests => ArtResourcePaths.Keys;

        private void BuildEntryView()
        {
            BuildWarRoomKitEntryView();
            return;
            /*
            // Title lives in the shared header. Intro stays in content.
            Text intro = UISharedFoundation.CreateText(_viewRoot, "Intro", StringTable.T("tacticalpuzzlepresenter.study_each_record_then_find_the_bett", "Study each record, then find the better command."),
                UITextRole.Body, TextAnchor.UpperCenter, UIFrozenTokens.ColorTextPrimary, true,
                new Vector2(1200f, 90f));
            intro.horizontalOverflow = HorizontalWrapMode.Wrap;
            intro.verticalOverflow = VerticalWrapMode.Truncate;
            // WH-34 intro panel: a kit panel holding the intro line and the three HOW IT WORKS steps (UI_COPY_D113: Battle Reconstruction)
            GameObject introPanel = new GameObject("IntroPanel", typeof(RectTransform), typeof(Image));
            introPanel.transform.SetParent(_viewRoot, false);
            Image introBg = introPanel.GetComponent<Image>();
            introBg.color = GuildKit.PanelFill;
            introBg.raycastTarget = false;
            GuildKit.AddRing(introBg, GuildKit.PanelRing, Color.white);
            SetNorm(introPanel.GetComponent<RectTransform>(), 0.05f, 0.845f, 0.95f, 0.995f);
            introPanel.transform.SetAsFirstSibling();
            intro.alignment = TextAnchor.MiddleCenter;
            intro.font = GuildKit.Bold; intro.color = GuildKit.Gold;
            SetNorm(intro.rectTransform, 0.08f, 0.925f, 0.92f, 0.985f);
            intro.resizeTextForBestFit = true; intro.resizeTextMinSize = 18; intro.resizeTextMaxSize = 26;
            HowItWorksCopy.Entry how = HowItWorksCopy.For(StringTable.T("tacticalpuzzlepresenter.war_room", "WAR ROOM"));
            for (int hi = 0; how != null && hi < how.Steps.Length; hi++)
            {
                Text step = UISharedFoundation.CreateText(_viewRoot, "IntroStep_" + (hi + 1), (hi + 1) + "   " + how.Steps[hi], UITextRole.Body,
                    TextAnchor.MiddleCenter, GuildKit.Ivory, true, new Vector2(520f, 60f));
                step.fontSize = 22;
                step.horizontalOverflow = HorizontalWrapMode.Wrap;
                step.verticalOverflow = VerticalWrapMode.Truncate;
                step.raycastTarget = false;
                SetNorm(step.rectTransform, 0.07f + hi * 0.29f, 0.855f, 0.07f + hi * 0.29f + 0.27f, 0.920f);      // CR-156: a gap between the steps (they touched edge to edge, which the audit counts as an overlap)
                step.resizeTextForBestFit = true; step.resizeTextMinSize = 18; step.resizeTextMaxSize = 22;
            }

            int count = _slate?.Slots.Count ?? 0;
            if (count == 0)
            {
                Text empty = UISharedFoundation.CreateText(_viewRoot, "EmptyState",
                    StringTable.T("tacticalpuzzlepresenter.no_records_have_been_recovered_yet", "NO RECORDS HAVE BEEN RECOVERED YET."), UITextRole.Title, TextAnchor.MiddleCenter,
                    UIFrozenTokens.ColorTextPrimary, true, new Vector2(900f, 40f));
                SetNorm(empty.rectTransform, 0.10f, 0.46f, 0.90f, 0.56f);
            }

            // One concise flow: solved records and the current one, plus ONLY the next sealed record. The rest of the
            // sealed slate collapses to a single line instead of a row of identical locked cards.
            int lastShown = count - 1;
            for (int i = 0; i < count; i++)
            {
                if (_slate.SlotAt(i).State == TacticalPuzzleSlotState.Locked) { lastShown = i; break; }
            }
            int shown = lastShown + 1;
            for (int i = 0; i < shown; i++)
            {
                BuildSlotTile(i, shown);
            }

            int hidden = count - shown;
            if (hidden > 0)
            {
                int solved = 0;
                for (int si = 0; si < count; si++) if (_slate.SlotAt(si).State == TacticalPuzzleSlotState.Completed) solved++;
                GameObject morePlate = new GameObject("SealedSummaryPlate", typeof(RectTransform), typeof(Image));
                morePlate.transform.SetParent(_viewRoot, false);
                Image morePlateImg = morePlate.GetComponent<Image>();
                morePlateImg.color = GuildKit.RowFill; morePlateImg.raycastTarget = false;
                GuildKit.AddRing(morePlateImg, GuildKit.RowRing, GuildKit.RingDim);
                SetNorm(morePlate.GetComponent<RectTransform>(), 0.20f, 0.03f, 0.80f, 0.13f);
                Text more = UISharedFoundation.CreateText(morePlate.transform, "SealedSummary",
                    StringTable.F("tacticalpuzzlepresenter.of", "{0} of {1} records solved. {2} more follow in order.", solved, count, hidden), UITextRole.Body, TextAnchor.MiddleCenter,
                    GuildKit.Ivory, true, new Vector2(900f, 40f));
                more.fontSize = 24;
                more.raycastTarget = false;
                SetNorm(more.rectTransform, 0f, 0f, 1f, 1f);
            }
            */
        }

        private static Sprite LoadWarRoomPiece(string piece)
        {
            string utilityPiece = piece switch
            {
                "Frame_Record_Available" => "WR_Frame_Brief",
                "Frame_Record_Cleared" => "WR_Frame_Brief",
                "Frame_Record_Locked" => "WR_Frame_Brief",
                "Bar_Nodes5" => "WR_Bar_Grey",
                "Board_Tilted" => "WR_Board_Tilted",
                "Token_Unit_Shield" => "WR_Chip_Slot_1",
                "Token_Unit_Violet" => "WR_Chip_Slot_2",
                "Bar_Action_Scroll" => "WR_Order_Button_Normal",
                "Bar_Action_Reset" => "WR_Order_Button_Red",
                "Bar_Action_Confirm" => "WR_Button_Gold_Long",
                "Strip_Solved_Preview" => "WR_Plate_Row_1",
                "Arrow_Move_Both" => "WR_Step_Arrows",
                "Arrow_Move_Up" => "WR_Step_Arrows",
                "Plaque_Lane_Front_Normal" => "WR_Plate_Row_1",
                "Plaque_Lane_Middle_Normal" => "WR_Plate_Row_2",
                "Plaque_Lane_Back_Normal" => "WR_Plate_Row_3",
                "Panel_Objective_Tall" => "WR_Frame_Brief",
                "Tray_Cards4" => "WR_Hand_Tray",
                _ => piece,
            };
            string path = "UI/UtilityPieces4DV1/WarRoom/" + utilityPiece;
            Sprite sprite = Resources.Load<Sprite>(path);
            if (sprite == null) Debug.LogWarning("[WarRoom] Missing sprite at Resources/" + path);
            return sprite;
        }

        private static Image AddWarRoomPiece(Transform parent, string name, string piece,
            float x, float y, float w, float h, bool raycast = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>();
            image.sprite = LoadWarRoomPiece(piece);
            image.preserveAspect = true;
            image.raycastTarget = raycast;
            if (image.sprite == null) image.color = new Color(0.16f, 0.18f, 0.22f, 0.9f);
            SetNorm(go.GetComponent<RectTransform>(), x, y, x + w, y + h);
            return image;
        }

        private void BuildWarRoomKitEntryView()
        {
            if (PlayerPrefs.GetInt("warroom_intro_seen", 0) == 0)
            {
                PlayerPrefs.SetInt("warroom_intro_seen", 1);
                PlayerPrefs.Save();
                Image introPanel = GuildKit.Panel(_viewRoot, "WarRoomIntro", 150f, 116f, 1620f, 192f);
                introPanel.raycastTarget = false;
                Text what = UISharedFoundation.CreateText(introPanel.transform, "IntroWhat",
                    StringTable.T("warroom.intro.what", "War Room rebuilds a recovered battle record."), UITextRole.Body,
                    TextAnchor.MiddleCenter, GuildKit.Ivory, true, new Vector2(1500f, 42f));
                Text how = UISharedFoundation.CreateText(introPanel.transform, "IntroHow",
                    StringTable.T("warroom.intro.how", "Follow the brief, use limited orders, then press COMMIT or PLAY."), UITextRole.Body,
                    TextAnchor.MiddleCenter, GuildKit.Ivory, true, new Vector2(1500f, 54f));
                Text goal = UISharedFoundation.CreateText(introPanel.transform, "IntroGoal",
                    StringTable.T("warroom.intro.goal", "Solve each record to recover it."), UITextRole.Body,
                    TextAnchor.MiddleCenter, GuildKit.Gold, true, new Vector2(1500f, 42f));
                what.fontSize = 22; how.fontSize = 22; goal.fontSize = 22;
                what.resizeTextForBestFit = true; what.resizeTextMinSize = 18; what.resizeTextMaxSize = 22;
                how.resizeTextForBestFit = true; how.resizeTextMinSize = 18; how.resizeTextMaxSize = 22;
                goal.resizeTextForBestFit = true; goal.resizeTextMinSize = 18; goal.resizeTextMaxSize = 22;
                SetNorm(what.rectTransform, 0.04f, 0.67f, 0.96f, 0.91f);
                SetNorm(how.rectTransform, 0.04f, 0.37f, 0.96f, 0.65f);
                SetNorm(goal.rectTransform, 0.04f, 0.09f, 0.96f, 0.35f);
            }
            else
            {
                Image introPlate = GuildKit.Panel(_viewRoot, "WarRoomSubtitlePlate", 360f, 166f, 1200f, 70f);
                introPlate.raycastTarget = false;
                Text intro = UISharedFoundation.CreateText(introPlate.transform, "WarRoomSubtitle",
                    StringTable.T("tacticalpuzzlepresenter.choose_a_recovered_record_and_brief", "Choose a recovered record and brief your formation."), UITextRole.Body,
                    TextAnchor.MiddleCenter, GuildKit.Ivory, true, new Vector2(1100f, 40f));
                intro.fontSize = 22;
                SetNorm(intro.rectTransform, 0f, 0f, 1f, 1f);
            }

            int count = Mathf.Min(5, _slate?.Slots.Count ?? 0);
            const float frameY = 350f;
            const float baseW = 300f, baseH = 300f, gap = 12f;
            float total = baseW * count + gap * Mathf.Max(0, count - 1);
            float leftPx = (1920f - total) * 0.5f;
            for (int i = 0; i < count; i++)
            {
                TacticalPuzzleSlot slot = _slate.SlotAt(i);
                string piece = slot.State == TacticalPuzzleSlotState.Completed
                    ? "Frame_Record_Cleared"
                    : slot.State == TacticalPuzzleSlotState.Available
                        ? "Frame_Record_Available" : "Frame_Record_Locked";
                GameObject card = new GameObject("RecordFrame_" + i,
                    typeof(RectTransform), typeof(Image), typeof(Button));
                card.transform.SetParent(_viewRoot, false);
                Button button = card.GetComponent<Button>();
                button.interactable = slot.State != TacticalPuzzleSlotState.Locked;
                int captured = i;
                button.onClick.AddListener(() => OpenSlot(captured));
                Image frame = card.GetComponent<Image>();
                frame.sprite = LoadWarRoomPiece(piece);
                frame.preserveAspect = true;
                frame.raycastTarget = true;
                float fw = baseW, fh = baseH;
                {   // R4: normalised to the Content rect (1766 x 907 px: anchors 0.04..0.96 x 0.04..0.88), so every card keeps its own column whatever the parent offset
                    RectTransform cr = card.GetComponent<RectTransform>();
                    const float contentW = 1766.4f, contentH = 907.2f;
                    float lx = leftPx + i * (baseW + gap);
                    SetNorm(cr, lx / contentW, 1f - (frameY + fh) / contentH, (lx + fw) / contentW, 1f - frameY / contentH);
                }
                Debug.Log("[WarRoom] RecordFrame_" + i + " rect=" + new Rect(leftPx + i * (baseW + gap), frameY, fw, fh));

                GameObject thumb = new GameObject("PaintedWindow", typeof(RectTransform), typeof(Image));
                thumb.transform.SetParent(card.transform, false);
                Image thumbImage = thumb.GetComponent<Image>();
                thumbImage.sprite = LoadWarRoomPiece("WR_Plate_Row_" + (i % 3 + 1));
                thumbImage.preserveAspect = true;
                thumbImage.raycastTarget = false;
                thumb.transform.SetAsFirstSibling();
                SetNorm(thumb.GetComponent<RectTransform>(), 0.12f, 0.23f, 0.88f, 0.82f);
                GameObject frameOverlay = new GameObject("FrameOverlay", typeof(RectTransform), typeof(Image));
                frameOverlay.transform.SetParent(card.transform, false);
                Image frameOverlayImage = frameOverlay.GetComponent<Image>();
                frameOverlayImage.sprite = frame.sprite;
                frameOverlayImage.preserveAspect = true;
                frameOverlayImage.color = new Color(1f, 1f, 1f, 0.34f);
                frameOverlayImage.raycastTarget = false;
                SetNorm(frameOverlay.GetComponent<RectTransform>(), 0f, 0f, 1f, 1f);

                Text label = UISharedFoundation.CreateText(card.transform, "RecordTitle",
                    slot.Label.ToUpperInvariant(), UITextRole.Title, TextAnchor.MiddleCenter,
                    Color.white, true, new Vector2(240f, 64f));
                label.fontSize = 18; label.resizeTextForBestFit = true; label.resizeTextMinSize = 16; label.resizeTextMaxSize = 18;      // P2653: best-fit with a 16 px floor inside a taller box (it sat on the frame rim and was cut)
                label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate;
                // The record's name belongs to the bottom name plaque, not the painted window.
                SetNorm(label.rectTransform, 0.10f, 0.22f, 0.90f, 0.46f);
                Text number = UISharedFoundation.CreateText(card.transform, "RecordNumber", RomanRecord(i + 1), UITextRole.Title,
                    TextAnchor.MiddleCenter, GuildKit.Gold, true, new Vector2(160f, 54f));
                number.fontSize = 48;
                SetNorm(number.rectTransform, 0.18f, 0.38f, 0.82f, 0.68f);
                Text state = UISharedFoundation.CreateText(card.transform, "RecordState",
                    slot.State == TacticalPuzzleSlotState.Completed ? StringTable.T("tacticalpuzzlepresenter.cleared", "CLEARED") :
                    slot.State == TacticalPuzzleSlotState.Available ? StringTable.T("tacticalpuzzlepresenter.open", "OPEN") : StringTable.T("tacticalpuzzlepresenter.locked", "🔒 LOCKED"),
                    UITextRole.Caption, TextAnchor.MiddleCenter,
                    slot.State == TacticalPuzzleSlotState.Locked ? new Color(0.65f, 0.67f, 0.72f) : GuildKit.Gold,
                    true, new Vector2(220f, 34f));
                state.fontSize = 18;
                // State is a second line inside that plaque; locked/open never sits on the rim.
                SetNorm(state.rectTransform, 0.10f, 0.76f, 0.90f, 0.94f);
            }

            Image progressBar = AddWarRoomPiece(_viewRoot, "RecordProgress", "Bar_Nodes5", 0f, 0f, 1f, 1f);
            PlacePx(progressBar.rectTransform, (1766f - 560f) * 0.5f, 700f, 560f, 28f);      // R4: centred under the cards, inside the panel
            progressBar.type = Image.Type.Filled;
            progressBar.fillMethod = Image.FillMethod.Horizontal;
            progressBar.fillAmount = count > 0 ? Mathf.Clamp01((_slate?.CompletedCount ?? 0) / (float)count) : 0f;
            Text progress = UISharedFoundation.CreateText(_viewRoot, "RecordProgressLabel",
                StringTable.F("tacticalpuzzlepresenter.records_recovered", "{0} / {1} RECORDS RECOVERED", (_slate?.CompletedCount ?? 0), count),
                UITextRole.Caption, TextAnchor.MiddleCenter, GuildKit.Ivory, true, new Vector2(700f, 30f));
            progress.fontSize = 18;
            PlacePx(progress.rectTransform, (1766f - 560f) * 0.5f, 700f, 560f, 28f);
        }

        private static string RomanRecord(int value)
        {
            return value == 1 ? "I" : value == 2 ? "II" : value == 3 ? "III" : value == 4 ? "IV" : "V";
        }

        private void BuildSlotTile(int index, int count)
        {
            TacticalPuzzleSlot slot = _slate.SlotAt(index);

            // A locked record is a STATE, not an action: it is a dimmed, inert tile with no Button and no raycast. (It used to
            // carry a Button whose image took no raycast, so it rendered as a control that could not be tapped.) OpenSlot still
            // refuses a locked index with a reason for any programmatic open.
            bool locked = slot.State == TacticalPuzzleSlotState.Locked;
            GameObject tile = new GameObject("Slot_" + index, typeof(RectTransform), typeof(Image));
            if (!locked) tile.AddComponent<Button>();
            tile.transform.SetParent(_viewRoot, false);

            Image img = tile.GetComponent<Image>();
            img.color = slot.State switch
            {
                TacticalPuzzleSlotState.Completed => new Color(0.16f, 0.36f, 0.26f, 0.92f),
                TacticalPuzzleSlotState.Available => new Color(0.22f, 0.24f, 0.30f, 0.92f),
                _ => new Color(0.46f, 0.45f, 0.50f, 1f),      // CR-633: a sealed record is a lighter grey-blue tint of its art (it was near black)
            };
            ApplyOptionalArt(img, slot.State switch
            {
                TacticalPuzzleSlotState.Completed => "tile_completed",
                TacticalPuzzleSlotState.Available => "tile_available",
                _ => "tile_locked",
            });

            int captured = index;
            if (!locked) tile.GetComponent<Button>().onClick.AddListener(() => OpenSlot(captured));
            // A locked slot must not look live: dimmed, and (being a state) inert - no Button, no raycast. The current record is
            // the one primary action.
            PresentationControlState.SetDimmed(tile, locked);
            if (locked) { img.raycastTarget = false; CanvasGroup lockedGroup = tile.GetComponent<CanvasGroup>(); if (lockedGroup != null) lockedGroup.alpha = 0.85f; }      // CR-633: still "dimmed" (below 1), but the title and LOCKED text no longer fade to half

            // Compact tiles (max 0.22 of the width each), centred as a group.
            // The record frames use the room: about 1.4x the old size (width 0.308 each, height 0.67 of the content area), centred.
            float span = Mathf.Min(0.308f, 0.88f / Mathf.Max(1, count));
            float left = 0.5f - span * count * 0.5f + span * index;
            SetNorm(tile.GetComponent<RectTransform>(), left + 0.005f, 0.165f, left + span - 0.005f, 0.835f);

            // NOT restored (CR-UI-SWEEP-RECON-002): ApplyFramedPanel(img, ...) overwrites `img`'s
            // sprite with a generic panel sprite - MEASURED to break
            // TacticalPuzzlePresenterTests.SlotTiles_RenderThePerStateArt, which asserts `img`
            // carries the real per-state art (tactical_puzzle_tile_available_v1_rgba) and instead
            // found ui_content_panel_v1. This removal was a real, necessary fix, not scrim
            // cleanup; restoring it (with or without the paired scrim) regresses real per-state
            // art rendering. Lane B's own escape clause applies; stays removed.

            Text label = UISharedFoundation.CreateText(tile.transform, "Label", slot.Label,
                UITextRole.Title, TextAnchor.UpperCenter, Color.white, true,
                new Vector2(260f, 60f));
            label.fontSize = 22;
            label.fontStyle = FontStyle.Bold;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true; label.resizeTextMinSize = 18; label.resizeTextMaxSize = 22; // one fixed rect, shrunk to fit (WH-47)
            label.alignment = TextAnchor.MiddleCenter;
            SetNorm(label.rectTransform, 0.14f, 0.44f, 0.86f, 0.66f); // inside the frame body, clear of the crest band and of the status plate

            string stateLine = slot.State switch
            {
                TacticalPuzzleSlotState.Completed => TacticalPuzzleCopy.SolvedLine,
                TacticalPuzzleSlotState.Available => StringTable.T("tacticalpuzzlepresenter.open", "OPEN"),
                _ => StringTable.T("tacticalpuzzlepresenter.locked", "LOCKED"),
            };
            // WH-39 C5: the status sits INSIDE the frame's lower plate; OPEN is a real plate button into the record.
            GameObject plate = new GameObject("StatusPlate", typeof(RectTransform), typeof(Image));
            plate.transform.SetParent(tile.transform, false);
            Image plateImg = plate.GetComponent<Image>();
            // WH-47: a painted plate (GUILD_V1 green for OPEN, blue otherwise, greyed when sealed), never a flat dark box
            if (!GuildKit.StylePlate(plateImg, slot.State == TacticalPuzzleSlotState.Available, slot.State != TacticalPuzzleSlotState.Locked))
            {
                plateImg.color = GuildKit.RowFill;
                GuildKit.AddRing(plateImg, GuildKit.RowRing, GuildKit.RingDim);
            }
            plateImg.raycastTarget = !locked && slot.State == TacticalPuzzleSlotState.Available;
            SetNorm(plate.GetComponent<RectTransform>(), 0.14f, 0.07f, 0.86f, 0.23f);
            if (plateImg.raycastTarget)
            {
                int plateIndex = index;
                plate.AddComponent<Button>().onClick.AddListener(() => OpenSlot(plateIndex));
            }
            Text state = UISharedFoundation.CreateText(plate.transform, "State", stateLine,
                UITextRole.Caption, TextAnchor.MiddleCenter, GuildKit.Ivory, true,
                new Vector2(260f, 70f));
            state.fontSize = 22;
            state.fontStyle = FontStyle.Bold;
            state.horizontalOverflow = HorizontalWrapMode.Wrap;
            state.verticalOverflow = VerticalWrapMode.Truncate;
            state.resizeTextForBestFit = true; state.resizeTextMinSize = 18; state.resizeTextMaxSize = 22;
            state.raycastTarget = false;
            SetNorm(state.rectTransform, 0.08f, 0.1f, 0.92f, 0.9f); // fully inside the plate (its sliced border stays clear)

            if (slot.BestResult != null)
            {
                Text best = UISharedFoundation.CreateText(tile.transform, "Best",
                    StringTable.F("tacticalpuzzlepresenter.best", "Best: {0} orders", slot.BestResult.ActionsUsed), UITextRole.Caption,
                    TextAnchor.MiddleCenter, new Color(0.7f, 0.85f, 0.68f), true, new Vector2(260f, 30f));
                SetNorm(best.rectTransform, 0.14f, 0.26f, 0.86f, 0.40f);
            }
        }

        private void BuildBoardView()
        {
            BuildWarRoomKitBoardView();
            return;
            /*
            TacticalPuzzleSlot slot = _slate?.SlotAt(_activeSlotIndex);

            // UX78 chrome: the central board, the objective panel and the controls column on the right, the reinforcement tray below the board
            GuildKit.Panel(_viewRoot, "BoardPanel", 150f, 150f, 1290f, 610f);
            GuildKit.Panel(_viewRoot, "ObjectivePanel", 1488f, 130f, 403f, 410f);
            GuildKit.Panel(_viewRoot, "ControlsPanel", 1488f, 552f, 403f, 496f);
            GuildKit.Panel(_viewRoot, "TrayPanel", 154f, 790f, 902f, 230f);

            Text title = UISharedFoundation.CreateText(_viewRoot, "BoardTitle",
                slot != null ? slot.Label.ToUpperInvariant() : TacticalPuzzleCopy.ScreenTitle,
                UITextRole.Title, TextAnchor.MiddleLeft, UIFrozenTokens.ColorTextPrimary, true,
                new Vector2(700f, 44f));
            title.font = GuildKit.Bold; title.color = GuildKit.Gold;
            SetNorm(title.rectTransform, 0.085f, 0.820f, 0.560f, 0.865f);

            string brief = _session?.Definition?.Brief;
            Text objective = UISharedFoundation.CreateText(_viewRoot, "Objective",
                string.IsNullOrWhiteSpace(brief) ? DescribeObjective() : brief, UITextRole.Body, TextAnchor.MiddleLeft,
                UIFrozenTokens.ColorTextPrimary, true, new Vector2(900f, 34f));
            objective.alignment = TextAnchor.UpperLeft; objective.horizontalOverflow = HorizontalWrapMode.Wrap; objective.verticalOverflow = VerticalWrapMode.Overflow;
            SetNorm(objective.rectTransform, 0.785f, 0.60f, 0.975f, 0.84f);

            Text budget = UISharedFoundation.CreateText(_viewRoot, "Budget", DescribeBudget(),
                UITextRole.Caption, TextAnchor.MiddleRight, new Color(0.95f, 0.86f, 0.55f), true,
                new Vector2(400f, 34f));
            budget.alignment = TextAnchor.MiddleLeft; budget.horizontalOverflow = HorizontalWrapMode.Wrap;
            SetNorm(budget.rectTransform, 0.785f, 0.52f, 0.975f, 0.60f);

            BuildLaneRow("Enemy", TacticalPuzzleSide.Enemy, 0.595f, 0.815f, interactive: false);
            BuildLaneRow("Player", TacticalPuzzleSide.Player, 0.318f, 0.565f, interactive: true);

            BuildHandRow();

            Button wind = UISharedFoundation.CreateButton(_viewRoot, "Btn_Windstep", StringTable.T("tacticalpuzzlepresenter.order_windstep", "ORDER: WINDSTEP"),
                new Vector2(220f, 52f), new Color(0.20f, 0.32f, 0.40f), BeginWindstepOrder);
            SetNorm(wind.GetComponent<RectTransform>(), 0.785f, 0.395f, 0.975f, 0.460f);
            HomeV3UiLibrary.ApplyNeutralActionButton(wind, wind.GetComponent<Image>());
            bool finished = _session == null || _session.IsFinished;
            bool hasOrders = _session != null && _session.AcceptedActions.Count > 0;
            PresentationControlState.Apply(wind, !finished);

            Button swap = UISharedFoundation.CreateButton(_viewRoot, "Btn_SeismicSwap", StringTable.T("tacticalpuzzlepresenter.order_swap", "ORDER: SWAP"),
                new Vector2(200f, 52f), new Color(0.32f, 0.26f, 0.40f), BeginSeismicSwapOrder);
            SetNorm(swap.GetComponent<RectTransform>(), 0.785f, 0.325f, 0.975f, 0.390f);
            HomeV3UiLibrary.ApplyNeutralActionButton(swap, swap.GetComponent<Image>());
            PresentationControlState.Apply(swap, !finished);

            if (_pendingOrder != null)
            {
                Button cancel = UISharedFoundation.CreateButton(_viewRoot, "Btn_CancelOrder", StringTable.T("tacticalpuzzlepresenter.cancel_order", "CANCEL ORDER"),
                    new Vector2(200f, 52f), new Color(0.34f, 0.22f, 0.20f), CancelOrder);
                SetNorm(cancel.GetComponent<RectTransform>(), 0.785f, 0.255f, 0.975f, 0.320f);
                HomeV3UiLibrary.ApplyNeutralActionButton(cancel, cancel.GetComponent<Image>());
            }

            Button undo = UISharedFoundation.CreateButton(_viewRoot, "Btn_Undo", StringTable.T("tacticalpuzzlepresenter.take_back", "TAKE BACK"),
                new Vector2(200f, 52f), new Color(0.26f, 0.24f, 0.20f), UndoLastOrder);
            SetNorm(undo.GetComponent<RectTransform>(), 0.785f, 0.185f, 0.975f, 0.250f);
            HomeV3UiLibrary.ApplyNeutralActionButton(undo, undo.GetComponent<Image>());
            PresentationControlState.Apply(undo, hasOrders);

            Button reset = UISharedFoundation.CreateButton(_viewRoot, "Btn_Reset", StringTable.T("tacticalpuzzlepresenter.reset_position", "RESET POSITION"),
                new Vector2(220f, 52f), new Color(0.30f, 0.20f, 0.18f), ResetPosition);
            SetNorm(reset.GetComponent<RectTransform>(), 0.785f, 0.115f, 0.975f, 0.180f);
            HomeV3UiLibrary.ApplyNeutralActionButton(reset, reset.GetComponent<Image>());
            PresentationControlState.Apply(reset, hasOrders);

            // ONE primary CTA on the board: COMMIT.
            Button commit = UISharedFoundation.CreateButton(_viewRoot, "Btn_Commit", StringTable.T("tacticalpuzzlepresenter.commit", "COMMIT"),
                new Vector2(200f, 52f), new Color(0.16f, 0.42f, 0.28f), ShowResult);
            SetNorm(commit.GetComponent<RectTransform>(), 0.785f, 0.040f, 0.975f, 0.105f);
            HomeV3UiLibrary.ApplyPrimaryActionButton(commit, commit.GetComponent<Image>());
            // The second in-view BACK is removed: the header's shared Back (Btn_ExitPuzzles) already returns to the records list here.
            */
        }

        // CR-225: the slate's inner area in canvas fractions (x 215-1355, y 190-700 of 1920x1080; y from the bottom), three equal rows
        private const float SlateX = 140f / 1920f, SlateW = 1140f / 1920f, SlateBottom = 1f - 700f / 1080f, SlateRowH = (510f / 1080f) / 3f;

        private void BuildWarRoomKitBoardView()
        {
            // UX78: use the measured tilted board as one piece. The old three flat
            // strips were only a fallback and made the puzzle read as a list.
            const float boardX = 215f, boardY = 170f, boardW = 1140f, boardH = 545f;
            Image board = AddWarRoomPiece(_viewRoot, "BoardTilted", "Board_Tilted", 0f, 0f, 1f, 1f);
            PlacePx(board.rectTransform, boardX, boardY, boardW, boardH);
            board.preserveAspect = true;

            // P2681: the units on the board draw INSIDE the nine slot frames of the tilted board (rows FRONT / MIDDLE / BACK from the top, three slots each), from the session's real lanes; the hand stays in the tray.
            // The centres are measured on the 1920 x 1080 canvas from the Board_Tilted art at its placement above.
            float[][] slotCx = { new[] { 580f, 828f, 1090f }, new[] { 535f, 792f, 1060f }, new[] { 489f, 754f, 1030f } };
            float[] slotCy = { 304f, 418f, 537f };
            Lane[] laneRows = { Lane.Front, Lane.Middle, Lane.Back };
            for (int row = 0; row < 3; row++)
            {
                if (_session?.Board?.PlayerSide?.Lanes == null || !_session.Board.PlayerSide.Lanes.TryGetValue(laneRows[row], out LaneState ls)) continue;
                int used = 0;
                foreach (BattleCardInstance unit in ls.Cards)
                {
                    if (unit?.Definition == null) continue;
                    int weight = Mathf.Max(1, unit.Definition.SlotWeight), first = used, last = Mathf.Min(2, used + weight - 1);
                    used += weight;
                    if (first > 2) break;
                    Sprite figure = CardFaceArt.FigureSprite(unit.Definition.Id);
                    if (figure == null) continue;
                    float cx = (slotCx[row][first] + slotCx[row][last]) * 0.5f, cy = slotCy[row];
                    GameObject figureGo = new GameObject("UnitArt_" + laneRows[row] + "_" + first, typeof(RectTransform), typeof(Image));
                    figureGo.transform.SetParent(_viewRoot, false);
                    Image figureImage = figureGo.GetComponent<Image>(); figureImage.sprite = figure; figureImage.preserveAspect = true; figureImage.raycastTarget = false;
                    PlacePx(figureImage.rectTransform, cx - 52f, cy - 62f, 104f, 112f);      // the figure stands inside its frame (about 92 px tall)
                }
            }
            BuildObjectivePanel();
            string[] laneNames = { "FRONT", "MIDDLE", "BACK" };
            Color[] laneTint = { new Color(0.18f, 0.62f, 0.30f, 0.25f), new Color(0.42f, 0.48f, 0.56f, 0.25f), new Color(0.47f, 0.22f, 0.62f, 0.25f) };
            for (int i = 0; i < 3; i++)
            {
                Rect lane = i == 0 ? new Rect(.0803f, .1134f, .7639f, .2765f) : i == 1 ? new Rect(.082f, .2965f, .798f, .3107f) : new Rect(.0841f, .5043f, .8187f, .3146f);
                Image tint = AddWarRoomPiece(_viewRoot, "LaneTint_" + i, "Token_Unit_Violet", 0f, 0f, 1f, 1f);
                PlacePx(tint.rectTransform, boardX + lane.x * boardW, boardY + lane.y * boardH, lane.width * boardW, lane.height * boardH);
                tint.color = laneTint[i]; tint.raycastTarget = false; tint.gameObject.SetActive(false);      // P2657: the translucent ghost hexagons over the board are gone (they were art, not game state)
                Text label = UISharedFoundation.CreateText(_viewRoot, "LaneName_" + laneNames[i], laneNames[i], UITextRole.Caption, TextAnchor.MiddleLeft, Color.white, true, new Vector2(150f, 32f));
                label.fontSize = 22; label.raycastTarget = false; label.alignment = TextAnchor.MiddleCenter;
                {   // P2593: the label sits ON its lane plaque (same row, same x), not beside the board
                    float plaqueYb = SlateBottom + (2 - i) * SlateRowH + (SlateRowH - 0.0627f) * 0.5f;
                    PlacePx(label.rectTransform, SlateX * 1920f, (1f - plaqueYb - 0.0627f) * 1080f, 0.075f * 1920f, 0.0627f * 1080f);
                }
            }
            Image hintPlate = AddWarRoomPiece(_viewRoot, "ActionKit", "Bar_Action_Scroll", 0.775f, 0.50f, 0.20f, 0.055f);
            Image resetPlate = AddWarRoomPiece(_viewRoot, "ResetKit", "Bar_Action_Reset", 0.775f, 0.565f, 0.20f, 0.055f);
            Image completePlate = AddWarRoomPiece(_viewRoot, "PlayPlate", "Bar_Action_Confirm", 0.775f, 0.63f, 0.20f, 0.055f);
            PlacePx(completePlate.rectTransform, 1575f, 578f, 220f, 60f);
            PlacePx(resetPlate.rectTransform, 1575f, 662f, 220f, 60f);
            PlacePx(hintPlate.rectTransform, 1575f, 746f, 220f, 60f);
            completePlate.preserveAspect = false; resetPlate.preserveAspect = false; hintPlate.preserveAspect = false;      // the three plates fill their 220 x 60 so the labels sit on them
            Image solvedPreview = AddWarRoomPiece(_viewRoot, "SolvedPreviewKit", "Strip_Solved_Preview", 0f, 0f, 1f, 1f);
            PlacePx(solvedPreview.rectTransform, 1575f, 830f, 220f, 100f); solvedPreview.gameObject.SetActive(false);      // an empty preview strip: hidden until it has content
            // P2657: the stray diamond chains (MoveArrow / MoveArrowUp) were decoration, not game state: removed
            AddWarRoomPiece(_viewRoot, "LanePlaqueFront", "Plaque_Lane_Front_Normal", SlateX, SlateBottom + 2f * SlateRowH + (SlateRowH - 0.0627f) * 0.5f, 0.075f, 0.0627f);
            AddWarRoomPiece(_viewRoot, "LanePlaqueMiddle", "Plaque_Lane_Middle_Normal", SlateX, SlateBottom + 1f * SlateRowH + (SlateRowH - 0.0627f) * 0.5f, 0.075f, 0.0627f);
            AddWarRoomPiece(_viewRoot, "LanePlaqueBack", "Plaque_Lane_Back_Normal", SlateX, SlateBottom + 0f * SlateRowH + (SlateRowH - 0.0627f) * 0.5f, 0.075f, 0.0627f);
            foreach (string ln in laneNames) { Transform lt = _viewRoot.Find("LaneName_" + ln); if (lt != null) lt.SetAsLastSibling(); }      // above the plaques
            BuildUnitTray();
            AddPlateLabel(hintPlate, StringTable.T("tacticalpuzzlepresenter.hint", "HINT"));
            AddPlateLabel(resetPlate, StringTable.T("tacticalpuzzlepresenter.reset", "RESET"));
            var playHit = new GameObject("Btn_Play", typeof(RectTransform), typeof(Image)); playHit.transform.SetParent(completePlate.transform, false); UISharedFoundation.StretchFull((RectTransform)playHit.transform);      // P2657: the tap target is a child (the plate itself was being moved off its slot once it carried a Button)
            Image playHitImg = playHit.GetComponent<Image>(); playHitImg.color = new Color(1f, 1f, 1f, 0f); playHitImg.raycastTarget = true;
            Button play = playHit.AddComponent<Button>();
            play.targetGraphic = playHitImg;
            play.transition = Selectable.Transition.None;
            play.onClick.AddListener(ShowResult);
            AddPlateLabel(completePlate, StringTable.T("tacticalpuzzlepresenter.play", "PLAY"));
            PlacePx(completePlate.rectTransform, 1575f, 578f, 220f, 60f);      // P2657: PLAY stays in the right column, clear of the board edge
        }

        private const string WarRoomFields = "UI/plate_text_fields_warroom3dv1";
        private static readonly Color ObjIvory = new Color(0.93f, 0.90f, 0.80f, 1f);

        /// <summary>CR-225: Panel_Objective_Tall at its native aspect (500x571 px at 1353,150), every text and picture inside the window the kit json measures for it.</summary>
        private void BuildObjectivePanel()
        {
            // P2662: ONE framed plate holds the title and all four rows at equal spacing (the kit art frame was shorter than its row windows, so the list split across two frames)
            const float px = 1490f, py = 60f, pw = 390f, ph = 318f;
            Color gold = new Color(0.85f, 0.68f, 0.32f, 1f);
            void Box(string name, float x, float y, float w, float h, Color c) { var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(_viewRoot, false); PlacePx((RectTransform)go.transform, x, y, w, h); Image im = go.GetComponent<Image>(); im.color = c; im.raycastTarget = false; }
            Box("ObjectiveKit", px, py, pw, ph, gold);
            Box("ObjectiveGapEdge", px + 3f, py + 3f, pw - 6f, ph - 6f, new Color(0.05f, 0.08f, 0.12f, 1f));
            Box("ObjectiveInnerEdge", px + 6f, py + 6f, pw - 12f, ph - 12f, new Color(gold.r, gold.g, gold.b, 0.65f));
            Box("ObjectiveBack", px + 8f, py + 8f, pw - 16f, ph - 16f, new Color(0.05f, 0.11f, 0.15f, 0.98f));
            TacticalPuzzleSlot activeSlot = _slate?.SlotAt(_activeSlotIndex);      // P2681: the name the list shows for this puzzle, not a fixed "Hold the Gate"
            string puzzleName = activeSlot != null ? activeSlot.Label.ToUpperInvariant() : (_session?.Definition != null ? _session.Definition.DisplayName : TacticalPuzzleCopy.ScreenTitle);
            Text objTitle = ObjText("ObjectiveTitle", puzzleName, new Rect(px + 16f, py + 18f, pw - 32f, 44f), 30, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.7f));
            objTitle.resizeTextForBestFit = false; objTitle.fontSize = 30;
            Box("ObjectiveTitleRule", px + 30f, py + 68f, pw - 60f, 2f, new Color(gold.r, gold.g, gold.b, 0.8f));
            // P2681: the rows are the real board: slots used per lane, and the objective (ticked only when the puzzle is solved)
            string LaneRow(string name, Lane lane) { int used = 0; if (_session?.Board?.PlayerSide?.Lanes != null && _session.Board.PlayerSide.Lanes.TryGetValue(lane, out LaneState ls)) used = ls.SlotsUsed; return name + "  " + used + " / " + LaneState.MaxSlots; }
            string objectiveLine = DescribeObjective();
            string[] rows = { LaneRow(StringTable.T("tacticalpuzzlepresenter.lane_front", "Front"), Lane.Front), LaneRow(StringTable.T("tacticalpuzzlepresenter.lane_middle", "Middle"), Lane.Middle), LaneRow(StringTable.T("tacticalpuzzlepresenter.lane_back", "Back"), Lane.Back), objectiveLine };
            bool solvedNow = _session != null && _session.IsSolved;
            const float rowH = 46f, rowPitch = 56f, rowTop = py + 84f;
            for (int i = 0; i < 4; i++)
            {
                float ry = rowTop + i * rowPitch;
                Box("ObjectiveRowPlate_" + (i + 1), px + 22f, ry, pw - 44f, rowH, new Color(0.03f, 0.07f, 0.10f, 0.95f));
                Text row = ObjText("ObjectiveRow_" + (i + 1), rows[i], new Rect(px + 36f, ry, i == 3 ? pw - 60f : pw - 110f, rowH), i == 3 ? 20 : 22, TextAnchor.MiddleLeft, ObjIvory);
                ClipWithEllipsis(row, i == 3 ? pw - 60f : pw - 110f);
                Text tick = ObjText("ObjectiveTick_" + (i + 1), i == 3 && solvedNow ? "✓" : string.Empty, new Rect(px + pw - 70f, ry, 36f, rowH), 24, TextAnchor.MiddleCenter, new Color(0.35f, 0.78f, 0.42f, 1f));
                tick.font = MyriadOfDragons.UI.BodyFont.Regular();
            }
            var statusBack = new GameObject("ObjectiveStatusPlate", typeof(RectTransform), typeof(Image));
            statusBack.transform.SetParent(_viewRoot, false);
            PlacePx((RectTransform)statusBack.transform, 1575f, 518f, 220f, 36f);      // P2593: above PLAY, below the panel
            Image sbi = statusBack.GetComponent<Image>(); sbi.color = new Color(0.04f, 0.05f, 0.08f, 0.92f); sbi.raycastTarget = false;
            ObjText("ObjectiveStatus", StringTable.T("tacticalpuzzlepresenter.status_ready", "STATUS: READY"), new Rect(1575f, 518f, 220f, 36f), 20, TextAnchor.MiddleCenter, ObjIvory);
        }

        private Text ObjText(string name, string text, Rect px, int size, TextAnchor anchor, Color color)
        {
            Text t = Guild3D.Label(_viewRoot, name, text, px.x, px.y, px.width, px.height, size, color, true, anchor);
            t.resizeTextForBestFit = false; t.fontSize = size;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// <summary>One line, clipped to <paramref name="maxW"/> with an ellipsis (legacy Text has none).</summary>
        private static void ClipWithEllipsis(Text t, float maxW)
        {
            string full = t.text;
            var gen = new TextGenerator();
            var settings = t.GetGenerationSettings(new Vector2(10000f, t.rectTransform.rect.height > 0f ? t.rectTransform.rect.height : 40f));
            if (gen.GetPreferredWidth(full, settings) / t.pixelsPerUnit <= maxW) return;
            for (int n = full.Length - 1; n > 0; n--)
            {
                string cut = full.Substring(0, n).TrimEnd() + "...";
                if (gen.GetPreferredWidth(cut, settings) / t.pixelsPerUnit <= maxW) { t.text = cut; return; }
            }
        }

        private static void PlacePx(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
        }

        private static void AddPlateLabel(Image plate, string label)
        {
            if (plate == null) return;
            Text text = UISharedFoundation.CreateText(plate.transform, "PlateLabel", label,
                UITextRole.Caption, TextAnchor.MiddleCenter, Color.white, true, new Vector2(220f, 40f));
            text.fontSize = 26; text.fontStyle = FontStyle.Bold; text.color = new Color(1f, 0.96f, 0.82f, 1f); UISharedFoundation.ApplyTextShadow(text);      // P2657: cream with a shadow (dark on gold was faint)
            text.rectTransform.anchorMin = new Vector2(0.08f, 0.10f);
            text.rectTransform.anchorMax = new Vector2(0.92f, 0.90f);      // P2653: centred on the plate (the 0.28 inset pushed PLAY / RESET / HINT off-centre)
            text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
        }

        private void AddLanePlaque(string label, float x, float y)
        {
            Text plaque = UISharedFoundation.CreateText(_viewRoot, "LanePlaque_" + label,
                label, UITextRole.Caption, TextAnchor.MiddleCenter, GuildKit.Ivory, true, new Vector2(150f, 34f));
            plaque.fontSize = 18;
            SetNorm(plaque.rectTransform, x, y, x + 0.07f, y + 0.045f);
        }

        private void BuildUnitTray()
        {
            const float trayX = 215f, trayY = 780f, trayH = 210f;
            Image trayImg = AddWarRoomPiece(_viewRoot, "CardTray", "Tray_Cards4", 0f, 0f, 1f, 1f);
            float trayW = trayImg.sprite != null && trayImg.sprite.rect.height > 0f ? Mathf.Min(1140f, trayH * trayImg.sprite.rect.width / trayImg.sprite.rect.height) : 1140f;      // P2653: the tray takes its own aspect, so the four measured wells line up with the slot frames
            PlacePx(trayImg.rectTransform, trayX, trayY, trayW, trayH); trayImg.preserveAspect = false;
            List<Cards.Card> hand = _session?.Board?.PlayerSide?.Hand;
            List<Sprite> figures = new List<Sprite>();
            if (hand != null)
            {
                foreach (Cards.Card card in hand)
                {
                    if (card == null) continue;
                    Sprite figure = CardFaceArt.FigureSprite(card.Id);
                    if (figure != null) figures.Add(figure);
                }
            }
            if (figures.Count < 4 && _session?.Board?.PlayerSide?.Lanes != null)
            {
                foreach (LaneState lane in _session.Board.PlayerSide.Lanes.Values)
                    foreach (BattleCardInstance unit in lane.Cards)
                    {
                        if (unit?.Definition == null) continue;
                        Sprite figure = CardFaceArt.FigureSprite(unit.Definition.Id);
                        if (figure != null && !figures.Contains(figure)) figures.Add(figure);
                        if (figures.Count >= 4) break;
                    }
            }
            if (figures.Count > 0)
                while (figures.Count < 4) figures.Add(figures[figures.Count - 1]);
            for (int i = 0; i < figures.Count && i < 4; i++)
            {
                Sprite figure = figures[i];
                PlateField well = PlateTextField.Load("Tray_Cards4", "well_" + (i + 1), WarRoomFields);
                Image trayCard = AddWarRoomPiece(_viewRoot, "TrayUnit_" + i, "Token_Unit_Shield", 0f, 0f, 1f, 1f);
                {   // P2653: the token is centred in its well at 76 percent, so it sits inside the painted frame instead of straddling two
                    float ww = (well.x1 - well.x0) * trayW, wh = (well.y1 - well.y0) * trayH, cxw = trayX + well.x0 * trayW + ww * 0.5f, cyw = trayY + well.y0 * trayH + wh * 0.5f;
                    PlacePx(trayCard.rectTransform, cxw - ww * 0.38f, cyw - wh * 0.38f, ww * 0.76f, wh * 0.76f);
                }
                trayCard.preserveAspect = false;      // the card fills its well
                GameObject trayFigureGo = new GameObject("Figure", typeof(RectTransform), typeof(Image));
                trayFigureGo.transform.SetParent(trayCard.transform, false);
                Image trayFigure = trayFigureGo.GetComponent<Image>();
                trayFigure.sprite = figure;
                trayFigure.preserveAspect = true;
                SetNorm(trayFigure.rectTransform, 0.08f, 0.06f, 0.92f, 0.94f);
            }
        }

        private void BuildLaneRow(string name, TacticalPuzzleSide side, float bottom, float top, bool interactive)
        {
            PlayerBattleState state = side == TacticalPuzzleSide.Player
                ? _session?.Board?.PlayerSide
                : _session?.Board?.EnemySide;

            var lanes = new[] { Lane.Back, Lane.Middle, Lane.Front };
            for (int i = 0; i < lanes.Length; i++)
            {
                Lane lane = lanes[i];
                GameObject laneObj = new GameObject(name + "_" + lane,
                    typeof(RectTransform), typeof(Image), typeof(Button));
                laneObj.transform.SetParent(_viewRoot, false);

                Image img = laneObj.GetComponent<Image>();
                img.color = interactive
                    ? new Color(0.18f, 0.20f, 0.26f, 0.92f)
                    : new Color(0.24f, 0.16f, 0.16f, 0.92f);

                Button button = laneObj.GetComponent<Button>();
                if (interactive)
                {
                    Lane captured = lane;
                    button.onClick.AddListener(() => TapLane(captured));
                }
                else
                {
                    button.interactable = false;
                }

                // UX78: lanes sit inside the central board panel (x 150-1440 of the 1920 canvas), each a kit row plate
                float boardLeft = 0.082f, boardRight = 0.745f;
                float span = (boardRight - boardLeft) / lanes.Length;
                float left = boardLeft + span * i;
                SetNorm(laneObj.GetComponent<RectTransform>(), left + 0.004f, bottom, left + span - 0.004f, top);
                img.color = interactive ? GuildKit.RowFill : new Color(0.16f, 0.09f, 0.09f, 1f);
                GuildKit.AddRing(img, GuildKit.RowRing, interactive ? GuildKit.RingDim : new Color(0.85f, 0.55f, 0.50f, 1f));

                LaneState laneState = state != null ? state.Lanes[lane] : null;
                Text contents = UISharedFoundation.CreateText(laneObj.transform, "Contents",
                    DescribeLane(lane, laneState), UITextRole.Caption, TextAnchor.UpperCenter,
                    new Color(0.92f, 0.9f, 0.82f), true, new Vector2(380f, 150f));
                contents.horizontalOverflow = HorizontalWrapMode.Wrap;
                contents.verticalOverflow = VerticalWrapMode.Truncate;
                contents.raycastTarget = false;
                SetNorm(contents.rectTransform, 0.04f, 0.04f, 0.96f, 0.96f);

                if (interactive && laneState != null) BuildUnitTargets(laneObj.transform, laneState);
            }
        }

        /// <summary>
        /// One invisible tap target per living friendly unit, so a unit can be picked for a
        /// reposition. Each is named by the unit's STARTING coordinate, resolved through the
        /// board's reverse lookup - the unit may have moved since, and an action must still name
        /// where it began.
        /// </summary>
        private void BuildUnitTargets(Transform laneRoot, LaneState laneState)
        {
            var units = new List<BattleCardInstance>(laneState.Cards);
            int slot = 0;
            foreach (BattleCardInstance unit in units)
            {
                if (!unit.IsAlive) continue;
                TacticalPuzzleUnitRef unitRef = _session?.Board?.CoordinateOf(unit);
                if (unitRef == null) continue;   // deployed this attempt: no starting coordinate

                GameObject target = new GameObject("Unit_" + unitRef.Lane + "_" + unitRef.IndexInLane,
                    typeof(RectTransform), typeof(Image), typeof(Button));
                target.transform.SetParent(laneRoot, false);

                bool picked = SameUnit(_pendingUnit, unitRef);
                Image img = target.GetComponent<Image>();
                img.color = picked
                    ? new Color(0.85f, 0.75f, 0.35f, 0.45f)
                    : new Color(1f, 1f, 1f, 0.06f);

                TacticalPuzzleUnitRef captured = unitRef;
                target.GetComponent<Button>().onClick.AddListener(() => SelectBoardUnit(captured));

                // Stacked rows inside the lane, matching the order DescribeLane prints them.
                float rowHeight = 0.24f;
                float top = 0.74f - (rowHeight * slot);
                SetNorm(target.GetComponent<RectTransform>(), 0.06f, top - rowHeight, 0.94f, top);
                slot++;
            }
        }

        private static string DescribeLane(Lane lane, LaneState state)
        {
            if (state == null) return lane.ToString().ToUpperInvariant();

            var sb = new System.Text.StringBuilder();
            sb.Append(lane.ToString().ToUpperInvariant());
            sb.Append("  (").Append(StringTable.F("tacticalpuzzlepresenter.free", "{0} free", state.FreeSlots)).Append(")");
            foreach (BattleCardInstance unit in state.Cards)
            {
                sb.Append('\n');
                sb.Append(unit.Definition.DisplayName);
                sb.Append("  ").Append(unit.Attack).Append('/').Append(unit.CurrentHealth);
                if (!unit.IsAlive) sb.Append("  (").Append(StringTable.T("tacticalpuzzlepresenter.fallen", "fallen")).Append(")");
            }

            return sb.ToString();
        }

        private void BuildHandRow()
        {
            List<Cards.Card> hand = _session?.Board?.PlayerSide?.Hand;
            int count = hand?.Count ?? 0;

            Text header = UISharedFoundation.CreateText(_viewRoot, "HandHeader",
                count > 0 ? StringTable.T("tacticalpuzzlepresenter.orders_available", "ORDERS AVAILABLE") : StringTable.T("tacticalpuzzlepresenter.no_forces_in_reserve", "NO FORCES IN RESERVE"), UITextRole.Caption,
                TextAnchor.MiddleLeft, new Color(0.8f, 0.78f, 0.68f), true, new Vector2(500f, 28f));
            SetNorm(header.rectTransform, 0.085f, 0.232f, 0.35f, 0.268f);

            for (int i = 0; i < count; i++)
            {
                Cards.Card card = hand[i];
                GameObject cardObj = new GameObject("Hand_" + i,
                    typeof(RectTransform), typeof(Image), typeof(Button));
                cardObj.transform.SetParent(_viewRoot, false);

                bool selected = i == _selectedHandIndex;
                cardObj.GetComponent<Image>().color = selected
                    ? new Color(0.34f, 0.40f, 0.30f)
                    : new Color(0.20f, 0.20f, 0.24f);

                int captured = i;
                cardObj.GetComponent<Button>().onClick.AddListener(() => SelectHandCard(captured));

                float span = Mathf.Min(0.115f, 0.45f / Mathf.Max(1, count));
                float left = 0.088f + span * i;
                SetNorm(cardObj.GetComponent<RectTransform>(), left + 0.004f, 0.078f, left + span - 0.004f, 0.222f);

                Text text = UISharedFoundation.CreateText(cardObj.transform, "Text",
                    StringTable.F("tacticalpuzzlepresenter.ncost", "{0}\n{1}/{2}\nCost {3}", card.DisplayName, card.Attack, card.Health, card.ResourceCost),
                    UITextRole.Caption, TextAnchor.MiddleCenter, new Color(0.95f, 0.92f, 0.84f), true,
                    new Vector2(200f, 110f));
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                SetNorm(text.rectTransform, 0.04f, 0.04f, 0.96f, 0.96f);
            }

            Text resource = UISharedFoundation.CreateText(_viewRoot, "ResourceLine",
                StringTable.F("tacticalpuzzlepresenter.resource", "RESOURCE  {0}", (_session?.Board?.PlayerSide?.Resource ?? 0)), UITextRole.Body,
                TextAnchor.MiddleRight, new Color(0.95f, 0.86f, 0.55f), true, new Vector2(300f, 34f));
            SetNorm(resource.rectTransform, 0.36f, 0.232f, 0.545f, 0.268f);
        }

        private void BuildResultView()
        {
            bool solved = _session != null && _session.IsSolved;

            Text verdict = UISharedFoundation.CreateText(_viewRoot, "Verdict",
                solved ? TacticalPuzzleCopy.SolvedLine : TacticalPuzzleCopy.UnsolvedLine,
                UITextRole.Display, TextAnchor.MiddleCenter,
                solved ? new Color(0.7f, 0.9f, 0.68f) : new Color(0.92f, 0.7f, 0.6f), true,
                new Vector2(900f, 60f));
            verdict.fontSize = 38;
            SetNorm(verdict.rectTransform, 0.10f, 0.72f, 0.90f, 0.84f);

            var sb = new System.Text.StringBuilder();
            if (_session != null)
            {
                foreach (KeyValuePair<string, int> pair in _session.ScoreInputs())
                    sb.Append(pair.Key).Append(":  ").Append(pair.Value).Append('\n');
            }

            Text score = UISharedFoundation.CreateText(_viewRoot, "ScoreInputs", sb.ToString(),
                UITextRole.Body, TextAnchor.UpperCenter, new Color(0.9f, 0.88f, 0.8f), true,
                new Vector2(700f, 200f));
            score.horizontalOverflow = HorizontalWrapMode.Wrap;
            SetNorm(score.rectTransform, 0.28f, 0.40f, 0.72f, 0.70f);

            Button retry = UISharedFoundation.CreateButton(_viewRoot, "Btn_Retry", StringTable.T("tacticalpuzzlepresenter.reset_position", "RESET POSITION"),
                new Vector2(260f, 56f), new Color(0.26f, 0.24f, 0.20f), ResetPosition);
            SetNorm(retry.GetComponent<RectTransform>(), 0.40f, 0.12f, 0.60f, 0.22f);
            HomeV3UiLibrary.ApplyNeutralActionButton(retry, retry.GetComponent<Image>());

            // DUP-15: the header's shared Back (Btn_ExitPuzzles) already returns to the records list; no second RETURN TO RECORDS control.
        }

        private void BuildStatusLine()
        {
            if (string.IsNullOrEmpty(_status)) return;

            Text status = UISharedFoundation.CreateText(_viewRoot, "StatusLine", _status,
                UITextRole.Caption, TextAnchor.MiddleCenter, new Color(0.95f, 0.82f, 0.6f), true,
                new Vector2(1400f, 30f));
            status.horizontalOverflow = HorizontalWrapMode.Wrap;
            SetNorm(status.rectTransform, 0.04f, 0.005f, 0.96f, 0.045f);
        }

        private string DescribeObjective()
        {
            TacticalPuzzleObjectiveSpec obj = _session?.Definition?.Objective;
            if (obj == null) return string.Empty;

            return obj.Kind switch
            {
                TacticalPuzzleObjectiveKind.SurviveClashes =>
                    StringTable.F("tacticalpuzzlepresenter.hold_the_line_for", "Hold the line for {0} clash(es).", obj.ClashCount),
                TacticalPuzzleObjectiveKind.DefeatMarkedTarget =>
                    StringTable.T("tacticalpuzzlepresenter.bring_down_the_marked_target", "Bring down the marked target."),
                TacticalPuzzleObjectiveKind.ProtectLane =>
                    StringTable.F("tacticalpuzzlepresenter.keep_the", "Keep the {0} lane held.", obj.ProtectedLane),
                TacticalPuzzleObjectiveKind.MinimalResourceSolve =>
                    StringTable.F("tacticalpuzzlepresenter.hold_the_field_spending_no_more_than", "Hold the field spending no more than {0} Resource.", obj.ResourceBudget),
                _ => string.Empty,
            };
        }

        private string DescribeBudget()
        {
            if (_session == null) return string.Empty;
            int left = _session.ActionsRemaining;
            return left < 0 ? StringTable.T("tacticalpuzzlepresenter.orders_unlimited", "ORDERS: UNLIMITED") : StringTable.F("tacticalpuzzlepresenter.orders_left", "ORDERS LEFT: {0}", left);
        }

        private static void SetNorm(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public void TeardownUI()
        {
            if (_canvasObj == null) return;
            // Deferred Destroy in Play Mode: hide first so the outgoing canvas (and its raycasts) is never
            // live beside its replacement.
            if (Application.isPlaying)
            {
                _canvasObj.SetActive(false);
                Destroy(_canvasObj);
            }
            else DestroyImmediate(_canvasObj);
            _canvasObj = null;
            _viewRoot = null;
        }

        private void OnDestroy() => TeardownUI();
    }
}
