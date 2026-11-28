using System;
using System.Collections.Generic;
using MyriadOfDragons.Save;
using UnityEngine;

namespace MyriadOfDragons.UI.GuidedTutorial
{
    /// <summary>What each deck-setup step means, read from the real screens (supplied by the runner; tests pass their own). Any left null = never auto-advances.</summary>
    public sealed class FirstRunDeckGuideValidators
    {
        public Func<bool> DeckHasCards;
        public Func<bool> FormationTabOpen;
        public Func<bool> DeckSaved;
        public Func<bool> DeckBuilderClosed;
        public Func<bool> BattleOnScreen;
        /// <summary>CR-576: the campaign stage popup is open (its PLAY button exists).</summary>
        public Func<bool> StagePopupOpen;
    }

    /// <summary>
    /// FR item 9: the first-run "set up your formation" lesson, run once before the first battle: Deck Builder AUTO-FILL (starter cards) -> FORMATION tab -> the Front / Middle / Back lanes -> SAVE -> back to the Campaign map -> START the battle,
    /// which then deploys the saved lineup by itself (GameBootstrap.BeginAutoFormationIfSaved). Device-only seen flag (like <see cref="MetagameCoachMarks"/>): no save-shape change. Plain static logic here; <see cref="FirstRunDeckGuideRunner"/> only supplies timing.
    /// </summary>
    public static class FirstRunDeckGuide
    {
        public const string PrefKey = "mod.firstrun.deckguide.v1";
        public const string AnchorAutoFill = "FirstRun.Deck.AutoFill", AnchorFormationTab = "FirstRun.Deck.FormationTab", AnchorLanes = "FirstRun.Deck.Lanes",
            AnchorSave = "FirstRun.Deck.Save", AnchorBack = "FirstRun.Deck.Back", AnchorStage = "FirstRun.Campaign.Stage";
        public const string DeckCanvasName = "DeckBuilderCanvas";

        public static bool Done => PlayerPrefs.GetInt(PrefKey, 0) == 1;
        public static void MarkDone() { PlayerPrefs.SetInt(PrefKey, 1); PlayerPrefs.Save(); }
        public static void ResetForTests() { PlayerPrefs.DeleteKey(PrefKey); PlayerPrefs.Save(); }

        /// <summary>Returning players skip it: the guide runs only while the first-session tutorial runs, it was not finished/skipped before, and the player does not already have BOTH a confirmed deck and a saved lineup.</summary>
        public static bool ShouldRun(bool firstSessionRunning, bool done, bool hasConfirmedDeck, bool hasSavedFormation) =>
            firstSessionRunning && !done && !(hasConfirmedDeck && hasSavedFormation);

        public static GuidedTutorialFlow Build(FirstRunDeckGuideValidators v)
        {
            v = v ?? new FirstRunDeckGuideValidators();
            return new GuidedTutorialFlow(new List<GuidedTutorialStep>
            {
                new GuidedTutorialStep { Id = "deck_autofill", AnchorId = AnchorAutoFill, Prompt = StringTable.T("tutorial.firstrun.deck.autofill", "These are your starter cards. Tap AUTO-FILL to build your deck."), Validate = v.DeckHasCards },
                new GuidedTutorialStep { Id = "deck_formation_tab", AnchorId = AnchorFormationTab, Prompt = StringTable.T("tutorial.firstrun.deck.tab", "Now open the FORMATION tab."), Validate = v.FormationTabOpen },
                new GuidedTutorialStep { Id = "deck_lanes", AnchorId = AnchorLanes, Kind = TutorialStepKind.Info, Prompt = StringTable.T("tutorial.first.legend", "Front +1 ATK. Middle +1 HP. Back cards grant +1 Resource each clash.") + " " + StringTable.T("tutorial.firstrun.deck.lanes", "Choose a card, then tap a lane slot. Or press AUTO.") },      // P2345: the formation lesson lives in the FORMATION tab: the three lane rules (BS frozen key), then how to place
                new GuidedTutorialStep { Id = "deck_save", AnchorId = AnchorSave, Prompt = StringTable.T("tutorial.firstrun.deck.save", "Press SAVE to keep your deck and lineup."), Validate = v.DeckSaved },
                new GuidedTutorialStep { Id = "deck_back", AnchorId = AnchorBack, Prompt = StringTable.T("tutorial.firstrun.deck.back", "Go back to the Campaign map."), Validate = v.DeckBuilderClosed },
                new GuidedTutorialStep { Id = "deck_pick_stage", AnchorId = AnchorStage, Prompt = StringTable.T("tutorial.firstrun.deck.stage", "Tap the glowing stage to open it."), Validate = v.StagePopupOpen },
                new GuidedTutorialStep { Id = "deck_start_battle", AnchorId = TutorialAnchorIds.CampaignLaunch, Prompt = StringTable.T("tutorial.firstrun.deck.start", "Start the battle. Your saved lineup deploys by itself."), Validate = v.BattleOnScreen },
            });
        }

