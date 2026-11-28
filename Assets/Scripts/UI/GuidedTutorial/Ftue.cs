using System.IO;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using UnityEngine;

namespace MyriadOfDragons.UI.GuidedTutorial
{
    /// <summary>
    /// CR-645, P2345: the first-session flow (FTUE). (a) Empire: Win Stage 1-1 (one highlighted Story route); the formation is NOT placed in the battle (owner direction 6): it is taught in the Deck builder FORMATION tab (FirstRunDeckGuide) and the authored squad is already standing when the battle opens, so the route goes straight to (c) tap Battle, (d) after the first result one callout
    /// "Both formations resolve at once" + Continue, (e) on Stage 1-2 the AUTO Formation hint (and the Spells unlock line). Text = StringTable keys ftue.* with English fallbacks. The old 12/7-step route (TutorialRoute.Build) and
    /// its tutorial.stepNN keys stay in the code for tests but are no longer started. Also here: the feature unlock rules (Cards/Formation after 1-1, Spells after 1-2, Quests after 1-3) and the local funnel log.
    /// </summary>
    /// <summary>Destroys its hint canvas after 5 s (real time).</summary>
    public sealed class FtueHintLife : MonoBehaviour
    {
        private float _t;
        private void Update() { _t += Time.unscaledDeltaTime; if (_t > 5f) Destroy(gameObject); }
    }

