using System;
using System.Collections.Generic;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Data;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// BLDFN: the Training Grounds screen the TRAIN button of the building sheet opens. Two tabs on the Avatar / Cards kit art: AVATAR TRAINING (level to level, duration, reward, START / COLLECT and the time left, all from
    /// <see cref="AvatarTraining"/>) and CARD TRAINING (the owned cards with level and an XP bar; pick one and pay Gold for card XP through <see cref="CardProgressionService.TrainCard"/>, the same rule as the Cards screen,
    /// with the Training Grounds level bonus). All rules are in <see cref="TrainingGroundsLogic"/>; this only draws and calls them. Opens as a child of the sheet's canvas (like the Academy research screen).
    /// </summary>
    public sealed class TrainingGroundsPresenter : MonoBehaviour
    {
        public const string RootName = "TrainingGroundsScreen", AvatarTabName = "Btn_TG_AvatarTab", CardsTabName = "Btn_TG_CardsTab", AvatarButtonName = "Btn_TG_AvatarTrain", CardButtonName = "Btn_TG_CardTrain", CardRowPrefix = "TG_CardRow_";
        private static readonly Color Gold = new Color(0.96f, 0.80f, 0.42f), Ivory = new Color(0.96f, 0.92f, 0.82f), Dim = new Color(0.80f, 0.78f, 0.70f), Dark = new Color(0.16f, 0.10f, 0.04f);

        private Action _onClose;
        private RectTransform _frame;
        private GameObject _avatarPane, _cardsPane;
        private Image _tabAvatar, _tabCards, _underAvatar, _underCards;
        private Text _levelLine, _durationLine, _rewardLine, _statusLine, _avatarButtonLabel;
        private Button _avatarButton;
        private Text _cardName, _cardLevel, _cardXpLabel, _cardResult, _cardNote, _cardGold, _cardButtonLabel;
        private Image _cardXpFill;
        private Button _cardButton;
        private RectTransform _listContent;
        private string _selectedCard;
        private bool _showCards;
        private float _refreshAt;
        private readonly Dictionary<string, Image> _rowHighlight = new Dictionary<string, Image>();

        public bool CardsTabShown => _showCards;
        public string SelectedCardId => _selectedCard;
        public string AvatarStatusTextForTests => _statusLine != null ? _statusLine.text : null;
        public string CardResultTextForTests => _cardResult != null ? _cardResult.text : null;
        public string HeaderTextForTests { get; private set; }

        public static TrainingGroundsPresenter Open(Transform parent, Action onClose)
        {
            var go = new GameObject(RootName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.transform.SetAsLastSibling();
            TrainingGroundsPresenter p = go.AddComponent<TrainingGroundsPresenter>();
            p._onClose = onClose;
            p.Build();
            return p;
        }

        public void Close()
        {
            Action done = _onClose; _onClose = null;
            TransientUiDestroy.Now(gameObject);
            if (done != null) done();
        }

        private static long NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        private void Build()
        {
            var rr = (RectTransform)transform;
            rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one; rr.offsetMin = rr.offsetMax = Vector2.zero;
            Image back = GetComponent<Image>(); back.sprite = EmpireSpriteLoader.Load("UI/Cards3DV1/Cards_Backdrop_1920x1080"); back.color = new Color(0.6f, 0.6f, 0.66f, 1f); back.raycastTarget = true; back.preserveAspect = false;
            var frameGo = new GameObject("Frame", typeof(RectTransform)); frameGo.transform.SetParent(transform, false);
            _frame = (RectTransform)frameGo.transform; UISharedFoundation.StretchFull(_frame);
            PlayerProfile profile = SaveManager.SaveData;

            Guild3D.Piece(_frame, "HeaderPlate", "Cards3DV1", "Header_Title", 560f, 14f, 800f, 171f);
            Guild3D.Label(_frame, "Title", StringTable.T("traininggrounds.title", "TRAINING GROUNDS"), 640f, 62f, 640f, 70f, 40, Ivory, true);
            int level = TrainingGroundsLogic.BuildingLevel(profile), bonus = TrainingGroundsLogic.BonusXp(profile);
            HeaderTextForTests = StringTable.F("traininggrounds.header_v2", "Train your Avatar to higher levels, and train your cards with Gold for card XP. Training Grounds Lv {0} adds +{1} XP to every card training session.", level, bonus);
            Guild3D.Label(_frame, "HeaderLine", HeaderTextForTests, 300f, 190f, 1320f, 72f, 24, Dim, false);
            UiBackButton.Create(_frame, Close);

            DarkPlate(_frame, "ContentPlate", 180f, 392f, 1560f, 620f);
            _tabAvatar = Tab(AvatarTabName, 550f, () => ShowTab(false), StringTable.T("traininggrounds.tab_avatar", "AVATAR TRAINING"));
            _tabCards = Tab(CardsTabName, 990f, () => ShowTab(true), StringTable.T("traininggrounds.tab_cards", "CARD TRAINING"));
            _underAvatar = Guild3D.Piece(_frame, "TabUnderline_Avatar", "Settings3DV1", "Rail_Row_Normal", 590f, 376f, 300f, 6f); _underAvatar.sprite = null; _underAvatar.color = Gold;
            _underCards = Guild3D.Piece(_frame, "TabUnderline_Cards", "Settings3DV1", "Rail_Row_Normal", 1030f, 376f, 300f, 6f); _underCards.sprite = null; _underCards.color = Gold;
            BuildAvatarPane();
            BuildCardsPane();
            ShowTab(false);
        }

        // ------------------------------------------------------------------ pieces

        private static Image DarkPlate(Transform parent, string name, float x, float y, float w, float h)
        {
            Image plate = Guild3D.Piece(parent, name, "Settings3DV1", "Rail_Row_Normal", x, y, w, h);
            plate.sprite = null; plate.color = new Color(0.03f, 0.05f, 0.09f, 0.88f);
            Color edge = new Color(0.86f, 0.72f, 0.38f, 0.9f);
            Image top = Guild3D.Piece(plate.transform, name + "_Top", "Settings3DV1", "Rail_Row_Normal", 0f, 0f, w, 3f); top.sprite = null; top.color = edge;
            Image bottom = Guild3D.Piece(plate.transform, name + "_Bottom", "Settings3DV1", "Rail_Row_Normal", 0f, h - 3f, w, 3f); bottom.sprite = null; bottom.color = edge;
            Image left = Guild3D.Piece(plate.transform, name + "_Left", "Settings3DV1", "Rail_Row_Normal", 0f, 0f, 3f, h); left.sprite = null; left.color = edge;
            Image right = Guild3D.Piece(plate.transform, name + "_Right", "Settings3DV1", "Rail_Row_Normal", w - 3f, 0f, 3f, h); right.sprite = null; right.color = edge;
            return plate;
        }

        private Image Tab(string name, float x, UnityEngine.Events.UnityAction click, string label)
        {
            Button b = Guild3D.PieceButton(_frame, name, "Avatar3DV1", "Pill_Story", x, 268f, 380f, 103f, click);
            Guild3D.Field(b.GetComponent<Image>(), "Avatar3DV1", "Pill_Story", "label", label, 24, Ivory, true, TextAnchor.MiddleCenter, "Label");
            return b.GetComponent<Image>();
        }

        private static Image Bar(Transform parent, string name, float x, float y, float w, float h, out Image fill)
        {
            Image track = Guild3D.Piece(parent, name, "Settings3DV1", "Rail_Row_Normal", x, y, w, h); track.sprite = null; track.color = new Color(0.10f, 0.12f, 0.17f, 1f);
            fill = Guild3D.Piece(track.transform, name + "_Fill", "Settings3DV1", "Rail_Row_Normal", 0f, 0f, w, h); fill.sprite = null; fill.color = Gold;
            RectTransform fr = fill.rectTransform; fr.anchorMin = new Vector2(0f, 0f); fr.anchorMax = new Vector2(0f, 1f); fr.pivot = new Vector2(0f, 0.5f); fr.anchoredPosition = Vector2.zero; fr.sizeDelta = new Vector2(0f, 0f);
            return track;
        }

        private static void SetFill(Image fill, float fraction, float width)
        {
            RectTransform fr = fill.rectTransform; fr.anchorMin = new Vector2(0f, 0f); fr.anchorMax = new Vector2(0f, 1f); fr.pivot = new Vector2(0f, 0.5f); fr.anchoredPosition = Vector2.zero; fr.sizeDelta = new Vector2(Mathf.Clamp01(fraction) * width, 0f);
        }

        private Button GoldButton(Transform parent, string name, float x, float y, float w, float h, UnityEngine.Events.UnityAction click, out Text label)
        {
            Button b = Guild3D.PieceButton(parent, name, "Cards3DV1", "Evolution_Button_Gold", x, y, w, h, click);
            label = Guild3D.Label(b.transform, "Label", string.Empty, 0f, 0f, w, h, 28, Dark, true);
            RectTransform lr = label.rectTransform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = new Vector2(16f, 0f); lr.offsetMax = new Vector2(-16f, 0f);
            return b;
        }

        // ------------------------------------------------------------------ Avatar tab

        private void BuildAvatarPane()
        {
            _avatarPane = new GameObject("AvatarPane", typeof(RectTransform)); _avatarPane.transform.SetParent(_frame, false); UISharedFoundation.StretchFull((RectTransform)_avatarPane.transform);
            Transform p = _avatarPane.transform;
            _levelLine = Guild3D.Label(p, "LevelLine", string.Empty, 240f, 424f, 900f, 76f, 48, Gold, true, TextAnchor.MiddleLeft);
            _durationLine = Guild3D.Label(p, "DurationLine", string.Empty, 240f, 512f, 900f, 50f, 30, Ivory, false, TextAnchor.MiddleLeft);
            _rewardLine = Guild3D.Label(p, "RewardLine", string.Empty, 240f, 568f, 900f, 50f, 30, Ivory, false, TextAnchor.MiddleLeft);
            _statusLine = Guild3D.Label(p, "StatusLine", string.Empty, 240f, 636f, 900f, 56f, 32, Gold, true, TextAnchor.MiddleLeft);
            _avatarButton = GoldButton(p, AvatarButtonName, 240f, 740f, 440f, 102f, OnAvatarTap, out _avatarButtonLabel);
            Guild3D.Label(p, "HowTitle", StringTable.T("traininggrounds.how_title", "HOW IT WORKS"), 1180f, 424f, 500f, 50f, 30, Gold, true, TextAnchor.MiddleLeft);
            Guild3D.Label(p, "HowOne", StringTable.T("traininggrounds.how_one", "Training raises your Avatar one level when the timer ends."), 1180f, 490f, 500f, 80f, 24, Ivory, false, TextAnchor.UpperLeft);
            Guild3D.Label(p, "HowTwo", StringTable.F("traininggrounds.how_two_v2", "Levels up to {0}: one level can finish each day. Higher levels have no daily limit.", AvatarTraining.OneLevelPerDayThrough), 1180f, 590f, 500f, 80f, 24, Ivory, false, TextAnchor.UpperLeft);
            Guild3D.Label(p, "HowThree", StringTable.F("traininggrounds.how_three", "Each win takes {0} minutes off the timer, up to {1} minutes a day.", AvatarTraining.WinXp, AvatarTraining.XpPerDay), 1180f, 690f, 500f, 100f, 24, Ivory, false, TextAnchor.UpperLeft);
            RefreshAvatar();
        }

        private void RefreshAvatar()
        {
            if (_levelLine == null) return;
            PlayerProfile profile = SaveManager.SaveData; long now = NowMs();
            int level = profile != null ? Mathf.Max(1, profile.avatarLevel) : 1;
            bool atCap = level >= AvatarTraining.HardCap;
            _levelLine.text = atCap ? StringTable.T("traininggrounds.avatar_max", "Avatar: highest level") : StringTable.F("traininggrounds.avatar_level", "Avatar Level {0} to {1}", level, level + 1);
            int target = level + 1;
            _durationLine.text = atCap ? string.Empty : StringTable.F("traininggrounds.duration", "Training time: {0}", AvatarPresenter.FormatTrainingTime(AvatarTraining.DurationSeconds(target)));
            int gold = LevelProgress.GoldFor(target);
            _rewardLine.text = atCap ? string.Empty : gold > 0 ? StringTable.F("traininggrounds.reward_gold", "Reward: Level {0} and {1} Gold", target, gold) : StringTable.F("traininggrounds.reward_level", "Reward: Level {0}", target);
            _statusLine.text = StringTable.F("traininggrounds.status", "Status: {0}", !TrainingGroundsLogic.ShowsCollect(profile) && AvatarTraining.CanStart(profile, now) == AvatarTraining.StartStatus.Ok ? StringTable.T("traininggrounds.status_ready", "Ready to start") : AvatarPresenter.TrainingTimerText(profile, now));      // P2682: "Takes 2d 7h" repeated the training-time line above it
            bool training = TrainingGroundsLogic.ShowsCollect(profile), ready = training && AvatarTraining.CanCollectNow(profile, now);
            bool canStart = !training && AvatarTraining.CanStart(profile, now) == AvatarTraining.StartStatus.Ok;
            _avatarButtonLabel.text = training ? StringTable.T("traininggrounds.collect", "COLLECT") : StringTable.T("traininggrounds.start", "START");
            _avatarButton.GetComponent<Image>().color = ready || canStart ? Color.white : new Color(0.62f, 0.62f, 0.62f, 1f);      // always tappable: a blocked tap names its reason in the status line
        }

        /// <summary>The START / COLLECT tap.</summary>
        public void OnAvatarTap()
        {
            PlayerProfile profile = SaveManager.SaveData; if (profile == null) return;
            TrainingGroundsLogic.AvatarTap tap = TrainingGroundsLogic.TapAvatar(profile, NowMs());
            RefreshAvatar();
            if (tap.Collected) LevelProgress.ShowLevelUp(_frame, tap.NewLevel, () => { });
        }

        // ------------------------------------------------------------------ Cards tab

        private void BuildCardsPane()
        {
            _cardsPane = new GameObject("CardsPane", typeof(RectTransform)); _cardsPane.transform.SetParent(_frame, false); UISharedFoundation.StretchFull((RectTransform)_cardsPane.transform);
            Transform p = _cardsPane.transform;
            // the list: a masked viewport of rows
            var viewGo = new GameObject("CardList", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect)); viewGo.transform.SetParent(p, false);
            Guild3D.PlaceTopLeft((RectTransform)viewGo.transform, 210f, 418f, 800f, 570f);
            Image viewImage = viewGo.GetComponent<Image>(); viewImage.color = new Color(0f, 0f, 0f, 0.001f); viewImage.raycastTarget = true;
            var contentGo = new GameObject("Content", typeof(RectTransform)); contentGo.transform.SetParent(viewGo.transform, false);
            _listContent = (RectTransform)contentGo.transform; _listContent.anchorMin = new Vector2(0f, 1f); _listContent.anchorMax = new Vector2(1f, 1f); _listContent.pivot = new Vector2(0.5f, 1f); _listContent.anchoredPosition = Vector2.zero;
            ScrollRect sr = viewGo.GetComponent<ScrollRect>(); sr.viewport = (RectTransform)viewGo.transform; sr.content = _listContent; sr.horizontal = false; sr.vertical = true; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40f;
            PlayerProfile profile = SaveManager.SaveData;
            List<TrainingGroundsLogic.CardRow> rows = TrainingGroundsLogic.OwnedCards(profile);
            const float rowH = 92f, gap = 8f;
            _listContent.sizeDelta = new Vector2(0f, Mathf.Max(570f, rows.Count * (rowH + gap)));
            for (int i = 0; i < rows.Count; i++) BuildRow(rows[i], i * (rowH + gap), rowH);
            if (rows.Count == 0) Guild3D.Label(p, "NoCards", StringTable.T("traininggrounds.no_cards", "You do not own any cards yet."), 240f, 440f, 740f, 60f, 26, Dim, false, TextAnchor.UpperLeft);

            // the detail
            _cardName = Guild3D.Label(p, "CardName", string.Empty, 1060f, 424f, 640f, 60f, 40, Gold, true, TextAnchor.MiddleLeft);
            _cardLevel = Guild3D.Label(p, "CardLevel", string.Empty, 1060f, 492f, 640f, 44f, 30, Ivory, false, TextAnchor.MiddleLeft);
            Bar(p, "CardXpBar", 1060f, 552f, 620f, 30, out _cardXpFill);
            _cardXpLabel = Guild3D.Label(p, "CardXpLabel", string.Empty, 1060f, 586f, 620f, 40, 24, Dim, false, TextAnchor.MiddleLeft);
            _cardButton = GoldButton(p, CardButtonName, 1060f, 650f, 520f, 102f, OnCardTap, out _cardButtonLabel);
            _cardResult = Guild3D.Label(p, "CardResult", string.Empty, 1060f, 766f, 640f, 56f, 28, Gold, true, TextAnchor.MiddleLeft);
            _cardNote = Guild3D.Label(p, "CardNote", string.Empty, 1060f, 826f, 640f, 76f, 22, Dim, false, TextAnchor.UpperLeft);
            _cardGold = Guild3D.Label(p, "CardGold", string.Empty, 1060f, 912f, 640f, 44f, 26, Ivory, false, TextAnchor.MiddleLeft);
            if (rows.Count > 0) SelectCard(rows[0].CardId); else RefreshCardDetail();
        }

        private void BuildRow(TrainingGroundsLogic.CardRow row, float y, float h)
        {
            var go = new GameObject(CardRowPrefix + row.CardId, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(_listContent, false);
            RectTransform rt = (RectTransform)go.transform; rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f); rt.anchoredPosition = new Vector2(0f, -y); rt.sizeDelta = new Vector2(-20f, h);
            Image plate = go.GetComponent<Image>(); plate.color = new Color(0.08f, 0.11f, 0.17f, 0.95f); plate.raycastTarget = true;
            Button b = go.GetComponent<Button>(); b.targetGraphic = plate; b.transition = Selectable.Transition.None; string id = row.CardId; b.onClick.AddListener(() => SelectCard(id));
            Image hi = new GameObject("Highlight", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); hi.transform.SetParent(go.transform, false); UISharedFoundation.StretchFull(hi.rectTransform); hi.color = new Color(0.96f, 0.80f, 0.42f, 0.22f); hi.raycastTarget = false; hi.gameObject.SetActive(false);
            _rowHighlight[row.CardId] = hi;
            Card card = CardDatabase.Instance != null ? CardDatabase.Instance.GetCard(row.CardId) : null;
            string name = card != null ? card.DisplayName : row.CardId;
            Guild3D.Label(go.transform, "Name", name, 18f, 8f, 480f, 40f, 28, Ivory, true, TextAnchor.MiddleLeft);
            Guild3D.Label(go.transform, "Level", StringTable.F("traininggrounds.row_level", "Lv {0}", row.Level), 520f, 8f, 230f, 40f, 28, Gold, true, TextAnchor.MiddleRight);
            Image fill; Bar(go.transform, "Xp", 18f, 62f, 732f, 16f, out fill); SetFill(fill, row.Fraction, 732f);
        }

        /// <summary>Picks a card in the list (its row lights up, the detail shows it).</summary>
        public void SelectCard(string cardId)
        {
            _selectedCard = cardId;
            foreach (KeyValuePair<string, Image> kv in _rowHighlight) if (kv.Value != null) kv.Value.gameObject.SetActive(kv.Key == cardId);
            if (_cardResult != null) _cardResult.text = string.Empty;
            RefreshCardDetail();
        }

        private void RefreshCardDetail()
        {
            if (_cardName == null) return;
            PlayerProfile profile = SaveManager.SaveData;
            _cardGold.text = StringTable.F("traininggrounds.your_gold", "Your Gold: {0}", (profile != null ? profile.gold : 0).ToString("N0", System.Globalization.CultureInfo.InvariantCulture));
            if (string.IsNullOrEmpty(_selectedCard))
            {
                _cardName.text = StringTable.T("traininggrounds.pick_card", "Pick a card"); _cardLevel.text = string.Empty; _cardXpLabel.text = string.Empty; SetFill(_cardXpFill, 0f, 620f);
                _cardButtonLabel.text = string.Empty; _cardButton.GetComponent<Image>().color = new Color(0.62f, 0.62f, 0.62f, 1f); _cardNote.text = string.Empty; return;
            }
            CardSkillView v = CardProgressionService.GetView(_selectedCard);
            Card card = CardDatabase.Instance != null ? CardDatabase.Instance.GetCard(_selectedCard) : null;
            _cardName.text = card != null ? card.DisplayName : _selectedCard;
            _cardLevel.text = StringTable.F("traininggrounds.card_level", "Card Level {0}", v.CardLevel);
            _cardXpLabel.text = v.AtMaxLevel ? StringTable.T("traininggrounds.card_max", "Highest card level") : StringTable.F("traininggrounds.card_xp", "XP {0} / {1}", v.XpIntoLevel, v.XpToNextLevel);
            SetFill(_cardXpFill, v.AtMaxLevel ? 1f : v.XpToNextLevel <= 0 ? 0f : (float)v.XpIntoLevel / v.XpToNextLevel, 620f);
            _cardButtonLabel.text = StringTable.F("traininggrounds.card_train", "TRAIN {0}G / +{1} XP", v.TrainingGold, v.TrainingXp);
            _cardButton.GetComponent<Image>().color = v.CanTrain ? Color.white : new Color(0.62f, 0.62f, 0.62f, 1f);
            _cardNote.text = StringTable.F("traininggrounds.card_note_v2", "One card can be trained each day. A session gives +{0} XP: {1} base and {2} from Training Grounds Lv {3}.", v.TrainingXp, v.TrainingXp - TrainingGroundsLogic.BonusXp(profile), TrainingGroundsLogic.BonusXp(profile), TrainingGroundsLogic.BuildingLevel(profile));
        }

        /// <summary>The TRAIN tap: pays the Gold and grants the XP through the one shared card-training call, then says what happened.</summary>
        public void OnCardTap()
        {
            if (string.IsNullOrEmpty(_selectedCard)) return;
            CardTrainResult r = CardProgressionService.TrainCard(_selectedCard);
            _cardResult.text = r.Applied ? StringTable.F("traininggrounds.card_trained", "TRAINED +{0} XP", r.Xp)
                : r.SaveFailed ? StringTable.T("traininggrounds.save_failed", "Save failed")
                : r.Disabled ? StringTable.T("traininggrounds.disabled", "Card training is not available yet.")
                : ReasonText(r.Reason);
            string keep = _cardResult.text;
            RefreshCardDetail();
            _cardResult.text = keep;
            RebuildRowFor(_selectedCard);
        }

        private static string ReasonText(CardXpResult reason)
        {
            switch (reason)
            {
                case CardXpResult.AlreadyDoneToday: return StringTable.T("traininggrounds.reason_today", "Already trained today. Come back after UTC midnight.");
                case CardXpResult.NotEnoughGold: return StringTable.T("traininggrounds.reason_gold", "Not enough Gold.");
                case CardXpResult.MaxLevel: return StringTable.T("traininggrounds.reason_max", "This card is at its highest level.");
                case CardXpResult.DailyXpCapReached: return StringTable.T("traininggrounds.reason_cap", "Today's card XP limit is reached.");
                default: return StringTable.T("traininggrounds.reason_other", "This card cannot be trained now.");
            }
        }

        private void RebuildRowFor(string cardId)
        {
            Transform row = _listContent != null ? _listContent.Find(CardRowPrefix + cardId) : null; if (row == null) return;
            PlayerProfile profile = SaveManager.SaveData;
            foreach (TrainingGroundsLogic.CardRow r in TrainingGroundsLogic.OwnedCards(profile))
            {
                if (r.CardId != cardId) continue;
                Transform lv = row.Find("Level"); if (lv != null) lv.GetComponent<Text>().text = StringTable.F("traininggrounds.row_level", "Lv {0}", r.Level);
                Transform xp = row.Find("Xp/Xp_Fill"); if (xp != null) SetFill(xp.GetComponent<Image>(), r.Fraction, 732f);
            }
        }

        // ------------------------------------------------------------------ tabs and refresh

        public void ShowTab(bool cards)
        {
            _showCards = cards;
            _avatarPane.SetActive(!cards); _cardsPane.SetActive(cards);
            _tabAvatar.color = cards ? new Color(0.36f, 0.36f, 0.40f, 1f) : Color.white;
            _tabCards.color = cards ? Color.white : new Color(0.36f, 0.36f, 0.40f, 1f);
            _underAvatar.gameObject.SetActive(!cards); _underCards.gameObject.SetActive(cards);
            if (cards) RefreshCardDetail(); else RefreshAvatar();
        }

        private void Update()
        {
            if (_showCards || Time.unscaledTime < _refreshAt) return;
            _refreshAt = Time.unscaledTime + 1f;
            RefreshAvatar();
        }
    }
}
