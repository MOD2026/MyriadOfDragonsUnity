using System.Collections.Generic;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using UnityEngine;

namespace MyriadOfDragons.UI.GuidedTutorial
{
    /// <summary>
    /// CR-515: the guided first-session route (<see cref="TutorialRoute"/>) wired to the real screens. Who runs it: a fresh profile that has not won Stage 1-1 and has not finished or skipped it. Where its anchors come from: each screen registers its own controls
    /// under <see cref="TutorialAnchorIds"/> (Home: STORY; Campaign: the Stage 1-1 node; the battle screen: hand tray, rings, lane legend, AUTO, BATTLE, energy, clash counter). How a step ends: the real state (<see cref="DefaultValidators"/>), checked every frame
    /// by <see cref="FirstSessionTutorialDriver.Tick"/>, or the player's tap on the highlighted control. The overlay never blocks input (Back and Settings stay usable) and SKIP only closes the tutorial: it starts no battle and records no win.
    /// </summary>
    public static class FirstSessionTutorial
    {
        public const string PrefKey = "mod.firstsession.v1";

        public static bool Finished => PlayerPrefs.GetInt(PrefKey, 0) == 1;
        public static void MarkFinished() { PlayerPrefs.SetInt(PrefKey, 1); PlayerPrefs.Save(); }
        public static void ResetForTests() { PlayerPrefs.DeleteKey(PrefKey); PlayerPrefs.Save(); Stop(); }

        /// <summary>True once Stage 1-1 has been won: its reward is claimed or Stage 1-2 is unlocked.</summary>
        public static bool HasWonFirstStage(PlayerProfile p)
        {
            if (p == null) return false;
            return (p.claimedStageRewardIds != null && p.claimedStageRewardIds.Contains("1-1")) || (p.unlockedStageIds != null && p.unlockedStageIds.Contains("1-2"));
        }

        /// <summary>A fresh profile on Stage 1-1: not won it, and the tutorial was neither finished nor skipped.</summary>
        public static bool ShouldRun(PlayerProfile p) => p != null && !Finished && !HasWonFirstStage(p);

        /// <summary>The running driver, or null.</summary>
        public static FirstSessionTutorialDriver Current { get; private set; }

        /// <summary>Starts the route once (a second call while it runs does nothing) when <see cref="ShouldRun"/> holds for the saved profile. Returns the driver, or null when it does not run.</summary>
        public static FirstSessionTutorialDriver EnsureStarted() => Application.isPlaying ? EnsureStarted(SaveManager.SaveData, DefaultValidators()) : null;      // Play Mode only: an EditMode screen test never gets a tutorial overlay

        public static FirstSessionTutorialDriver EnsureStarted(PlayerProfile profile, TutorialRouteValidators validators)
        {
            if (Current != null) return Current;
            if (!ShouldRun(profile)) return null;
            var host = new GameObject("FirstSessionTutorial");
            Current = host.AddComponent<FirstSessionTutorialDriver>();
            Current.Begin(validators);
            return Current;
        }

        public static void Stop()
        {
            FirstSessionTutorialDriver driver = Current;
            Current = null;
            if (driver != null) driver.Dispose();
        }

        /// <summary>What "the step worked" means, read from the real screens: the Campaign map is up, a stage is selected (its launch button is shown), a card stands on the board, the Result overlay is visible.</summary>
        public static TutorialRouteValidators DefaultValidators()
        {
            return new TutorialRouteValidators
            {
                StoryOpened = () => TutorialAnchors.TryGet(TutorialAnchorIds.CampaignStage1_1, out _) && Mark("stage_selected"),      // CR-645: funnel marks ride the real validators
                StageSelected = CampaignLaunchShown,
                LaunchAccepted = () => GameBootstrap.Instance != null && GameBootstrap.Instance.IsBattleOnScreen,      // CR-578
                CardPlaced = () => GameBootstrap.Instance != null && GameBootstrap.Instance.FirstSessionCardPlaced && Mark("first_card_placed"),
                BattleEmpty = () => GameBootstrap.Instance != null && !GameBootstrap.Instance.FirstSessionCardPlaced,
                BattleStarted = () => GameBootstrap.Instance != null && GameBootstrap.Instance.Battle != null && GameBootstrap.Instance.Battle.Phase == MyriadOfDragons.Battle.BattlePhase.Combat && Mark("battle_tapped"),
                ClashesResolved = () => GameBootstrap.Instance != null && GameBootstrap.Instance.Battle != null && GameBootstrap.Instance.Battle.TickCount >= 12,
                SpellResolved = () => GameBootstrap.Instance != null && GameBootstrap.Instance.TutorialStepForTests == TutorialStep.Finish,
                ResultOpened = () => GameBootstrap.Instance != null && GameBootstrap.Instance.FirstSessionResultVisible && Mark("first_result"),
            };
        }

