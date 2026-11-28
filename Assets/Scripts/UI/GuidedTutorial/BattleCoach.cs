using MyriadOfDragons.Battle;
using MyriadOfDragons.Data;
using UnityEngine;

namespace MyriadOfDragons.UI.GuidedTutorial
{
    public enum BattleCoachKind { Spell, Reinforce }
    public enum BattleCoachState { Waiting, Prompting, Done, Missed }

    /// <summary>
    /// CR-1571 (P1571 items 2-4): the first-session in-battle coach. Stage 1-2: at the first legal spell moment (clash 4 or later: a direct strike is blocked in clashes 1-3 and Energy must be ready) ONE real cast is prompted: the
    /// first spell button is highlighted, the Energy cost is named, then the player taps an enemy lane. Stage 1-3: at the clash-4 reinforcement window ONE real reinforcement is prompted and the three reinforcement slots of the right panel are named.
    /// It replaces the old scripted tutorial battle's spell lesson (same wording where it fits). The decision is plain logic (<see cref="BattleCoachRules"/>); the driver only supplies the clock. If the battle ends before the moment arrives, or the window closes,
    /// a short "not this time" line shows and nothing blocks (the coach comes back on the next try of that stage).
    /// </summary>
    public static class BattleCoachRules
    {
        public const string SpellPref = "mod.coach.spell.v1", ReinforcePref = "mod.coach.reinforce.v1";
        public const int FirstSpellClash = 4;

        public static BattleCoachKind? KindForStage(string stageId) => stageId == "1-2" ? BattleCoachKind.Spell : stageId == "1-3" ? BattleCoachKind.Reinforce : (BattleCoachKind?)null;
        public static string PrefOf(BattleCoachKind kind) => kind == BattleCoachKind.Spell ? SpellPref : ReinforcePref;
        public static string StageOf(BattleCoachKind kind) => kind == BattleCoachKind.Spell ? "1-2" : "1-3";

        /// <summary>The coach runs for a stage once: not bypassed, not seen, and the stage is not already won (a replay later in the game gets nothing).</summary>
        public static bool ShouldRun(bool bypass, bool seen, bool stageWon) => !bypass && !seen && !stageWon;

        /// <summary>One decision per frame. Spell: prompt from clash 4 while the cast is possible, done after the player's cast, missed when the battle is over first. Reinforce: prompt while the reinforcement window is open, done when the hand shrank (a card deployed),
        /// missed once the window has passed or the battle is over.</summary>
        public static BattleCoachState Decide(BattleCoachKind kind, bool battleOver, bool inCombat, int tick, bool actionDone, bool windowOpen, bool castable)
        {
            if (actionDone) return BattleCoachState.Done;
            if (battleOver) return BattleCoachState.Missed;
            if (kind == BattleCoachKind.Spell)
                return inCombat && tick >= FirstSpellClash && castable ? BattleCoachState.Prompting : BattleCoachState.Waiting;
            if (windowOpen) return BattleCoachState.Prompting;
            return inCombat && tick > BattleController.ReinforcementTicks[0] ? BattleCoachState.Missed : BattleCoachState.Waiting;
        }

        public static string SpellPrompt(string spellName, int energyCost) => StringTable.F("coach.spell.arm", "{0} is ready. Tap it, then choose a target.", spellName);
        public static string SpellTargetPrompt(string spellName) => StringTable.F("coach.spell.target", "Now tap an enemy lane to cast {0}.", spellName);
        public static string ReinforcePrompt => StringTable.T("coach.reinforce", "Clash 4: reinforcements. Tap a card in one of the three slots on the right panel, then a lane with room.");
        public static string MissedLine(BattleCoachKind kind) => kind == BattleCoachKind.Spell
            ? StringTable.T("coach.miss.spell", "Not this time: no spell was ready. Try again next fight.")
            : StringTable.T("coach.miss.reinforce", "Not this time: the reinforcement window passed. Try again next fight.");
    }

    /// <summary>Starts the coach for a match. Called by GameBootstrap right after a campaign match is created.</summary>
    public static class BattleCoach
    {
        public static BattleCoachDriver Current { get; private set; }

        public static void OnMatchStarted(GameBootstrap battle, string stageId)
        {
            Stop();
            if (!Application.isPlaying || battle == null) return;
            BattleCoachKind? kind = BattleCoachRules.KindForStage(stageId);
            if (!kind.HasValue) return;
            var profile = SaveManager.SaveData;
            bool seen = PlayerPrefs.GetInt(BattleCoachRules.PrefOf(kind.Value), 0) == 1;
            if (!BattleCoachRules.ShouldRun(Ftue.BypassGates, seen, Ftue.Won(profile, BattleCoachRules.StageOf(kind.Value)))) return;
            var host = new GameObject("BattleCoach");
            Current = host.AddComponent<BattleCoachDriver>();
            Current.Begin(battle, kind.Value);
        }

        public static void Stop()
        {
            BattleCoachDriver d = Current; Current = null;
            if (d != null) d.Dispose();
        }
    }

    public sealed class BattleCoachDriver : MonoBehaviour
    {
        private GameBootstrap _battle; private BattleCoachKind _kind; private BattleController _controller;
        private GuidedTutorialFlow _flow; private GuidedTutorialOverlay _overlay; private TutorialAnchorScope _scope;
        private bool _prompting, _finished, _disposed; private int _handAtPrompt = -1; private string _anchor;