        /// <summary>Registers the Deck Builder controls under this guide's anchors (by their existing object names). A control that is not active (the other tab's) is never a target.</summary>
        public static void RegisterAnchors(Transform deckCanvas)
        {
            if (deckCanvas == null) return;
            Register(AnchorAutoFill, deckCanvas, "ActionRail", "Btn_Recommended");
            Register(AnchorFormationTab, deckCanvas, null, DeckShellKitTabFormation);
            Register(AnchorLanes, deckCanvas, "FormationTab", "FormationTile_");
            Register(AnchorSave, deckCanvas, "FormationTab", "Btn_SaveFormation");
            Register(AnchorBack, deckCanvas, null, "Btn_Back_Rail");
        }

        /// <summary>CR-576: the campaign side of the lesson. The chapter map's current stage node ("Stage_<id>" wearing the Node_Current piece) and the stage popup's PLAY ("Btn_Play"; "Btn_Launch" on the old map) only exist while the map is open, so they are registered every tick, the same way as the Deck Builder controls.</summary>
        public static void RegisterCampaignAnchors(Transform campaignCanvas)
        {
            if (campaignCanvas == null) return;
            RectTransform play = FindCampaignPlay(campaignCanvas);
            if (play != null) TutorialAnchors.Register(TutorialAnchorIds.CampaignLaunch, play);
            foreach (Transform t in campaignCanvas.GetComponentsInChildren<Transform>(false))
            {
                if (!t.name.StartsWith("Stage_", StringComparison.Ordinal) && !t.name.StartsWith("StageNode_", StringComparison.Ordinal)) continue;
                UnityEngine.UI.Image img = t.GetComponent<UnityEngine.UI.Image>();
                if (img != null && img.sprite != null && img.sprite.name == "Node_Current" && t is RectTransform rt) { TutorialAnchors.Register(AnchorStage, rt); return; }
            }
        }

        public static RectTransform FindCampaignPlay(Transform campaignCanvas)
        {
            if (campaignCanvas == null) return null;
            foreach (Transform t in campaignCanvas.GetComponentsInChildren<Transform>(false))
                if ((t.name == "Btn_Play" || t.name == "Btn_Launch") && t is RectTransform rt) return rt;
            return null;
        }

        private const string DeckShellKitTabFormation = "Tab_Formation";

        private static void Register(string anchorId, Transform canvas, string parentName, string namePrefix)
        {
            Transform scope = canvas;
            if (parentName != null)
            {
                scope = FindByName(canvas, parentName, false);
                if (scope == null) return;
            }
            Transform hit = FindByName(scope, namePrefix, true);
            if (hit is RectTransform rt) TutorialAnchors.Register(anchorId, rt);
        }

