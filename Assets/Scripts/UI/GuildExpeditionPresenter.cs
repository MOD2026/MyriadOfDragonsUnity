using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Data;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Guild Expedition shell wired to <see cref="IGuildExpeditionGateway"/>.
    /// Objective ids / milestone thresholds mirror the deployed CloudCode scaffold catalog
    /// (StaticExpeditionManifest + §5.1 bands) — not a tuned production week manifest.
    /// </summary>
    public class GuildExpeditionPresenter : MonoBehaviour
    {
        public const string CanvasName = "GuildExpeditionCanvas";

        /// <summary>Open/close canvas fade duration (seconds). Reduced motion / EditMode snap to zero.</summary>
        public const float TransitionDurationSeconds = 0.18f;

        /// <summary>Server scaffold objective ids (CloudCode StaticExpeditionManifest).</summary>
        public static readonly string[] ScaffoldObjectiveIds =
        {
            "scout.revealEnemyDeck",
            "scout.winWithInfoHandicap",
            "scout.defeatMarkedTarget",
            "supply.cooperativeDelivery",
            "supply.protectFormation",
            "assault.clearFormation",
            "assault.defeatObstacle",
            "builder.focusComplete",
            "raid.phaseOne",
            "raid.phaseTwo",
            "raid.phaseThree",
        };

        /// <summary>Player-facing objective labels (ST-GUILD-EXPEDITION-COPY-001 / WH-UI-GUILD-EXPEDITION-COPY-001).
        /// Index-aligned with <see cref="ScaffoldObjectiveIds"/> — ids unchanged.</summary>
        public static readonly string[] PlayerFacingObjectiveLabels =
        {
            StringTable.T("guildexpeditionpresenter.enemy_deck_revealed", "Enemy Deck Revealed"),
            StringTable.T("guildexpeditionpresenter.victory_without_full_intelligence", "Victory Without Full Intelligence"),
            StringTable.T("guildexpeditionpresenter.marked_target_defeated", "Marked Target Defeated"),
            StringTable.T("guildexpeditionpresenter.joint_supply_delivery", "Joint Supply Delivery"),
            StringTable.T("guildexpeditionpresenter.formation_protected", "Formation Protected"),
            StringTable.T("guildexpeditionpresenter.enemy_formation_cleared", "Enemy Formation Cleared"),
            StringTable.T("guildexpeditionpresenter.obstacle_defeated", "Obstacle Defeated"),
            StringTable.T("guildexpeditionpresenter.focus_completed", "Focus Completed"),
            StringTable.T("guildexpeditionpresenter.raid_first_phase", "Raid: First Phase"),
            StringTable.T("guildexpeditionpresenter.raid_second_phase", "Raid: Second Phase"),
            StringTable.T("guildexpeditionpresenter.raid_final_phase", "Raid: Final Phase"),
        };

        /// <summary>Index of the longest provisional label (tile-fit regression target).</summary>
        public const int LongestObjectiveLabelIndex = 1;

        /// <summary>Project caption floor for objective tiles — do not shrink below this.</summary>
        public const int ObjectiveTileLabelFontSize = 22;
        private static readonly Color ObjLight = new Color(0.97f, 0.93f, 0.80f, 1f);

        /// <summary>Server §5.1 personal milestone bands (Guild Contribution only).</summary>
        public static readonly int[] MilestoneThresholds = { 100, 250, 400, 700, 1000 };

        /// <summary>CR-572 (locked by BS-DECISIONS-4): attempts are 3 per UTC day, banked up to 6 (the deployed module's rule).</summary>
        public const int AttemptsPerDay = 3, MaxBankedAttempts = 6;

        /// <summary>Player-facing milestone labels — index-aligned with <see cref="MilestoneThresholds"/>.</summary>
        public static readonly string[] PlayerFacingMilestoneLabels =
        {
            StringTable.T("guildexpeditionpresenter.first_milestone", "First Milestone"),
            StringTable.T("guildexpeditionpresenter.second_milestone", "Second Milestone"),
            StringTable.T("guildexpeditionpresenter.third_milestone", "Third Milestone"),
            StringTable.T("guildexpeditionpresenter.fourth_milestone", "Fourth Milestone"),
            StringTable.T("guildexpeditionpresenter.final_milestone", "Final Milestone"),
        };

        private GameObject _canvasObj;
        private CanvasGroup _canvasGroup;
        private Action _onBack;
        private Text _statusText;
        private Text _detailsText;
        private IGuildExpeditionGateway _gateway;
        private CancellationTokenSource _cts;
        private CancellationTokenSource _transitionCts;
        private Task _openTransitionTask = Task.CompletedTask;
        private bool _backInFlight;
        private bool _backFadeCompletedBeforeTeardown;
        private string _selectedObjectiveId;
        private int _selectedObjectiveIndex;
        private int _selectedMilestone = 100;
        private bool _busy;
        private readonly HashSet<string> _completedObjectives = new HashSet<string>();
        private Transform _objectiveGrid, _ladderPanelTf;
        private Transform _milestoneStrip;
        private Text _objectiveSelectorLabel;
        private bool _actionsGateOpen;
        private Text _feedbackText;
        private int _attemptsRemaining = -1;      // -1 = not known yet
        private int _totalPoints;
        private readonly HashSet<int> _claimedMilestones = new HashSet<int>();

        // Bumped on every teardown: a Back that was mid-fade when its screen was torn down or rebuilt must
        // not then tear down (or call back for) the screen that replaced it.
        private int _generation;

        // Server-compatible request protection (optional; only used when the gateway is an
        // IGuildExpeditionRequestGateway - legacy gateways and test fakes are called exactly as before).
        // The generations are what THIS screen believes is current, captured when it was built.
        private Func<DateTime> _utcNow = () => DateTime.UtcNow;
        private string _dayGeneration;
        private string _weekGeneration;
        // A consume that has not had a definitive server answer keeps its id, so a retry is a replay, not a second spend.
        private string _pendingConsumeId;
        private IGuildExpeditionGateway _pendingConsumeGateway;

        public void SetUtcNowForTests(Func<DateTime> utcNow) => _utcNow = utcNow ?? (() => DateTime.UtcNow);
        public string PendingConsumeRequestIdForTests => _pendingConsumeId;
        public string ExpectedDayGenerationForTests => _dayGeneration;
        public string ExpectedWeekGenerationForTests => _weekGeneration;

        public GameObject CanvasObjectForTests => _canvasObj;
        public bool BusyForTests => _busy;

        /// <summary>True while any cached reference into the built screen is still held. Torn down: false.</summary>
        public bool HoldsScreenReferencesForTests =>
            _canvasObj != null || _canvasGroup != null || _statusText != null || _detailsText != null
            || _objectiveGrid != null || _milestoneStrip != null || _objectiveSelectorLabel != null || _feedbackText != null;
        public float CanvasAlphaForTests => _canvasGroup != null ? _canvasGroup.alpha : -1f;
        public bool BackFadeCompletedBeforeTeardownForTests => _backFadeCompletedBeforeTeardown;
        public string StatusTextForTests => _statusText != null ? _statusText.text : null;
        public string SelectedObjectiveIdForTests => _selectedObjectiveId;
        public int SelectedMilestoneForTests => _selectedMilestone;

        /// <summary>Test hook: the milestone chips are not buttons, so selection is driven here.</summary>
        public void SelectMilestoneForTests(int threshold)
        {
            int idx = System.Array.IndexOf(MilestoneThresholds, threshold);
            if (idx < 0) return;
            _selectedMilestone = threshold;
            RefreshDetails();
            RefreshMilestoneDisplays();
            SetStatus(StringTable.F("guildexpeditionpresenter.status_milestone", "Milestone: {0}", PlayerFacingMilestoneLabels[idx]));
        }

        /// <summary>Reduced motion collapses requested seconds to 0; otherwise preserves non-negative duration.</summary>
        public static float ResolveTransitionDurationSeconds(float requestedSeconds, bool reduceMotion) =>
            reduceMotion ? 0f : Mathf.Max(0f, requestedSeconds);

        public void Initialize(Action onBack, IGuildExpeditionGateway gateway = null)
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Guild)) { onBack?.Invoke(); return; } // CR-71 / CR-424: the master switch AND the Guild module: release build: no social / network screen, no gateway built, no network call
            _onBack = onBack;
            IGuildExpeditionGateway resolved;
            if (MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled)
                resolved = gateway ?? new SandboxExpeditionGateway(() => _utcNow());      // owner pass: the sandbox gateway scores the five milestones reachable (the plain demo gateway awards 1 point an objective, so no milestone could ever be claimed)
#if MOD_DEMO_DATA
            else
                resolved = gateway ?? new SandboxExpeditionGateway(() => _utcNow());
#else
            else
                resolved = gateway ?? new UnityCloudCodeGuildExpeditionGateway();
#endif
            if (!ReferenceEquals(resolved, _pendingConsumeGateway)) _pendingConsumeId = null;
            _pendingConsumeGateway = resolved;
            _gateway = resolved;
            // Deferred-feature gate (real bug fix, CC 2026-08-27): unlike Guild Hall/Mail, this
            // presenter's default gateway is a REAL, deployed CloudCode module
            // (nonprod-validation - see GuildExpeditionGateway.cs), so a real player reaching
            // this screen previously got raw backend failure text ("Consume failed: unknown")
            // instead of an honest "not live yet" message. Same refuse-before-any-real-call
            // pattern as GuildHallEntryOpenValues. An explicitly injected gateway (tests, the
            // UiScreenRegistry geometry harness never presses these buttons) is a deliberate
            // wiring check, not a live player path, and bypasses the gate - the only production
            // call site (GuildHallEntryPresenter.OpenGuildExpedition) never injects one.
#if MOD_DEMO_DATA
            _actionsGateOpen = true; // the demo gateway is in memory: actions are safe to offer
#else
            _actionsGateOpen = gateway != null || MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled || GuildExpeditionOpenValues.AreActionsConfigured;      // the sandbox runs on the in-memory gateway: its actions are safe to offer
