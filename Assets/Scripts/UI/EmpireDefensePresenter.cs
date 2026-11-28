using System;
using System.Collections.Generic;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Data;
using MyriadOfDragons.EmpireDefense;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>P2606: the Empire Defense entry (difficulty D1/D2/D3 and the saved 10-card deck) and the board (1920x1080 per docs/P2603_EMPIRE_DEFENSE_SPEC). NO game logic here: EmpireDefenseCore decides everything;
    /// this MonoBehaviour only feeds it Step(deltaTime, actions) from Update and draws its state (Battle3DV1 / Battle4DV1 boards and rings, Chrome3DV1 back). Rewards go through EmpireDefenseProgress.</summary>
    public sealed class EmpireDefensePresenter : MonoBehaviour
    {
        public const string CanvasName = "EmpireDefenseCanvas";
        private const string K3 = "UI/Battle3DV1/pieces/", K4 = "UI/Battle4DV1/pieces/";
        private static readonly Color Ink = new Color(0.96f, 0.95f, 0.9f, 1f), Gold = new Color(0.98f, 0.82f, 0.38f, 1f), Dark = new Color(0.04f, 0.05f, 0.09f, 0.88f);
        private static readonly float[] LaneY = { 250f, 450f, 650f };
        private const float LaneX = 180f, LaneW = 1560f, LaneH = 180f;

        private Action _onBack; private Canvas _canvas; private RectTransform _root; private Transform _screen;
        private EmpireDefenseConfig _cfg; private EmpireDefenseCore _core; private int _difficulty, _seed = 1;
        private readonly List<EmpireDefensePlace> _queue = new List<EmpireDefensePlace>();
        private Func<string, Card> _lookup;
        // board state
        private bool _paused; private float _speed = 1f; private int _selected = -1; private bool _resultShown; private int _lastIntegrity, _lastWave = -1; private float _pulse, _banner, _toast;
        private Text _integrityText, _waveText, _timeText, _resourceText, _bannerText, _toastText, _pauseLabel, _speedLabel; private Image _integrityFill, _integrityPlate;
        private RectTransform _lanes; private readonly Image[] _padImg = new Image[6]; private readonly List<Image> _handFrame = new List<Image>();
        private readonly Dictionary<int, UnitView> _towers = new Dictionary<int, UnitView>(), _enemyViews = new Dictionary<int, UnitView>();
        private RectTransform _handRoot; private string _handKey = string.Empty;

        private sealed class UnitView { public RectTransform Rect; public Image Art, Hp, Body; public int LastHp, MaxHp; public float Flash, Punch; public double LastCooldown; public string CardId; }

        // ---------------------------------------------------------------- lifecycle

        public void Initialize(Action onBack)
        {
            _onBack = onBack; _cfg = EmpireDefenseConfig.Default();
            if (CardDatabase.Instance == null) { var go = new GameObject("CardDatabase"); go.AddComponent<CardDatabase>().Initialize(); }
            _lookup = id => CardDatabase.Instance != null ? CardDatabase.Instance.GetCard(id) : null;
            _canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920f, 1080f));
            _root = (RectTransform)_canvas.transform;
            ShowEntry();
        }

        private void OnDestroy() { if (_canvas != null) { if (Application.isPlaying) Destroy(_canvas.gameObject); else DestroyImmediate(_canvas.gameObject); } }

        private static void Kill(GameObject go) { if (go == null) return; if (Application.isPlaying) Destroy(go); else DestroyImmediate(go); }

        private void Close() { Action back = _onBack; if (Application.isPlaying) Destroy(this); else DestroyImmediate(this); back?.Invoke(); }

        private void ClearScreen()
        {
            if (_screen != null) DestroyImmediate(_screen.gameObject);
            var go = new GameObject("Screen", typeof(RectTransform)); go.transform.SetParent(_root, false); _screen = go.transform; UISharedFoundation.StretchFull((RectTransform)_screen);
            _towers.Clear(); _enemyViews.Clear(); _handFrame.Clear(); _handKey = string.Empty; _core = null; _resultShown = false;
        }

        // ---------------------------------------------------------------- tiny kit helpers (top-left origin, 1920x1080 px)

        private static Sprite Spr(string path) => Resources.Load<Sprite>(path);

        private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); return r;
        }

        private static Image Pic(Transform parent, string name, string sprite, float x, float y, float w, float h, Color? tint = null, bool stretchFill = true)
        {
            Image im = Box(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            im.sprite = sprite == null ? null : Spr(sprite); im.color = tint ?? Color.white; im.preserveAspect = !stretchFill; im.raycastTarget = false; im.enabled = sprite == null || im.sprite != null || tint.HasValue; return im;
        }

        private static Text Txt(Transform parent, string name, string value, int px, float x, float y, float w, float h, TextAnchor anchor, Color? color = null, bool title = false, bool bold = false)
        {
            int size = Math.Max(16, px); float need = size * (title ? 1.75f : StringTable.Current == "th" ? 2.5f : 1.45f);      // P2625: Thai marks rise above and below the line, so its box is taller or the vertical truncate clips them
             if (h < need) { if (anchor == TextAnchor.MiddleCenter || anchor == TextAnchor.MiddleLeft || anchor == TextAnchor.MiddleRight) y -= (need - h) * 0.5f; h = need; }      // the box must hold one line, or the vertical truncate hides the text
            if (StringTable.Current == "th" && (anchor == TextAnchor.MiddleCenter || anchor == TextAnchor.MiddleLeft || anchor == TextAnchor.MiddleRight)) y += size * 0.18f;      // P2625: Thai glyphs sit high in the line and touched the plate frame above
            Text t = Box(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
            t.font = title ? (HomeArtBoundLayout.CinzelBold() ?? BodyFont.SemiBold()) : bold ? BodyFont.SemiBold() : BodyFont.Regular();
            t.text = value; t.fontSize = Math.Max(16, px); t.alignment = anchor; t.color = color ?? Ink; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; return t;
        }

        private static Button Btn(Transform parent, string name, string sprite, string label, int px, float x, float y, float w, float h, UnityEngine.Events.UnityAction act, out Text text)
        {
            Image im = Pic(parent, name, sprite, x, y, w, h, sprite == null ? new Color(0.45f, 0.28f, 0.08f, 1f) : (Color?)null); im.raycastTarget = true;
            Button b = im.gameObject.AddComponent<Button>(); b.targetGraphic = im; b.onClick.AddListener(act); TouchTarget.Expand(b);
            text = Txt(im.transform, "Label", label, px, 0f, 0f, w, h, TextAnchor.MiddleCenter, Ink, false, true); var rt = text.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return b;
        }

        private static string AtkHp(int attack, int health) => StringTable.F("empiredefense.atk_hp", "{0} ATK / {1} HP", attack, health);      // P2625: was hardcoded English

        private Sprite ArtOf(string cardId) { Card c = _lookup(cardId); return c != null && CardDatabase.Instance != null ? CardDatabase.Instance.GetArt(c) : null; }

        // ---------------------------------------------------------------- ENTRY

        private void ShowEntry()
        {
            ClearScreen(); Transform s = _screen;
            Pic(s, "Backdrop", K3 + "Backdrop_Arena_Dark_NoGrid", 0f, 0f, 1920f, 1080f);
            Pic(s, "Dim", null, 0f, 0f, 1920f, 1080f, new Color(0f, 0f, 0f, 0.35f));
            UiBackButton.Create(s, Close);
            Txt(s, "Title", StringTable.T("empiredefense.title", "EMPIRE DEFENSE"), 60, 360f, 36f, 1200f, 84f, TextAnchor.MiddleCenter, Ink, true);
            Txt(s, "Rules", StringTable.T("empiredefense.rules", "Place cards from your hand on the six pads and hold five waves. Every enemy that reaches the Castle costs Integrity. Win by clearing all five waves."), 24, 360f, 126f, 1200f, 76f, TextAnchor.UpperCenter);
            for (int d = 0; d < 3; d++)
            {
                int dd = d; EmpireDefenseDifficulty df = _cfg.Difficulties[d]; float x = 330f + d * 440f, y = 240f;
                Pic(s, "DifficultyPlate_" + d, K3 + "Plate_Lane_Player", x, y, 380f, 340f, new Color(1f, 1f, 1f, 1f));
                Pic(s, "DifficultyShade_" + d, null, x + 12f, y + 12f, 356f, 316f, new Color(0.02f, 0.03f, 0.07f, 0.72f));
                Txt(s, "Name_" + d, df.Id, 64, x, y + 14f, 380f, 84f, TextAnchor.MiddleCenter, Gold, true);
                Txt(s, "Aim_" + d, StringTable.F("empiredefense.aim", "Keep {0} or more Integrity", df.IntegrityTarget), 22, x + 20f, y + 98f, 340f, 68f, TextAnchor.UpperCenter);      // P2625: two lines fit (Russian wraps)
                bool cleared = EmpireDefenseProgress.IsCleared(d); EmpireDefenseReward r = df.FirstClearReward;
                Txt(s, "Reward_" + d, cleared ? StringTable.T("empiredefense.cleared", "CLEARED. Repeat clears pay nothing.") : StringTable.F("empiredefense.first_clear", "First clear: {0} Gold + {1} Materials", r.Gold, r.Materials), 20, x + 20f, y + 172f, 340f, 58f, TextAnchor.UpperCenter, cleared ? new Color(0.6f, 0.9f, 0.6f) : Ink);
                Btn(s, "Start_" + d, K3 + "Button_Start", StringTable.T("empiredefense.start", "START"), 28, x + 70f, y + 232f, 240f, 80f, () => StartRun(dd, UnityEngine.Random.Range(1, 100000)), out _);
            }
            Txt(s, "DeckLabel", StringTable.T("empiredefense.deck", "YOUR BATTLE DECK"), 26, 360f, 612f, 1200f, 40f, TextAnchor.MiddleCenter, Gold, false, true);
            List<EmpireCardStat> deck = EmpireDefenseDeck.BuildDeck(SaveSystem.CurrentProfile, _lookup);
            for (int i = 0; i < EmpireDefenseDeck.DeckSize; i++)
            {
                float x = 166f + i * 160f, y = 664f; EmpireCardStat st = i < deck.Count ? deck[i] : default;
                Pic(s, "DeckSlot_" + i, K3 + "Frame_Hand_Card", x, y, 148f, 190f, i < deck.Count ? Color.white : new Color(1f, 1f, 1f, 0.3f));
                if (i >= deck.Count) continue;
                Sprite art = ArtOf(st.Id); if (art != null) { Image a = Pic(s, "DeckArt_" + i, null, x + 14f, y + 22f, 120f, 110f, Color.white); a.sprite = art; a.preserveAspect = true; }
                Pic(s, "DeckCostBack_" + i, null, x + 8f, y + 8f, 32f, 32f, new Color(0.02f, 0.03f, 0.07f, 0.85f)); Txt(s, "DeckCost_" + i, st.Cost.ToString(), 22, x + 8f, y + 8f, 32f, 32f, TextAnchor.MiddleCenter, Gold, false, true);
                Txt(s, "DeckStat_" + i, AtkHp(st.Attack, st.Health), 18, x + 2f, y + 128f, 144f, 30f, TextAnchor.MiddleCenter);
            }
            if (deck.Count == 0) Txt(s, "NoDeck", StringTable.T("empiredefense.no_deck", "Your battle deck is empty. Build a deck first."), 24, 360f, 760f, 1200f, 50f, TextAnchor.MiddleCenter);
        }

        // ---------------------------------------------------------------- BOARD

        /// <summary>Starts a run on the board (the entry's START button calls this; tests and captures call it with a fixed seed).</summary>
        public void StartRun(int difficulty, int seed)
        {
            ClearScreen(); _difficulty = Mathf.Clamp(difficulty, 0, _cfg.Difficulties.Count - 1); _seed = seed;
            List<EmpireCardStat> deck = EmpireDefenseDeck.BuildDeck(SaveSystem.CurrentProfile, _lookup);
            if (deck.Count == 0) { ShowEntry(); return; }
            _core = new EmpireDefenseCore(_cfg, _difficulty, deck, EmpireDefenseDeck.EnemyLookup(_lookup), seed);
            _paused = false; _speed = 1f; _selected = -1; _queue.Clear(); _lastIntegrity = _core.Integrity; _lastWave = -1; _banner = 0f; _pulse = 0f; _toast = 0f;
            BuildBoard(); RefreshBoard(0f);
        }

        private void BuildBoard()
        {
            Transform s = _screen;
            Pic(s, "Backdrop", K3 + "Backdrop_Arena_Dark_NoGrid", 0f, 0f, 1920f, 1080f);
            // player HUD (x48 y28 w330 h116)
            Pic(s, "PlayerHud", K4 + "AvatarPlate_Left", 48f, 28f, 330f, 116f);
            Pic(s, "PlayerRing", K3 + "BA_AvatarRing_Player_Large", 58f, 34f, 104f, 104f, null, false);
            Pic(s, "PlayerAvatar", K3 + "Avatar_Player", 70f, 46f, 80f, 80f, null, false);
            Txt(s, "PlayerName", StringTable.T("empiredefense.defender", "DEFENDER"), 22, 172f, 44f, 196f, 34f, TextAnchor.MiddleLeft, Ink, false, true);
            Txt(s, "PlayerDiff", StringTable.F("empiredefense.difficulty", "Difficulty {0}", _cfg.Difficulties[_difficulty].Id), 20, 172f, 82f, 196f, 30f, TextAnchor.MiddleLeft, Gold, true);
            // Castle Integrity HUD (x690 y28 w540 h92)
            _integrityPlate = Pic(s, "IntegrityHud", K3 + "Plate_Name_Player_Blue", 690f, 28f, 540f, 92f);
            Txt(s, "IntegrityTitle", StringTable.T("empiredefense.integrity", "CASTLE INTEGRITY"), 20, 790f, 40f, 400f, 30f, TextAnchor.MiddleCenter, Gold, false, true);
            Pic(s, "IntegrityEmpty", K4 + "HpGauge_Empty", 730f, 82f, 460f, 26f);
            _integrityFill = Pic(s, "IntegrityFill", K4 + "HpGauge_Blue", 730f, 82f, 460f, 26f); _integrityFill.type = Image.Type.Filled; _integrityFill.fillMethod = Image.FillMethod.Horizontal;
            _integrityText = Txt(s, "IntegrityValue", string.Empty, 22, 730f, 82f, 460f, 26f, TextAnchor.MiddleCenter, Ink, false, true);
            // wave counter (x1542 y28 w330 h116)
            Pic(s, "WaveHud", K3 + "Plate_Name_Enemy_Red", 1542f, 28f, 330f, 116f);
            _waveText = Txt(s, "WaveValue", string.Empty, 28, 1668f, 46f, 190f, 40f, TextAnchor.MiddleCenter, Ink, true);
            _timeText = Txt(s, "WaveTime", string.Empty, 20, 1668f, 98f, 190f, 28f, TextAnchor.MiddleCenter, Ink, true);
            // lanes (180 px tall at y 250 / 450 / 650) and the six pads
            string[] laneNames = { StringTable.T("empiredefense.lane_front", "FRONT"), StringTable.T("empiredefense.lane_middle", "MIDDLE"), StringTable.T("empiredefense.lane_back", "BACK") };
            for (int l = 0; l < 3; l++)
            {
                // P2653/P2657: the lane plate art carries a baked empty frame at x 370-610 (a placeholder): the lane is a shade with gold edge lines, and only the pad rings are drawn on it
                Pic(s, "LaneEdgeTop_" + l, null, LaneX, LaneY[l], LaneW, 2f, new Color(0.85f, 0.68f, 0.32f, 0.55f)); Pic(s, "LaneEdgeBottom_" + l, null, LaneX, LaneY[l] + LaneH - 2f, LaneW, 2f, new Color(0.85f, 0.68f, 0.32f, 0.55f));
                Pic(s, "LaneShade_" + l, null, LaneX, LaneY[l], LaneW, LaneH, new Color(0.02f, 0.03f, 0.07f, 0.45f));
                Txt(s, "LaneName_" + l, laneNames[l], 20, LaneX + 10f, LaneY[l] + 6f, 200f, 30f, TextAnchor.MiddleLeft, new Color(1f, 0.92f, 0.7f, 0.9f), true);
            }
            _lanes = Box(s, "Units", 0f, 0f, 1920f, 1080f);
            for (int l = 0; l < 3; l++)
                for (int p = 0; p < 2; p++)
                {
                    int ll = l, pp = p; float cx = LaneX + _cfg.PadPositions[p];
                    Image pad = Pic(s, "Pad_" + l + "_" + p, K3 + "Marker_Cell_Blue_Idle", cx - 90f, LaneY[l] + 30f, 180f, 126f); pad.raycastTarget = true; _padImg[l * 2 + p] = pad;
                    Button b = pad.gameObject.AddComponent<Button>(); b.targetGraphic = pad; b.transition = Selectable.Transition.None; b.onClick.AddListener(() => OnPadTap(ll, pp));
                }
            // hand (x620 y850 w680 h170), Resource (x48 y850 w300 h110), pause / speed (x1450 y950), exit (x1680 y950)
            Pic(s, "HandTray", K3 + "Frame_Hand_Tray", 620f, 850f, 680f, 170f);
            _handRoot = Box(s, "Hand", 620f, 850f, 680f, 170f);
            Pic(s, "ResourcePlate", K4 + "ReinforceColumn_Frame", 48f, 850f, 300f, 110f, new Color(1f, 1f, 1f, 0.9f));
            Pic(s, "ResourceOrb", K4 + "Energy_Orb", 60f, 866f, 78f, 78f, null, false);
            Txt(s, "ResourceTitle", StringTable.T("empiredefense.resource", "RESOURCE"), 18, 146f, 862f, 190f, 28f, TextAnchor.MiddleLeft, Gold, false, true);
            _resourceText = Txt(s, "ResourceValue", string.Empty, 40, 146f, 892f, 190f, 56f, TextAnchor.MiddleLeft, Ink, true);
            Btn(s, "Pause", K3 + "Button_Reset", StringTable.T("empiredefense.pause", "PAUSE"), 22, 1450f, 950f, 100f, 64f, () => { _paused = !_paused; RefreshBoard(0f); }, out _pauseLabel);
            Btn(s, "Speed", K3 + "Button_Speed", "x1", 22, 1556f, 950f, 100f, 64f, () => { _speed = _speed >= 2f ? 1f : 2f; RefreshBoard(0f); }, out _speedLabel);
            Btn(s, "Exit", K3 + "Button_Home", StringTable.T("empiredefense.exit", "EXIT"), 22, 1680f, 950f, 190f, 64f, ShowEntry, out Text exitLabel);
            foreach (Text lab in new[] { _pauseLabel, _speedLabel, exitLabel }) { lab.fontSize = 18; RectTransform lr = lab.rectTransform; lr.anchorMin = new Vector2(0f, 0f); lr.anchorMax = new Vector2(1f, 0f); lr.offsetMin = new Vector2(-10f, -34f); lr.offsetMax = new Vector2(10f, -4f); }      // the labels sit BELOW the icon buttons, not on the icons
            _bannerText = Txt(s, "WaveBanner", string.Empty, 90, 360f, 440f, 1200f, 140f, TextAnchor.MiddleCenter, Gold, true); _bannerText.raycastTarget = false;
            _toastText = Txt(s, "Toast", string.Empty, 24, 560f, 800f, 800f, 40f, TextAnchor.MiddleCenter, new Color(1f, 0.7f, 0.6f), false, true);
        }

        private void OnPadTap(int lane, int pad)
        {
            if (_core == null || _core.Outcome != EmpireDefenseOutcome.Running) return;
            if (_selected < 0) { Toast(StringTable.T("empiredefense.pick_card", "Tap a card in your hand first.")); return; }
            if (!_core.PadEmpty(lane, pad)) { Toast(StringTable.T("empiredefense.pad_taken", "That pad is already holding a tower.")); return; }
            if (_selected < _core.Hand.Count && _core.Hand[_selected].Cost > _core.Resource) { Toast(StringTable.T("empiredefense.no_resource", "Not enough Resource.")); return; }
            _queue.Add(new EmpireDefensePlace(_selected, lane, pad)); _selected = -1;
        }

        private void Toast(string msg) { if (_toastText != null) { _toastText.text = msg; _toast = 1.6f; } }

        private void Update()
        {
            if (_core == null) return;
            float dt = Time.unscaledDeltaTime; if (dt > 0.25f) dt = 0.25f;
            Advance(_paused ? 0f : dt * _speed);
            RefreshBoard(dt);
        }

        /// <summary>The ONLY place the run advances: queued taps plus the elapsed time go to the core's Step. (Public so a test can drive it without a frame loop.)</summary>
        public void Advance(float seconds)
        {
            if (_core == null) return;
            var actions = _queue.Count > 0 ? new List<EmpireDefensePlace>(_queue) : null; _queue.Clear();
            if (seconds > 0f || actions != null) _core.Step(seconds, actions);
        }

        // ---------------------------------------------------------------- drawing the core's state

        private void RefreshBoard(float dt)
        {
            if (_core == null || _integrityText == null) return;
            int integrity = Mathf.Max(0, _core.Integrity), maxI = _cfg.StartingIntegrity;
            _integrityText.text = integrity + " / " + maxI; _integrityFill.fillAmount = Mathf.Clamp01(integrity / (float)maxI);
            if (integrity < _lastIntegrity) { _pulse = 0.6f; Floating("-" + (_lastIntegrity - integrity), 960f, 130f, new Color(1f, 0.45f, 0.4f)); }
            _lastIntegrity = integrity; _pulse = Mathf.Max(0f, _pulse - dt); _integrityPlate.color = Color.Lerp(Color.white, new Color(1f, 0.35f, 0.3f), _pulse / 0.6f);
            int wave = _core.Wave; _waveText.text = StringTable.F("empiredefense.wave", "WAVE {0} / {1}", wave + 1, _cfg.WaveCount);
            _timeText.text = StringTable.F("empiredefense.time", "{0}s left", Mathf.Max(0, Mathf.CeilToInt(_cfg.DurationSeconds - (float)_core.Time)));
            _resourceText.text = _core.Resource + " / " + _cfg.ResourceCap;
            if (wave != _lastWave) { _lastWave = wave; _banner = 1.8f; _bannerText.text = StringTable.F("empiredefense.wave_banner", "WAVE {0}", wave + 1); }
            _banner = Mathf.Max(0f, _banner - dt); _bannerText.color = new Color(Gold.r, Gold.g, Gold.b, Mathf.Clamp01(_banner / 0.6f));
            _toast = Mathf.Max(0f, _toast - dt); if (_toastText != null) _toastText.color = new Color(1f, 0.7f, 0.6f, Mathf.Clamp01(_toast / 0.5f));
            if (_pauseLabel != null) _pauseLabel.text = _paused ? StringTable.T("empiredefense.resume", "PLAY") : StringTable.T("empiredefense.pause", "PAUSE");
            if (_speedLabel != null) _speedLabel.text = _speed >= 2f ? "x2" : "x1";
            for (int l = 0; l < 3; l++) for (int p = 0; p < 2; p++)
                { bool empty = _core.PadEmpty(l, p); _padImg[l * 2 + p].sprite = Spr(K3 + (_selected >= 0 && empty ? "Marker_Cell_Blue_Bright" : "Marker_Cell_Blue_Idle")); _padImg[l * 2 + p].color = new Color(1f, 1f, 1f, empty ? 1f : 0.35f); }
            RefreshTowers(dt); RefreshEnemies(dt); RefreshHand();
            if (_core.Outcome != EmpireDefenseOutcome.Running && !_resultShown) ShowResult();
        }

        private void Floating(string text, float x, float y, Color color)
        {
            Text t = Txt(_screen, "Float", text, 34, x - 80f, y, 160f, 44f, TextAnchor.MiddleCenter, color, true); var f = t.gameObject.AddComponent<FloatAndFade>(); f.Life = 1.0f;
        }

        private sealed class FloatAndFade : MonoBehaviour
        {
            public float Life = 1f; private float _age; private Text _t; private RectTransform _r;
            private void Update() { if (_t == null) { _t = GetComponent<Text>(); _r = (RectTransform)transform; } _age += Time.unscaledDeltaTime; _r.anchoredPosition += new Vector2(0f, 40f * Time.unscaledDeltaTime); Color c = _t.color; c.a = Mathf.Clamp01(1f - _age / Life); _t.color = c; if (_age >= Life) Destroy(gameObject); }
        }

        private UnitView MakeUnit(string name, string cardId, bool enemy)
        {
            var v = new UnitView { CardId = cardId };
            v.Rect = Box(_lanes, name, 0f, 0f, 110f, 124f);
            v.Body = Pic(v.Rect, "Base", K3 + (enemy ? "Plate_Unit_Enemy" : "Plate_Unit_Player"), 0f, 0f, 110f, 124f, new Color(1f, 1f, 1f, 0.9f));
            v.Art = Pic(v.Rect, "Art", null, 9f, 6f, 92f, 90f, Color.white, false);
            Sprite art = ArtOf(cardId); v.Art.sprite = art; v.Art.preserveAspect = true; v.Art.enabled = art != null;
            if (art == null) Txt(v.Rect, "Initial", cardId.Length > 0 ? cardId.Substring(0, 1).ToUpperInvariant() : "?", 40, 0f, 20f, 110f, 56f, TextAnchor.MiddleCenter, Ink, true);
            Pic(v.Rect, "HpBack", K4 + "HpGauge_Empty", 6f, 100f, 98f, 18f);
            v.Hp = Pic(v.Rect, "HpFill", K4 + (enemy ? "HpGauge_Red" : "HpGauge_Blue"), 6f, 100f, 98f, 18f); v.Hp.type = Image.Type.Filled; v.Hp.fillMethod = Image.FillMethod.Horizontal;
            return v;
        }

        private static void Flash(UnitView v, float dt)
        {
            v.Flash = Mathf.Max(0f, v.Flash - dt); v.Punch = Mathf.Max(0f, v.Punch - dt);
            Color c = Color.Lerp(Color.white, new Color(1f, 0.4f, 0.35f), v.Flash / 0.18f); v.Art.color = c; v.Body.color = new Color(c.r, c.g, c.b, 0.9f);
            float s = 1f + 0.18f * (v.Punch / 0.15f); v.Rect.localScale = new Vector3(s, s, 1f);
        }

        private void RefreshTowers(float dt)
        {
            for (int l = 0; l < 3; l++) for (int p = 0; p < 2; p++)
            {
                int key = l * 2 + p; EmpireDefenseTower tw = _core.TowerAt(l, p); _towers.TryGetValue(key, out UnitView v);
                if (tw == null || (v != null && v.CardId != tw.Card.Id)) { if (v != null) { Kill(v.Rect.gameObject); _towers.Remove(key); v = null; } if (tw == null) continue; }
                if (v == null) { v = MakeUnit("Tower_" + l + "_" + p, tw.Card.Id, false); v.MaxHp = tw.Hp; v.LastHp = tw.Hp; v.LastCooldown = tw.Cooldown; _towers[key] = v; }
                v.Rect.anchoredPosition = new Vector2(LaneX + (float)tw.X - 55f, -(LaneY[l] + 30f));
                if (tw.Hp < v.LastHp) v.Flash = 0.18f; if (tw.Cooldown > v.LastCooldown + 1e-6) v.Punch = 0.15f; v.LastHp = tw.Hp; v.LastCooldown = tw.Cooldown;
                v.Hp.fillAmount = Mathf.Clamp01(tw.Hp / (float)Mathf.Max(1, v.MaxHp)); Flash(v, dt);
            }
        }

        private void RefreshEnemies(float dt)
        {
            var seen = new HashSet<int>();
            foreach (EmpireDefenseEnemy e in _core.Enemies)
            {
                if (!e.Spawned || e.Hp <= 0 || e.Leaked) continue; seen.Add(e.Index);
                if (!_enemyViews.TryGetValue(e.Index, out UnitView v)) { v = MakeUnit("Enemy_" + e.Index, e.CardId, true); v.MaxHp = e.MaxHp; v.LastHp = e.Hp; _enemyViews[e.Index] = v; }
                float bob = Mathf.Abs(Mathf.Sin((float)(_core.Time * 7.0 + e.Index))) * 6f;
                v.Rect.anchoredPosition = new Vector2(LaneX + (float)e.X - 55f, -(LaneY[e.Lane] + 26f - bob));
                if (e.Hp < v.LastHp) v.Flash = 0.18f; if (e.Engaged != null && e.Cooldown > _cfg.EnemyAttackIntervalSeconds - 0.15f) v.Punch = 0.15f; v.LastHp = e.Hp;
                v.Hp.fillAmount = Mathf.Clamp01(e.Hp / (float)Mathf.Max(1, v.MaxHp)); Flash(v, dt);
            }
            var gone = new List<int>(); foreach (int k in _enemyViews.Keys) if (!seen.Contains(k)) gone.Add(k);
            foreach (int k in gone) { Kill(_enemyViews[k].Rect.gameObject); _enemyViews.Remove(k); }
        }

        private void RefreshHand()
        {
            string key = string.Empty; foreach (EmpireCardStat c in _core.Hand) key += c.Id + ",";
            key += "|" + _selected + "|" + _core.Resource;
            if (key == _handKey) return; _handKey = key;
            for (int i = _handRoot.childCount - 1; i >= 0; i--) DestroyImmediate(_handRoot.GetChild(i).gameObject);
            for (int i = 0; i < _core.Hand.Count && i < _cfg.HandSize; i++)
            {
                int hi = i; EmpireCardStat c = _core.Hand[i]; float x = 12f + i * 166f; bool afford = c.Cost <= _core.Resource, sel = _selected == i;
                Image frame = Pic(_handRoot, "Card_" + i, K3 + "Frame_Hand_Card", x, sel ? 2f : 12f, 156f, 150f, afford ? Color.white : new Color(0.55f, 0.55f, 0.6f, 1f)); frame.raycastTarget = true;
                Button b = frame.gameObject.AddComponent<Button>(); b.targetGraphic = frame; b.transition = Selectable.Transition.None; b.onClick.AddListener(() => { _selected = _selected == hi ? -1 : hi; });
                Sprite art = ArtOf(c.Id); if (art != null) { Image a = Pic(frame.transform, "Art", null, 24f, 14f, 108f, 82f, Color.white, false); a.sprite = art; a.preserveAspect = true; }
                Pic(frame.transform, "CostBack", null, 8f, 8f, 34f, 34f, new Color(0.02f, 0.03f, 0.07f, 0.85f)); Txt(frame.transform, "Cost", c.Cost.ToString(), 24, 8f, 8f, 34f, 34f, TextAnchor.MiddleCenter, afford ? Gold : new Color(1f, 0.5f, 0.45f), false, true);
                Txt(frame.transform, "Stat", AtkHp(c.Attack, c.Health), 18, 2f, 94f, 152f, 30f, TextAnchor.MiddleCenter);
                if (sel) Pic(frame.transform, "Selected", K3 + "Decal_Selected_Blue", 0f, 0f, 156f, 150f);
            }
        }

        // ---------------------------------------------------------------- RESULT

        private void ShowResult()
        {
            _resultShown = true; bool won = _core.Outcome == EmpireDefenseOutcome.Won; EmpireDefenseReward r = default;
            PlayerProfile profile = SaveSystem.CurrentProfile;
            if (won && profile != null) { r = EmpireDefenseProgress.Apply(profile, _cfg, _difficulty, _core.Outcome); if (!r.IsEmpty) SaveSystem.Save(profile); }
            Transform s = _screen;
            Image scrim = Pic(s, "ResultScrim", null, 0f, 0f, 1920f, 1080f, new Color(0f, 0f, 0f, 0.72f)); scrim.raycastTarget = true;
            Pic(s, "ResultRim", null, 590f, 250f, 740f, 580f, Gold); Pic(s, "ResultPanel", null, 596f, 256f, 728f, 568f, new Color(0.04f, 0.05f, 0.09f, 0.98f));
            Txt(s, "ResultTitle", won ? StringTable.T("empiredefense.win", "VICTORY") : StringTable.T("empiredefense.lose", "DEFEAT"), 72, 600f, 280f, 720f, 100f, TextAnchor.MiddleCenter, won ? Gold : new Color(1f, 0.45f, 0.4f), true);
            Txt(s, "ResultIntegrity", StringTable.F("empiredefense.integrity_left", "Castle Integrity left: {0} / {1}", Mathf.Max(0, _core.Integrity), _cfg.StartingIntegrity), 28, 620f, 396f, 680f, 44f, TextAnchor.MiddleCenter);
            string reward = !won ? StringTable.T("empiredefense.no_reward_loss", "No reward for a defeat.") : r.IsEmpty ? StringTable.T("empiredefense.no_reward_repeat", "No reward: this difficulty was cleared before.") : StringTable.F("empiredefense.reward", "Reward: +{0} Gold, +{1} Materials", r.Gold, r.Materials);
            Txt(s, "ResultReward", reward, 28, 620f, 454f, 680f, 90f, TextAnchor.UpperCenter, r.IsEmpty ? Ink : Gold, false, true);
            int diff = _difficulty, seed = _seed;
            Btn(s, "ResultRetry", K3 + "Button_Confirm_Normal", StringTable.T("empiredefense.retry", "TRY AGAIN"), 26, 640f, 690f, 300f, 90f, () => StartRun(diff, UnityEngine.Random.Range(1, 100000)), out _);
            Btn(s, "ResultBack", K3 + "Button_Cancel_Normal", StringTable.T("empiredefense.back", "BACK"), 26, 980f, 690f, 300f, 90f, ShowEntry, out _);
        }

        // ---------------------------------------------------------------- test seams

        public EmpireDefenseCore CoreForTests => _core;
        public GameObject CanvasObjectForTests => _canvas != null ? _canvas.gameObject : null;
        public void PlaceForTests(int handIndex, int lane, int pad) { _queue.Add(new EmpireDefensePlace(handIndex, lane, pad)); Advance(0f); RefreshBoard(0f); }
        public void AdvanceForTests(float seconds) { Advance(seconds); RefreshBoard(0.016f); }
    }
}
