using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI.GuidedTutorial
{
    /// <summary>Screens register the real control a tutorial step points at under a stable id. The overlay resolves the id when the step is
    /// shown, so a screen only has to say "this RectTransform is the Stage 1-1 node" - it never depends on the tutorial.</summary>
    public static class TutorialAnchors
    {
        private static readonly Dictionary<string, RectTransform> Anchors = new Dictionary<string, RectTransform>();

        public static void Register(string id, RectTransform target)
        {
            if (string.IsNullOrEmpty(id) || target == null) return;
            Anchors[id] = target;
        }

        public static void Unregister(string id)
        {
            if (!string.IsNullOrEmpty(id)) Anchors.Remove(id);
        }

        /// <summary>True only for an anchor whose RectTransform still exists and is active (a destroyed or hidden control is not a target).</summary>
        public static bool TryGet(string id, out RectTransform target)
        {
            target = null;
            if (string.IsNullOrEmpty(id) || !Anchors.TryGetValue(id, out RectTransform rt)) return false;
            if (rt == null) { Anchors.Remove(id); return false; }
            if (!rt.gameObject.activeInHierarchy) return false;
            target = rt;
            return true;
        }

        /// <summary>The registered control even if it is currently hidden (for scope cleanup only; a hidden control is never a target).</summary>
        public static bool TryGetRaw(string id, out RectTransform target)
        {
            target = null;
            return !string.IsNullOrEmpty(id) && Anchors.TryGetValue(id, out target);
        }

        public static void Clear() => Anchors.Clear();
    }

    public enum TutorialStepKind
    {
        /// <summary>The player must use the highlighted control; everything else is dimmed and blocked.</summary>
        Action,
        /// <summary>A short note anchored to a control (or the screen) that the player acknowledges with Continue.</summary>
        Info,
    }

    public sealed class GuidedTutorialStep
    {
        public string Id;
        public string AnchorId;
        /// <summary>One short line shown attached to the highlighted control - not a separate narration panel.</summary>
        public string Prompt;
        public TutorialStepKind Kind = TutorialStepKind.Action;
        /// <summary>Checked after the intended action: the step only advances when this returns true (null = the action itself is the proof).</summary>
        public Func<bool> Validate;
        /// <summary>When this returns true at the moment the step would be shown, the step is passed over (e.g. Deck Builder when a deck already exists).</summary>
        public Func<bool> SkipIf;
        public string SuccessFeedback = StringTable.T("guidedtutorial.success_feedback", "Nice!");
        public string FailureFeedback = StringTable.T("guidedtutorial.failure_feedback", "That didn't work yet - try again.");
        public string WrongActionFeedback = StringTable.T("guidedtutorial.wrong_action_feedback", "Tap the highlighted control.");
    }

    /// <summary>CR-636: the 21 first-run tutorial strings as StringTable keys tutorial.step01..step21 (ST-303 delivers the file; until then each key falls back to the English already in the code). The order is the player's order: Home, Campaign, Deck / Cards, Formation, first Battle, Result; step21 is the final feedback line.</summary>
    public static class TutorialStepKeys
    {
        public const int Count = 21;
        public static readonly string[] Order =
        {
            "empire_story", "campaign_stage_1_1", "campaign_play",
            "deck_autofill", "deck_formation_tab", "deck_lanes", "deck_save", "deck_back", "deck_pick_stage", "deck_start_battle",
            "formation_place", "formation_legend", "battle_confirm",
            "battle_speed", "battle_resources", "battle_clashes", "battle_spell", "battle_reinforce", "battle_victory", "battle_result_actions",
        };
        public static string Key(int number) => "tutorial.step" + number.ToString("00");
        public static int NumberOf(string stepId) { int i = System.Array.IndexOf(Order, stepId); return i < 0 ? 0 : i + 1; }

        /// <summary>Puts the keyed text on a step: Prompt for steps 01-20, and the final SuccessFeedback for the last step (key step21).</summary>
        public static void Apply(GuidedTutorialStep step)
        {
            int n = step != null ? NumberOf(step.Id) : 0;
            if (n == 0) return;
            if (!string.IsNullOrEmpty(step.Prompt)) step.Prompt = StringTable.T(Key(n), step.Prompt);
            if (n == Order.Length && !string.IsNullOrEmpty(step.SuccessFeedback)) step.SuccessFeedback = StringTable.T(Key(Count), step.SuccessFeedback);
        }

        public static string LogLine(GuidedTutorialStep step, int index, int count)
        {
            int n = step != null ? NumberOf(step.Id) : 0;
            return "[TUTORIAL] step " + (n > 0 ? n.ToString("00") : "--") + "/" + Count + " (" + (index + 1) + " of " + count + " in this flow) id=" + (step != null ? step.Id : "?") + " key=" + (n > 0 ? Key(n) : "none") + " anchor=" + (step != null ? step.AnchorId : "?") + " text=\"" + (step != null ? step.Prompt : "") + "\"";
        }
    }

    public enum TutorialFlowState { NotStarted, Running, Completed, Skipped }

    /// <summary>The tutorial's logic, with no UI and no timing so EditMode can drive it: ordered steps, the intended-action gate,
    /// validate-before-advance, skip, replay. The overlay only renders this and forwards taps into it.</summary>
    public sealed class GuidedTutorialFlow
    {
        private readonly List<GuidedTutorialStep> _steps;
        private int _index;

        public GuidedTutorialFlow(IEnumerable<GuidedTutorialStep> steps, bool skipMissingAnchors = false)
        {
            _steps = new List<GuidedTutorialStep>(steps ?? throw new ArgumentNullException(nameof(steps)));
            foreach (GuidedTutorialStep st in _steps) TutorialStepKeys.Apply(st);      // CR-636: every step's text is the StringTable key tutorial.stepNN (English fallback = the existing copy), so ST's file drops in
            SkipMissingAnchors = skipMissingAnchors;
        }

        public bool SkipMissingAnchors { get; }

        public TutorialFlowState State { get; private set; } = TutorialFlowState.NotStarted;
        public int Index => _index;
        public int StepCount => _steps.Count;
        public GuidedTutorialStep Current => State == TutorialFlowState.Running && _index < _steps.Count ? _steps[_index] : null;

        /// <summary>A step was shown (started, advanced or replayed).</summary>
        public event Action<GuidedTutorialStep> StepShown;
        /// <summary>Immediate feedback for a resolved input: (step, accepted, message). accepted=false covers a wrong control and a failed validation.</summary>
        public event Action<GuidedTutorialStep, bool, string> Feedback;
        public event Action Completed;
        public event Action Skipped;

        public void Start()
        {
            _index = 0;
            if (_steps.Count == 0) { State = TutorialFlowState.Completed; Completed?.Invoke(); return; }
            State = TutorialFlowState.Running;
            ShowCurrent();
        }

        /// <summary>Replay from the first step, from any state (finished, skipped or mid-way).</summary>
        public void Restart() => Start();

        public void Skip()
        {
            if (State != TutorialFlowState.Running) return;
            State = TutorialFlowState.Skipped;
            Debug.Log("[TUTORIAL] skipped at step " + (_index < _steps.Count ? TutorialStepKeys.NumberOf(_steps[_index].Id).ToString("00") : "--") + " (the player pressed SKIP)");      // CR-636
            Skipped?.Invoke();
        }

        /// <summary>Continue on an Info step. Ignored on an Action step - those advance only through their control.</summary>
        public bool Continue()
        {
            GuidedTutorialStep step = Current;
            if (step == null || step.Kind != TutorialStepKind.Info) return false;
            Advance();
            return true;
        }

        /// <summary>The player used <paramref name="anchorId"/>. Only the current Action step's own control is accepted; the success check
        /// runs before anything advances. Returns true only when the step advanced.</summary>
        public bool NotifyAction(string anchorId)
        {
            GuidedTutorialStep step = Current;
            if (step == null) return false;
            if (step.Kind != TutorialStepKind.Action || !string.Equals(step.AnchorId, anchorId, StringComparison.Ordinal))
            {
                Feedback?.Invoke(step, false, step.WrongActionFeedback);
                return false;
            }
            bool ok = step.Validate == null || step.Validate();
            if (!ok)
            {
                Feedback?.Invoke(step, false, step.FailureFeedback);
                return false;
            }
            Feedback?.Invoke(step, true, step.SuccessFeedback);
            Advance();
            return true;
        }

        private void Advance()
        {
            _index++;
            ShowCurrent();
        }

        /// <summary>Shows the step at the current index, passing over any whose SkipIf holds; completes the run when none remain.</summary>
        private void ShowCurrent()
        {
            while (_index < _steps.Count && _steps[_index].SkipIf != null && _steps[_index].SkipIf())
                _index++;
            while (_index < _steps.Count && SkipMissingAnchors && _steps[_index].Kind == TutorialStepKind.Action &&
                   !TutorialAnchors.TryGet(_steps[_index].AnchorId, out _))
            {
                Debug.Log("GuidedTutorial: skipped unregistered anchor " + _steps[_index].AnchorId);
                _index++;
            }
            if (_index >= _steps.Count)
            {
                State = TutorialFlowState.Completed;
                Debug.Log("[TUTORIAL] flow completed after " + _steps.Count + " steps");      // CR-636
                Completed?.Invoke();
                return;
            }
            Debug.Log(TutorialStepKeys.LogLine(_steps[_index], _index, _steps.Count));      // CR-636: "[TUTORIAL] step NN/21 id=... key=tutorial.stepNN text=..."
            StepShown?.Invoke(_steps[_index]);
        }
    }
    /// <summary>The stable anchor ids for the guided first-player route. Each screen's owner binds its own control to the matching id
    /// (see <see cref="TutorialAnchorScope"/>); the route (<see cref="TutorialRoute"/>) points at these ids and nothing else.</summary>
    public static class TutorialAnchorIds
    {
        public const string HomeStartTutorial = "Home.StartTutorial";
        public const string EmpireStory = "Empire.Story";
        public const string EmpireStage1_1 = "Empire.Stage1_1";
        public const string CampaignStage1_1 = "Campaign.Stage1_1";
        public const string CampaignLaunch = "Campaign.Launch";
        public const string DeckBuilderConfirm = "DeckBuilder.Confirm";
        public const string FormationAutoFormation = "Formation.AutoFormation";
        public const string FormationHand = "Formation.Hand";
        public const string FormationRings = "Formation.Rings";
        /// <summary>CR-536: the three ring rows of the player's board, one anchor each (the tutorial can point at the Front lane's three rings and let the tap through to the lane).</summary>
        public const string FormationFrontRing = "Formation.FrontRing", FormationMiddleRing = "Formation.MiddleRing", FormationBackRing = "Formation.BackRing";
        public const string FormationLaneLegend = "Formation.LaneLegend";
        public const string FormationStartBattle = "Formation.StartBattle";
        public const string BattleEnergy = "Battle.Energy";
        public const string BattleButton = "Battle.Battle";
        public const string BattleSpeed = "Battle.Speed";
        public const string BattleClashCounter = "Battle.ClashCounter";
        public const string BattleClashes = "Battle.Clashes";
        public const string BattleSpell = "Battle.Spell";
        public const string BattleReinforcement = "Battle.Reinforcement";
        public const string BattleResultContinue = "Battle.ResultContinue";
        public const string BattleRetry = "Battle.Retry";
        public const string BattleNextStage = "Battle.NextStage";
        public const string BattleCampaignMap = "Battle.CampaignMap";
    }

    /// <summary>Registers a screen's controls for the tutorial and unregisters exactly those on Dispose, so a screen's teardown can never
    /// leave a stale anchor behind (and never removes another screen's anchor that took over the same id).</summary>
    public sealed class TutorialAnchorScope : IDisposable
    {
        private readonly List<KeyValuePair<string, RectTransform>> _bound = new List<KeyValuePair<string, RectTransform>>();

        public TutorialAnchorScope Bind(string anchorId, RectTransform control)
        {
            if (string.IsNullOrEmpty(anchorId) || control == null) return this;
            TutorialAnchors.Register(anchorId, control);
            _bound.Add(new KeyValuePair<string, RectTransform>(anchorId, control));
            return this;
        }

        public TutorialAnchorScope Bind(string anchorId, Component control) => Bind(anchorId, control != null ? control.transform as RectTransform : null);

        /// <summary>Binds the first descendant of <paramref name="root"/> named <paramref name="childName"/> (inactive ones included). False when absent.</summary>
        public bool BindChild(string anchorId, Transform root, string childName)
        {
            if (root == null || string.IsNullOrEmpty(childName)) return false;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != childName || !(t is RectTransform rt)) continue;
                Bind(anchorId, rt);
                return true;
            }
            return false;
        }

        public void Dispose()
        {
            foreach (KeyValuePair<string, RectTransform> b in _bound)
                if (TutorialAnchors.TryGetRaw(b.Key, out RectTransform current) && current == b.Value) TutorialAnchors.Unregister(b.Key);
            _bound.Clear();
        }
    }

    /// <summary>Adapter hooks for each screen on the route. They only read a screen's already-built controls (by their existing names, or
    /// controls its owner passes in) and register them; none of the screens is edited or changes contract. Screens whose control names
    /// are not fixed here (Formation, Battle result) take the control explicitly from whoever owns them.</summary>
    public static class TutorialAdapters
    {
        public static TutorialAnchorScope BindEmpireFirstSession(Component story, Component stage1_1) =>
            new TutorialAnchorScope().Bind(TutorialAnchorIds.EmpireStory, story).Bind(TutorialAnchorIds.EmpireStage1_1, stage1_1);

        /// <summary>Home: the owner passes the START TUTORIAL control (its object name is not a stable contract).</summary>
        public static TutorialAnchorScope BindHome(Component startTutorialControl) =>
            new TutorialAnchorScope().Bind(TutorialAnchorIds.HomeStartTutorial, startTutorialControl);

        /// <summary>Campaign: Stage 1-1 node and the launch button, by their existing names under the Campaign canvas.</summary>
        public static TutorialAnchorScope BindCampaign(Transform campaignCanvas)
        {
            var scope = new TutorialAnchorScope();
            // CR-576: the flat chapter map names its nodes "Stage_<id>" and the popup's PLAY "Btn_Play"; the old two-level map used "StageNode_<id>" / "Btn_Launch". Either binds.
            if (!scope.BindChild(TutorialAnchorIds.CampaignStage1_1, campaignCanvas, "StageNode_1-1")) scope.BindChild(TutorialAnchorIds.CampaignStage1_1, campaignCanvas, "Stage_1-1");
            if (!scope.BindChild(TutorialAnchorIds.CampaignLaunch, campaignCanvas, "Btn_Launch")) scope.BindChild(TutorialAnchorIds.CampaignLaunch, campaignCanvas, "Btn_Play");
            return scope;
        }

        /// <summary>Deck Builder: the Confirm button, by its existing name.</summary>
        public static TutorialAnchorScope BindDeckBuilder(Transform deckBuilderCanvas)
        {
            var scope = new TutorialAnchorScope();
            scope.BindChild(TutorialAnchorIds.DeckBuilderConfirm, deckBuilderCanvas, "Btn_Confirm");
            return scope;
        }

        /// <summary>Formation / Battle entry: the owner passes the Auto Formation and Start Battle controls.</summary>
        public static TutorialAnchorScope BindFormation(Component autoFormation, Component startBattle) =>
            new TutorialAnchorScope()
                .Bind(TutorialAnchorIds.FormationAutoFormation, autoFormation)
                .Bind(TutorialAnchorIds.FormationStartBattle, startBattle);

        public static TutorialAnchorScope BindFirstSessionFormation(Component hand, Component rings, Component laneLegend, Component autoFormation, Component startBattle) =>
            new TutorialAnchorScope()
                .Bind(TutorialAnchorIds.FormationHand, hand)
                .Bind(TutorialAnchorIds.FormationRings, rings)
                .Bind(TutorialAnchorIds.FormationLaneLegend, laneLegend)
                .Bind(TutorialAnchorIds.FormationAutoFormation, autoFormation)
                .Bind(TutorialAnchorIds.FormationStartBattle, startBattle);

        public static TutorialAnchorScope BindFirstSessionBattle(Component energy, Component battle, Component clashCounter) =>
            new TutorialAnchorScope()
                .Bind(TutorialAnchorIds.BattleEnergy, energy)
                .Bind(TutorialAnchorIds.BattleButton, battle)
                .Bind(TutorialAnchorIds.BattleClashCounter, clashCounter);

        public static TutorialAnchorScope BindFirstSessionBattleRuntime(GameBootstrap battle)
        {
            TutorialAnchorScope scope = new TutorialAnchorScope();
            if (battle == null) return scope;
            scope.Bind(TutorialAnchorIds.BattleButton, battle.PrimaryActionButtonForTests);
            scope.Bind(TutorialAnchorIds.BattleSpeed, battle.BattleSpeedButtonForTests);
            scope.Bind(TutorialAnchorIds.BattleClashes, FirstActive(battle.ClashTimelineRingsForTests));
            scope.Bind(TutorialAnchorIds.BattleSpell, battle.SpellRowButtonForTests(0));
            scope.Bind(TutorialAnchorIds.BattleReinforcement, battle.ReinforcementRailForTests);
            scope.Bind(TutorialAnchorIds.BattleResultContinue, battle.ReturnButtonRectForTests);
            scope.Bind(TutorialAnchorIds.BattleRetry, battle.PlayAgainButtonRectForTests);
            scope.Bind(TutorialAnchorIds.BattleNextStage, battle.NextStageButtonForTests);
            scope.Bind(TutorialAnchorIds.BattleCampaignMap, battle.ReturnButtonRectForTests);
            return scope;
        }

        private static RectTransform FirstActive(UnityEngine.UI.Image[] images)
        {
            if (images == null) return null;
            foreach (UnityEngine.UI.Image image in images)
                if (image != null && image.gameObject.activeInHierarchy) return image.rectTransform;
            return null;
        }

        /// <summary>Result / progression: the owner passes the control that leaves the result screen into progression.</summary>
        public static TutorialAnchorScope BindBattleResult(Component resultContinue) =>
            new TutorialAnchorScope().Bind(TutorialAnchorIds.BattleResultContinue, resultContinue);
    }

    /// <summary>What "the step worked" means at each point of the route, supplied by whoever owns that screen (reading its own state).
    /// Any left null means the tap itself is the proof. The tutorial adds no rule of its own on top of the existing route.</summary>
    public sealed class TutorialRouteValidators
    {
        public Func<bool> StoryOpened;
        public Func<bool> CampaignOpened;
        public Func<bool> StageSelected;
        public Func<bool> LaunchAccepted;
        public Func<bool> DeckConfirmed;
        /// <summary>True when Deck Builder should be passed over because a battle deck already exists.</summary>
        public Func<bool> DeckAlreadySet;
        public Func<bool> FormationReady;
        public Func<bool> CardPlaced;
        public Func<bool> BattleEmpty;
        public Func<bool> BattleStarted;
        public Func<bool> ClashesResolved;
        public Func<bool> SpellResolved;
        public Func<bool> ResultOpened;
        public Func<bool> ProgressionRecorded;
    }

    /// <summary>The first-session route: Empire STORY / Stage 1-1, Campaign Stage 1-1 / Play, Formation placement, lane legend / AUTO, then Battle / Result.
    /// The overlay renders this route; it does not navigate, award wins or start battles.</summary>
    public static class TutorialRoute
    {
        public static string FinalSuccessFeedback => StringTable.T("tutorial.final_success", "Tutorial complete! Your first victory is recorded.");

        public static GuidedTutorialFlow Build(TutorialRouteValidators v = null, bool skipMissingAnchors = true)
        {
            v = v ?? new TutorialRouteValidators();
            return new GuidedTutorialFlow(new[]
            {
                new GuidedTutorialStep { Id = "empire_story", AnchorId = TutorialAnchorIds.EmpireStory, Prompt = StringTable.T("tutorial.first.empire", "Win Stage 1-1 in Empire."), Validate = v.StoryOpened },
                new GuidedTutorialStep { Id = "campaign_stage_1_1", AnchorId = TutorialAnchorIds.CampaignStage1_1, Prompt = StringTable.T("tutorial.first.campaign", "Choose Stage 1-1 on the Campaign map."), Validate = v.StageSelected },
                new GuidedTutorialStep { Id = "campaign_play", AnchorId = TutorialAnchorIds.CampaignLaunch, Prompt = StringTable.T("tutorial.first.play", "Tap PLAY to start the battle."), Validate = v.LaunchAccepted },      // CR-578: once the stage popup is open, point at PLAY; it ends when the battle is on screen
                new GuidedTutorialStep { Id = "formation_place", AnchorId = TutorialAnchorIds.FormationHand, Prompt = StringTable.T("tutorial.first.formation.card", "Tap a card to select it.") + " " + StringTable.T("tutorial.first.formation.ring", "Tap a glowing ring to place it."), Validate = v.CardPlaced },
                new GuidedTutorialStep { Id = "formation_legend", AnchorId = TutorialAnchorIds.FormationLaneLegend, Prompt = StringTable.T("tutorial.first.legend", "Front +1 ATK. Middle +1 HP. Back cards grant +1 Resource each clash."), Validate = () => (v.FormationReady != null && v.FormationReady()) || (v.CardPlaced != null && v.CardPlaced()) },
                new GuidedTutorialStep { Id = "battle_confirm", AnchorId = TutorialAnchorIds.BattleButton, Prompt = StringTable.T("tutorial.first.confirm", "Confirm your formation to begin the battle."), Validate = v.BattleStarted },
                new GuidedTutorialStep { Id = "battle_speed", AnchorId = TutorialAnchorIds.BattleSpeed, Prompt = StringTable.T("tutorial.first.speed", "Use SPEED when you want the battle to resolve faster."), Validate = null },
                new GuidedTutorialStep { Id = "battle_resources", AnchorId = TutorialAnchorIds.BattleEnergy, Prompt = StringTable.T("tutorial.first.battle", "Cards cost Resource. Spells refresh over time."), Validate = null },
                new GuidedTutorialStep { Id = "battle_clashes", AnchorId = TutorialAnchorIds.BattleClashes, Prompt = StringTable.T("tutorial.first.clashes", "Watch the twelve clashes resolve across the timeline."), Validate = v.ClashesResolved },
                new GuidedTutorialStep { Id = "battle_spell", AnchorId = TutorialAnchorIds.BattleSpell, Prompt = StringTable.T("tutorial.first.spell", "When the spell refreshes, tap it."), Validate = v.SpellResolved },
                new GuidedTutorialStep { Id = "battle_reinforce", AnchorId = TutorialAnchorIds.BattleReinforcement, Prompt = StringTable.T("tutorial.first.reinforce", "At Clash 4 and Clash 8, reinforce an open lane."), Validate = null },
                new GuidedTutorialStep { Id = "battle_victory", AnchorId = TutorialAnchorIds.BattleResultContinue, Prompt = StringTable.T("tutorial.first.victory", "Victory is recorded here."), Validate = v.ResultOpened },
                new GuidedTutorialStep { Id = "battle_result_actions", AnchorId = TutorialAnchorIds.BattleCampaignMap, Prompt = StringTable.T("tutorial.first.result.actions", "Retry the battle, continue to the next stage, or press RETURN TO STAGE."), Validate = null, SuccessFeedback = FinalSuccessFeedback },
            }, skipMissingAnchors);      // CR-515: the first-session driver passes false (the route crosses screens, so a control not on screen yet is waited for, not skipped)
        }
    }
}