#endif
            // CR-572: the sandbox state lives on the device: reopening the screen shows the banked attempts, the points, the scored objectives and the claimed milestones of this UTC day / ISO week
            _completedObjectives.Clear(); _claimedMilestones.Clear(); _totalPoints = 0; _attemptsRemaining = -1;
            if (resolved is SandboxExpeditionGateway sandboxGw)
            {
                _attemptsRemaining = sandboxGw.Banked; _totalPoints = sandboxGw.TotalPoints;
                foreach (string id in sandboxGw.ScoredIds) _completedObjectives.Add(id);
                foreach (int t in sandboxGw.ClaimedThresholds) _claimedMilestones.Add(t);
            }
            _selectedObjectiveIndex = 0;
            _selectedObjectiveId = ScaffoldObjectiveIds[0];
            _selectedMilestone = MilestoneThresholds[0];
            BuildUI();
            if (_canvasObj != null) { VanguardHowTo.Attach(_canvasObj.transform, VanguardMode.GuildExpedition); { Transform help = _canvasObj.transform.Find(VanguardHowTo.HelpButtonName); if (help != null) Guild3D.PlaceTopLeft((RectTransform)help, 1346f, 38f, 56f, 56f); }      /* P2652: the "?" docks in the header row, right of the banner */ Debug.Log("[ROUNDC] C15 GuildExpedition how-to " + (_canvasObj.transform.Find(VanguardHowTo.HelpButtonName) != null ? "ok" : "MISSING")); }      // CR-616 (C15): a short how-to per Vanguard mode, the same card as the other four
#if MOD_DEMO_DATA
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(_canvasObj != null ? _canvasObj.transform : null, _gateway is MyriadOfDragons.Metagame.DemoData.IDemoDataSource);
            Transform demoTag = _canvasObj != null ? _canvasObj.transform.Find(MyriadOfDragons.Metagame.DemoData.DemoDataTag.TagName) : null;
            if (demoTag != null) // WH-21: top-right corner inside the safe area, never over the title
            {
                var tr = (RectTransform)demoTag;
                tr.anchorMin = tr.anchorMax = new Vector2(1f, 1f);
                tr.pivot = new Vector2(1f, 1f);
                tr.anchoredPosition = new Vector2(-56f, -40f);
            }