        private static bool Mark(string funnelStep) { Ftue.Funnel(funnelStep); return true; }

        private static bool CampaignLaunchShown()
        {
            CampaignMapPresenter map = Object.FindFirstObjectByType<CampaignMapPresenter>();
            GameObject canvas = map != null ? map.CanvasObjectForTests : null;
            if (canvas == null) return false;
            foreach (Transform t in canvas.GetComponentsInChildren<Transform>(false)) if (t.name == "Btn_Launch" || t.name == "Btn_Play") return true;      // CR-576: the flat map's stage popup names its PLAY "Btn_Play"
            return false;
        }
    }

    /// <summary>Hosts the first-session flow and its overlay across screens. All decisions are in <see cref="Tick"/> (EditMode cannot run Update): advance a step when the real state shows it is done, hide the overlay while the step's control is not on screen,
    /// point it at the control when it appears.</summary>
    public sealed class FirstSessionTutorialDriver : MonoBehaviour
    {
        /// <summary>The step that only the player's tap on the highlighted control completes (the lane legend); every other step also ends when its state is true.</summary>
        public const string TapOnlyStepId = "formation_legend";

        public GuidedTutorialFlow Flow { get; private set; }
        public GuidedTutorialOverlay Overlay { get; private set; }
        private string _shownStepId; private RectTransform _shownTarget; private bool _seenAnchor; private string _seenStepId; private bool _ended;
        private TutorialAnchorScope _battleRuntimeScope;
        private FirstRunDeckGuideRunner _deckGuide;
        public bool Ended => _ended;
        /// <summary>FR item 9: the pre-battle deck/formation lesson, or null when it does not run (returning player, already done).</summary>
        public FirstRunDeckGuideRunner DeckGuide => _deckGuide;

        public void Begin(TutorialRouteValidators validators)
        {
            Ftue.Funnel("launch");      // CR-645: the five-step FTUE route (the old 12-step TutorialRoute.Build is no longer started)
            GameBootstrap gb = GameBootstrap.Instance;
            bool hasDeck = gb != null && gb.HasValidConfirmedDeckForNormalBattle();
            bool deckGuideRuns = FirstRunDeckGuide.ShouldRun(true, FirstRunDeckGuide.Done, hasDeck, FormationSession.HasAny);
            Flow = Ftue.BuildRoute(validators, !deckGuideRuns);      // CR-536: without the deck guide the route itself points at the stage node and PLAY
            Flow.Completed += OnEnded; Flow.Skipped += OnEnded;
            Overlay = GuidedTutorialOverlay.Begin(gameObject, Flow);
            Overlay.SetBlocksInput(false);
            if (deckGuideRuns)
            {
                var guideHost = new GameObject("FirstRunDeckGuide");
                guideHost.transform.SetParent(transform, false);
                _deckGuide = new FirstRunDeckGuideRunner(guideHost);
                _deckGuide.Begin();
            }
            Tick();
        }

        private void OnEnded()
        {
            bool skipped = Flow != null && Flow.State == TutorialFlowState.Skipped;
            _ended = true;
            // P461: Skip and finishing end in the SAME state: the starter deck was already granted when the route started (GameBootstrap, ShouldRun), the unlock gates follow the stage wins only (a skip opens nothing), the
            // Formation destination is the one the Campaign launch gate already uses (BlockedNoDeck -> Deck Builder on FORMATION), and the device flags below are written identically.
            Ftue.Funnel(skipped ? "skipped" : "completed"); Debug.Log("[FTUE] route ended: " + (skipped ? "skipped" : "completed") + " starterDeck=" + (SaveManager.SaveData != null && SaveManager.SaveData.activeDeckCardIds != null ? SaveManager.SaveData.activeDeckCardIds.Count : -1) + " finishedFlag=" + FirstSessionTutorial.Finished);
            FirstSessionTutorial.MarkFinished();      // finished or skipped: it never comes back for this install
            if (Overlay != null) Overlay.SetVisible(true);      // the last step's success line is read on screen
        }

        private void Update() { Tick(); }

