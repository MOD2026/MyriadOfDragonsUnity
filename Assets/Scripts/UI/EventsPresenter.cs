using System;
using MyriadOfDragons.Data;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>MS-30: the Events destination (opened by Home's Events badge and the top event banner). It shows the active event card and the Battle Pass entry and
    /// nothing else - no tabs and no new data: the event name and countdown come from the same Home banner source (hidden when there is no active event), and the
    /// Battle Pass button opens the existing Battle Pass screen. Back returns to Home.</summary>
    public class EventsPresenter : MonoBehaviour
    {
        public const string CanvasName = "EventsCanvas";

        /// <summary>The active event as Home's banner source reports it: <c>name</c> and the formatted remaining time. Null/empty name = no active event.</summary>
        public delegate bool ActiveEventProvider(out string name, out string countdown);

        private GameObject _canvasObj;
        private Action _onBack, _onOpenBattlePass;
        private ActiveEventProvider _event;

        public GameObject CanvasObjectForTests => _canvasObj;

        public void Initialize(Action onBack, ActiveEventProvider activeEvent, Action onOpenBattlePass)
        {
            if (!ReleaseFlags.BattlePassVisible && !ReleaseFlags.BetaUnlockAllEnabled) { onBack?.Invoke(); return; }
            _onBack = onBack;
            _onOpenBattlePass = onOpenBattlePass;
            _event = activeEvent;
            BuildUI();
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(_canvasObj.transform, true); GuildKit.MoveDemoTagTopRight(_canvasObj.transform);      // CR-1508 (P1508 item 5): the leaderboard, pass level and XP here are fixed sample values: the CLOSED TEST DATA label, top right like the Battle Pass screen
            UiMotionKit.AddPress(_canvasObj.transform);
            UiMotionKit.AddGlowToButtons(_canvasObj.transform, "Btn_RewardClaim_*", "Btn_BattlePass");
            UiMotionKit.AddPopIn(_canvasObj);
        }

        private void BuildUI()
        {
            TeardownUI();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();

            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            _canvasObj.AddComponent<CanvasGroup>();
            _canvasObj.AddComponent<UITransitionDriver>().Begin(true, false);
            canvas.sortingOrder = 12;
            CinzelScreenSkin.Attach(_canvasObj);
            ScreenMotion.Attach(_canvasObj.transform, AmbientPreset.GoldDust);

            GameObject bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(bg.GetComponent<RectTransform>());
            Image bgImg = bg.GetComponent<Image>();
            bgImg.color = new Color(0.08f, 0.09f, 0.11f);
            bgImg.raycastTarget = false;
            DeckShellKit.BindBackdrop(bgImg);

            Text title = Label(_canvasObj.transform, "Title", StringTable.T("eventspresenter.events", "EVENTS"), new Vector4(680f, 40f, 560f, 60f), 36, TextAnchor.MiddleCenter, true);
            title.color = new Color(0.95f, 0.92f, 0.82f);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 22;
            title.resizeTextMaxSize = 36;
            title.horizontalOverflow = HorizontalWrapMode.Overflow;
            title.verticalOverflow = VerticalWrapMode.Truncate;

            UiBackButton.Create(_canvasObj.transform, () =>
            {
                Action back = _onBack;
                TeardownUI();
                back?.Invoke();
            });

            // The active event card: present only when the banner source reports an active event (no event = no card; nothing is invented).
            string eventName = null, countdown = null;
            bool hasEvent = _event != null && _event(out eventName, out countdown) && !string.IsNullOrWhiteSpace(eventName);
            if (!hasEvent) hasEvent = LiveEvents.TryCurrent(ServerClock.UtcNow, out eventName, out countdown);      // MT-50: the live-ops calendar (config) when the server banner reports none
            string nextLine = LiveEvents.NextEventLine(ServerClock.UtcNow);      // MT-50: always a real line, never an empty state
            title.text = hasEvent ? "EVENTS" : StringTable.T("eventspresenter.battle_pass", "BATTLE PASS"); // MS-45 N-42: with no event the screen holds only the pass, so it is named for it
            Transform cv = _canvasObj.transform;
            // MS-46 (UX63 Events): a hero banner (runtime event name and timer) over a lower row of the Battle Pass card and a season card. The data has no event
            // rewards and no leaderboard, so neither strip is drawn; the lower row is filled with the real pass and season facts instead.
            float top = 150f;
            if (hasEvent)
            {
                title.enabled = false; // the hero carries the name
                DeckShellKit.AddPanel(cv, "EventCard", "C_DescriptionPanel_FrameRing", new Vector4(48f, 128f, 1824f, 232f));
                Text en = Label(cv, "EventName", eventName, new Vector4(96f, 150f, 1728f, 92f), 64, TextAnchor.MiddleCenter, true);
                en.color = new Color(1f, 0.9f, 0.62f);
                en.resizeTextForBestFit = true; en.resizeTextMinSize = 22; en.resizeTextMaxSize = 64;
                en.horizontalOverflow = HorizontalWrapMode.Wrap;
                en.verticalOverflow = VerticalWrapMode.Truncate;
                DeckShellKit.AddPanel(cv, "EventTimerPlate", "C_DescriptionPanel_FrameRing", new Vector4(640f, 262f, 640f, 70f));
                Text timer = Label(cv, "EventCountdown", countdown ?? string.Empty, new Vector4(660f, 270f, 600f, 54f), 30, TextAnchor.MiddleCenter, true);
                top = 450f;      // P2620: the name and the timer stay where the card puts them (the plate-field placement moved them off the card, leaving an empty header and a ghost title); the next-event strip and the lower row sit BELOW the card, not over it
            }
            DeckShellKit.AddPanel(cv, "NextEventPlate", "C_DescriptionPanel_FrameRing", new Vector4(280f, hasEvent ? 372f : 206f, 1360f, 62f));
            Text nextEventLine = Label(_canvasObj.transform, "NextEventLine", nextLine, new Vector4(320f, hasEvent ? 382f : 216f, 1280f, 42f), 24, TextAnchor.MiddleCenter, true);
            nextEventLine.resizeTextForBestFit = true; nextEventLine.resizeTextMinSize = 22; nextEventLine.resizeTextMaxSize = 28; nextEventLine.horizontalOverflow = HorizontalWrapMode.Wrap; nextEventLine.verticalOverflow = VerticalWrapMode.Truncate; nextEventLine.color = new Color(0.82f, 0.9f, 1f);
            if (!hasEvent) top = 196f;
            float h = 1040f - top;

            // ---- Battle Pass card (left): name, the real XP bar and line, the next free tier's reward, OPEN BATTLE PASS
            DeckShellKit.AddPanel(cv, "BattlePassCard", "C_DescriptionPanel_FrameRing", new Vector4(48f, top, 1140f, h));
            Text passName = Label(cv, "BattlePassName", StringTable.T("eventspresenter.battle_pass", "BATTLE PASS"), new Vector4(96f, top + 0.06f * h, 1044f, 70f), 52, TextAnchor.MiddleLeft, true);
            passName.color = new Color(1f, 0.9f, 0.62f);
            passName.gameObject.SetActive(hasEvent);
            Text passSubtitle = Label(cv, "BattlePassSubtitle", StringTable.T("eventspresenter.tiers_quests_and_rewards", "Tiers, quests and rewards"), new Vector4(96f, top + 0.06f * h + 76f, 1044f, 40f), 26, TextAnchor.MiddleLeft, false);
            passSubtitle.gameObject.SetActive(hasEvent);

            float barY = top + 0.34f * h;
            PlayerProfile profile = SaveSystem.CurrentProfile ?? SaveManager.SaveData;
            int xp = profile != null ? profile.passSeasonXp : 0;
            float frac = BattlePassOpenValues.SeasonXpPerTier is int perTier && perTier > 0 ? Mathf.Clamp01(xp / (float)perTier) : 0f;
            Label(cv, "XpLabel", StringTable.T("eventspresenter.season_xp", "SEASON XP"), new Vector4(96f, barY - 44f, 400f, 38f), 26, TextAnchor.MiddleLeft, true);
            Image track = DeckShellKit.AddFill(cv, "XpTrack", new Vector4(96f, barY, 1044f, 34f), new Color(0.2f, 0.25f, 0.34f, 0.95f));      // P2620: a visible empty track (it was the same near-black as the card)
            DeckShellKit.AddFill(cv, "XpFill", new Vector4(98f, barY + 2f, Mathf.Max(0f, 1040f * frac), 30f), new Color(0.18f, 0.62f, 0.4f, 1f));
            Label(cv, "XpValues", MetagameShellProfileBinding.PassTierProgressLine(), new Vector4(96f, barY + 42f, 1044f, 38f), 26, TextAnchor.MiddleLeft, false);

            int claimed = BattlePassOpenValues.ClaimedFreeTierCount(profile);
            int tiers = BattlePassOpenValues.FreeTierGold.Length;
            string next = claimed < tiers ? $"Next free reward: tier {claimed + 1}, {BattlePassOpenValues.FreeTierGold[claimed]:N0} Gold" : StringTable.T("eventspresenter.all_free_tiers_claimed", "All free tiers claimed");
            Label(cv, "NextReward", $"Free tiers claimed: {claimed} / {tiers}", new Vector4(96f, top + 0.62f * h, 1044f, 40f), 28, TextAnchor.MiddleLeft, true);
            Label(cv, "NextRewardLine", next, new Vector4(96f, top + 0.62f * h + 46f, 1044f, 40f), 26, TextAnchor.MiddleLeft, false);

            GameObject open = new GameObject("Btn_BattlePass", typeof(RectTransform), typeof(Image), typeof(Button));
            open.transform.SetParent(cv, false);
            DeckShellKit.Place((RectTransform)open.transform, new Vector4(96f + (1044f - 420f) * 0.5f, top + h - 110f, 420f, 84f));
            Image oi = open.GetComponent<Image>();
            DeckShellKit.SkinButton(oi, "Collection_UpgradeButton_Empty", false);
            if (oi.sprite == null) oi.color = new Color(0.66f, 0.43f, 0.1f, 0.95f);
            if (oi.sprite != null) oi.color = Color.white;
            Button ob = open.GetComponent<Button>();
            ob.targetGraphic = oi;
            ob.transition = Selectable.Transition.None;
            ob.onClick.AddListener(() => { Action openPass = _onOpenBattlePass; TeardownUI(); openPass?.Invoke(); });
            Text ot = Label(open.transform, "Text", StringTable.T("eventspresenter.open_battle_pass", "OPEN BATTLE PASS"), new Vector4(0f, 0f, 0f, 0f), 28, TextAnchor.MiddleCenter, true); // MS-35 MISS-4: the entry is named
            UISharedFoundation.StretchFull(ot.rectTransform);
            ot.color = new Color(0.12f, 0.08f, 0.02f);

            // ---- season card (right): the real season facts from the pass values
            DeckShellKit.AddPanel(cv, "SeasonCard", "C_DescriptionPanel_FrameRing", new Vector4(1212f, top, 660f, h));
            Label(cv, "SeasonTitle", StringTable.T("eventspresenter.season", "SEASON"), new Vector4(1236f, top + 0.05f * h, 612f, 60f), 44, TextAnchor.MiddleCenter, true).color = new Color(1f, 0.9f, 0.62f);
            Label(cv, "SeasonLength", BattlePassOpenValues.SeasonLengthCopy, new Vector4(1236f, top + 0.05f * h + 80f, 612f, 44f), 30, TextAnchor.MiddleCenter, true);
            if (BattlePassOpenValues.ClaimGraceDays is int grace)
            {
                Text g = Label(cv, "SeasonGrace", $"Tiers can be claimed for {grace} days after the season ends.", new Vector4(1236f, top + 0.05f * h + 140f, 612f, 110f), 26, TextAnchor.UpperCenter, false);
                g.horizontalOverflow = HorizontalWrapMode.Wrap;
            }
            Text reset = Label(cv, "SeasonReset", MetagameShellProfileBinding.UtcDayKeyLine(), new Vector4(1236f, top + 0.05f * h + 270f, 612f, 40f), 26, TextAnchor.UpperCenter, false);
            PlateTextField.Place(cv.Find("SeasonCard") as RectTransform, reset,
                PlateTextField.Load("Events_BP_UnlockPremium_WingPlate_Season", "season_label"));
            if (MyriadOfDragons.Metagame.ReviewBuild.IsOn || ReleaseFlags.ClosedTestSandboxEnabled) BuildReviewLayer(eventName, countdown, nextLine);      // P2536: the closed beta (sandbox data) shows the festival layer too: the hero banner with the event and countdown INSIDE it, the claim row of rewards, the pass and the leaderboard; the plain cards behind it had an empty header box and a ghost event title      // CR-214 (5)
        }

        // ---- MT-69 item 2: the festival on EventsV3_3DV1 without boxes. One banner at the top with the countdown; the six rewards are portrait icons with a state pill under each (CLAIMED, CLAIM, LOCKED);
        // the Battle Pass and the leaderboard are plain lists on the scene. Everything is a control: CLAIM claims, OPEN opens the pass, a leaderboard row opens the player's profile popup.
        private static Sprite Ev(string piece) => EmpireSpriteLoader.Load("UI/EventsV3_3DV1/pieces/" + piece);

        public enum RewardState { Claimed, Claim, Locked }

        /// <summary>Which of the six rewards are taken. A reward can be claimed once the one before it is.</summary>
        private readonly bool[] _rewardTaken = { true, true, false, false, false, false };
        private GameObject _eventsLayer;
        private Text _eventStatus;
        private GameObject _profilePopup;

        public static RewardState StateOf(bool[] taken, int index)
        {
            if (taken[index]) return RewardState.Claimed;
            return ReleaseFlags.BetaUnlockAllEnabled || index == 0 || taken[index - 1] ? RewardState.Claim : RewardState.Locked;
        }

        public RewardState RewardStateForTests(int index) => StateOf(_rewardTaken, index);
        public GameObject ProfilePopupForTests => _profilePopup;
        public string EventStatusForTests => _eventStatus != null ? _eventStatus.text : null;

        /// <summary>Claims reward <paramref name="index"/> if it is claimable. Returns true when it was.</summary>
        public bool ClaimRewardForTests(int index) => ClaimReward(index);

        private bool ClaimReward(int index)
        {
            if (index < 0 || index >= _rewardTaken.Length || StateOf(_rewardTaken, index) != RewardState.Claim) return false;
            _rewardTaken[index] = true;
            AudioService.PlayUi("UI_Claim");
            if (_lastEventName != null) BuildReviewLayer(_lastEventName, _lastCountdown, _lastNextLine);
            if (_eventStatus != null) _eventStatus.text = StringTable.T("eventspresenter.reward_claimed", "Reward claimed.");
            return true;
        }

        private string _lastEventName, _lastCountdown, _lastNextLine;
        private static readonly string[] LeaderNames = { "Nythera", "Kaelthar", "Seraphine", "Darian", "Lunareth" };
        private static readonly int[] LeaderScores = { 328410, 301225, 287660, 243910, 228775 };

        private void BuildReviewLayer(string eventName, string countdown, string nextLine)
        {
            _lastEventName = eventName ?? string.Empty; _lastCountdown = countdown; _lastNextLine = nextLine;
            Transform cv = _canvasObj.transform;
            if (_eventsLayer != null) { if (Application.isPlaying) { _eventsLayer.SetActive(false); Destroy(_eventsLayer); } else DestroyImmediate(_eventsLayer); _eventsLayer = null; }
            for (int i = 0; i < cv.childCount; i++)
            {
                Transform ch = cv.GetChild(i);
                if (ch.name == "Background" || ch.name == "Btn_Back" || ch.name.StartsWith("UiBack") || ch.name == "EventsReviewLayer") continue;
                if (ch.GetComponent<Button>() != null && ch.name.Contains("Back")) continue;
                ch.gameObject.SetActive(false);
            }
            Image bd = cv.Find("Background") != null ? cv.Find("Background").GetComponent<Image>() : null;
            Sprite arena = Resources.Load<Sprite>("UI/EventsV3_3DV1/Event_Backdrop_1920x1080");
            if (bd != null && arena != null) { bd.sprite = arena; bd.color = Color.white; bd.preserveAspect = false; }
            var rootGo = new GameObject("EventsReviewLayer", typeof(RectTransform)); rootGo.transform.SetParent(cv, false);
            UISharedFoundation.StretchFull((RectTransform)rootGo.transform);
            _eventsLayer = rootGo;
            Transform r = rootGo.transform;
            Color gold = new Color(0.96f, 0.80f, 0.42f), ivory = new Color(0.96f, 0.92f, 0.82f);

            // ONE banner at the top: the crest, the event name and the countdown
            Guild3D.Piece(r, "EventHeroBanner", "EventsV3_3DV1", "Banner_Event_Hero", 410f, 0f, 1100f, 1100f * 360f / 1280f);
            Text eventNameText = Guild3D.Label(r, "EventName", string.IsNullOrEmpty(eventName) ? StringTable.T("eventspresenter.moonlit_festival", "MOONLIT FESTIVAL") : eventName.ToUpperInvariant(), 680f, 52f, 660f, 80f, 52, gold, true);
            eventNameText.resizeTextForBestFit = true; eventNameText.resizeTextMinSize = 22; eventNameText.resizeTextMaxSize = 52; eventNameText.horizontalOverflow = HorizontalWrapMode.Wrap; eventNameText.verticalOverflow = VerticalWrapMode.Truncate;
            string datesLine = LiveEvents.DateRangeLine(ServerClock.UtcNow);      // P2665: the real dates of the running event from the live calendar (Resources/Config/live_events.json), not a slogan
            Text eventTag = Guild3D.Label(r, "EventTag", string.IsNullOrEmpty(datesLine) ? StringTable.T("eventspresenter.light_together_higher_forever", "LIGHT TOGETHER   *   HIGHER FOREVER") : StringTable.F("eventspresenter.event_dates", "{0} UTC", datesLine), 680f, 138f, 660f, 30f, 22, ivory, false);
            eventTag.resizeTextForBestFit = true; eventTag.resizeTextMinSize = 18; eventTag.resizeTextMaxSize = 22; eventTag.horizontalOverflow = HorizontalWrapMode.Overflow; eventTag.verticalOverflow = VerticalWrapMode.Overflow;
            Image ends = Guild3D.Piece(r, "EndsIn", "EventsV3_3DV1", "EV_EndsIn_Plate_Empty", 830f, 186f, 360f, 360f * 52f / 340f);
            PlateField ew = PlateTextField.Load("EV_EndsIn_Plate_Empty", "label_window", "UI/plate_text_fields_eventsv3_3dv1");
            Guild3D.FieldIn(ends.transform, ew, "Timer", (countdown ?? string.Empty).ToUpperInvariant(), 24, ivory, true, TextAnchor.MiddleCenter);
            Guild3D.Piece(r, "NextEventPlate", "EventsV3_3DV1", "EV_Leaderboard_Row_Empty", 680f, 314f, 560f, 48f);      // CR-621: the long plate is 11.6:1 (601 x 52); 560 x 48 keeps its ratio (the 198 x 51 claimed label was stretched 5.4x)
            Text nextEventLine = Guild3D.Label(r, "NextEventLine", nextLine, 700f, 320f, 520f, 34f, 24, gold, true);
            nextEventLine.resizeTextForBestFit = true; nextEventLine.resizeTextMinSize = 22; nextEventLine.resizeTextMaxSize = 24; nextEventLine.horizontalOverflow = HorizontalWrapMode.Wrap; nextEventLine.verticalOverflow = VerticalWrapMode.Truncate;

            // the six rewards: a portrait icon and a state pill, no tile frame
            string[] art = { "UI/SpellObjects3DV1/oracle_sight", "UI/SpellObjects3DV1/mend", "UI/SpellObjects3DV1/stonewall", "UI/SpellObjects3DV1/windstep", "UI/SpellObjects3DV1/firestorm", "UI/SpellObjects3DV1/war_cry" };
            for (int i = 0; i < 6; i++)
            {
                float x = 160f + i * 285f, y = 372f;
                RewardState st = StateOf(_rewardTaken, i);
                Image pic = Guild3D.Piece(r, "RewardArt_" + i, "EventsV3_3DV1", "EV_RewardTile_FrameRing", x + 24f, y, 202f, 202f);
                pic.sprite = Resources.Load<Sprite>(art[i]); pic.preserveAspect = true; pic.color = st == RewardState.Locked ? new Color(0.4f, 0.4f, 0.45f, 1f) : Color.white; pic.enabled = pic.sprite != null;
                string lp = st == RewardState.Claim ? "EV_RewardTile_ClaimButton_Empty" : st == RewardState.Locked ? "EV_RewardTile_Label_Locked_Empty" : "EV_RewardTile_Label_Claimed_Empty";
                string text = st == RewardState.Claim ? StringTable.T("eventspresenter.claim", "CLAIM") : st == RewardState.Locked ? StringTable.T("eventspresenter.locked", "LOCKED") : StringTable.T("eventspresenter.claimed", "CLAIMED");
                int index = i;
                Image pill;
                if (st == RewardState.Claim)
                {
                    {   // CR-1164 (P1164): a claim that can be tapped has a soft gold glow behind its plate
                        var gl = new GameObject("ClaimGlow_" + i, typeof(RectTransform), typeof(Image)); gl.transform.SetParent(r, false);
                        Guild3D.PlaceTopLeft((RectTransform)gl.transform, x - 28f, y + 186f, 299f, 106f);
                        Image gli = gl.GetComponent<Image>(); gli.sprite = CombatFx.Glow(); gli.color = new Color(1f, 0.82f, 0.35f, 0.75f); gli.raycastTarget = false;
                    }
                    Button claim = Guild3D.PieceButton(r, "Btn_RewardClaim_" + i, "EventsV3_3DV1", lp, x + 8f, y + 210f, 235f, 56f, () => ClaimReward(index)); TouchTarget.Expand(claim);      // CR-516: 88 px hit area. CR-621: 203 x 48 art = 4.2:1, 235 x 56
                    pill = claim.GetComponent<Image>();
                }
                else { pill = Guild3D.Piece(r, "RewardPill_" + i, "EventsV3_3DV1", lp, x + 20f, y + 214f, 210f, 210f * 48f / 196f); if (st == RewardState.Claimed) pill.color = new Color(0.72f, 0.72f, 0.78f, 0.85f); }      // CR-1164: a claimed reward is muted
                Color stateColor = st == RewardState.Claim ? new Color(0.12f, 0.08f, 0.03f, 1f) : ivory;
                Guild3D.FieldIn(pill.transform, PlateTextField.Load(lp, "label_window", "UI/plate_text_fields_eventsv3_3dv1"), "State", text, 22, stateColor, true, TextAnchor.MiddleCenter);
            }
            _eventStatus = Guild3D.Label(r, "EventStatus", string.Empty, 480f, 640f, 960f, 36f, 24, gold, true);

            // the Battle Pass, on the scene (CR-1520: only when the battle_pass release flag is on; the level, XP and next reward below are fixed samples)
            if (MyriadOfDragons.Metagame.ReleaseFlags.BattlePassVisible)
            {
            Text passTitle = Guild3D.Label(r, "PassTitle", StringTable.T("eventspresenter.festival_battle_pass", "FESTIVAL BATTLE PASS"), 360f, 690f, 560f, 64f, 32, gold, true, TextAnchor.MiddleLeft);
            passTitle.resizeTextForBestFit = true; passTitle.resizeTextMinSize = 22; passTitle.resizeTextMaxSize = 32;
            Guild3D.Label(r, "PassSub", StringTable.T("eventspresenter.complete_quests_earn_rewards_unlock_excl", "COMPLETE QUESTS  *  EARN REWARDS  *  UNLOCK EXCLUSIVES"), 360f, 752f, 600f, 30f, 22, ivory, false, TextAnchor.MiddleLeft);
            Image med = Guild3D.Piece(r, "LevelMedallion", "EventsV3_3DV1", "EV_LevelMedallion_Empty", 110f, 780f, 144f, 156f);
            Guild3D.FieldIn(med.transform, PlateTextField.Load("EV_LevelMedallion_Empty", "number_window", "UI/plate_text_fields_eventsv3_3dv1"), "Lv", "28", 40, ivory, true, TextAnchor.MiddleCenter);
            Guild3D.Piece(r, "XpTrack", "EventsV3_3DV1", "EV_XpBar_Track_Empty", 290f, 818f, 460f, 460f * 30f / 330f);
            Image fill = Guild3D.Piece(r, "XpFill", "EventsV3_3DV1", "EV_XpBar_Fill_Cyan", 292f, 818f, 456f, 456f * 30f / 330f); fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillAmount = 0.42f;
            Guild3D.Label(r, "XpText", StringTable.T("eventspresenter.420_1000_xp", "420 / 1000 XP"), 290f, 862f, 300f, 34f, 24, ivory, true, TextAnchor.MiddleLeft);
            Text nextReward = Guild3D.Label(r, "NextRewardLabel", StringTable.T("eventspresenter.next_reward_lv_30", "NEXT REWARD  LV. 30"), 770f, 810f, 300f, 42f, 22, ivory, false, TextAnchor.MiddleLeft);
            nextReward.resizeTextForBestFit = true; nextReward.resizeTextMinSize = 22; nextReward.resizeTextMaxSize = 22;
            Button open = Guild3D.PieceButton(r, "Btn_BattlePass", "EventsV3_3DV1", "EV_Open_Button_Empty", 380f, 946f, 400f, 400f * 78f / 373f, () => { Action openPass = _onOpenBattlePass; TeardownUI(); openPass?.Invoke(); });
            Guild3D.FieldIn(open.transform, PlateTextField.Load("EV_Open_Button_Empty", "label_window", "UI/plate_text_fields_eventsv3_3dv1"), "Text", StringTable.T("eventspresenter.open", "OPEN"), 28, ivory, true, TextAnchor.MiddleCenter);
            }

            // the leaderboard: rank, name, score; each row opens the player's profile
            Guild3D.Label(r, "LbHeading", StringTable.T("eventspresenter.event_leaderboard", "EVENT LEADERBOARD"), 1040f, 690f, 760f, 52f, 30, gold, true, TextAnchor.MiddleLeft);
            string[] medals = { "EV_LeaderboardMedal_1_Gold_Empty", "EV_LeaderboardMedal_2_Silver_Empty", "EV_LeaderboardMedal_3_Bronze_Empty" };
            for (int i = 0; i < Mathf.Min(LeaderNames.Length, 3); i++)      // CR-522 (P522): rows are 88 px tall (touch gate), so the panel shows the top three; ranks 4-5 do not fit in the 296 px under the heading
            {
                float y = 744f + i * 92f;
                int rank = i + 1; string who = LeaderNames[i]; int score = LeaderScores[i];
                Button row = Guild3D.PieceButton(r, "Btn_LbRow_" + i, "EventsV3_3DV1", "EV_Leaderboard_Row_Empty", 1040f, y, 800f, 88f, () => OpenProfile(rank, who, score));
                row.GetComponent<Image>().sprite = null; row.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.004f);
                if (i < 3) Guild3D.Piece(row.transform, "Medal", "EventsV3_3DV1", medals[i], 0f, 16f, 52f, 56f);
                else Guild3D.Label(row.transform, "Rank", rank.ToString(), 0f, 0f, 52f, 88f, 30, ivory, true);
                Guild3D.Label(row.transform, "Name", who, 76f, 0f, 454f, 88f, 30, ivory, true, TextAnchor.MiddleLeft);
                Guild3D.Label(row.transform, "Score", score.ToString("N0"), 540f, 0f, 250f, 88f, 30, gold, true, TextAnchor.MiddleRight);
            }
            UiMotionKit.AddPress(_eventsLayer.transform);
            UiMotionKit.AddGlowToButtons(_eventsLayer.transform, "Btn_RewardClaim_*", "Btn_BattlePass");
        }

        private void OpenProfile(int rank, string who, int score)
        {
            if (_profilePopup != null) { if (Application.isPlaying) { _profilePopup.SetActive(false); Destroy(_profilePopup); } else DestroyImmediate(_profilePopup); }
            _profilePopup = PlayerProfilePopup.Build(_canvasObj.transform, who, rank, score, () => _profilePopup = null);
        }

        private static Text Label(Transform parent, string name, string content, Vector4 box, int size, TextAnchor anchor, bool bold)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            if (box.z > 0f) DeckShellKit.Place((RectTransform)go.transform, box);
            Text t = go.GetComponent<Text>();
            t.font = bold ? HomeArtBoundLayout.CinzelBold() : HomeArtBoundLayout.CinzelRegular();
            t.text = content;
            t.fontSize = Mathf.Max(22, size);
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.alignment = anchor;
            t.color = new Color(0.93f, 0.90f, 0.80f);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public void TeardownUI()
        {
            if (_canvasObj == null) return;
            if (Application.isPlaying) { _canvasObj.SetActive(false); Destroy(_canvasObj); }
            else DestroyImmediate(_canvasObj);
            _canvasObj = null;
        }

        private void OnDestroy() => TeardownUI();
    }

    /// <summary>CR-579: draws the V5 utility pieces at a top-left pixel rect.</summary>
    internal static class UtilityPieceKit
    {
        public static Sprite Get(string folder, string piece) => Resources.Load<Sprite>("UI/UtilityPieces4DV1/" + folder + "/" + piece);

        public static Image AddSprite(Transform parent, string name, Sprite sp, float x, float y, float w, float h, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Guild3D.PlaceTopLeft((RectTransform)go.transform, x, y, w, h);
            Image img = go.GetComponent<Image>();
            img.sprite = sp;
            img.type = sp != null && sp.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            img.preserveAspect = false;
            img.raycastTarget = raycast;
            if (sp == null) img.color = Color.clear;
            return img;
        }

        public static Image Add(Transform parent, string name, string folder, string piece, float x, float y, float w, float h, bool raycast = false)
        {
            Sprite sp = Get(folder, piece);
            if (sp == null) Debug.LogWarning("[UtilityPieceKit] Missing sprite " + folder + "/" + piece);
            return AddSprite(parent, name, sp, x, y, w, h, raycast);
        }

        public static Button AddButton(Transform parent, string name, string folder, string piece, float x, float y, float w, float h, UnityEngine.Events.UnityAction onClick, bool enabled = true)
        {
            Image img = Add(parent, name, folder, piece, x, y, w, h, true);
            img.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            Button b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            b.interactable = enabled;
            if (onClick != null) b.onClick.AddListener(onClick);
            TouchTarget.Expand(img);      // CR-522: 88 px hit area
            return b;
        }
    }
}