        private static Transform FindByName(Transform root, string name, bool prefix)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t != root && (prefix ? t.name.StartsWith(name, StringComparison.Ordinal) : t.name == name)) return t;
            return null;
        }

        /// <summary>True when at least one card sits in the deck: the empty slots are the "DeckSlot_" spacers, so any other sibling in their list is a deck card (all slots filled = no spacer left = true).</summary>
        public static bool DeckHasAnyCard(Transform deckCanvas)
        {
            if (deckCanvas == null) return false;
            Transform first = null; int spacers = 0;
            foreach (Transform t in deckCanvas.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("DeckSlot_", StringComparison.Ordinal)) continue;
                if (first == null) first = t;
                spacers++;
            }
            if (first == null) return true;
            return first.parent != null && first.parent.childCount > spacers;
        }

        public static void ClearAnchors()
        {
            TutorialAnchors.Unregister(AnchorAutoFill); TutorialAnchors.Unregister(AnchorFormationTab); TutorialAnchors.Unregister(AnchorLanes);
            TutorialAnchors.Unregister(AnchorSave); TutorialAnchors.Unregister(AnchorBack); TutorialAnchors.Unregister(AnchorStage);
        }
    }

    /// <summary>Hosts <see cref="FirstRunDeckGuide"/> beside the first-session driver. Every decision is in <see cref="Tick"/> (EditMode cannot run Update), called from <see cref="FirstSessionTutorialDriver.Tick"/>.</summary>
    public sealed class FirstRunDeckGuideRunner
    {
        public GuidedTutorialFlow Flow { get; private set; }
        public GuidedTutorialOverlay Overlay { get; private set; }
        public bool Ended { get; private set; }
        private readonly GameObject _host;
        private string _shownStepId;

        public FirstRunDeckGuideRunner(GameObject host) { _host = host; }

        public void Begin()
        {
            var v = new FirstRunDeckGuideValidators
            {
                DeckHasCards = () => FirstRunDeckGuide.DeckHasAnyCard(DeckCanvas()),
                FormationTabOpen = () => { Transform c = DeckCanvas(); return c != null && FindActive(c, "FormationTab"); },
                DeckSaved = () => GameBootstrap.Instance != null && GameBootstrap.Instance.HasValidConfirmedDeckForNormalBattle(),
                DeckBuilderClosed = () => DeckCanvas() == null,
                BattleOnScreen = () => GameBootstrap.Instance != null && GameBootstrap.Instance.IsBattleOnScreen,
                StagePopupOpen = () => FirstRunDeckGuide.FindCampaignPlay(CampaignCanvas()) != null || (GameBootstrap.Instance != null && GameBootstrap.Instance.IsBattleOnScreen),
            };
            Flow = FirstRunDeckGuide.Build(v);
            Flow.Completed += End; Flow.Skipped += End;
            Overlay = GuidedTutorialOverlay.Begin(_host, Flow);
            Overlay.SetBlocksInput(false);
        }

        private void End() { Ended = true; FirstRunDeckGuide.MarkDone(); FirstRunDeckGuide.ClearAnchors(); }

        private static Transform DeckCanvas()
        {
            GameObject go = GameObject.Find(FirstRunDeckGuide.DeckCanvasName);
            return go != null && go.activeInHierarchy ? go.transform : null;
        }

        private static Transform CampaignCanvas()
        {
            CampaignMapPresenter map = UnityEngine.Object.FindFirstObjectByType<CampaignMapPresenter>();
            GameObject go = map != null ? map.CanvasObjectForTests : null;
            return go != null && go.activeInHierarchy ? go.transform : null;
        }

        private static bool FindActive(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(false)) if (t.name == name) return true;
            return false;
        }

        public void Tick()
        {
            if (Ended || Flow == null || Flow.State != TutorialFlowState.Running || Overlay == null) return;
            FirstRunDeckGuide.RegisterAnchors(DeckCanvas());
            FirstRunDeckGuide.RegisterCampaignAnchors(CampaignCanvas());      // CR-576
            GuidedTutorialStep step = Flow.Current;
            if (step == null) return;
            bool present = TutorialAnchors.TryGet(step.AnchorId, out RectTransform target);
            // Info steps end on Continue; Action steps end as soon as the real state shows them done (the player may have used the control directly).
            if (step.Kind == TutorialStepKind.Action && step.Validate != null && step.Validate() && Flow.NotifyAction(step.AnchorId))
            {
                if (Ended) return;
                step = Flow.Current; if (step == null) return;
                present = TutorialAnchors.TryGet(step.AnchorId, out target);
            }
            if (present)
            {
                if (_shownStepId != step.Id || !Overlay.Visible) { Overlay.SetVisible(true); Overlay.Retarget(); _shownStepId = step.Id; }
            }
            else
            {
                Overlay.SetVisible(false); _shownStepId = null; Overlay.KeepAlive();
            }
        }

        public void Dispose()
        {
            if (Overlay != null) Overlay.CloseNow();
            FirstRunDeckGuide.ClearAnchors();
        }
    }
}