#endif
            ScreenInputGuard.Apply(_canvasObj);
        }

        public Task<GuildExpeditionAttemptResult> ConsumeAttemptForTests() => ConsumeAttemptAsync();

        public Task<GuildExpeditionObjectiveResult> SubmitSelectedObjectiveForTests() =>
            SubmitObjectiveAsync(_selectedObjectiveId);

        public Task<GuildExpeditionMilestoneResult> ClaimSelectedMilestoneForTests() =>
            ClaimMilestoneAsync(_selectedMilestone);

        private void BuildUI()
        {
            TeardownUI();
            _cts = new CancellationTokenSource();
            CaptureGenerations();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            // Honor Settings Reduced Motion before open fade / interaction polish.
            PlayerSettingsService.ApplyFromProfile(SaveManager.SaveData);

            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            canvas.sortingOrder = 41;

            Color shellFallback = new Color(0.07f, 0.09f, 0.11f, 1f);
            GameObject backing = new GameObject("BackgroundBacking", typeof(RectTransform), typeof(Image));
            backing.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(backing.GetComponent<RectTransform>());
            Image backingImg = backing.GetComponent<Image>();
            backingImg.color = new Color(shellFallback.r, shellFallback.g, shellFallback.b, 1f);
            backingImg.raycastTarget = false;

            GameObject bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(bg.GetComponent<RectTransform>());
            if (RuntimeBackdropLibrary.TryBindOpaqueBackground(bg.GetComponent<Image>(), BackdropFolder, BackdropFolder,
                    overlayName: AtmosphereName, overlayAlpha: AtmosphereAlpha))
            {
                // The registered backdrop replaces the legacy shell raster; the opaque backing fill beneath it is the
                // superseded layer and is deactivated (kept in the hierarchy so existing structure pins still hold).
                backing.SetActive(false);
            }
            else GuildExpeditionUiLibrary.ApplyFullscreenShell(bg.GetComponent<Image>(), shellFallback);

            BuildHeader();
            BuildBody();
            // Enlarged Back (200x72) can geometrically kiss ExpeditionPanel; keep the whole header
            // above the body so Back is never painted under panel art (layout paint-order).
            Transform header = _canvasObj.transform.Find("GuildExpeditionHeader");
            if (header != null) header.SetAsLastSibling();
            ApplyBackdropOpacityRules();
            RefreshDetails();
            BeginOpenTransition();
        }

        public const string BackdropFolder = "GuildExpedition";
        public const string AtmosphereName = "GuildExpedition_Atmosphere_Overlay_1920x1080";
        public const float AtmosphereAlpha = 0.32f;
        public const float ContentFillMaxAlpha = 0.18f;
        public const float StateWellMaxAlpha = 0.22f;
        public const float ShellFillMaxAlpha = 0.18f;

        public static bool RegisteredBackdropBound => RuntimeBackdropLibrary.LoadBackdrop(BackdropFolder, BackdropFolder) != null;

        /// <summary>The legacy opaque expedition board is capped to the frozen content-fill alpha and never takes taps.</summary>
        private void ApplyBackdropOpacityRules()
        {
            if (_canvasObj == null || !RegisteredBackdropBound) return;
            Transform board = _canvasObj.transform.Find("ExpeditionPanel");
            Image img = board != null ? board.GetComponent<Image>() : null;
            if (img != null)
            {
                Color c = img.color;
                img.color = new Color(c.r, c.g, c.b, Mathf.Min(c.a, ContentFillMaxAlpha));
                img.raycastTarget = false;
            }
            // Frozen caps: shell content fill (the board) 0.18; runtime state wells - objective wells - and the header
            // fill/scrim 0.22. Only fills are capped: runtime text stays fully opaque and layout is untouched. Controls
            // (Selectable) keep their own alpha.
            Transform headerRoot = _canvasObj.transform.Find("GuildExpeditionHeader");
            foreach (Image fill in _canvasObj.GetComponentsInChildren<Image>(true))
            {
                if (fill == img || fill.GetComponentInParent<Selectable>() != null) continue;
                bool objectiveWell = (fill.name.StartsWith("Objective_") && fill.sprite == null) || fill.name == "DetailFrame" || fill.name == "ObjectiveSelectorSurface";      // an objective row wears kit art (opaque, readable); only a flat fallback fill is capped
                bool header = headerRoot != null && fill.transform.IsChildOf(headerRoot);
                if (!objectiveWell && !header && fill.name != "BackgroundBacking") continue;
                Color c = fill.color;
                // Header/shell fills 0.18; local state/detail surfaces 0.22. A Back visual keeps its own styling.
                float cap = header && fill.name != "BackVisual" ? ShellFillMaxAlpha : StateWellMaxAlpha;
                if (fill.name == "BackVisual" || fill.transform.parent.name == "BackVisual") continue;
                fill.color = new Color(c.r, c.g, c.b, Mathf.Min(c.a, cap));
            }
        }

        public Task WaitForOpenTransitionForTests() => _openTransitionTask ?? Task.CompletedTask;

        public Task PressBackForTests() => HandleBackAsync();

        private void BeginOpenTransition()
        {
            if (_canvasObj == null) return;
            _canvasGroup = _canvasObj.GetComponent<CanvasGroup>();
            if (_canvasGroup == null)
                _canvasGroup = _canvasObj.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = true;
            _canvasGroup.interactable = true;
            _openTransitionTask = FadeCanvasToAsync(1f);
        }

        private async Task HandleBackAsync()
        {
            if (_backInFlight) return;
            _backInFlight = true;
            _backFadeCompletedBeforeTeardown = false;
            int generation = _generation;
            try
            {
                await FadeCanvasToAsync(0f).ConfigureAwait(true);
                if (generation != _generation) return; // torn down/rebuilt mid-fade: nothing left to close
                _backFadeCompletedBeforeTeardown =
                    _canvasObj != null && _canvasGroup != null && Mathf.Approximately(_canvasGroup.alpha, 0f);
                Action onBack = _onBack;
                TeardownUI();
                onBack?.Invoke();
            }
            finally
            {
                _backInFlight = false;
            }
        }

        private async Task FadeCanvasToAsync(float targetAlpha)
        {
            CancelActiveTransition();
            if (_canvasGroup == null) return;

            _transitionCts = new CancellationTokenSource();
            CancellationToken ct = _transitionCts.Token;
            float duration = ResolveTransitionDurationSeconds(
                TransitionDurationSeconds, MotionPolicy.ReduceMotion);
            float startAlpha = _canvasGroup.alpha;

            // EditMode cannot drive frame-timed fades; reduced motion also snaps immediately.
            if (duration <= 0f || !Application.isPlaying)
            {
                if (!ct.IsCancellationRequested)
                    _canvasGroup.alpha = targetAlpha;
                return;
            }

            float elapsed = 0f;
            try
            {
                while (elapsed < duration)
                {
                    ct.ThrowIfCancellationRequested();
                    elapsed += Time.unscaledDeltaTime;
                    float u = Mathf.Clamp01(elapsed / duration);
                    _canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, u);
                    await Task.Yield();
                }

                if (!ct.IsCancellationRequested)
                    _canvasGroup.alpha = targetAlpha;
            }
            catch (OperationCanceledException)
            {
                // Teardown / duplicate cancel — safe no-op.
            }
        }

        private void CancelActiveTransition()
        {
            if (_transitionCts == null) return;
            try { _transitionCts.Cancel(); }
            catch (ObjectDisposedException) { /* already disposed */ }
            _transitionCts.Dispose();
            _transitionCts = null;
        }

        private void BuildHeader()
        {
            GameObject topBar = new GameObject("GuildExpeditionHeader", typeof(RectTransform), typeof(Image));
            topBar.transform.SetParent(_canvasObj.transform, false);
            Image topBg = topBar.GetComponent<Image>();
            // WH-62: the header is the Expedition_Frame of GuildResearchExpedition3DV1 (sliced), not a flat fill with a scrim
            topBg.sprite = null; topBg.color = Color.clear; // WH-65: the mock has no header plate (the title stands on the scene)
            topBg.raycastTarget = false;
            DestroyImmediate(topBg); // a pure container: the title is not inside any plate
            SetNorm(topBar.GetComponent<RectTransform>(), 0f, 0.90f, 1f, 1f);

            Button sharedBack = UiBackButton.Create(topBar.transform, () => _ = HandleBackAsync());
            Guild3D.SkinBack(sharedBack, Guild3D.ResearchExpedition, "Expedition_Close_Button"); // WH-64: the 3D kit close piece on the Guild screens

            Text title = UISharedFoundation.CreateText(topBar.transform, "Title", StringTable.T("guildexpeditionpresenter.guild_expedition", "GUILD EXPEDITION"),
                UITextRole.Display, TextAnchor.MiddleCenter, Color.white, true,
                new Vector2(720f, 48f));
            title.font = GuildKit.Bold;
            title.fontSize = 36;
            title.fontStyle = FontStyle.Normal;
            title.color = GuildKit.Gold;
            title.verticalOverflow = VerticalWrapMode.Truncate;
            title.raycastTarget = false;
            // Header bands separated (WH-UI-GUILD-EXPEDITION-HEADER-001): prior Title
            // (0.22-0.78) overlapped StatusLine (0.72-0.98) by ~115px — Friends/Chat pattern.
            SetNorm(title.rectTransform, 0.125f, 0.04f, 0.52f, 0.96f); // owner 2026-11-08: ONE line (it wrapped to two huge lines over the sky), starting right of the close button (x >= 276 px)
            title.alignment = TextAnchor.MiddleLeft; title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.resizeTextForBestFit = false; title.fontSize = 36;
            title.gameObject.SetActive(false);      // CR-574: the title is written on the two ribbons of the GE_Header_Banner (GUILD | crest | EXPEDITION); this object stays as the read-back
            foreach (var half in new[] { (name: "TitleLeft", text: StringTable.T("guildexpeditionpresenter.title_left", "GUILD"), x: 698f, w: 188f), (name: "TitleRight", text: StringTable.T("guildexpeditionpresenter.title_right", "EXPEDITION"), x: 1030f, w: 196f) })
            {
                Text t = GuildKit.Label(topBar.transform, half.name, half.text, half.x, 28f, half.w, 62f, 28, TextAnchor.MiddleCenter, new Color(0.98f, 0.93f, 0.78f), true);
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.resizeTextForBestFit = false; t.fontSize = 28;
                UISharedFoundation.ApplyTextShadow(t);
            }

            _statusText = UISharedFoundation.CreateText(topBar.transform, "StatusLine",
                _actionsGateOpen ? string.Empty : GuildExpeditionOpenValues.PlayerStatus,      // R4: no floating "Ready." text
                UITextRole.Caption, TextAnchor.MiddleRight, Color.white, true,
                new Vector2(420f, 40f));
            _statusText.font = GuildKit.Regular;
            _statusText.fontSize = 22;
            _statusText.fontStyle = FontStyle.Normal;
            _statusText.color = GuildKit.Ivory;
            _statusText.horizontalOverflow = HorizontalWrapMode.Wrap; _statusText.verticalOverflow = VerticalWrapMode.Truncate;      // CR-585: wrap and best-fit inside its band (the long "not live yet" line ran out of it)
            _statusText.resizeTextForBestFit = false;
            _statusText.raycastTarget = false;
            // The DEMO DATA tag owns the top-right corner (x 1596-1816 of 1920), so the status line sits left of it and never under it.
#if MOD_DEMO_DATA
            SetNorm(_statusText.rectTransform, 0.71f, 0.10f, 0.82f, 0.90f);      // CR-585: the DEMO tag owns x 1596-1816; the status line ends before it (it ran under it)
#else
            SetNorm(_statusText.rectTransform, 0.71f, 0.10f, 0.97f, 0.90f);      // CR-574: right of the banner
#endif

            // Keep Back above title/status for input priority on 1920x1080.
            sharedBack.transform.SetAsLastSibling();
        }

        // CR-574: the Expedition screen bound to the GuildPieces4DV2/Expedition art (GE_*), 1920x1080 px, top-left origin. Three columns, each a GE_*_Panel_Empty (9-sliced by its imported borders):
        // the 11 objectives (GE_Row_*), the selected-objective card with its stats strip and the two action buttons (GE_Detail_Panel_Empty, GE_Stats_Strip, GE_Pill_*, GE_Button_*),
        // and the milestone ladder 100 / 250 / 400 / 700 / 1000 (GE_Ladder_Row_*) with CLAIM MILESTONE. The banner (GE_Header_Banner) carries the title, the map table (GE_Map_Table) sits under the panels.
        private const string GeFolder = "UI/GuildPieces4DV2/Expedition/";
        private static Sprite Ge(string piece)
        {
            Sprite primary = Resources.Load<Sprite>(GeFolder + piece);
            if (primary != null) return primary;
            string fallback = piece switch
            {
                "GE_Button_Blue_Normal" => "Expedition_Button_Green_Normal",
                "GE_Button_Blue_Pressed" => "Expedition_Button_Green_Pressed",
                "GE_Button_Gold_Normal" => "Expedition_Button_Green_Normal",
                "GE_Button_Gold_Pressed" => "Expedition_Button_Green_Pressed",
                "GE_Button_Green_Normal" => "Expedition_Button_Green_Normal",
                "GE_Button_Green_Pressed" => "Expedition_Button_Green_Pressed",
                "GE_Button_Blue_Disabled" => "Expedition_Button_Grey_Disabled",
                "GE_Button_Gold_Disabled" => "Expedition_Button_Grey_Disabled",
                "GE_Button_Green_Disabled" => "Expedition_Button_Grey_Disabled",
                _ => null
            };
            return fallback == null ? null : Resources.Load<Sprite>("UI/GuildResearchExpedition3DV1/pieces/" + fallback);
        }
        private const float PanY = 120f, PanH = 940f;
        private const float ObjX = 50f, ObjW = 600f, DetX = 670f, DetW = 740f, LadX = 1430f, LadW = 440f;
        private static readonly Color Ink = new Color(0.20f, 0.13f, 0.06f, 1f);
        private static readonly Color InkDim = new Color(0.34f, 0.30f, 0.26f, 1f);
        /// <summary>Points an objective scores: the sandbox gateway's own weights in the closed test, the deployed CloudCode table otherwise (the number shown is the number the call awards).</summary>
        private static readonly int[] SandboxWeights = { 80, 100, 120, 90, 110, 100, 130, 70, 150, 180, 200 };
        private static readonly int[] ServerObjectivePoints = { 40, 60, 80, 50, 70, 90, 100, 60, 120, 150, 200 };
        /// <summary>Guild Contribution a milestone pays: the sandbox grants threshold / 10, the deployed module its bands 25 / 35 / 40 / 45 / 55.</summary>
        private static readonly int[] ServerMilestoneGc = { 25, 35, 40, 45, 55 };
        private bool SandboxActive => _gateway is SandboxExpeditionGateway;
        private int ObjectivePoints(int index) => (SandboxActive ? SandboxWeights : ServerObjectivePoints)[Mathf.Clamp(index, 0, ScaffoldObjectiveIds.Length - 1)];
        private int MilestoneGc(int index) => SandboxActive ? MilestoneThresholds[index] / 10 : ServerMilestoneGc[index];

        private Text _titleText, _totalText, _attemptsText, _resetText, _selPointsText, _selStateText;
        private Image _selStatePill, _claimImage;
        private Text _claimLabel;
        private float _nextClock;

        private static Text Txt(Transform parent, string name, string text, float x, float y, float w, float h, int size, Color color, TextAnchor anchor, bool bold = true)
        {
            Text t = GuildKit.Label(parent, name, text, x, y, w, h, size, anchor, color, bold);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = false; t.fontSize = Mathf.Max(16, size);      // R4: fixed size, never best-fit (the harness reads the effective size)
            if (t.GetComponent<CinzelScreenSkin.SmallTextFloor>() == null) t.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 18;
            return t;
        }

        /// <summary>A GE piece at a px rect; sliced by its imported borders when <paramref name="sliced"/> (panels, rows, buttons), else at the rect as given.</summary>
        private static Image GePiece(Transform parent, string name, string piece, float x, float y, float w, float h, bool sliced, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            GuildKit.Place((RectTransform)go.transform, x, y, w, h);
            Image img = go.GetComponent<Image>();
            img.sprite = Ge(piece);
            img.type = sliced && img.sprite != null && img.sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            img.preserveAspect = false; img.raycastTarget = raycast;
            if (img.type == Image.Type.Sliced && img.sprite != null)
                img.pixelsPerUnitMultiplier = Mathf.Max(1f, (img.sprite.border.x + img.sprite.border.z) / Mathf.Max(1f, w), (img.sprite.border.w + img.sprite.border.y) / Mathf.Max(1f, h));
            if (img.sprite == null) { img.color = Color.clear; Debug.LogWarning("[GuildPieces4DV2] Missing sprite Expedition/" + piece); }
            return img;
        }

        private void BuildBody()
        {
            GameObject panel = new GameObject("ExpeditionPanel", typeof(RectTransform));
            panel.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(panel.GetComponent<RectTransform>());
            Transform pt = panel.transform;

            // under the panels: the map table, and the banner that carries the title (its words are drawn by the header)
            GePiece(pt, "MapTable", "GE_Map_Table", 171f, 865f, 1577f, 215f, false);
            GePiece(pt, "HeaderBanner", "GE_Header_Banner", 575f, 0f, 770f, PanY, false);      // CR-585: ends at the panels' top (it was 124 tall: 4 px under them)

            // ---- column 1: the objectives, presented as visual pairs; objective ids and actions remain unchanged.
            GePiece(pt, "ObjectivesPanel", "GE_Objective_Panel_Empty", ObjX, PanY, ObjW, PanH, true);
            Txt(pt, "ObjectivesHeading", StringTable.F("guildexpeditionpresenter.objectives_heading", "Expedition Objectives ({0})", ScaffoldObjectiveIds.Length), ObjX + 70f, PanY + 128f, ObjW - 140f, 34f, 22, Ink, TextAnchor.MiddleCenter);
            const float RowX = ObjX + 62f, RowW = ObjW - 140f, RowTop = PanY + 172f, Pitch = 66f, RowH = 60f, GroupHeaderH = 28f, GroupGap = 8f, ListViewH = 676f;      // P2659: the list ends above the panel frame
            GameObject objGrid = new GameObject("ObjectiveGrid", typeof(RectTransform));
            // R4: the objective list scrolls: a masked viewport inside the panel, rows 54 px tall with 18 px text, a Chrome3DV1 scrollbar on its right
            GameObject scrollGo = new GameObject("ObjectiveScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(pt, false);
            GuildKit.Place((RectTransform)scrollGo.transform, RowX, RowTop, RowW, ListViewH);
            Image scrollImg = scrollGo.GetComponent<Image>(); scrollImg.color = new Color(0f, 0f, 0f, 0f); scrollImg.raycastTarget = true;
            objGrid.transform.SetParent(scrollGo.transform, false);
            _objectiveGrid = objGrid.transform;
            string[] groupPrefixes = { "scout.", "supply.", "assault.", "builder.", "raid." };
            string[] groupNames =
            {
                StringTable.T("guildexpeditionpresenter.group_scout", "SCOUT"),
                StringTable.T("guildexpeditionpresenter.group_supply", "SUPPLY"),
                StringTable.T("guildexpeditionpresenter.group_assault", "ASSAULT"),
                StringTable.T("guildexpeditionpresenter.group_builder", "BUILDER"),
                StringTable.T("guildexpeditionpresenter.group_raid", "RAID")
            };
            int groupCount = groupPrefixes.Length;
            
            float[] groupStarts = new float[groupCount];
            float groupCursor = 0f;
            for (int groupIndex = 0; groupIndex < groupCount; groupIndex++)
            {
                groupStarts[groupIndex] = groupCursor;
                int groupSize = 0;
                for (int objectiveIndex = 0; objectiveIndex < ScaffoldObjectiveIds.Length; objectiveIndex++)
                    if (ScaffoldObjectiveIds[objectiveIndex].StartsWith(groupPrefixes[groupIndex], StringComparison.Ordinal)) groupSize++;
                groupCursor += GroupHeaderH + groupSize * Pitch + GroupGap;
            }
            for (int groupIndex = 0; groupIndex < groupCount; groupIndex++)
            {
                float groupY = groupStarts[groupIndex];
                Txt(objGrid.transform, "GroupTitle_" + groupIndex, groupNames[groupIndex], 0f, groupY, RowW * 0.58f, GroupHeaderH, 18, Ink, TextAnchor.MiddleLeft);
                Txt(objGrid.transform, "GroupProgress_" + groupIndex, StringTable.T("guildexpeditionpresenter.group_progress", "PROGRESS"), RowW * 0.62f, groupY, RowW * 0.38f, GroupHeaderH, 18, InkDim, TextAnchor.MiddleRight);
            }
            {
                RectTransform gr = objGrid.GetComponent<RectTransform>();
                gr.anchorMin = new Vector2(0f, 1f); gr.anchorMax = new Vector2(1f, 1f); gr.pivot = new Vector2(0f, 1f);
                gr.anchoredPosition = Vector2.zero; gr.sizeDelta = new Vector2(0f, groupCursor);
                ScrollRect osr = scrollGo.GetComponent<ScrollRect>();
                osr.horizontal = false; osr.vertical = true; osr.content = gr; osr.viewport = (RectTransform)scrollGo.transform; osr.movementType = ScrollRect.MovementType.Clamped; osr.inertia = false;
                Guild3D.AddFlatScrollbar(pt, osr, new Rect(RowX + RowW + 8f, RowTop, 10f, ListViewH));
                { Transform trk = pt.Find("ScrollTrack"); if (trk != null) { Image ti = trk.GetComponent<Image>(); if (ti != null) ti.color = new Color(0.62f, 0.48f, 0.2f, 0.55f); } }      // P2661: a thin gold track
            }
            int[] groupSeen = new int[groupPrefixes.Length];
            for (int i = 0; i < ScaffoldObjectiveIds.Length; i++)
            {
                int groupIndex = 0;
                while (groupIndex < groupPrefixes.Length && !ScaffoldObjectiveIds[i].StartsWith(groupPrefixes[groupIndex], StringComparison.Ordinal)) groupIndex++;
                if (groupIndex >= groupPrefixes.Length) groupIndex = groupPrefixes.Length - 1;
                float objectiveY = groupStarts[groupIndex] + GroupHeaderH + groupSeen[groupIndex] * Pitch;
                groupSeen[groupIndex]++;
                Image img = GePiece(objGrid.transform, $"Objective_{i}", "GE_Row_Normal", 0f, objectiveY, RowW, RowH, true);
                img.gameObject.name = $"Objective_{i}";
                Transform well = img.transform;
                // R4 audit 1: a dark plate under the name / points / state cells so the LIGHT text reads on every row state (the dark ink on the grey row plate was unreadable)
                Image rowDark = new GameObject("TextPlate", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                rowDark.transform.SetParent(well, false); GuildKit.Place(rowDark.rectTransform, RowW * 0.15f, RowH * 0.08f, RowW * 0.82f, RowH * 0.84f);
                rowDark.color = new Color(0.06f, 0.08f, 0.14f, 0.94f); rowDark.raycastTarget = false;
                { var ro1 = rowDark.gameObject.AddComponent<Outline>(); ro1.effectColor = new Color(0.86f, 0.72f, 0.38f, 0.9f); ro1.effectDistance = new Vector2(2f, -2f); var ro2 = rowDark.gameObject.AddComponent<Outline>(); ro2.effectColor = new Color(0.30f, 0.20f, 0.06f, 0.9f); ro2.effectDistance = new Vector2(-1f, 1f); }      // P2659: a framed plate, not a flat box
                // the row's measured windows (fractions of the 558 x 97 piece): number slot, name, points, state pill
                Text numberText = Txt(well, "Number", (i + 1).ToString(), RowW * 0.039f, 0f, RowW * 0.117f, RowH, 20, Ink, TextAnchor.MiddleCenter);
                numberText.verticalOverflow = VerticalWrapMode.Truncate;
                Text label = UISharedFoundation.CreateText(well, "Label", PlayerFacingObjectiveLabels[i], UITextRole.Caption, TextAnchor.MiddleCenter, Ink, true, new Vector2(200f, 40f));
                label.font = GuildKit.Bold; label.fontSize = ObjectiveTileLabelFontSize; label.fontStyle = FontStyle.Normal; label.color = ObjLight; label.raycastTarget = false;
                label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate;
                // Keep the objective copy left-aligned in its measured field; centred best-fit text
                // looked squashed on long localized labels and was hard to scan in the list.
                GuildKit.Place(label.rectTransform, RowW * 0.165f, RowH * 0.03f, RowW * 0.46f, RowH * 0.94f);      // two lines at 18 px fit the 52 px row
                label.alignment = TextAnchor.MiddleLeft;
                label.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 18;
                label.resizeTextForBestFit = false; label.fontSize = 18;      // R4: fixed 18 px, two lines fit the 54 px row
                Text pointsText = Txt(well, "Points", "+" + ObjectivePoints(i), RowW * 0.63f, 0f, RowW * 0.13f, RowH, 20, ObjLight, TextAnchor.MiddleCenter);
                pointsText.verticalOverflow = VerticalWrapMode.Truncate;
                var stateGo = new GameObject("State", typeof(RectTransform));
                stateGo.transform.SetParent(well, false);
                GuildKit.Place((RectTransform)stateGo.transform, RowW * 0.775f, RowH * 0.19f, RowW * 0.178f, RowH * 0.62f);
                Txt(stateGo.transform, "StateText", StringTable.T("guildexpeditionpresenter.state_open", "Open"), 0f, 0f, RowW * 0.178f, RowH * 0.62f, 22, ObjLight, TextAnchor.MiddleCenter);
                // A transparent hit child makes the row selectable (the row itself stays a passive Image).
                GameObject hit = new GameObject("Select_" + i, typeof(RectTransform), typeof(Image), typeof(Button));
                hit.transform.SetParent(img.transform, false);
                GuildKit.Place((RectTransform)hit.transform, 0f, 0f, RowW, RowH);
                Image hitImg = hit.GetComponent<Image>(); hitImg.color = new Color(1f, 1f, 1f, 0f); hitImg.raycastTarget = true;
                hit.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
                Button hitBtn = hit.GetComponent<Button>(); hitBtn.targetGraphic = hitImg; hitBtn.transition = Selectable.Transition.None;
                int captured = i; hitBtn.onClick.AddListener(() => SelectObjective(captured));
            }

            // ---- column 2: the selected objective (its framed window), the stats strip, USE ATTEMPT and SUBMIT OBJECTIVE
            GePiece(pt, "DetailPlate", "GE_Detail_Panel_Empty", DetX, PanY, DetW, PanH, true);
            float centerH = PanH - 220f;
            float winX = DetX + 74f, winW = DetW - 148f, winY = PanY + 90f + 0.135f * centerH + 6f, winH = 0.39f * centerH - 12f;
            _titleText = Txt(pt, "SelectedObjective", PlayerFacingObjectiveLabels[0], winX + 16f, winY + 10f, winW - 32f, 46f, 34, Ink, TextAnchor.MiddleCenter);
            _detailsText = UISharedFoundation.CreateText(pt, "Details", string.Empty, UITextRole.Body, TextAnchor.UpperCenter, Ink, true, new Vector2(winW - 56f, winH - 130f));
            _detailsText.font = GuildKit.Regular; _detailsText.color = Ink; _detailsText.fontSize = 22; _detailsText.fontStyle = FontStyle.Normal;
            _detailsText.horizontalOverflow = HorizontalWrapMode.Wrap; _detailsText.verticalOverflow = VerticalWrapMode.Truncate;
            _detailsText.resizeTextForBestFit = false; _detailsText.fontSize = 22; _detailsText.raycastTarget = false;
            GuildKit.Place(_detailsText.rectTransform, winX + 28f, winY + 60f, winW - 56f, winH - 130f);
            _selPointsText = Txt(pt, "SelectedPoints", "+0", winX + 30f, winY + winH - 66f, 220f, 54f, 36, Ink, TextAnchor.MiddleLeft);
            const float pillW = 150f, pillH = pillW * 69f / 177f;
            _selStatePill = GePiece(pt, "SelectedState", "GE_Pill_Open", winX + winW - 30f - pillW, winY + winH - 66f + (54f - pillH) * 0.5f, pillW, pillH, true);
            _selStateText = Txt(_selStatePill.transform, "SelectedStateText", StringTable.T("guildexpeditionpresenter.state_open", "Open"), 0f, 0f, pillW, pillH, 22, Ink, TextAnchor.MiddleCenter);

            float stripW = 600f, stripH = stripW * 109f / 522f, stripX = DetX + (DetW - stripW) * 0.5f, stripY = winY + winH + 14f, k = stripW / 522f;
            Image strip = GePiece(pt, "StatsStrip", "GE_Stats_Strip", stripX, stripY, stripW, stripH, true);
            // the strip's three windows (x 25..165, 190..330, 355..497 of 522; y 28..80 of 109)
            float cy = stripH * 28f / 109f, ch = stripH * 52f / 109f;
            _totalText = Txt(strip.transform, "TotalText", string.Empty, 27f * k, cy, 140f * k, ch, 20, Ink, TextAnchor.MiddleCenter);
            _attemptsText = Txt(strip.transform, "AttemptsText", string.Empty, 192f * k, cy, 140f * k, ch, 18, Ink, TextAnchor.MiddleCenter);
            _resetText = Txt(strip.transform, "ResetText", string.Empty, 357f * k, cy, 140f * k, ch, 18, Ink, TextAnchor.MiddleCenter);

            float btnW = 290f, btnH = btnW * 73f / 335f, btnY = stripY + stripH + 22f, btnGap = 24f, btnX = DetX + (DetW - 2f * btnW - btnGap) * 0.5f;
            CreateActionButton(pt, "Btn_ConsumeAttempt", StringTable.T("guildexpeditionpresenter.use_attempt", "USE ATTEMPT"), "GE_Button_Blue_Normal", btnX, btnY, btnW, btnH,
                () => _ = ConsumeAttemptAsync());
            CreateActionButton(pt, "Btn_SubmitObjective", StringTable.T("guildexpeditionpresenter.submit_objective", "Submit Objective"), "GE_Button_Gold_Normal", btnX + btnW + btnGap, btnY, btnW, btnH,
                () => _ = SubmitObjectiveAsync(_selectedObjectiveId));
            _feedbackText = UISharedFoundation.CreateText(pt, "Feedback", _actionsGateOpen ? string.Empty : GuildExpeditionOpenValues.PlayerStatus,
                UITextRole.Caption, TextAnchor.MiddleCenter, Ink, true, new Vector2(winW, 60f));
            _feedbackText.font = GuildKit.Bold; _feedbackText.fontSize = 22; _feedbackText.fontStyle = FontStyle.Normal; _feedbackText.color = Ink;
            _feedbackText.horizontalOverflow = HorizontalWrapMode.Wrap; _feedbackText.verticalOverflow = VerticalWrapMode.Truncate;
            _feedbackText.resizeTextForBestFit = false; _feedbackText.fontSize = 22;
            _feedbackText.raycastTarget = false;
            GuildKit.Place(_feedbackText.rectTransform, winX, btnY + btnH + 14f, winW, 64f);

            // ---- column 3: the milestone ladder (GE_Ladder_Row_*), CLAIM MILESTONE under it
            _ladderPanelTf = GePiece(pt, "LadderPanel", "GE_Ladder_Panel_Empty", LadX, PanY, LadW, PanH, true).transform;
            Txt(pt, "RewardHeading", StringTable.T("guildexpeditionpresenter.reward_gc_heading", "Milestones: Guild Contribution"), LadX + 70f, PanY + 126f, LadW - 140f, 56f, 22, Ink, TextAnchor.MiddleCenter);
            GameObject mileStrip = new GameObject("MilestoneStrip", typeof(RectTransform));
            mileStrip.transform.SetParent(pt, false);
            _milestoneStrip = mileStrip.transform;
            GuildKit.Place((RectTransform)mileStrip.transform, LadX, PanY, LadW, PanH);
            const float lrX = 62f, lrW = LadW - 124f, lrH = 108f, lrPitch = 114f, lrY0 = 196f;      // R4 audit 1: taller rows so the milestone name wraps to up to three 16 px lines
            for (int i = 0; i < MilestoneThresholds.Length; i++)
            {
                int threshold = MilestoneThresholds[i];
                float ry = lrY0 + i * lrPitch;
                // Passive state display, not a control (DEAD-16): no Button, no raycast. The claim action is exclusively Btn_ClaimMilestone.
                Image row = GePiece(_milestoneStrip, $"Milestone_{threshold}", "GE_Ladder_Row_Locked", lrX, ry, lrW, lrH, true);
                // windows of the 456 x 91 piece: reward slot (left), text, state pill (right)
                Txt(row.transform, "MilestoneReward_" + threshold, "+" + MilestoneGc(i), lrW * 0.060f, lrH * 0.20f, lrW * 0.150f, lrH * 0.60f, 22, Ink, TextAnchor.MiddleCenter);
                Text milestoneText = Txt(row.transform, "MilestoneLabel_" + threshold, threshold + " " + StringTable.T("guildexpeditionpresenter.points_word", "Points") + "\n" + StringTable.F("guildexpeditionpresenter.milestone_row_n", "Milestone {0}", i + 1), lrW * 0.225f, lrH * 0.12f, lrW * 0.43f, lrH * 0.76f, 16, ObjLight, TextAnchor.MiddleLeft);
                milestoneText.horizontalOverflow = HorizontalWrapMode.Wrap; milestoneText.verticalOverflow = VerticalWrapMode.Truncate;
                milestoneText.resizeTextForBestFit = false; milestoneText.fontSize = 18; milestoneText.color = ObjLight;
                { Image mp = new GameObject("TextPlate", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); mp.transform.SetParent(row.transform, false); GuildKit.Place(mp.rectTransform, lrW * 0.215f, lrH * 0.10f, lrW * 0.44f, lrH * 0.80f); mp.color = new Color(0.06f, 0.08f, 0.14f, 0.94f); mp.raycastTarget = false; mp.transform.SetSiblingIndex(0); }
                var stGo = new GameObject("MilestoneState_" + threshold, typeof(RectTransform)); stGo.transform.SetParent(row.transform, false);
                GuildKit.Place((RectTransform)stGo.transform, lrW * 0.670f, lrH * 0.20f, lrW * 0.300f, lrH * 0.60f);      // CR-585: 68 px -> 101 px: "Claimed" is one word and cannot wrap inside the old window
                { Text lk = Txt(stGo.transform, "MilestoneState_" + threshold + "Text", StringTable.T("guildexpeditionpresenter.milestone_locked", "Locked"), 0f, 0f, lrW * 0.300f, lrH * 0.60f, 16, Ink, TextAnchor.MiddleCenter); lk.horizontalOverflow = HorizontalWrapMode.Overflow; }
            }
            float claimW = 290f, claimH = claimW * 72f / 338f, claimY = btnY + btnH + 34f;      // P2648: CLAIM stands in the centre panel under the two action buttons, fully inside the frame
            CreateActionButton(pt, "Btn_ClaimMilestone", StringTable.T("guildexpeditionpresenter.claim_milestone", "CLAIM MILESTONE"), "GE_Button_Green_Disabled", DetX + (DetW - claimW) * 0.5f, claimY, claimW, claimH,
                () => _ = ClaimMilestoneAsync(ResolveClaimTarget()));
            Transform claimTf = FindBtn(pt, "Btn_ClaimMilestone");
            _claimImage = claimTf != null ? claimTf.GetComponent<Image>() : null;
            _claimLabel = claimTf != null ? claimTf.Find("Text")?.GetComponent<Text>() : null;
            // WH-39 C4: where the actions truly are not available (a real build with no configured gateway) the three buttons are not shown.
#if !MOD_DEMO_DATA
            if (!MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled && !_actionsGateOpen)
            foreach (string devButton in new[] { "Btn_ConsumeAttempt", "Btn_SubmitObjective", "Btn_ClaimMilestone" })
            {
                Transform dev = FindBtn(pt, devButton);
                if (dev != null) dev.gameObject.SetActive(false);
            }
#endif
            // Retry exists only for a confirmed error/reconnect (a call that may have been lost): it takes the CLAIM button's place; hidden and non-raycast otherwise.
            CreateActionButton(pt, "Btn_Retry", StringTable.T("guildexpeditionpresenter.retry", "RETRY"), "GE_Button_Blue_Normal", DetX + (DetW - claimW) * 0.5f, claimY, claimW, claimH, RetryLastAction);
            RefreshObjectiveStageIcons();
            RefreshMilestoneDisplays();
            RefreshStats();
            UpdateRetryVisibility();
        }

        private void Update()
        {
            if (_canvasObj == null || Time.unscaledTime < _nextClock) return;
            _nextClock = Time.unscaledTime + 1f;
            RefreshStats();
        }

        /// <summary>Total points, attempts left this week and the week's reset timer (the ISO week resets Monday 00:00 UTC).</summary>
        private void RefreshStats()
        {
            if (_totalText != null) _totalText.text = StringTable.F("guildexpeditionpresenter.stats_total", "Total: {0}", _totalPoints);
            if (_attemptsText != null) _attemptsText.text = _attemptsRemaining >= 0 ? StringTable.F("guildexpeditionpresenter.stats_banked_short", "Attempts {0} / {1}", _attemptsRemaining, MaxBankedAttempts) : StringTable.F("guildexpeditionpresenter.stats_banked_max_short", "Attempts max {0}", MaxBankedAttempts);      // R4: no placeholder dash
            if (_resetText != null) _resetText.text = StringTable.F("guildexpeditionpresenter.stats_reset", "Resets in {0}", FormatReset(WeekResetRemaining(_utcNow())));
        }

        /// <summary>Time to the next Monday 00:00 UTC.</summary>
        public static TimeSpan WeekResetRemaining(DateTime utcNow)
        {
            int days = ((int)DayOfWeek.Monday - (int)utcNow.DayOfWeek + 7) % 7;
            DateTime next = utcNow.Date.AddDays(days == 0 ? 7 : days);
            return next - utcNow;
        }

        public static string FormatReset(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            if (t.TotalDays >= 1) return StringTable.F("guildexpeditionpresenter.reset_dh", "{0}d {1}h", (int)t.TotalDays, t.Hours);
            return StringTable.F("guildexpeditionpresenter.reset_hm", "{0}h {1}m", t.Hours, t.Minutes);
        }

        private bool AnyClaimReady()
        {
            foreach (int t in MilestoneThresholds) if (_totalPoints >= t && !_claimedMilestones.Contains(t)) return true;
            return false;
        }

        // ---- Beta-wide cohesion handoff, delta 6: the complete Guild Expedition geometry (profile pixels, top-left origin).
        public struct ProfileRects
        {
            public Rect Header, Back, Route, RouteTiles, BottomBand, Detail, DetailCopy, Selector, Primary, Retry, BottomLabels;
            public float BackVisual;
            public float RoutePadding;
            public bool FooterVisible;
        }

        private static readonly ProfileRects[] Profiles =
        {
            new ProfileRects
            {
                // WH-65: measured from UX76_GuildExpedition (1920x1080): the route list column x 20-510 (y 237-840), the detail panel x 1385-1900 (y 90-745), ASSIGN y 770-865, ENTER y 880-995
                Header = new Rect(48, 32, 1824, 96), Back = new Rect(64, 48, 136, 64), BackVisual = 32f,
                Route = new Rect(24, 200, 1848, 860), RoutePadding = 24f, RouteTiles = new Rect(48, 224, 460, 660),
                BottomBand = new Rect(1385, 770, 487, 95), Detail = new Rect(1385, 90, 487, 655),
                DetailCopy = new Rect(1415, 330, 430, 270), Selector = new Rect(1415, 610, 430, 100),
                Primary = new Rect(1385, 880, 487, 110), Retry = new Rect(1385, 992, 487, 56), FooterVisible = true,
                BottomLabels = new Rect(1385, 770, 487, 95),
            },
            new ProfileRects
            {
                Header = new Rect(32, 24, 1216, 72), Back = new Rect(48, 36, 104, 56), BackVisual = 28f,
                Route = new Rect(48, 120, 720, 448), RoutePadding = 16f, RouteTiles = new Rect(80, 160, 656, 272),
                BottomBand = new Rect(64, 448, 688, 72), Detail = new Rect(792, 120, 440, 260),
                DetailCopy = new Rect(808, 144, 408, 112), Selector = new Rect(808, 280, 408, 72),
                Primary = new Rect(872, 400, 320, 56), Retry = new Rect(872, 464, 320, 56), FooterVisible = true,
                BottomLabels = new Rect(64, 448, 688, 72),
            },
            new ProfileRects
            {
                Header = new Rect(24, 16, 912, 56), Back = new Rect(36, 20, 88, 56), BackVisual = 28f,
                Route = new Rect(36, 88, 540, 292), RoutePadding = 16f, RouteTiles = new Rect(64, 120, 484, 152),
                BottomBand = new Rect(52, 288, 508, 52), Detail = new Rect(588, 88, 336, 184),
                DetailCopy = new Rect(600, 104, 312, 64), Selector = new Rect(600, 184, 312, 56),
                Primary = new Rect(636, 332, 288, 56), Retry = new Rect(636, 396, 288, 56), FooterVisible = false,
                BottomLabels = new Rect(52, 288, 508, 52),
            },
        };

        public static ProfileRects ProfileForTests(int profile) => Profiles[profile];

        public static string ObjectiveDetailsUnavailableCopy => StringTable.T("guildexpeditionpresenter.choose_an_objective_to_see_what_it_n", "Choose an objective to see what it needs."); // UI_COPY_D113

        /// <summary>The real build keeps the honest "unavailable" line; the demo build (MOD_DEMO_DATA, gateway is in-memory) shows a labelled
        /// placeholder description of the selected objective instead (D7).</summary>
        private string ObjectiveFallbackCopy()
        {
#if MOD_DEMO_DATA
            if (_gateway is MyriadOfDragons.Metagame.DemoData.IDemoDataSource)
                return ObjectiveDetailsUnavailableCopy; // no demo / placeholder wording (UI_COPY_D113)
#endif
            return ObjectiveDetailsUnavailableCopy;
        }
        private string _objectiveDetailText;

        /// <summary>Authoritative objective text, when the runtime supplies it; null/empty restores the fallback copy.</summary>
        public void SetObjectiveDetails(string text)
        {
            _objectiveDetailText = text;
            RefreshDetails();
        }

        /// <summary>The visible Back sprite is smaller than its hit rect: the button's own image becomes the (transparent) hit
        /// region and the existing tile styling moves to a centred, non-raycast visual child.</summary>
        private static void BuildBackVisual(Transform back, float size, Rect hit, int profile)
        {
            if (back.Find("BackVisual") != null) return;
            Image hitImage = back.GetComponent<Image>();
            var go = new GameObject("BackVisual", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(back, false);
            Image vis = go.GetComponent<Image>();
            vis.sprite = hitImage.sprite;
            // The hit region's tile sprite is a 9-slice with large borders (160,64,160,64); at the 32x32 visual size those
            // borders would exceed the rect, so the visual draws it as a plain (unsliced) image.
            vis.type = Image.Type.Simple;
            vis.preserveAspect = true;
            vis.color = hitImage.color;
            vis.raycastTarget = false;
            var rt = (RectTransform)go.transform;
            // size is in profile px; the hit rect fractions come from the same profile, so express the visual in the
            // button's own fractions.
            float fx = size / hit.width, fy = size / hit.height;
            rt.anchorMin = new Vector2(0.5f - fx * 0.5f, 0.5f - fy * 0.5f);
            rt.anchorMax = new Vector2(0.5f + fx * 0.5f, 0.5f + fy * 0.5f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            hitImage.color = new Color(hitImage.color.r, hitImage.color.g, hitImage.color.b, 0f);
            hitImage.raycastTarget = true;
            // The label glyph and scrim now belong to the visual, not the hit region.
            Transform label = back.Find("Text");
            if (label != null)
            {
                label.SetParent(go.transform, false);
                Text lt = label.GetComponent<Text>();
                if (lt != null) { lt.text = "<"; lt.raycastTarget = false; }
                CohesionProfile.Place((RectTransform)label, Vector2.zero, Vector2.one);
            }
            foreach (Image scrim in back.GetComponentsInChildren<Image>(true))
                if (scrim != hitImage && scrim != vis && !scrim.transform.IsChildOf(go.transform))
                {
                    scrim.color = new Color(scrim.color.r, scrim.color.g, scrim.color.b, 0f);
                    scrim.raycastTarget = false;
                    scrim.gameObject.SetActive(false);
                }
        }

        // ---- Retry: visible only for a confirmed error/reconnect of the last action (no response, a client exception or a
        // storage conflict - the same outcomes the request-id bookkeeping already treats as "may have been lost").
        private System.Func<Task> _retryAction;

        public bool RetryVisibleForTests => _retryAction != null;

        private static bool IsReconnect(string errorCode) =>
            errorCode == "CLIENT_EXCEPTION" || errorCode == "NULL_RESPONSE" || errorCode == "CONFLICT";

        private void TrackOutcome(bool success, string errorCode, System.Func<Task> again, int generation)
        {
            if (generation != _generation) return;
            _retryAction = !success && IsReconnect(errorCode) ? again : null;
            UpdateRetryVisibility();
        }

        private void RetryLastAction()
        {
            System.Func<Task> again = _retryAction;
            if (again == null) return;
            _retryAction = null;
            UpdateRetryVisibility();
            _ = again();
        }

        private void UpdateRetryVisibility()
        {
            if (_canvasObj == null) return;
            Transform panel = _canvasObj.transform.Find("ExpeditionPanel");
            if (panel == null) return;
            bool error = _retryAction != null;
            Transform retry = FindBtn(panel, "Btn_Retry");
            if (retry != null)
            {
                retry.gameObject.SetActive(error);
                var img = retry.GetComponent<Image>();
                if (img != null) img.raycastTarget = error;
                var btn = retry.GetComponent<Button>();
                if (btn != null) btn.interactable = error;
            }
            // In error/reconnect Retry is the sole recovery action: the primary is hidden (and so non-raycast).
            Transform primary = FindBtn(panel, "Btn_ClaimMilestone");
            if (primary != null) primary.gameObject.SetActive(!error);
        }

        private void CycleObjectiveSelection() => SelectObjective((_selectedObjectiveIndex + 1) % ScaffoldObjectiveIds.Length);

        private void SelectObjective(int index)
        {
            if (index < 0 || index >= ScaffoldObjectiveIds.Length) return;
            _selectedObjectiveIndex = index;
            _selectedObjectiveId = ScaffoldObjectiveIds[_selectedObjectiveIndex];
            RefreshDetails();
            RefreshObjectiveStageIcons();
            RefreshObjectiveSelectorLabel();
            SetStatus(StringTable.F("guildexpeditionpresenter.status_objective", "Objective: {0}", PlayerFacingObjectiveLabels[_selectedObjectiveIndex]));
            SetFeedback(StringTable.F("guildexpeditionpresenter.feedback_selected", "Selected: {0}. Use an attempt, then submit it.", PlayerFacingObjectiveLabels[_selectedObjectiveIndex]));
        }

        private void RefreshObjectiveSelectorLabel()
        {
            if (_objectiveSelectorLabel != null) _objectiveSelectorLabel.text = PlayerFacingObjectiveLabels[_selectedObjectiveIndex];
        }

        private static string StateText(bool done) => done ? StringTable.T("guildexpeditionpresenter.state_done", "Done") : StringTable.T("guildexpeditionpresenter.state_open", "Open");

        private void RefreshMilestoneDisplays()
        {
            if (_milestoneStrip == null) return;
            for (int i = 0; i < MilestoneThresholds.Length; i++)
            {
                int threshold = MilestoneThresholds[i];
                Transform chip = _milestoneStrip.Find($"Milestone_{threshold}");
                Image img = chip != null ? chip.GetComponent<Image>() : null;
                if (img == null) continue;
                bool claimed = _claimedMilestones.Contains(threshold), reached = _totalPoints >= threshold, ready = reached && !claimed;
                // claimed = the green row, ready (claimable) = the gold glowing row, locked = the grey row
                Sprite sp = Ge(claimed ? "GE_Ladder_Row_Claimed" : ready ? "GE_Ladder_Row_Ready" : "GE_Ladder_Row_Locked");
                if (sp != null) { img.sprite = sp; img.type = sp.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple; }
                img.color = Color.white; img.rectTransform.localScale = Vector3.one;
                Text lt = chip.Find("MilestoneLabel_" + threshold)?.GetComponent<Text>();
                if (lt != null) lt.color = claimed || ready ? ObjLight : new Color(0.84f, 0.82f, 0.72f, 1f);
                Text pt = chip.Find("MilestoneState_" + threshold + "/MilestoneState_" + threshold + "Text")?.GetComponent<Text>();
                if (pt != null)
                {
                    pt.text = claimed ? StringTable.T("guildexpeditionpresenter.milestone_claimed", "Claimed") : ready ? StringTable.T("guildexpeditionpresenter.milestone_ready", "Ready") : StringTable.T("guildexpeditionpresenter.milestone_locked", "Locked");
                    pt.color = claimed || ready ? Ink : InkDim;
                }
            }
            // CLAIM MILESTONE is the grey (disabled) green piece when nothing is ready, the live green one when a milestone can be claimed
            bool any = AnyClaimReady();
            if (_claimImage != null) { Sprite sp = Ge(any ? "GE_Button_Green_Normal" : "GE_Button_Green_Disabled"); if (sp != null) _claimImage.sprite = sp; }
            if (_claimLabel != null) _claimLabel.color = any ? Color.white : new Color(0.78f, 0.78f, 0.78f, 1f);
        }

        /// <summary>A GE button at its piece's aspect (top-left px, width and height given; sliced by its borders): blue, gold or green; the label is a Cinzel text over it.</summary>
        /// <summary>R4: the claim / retry buttons hang under the milestone ladder (its own column strip, local top-left coordinates): the captures showed them in the detail column when placed on the full-screen panel.</summary>
        /// <summary>P2592: bottom-centre of its parent, 28 px up, 300 x 64: the claim and retry buttons live inside the milestone panel (anchors, pivot and size all explicit).</summary>
        private static void PinBottomCentre(Transform t)
        {
            RectTransform rt = t as RectTransform; if (rt == null) return;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 28f); rt.sizeDelta = new Vector2(300f, 64f);
        }

        private Transform FindBtn(Transform root, string name)
        {
            Transform t = root != null ? root.Find(name) : null;
            if (t == null && _ladderPanelTf != null) t = _ladderPanelTf.Find(name);
            return t != null ? t : (_milestoneStrip != null ? _milestoneStrip.Find(name) : null);
        }

        private void CreateActionButton(Transform parent, string name, string label, string pieceName, float x, float y, float w, float h, UnityEngine.Events.UnityAction onClick)
        {
            Image img = GePiece(parent, name, pieceName, x, y, w, h, true, true);
            GameObject btn = img.gameObject;
            img.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            img.color = img.sprite != null ? Color.white : GuildKit.RowFill;
            Button b = btn.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.ColorTint;
            b.onClick.AddListener(onClick);
            Text t = Txt(btn.transform, "Text", label, 14f, 0f, w - 28f, h - 4f, 26, Color.white, TextAnchor.MiddleCenter);
            UISharedFoundation.ApplyTextShadow(t);
        }

        private void CaptureGenerations()
        {
            DateTime now = _utcNow();
            _dayGeneration = GuildExpeditionGenerations.DayKey(now);
            _weekGeneration = GuildExpeditionGenerations.WeekKey(now);
        }

        /// <summary>The server answered and will not answer differently for the same id: success or a rejection. Anything
        /// else (no response, a client exception, a storage CONFLICT) may be a lost response, so the id is kept.</summary>
        private static bool IsDefinitive(GuildExpeditionAttemptResult result) =>
            result != null && (result.success || !(string.IsNullOrEmpty(result.errorCode)
                || result.errorCode == "CONFLICT" || result.errorCode == "CLIENT_EXCEPTION" || result.errorCode == "NULL_RESPONSE"));

        private const string StaleGenerationCode = "STALE_GENERATION";

        private async Task<GuildExpeditionAttemptResult> ConsumeAttemptAsync()
        {
            int gen = _generation;
            GuildExpeditionAttemptResult r = await ConsumeAttemptCoreAsync();
            TrackOutcome(r != null && r.success, r?.errorCode, () => ConsumeAttemptAsync(), gen);
            return r;
        }

        private async Task<GuildExpeditionAttemptResult> ConsumeAttemptCoreAsync()
        {
            if (!_actionsGateOpen)
            {
                SetStatus(GuildExpeditionOpenValues.PlayerStatus);
                return new GuildExpeditionAttemptResult { errorCode = "NOT_LIVE" };
            }
            if (!BeginBusy(StringTable.T("guildexpeditionpresenter.consuming_attempt", "Consuming attempt…")))
                return new GuildExpeditionAttemptResult { errorCode = StringTable.T("guildexpeditionpresenter.busy", "BUSY") };
            int generation = _generation;
            try
            {
                GuildExpeditionAttemptResult result;
                if (_gateway is IGuildExpeditionRequestGateway requestGateway)
                {
                    if (string.IsNullOrEmpty(_pendingConsumeId)) _pendingConsumeId = GuildExpeditionRequestIds.New();
                    var options = new GuildExpeditionRequestOptions { RequestId = _pendingConsumeId, ExpectedGeneration = _dayGeneration };
                    result = await requestGateway.ConsumeAttemptAsync(options, Token).ConfigureAwait(true);
                }
                else
                {
                    result = await _gateway.ConsumeAttemptAsync(Token).ConfigureAwait(true);
                }

                // Request bookkeeping is presenter state, not UI: it must settle even if this screen has since been
                // replaced (a definitive answer ends the request; a stale answer re-reads the generation).
                if (IsDefinitive(result)) _pendingConsumeId = null;
                if (result != null && result.errorCode == StaleGenerationCode) CaptureGenerations();

                if (generation != _generation) return result; // the screen was torn down/rebuilt meanwhile: nothing here belongs to the replacement
                if (result == null)
                {
                    SetStatus(StringTable.T("guildexpeditionpresenter.consume_failed", "Consume failed."));
                    return new GuildExpeditionAttemptResult { errorCode = "NULL_RESPONSE" };
                }

                if (result.success)
                {
                    _attemptsRemaining = result.remaining;
                    SetStatus(StringTable.F("guildexpeditionpresenter.status_attempt_consumed", "Attempt consumed. Remaining={0}", result.remaining));
                    SetFeedback(StringTable.F("guildexpeditionpresenter.attempts_left_today", "Attempts left: {0} today", result.remaining) + "  " + StringTable.F("guildexpeditionpresenter.feedback_attempt_used", "Attempt used. {0} left. Submit the objective to score it.", result.remaining));
                }
                else
                {
                    SetStatus(StringTable.T("guildexpeditionpresenter.consume_failed", "Consume failed."));
                    if (result.errorCode == "NO_ATTEMPTS_REMAINING") SetFeedback(StringTable.T("guildexpeditionpresenter.feedback_no_attempts", "No attempts left today."));
                }
                RefreshDetails();
                return result;
            }
            catch (Exception ex)
            {
                if (generation == _generation) SetStatus(StringTable.T("guildexpeditionpresenter.consume_failed", "Consume failed."));
                return new GuildExpeditionAttemptResult { errorCode = "CLIENT_EXCEPTION" };
            }
            finally
            {
                EndBusy(generation);
            }
        }

        private async Task<GuildExpeditionObjectiveResult> SubmitObjectiveAsync(string objectiveId)
        {
            int gen = _generation;
            GuildExpeditionObjectiveResult r = await SubmitObjectiveCoreAsync(objectiveId);
            TrackOutcome(r != null && r.success, r?.errorCode, () => SubmitObjectiveAsync(objectiveId), gen);
            return r;
        }

        private async Task<GuildExpeditionObjectiveResult> SubmitObjectiveCoreAsync(string objectiveId)
        {
            if (!_actionsGateOpen)
            {
                SetStatus(GuildExpeditionOpenValues.PlayerStatus);
                return new GuildExpeditionObjectiveResult { errorCode = "NOT_LIVE" };
            }
            if (!BeginBusy(StringTable.T("guildexpeditionpresenter.submitting_objective", "Submitting objective…")))
                return new GuildExpeditionObjectiveResult { errorCode = StringTable.T("guildexpeditionpresenter.busy", "BUSY") };
            int generation = _generation;
            try
            {
                GuildExpeditionObjectiveResult result =
                    _gateway is IGuildExpeditionRequestGateway requestGateway
                        ? await requestGateway.SubmitObjectiveResultAsync(objectiveId,
                            new GuildExpeditionRequestOptions { ExpectedGeneration = _weekGeneration }, Token).ConfigureAwait(true)
                        : await _gateway.SubmitObjectiveResultAsync(objectiveId, Token).ConfigureAwait(true);
                if (result != null && result.errorCode == StaleGenerationCode) CaptureGenerations();
                if (generation != _generation) return result; // the screen was torn down/rebuilt meanwhile: nothing here belongs to the replacement
                if (result == null)
                {
                    SetStatus(StringTable.T("guildexpeditionpresenter.submit_failed", "Submit failed."));
                    return new GuildExpeditionObjectiveResult { errorCode = "NULL_RESPONSE" };
                }

                if (result.success)
                {
                    _completedObjectives.Add(objectiveId);
                    _totalPoints = Mathf.Max(_totalPoints, result.totalPoints);
                    RefreshObjectiveStageIcons();
                    RefreshMilestoneDisplays();
                    SetStatus(StringTable.F("guildexpeditionpresenter.status_scored", "Scored +{0} (total {1})", result.pointsAwarded, result.totalPoints));
                    int oi = Array.IndexOf(ScaffoldObjectiveIds, objectiveId);
                    string oname = oi >= 0 ? PlayerFacingObjectiveLabels[oi] : objectiveId;
                    SetFeedback(result.alreadyScored
                        ? StringTable.F("guildexpeditionpresenter.feedback_already_scored", "{0} is already complete.", oname)
                        : StringTable.F("guildexpeditionpresenter.feedback_objective_done", "{0} complete: +{1} (total {2}).", oname, result.pointsAwarded, result.totalPoints));
                }
                else
                    SetStatus(StringTable.T("guildexpeditionpresenter.submit_failed", "Submit failed."));
                RefreshDetails();
                return result;
            }
            catch (Exception ex)
            {
                if (generation == _generation) SetStatus(StringTable.T("guildexpeditionpresenter.submit_failed", "Submit failed."));
                return new GuildExpeditionObjectiveResult { errorCode = "CLIENT_EXCEPTION" };
            }
            finally
            {
                EndBusy(generation);
            }
        }

        private async Task<GuildExpeditionMilestoneResult> ClaimMilestoneAsync(int threshold)
        {
            int gen = _generation;
            GuildExpeditionMilestoneResult r = await ClaimMilestoneCoreAsync(threshold);
            TrackOutcome(r != null && r.success, r?.errorCode, () => ClaimMilestoneAsync(threshold), gen);
            return r;
        }

        private async Task<GuildExpeditionMilestoneResult> ClaimMilestoneCoreAsync(int threshold)
        {
            if (!_actionsGateOpen)
            {
                SetStatus(GuildExpeditionOpenValues.PlayerStatus);
                return new GuildExpeditionMilestoneResult { errorCode = "NOT_LIVE" };
            }
            if (!BeginBusy(StringTable.F("guildexpeditionpresenter.status_claiming", "Claiming milestone {0}…", threshold)))
                return new GuildExpeditionMilestoneResult { errorCode = StringTable.T("guildexpeditionpresenter.busy", "BUSY") };
            int generation = _generation;
            try
            {
                GuildExpeditionMilestoneResult result =
                    _gateway is IGuildExpeditionRequestGateway requestGateway
                        ? await requestGateway.ClaimMilestoneAsync(threshold,
                            new GuildExpeditionRequestOptions { ExpectedGeneration = _weekGeneration }, Token).ConfigureAwait(true)
                        : await _gateway.ClaimMilestoneAsync(threshold, Token).ConfigureAwait(true);
                if (result != null && result.errorCode == StaleGenerationCode) CaptureGenerations();
                if (generation != _generation) return result; // the screen was torn down/rebuilt meanwhile: nothing here belongs to the replacement
                if (result == null)
                {
                    SetStatus(StringTable.T("guildexpeditionpresenter.claim_failed", "Claim failed."));
                    return new GuildExpeditionMilestoneResult { errorCode = "NULL_RESPONSE" };
                }

                if (result.success)
                {
                    SetStatus(StringTable.F("guildexpeditionpresenter.status_claimed", "Claimed {0}: +{1} GC", threshold, result.guildContributionGranted));
                    _claimedMilestones.Add(threshold);
                    SetFeedback(StringTable.F("guildexpeditionpresenter.feedback_milestone_claimed", "Milestone {0} claimed: +{1} Guild Contribution.", threshold, result.guildContributionGranted));
                    // Advance selected band after a successful claim so players can walk the
                    // passive milestone strip without a separate selector (no Btn_Prev/Next).
                    int idx = Array.IndexOf(MilestoneThresholds, threshold);
                    if (idx >= 0 && idx + 1 < MilestoneThresholds.Length)
                        _selectedMilestone = MilestoneThresholds[idx + 1];
                    RefreshMilestoneDisplays();
                    RefreshDetails();
                }
                else
                {
                    SetStatus(StringTable.T("guildexpeditionpresenter.claim_failed", "Claim failed."));
                    if (result.errorCode == "MILESTONE_NOT_REACHED")
                        SetFeedback(StringTable.F("guildexpeditionpresenter.feedback_not_reached", "Milestone {0} not reached yet: you have {1}. Submit more objectives.", threshold, _totalPoints));
                }
                RefreshDetails();
                return result;
            }
            catch (Exception ex)
            {
                if (generation == _generation) SetStatus(StringTable.T("guildexpeditionpresenter.claim_failed", "Claim failed."));
                return new GuildExpeditionMilestoneResult { errorCode = "CLIENT_EXCEPTION" };
            }
            finally
            {
                EndBusy(generation);
            }
        }

        /// <summary>CLAIM MILESTONE claims the selected milestone; when that one is not claimable but a lower one is reached and unclaimed, that one (the button always does what the player expects).</summary>
        private int ResolveClaimTarget()
        {
            if (_totalPoints >= _selectedMilestone && !_claimedMilestones.Contains(_selectedMilestone)) return _selectedMilestone;
            foreach (int t in MilestoneThresholds)
                if (_totalPoints >= t && !_claimedMilestones.Contains(t)) { _selectedMilestone = t; return t; }
            return _selectedMilestone;
        }

        private void RefreshObjectiveStageIcons()
        {
            if (_objectiveGrid == null) return;
            for (int i = 0; i < ScaffoldObjectiveIds.Length; i++)
            {
                Transform well = _objectiveGrid.Find($"Objective_{i}");
                if (well == null) continue;
                bool selected = i == _selectedObjectiveIndex;
                bool done = _completedObjectives.Contains(ScaffoldObjectiveIds[i]);
                Image wellImg = well.GetComponent<Image>();
                // normal = the parchment row, selected = the blue-glow row, done = the green row
                Sprite sp = Ge(selected ? "GE_Row_Selected" : done ? "GE_Row_Done" : "GE_Row_Normal");
                if (wellImg != null && sp != null) { wellImg.sprite = sp; wellImg.type = sp.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple; wellImg.color = Color.white; }
                Text st = well.Find("State/StateText")?.GetComponent<Text>();
                if (st != null) st.text = StateText(done);
            }
            if (_titleText != null) _titleText.text = PlayerFacingObjectiveLabels[_selectedObjectiveIndex];
            if (_selPointsText != null) _selPointsText.text = "+" + ObjectivePoints(_selectedObjectiveIndex);
            bool selDone = _completedObjectives.Contains(_selectedObjectiveId);
            if (_selStatePill != null) { Sprite sp = Ge(selDone ? "GE_Pill_Done" : "GE_Pill_Open"); if (sp != null) _selStatePill.sprite = sp; }
            if (_selStateText != null) _selStateText.text = StateText(selDone);
        }

        private void RefreshDetails()
        {
            // Authoritative objective text when supplied; otherwise the approved fallback (never a provisional/tagged label).
            string objective = string.IsNullOrWhiteSpace(_objectiveDetailText) ? ObjectiveFallbackCopy() : _objectiveDetailText;
            SetDetails($"{objective}\nSelected milestone: {MilestoneLabelForThreshold(_selectedMilestone)}");
            RefreshStats(); RefreshMilestoneDisplays(); RefreshObjectiveStageIcons();      // CR-GUILD-1: every action ends in RefreshDetails, so the strip, the ladder and the rows follow the same state
        }

        private static string MilestoneLabelForThreshold(int threshold)
        {
            int idx = Array.IndexOf(MilestoneThresholds, threshold);
            if (idx >= 0 && idx < PlayerFacingMilestoneLabels.Length)
                return PlayerFacingMilestoneLabels[idx];
            return threshold.ToString();
        }

        private bool BeginBusy(string message)
        {
            if (_busy) return false;
            _busy = true;
            SetStatus(message);
            return true;
        }

        /// <summary>Releases the busy flag only for the screen that started the request. A completion from
        /// an earlier (torn-down / rebuilt) screen must not clear the replacement's own in-flight state.</summary>
        private void EndBusy(int generation)
        {
            if (generation == _generation) _busy = false;
        }

        private CancellationToken Token =>
            _cts != null ? _cts.Token : CancellationToken.None;

        private void SetStatus(string message)
        {
            if (_statusText != null)
                _statusText.text = message ?? string.Empty;
            SetFeedback(message);
        }

        /// <summary>The visible result line beside the action buttons (the header status line sits far above them).</summary>
        private void SetFeedback(string message)
        {
            if (_feedbackText != null)
                _feedbackText.text = message ?? string.Empty;
        }

        private void SetDetails(string message)
        {
            if (_detailsText != null)
                _detailsText.text = message ?? string.Empty;
        }

        private static void SetNorm(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>Sandbox expedition: in memory, nothing is credited anywhere. Attempts as the demo gateway (three); each objective awards a weight so that
        /// the five milestones (100 / 250 / 400 / 700 / 1000) are all reachable by completing the list (sum 1330). A claim below the threshold is refused honestly.</summary>
        private sealed class SandboxExpeditionGateway : IGuildExpeditionGateway, MyriadOfDragons.Metagame.DemoData.IDemoDataSource
        {
            private static int[] Weights => SandboxWeights;
            private readonly MyriadOfDragons.Metagame.LocalSandboxState _st = MyriadOfDragons.Metagame.LocalSandboxState.Load();
            private readonly Func<DateTime> _now;
            public SandboxExpeditionGateway(Func<DateTime> now) { _now = now ?? (() => DateTime.UtcNow); }

            /// <summary>CR-572: applies the UTC-day refill (3 a day, banked up to 6) and the ISO-week reset to the device state, and saves when either changed.</summary>
            private void Sync()
            {
                DateTime now = _now();
                string day = GuildExpeditionGenerations.DayKey(now), week = GuildExpeditionGenerations.WeekKey(now);
                bool changed = false;
                if (_st.expWeek != week) { _st.expWeek = week; _st.expPoints = 0; _st.expScored.Clear(); _st.expClaimed.Clear(); changed = true; }
                if (_st.expAttemptDay != day) { _st.expAttemptDay = day; _st.expAttempts = Math.Min(MaxBankedAttempts, Math.Max(0, _st.expAttempts) + AttemptsPerDay); changed = true; }
                if (changed) Persist();
            }

            private void Persist() { _st.MarkExpeditionDirty(); _st.Save(); }

            public int Banked { get { Sync(); return _st.expAttempts; } }
            public int TotalPoints { get { Sync(); return _st.expPoints; } }
            public System.Collections.Generic.IEnumerable<string> ScoredIds { get { Sync(); return _st.expScored.ToArray(); } }
            public System.Collections.Generic.IEnumerable<int> ClaimedThresholds { get { Sync(); return _st.expClaimed.ToArray(); } }

            public Task<GuildExpeditionAttemptResult> ConsumeAttemptAsync(CancellationToken cancellationToken)
            {
                Sync();
                if (_st.expAttempts <= 0) return Task.FromResult(new GuildExpeditionAttemptResult { errorCode = "NO_ATTEMPTS_REMAINING" });
                _st.expAttempts--;
                Persist();
                return Task.FromResult(new GuildExpeditionAttemptResult { success = true, remaining = _st.expAttempts });
            }

            public Task<GuildExpeditionObjectiveResult> SubmitObjectiveResultAsync(string objectiveId, CancellationToken cancellationToken)
            {
                Sync();
                int idx = Array.IndexOf(ScaffoldObjectiveIds, objectiveId);
                if (idx < 0) return Task.FromResult(new GuildExpeditionObjectiveResult { errorCode = "INVALID_REQUEST" });
                bool already = _st.expScored.Contains(objectiveId);
                int awarded = already ? 0 : Weights[idx % Weights.Length];
                if (!already) { _st.expScored.Add(objectiveId); _st.expPoints += awarded; Persist(); }
                return Task.FromResult(new GuildExpeditionObjectiveResult { success = true, pointsAwarded = awarded, totalPoints = _st.expPoints, weekKey = _st.expWeek, alreadyScored = already });
            }

            public Task<GuildExpeditionMilestoneResult> ClaimMilestoneAsync(int threshold, CancellationToken cancellationToken)
            {
                Sync();
                if (_st.expPoints < threshold) return Task.FromResult(new GuildExpeditionMilestoneResult { errorCode = "MILESTONE_NOT_REACHED", threshold = threshold });
                bool already = _st.expClaimed.Contains(threshold);
                if (!already) { _st.expClaimed.Add(threshold); Persist(); }
                return Task.FromResult(new GuildExpeditionMilestoneResult { success = true, threshold = threshold, alreadyClaimed = already, guildContributionGranted = already ? 0 : threshold / 10 });
            }
        }

        public void TeardownUI()
        {
            _generation++;
            _retryAction = null;
            _busy = false;
            CancelActiveTransition();
            _openTransitionTask = Task.CompletedTask;
            _canvasGroup = null;
            _statusText = null;
            _detailsText = null;
            _objectiveGrid = null;
            _milestoneStrip = null;
            _objectiveSelectorLabel = null;
            _titleText = _totalText = _attemptsText = _resetText = _selPointsText = _selStateText = null; _selStatePill = _claimImage = null; _claimLabel = null;
            _feedbackText = null;
            _attemptsRemaining = -1; _totalPoints = 0; _claimedMilestones.Clear();

            if (_cts != null)
            {
                _cts.Cancel();
                _cts.Dispose();
                _cts = null;
            }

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
        }

        private void OnDestroy() => TeardownUI();
    }
}
