using System;
using MyriadOfDragons.Data;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Daily Login + Daily Quests shell. Claims route through <see cref="DailyLoginQuestsService"/>.
    /// Locked copy: streak pauses and is not reset.
    /// </summary>
    public partial class DailyLoginQuestsPresenter : MonoBehaviour
    {
        public const string CanvasName = "DailyLoginQuestsCanvas";

        private GameObject _canvasObj;
        private Action _onBackToHome;
        private RetentionTelemetryOutbox _telemetryOutbox;
        private Text _statusText;
        private Text _clockText;
        private Text[] _loginRewardTexts;
        private Text[] _questCopyTexts;
        private Text[] _questSubtitleTexts, _questRewardTexts;
        private Text[] _questProgressTexts;
        private RectTransform[] _questProgressFills;
        private Button[] _loginWellButtons;
        private Button[] _questClaimButtons;

        public GameObject CanvasObjectForTests => _canvasObj;
        public string StatusTextForTests => _statusText != null ? _statusText.text : null;
        public RetentionTelemetryOutbox TelemetryOutboxForTests => _telemetryOutbox;

        private Action _onOpenPermit;
        private Action _onGoCampaign;      // MS-47: the GO button on an incomplete quest (every quest is a play / win quest: its screen is the Campaign map)
        private Button[] _questGoButtons;
        private float _nextClockTick;

        /// <summary>onOpenPermit (optional, MS-30): adds a PERMIT entry button on this screen that opens the Permit screen.</summary>
        public void Initialize(Action onBackToHome, RetentionTelemetryOutbox telemetryOutbox = null, Action onOpenPermit = null, Action onGoCampaign = null)
        {
            _onBackToHome = onBackToHome;
            _onOpenPermit = onOpenPermit;
            _onGoCampaign = onGoCampaign;
            _telemetryOutbox = telemetryOutbox ?? new RetentionTelemetryOutbox(RetentionTelemetryGatewayFactory.Create());
            BuildUI();
            AddPermitEntryButton();
            RefreshBound();
        }

        private void AddPermitEntryButton()
        {
            if (_onOpenPermit == null || _canvasObj == null) return;
            GameObject go = new GameObject("Btn_Permit", typeof(RectTransform), typeof(Image), typeof(Button));
UIInteractionStateAttachment.Attach(go.GetComponent<Button>(), UIDesignTokens.FrameTier.Tier3Utility);
            go.transform.SetParent(_canvasObj.transform, false);
            DeckShellKit.Place((RectTransform)go.transform, KitBound ? new Vector4(1478f, 934f, 364f, 80f) : new Vector4(1498f, 950f, 374f, 80f)); // kit: inside the EXPEDITION PERMIT section
            Image img = go.GetComponent<Image>();
            DeckShellKit.SkinButton(img, "Collection_UpgradeButton_Empty", false);
            if (img.sprite == null) img.color = new Color(0.66f, 0.43f, 0.1f, 0.95f);
            Button b = go.GetComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { Action open = _onOpenPermit; TeardownUI(); open?.Invoke(); });
            Text t = UISharedFoundation.CreateText(go.transform, "Text", StringTable.T("dailyloginquestspresenter.expedition_permit", "EXPEDITION PERMIT"), UITextRole.Body, TextAnchor.MiddleCenter, new Color(0.12f, 0.08f, 0.02f), true, new Vector2(300f, 40f));
            t.fontSize = 28;
            t.fontStyle = FontStyle.Bold;
            t.raycastTarget = false;
            UISharedFoundation.StretchFull(t.rectTransform);
        }

        public DailyLoginQuestClaimResult ClaimLoginForTests(int wellIndex) =>
            Apply(DailyLoginQuestsService.ClaimLogin(SaveManager.SaveData, DateTime.UtcNow));

        public DailyLoginQuestClaimResult ClaimQuestForTests(int questIndex) =>
            Apply(DailyLoginQuestsService.ClaimQuest(SaveManager.SaveData, questIndex, DateTime.UtcNow));

        /// <summary>Test seam: claim login at an injected UTC instant (streak / double-claim).</summary>
        public DailyLoginQuestClaimResult ClaimLoginAtUtcForTests(DateTime utcNow) =>
            Apply(DailyLoginQuestsService.ClaimLogin(SaveManager.SaveData, utcNow));

        public DailyLoginQuestClaimResult ClaimQuestAtUtcForTests(int questIndex, DateTime utcNow) =>
            Apply(DailyLoginQuestsService.ClaimQuest(SaveManager.SaveData, questIndex, utcNow));

        /// <summary>Any CLAIM control (login well or quest row): applies the claim, then - only when it succeeded and nothing else is left
        /// to claim (login taken today and every completed quest claimed) - closes Daily Login and returns Home. A failed or already-claimed
        /// press keeps the screen open with its status message; a claim that leaves another reward available keeps it open too.</summary>
        private void ClaimFromButton(DailyLoginQuestClaimResult attempt, bool loginMoment = false)
        {
            DailyLoginQuestClaimResult result = Apply(attempt);
            if (result == null || result.Status != DailyLoginQuestClaimStatus.Applied) return;
            if (loginMoment) AudioService.PlayUi(AudioService.LoginClip(result.SlotIndex + 1)); else UiAudio.PlaySting();      // CR-213 (18d) / CR-321: the claim sting; the login claim chimes by day
            // WH-69: a Daily Login claim plays the short, skippable claim moment first; the page (or Home) follows when it ends
            if (loginMoment && _canvasObj != null && DailyLoginClaimMoment.Start(_canvasObj.transform, result, FinishClaim) != null) return;
            FinishClaim();
        }

        private void FinishClaim()
        {
            if (_canvasObj == null) return;
            if (HasClaimableRewards(SaveManager.SaveData, MyriadOfDragons.Season.ServerClock.UtcNow)) return;      // MT-38
            TeardownUI();
            _onBackToHome?.Invoke();
        }

        /// <summary>Test seam: the button path of a claim with a given result (the D3 release gate keeps the real wells from crediting in a non-demo build).</summary>
        public void ClaimFromButtonForTests(DailyLoginQuestClaimResult attempt, bool loginMoment) => ClaimFromButton(attempt, loginMoment);

        /// <summary>True while a reward can still be claimed today: the login reward, or a quest that is complete but unclaimed.</summary>
        public static bool HasClaimableRewards(PlayerProfile profile, DateTime utcNow)
        {
            if (profile == null) return false;
            if (!DailyLoginQuestsService.IsLoginClaimedToday(profile, utcNow)) return true;
            for (int i = 0; i < DailyLoginQuestsService.QuestSlotCount; i++)
            {
                DailyLoginQuestDefinition q = DailyLoginQuestsService.GetQuest(profile, i, utcNow);
                if (q.IsComplete && !q.IsClaimed) return true;
            }
            return false;
        }

        /// <summary>What a reward contains, from the same constants the grant uses, so the copy can never drift from what is paid.</summary>
        public static string LoginRewardContents(int tier) =>
            LoginDayContents(DailyLoginQuestsService.LoginDay(tier), tier);

        /// <summary>Only what the day grants, one line (the chest lists its three grants).</summary>
        private static string LoginDayContents(DailyLoginQuestsService.LoginDayReward d, int dayIndex = -1)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (d.Gold > 0) parts.Add(StringTable.F("dailyloginquestspresenter.reward_gold", "{0} Gold", d.Gold)); if (d.Materials > 0) parts.Add(StringTable.F("dailyloginquestspresenter.reward_materials", "{0} Materials", d.Materials)); if (d.Stamina > 0) parts.Add(StringTable.F("dailyloginquestspresenter.reward_stamina", "{0} Stamina", d.Stamina)); if (d.PassXp > 0) parts.Add(StringTable.F("dailyloginquestspresenter.reward_xp", "{0} Pass XP", d.PassXp));
            int gems = d.Gems + (dayIndex >= 0 ? DailyLoginQuestsService.GemBonusForStreakDay(dayIndex + 1) : 0);      // CR-565: what the claim pays includes the Gems
            if (gems > 0) parts.Add(StringTable.F("dailyloginquestspresenter.reward_gems", "{0} Gems", gems));
            return string.Join(" · ", parts);
        }

        public static string QuestRewardContents() =>
            RewardContents(DailyLoginQuestsService.QuestGold, DailyLoginQuestsService.QuestMaterials,
                DailyLoginQuestsService.QuestStamina, DailyLoginQuestsService.QuestPassSeasonXp, DailyLoginQuestsService.QuestGems);

        private static string RewardContents(int gold, int materials, int stamina, int passXp, int gems = 0) =>
            StringTable.F("dailyloginquestspresenter_kit.quest_reward_line", "{0} Gold · {1} Materials · {2} Stamina", gold, materials, stamina)
                + (gems > 0 ? " · " + StringTable.F("dailyloginquestspresenter.reward_gems", "{0} Gems", gems) : string.Empty)
                + (passXp > 0 ? " · " + StringTable.F("dailyloginquestspresenter.quest_xp", "{0} Pass XP", passXp) : string.Empty);

        /// <summary>Real retention-telemetry trigger point (register: "Retention telemetry
        /// architecture - LOCKED" / dispatch "wire the actual emit calls into real gameplay call
        /// sites") - the single real completion path every login/quest claim (production button
        /// or EditMode test entry) goes through.</summary>
        private DailyLoginQuestClaimResult Apply(DailyLoginQuestClaimResult result)
        {
            RefreshBound();
            if (_statusText != null && !string.IsNullOrEmpty(result?.Message))
                _statusText.text = result.Message;

            if (_telemetryOutbox != null && result != null && result.Status == DailyLoginQuestClaimStatus.Applied)
            {
                string playerId = RetentionTelemetryPlayerId.CurrentOrEmpty();
                string outcome = FormatModeRewardOutcome(result);
                _telemetryOutbox.Enqueue(RetentionTelemetryEvents.ModeRewardClaimed(
                    playerId, "daily_login_quests", $"slot_{result.SlotIndex}", outcome));
                _ = _telemetryOutbox.FlushAsync(System.Threading.CancellationToken.None);
            }
            return result;
        }

        /// <summary>Builds the ModeRewardClaimed outcome string. Omits medals entirely when
        /// zeroed by the dormant event-ledger gate — "medals=0" is its own confusing lie.</summary>
        public static string FormatModeRewardOutcome(DailyLoginQuestClaimResult result)
        {
            if (result == null) return string.Empty;
            string outcome =
                $"gold={result.GoldGranted},materials={result.MaterialsGranted},stamina={result.StaminaGranted}";
            if (result.EventMedalsGranted > 0)
                outcome += $",medals={result.EventMedalsGranted}";
            outcome += $",xp={result.PassSeasonXpGranted}";
            return outcome;
        }

        private void BuildUI()
        {
            TeardownUI();
            _popupMode = false;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (PopupLayout) { BuildPopupUI(); ScreenInputGuard.Apply(_canvasObj); return; }      // MT-69: the popup over the dimmed Home

            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            _canvasObj.AddComponent<CanvasGroup>();
            _canvasObj.AddComponent<UITransitionDriver>().Begin(true, false);
            canvas.sortingOrder = 12;
            MotionKitDepth.Attach(_canvasObj.transform);

            GameObject bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(bg.GetComponent<RectTransform>());
            Image bgImg = bg.GetComponent<Image>();
            bgImg.raycastTarget = false;
            if (PassKit.Available || Resources.Load<Sprite>("UI/DailyLogin3DV1/Quests_Backdrop_1920x1080") != null)
            {
                // MS-33: the approved Daily Login kit replaces the baked shell.
                BuildKitUI(bgImg);
                ScreenInputGuard.Apply(_canvasObj);
                CinzelScreenSkin.Attach(_canvasObj);
                return;
            }
            // 2026-09-29: the approved Daily Login/Quests art (05_daily_login_quests.png) is packaged as
            // UI/DailyLoginQuestsV1/daily_login_quests_landscape_v1 (confirmed byte-identical to the approved reference) -
            // this shell, with its own precisely-measured BackArt/BadgeArt/QuestRowArt geometry, is now the FIRST choice.
            // The RuntimeBackdropLibrary-bound "DailyLogin_Finished_Backdrop_1920x1080" raster is a different, older
            // (unapproved) image; it stays only as a fallback for when the approved shell pack is somehow missing.
            if (DailyLoginQuestsUiLibrary.HasDailyLoginQuestsV1Pack)
                DailyLoginQuestsUiLibrary.ApplyFullscreenShell(bgImg, new Color(0.08f, 0.09f, 0.12f));
            else if (!RegisteredBackdropBound || !RuntimeBackdropLibrary.TryBindOpaqueBackground(bgImg, BackdropFolder, BackdropSurface,
                    overlayName: AtmosphereName, overlayAlpha: AtmosphereAlpha))
                DailyLoginQuestsUiLibrary.ApplyFullscreenShell(bgImg, new Color(0.08f, 0.09f, 0.12f));

            BuildHeader();
            BuildLoginPanel();
            BuildQuestsPanel();
            if (RegisteredBackdropBound && !ShellBound) ApplyProfileLayout();
            ApplyBackdropOpacityRules();
            ScreenInputGuard.Apply(_canvasObj);
        }

        /// <summary>The approved Daily Login/Quests shell bakes its own "DAILY LOGIN", "STREAK" and
        /// "DAILY QUESTS" section titles; drawing the same words again over them produced a doubled,
        /// misregistered title. With the shell art present the static runtime title is suppressed (kept as a
        /// disabled component so structure is unchanged) and only dynamic state text is drawn at runtime.
        /// Without the shell art the runtime title stays as the fallback.</summary>
        // ---- Shell geometry. The approved shell (daily_login_quests_landscape_v1, stretched over the canvas) bakes the
        // BACK button, the clock capsule, six day badges, the streak banner and three quest rows - each with a baked
        // "[runtime]" placeholder or a mock state. Runtime data is drawn over small plates that cover those baked
        // placeholders, and every control is placed exactly over the shell's own art so there is one of each.
        // Rectangles are measured from the 1672x941 art (top-left origin).
        public const float ArtWidth = 1672f;
        public const float ArtHeight = 941f;
        public static readonly Rect BackArt = new Rect(14f, 20f, 206f, 70f);
        public static readonly Rect ClockPlateArt = new Rect(1440f, 30f, 200f, 52f);
        public static readonly Rect[] BadgeArt =
        {
            new Rect(66f, 350f, 96f, 240f), new Rect(183f, 350f, 96f, 240f), new Rect(296f, 350f, 96f, 240f),
            new Rect(412f, 300f, 128f, 330f), new Rect(555f, 350f, 96f, 240f), new Rect(669f, 350f, 96f, 240f),
        };
        public static readonly Rect StatusArt = new Rect(232f, 703f, 480f, 40f);
        public static readonly Rect[] QuestRowArt =
        {
            new Rect(850f, 200f, 772f, 175f), new Rect(850f, 400f, 772f, 175f), new Rect(850f, 600f, 772f, 175f),
        };
        // Offsets inside a quest row (art px from the row's top-left).
        public static readonly Rect RowCopyArt = new Rect(150f, 46f, 285f, 38f);
        public static readonly Rect RowBarArt = new Rect(145f, 105f, 190f, 26f);
        public static readonly Rect RowProgressArt = new Rect(338f, 103f, 92f, 30f);
        public static readonly Rect RowClaimArt = new Rect(562f, 50f, 195f, 86f);
        private static readonly Color MaskColor = new Color(0.055f, 0.065f, 0.075f, 1f);

        public const string BackdropFolder = "DailyLoginQuests"; // Resources subfolder (Resources/UI/DailyLoginQuests/Runtime) - unchanged
        // UI_BETA_V2_Remaining_Screens_GUI_WH_Handoff_2026-09-23: the approved backdrop/atmosphere basename is
        // "DailyLogin", not the folder name "DailyLoginQuests" - the earlier stand-in art under the old basename
        // is removed, this is the one bound asset pair.
        public const string BackdropSurface = "DailyLogin";
        public const string AtmosphereName = "DailyLogin_Atmosphere_Overlay_1920x1080";
        public const float AtmosphereAlpha = 0.32f;     // frozen binding rule: atmosphere 0.32, normal and Reduced Motion
        public const float ContentFillMaxAlpha = 0.18f; // frozen: shell content fill (quest rows) max alpha
        public const float StateWellMaxAlpha = 0.22f;   // frozen: runtime state well (streak banner) max alpha

        /// <summary>True when the registered world backdrop is imported: it replaces the legacy shell raster (which bakes
        /// titles, Back, day badges, claim buttons and "[runtime]" placeholders), so the runtime draws its own controls.</summary>
        /// <summary>Tests can force the legacy-shell fallback (backdrop "not imported") to keep pinning that path.</summary>
        public static bool? BackdropAvailableOverrideForTests;

        public static bool RegisteredBackdropBound =>
            BackdropAvailableOverrideForTests ?? (RuntimeBackdropLibrary.LoadBackdrop(BackdropFolder, BackdropSurface) != null);

        // The baked-shell binding (transparent hit regions over the raster's own art) applies only while that raster is drawn.
        /// <summary>The approved shell (daily_login_quests_landscape_v1) is now always preferred when packaged - see BuildUI.</summary>
        private static bool ShellBound => DailyLoginQuestsUiLibrary.HasDailyLoginQuestsV1Pack;

        private static void SetArt(RectTransform rect, Rect art) =>
            SetNorm(rect, art.xMin / ArtWidth, 1f - art.yMax / ArtHeight, art.xMax / ArtWidth, 1f - art.yMin / ArtHeight);

        /// <summary>A child rect given in art px relative to its parent row's art rect.</summary>
        private static void SetInRow(RectTransform rect, Rect row, Rect child) =>
            SetNorm(rect, child.xMin / row.width, 1f - child.yMax / row.height, child.xMax / row.width, 1f - child.yMin / row.height);

        private static void AddMask(Transform parent, string name, RectTransform rect, Rect art, Rect? row = null)
        {
            GameObject mask = new GameObject(name, typeof(RectTransform), typeof(Image));
            mask.transform.SetParent(parent, false);
            Image image = mask.GetComponent<Image>();
            image.color = MaskColor;
            image.raycastTarget = false;
            if (row.HasValue) SetInRow(image.rectTransform, row.Value, art);
            else if (rect == null) SetInRowOfCanvasTop(image.rectTransform, art);
            else SetArt(image.rectTransform, art);
        }

        /// <summary>Places a child of the header band (canvas top 10%) at an art rect that lies inside that band.</summary>
        private static void SetInRowOfCanvasTop(RectTransform rect, Rect art, TextAnchor? align = null, int fontSize = 0)
        {
            const float band = 0.10f; // canvas height fraction the header band spans (norm 0.90..1)
            float bottom = 1f - art.yMax / ArtHeight, top = 1f - art.yMin / ArtHeight;
            SetNorm(rect, art.xMin / ArtWidth, (bottom - (1f - band)) / band, art.xMax / ArtWidth, (top - (1f - band)) / band);
            Text text = rect.GetComponent<Text>();
            if (text != null)
            {
                if (align.HasValue) text.alignment = align.Value;
                if (fontSize > 0) text.fontSize = fontSize;
            }
        }

        // ---- Beta-wide cohesion handoff, delta 4: exact Daily Login rects per profile (profile pixels, top-left origin).
        private struct ProfileRects
        {
            public Rect Back, Title, Clock, Wallet, Banner;
            public Rect[] Badges, Rows, Claims;
        }

        private static Rect[] Rects(params float[] v)
        {
            var r = new Rect[v.Length / 4];
            for (int i = 0; i < r.Length; i++) r[i] = new Rect(v[i * 4], v[i * 4 + 1], v[i * 4 + 2], v[i * 4 + 3]);
            return r;
        }

        private static readonly ProfileRects[] Profiles =
        {
            new ProfileRects
            {
                Back = new Rect(64, 48, 136, 64), Title = new Rect(224, 48, 720, 64), Clock = new Rect(1504, 48, 336, 64),
                Wallet = new Rect(960, 48, 528, 64), Banner = new Rect(72, 160, 1776, 56),
                Badges = Rects(72, 232, 272, 112, 360, 232, 272, 112, 648, 232, 272, 112, 936, 232, 272, 112, 1224, 232, 272, 112, 1512, 232, 272, 112),
                Rows = Rects(72, 376, 1776, 136, 72, 528, 1776, 136, 72, 680, 1776, 136),
                Claims = Rects(1592, 416, 224, 56, 1592, 568, 224, 56, 1592, 720, 224, 56),
            },
            new ProfileRects
            {
                Back = new Rect(48, 36, 104, 56), Title = new Rect(168, 36, 520, 56), Clock = new Rect(1032, 36, 184, 56),
                Wallet = new Rect(696, 36, 328, 56), Banner = new Rect(48, 104, 1184, 48),
                Badges = Rects(48, 160, 184, 72, 240, 160, 184, 72, 432, 160, 184, 72, 624, 160, 184, 72, 816, 160, 184, 72, 1008, 160, 184, 72),
                Rows = Rects(48, 248, 1184, 100, 48, 356, 1184, 100, 48, 464, 1184, 100),
                Claims = Rects(1048, 270, 152, 56, 1048, 378, 152, 56, 1048, 486, 152, 56),
            },
            new ProfileRects
            {
                Back = new Rect(36, 20, 88, 56), Title = new Rect(136, 20, 420, 56), Clock = new Rect(744, 20, 168, 56),
                Wallet = new Rect(560, 20, 176, 56), Banner = new Rect(36, 88, 888, 48),
                Badges = Rects(36, 144, 140, 64, 180, 144, 140, 64, 324, 144, 140, 64, 468, 144, 140, 64, 612, 144, 140, 64, 756, 144, 140, 64),
                Rows = Rects(36, 224, 888, 84, 36, 316, 888, 84, 36, 408, 888, 84),
                Claims = Rects(776, 238, 136, 56, 776, 330, 136, 56, 776, 422, 136, 56),
            },
        };

        /// <summary>Public for tests: the measured rects for a profile index (0 = 1920x1080, 1 = 1280x720, 2 = 960x540).</summary>
        public static Rect BackRectForTests(int profile) => Profiles[profile].Back;
        public static Rect[] ClaimRectsForTests(int profile) => Profiles[profile].Claims;
        public static Rect[] RowRectsForTests(int profile) => Profiles[profile].Rows;
        public static Rect[] BadgeRectsForTests(int profile) => Profiles[profile].Badges;
        public static Rect BannerRectForTests(int profile) => Profiles[profile].Banner;

        /// <summary>
        /// Places Back, title, clock, streak banner, six day badges, three quest rows and their claim controls at the
        /// measured rects for the current profile. Both content panels span the canvas so every child is a plain canvas
        /// fraction; children of the header band and of a row convert to that parent. The runtime owns every label: the
        /// panel section headers that have no rect in the table are suppressed rather than squeezed in.
        /// </summary>
        private void ApplyProfileLayout()
        {
            if (_canvasObj == null) return;
            int p = CohesionProfile.Current();
            ProfileRects t = Profiles[p];
            Transform c = _canvasObj.transform;

            void Full(string path)
            {
                Transform x = c.Find(path);
                if (x != null) SetNorm((RectTransform)x, 0f, 0f, 1f, 1f);
            }
            Full("DailyLoginPanel");
            Full("DailyQuestsPanel");
            Full("DailyLoginPanel/StreakNodes");
            // The header container is transparent; widen it so the measured Back (y 48..112) lies inside it.
            SetNorm((RectTransform)c.Find("DailyLoginHeader"), 0f, 0.85f, 1f, 1f);

            void Canvas(Transform x, Rect r)
            {
                if (x == null) return;
                CohesionProfile.ToAnchors(r, p, out Vector2 mn, out Vector2 mx);
                CohesionProfile.Place((RectTransform)x, mn, mx);
            }
            // Header band = canvas top 15% (y 0.85..1): a canvas rect converts to band-local fractions.
            void InBand(Transform x, Rect r)
            {
                if (x == null) return;
                CohesionProfile.ToAnchors(r, p, out Vector2 mn, out Vector2 mx);
                CohesionProfile.Place((RectTransform)x, new Vector2(mn.x, (mn.y - 0.85f) / 0.15f), new Vector2(mx.x, (mx.y - 0.85f) / 0.15f));
            }

            // Btn_Back is the shared UiBackButton at its fixed rect: it is not re-placed by this profile.
            InBand(c.Find("DailyLoginHeader/ResetClock"), t.Clock);

            // The screen title is the existing login section header; the two other section labels have no rect and are off.
            Transform title = c.Find("DailyLoginPanel/Header");
            if (title != null)
            {
                Canvas(title, t.Title);
                Text tt = title.GetComponent<Text>();
                if (tt != null) { tt.enabled = true; tt.alignment = TextAnchor.MiddleLeft; tt.raycastTarget = false; }
            }
            foreach (string off in new[] { "DailyLoginPanel/StreakLabel", "DailyQuestsPanel/Header" })
            {
                Text ot = c.Find(off)?.GetComponent<Text>();
                if (ot != null) ot.enabled = false;
            }

            Canvas(c.Find("DailyLoginPanel/StreakStatusBar"), t.Banner);
            for (int i = 0; i < 6; i++) Canvas(c.Find($"DailyLoginPanel/StreakNodes/LoginWell_{i}"), t.Badges[i]);
            for (int i = 0; i < 3; i++)
            {
                Transform row = c.Find($"DailyQuestsPanel/QuestRow_{i}");
                Canvas(row, t.Rows[i]);
                Transform claim = row != null ? row.Find("Btn_Claim") : null;
                if (claim != null)
                {
                    CohesionProfile.ToAnchorsIn(t.Claims[i], t.Rows[i], out Vector2 mn, out Vector2 mx);
                    CohesionProfile.Place((RectTransform)claim, mn, mx);
                }
            }
        }

        /// <summary>Legacy opaque fills sit over the backdrop at the frozen maximum alphas and never take taps.</summary>
        private void ApplyBackdropOpacityRules()
        {
            // Only the legacy RuntimeBackdropLibrary-bound path needs these alpha caps; the approved ShellBound art
            // draws its own explicit colours per-control (e.g. the streak-status plate, the transparent day wells).
            if (_canvasObj == null || !RegisteredBackdropBound || ShellBound) return;
            foreach (Image img in _canvasObj.GetComponentsInChildren<Image>(true))
            {
                if (img.GetComponentInParent<Selectable>() != null) continue;
                // ProgressBar / ProgressFill are runtime data gauges: exempt from the shell alpha caps, never hit regions.
                if (img.name == "ProgressBar" || img.name == "ProgressFill") { img.raycastTarget = false; continue; }
                float cap = img.name.StartsWith("QuestRow_") ? ContentFillMaxAlpha
                          : img.name == "StreakStatusBar" ? StateWellMaxAlpha : -1f;
                if (cap < 0f) continue;
                Color c = img.color;
                img.color = new Color(c.r, c.g, c.b, Mathf.Min(c.a, cap));
                img.raycastTarget = false;
            }
        }

        private static void SuppressBakedDuplicate(Text title)
        {
            if (title != null && ShellBound) title.enabled = false;
        }

        private void BuildHeader()
        {
            GameObject topBar = new GameObject("DailyLoginHeader", typeof(RectTransform));
            topBar.transform.SetParent(_canvasObj.transform, false);
            SetNorm(topBar.GetComponent<RectTransform>(), 0f, 0.90f, 1f, 1f);

            // The one shared Back, at its fixed rect (the child path DailyLoginHeader/Btn_Back is kept for lookups).
            UiBackButton.Create(topBar.transform, () =>
            {
                TeardownUI();
                _onBackToHome?.Invoke();
            });

            if (ShellBound) AddMask(topBar.transform, "ShellMask_Clock", null, ClockPlateArt);

            _clockText = UISharedFoundation.CreateText(topBar.transform, "ResetClock",
                MetagameShellProfileBinding.UtcDayKeyLine(), UITextRole.Body, TextAnchor.MiddleRight,
                Color.white, true, new Vector2(280f, 32f));
            _clockText.fontSize = 24;
            _clockText.fontStyle = FontStyle.Bold;
            _clockText.raycastTarget = false;
            if (ShellBound) SetInRowOfCanvasTop(_clockText.rectTransform, ClockPlateArt, TextAnchor.MiddleCenter, 20);
            else SetNorm(_clockText.rectTransform, 0.72f, 0.2f, 0.97f, 0.8f);

            // No wallet strip here: Daily Login is a secondary screen (final wallet rule).
        }

        private void BuildLoginPanel()
        {
            GameObject panel = new GameObject("DailyLoginPanel", typeof(RectTransform));
            panel.transform.SetParent(_canvasObj.transform, false);
            // With the shell bound, both content panels span the canvas so children are placed straight from the shell's
            // own art coordinates; without it the original proportional layout is kept.
            if (ShellBound) SetNorm(panel.GetComponent<RectTransform>(), 0f, 0f, 1f, 1f);
            else SetNorm(panel.GetComponent<RectTransform>(), 0.04f, 0.08f, 0.48f, 0.88f);

            // NOT restored (CR-UI-SWEEP-RECON-002): MEASURED (DailyLoginQuestsLayoutTests,
            // NeverDrawsArtOnTopOfAnInteractiveControl) to overlap 'LoginWell_5', a real
            // interactive control - present even at committed HEAD, unrelated to any Lane A
            // retune in this file. Lane B's own escape clause applies; stays removed.
            Text header = UISharedFoundation.CreateText(panel.transform, "Header", StringTable.T("dailyloginquestspresenter.daily_login", "DAILY LOGIN"),
                UITextRole.Display, TextAnchor.MiddleCenter, Color.white, true,
                new Vector2(420f, 40f));
            header.fontSize = 28;
            header.fontStyle = FontStyle.Bold;
            UISharedFoundation.ApplyTextShadow(header);
            SetNorm(header.rectTransform, 0.08f, 0.88f, 0.92f, 0.98f);
            SuppressBakedDuplicate(header);

            Text streak = UISharedFoundation.CreateText(panel.transform, "StreakLabel", StringTable.T("dailyloginquestspresenter.streak", "STREAK"),
                UITextRole.Title, TextAnchor.MiddleLeft, Color.white, true,
                new Vector2(200f, 28f));
            streak.fontSize = 24;
            streak.fontStyle = FontStyle.Bold;
            SetNorm(streak.rectTransform, 0.06f, 0.78f, 0.4f, 0.86f);
            SuppressBakedDuplicate(streak);

            GameObject nodes = new GameObject("StreakNodes", typeof(RectTransform));
            nodes.transform.SetParent(panel.transform, false);
            if (ShellBound) SetNorm(nodes.GetComponent<RectTransform>(), 0f, 0f, 1f, 1f);
            else SetNorm(nodes.GetComponent<RectTransform>(), 0.04f, 0.28f, 0.96f, 0.76f);

            _loginRewardTexts = new Text[DailyLoginQuestsOpenValues.ShellLoginWellCount];
            _loginWellButtons = new Button[DailyLoginQuestsOpenValues.ShellLoginWellCount];
            float well = 1f / DailyLoginQuestsOpenValues.ShellLoginWellCount;
            for (int i = 0; i < DailyLoginQuestsOpenValues.ShellLoginWellCount; i++)
            {
                int day = i;
                GameObject node = new GameObject($"LoginWell_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
UIInteractionStateAttachment.Attach(node.GetComponent<Button>(), UIDesignTokens.FrameTier.Tier3Utility);
                node.transform.SetParent(nodes.transform, false);
                Image img = node.GetComponent<Image>();
                Button btn = node.GetComponent<Button>();
                btn.targetGraphic = img;
                _loginWellButtons[i] = btn;
                btn.onClick.AddListener(async () => { DailyLoginQuestClaimResult attempt = await DailyLoginQuestsOpenValues.TryClaimLoginAsync(day); if (_canvasObj != null) ClaimFromButton(attempt); });      // MT-24: server time authority
                if (ShellBound)
                {
                    // The well IS the shell's own day badge: a transparent hit region over it (its baked "DAY n" label
                    // and lock/check art stay), not a second dark frame with a second "Day n" label on top.
                    SetArt(node.GetComponent<RectTransform>(), BadgeArt[i]);
                    img.color = new Color(1f, 1f, 1f, 0f);
                    img.raycastTarget = true;
                    btn.transition = Selectable.Transition.None;
                }
                else
                SetNorm(node.GetComponent<RectTransform>(), i * well + 0.01f, 0.1f, (i + 1) * well - 0.01f, 0.9f);
                // Applied AFTER final positioning - see EmpirePresenter's same fix for why.
                // ListRow, not the default ContentPanel - a real pre-existing oversight, only
                // just exposed once real art started loading (register 2026-08-26, 5724836): the
                // default ContentPanel kind adds a decorative DiamondOverlay child, appropriate
                // for a real content panel but not for this interactive login-claim button - every
                // other row/well ApplyFramedPanel call site in this project already passes
                // ListRow, this was the one that got missed.
                if (!ShellBound)
                UISharedFoundation.ApplyFramedPanel(img, null,
                    UIFrozenTokens.ColorPanel, UIFrozenTokens.ColorHeader,
                    kind: UISharedFoundation.FramedPanelKind.ListRow);

                if (!ShellBound) {
                GameObject dayPlate = new GameObject("DayIndexPlate", typeof(RectTransform));
                dayPlate.transform.SetParent(node.transform, false);
                RectTransform dayPlateRect = dayPlate.GetComponent<RectTransform>();
                SetNorm(dayPlateRect, 0.05f, 0.55f, 0.95f, 0.95f);
                // Over the approved finished backdrop the day label reads through its own outline/shadow: the two stacked 95% black
                // gradient scrims that used to sit behind every label (identical rects, one per direction) were the duplicate blackout boxes.
                if (!RegisteredBackdropBound)
                {
                    Image scrimTop = UISharedFoundation.AddLocalGradientScrim(
                        dayPlate.transform, Vector2.zero, Vector2.zero,
                        UISharedFoundation.GradientDirection.TopToBottom, 0.95f);
                    UISharedFoundation.StretchFull(scrimTop.rectTransform);
                    Image scrimBot = UISharedFoundation.AddLocalGradientScrim(
                        dayPlate.transform, Vector2.zero, Vector2.zero,
                        UISharedFoundation.GradientDirection.BottomToTop, 0.95f);
                    UISharedFoundation.StretchFull(scrimBot.rectTransform);
                }
                Text dayLabel = UISharedFoundation.CreateText(dayPlate.transform, "DayIndex", $"Day {i + 1}",
                    UITextRole.Caption, TextAnchor.UpperCenter, Color.white, true,
                    new Vector2(60f, 22f));
                dayLabel.fontSize = 24;
                dayLabel.fontStyle = FontStyle.Bold;
                UISharedFoundation.ApplyTextShadow(dayLabel);
                RectTransform dayLabelRect = dayLabel.rectTransform;
                dayLabelRect.anchorMin = Vector2.zero;
                dayLabelRect.anchorMax = Vector2.one;
                dayLabelRect.offsetMin = Vector2.zero;
                dayLabelRect.offsetMax = Vector2.zero;
                }

                int gold = DailyLoginQuestsService.LoginDay(i).Gold;
                _loginRewardTexts[i] = UISharedFoundation.CreateText(node.transform, "RewardAmount",
                    $"{gold}g", UITextRole.Body, TextAnchor.MiddleCenter,
                    new Color(0.95f, 0.9f, 0.79f), true, new Vector2(80f, 24f));
                _loginRewardTexts[i].fontSize = 24;
                _loginRewardTexts[i].fontStyle = FontStyle.Bold;
                // Shell bound: the reward reads under its badge (the badge itself carries the baked "DAY n").
                // The tall current-tier badge (index 3) ends lower, so its reward is lifted clear of the streak banner.
                if (ShellBound) SetNorm(_loginRewardTexts[i].rectTransform, -0.05f, -0.16f, 1.05f, 0.0f); // MS-30: below its badge for every day, Day 4 included (it overlapped the Day 4 banner)
                else SetNorm(_loginRewardTexts[i].rectTransform, 0.05f, 0.08f, 0.95f, 0.45f);
                _loginRewardTexts[i].raycastTarget = false;
            }

            GameObject statusBar = new GameObject("StreakStatusBar", typeof(RectTransform), typeof(Image));
            statusBar.transform.SetParent(panel.transform, false);
            statusBar.GetComponent<Image>().raycastTarget = false;
            if (ShellBound)
            {
                // Over the shell's baked banner text ("PAUSED - STREAK NOT RESET" is one mock state); the shell's own
                // banner frame and hourglass stay, and the runtime state copy is printed once, here.
                SetArt(statusBar.GetComponent<RectTransform>(), StatusArt);
                statusBar.GetComponent<Image>().color = new Color(0.13f, 0.10f, 0.07f, 1f);
            }
            else
            {
                SetNorm(statusBar.GetComponent<RectTransform>(), 0.06f, 0.06f, 0.94f, 0.22f);
                // Applied AFTER final positioning - see EmpirePresenter's same fix for why.
                UISharedFoundation.ApplyFramedPanel(statusBar.GetComponent<Image>(), null,
                    UIFrozenTokens.ColorHeader, UIFrozenTokens.ColorBackground,
                    kind: UISharedFoundation.FramedPanelKind.ListRow);
            }

            _statusText = UISharedFoundation.CreateText(statusBar.transform, "StreakStatus",
                DailyLoginQuestsOpenValues.StreakPausedCopy, UITextRole.Title, TextAnchor.MiddleCenter,
                new Color(0.85f, 0.9f, 0.95f), true, new Vector2(700f, 36f));
            _statusText.fontSize = 24;
            _statusText.fontStyle = FontStyle.Bold;
            _statusText.raycastTarget = false;   // state copy never owns a tap
            SetNorm(_statusText.rectTransform, 0.04f, 0.1f, 0.96f, 0.9f);
        }

        private void BuildQuestsPanel()
        {
            GameObject panel = new GameObject("DailyQuestsPanel", typeof(RectTransform));
            panel.transform.SetParent(_canvasObj.transform, false);
            if (ShellBound) SetNorm(panel.GetComponent<RectTransform>(), 0f, 0f, 1f, 1f);
            else SetNorm(panel.GetComponent<RectTransform>(), 0.52f, 0.08f, 0.96f, 0.88f);

            // NOT restored (CR-UI-SWEEP-RECON-002): MEASURED (DailyLoginQuestsLayoutTests,
            // NeverDrawsArtOnTopOfAnInteractiveControl) - this panel's own header scrim was the
            // remaining cause of the same LoginWell_5 overlap after the DailyLoginPanel header
            // scrim above was also found and removed; both panels' headers use the identical
            // 420x60 literal and the test's own (non-1920-scaled) canvas compresses the two
            // panels close enough for a cross-panel collision. Lane B's own escape clause
            // applies; stays removed.
            Text header = UISharedFoundation.CreateText(panel.transform, "Header", StringTable.T("dailyloginquestspresenter.daily_quests", "DAILY QUESTS"),
                UITextRole.Display, TextAnchor.MiddleCenter, Color.white, true,
                new Vector2(420f, 40f));
            header.fontSize = 28;
            header.fontStyle = FontStyle.Bold;
            UISharedFoundation.ApplyTextShadow(header);
            SetNorm(header.rectTransform, 0.08f, 0.88f, 0.92f, 0.98f);
            SuppressBakedDuplicate(header);

            _questCopyTexts = new Text[DailyLoginQuestsOpenValues.DailyQuestSlots];
            _questSubtitleTexts = new Text[DailyLoginQuestsOpenValues.DailyQuestSlots];
            _questRewardTexts = new Text[DailyLoginQuestsOpenValues.DailyQuestSlots];
            _questProgressTexts = new Text[DailyLoginQuestsOpenValues.DailyQuestSlots];
            _questProgressFills = new RectTransform[DailyLoginQuestsOpenValues.DailyQuestSlots];
            _questClaimButtons = new Button[DailyLoginQuestsOpenValues.DailyQuestSlots];
            float rowH = 0.24f;
            for (int i = 0; i < DailyLoginQuestsOpenValues.DailyQuestSlots; i++)
            {
                int quest = i;
                float top = 0.84f - i * (rowH + 0.03f);
                GameObject row = new GameObject($"QuestRow_{i}", typeof(RectTransform), typeof(Image));
                row.transform.SetParent(panel.transform, false);
                row.GetComponent<Image>().raycastTarget = false;
                if (ShellBound)
                {
                    // The shell's own quest row is the frame; the runtime row is only a positioning parent.
                    SetArt(row.GetComponent<RectTransform>(), QuestRowArt[i]);
                    row.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
                }
                else
                {
                    SetNorm(row.GetComponent<RectTransform>(), 0.04f, top - rowH, 0.96f, top);
                    // Applied AFTER final positioning - see EmpirePresenter's same fix for why.
                    UISharedFoundation.ApplyFramedPanel(row.GetComponent<Image>(), null,
                        UIFrozenTokens.ColorPanel, UIFrozenTokens.ColorBackground,
                        kind: UISharedFoundation.FramedPanelKind.ListRow);
                }
                if (ShellBound)
                {
                    AddMask(row.transform, "ShellMask_Copy", null, RowCopyArt, QuestRowArt[i]);
                    AddMask(row.transform, "ShellMask_Progress", null, RowProgressArt, QuestRowArt[i]);
                }

                _questCopyTexts[i] = UISharedFoundation.CreateText(row.transform, "QuestCopy",
                    $"Quest {i + 1}", UITextRole.Body, TextAnchor.MiddleLeft,
                    new Color(0.95f, 0.9f, 0.79f), true, new Vector2(360f, 28f));
                _questCopyTexts[i].fontSize = 24;
                _questCopyTexts[i].fontStyle = FontStyle.Bold;
                _questCopyTexts[i].raycastTarget = false;
                if (ShellBound) SetInRow(_questCopyTexts[i].rectTransform, QuestRowArt[i], RowCopyArt);
                else SetNorm(_questCopyTexts[i].rectTransform, 0.04f, 0.68f, 0.70f, 0.96f);

                _questSubtitleTexts[i] = UISharedFoundation.CreateText(row.transform, "QuestSubtitle", string.Empty, UITextRole.Caption,
                    TextAnchor.MiddleLeft, new Color(0.78f, 0.82f, 0.86f), false, new Vector2(430f, 24f));
                _questSubtitleTexts[i].fontSize = 18; _questSubtitleTexts[i].resizeTextForBestFit = true; _questSubtitleTexts[i].resizeTextMinSize = 18; _questSubtitleTexts[i].resizeTextMaxSize = 20;
                _questSubtitleTexts[i].horizontalOverflow = HorizontalWrapMode.Overflow; _questSubtitleTexts[i].verticalOverflow = VerticalWrapMode.Overflow; _questSubtitleTexts[i].raycastTarget = false;
                SetNorm(_questSubtitleTexts[i].rectTransform, 0.04f, 0.43f, 0.52f, 0.66f);
                _questRewardTexts[i] = UISharedFoundation.CreateText(row.transform, "QuestRewards", string.Empty, UITextRole.Caption,
                    TextAnchor.MiddleLeft, new Color(1f, 0.86f, 0.48f), true, new Vector2(300f, 24f));
                _questRewardTexts[i].fontSize = 18; _questRewardTexts[i].resizeTextForBestFit = true; _questRewardTexts[i].resizeTextMinSize = 18; _questRewardTexts[i].resizeTextMaxSize = 20;
                _questRewardTexts[i].horizontalOverflow = HorizontalWrapMode.Overflow; _questRewardTexts[i].verticalOverflow = VerticalWrapMode.Overflow; _questRewardTexts[i].raycastTarget = false;
                SetNorm(_questRewardTexts[i].rectTransform, 0.53f, 0.43f, 0.70f, 0.66f);

                // The RewardContents caption line (previously drawn only when !ShellBound) is retired 2026-09-29: the
                // approved shell art has no baked spot for it, and ShellBound is now always true whenever the shell
                // pack is imported (which it always is in this repo) - the line was unreachable production code, and
                // drawing it would be exactly the "extra copy not in the approved reference" this dispatch asked to
                // remove. Reward contents remain queryable via QuestRewardContents() for anything that still needs them.
                GameObject progress = new GameObject("ProgressBar", typeof(RectTransform), typeof(Image));
                progress.transform.SetParent(row.transform, false);
                // The bar is a real progress indicator: a dark track with a fill sized to Progress/Target
                // (it used to be a static full-width green block, so 0/1 read as complete).
                progress.GetComponent<Image>().color = new Color(0.06f, 0.08f, 0.10f, 0.75f);
                progress.GetComponent<Image>().raycastTarget = false;
                if (ShellBound) SetInRow(progress.GetComponent<RectTransform>(), QuestRowArt[i], RowBarArt);
                else SetNorm(progress.GetComponent<RectTransform>(), 0.04f, 0.14f, 0.48f, 0.40f);
                GameObject fillObj = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image));
                fillObj.transform.SetParent(progress.transform, false);
                fillObj.GetComponent<Image>().color = new Color(0.2f, 0.55f, 0.32f, 0.8f);
                fillObj.GetComponent<Image>().raycastTarget = false;
                _questProgressFills[i] = fillObj.GetComponent<RectTransform>();
                SetNorm(_questProgressFills[i], 0f, 0f, 0f, 1f);

                // Quest panel 0.44×0.80 of canvas; each row ~0.24 of panel height.
                // NOT restored (CR-UI-SWEEP-RECON-002): this scrim's authored position assumed
                // the progress bar's PRE-retune anchors (0.16-0.52); the bar is now at 0.04-0.48
                // (Lane A). Restoring it verbatim was tried and MEASURED to produce a real
                // OFFCANVAS defect (UiGeometryRegressionTests: QuestRow_0/1 GradientScrim right
                // edge ~84px past the canvas edge) - Lane B's own escape clause applies (a live,
                // reproducible defect at this exact call site), so it stays removed.
                _questProgressTexts[i] = UISharedFoundation.CreateText(row.transform, "ProgressCopy",
                    "0 / 1", UITextRole.Caption, TextAnchor.MiddleLeft,
                    Color.white, true, new Vector2(120f, 22f));
                _questProgressTexts[i].fontSize = 24;
                _questProgressTexts[i].fontStyle = FontStyle.Bold;
                UISharedFoundation.ApplyTextShadow(_questProgressTexts[i]);
                _questProgressTexts[i].raycastTarget = false;
                if (ShellBound) SetInRow(_questProgressTexts[i].rectTransform, QuestRowArt[i], RowProgressArt);
                else SetNorm(_questProgressTexts[i].rectTransform, 0.50f, 0.14f, 0.70f, 0.40f);

                GameObject claim = new GameObject("Btn_Claim", typeof(RectTransform), typeof(Image), typeof(Button));
UIInteractionStateAttachment.Attach(claim.GetComponent<Button>(), UIDesignTokens.FrameTier.Tier3Utility);
                claim.transform.SetParent(row.transform, false);
                Image claimImg = claim.GetComponent<Image>();
                Button claimButton = claim.GetComponent<Button>();
                _questClaimButtons[i] = claimButton;
                HomeV3UiLibrary.ApplyPrimaryActionButton(claimButton, claimImg);
                claimButton.onClick.AddListener(() =>
                    ClaimFromButton(DailyLoginQuestsOpenValues.TryClaimQuest(quest)));
                // Shell bound: exactly over the shell's own claim button, which it covers (no second button beside it).
                if (ShellBound) SetInRow(claim.GetComponent<RectTransform>(), QuestRowArt[i], RowClaimArt);
                else SetNorm(claim.GetComponent<RectTransform>(), 0.72f, 0.18f, 0.96f, 0.82f);
                Text claimText = UISharedFoundation.CreateText(claim.transform, "Text", StringTable.T("dailyloginquestspresenter.claim", "CLAIM"),
                    UITextRole.Body, TextAnchor.MiddleCenter, Color.white, true, new Vector2(140f, 32f));
                claimText.fontSize = 28;
                claimText.fontStyle = FontStyle.Bold;
                UISharedFoundation.StretchFull(claimText.rectTransform);
            }
        }

        private void RefreshBound()
        {
            PlayerProfile profile = SaveManager.SaveData;
            DateTime utc = MyriadOfDragons.Season.ServerClock.UtcNow;      // MT-38: the server's day once known
            DailyLoginQuestsService.EnsureQuestDay(profile, utc);

            if (_statusText != null)
                _statusText.text = profile == null
                    ? StringTable.T("sandbox.daily_login.empty", "No entries yet today.")
                    : DailyLoginQuestsService.StatusCopy(profile, utc);
            if (_clockText != null) _clockText.text = ResetLine(utc);
            if (_popupMode) { RefreshPopup(profile, utc); return; }

            if (KitBound) RefreshKitDays(profile, utc);

            // Today's login is claimed: every well's tap can only refuse, so they stop looking (and being)
            // tappable. Reward amounts and all other copy are unchanged.
            if (_loginWellButtons != null && !KitBound)
            {
                bool loginOpen = !DailyLoginQuestsService.IsLoginClaimedToday(profile, utc);
                foreach (Button wellButton in _loginWellButtons)
                {
                    if (wellButton == null) continue;
                    PresentationControlState.Apply(wellButton, loginOpen);
                    if (wellButton.targetGraphic != null) wellButton.targetGraphic.raycastTarget = loginOpen;
                }
            }

            if (_loginRewardTexts != null && !KitBound)
            {
                int currentTier = DailyLoginQuestsService.CurrentLoginTier(profile);
                for (int i = 0; i < _loginRewardTexts.Length; i++)
                {
                    if (_loginRewardTexts[i] == null) continue;
                    string marker = i == currentTier ? "*" : "";
                    _loginRewardTexts[i].text = LoginRewardContents(i) + marker;      // CR-565: every reward the day pays (Gems included), from the data, not "{gold}g"
                }
            }

            if (_questCopyTexts != null)
            {
                for (int i = 0; i < _questCopyTexts.Length; i++)
                {
                    DailyLoginQuestDefinition quest = DailyLoginQuestsService.GetQuest(profile, i, utc);
                    if (_questCopyTexts[i] != null)
                    {
                        // In-progress is already shown by the bar and n / m; only terminal states add a suffix so the title stays on one line.
                        string state = quest.IsClaimed ? StringTable.T("dailyloginquestspresenter.claimed", "CLAIMED") : (quest.IsComplete ? StringTable.T("dailyloginquestspresenter.ready", "READY") : null);
                        _questCopyTexts[i].text = state == null ? quest.Title : $"{quest.Title} — {state}";
                    }
                    if (_questSubtitleTexts != null && _questSubtitleTexts[i] != null) _questSubtitleTexts[i].text = quest.Subtitle ?? string.Empty;
                    if (_questRewardTexts != null && _questRewardTexts[i] != null) _questRewardTexts[i].text = QuestRewardContents();      // CR-565: the real grants (Gems included), not the fixed per-quest string
                    if (_questProgressTexts[i] != null)
                        _questProgressTexts[i].text = $"{quest.Progress} / {quest.Target}";
                    if (_questProgressFills != null && _questProgressFills[i] != null)
                        SetNorm(_questProgressFills[i], 0f, 0f,
                            quest.Target > 0 ? Mathf.Clamp01((float)quest.Progress / quest.Target) : 0f, 1f);
                    if (_questClaimButtons != null && _questClaimButtons[i] != null)
                    {
                        bool canClaim = quest.IsComplete && !quest.IsClaimed; // MS-47: CLAIM looks and is disabled until the quest is complete
                        if (_questGoButtons != null && i < _questGoButtons.Length && _questGoButtons[i] != null)
                            _questGoButtons[i].gameObject.SetActive(!quest.IsComplete && !quest.IsClaimed && _onGoCampaign != null);
                        _questClaimButtons[i].gameObject.SetActive(canClaim);
                        if (_questClaimIdle != null && i < _questClaimIdle.Length && _questClaimIdle[i] != null)
                        {
                            _questClaimIdle[i].gameObject.SetActive(!canClaim && !(_questGoButtons != null && i < _questGoButtons.Length && _questGoButtons[i] != null && _questGoButtons[i].gameObject.activeSelf)); // grey CLAIM / CLAIMED on the plate's grey well while the real button is hidden
                            _questClaimIdle[i].text = quest.IsClaimed ? StringTable.T("dailyloginquestspresenter.claimed", "CLAIMED") : StringTable.T("dailyloginquestspresenter.claim", "CLAIM");
                        }
                        // Non-interactable AND visibly dimmed (existing gate-and-dim helper), so a claimed
                        // control never looks tappable; art and label are unchanged.
                        PresentationControlState.Apply(_questClaimButtons[i], canClaim);
                        Image claimImage = _questClaimButtons[i].targetGraphic as Image;
                        if (claimImage != null)
                            claimImage.raycastTarget = canClaim;
                        // The whole control goes non-raycast when claimed: its label child must not keep taking taps
                        // (or hide the row beneath) after the button itself is inert. Bounds are untouched.
                        CanvasGroup claimGroup = _questClaimButtons[i].GetComponent<CanvasGroup>();
                        if (claimGroup != null) claimGroup.blocksRaycasts = canClaim;
                        foreach (Graphic g in _questClaimButtons[i].GetComponentsInChildren<Graphic>(true))
                            if (g != claimImage) g.raycastTarget = canClaim;
                    }
                }
            }
        }

        /// <summary>MS-47: the reset line. DEMO build: a live "Resets in HH:MM:SS" to the next UTC midnight from the local clock. A real build has no server day key on this
        /// screen yet and the device clock is never an authority (D3), so it states the fixed rule instead of a countdown.</summary>
        private static string ResetLine(DateTime utc)
        {
#if MOD_DEMO_DATA
            TimeSpan left = utc.Date.AddDays(1) - utc;
            return $"Resets in {(int)left.TotalHours:00}:{left.Minutes:00}:{left.Seconds:00}";
#else
            return StringTable.T("dailyloginquestspresenter.resets_at_00_00_utc", "Resets at 00:00 UTC");
#endif
        }

        private void Update()
        {
            if (_clockText == null || Time.unscaledTime < _nextClockTick) return;
            _nextClockTick = Time.unscaledTime + 1f;
            _clockText.text = ResetLine(MyriadOfDragons.Season.ServerClock.UtcNow);      // MT-38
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
            // Destroy() is deferred to the end of the frame: hide the canvas NOW so a rebuild or Back never
            // leaves two live canvases (two backdrops, two control sets, a raycast dimmer) for a frame.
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
