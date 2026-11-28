using MyriadOfDragons.Cards;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>MT-69 item 1: Daily Login and Quests as a popup over the dimmed Home. Header "Daily Login" and the reset clock, seven day chips in one row, three quest rows (icon, text, progress bar, reward chips, GO or CLAIM),
    /// and the active avatar standing bottom-left, breathing through <see cref="FigureMotionRig"/>. Text is 24 px, spacing a 12 px grid. No parchment sheet, no heavy frame. Claims go through the same service and the same claim moment as before.</summary>
    public partial class DailyLoginQuestsPresenter
    {
        /// <summary>The popup layout. The earlier full-page kit layout stays behind this switch for the tests that were written against it.</summary>
        public static bool PopupLayout = false;

        private bool _popupMode;
        private Image[] _dayChips;
        private Text[] _dayLabels, _dayRewards;
        private Button[] _dayClaimButtons;
        private Text[] _questClaimedLabels;
        private Image _cameo;

        public const float PopX = 360f, PopY = 70f, PopW = 1200f, PopH = 940f, Grid = 12f;

        public Image AvatarCameoForTests => _cameo;
        public bool IsPopupForTests => _popupMode;
        public Button[] DayClaimButtonsForTests => _dayClaimButtons;
        public Button[] QuestGoButtonsForTests => _questGoButtons;
        public Button[] QuestClaimButtonsForTests => _questClaimButtons;

        private static readonly Color Gold = new Color(1f, 0.88f, 0.55f), Ivory = new Color(0.96f, 0.92f, 0.80f), Dim = new Color(0.80f, 0.78f, 0.70f);

        private void BuildPopupUI()
        {
            _popupMode = true;
            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            canvas.sortingOrder = 150;
            CinzelScreenSkin.Attach(_canvasObj);
            Transform root = _canvasObj.transform;

            Image dim = UtilityPiece(root, "Dim", "DL_Pill_BlueDark", 0f, 0f, 1920f, 1080f, Vector4.zero);
            dim.color = new Color(0f, 0f, 0f, 0.18f); dim.raycastTarget = true;
            Image pop = UtilityPiece(root, "Popup", "DL_Bar_Wide", PopX, PopY, PopW, PopH, new Vector4(80f, 30f, 80f, 30f));

            BuildAvatarCameo(root);

            // header: the title, the reset clock, Back at the popup's top right
            var header = new GameObject("DailyLoginHeader", typeof(RectTransform));
            header.transform.SetParent(root, false);
            Guild3D.PlaceTopLeft((RectTransform)header.transform, PopX, PopY, PopW, 96f);
            Guild3D.Label(header.transform, "Title", StringTable.T("dailyloginquestspresenter.daily_login", "Daily Login"), 36f, 16f, 520f, 64f, 38, Gold, true, TextAnchor.MiddleLeft);
            _clockText = Guild3D.Label(header.transform, "ResetClock", MetagameShellProfileBinding.UtcDayKeyLine(), 560f, 16f, 320f, 64f, 24, Dim, false, TextAnchor.MiddleRight);
            Button back = UiBackButton.Create(header.transform, () => { TeardownUI(); _onBackToHome?.Invoke(); });
            RectTransform brt = (RectTransform)back.transform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(1f, 1f);
            brt.anchoredPosition = new Vector2(-24f, -14f); brt.sizeDelta = new Vector2(150f, 68f);
            Text backLabel = back.transform.Find("Text") != null ? back.transform.Find("Text").GetComponent<Text>() : null;
            if (backLabel != null) { backLabel.enabled = true; backLabel.text = StringTable.T("settings.back", "BACK"); backLabel.fontSize = 24; }
            Transform backIcon = back.transform.Find("Icon"); if (backIcon != null) backIcon.gameObject.SetActive(false);

            // seven day chips in one row
            const float chipW = 150f, chipH = 124f, chipY = 196f;
            float chipX0 = PopX + (PopW - (DailyLoginQuestsService.LoginWellCount * chipW + (DailyLoginQuestsService.LoginWellCount - 1) * Grid)) * 0.5f;
            _dayChips = new Image[DailyLoginQuestsService.LoginWellCount]; _dayLabels = new Text[_dayChips.Length]; _dayRewards = new Text[_dayChips.Length]; _dayClaimButtons = new Button[_dayChips.Length];
            for (int i = 0; i < _dayChips.Length; i++)
            {
                int day = i;
                Image chip = UtilityPiece(root, "LoginDay_" + i, i == 0 ? "DL_Day_Card_Today" : "DL_Day_Card_Normal_1", chipX0 + i * (chipW + Grid), chipY, chipW, chipH, Vector4.zero);
                _dayChips[i] = chip;
                _dayLabels[i] = Guild3D.Label(chip.transform, "Day", StringTable.F("dailyloginquestspresenter.day_n", "Day {0}", (i + 1).ToString()), 4f, 8f, chipW - 8f, 36f, 24, Gold, true);
                DailyLoginQuestsService.LoginDayReward d = DailyLoginQuestsService.LoginDay(i);
                _dayRewards[i] = Guild3D.Label(chip.transform, "Reward", LoginDayShort(d), 4f, 52f, chipW - 8f, 64f, 24, Ivory, false);
                _dayRewards[i].horizontalOverflow = HorizontalWrapMode.Wrap; _dayRewards[i].verticalOverflow = VerticalWrapMode.Truncate;
                Button b = chip.gameObject.AddComponent<Button>(); b.targetGraphic = chip; b.transition = Selectable.Transition.None;      chip.raycastTarget = true;      // P2672: UtilityPiece draws non-raycast; a day chip was a dead tap for a real pointer
                b.onClick.AddListener(() => OnDayChipPressed(day));
                _dayClaimButtons[i] = b;
            }

            _statusText = Guild3D.Label(root, "Status", string.Empty, PopX + 36f, chipY + chipH + Grid, PopW - 72f, 40f, 24, Gold, true, TextAnchor.MiddleLeft);

            // three quest rows
            int n = DailyLoginQuestsService.QuestSlotCount;
            _questCopyTexts = new Text[n]; _questSubtitleTexts = new Text[n]; _questRewardTexts = new Text[n]; _questProgressTexts = new Text[n];
            _questProgressFills = new RectTransform[n]; _questClaimButtons = new Button[n]; _questGoButtons = new Button[n]; _questClaimedLabels = new Text[n];
            const float rowY0 = 440f, rowH = 140f;
            Guild3D.Label(root, "QuestsHeading", StringTable.T("dailyloginquestspresenter.daily_quests", "DAILY QUESTS"), PopX + 36f, rowY0 - 52f, PopW - 72f, 40f, 28, Gold, true, TextAnchor.MiddleLeft);      // MT-143: the quest list has its own heading; the line under the day chips above is the LOGIN status only
            for (int i = 0; i < n; i++)
            {
                int slot = i;
                float y = rowY0 + i * (rowH + Grid);
                float x = PopX + 36f;
                Image rule = UtilityPiece(root, "QuestRule_" + i, "DL_Plate_Pill_Long", x, y - 6f, PopW - 72f, 2f, Vector4.zero); rule.color = new Color(0.96f, 0.80f, 0.42f, 0.25f);
                Image icon = UtilityPiece(root, "QuestIcon_" + i, "DL_Plate_Square_2", x, y + 20f, 84f, 84f, new Vector4(30f, 30f, 30f, 30f));
                icon.preserveAspect = true;
                _questCopyTexts[i] = Guild3D.Label(root, "QuestTitle_" + i, string.Empty, x + 108f, y + 8f, 520f, 40f, 24, Gold, true, TextAnchor.MiddleLeft);
                _questSubtitleTexts[i] = Guild3D.Label(root, "QuestSub_" + i, string.Empty, x + 108f, y + 48f, 520f, 36f, 24, Ivory, false, TextAnchor.MiddleLeft);
                Image track = UtilityPiece(root, "QuestBar_" + i, "DL_Bar_Track", x + 108f, y + 96f, 400f, 16f, new Vector4(30f, 14f, 30f, 14f)); track.color = Color.white;
                Image fill = UtilityPiece(root, "QuestBarFill_" + i, "DL_Bar_Progress", x + 108f, y + 96f, 400f, 16f, new Vector4(30f, 14f, 30f, 14f)); fill.color = Color.white;
                fill.rectTransform.pivot = new Vector2(0f, 1f);
                _questProgressFills[i] = fill.rectTransform;
                _questProgressTexts[i] = Guild3D.Label(root, "QuestProgress_" + i, string.Empty, x + 520f, y + 86f, 130f, 36f, 24, Ivory, false, TextAnchor.MiddleLeft);

                // reward chips: Gold, Materials, Stamina, Pass XP
                float cx = x + 680f;
                GuildKit.Currency(root, "RewardGoldIcon_" + i, "Gold", cx, y + 22f, 36f);
                Guild3D.Label(root, "RewardGold_" + i, DailyLoginQuestsService.QuestGold.ToString(), cx + 42f, y + 18f, 80f, 44f, 24, Ivory, true, TextAnchor.MiddleLeft);
                GuildKit.Currency(root, "RewardMatIcon_" + i, "Materials", cx + 130f, y + 22f, 36f);
                Guild3D.Label(root, "RewardMat_" + i, DailyLoginQuestsService.QuestMaterials.ToString(), cx + 172f, y + 18f, 80f, 44f, 24, Ivory, true, TextAnchor.MiddleLeft);
                GuildKit.Currency(root, "RewardStaminaIcon_" + i, "Stamina", cx, y + 74f, 36f);
                Guild3D.Label(root, "RewardStamina_" + i, DailyLoginQuestsService.QuestStamina.ToString(), cx + 42f, y + 70f, 80f, 44f, 24, Ivory, true, TextAnchor.MiddleLeft);
                Guild3D.Label(root, "RewardXp_" + i, "XP " + DailyLoginQuestsService.QuestPassSeasonXp, cx + 130f, y + 70f, 140f, 44f, 24, Ivory, true, TextAnchor.MiddleLeft);

                // GO (incomplete) or CLAIM (complete), and a CLAIMED label when taken
                float bx = PopX + PopW - 36f - 200f;
                _questGoButtons[i] = PopupButton(root, "Btn_QuestGo_" + i, StringTable.T("dailyloginquestspresenter.go", "GO"), bx, y + 38f, 200f, 64f, false, () => { if (_onGoCampaign != null) { System.Action go = _onGoCampaign; TeardownUI(); go(); } });
                _questClaimButtons[i] = PopupButton(root, "Btn_QuestClaim_" + i, StringTable.T("dailyloginquestspresenter.claim", "CLAIM"), bx, y + 38f, 200f, 64f, true, () => ClaimFromButton(DailyLoginQuestsService.ClaimQuest(SaveManager.SaveData, slot, MyriadOfDragons.Season.ServerClock.UtcNow)));
                _questClaimedLabels[i] = Guild3D.Label(root, "QuestClaimed_" + i, StringTable.T("dailyloginquestspresenter.claimed", "CLAIMED"), bx, y + 38f, 200f, 64f, 24, Dim, true);
            }

#if MOD_DEMO_DATA
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(root, true, 26f);
#endif
        }

        private static string LoginDayShort(DailyLoginQuestsService.LoginDayReward d)
        {
            if (d.Kind == DailyLoginQuestsService.LoginRewardKind.Chest) return StringTable.T("dailyloginquestspresenter.chest", "Supply chest");
            string main = d.Gold > 0 ? d.Gold + " Gold" : d.Materials > 0 ? d.Materials + " Materials" : d.Stamina > 0 ? d.Stamina + " Stamina" : d.PassXp + " XP";
            return d.Gems > 0 ? main + " + " + d.Gems + " Gems" : main;      // CR-565: the day also pays Gems
        }

        private Button PopupButton(Transform parent, string name, string label, float x, float y, float w, float h, bool primary, UnityEngine.Events.UnityAction onClick)
        {
            string piece = primary ? "Header_Primary" : "Header_Secondary_Grey";
            Button b = Guild3D.PieceButton(parent, name, Guild3D.Settings, piece, x, y, w, h, onClick);
            Text t = Guild3D.Field(b.GetComponent<Image>(), Guild3D.Settings, piece, "title", label, 24, primary ? Gold : Ivory, true, TextAnchor.MiddleCenter, "Text");
            t.resizeTextMinSize = 22; t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return b;
        }

        private void BuildAvatarCameo(Transform root)
        {
            var go = new GameObject("AvatarCameo", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(root, false);
            _cameo = go.GetComponent<Image>();
            _cameo.raycastTarget = false; _cameo.preserveAspect = true;
            _cameo.sprite = ActiveAvatarSprite();
            _cameo.color = _cameo.sprite != null ? Color.white : Color.clear;
            Guild3D.PlaceTopLeft(_cameo.rectTransform, 56f, 1048f - 420f, 280f, 420f);      // bottom-left, 280 px wide, standing on the bottom margin
            if (_cameo.sprite != null) FigureMotionRig.Attach(_cameo, "quests_cameo");
        }

        /// <summary>The player's active avatar: the chosen look, else the featured card's figure, else the lady (the same resolution the Avatar screen uses).</summary>
        internal static Sprite ActiveAvatarSprite()
        {
            PlayerProfile profile = SaveManager.SaveData;
            CardDatabase db = CardDatabase.Instance;
            Card featured = profile != null ? AvatarPresenter.FeaturedCardFor(profile, db) : null;
            AvatarAppearance.Look look = AvatarAppearance.Resolve(profile != null ? AvatarAppearanceStore.Get(profile) : null, featured != null ? featured.Id : null, profile != null ? AvatarAppearance.OwnedCardIds(profile) : new System.Collections.Generic.List<string>(), path => Resources.Load<Texture2D>(path) != null);
            Sprite s = look.Kind == AvatarAppearance.Kind.Lady ? AvatarPresenter.LadyFigureSprite() : EmpireSpriteLoader.Load(look.Resource);
            return s != null ? s : AvatarPresenter.LadyFigureSprite();
        }

        private void OnDayChipPressed(int day)
        {
            PlayerProfile profile = SaveManager.SaveData;
            System.DateTime utc = MyriadOfDragons.Season.ServerClock.UtcNow;
            if (profile == null) return;
            if (day != DailyLoginQuestsService.CurrentLoginTier(profile) || DailyLoginQuestsService.IsLoginClaimedToday(profile, utc))
            {
                if (_statusText != null) _statusText.text = DailyLoginQuestsService.StatusCopy(profile, utc);      // a chip that cannot be claimed says why, it is not a dead tap
                return;
            }
            ClaimFromButton(DailyLoginQuestsService.ClaimLogin(profile, utc), true);
        }

        private void RefreshPopup(PlayerProfile profile, System.DateTime utc)
        {
            if (_dayChips == null) return;
            int tier = DailyLoginQuestsService.CurrentLoginTier(profile);
            bool claimed = DailyLoginQuestsService.IsLoginClaimedToday(profile, utc);
            for (int i = 0; i < _dayChips.Length; i++)
            {
                bool today = !claimed && i == tier;
                _dayChips[i].color = today ? new Color(0.30f, 0.22f, 0.06f, 1f) : (i < tier ? new Color(0.07f, 0.16f, 0.12f, 1f) : new Color(0.10f, 0.14f, 0.18f, 1f));
                Outline ol = _dayChips[i].GetComponent<Outline>() ?? _dayChips[i].gameObject.AddComponent<Outline>();
                ol.effectColor = new Color(1f, 0.82f, 0.35f, 1f); ol.effectDistance = new Vector2(3f, 3f); ol.enabled = today;
                string state = i < tier ? StringTable.T("dailyloginquestspresenter.claimed", "CLAIMED") : today ? StringTable.T("dailyloginquestspresenter.claim", "CLAIM") : null;
                if (_dayRewards[i] != null) _dayRewards[i].text = state != null ? state : LoginDayShort(DailyLoginQuestsService.LoginDay(i));
                if (_dayRewards[i] != null) _dayRewards[i].color = today ? Gold : (i < tier ? Dim : Ivory);
            }
            for (int i = 0; i < DailyLoginQuestsService.QuestSlotCount; i++)
            {
                DailyLoginQuestDefinition q = DailyLoginQuestsService.GetQuest(profile, i, utc);
                if (_questCopyTexts[i] != null) _questCopyTexts[i].text = q.Title;
                if (_questSubtitleTexts[i] != null) _questSubtitleTexts[i].text = q.Subtitle ?? string.Empty;
                if (_questProgressTexts[i] != null) _questProgressTexts[i].text = q.Progress + " / " + q.Target;
                if (_questProgressFills[i] != null)
                {
                    float f = q.Target > 0 ? Mathf.Clamp01((float)q.Progress / q.Target) : 0f;
                    _questProgressFills[i].sizeDelta = new Vector2(400f * f, 16f);
                }
                bool canClaim = q.IsComplete && !q.IsClaimed;
                bool canGo = !q.IsComplete && !q.IsClaimed && _onGoCampaign != null;
                if (_questClaimButtons[i] != null) _questClaimButtons[i].gameObject.SetActive(canClaim);
                if (_questGoButtons[i] != null) _questGoButtons[i].gameObject.SetActive(canGo);
                if (_questClaimedLabels[i] != null) _questClaimedLabels[i].gameObject.SetActive(q.IsClaimed);
            }
        }
    }
}