        public bool Finished => _finished;

        public void Begin(GameBootstrap battle, BattleCoachKind kind)
        {
            _battle = battle; _kind = kind; _controller = battle.Battle;
            Ftue.Funnel(kind == BattleCoachKind.Spell ? "coach_spell_armed" : "coach_reinforce_armed");
        }

        private void Update() { Tick(); }

        public void Tick()
        {
            if (_finished || _disposed) return;
            if (_battle == null || _controller == null || !_battle.IsBattleOnScreen || _battle.Battle != _controller) { End(false, false); return; }
            bool inCombat = _controller.Phase == BattlePhase.Combat;
            bool over = _controller.IsAbandoned || (_controller.Phase != BattlePhase.Formation && !inCombat);
            bool castable = false, actionDone = false;
            if (_kind == BattleCoachKind.Spell)
            {
                if (_controller.Spellbook.Count > 0)
                    castable = SpellAffordability.GetRejectReason(_controller.Spellbook[0], _controller.Phase, _controller.Energy, _controller.TickCount, _controller.PlayerCastThisTick) == SpellAffordability.SpellCastRejectReason.None;
                foreach (SpellCastRecord r in _controller.SpellCastLog) if (r.CastByPlayer) { actionDone = true; break; }
            }
            else if (_prompting && _handAtPrompt >= 0) actionDone = _controller.PlayerState.Hand.Count < _handAtPrompt;
            BattleCoachState state = BattleCoachRules.Decide(_kind, over, inCombat, _controller.TickCount, actionDone, _controller.IsReinforcementWindowOpen, castable);

            if (state == BattleCoachState.Done) { PlayerPrefs.SetInt(BattleCoachRules.PrefOf(_kind), 1); PlayerPrefs.Save(); Ftue.Funnel(_kind == BattleCoachKind.Spell ? "coach_spell_cast" : "coach_reinforce_deployed"); End(true, false); return; }
            if (state == BattleCoachState.Missed) { Ftue.Funnel(_kind == BattleCoachKind.Spell ? "coach_spell_missed" : "coach_reinforce_missed"); End(false, true); return; }
            if (state == BattleCoachState.Prompting)
            {
                if (!_prompting) StartPrompt();
                else if (_kind == BattleCoachKind.Spell) RefreshSpellText();
                if (_overlay != null && TutorialAnchors.TryGet(_anchor, out _) && !_overlay.Visible) { _overlay.SetVisible(true); _overlay.Retarget(); }
                if (_overlay != null) _overlay.KeepAlive();
            }
        }

        private void StartPrompt()
        {
            _prompting = true;
            if (_kind == BattleCoachKind.Reinforce) _battle.SetTutorialReinforcementCue(true);
            _scope = TutorialAdapters.BindFirstSessionBattleRuntime(_battle);
            _anchor = _kind == BattleCoachKind.Spell ? TutorialAnchorIds.BattleSpell : TutorialAnchorIds.BattleReinforcement;
            _handAtPrompt = _controller.PlayerState.Hand.Count;
            string text = _kind == BattleCoachKind.Spell
                ? BattleCoachRules.SpellPrompt(SpellName(), SpellCost())
                : BattleCoachRules.ReinforcePrompt;
            // an Action step that taps never complete (Validate stays false): the coach ends on the real state (a cast / a deployed card), not on the tap that arms the spell; SKIP closes it for good
            _flow = new GuidedTutorialFlow(new[] { new GuidedTutorialStep { Id = "coach", AnchorId = _anchor, Prompt = text, Kind = TutorialStepKind.Action, Validate = () => false, SuccessFeedback = string.Empty } }, false);
            _flow.Skipped += () => { if (_finished) return; PlayerPrefs.SetInt(BattleCoachRules.PrefOf(_kind), 1); PlayerPrefs.Save(); End(false, false); };
            _overlay = GuidedTutorialOverlay.Begin(gameObject, _flow);
            _overlay.SetBlocksInput(false);
        }

        private string SpellName() => _controller.Spellbook.Count > 0 ? _controller.Spellbook[0].Name : "spell";
        private int SpellCost() => _controller.Spellbook.Count > 0 ? _controller.Spellbook[0].EnergyCost : 0;

        private bool _targetTextShown;
        private void RefreshSpellText()
        {
            if (_targetTextShown || _battle.ArmedSpellIndexForTests < 0 || _overlay == null || _overlay.PromptTextForTests == null) return;
            _targetTextShown = true; _overlay.PromptTextForTests.text = BattleCoachRules.SpellTargetPrompt(SpellName());
        }

        private void End(bool done, bool missed)
        {
            if (_finished) return;
            _finished = true;
            if (_battle != null && _kind == BattleCoachKind.Reinforce) _battle.SetTutorialReinforcementCue(false);
            if (missed) { BetaLog.Event("coach_not_this_time", "stage=" + BattleCoachRules.StageOf(_kind) + " kind=" + _kind); Ftue.ShowLine(BattleCoachRules.MissedLine(_kind)); }      // CR-1585
            Dispose();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true; _finished = true;
            if (_overlay != null) _overlay.CloseNow();
            if (_scope != null) { _scope.Dispose(); _scope = null; }
            if (BattleCoach.Current == this) BattleCoach.Stop();
            if (this != null) TransientUiDestroy.Now(gameObject);
        }

        private void OnDestroy() { _disposed = true; }
    }
}