    /// <summary>P536: a slow scale pulse on a Home entry (the Spells nav icon). Reduced motion: no movement, a static gold outline instead.</summary>
    public sealed class FtuePulse : MonoBehaviour
    {
        private Vector3 _base; private bool _static;
        private void OnEnable()
        {
            _base = transform.localScale; _static = MotionPolicy.ReduceMotion;
            if (_static && GetComponent<UnityEngine.UI.Outline>() == null) { var o = gameObject.AddComponent<UnityEngine.UI.Outline>(); o.effectColor = new Color(1f, 0.85f, 0.35f, 1f); o.effectDistance = new Vector2(4f, -4f); }
        }
        private void Update() { if (!_static) transform.localScale = _base * (1f + 0.10f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f))); }
        private void OnDisable() { transform.localScale = _base; }
    }

    /// <summary>
    /// CR-580 (P580): the Story nav entry as the single dominant entry on Home inside the first-session window, WHEN the FTUE overlay is off (the overlay already highlights it when it is on): 1.25x larger and a gold outline
    /// that pulses (reduced motion: the same outline, static, no scale pulse). Outside the window, or while the overlay shows, it returns to its normal look.
    /// </summary>
    public sealed class FtueStoryFocus : MonoBehaviour
    {
        private Vector3 _orig; private UnityEngine.UI.Outline _ring;

        private void OnEnable() { _orig = transform.localScale; }
        private void OnDisable() { transform.localScale = _orig; if (_ring != null) _ring.enabled = false; }

        private static bool OverlayOn()
        {
            var d = FirstSessionTutorial.Current;
            return d != null && !d.Ended && d.Overlay != null && d.Overlay.Visible;
        }

        private void Update()
        {
            bool focus = Ftue.InWindow && !OverlayOn();
            if (_ring == null)
            {
                _ring = GetComponent<UnityEngine.UI.Outline>();
                if (_ring == null && focus) { _ring = gameObject.AddComponent<UnityEngine.UI.Outline>(); _ring.effectDistance = new Vector2(5f, -5f); }
            }
            if (_ring != null) _ring.enabled = focus;
            if (!focus) { transform.localScale = _orig; return; }
            float k = Mathf.Sin(Time.unscaledTime * 3.0f) * 0.5f + 0.5f;
            bool still = MotionPolicy.ReduceMotion;
            transform.localScale = _orig * (still ? 1.25f : 1.25f + 0.06f * k);
            if (_ring != null) _ring.effectColor = new Color(1f, 0.85f, 0.35f, still ? 1f : 0.55f + 0.45f * k);
        }
    }

    public static class Ftue
    {
        public const string FunnelFile = "ftue_funnel.log";

        // ---------------------------------------------------------------- text
        public static string Step1 => StringTable.T("ftue.step1", "Win Stage 1-1. Tap the glowing Story route.");
        public static string Step3 => StringTable.T("ftue.step3", "Tap Battle when your formation is ready.");
        public static string CalloutSimultaneous => StringTable.T("ftue.callout.simultaneous", "Both formations resolve at once.");
        public static string HintAuto => StringTable.T("ftue.hint.auto", "AUTO fills a valid formation. You can adjust it.");
        public static string Skip => StringTable.T("ftue.skip", "Skip");
        public static string Continue => StringTable.T("ftue.continue", "Continue");
        public static string SpellsUnlocked => StringTable.T("ftue.spells_unlocked", "Spells unlocked");
        public static string TavernUnlocked => StringTable.T("ftue.tavern_unlocked", "Tavern unlocked: send heroes on missions from Vanguard");      // CR-1567

        // ---------------------------------------------------------------- unlock rules (pure)
        public enum Feature { Cards, Spells, Quests, Tavern }      // CR-1567: Tavern (the Missions & Cargo tile of Vanguard) opens with Quests, after Stage 1-3

        /// <summary>The dev tour and the demo reel open every screen: they set this so the gates never hide a route they walk.</summary>
        public static bool BypassGates;

        /// <summary>The campaign stage whose win opens the feature: Cards and Formation after 1-1, Spells after 1-2, Quests after 1-3.</summary>
        public static string StageFor(Feature f) => f == Feature.Cards ? "1-1" : f == Feature.Spells ? "1-2" : "1-3";      // Quests and Tavern: 1-3

        /// <summary>A stage counts as won when its first-clear reward is claimed or the following stage is unlocked.</summary>
        public static bool Won(PlayerProfile p, string stageId)
        {
            if (p == null || string.IsNullOrEmpty(stageId)) return false;
            if (p.claimedStageRewardIds != null && p.claimedStageRewardIds.Contains(stageId)) return true;
            string next = CampaignMapPresenter.GetNextStageId(stageId);
            return !string.IsNullOrEmpty(next) && p.unlockedStageIds != null && p.unlockedStageIds.Contains(next);
        }

        /// <summary>CR-574 (P574): the first-session window: from the first launch until Stage 1-3 is won (the same point Quests open and the reopen hints stop). BS-8: one objective, no Shop / Pass / Guild / social prompts in it. Home hides its badges and the chat ticker while this is true.</summary>
        private static bool Open => BypassGates || MyriadOfDragons.Metagame.ReleaseFlags.BetaUnlockAllEnabled;      // P2506: beta_unlock_all reads every first-session lock as open
        public static bool InWindow => !Open && Application.isPlaying && !Won(SaveManager.SaveData, StageFor(Feature.Quests));

        public static bool IsLocked(Feature f) => !Open && Application.isPlaying && !Won(SaveManager.SaveData, StageFor(f));

        // ---------------------------------------------------------------- funnel
        private static readonly System.Collections.Generic.HashSet<string> Logged = new System.Collections.Generic.HashSet<string>();
        private static float _t0 = -1f;

        /// <summary>"[FUNNEL] t=seconds step=name" once per step per session, to the log AND to persistentDataPath/ftue_funnel.log (telemetry is off in the closed test). t is seconds since the first funnel event (launch).</summary>
        public static void Funnel(string step)
        {
            if (string.IsNullOrEmpty(step) || !Logged.Add(step)) return;
            float now = Time.realtimeSinceStartup; if (_t0 < 0f) _t0 = now;
            string line = "[FUNNEL] t=" + (now - _t0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " step=" + step;
            Debug.Log(line);
            try { File.AppendAllText(Path.Combine(Application.persistentDataPath, FunnelFile), System.DateTime.UtcNow.ToString("o") + " " + line + System.Environment.NewLine); } catch (System.Exception) { }
        }

        /// <summary>True while the first-session flow runs on its Formation step (the Story route is done, no battle yet): the hand shows its first three cards highlighted.</summary>
        public static bool SuggestHandCards
        {
            get
            {
                var d = FirstSessionTutorial.Current; if (d == null || d.Ended || d.Flow == null) return false;
                var st = d.Flow.Current; return st != null && (st.Id == "ftue_step2" || st.Id == "ftue_step3");
            }
        }

        /// <summary>P461: the hints come back only when Formation, Spells or Deck are REOPENED, and only inside the first-session window (until Stage 1-3 is won). kind = "deck", "formation" or "spells". A small line at the bottom centre for 5 s.</summary>
        public static void ShowReopenHint(string kind)
        {
            if (BypassGates || !Application.isPlaying || Won(SaveManager.SaveData, StageFor(Feature.Quests))) return;
            if (!FirstSessionTutorial.Finished) return;      // the first showing is the tutorial's own; this is the repeat
            string text = kind == "spells" ? StringTable.T("ftue.hint.spells", "When the spell refreshes, tap it.") : HintAuto;
            var go = new GameObject("FtueHintCanvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            Canvas cv = go.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 900;
            var sc = go.GetComponent<UnityEngine.UI.CanvasScaler>(); sc.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 0.5f;
            var tg = new GameObject("Hint", typeof(RectTransform), typeof(UnityEngine.UI.Text)); tg.transform.SetParent(go.transform, false);
            var rt = (RectTransform)tg.transform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 0f); rt.anchoredPosition = new Vector2(0f, 56f); rt.sizeDelta = new Vector2(1100f, 48f);
            var t = tg.GetComponent<UnityEngine.UI.Text>(); t.font = MyriadOfDragons.UI.BodyFont.Regular(); t.fontSize = 26; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.color = new Color(1f, 0.92f, 0.65f); t.text = text; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = 26;
            var sh = tg.AddComponent<UnityEngine.UI.Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(2f, -2f);
            go.AddComponent<FtueHintLife>();
            Debug.Log("[FTUE] reopen hint kind=" + kind + " text=" + text);
        }

        /// <summary>CR-1571: one short line at the bottom centre for 5 s (the battle coach's "not this time"); never blocks.</summary>
        public static void ShowLine(string text)
        {
            if (!Application.isPlaying || string.IsNullOrEmpty(text)) return;
            var go = new GameObject("FtueHintCanvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            Canvas cv = go.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 900;
            var sc = go.GetComponent<UnityEngine.UI.CanvasScaler>(); sc.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 0.5f;
            var tg = new GameObject("Hint", typeof(RectTransform), typeof(UnityEngine.UI.Text)); tg.transform.SetParent(go.transform, false);
            var rt = (RectTransform)tg.transform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 0f); rt.anchoredPosition = new Vector2(0f, 56f); rt.sizeDelta = new Vector2(1100f, 48f);
            var t = tg.GetComponent<UnityEngine.UI.Text>(); t.font = MyriadOfDragons.UI.BodyFont.Regular(); t.fontSize = 26; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.color = new Color(1f, 0.92f, 0.65f); t.text = text; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = 26;
            var sh = tg.AddComponent<UnityEngine.UI.Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(2f, -2f);
            go.AddComponent<FtueHintLife>();
        }

        // ---------------------------------------------------------------- Spells pulse (P536)
        public const string SpellsOpenedKey = "mod.ftue.spells_opened";

        /// <summary>True from the first Home after Stage 1-2 is won until the Spells screen is opened once (a device flag in PlayerPrefs: no save shape change).</summary>
        public static bool ShouldPulseSpells => !BypassGates && Application.isPlaying && PlayerPrefs.GetInt(SpellsOpenedKey, 0) == 0 && Won(SaveManager.SaveData, StageFor(Feature.Spells));

        public static void MarkSpellsOpened()
        {
            if (PlayerPrefs.GetInt(SpellsOpenedKey, 0) == 1) return;
            PlayerPrefs.SetInt(SpellsOpenedKey, 1); PlayerPrefs.Save(); Funnel("spells_opened");
        }

        public static void ResetForTests() { Logged.Clear(); _t0 = -1f; }

        // ---------------------------------------------------------------- route
        /// <summary>The last step shows only while Stage 1-2 is on screen (the AUTO Formation hint).</summary>
        public const string StepAuto = "ftue_auto";
        public const string StepMapStage = "ftue_map_stage", StepMapPlay = "ftue_map_play";

        /// <summary>The five-step route on the real validators.</summary>
        public static GuidedTutorialFlow BuildRoute(TutorialRouteValidators v, bool mapSteps = false)
        {
            v = v ?? new TutorialRouteValidators();
            var steps = new System.Collections.Generic.List<GuidedTutorialStep>
            {
                new GuidedTutorialStep { Id = "ftue_step1", AnchorId = TutorialAnchorIds.EmpireStory, Prompt = Step1, Validate = v.StoryOpened, SuccessFeedback = "" },
            };
            if (mapSteps)
            {
                // CR-536 (P536): the deck guide is off (a deck and a saved formation already exist, e.g. a restored save) and Stage 1-1 is unwon: the route itself points at the stage node, then PLAY
                steps.Add(new GuidedTutorialStep { Id = StepMapStage, AnchorId = TutorialAnchorIds.CampaignStage1_1, Prompt = StringTable.T("tutorial.firstrun.deck.stage", "Tap the glowing stage to open it."), Validate = v.StageSelected, SuccessFeedback = "" });
                steps.Add(new GuidedTutorialStep { Id = StepMapPlay, AnchorId = TutorialAnchorIds.CampaignLaunch, Prompt = StringTable.T("tutorial.firstrun.deck.start", "Start the battle. Your saved lineup deploys by itself."), Validate = v.LaunchAccepted, SuccessFeedback = "" });
            }
            steps.AddRange(new[]
            {
                new GuidedTutorialStep { Id = "ftue_step3", AnchorId = TutorialAnchorIds.BattleButton, Prompt = Step3, Validate = v.BattleStarted, SuccessFeedback = "" },
                new GuidedTutorialStep { Id = "ftue_callout", AnchorId = TutorialAnchorIds.BattleResultContinue, Prompt = CalloutSimultaneous, Kind = TutorialStepKind.Info, SuccessFeedback = "" },
                new GuidedTutorialStep { Id = StepAuto, AnchorId = TutorialAnchorIds.FormationAutoFormation, Prompt = HintAuto, Kind = TutorialStepKind.Info, SuccessFeedback = SpellsUnlocked },
            });
            return new GuidedTutorialFlow(steps, false);
        }
    }
}