        public void Tick()
        {
            if (_ended || Flow == null || Flow.State != TutorialFlowState.Running)
            {
                if (_ended && Overlay != null && !Overlay.IsOpen) FirstSessionTutorial.Stop();
                return;
            }
            if (_deckGuide != null) { _deckGuide.Tick(); if (_deckGuide.Ended) _deckGuide = null; }
            GuidedTutorialStep step = Flow.Current;
            if (step == null) return;
            RefreshBattleRuntimeAnchors();
            RefreshHomeAnchors();      // CR-577
            RefreshCampaignLaunchAnchor();      // CR-578
            bool present = TutorialAnchors.TryGet(step.AnchorId, out RectTransform target);
            if (_seenStepId != step.Id) { _seenStepId = step.Id; _seenAnchor = false; }
            if (present) _seenAnchor = true;

            // the real state shows the step is done: advance (the control may already be gone, e.g. Home is hidden behind the Campaign map)
            if (step.Id == Ftue.StepAuto) { if (!StageOneTwoOnScreen()) present = false; else Ftue.Funnel("second_stage_entered"); }      // CR-645: the AUTO hint shows on Stage 1-2 only
            if (step.Id == "ftue_step1" && present) { Ftue.Funnel("cinematic_exit"); Ftue.Funnel("empire_visible"); }      // no opening cinematic ran (or it was skipped earlier): it is over by the time the Empire shows
            bool byState = step.Id != TapOnlyStepId || (_seenAnchor && !present);
            if (byState && step.Kind == TutorialStepKind.Action && step.Validate != null && step.Validate() && Flow.NotifyAction(step.AnchorId))
            {
                if (_ended) return;
                step = Flow.Current; if (step == null) return;
                present = TutorialAnchors.TryGet(step.AnchorId, out target);
            }

            if (GameBootstrap.Instance != null && GameBootstrap.Instance.GuidedFirstBattleOwnsScreen) present = false;      // P2670: the guided first battle teaches with the guide bust; no second highlight over it
            if (present)
            {
                if (_shownStepId != step.Id || _shownTarget != target || !Overlay.Visible) { Overlay.SetVisible(true); Overlay.Retarget(); _shownStepId = step.Id; _shownTarget = target; }
            }
            else
            {
                Overlay.SetVisible(false); _shownStepId = null; _shownTarget = null;
                Overlay.KeepAlive();      // waiting for the player to reach the screen is not "no progress"
            }
        }

        private static bool StageOneTwoOnScreen() { GameBootstrap b = GameBootstrap.Instance; return b != null && b.IsBattleOnScreen && b.ActiveCampaignStageId == "1-2"; }

        private bool _disposed;
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (Overlay != null) Overlay.CloseNow();
            if (_deckGuide != null) { _deckGuide.Dispose(); _deckGuide = null; }
            if (_battleRuntimeScope != null) { _battleRuntimeScope.Dispose(); _battleRuntimeScope = null; }
            if (this != null) TransientUiDestroy.Now(gameObject);
        }

        /// <summary>CR-577: the first step points at STORY. Home is the Empire now: the visible STORY control is the Empire HUD's "Nav_Story" hit area; the old Home tile the anchor was bound to (Pillar_0_STORY) stays alive only as an invisible route host. While the Empire canvas is up the anchor follows Nav_Story; while another screen covers it the anchor is removed, so the highlight is not drawn over a hidden tile.</summary>
        private static void RefreshHomeAnchors()
        {
            GameObject empire = GameObject.Find("EmpireCanvas");
            if (empire == null || !empire.activeInHierarchy) { TutorialAnchors.Unregister(TutorialAnchorIds.EmpireStory); return; }
            foreach (Transform t in empire.GetComponentsInChildren<Transform>(false))
                if (t.name == "Nav_Story" && t is RectTransform rt) { TutorialAnchors.Register(TutorialAnchorIds.EmpireStory, rt); return; }
            TutorialAnchors.Unregister(TutorialAnchorIds.EmpireStory);
        }

        /// <summary>CR-578: PLAY lives in the stage popup, which only exists after a stage is tapped, so its anchor is registered while the popup is up and removed when it closes.</summary>
        private static void RefreshCampaignLaunchAnchor()
        {
            CampaignMapPresenter map = Object.FindFirstObjectByType<CampaignMapPresenter>();
            GameObject canvas = map != null ? map.CanvasObjectForTests : null;
            RectTransform play = canvas != null && canvas.activeInHierarchy ? FirstRunDeckGuide.FindCampaignPlay(canvas.transform) : null;
            if (play != null) TutorialAnchors.Register(TutorialAnchorIds.CampaignLaunch, play); else TutorialAnchors.Unregister(TutorialAnchorIds.CampaignLaunch);
        }

        private void RefreshBattleRuntimeAnchors()
        {
            GameBootstrap battle = GameBootstrap.Instance;
            if (battle == null || !battle.IsBattleOnScreen)
            {
                if (_battleRuntimeScope != null) { _battleRuntimeScope.Dispose(); _battleRuntimeScope = null; }
                return;
            }
            if (_battleRuntimeScope == null) _battleRuntimeScope = TutorialAdapters.BindFirstSessionBattleRuntime(battle);
        }

        private void OnDestroy() { _disposed = true; if (FirstSessionTutorial.Current == this) FirstSessionTutorial.Stop(); }
    }
}
