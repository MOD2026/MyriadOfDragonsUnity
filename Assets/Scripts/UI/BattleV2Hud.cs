using System;
using System.Globalization;
using MyriadOfDragons.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// P2428 (AD-80, AD-81, BS P2409): the Battle V2 HUD. Everything here is gated by the caller on <see cref="BattleRules.V2"/> and "not the tutorial"; the classic HUD and the tutorial keep their own. This file holds the plain, testable decisions
    /// (<see cref="BattleV2HudLogic"/>: fractions, texts, spell cooldown figures, the speed lock, the DONE ring), the clash clock (<see cref="BattleV2Clock"/>) and the one continuous timeline widget (<see cref="BattleV2Timeline"/>). No rule and no number
    /// is decided here: every figure is read from <see cref="BattleRules"/>, <see cref="SpellCooldowns"/> or the controller.
    /// </summary>
    public static class BattleV2HudLogic
    {
        // ---------------- timeline ----------------

        /// <summary>The position (0-1) along the bar of the END of a clash: clash n of the cap.</summary>
        public static float Position(int clash) => Mathf.Clamp01(clash / (float)BattleRules.HardCap);
        public static float ProgressFraction(int clashesResolved) => Position(Mathf.Max(0, clashesResolved));
        /// <summary>Where the overtime region starts (clash 26 of 40) and where the late-overtime marker sits (clash 34).</summary>
        public static float OvertimeStartPosition => Position(BattleRules.OvertimeStart);
        public static float LateOvertimePosition => Position(BattleRules.LateOvertimeStart);
        public static int[] WindowClashes => BattleRules.ReinforcementTicks;
        public static bool IsMarkerReached(int markerClash, int clashesResolved) => clashesResolved >= markerClash;
        /// <summary>The share (0-1) of the siege pressure in force after a clash: nothing before the siege start, then <see cref="BattleRules.SiegeRamp"/>.</summary>
        public static float SiegePressure(int clashesResolved) => clashesResolved < BattleRules.SiegeStart ? 0f : BattleRules.SiegeRamp(clashesResolved);
        public static bool InOvertime(int clashesResolved) => clashesResolved >= BattleRules.OvertimeStart;

        // ---------------- counter and clock ----------------

        public static string ClashText(int clashesResolved) => StringTable.F("battle.v2.clash", "CLASH {0}/{1}", Mathf.Clamp(clashesResolved, 0, BattleRules.HardCap), BattleRules.HardCap);
        public static string FormatMmSs(float seconds) { int total = Mathf.Max(0, Mathf.FloorToInt(seconds + 0.0001f)); return (total / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (total % 60).ToString("00", CultureInfo.InvariantCulture); }
        /// <summary>Combat time only: the clashes fought times the clash pace; DONE holds are not in it.</summary>
        public static float CombatSeconds(int clashesResolved) => Mathf.Max(0, clashesResolved) * BattleRules.V2ClashSeconds;
        public static string CombatTimeText(int clashesResolved) => StringTable.F("battle.v2.combat_time", "Combat {0}", FormatMmSs(CombatSeconds(clashesResolved)));
        public static string HoldTimeText(float holdSeconds) => StringTable.F("battle.v2.player_holds", "Player holds +{0}", FormatMmSs(holdSeconds));
        public static string WindowBannerText() => StringTable.T("battle.v2.reinforcement_available", "REINFORCEMENT AVAILABLE");

        // ---------------- resource and lane captions ----------------

        public static string ResourceText(int current, int capacity) => StringTable.F("battle.v2.resource", "RESOURCE {0} / {1}", Mathf.Max(0, current), Mathf.Max(0, capacity));
        public static string NumberText(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        public static string BackLaneRuleText() => StringTable.F("battle.v2.back_rule", "While a Back card lives, gain +{0} Resource each clash.", NumberText(BattleRules.BackLaneResourcePerClash));
        public static string BackLaneCaption() => StringTable.F("battle.v2.back_caption", "+{0} Resource per clash", NumberText(BattleRules.BackLaneResourcePerClash));

        // ---------------- spells ----------------

        /// <summary>A cooldown of N clashes in seconds at the V2 clash pace (10 clashes = 45 seconds).</summary>
        public static int CooldownSeconds(int clashes) => Mathf.CeilToInt(Mathf.Max(0, clashes) * BattleRules.V2ClashSeconds - 0.0001f);
        /// <summary>The spell's whole cooldown in clashes under V2 (the one table).</summary>
        public static int TotalClashes(AvatarSpell spell) => spell == null ? 0 : SpellCooldowns.ClashesFor(spell);
        /// <summary>The cooling ring's fill (1 = just cast, 0 = ready).</summary>
        public static float CooldownFill(AvatarSpell spell) { int total = TotalClashes(spell); return spell == null || total <= 0 ? 0f : Mathf.Clamp01(spell.CooldownRemaining / (float)total); }
        public static string RemainingSecondsText(AvatarSpell spell) => spell == null || spell.CooldownRemaining <= 0 ? string.Empty : StringTable.F("battle.v2.seconds_short", "{0}s", CooldownSeconds(spell.CooldownRemaining));

        /// <summary>The tooltip: name, effect, the whole cooldown in seconds, the target, Ready or Cooling Down. No Energy line.</summary>
        public static string SpellTooltip(AvatarSpell spell, string effect, string target)
        {
            if (spell == null) return string.Empty;
            string state = spell.CooldownRemaining > 0 ? StringTable.T("battle.v2.cooling_down", "Cooling Down") : StringTable.T("battle.v2.ready", "Ready");
            return spell.Name + "\n" + effect + "\n" + StringTable.F("battle.v2.cooldown_seconds", "Cooldown: {0} seconds", CooldownSeconds(TotalClashes(spell))) + "\n" + target + "\n" + state;
        }

        // ---------------- speed ----------------

        /// <summary>The x2 speed is locked until the player's first completed battle (not presented as paid).</summary>
        public static bool SpeedX2Locked(bool firstBattleCompleted) => !firstBattleCompleted;
        public static string SpeedLabel(int multiplier, bool x2Locked) => x2Locked
            ? StringTable.T("battle.v2.speed_locked", "SPEED x1  |  x2 LOCKED")
            : multiplier >= 2 ? StringTable.T("battle.v2.speed_x2", "SPEED x2") : StringTable.T("battle.v2.speed_x1", "SPEED x1");
        public static string SpeedLockedTip() => StringTable.T("battle.v2.speed_locked_tip", "x2 speed unlocks after your first completed battle.");

        // ---------------- the window ----------------

        /// <summary>The DONE ring: the share of the 10 s safety timeout left, and its alpha (it fades as the time runs out).</summary>
        public static float DoneRingFill(float elapsedSeconds, float timeoutSeconds) => timeoutSeconds <= 0f ? 0f : Mathf.Clamp01(1f - elapsedSeconds / timeoutSeconds);
        public static float DoneRingAlpha(float elapsedSeconds, float timeoutSeconds) => 0.25f + 0.75f * DoneRingFill(elapsedSeconds, timeoutSeconds);
    }

    /// <summary>The V2 clock: combat time is the clashes fought times the pace (speed-independent, no DONE holds); the player's holds are real seconds accumulated while a reinforcement window holds the clock.</summary>
    public sealed class BattleV2Clock
    {
        public float HoldSeconds { get; private set; }
        public void Reset() { HoldSeconds = 0f; }
        public void AddHold(float realSeconds) { if (realSeconds > 0f) HoldSeconds += realSeconds; }
        public string CombatText(int clashesResolved) => BattleV2HudLogic.CombatTimeText(clashesResolved);
        public string HoldText() => BattleV2HudLogic.HoldTimeText(HoldSeconds);
    }

    /// <summary>
    /// The ONE continuous timeline of a V2 battle: a progress bar for the cap (40) with the five reinforcement markers lit as they are reached, an ember overtime region from clash 26, a late-overtime marker at 34 and a gradual siege-pressure strip
    /// from 26. Kit: Progress3DV1 Bar_Xp_Empty / Bar_Xp_Filled for the bar, Battle4DV1 Orb_Dark / Orb_Blue / Orb_White / Orb_Purple for the markers. Gaps (no kit piece): the overtime region, the siege strip and the DONE ring are drawn with plain tinted images.
    /// </summary>
    public sealed class BattleV2Timeline
    {
        public const string RootName = "BattleV2_Timeline";
        // P2510 (docs/ROUND3_DESIGN_SPEC_2026-11-25.md section 3): the clash / timer HEADER is x690 y28 w540 h92 (window banner, clash counter, the two clocks: no text over text), the progress / siege GAUGE x600 y122 w720 h24 under it (the siege strip is its lower 6 px).
        public static readonly Rect HeaderRect = new Rect(690f, 28f, 540f, 92f), GaugeRect = new Rect(600f, 122f, 720f, 24f);
        public static readonly Rect BarRect = GaugeRect, BannerRect = new Rect(690f, 28f, 540f, 28f), SiegeRect = new Rect(600f, 140f, 720f, 6f), CounterRect = new Rect(690f, 56f, 540f, 34f), ClockRect = new Rect(690f, 90f, 540f, 28f);
        private static readonly Color Ember = new Color(0.95f, 0.5f, 0.18f, 0.38f), EmberStrong = new Color(1f, 0.55f, 0.2f, 0.85f), Gold = new Color(1f, 0.82f, 0.38f, 1f), Dim = new Color(0.55f, 0.58f, 0.66f, 0.85f);

        private RectTransform _root;
        private Image _fill, _overtime, _siege;
        private Image[] _markers; private Image _lateMarker;
        private Text _banner, _counter, _combatClock, _holdClock;
        public GameObject Root => _root != null ? _root.gameObject : null;
        public int MarkerCount => _markers != null ? _markers.Length : 0;
        public Image[] MarkersForTests => _markers;
        public string BannerTextForTests => _banner != null ? _banner.text : null;
        public bool BannerVisibleForTests => _banner != null && _banner.gameObject.activeSelf;
        public string CounterTextForTests => _counter != null ? _counter.text : null;
        public string CombatClockTextForTests => _combatClock != null ? _combatClock.text : null;
        public string HoldClockTextForTests => _holdClock != null ? _holdClock.text : null;
        public float FillAmountForTests => _fill != null ? _fill.fillAmount : -1f;
        public float SiegeFillForTests => _siege != null ? _siege.fillAmount : -1f;
        public float OvertimeAlphaForTests => _overtime != null ? _overtime.color.a : -1f;

        public static BattleV2Timeline Build(Transform parent, Font font)
        {
            var t = new BattleV2Timeline();
            var rootGo = new GameObject(RootName, typeof(RectTransform)); rootGo.transform.SetParent(parent, false);
            t._root = (RectTransform)rootGo.transform; BattleArenaV3View.SetCanvasRect(t._root, new Rect(0f, 0f, 1920f, 1080f));
            Sprite track = Resources.Load<Sprite>("UI/Progress3DV1/pieces/Bar_Xp_Empty"), filled = Resources.Load<Sprite>("UI/Progress3DV1/pieces/Bar_Xp_Filled");
            Image back = Img(rootGo.transform, "Track", track, BarRect); back.color = track != null ? Color.white : new Color(0.1f, 0.11f, 0.15f, 0.9f); back.type = Image.Type.Simple; back.preserveAspect = false; if (track == null) { back.sprite = White(); back.enabled = true; }
            // the ember overtime region: from clash 26 to the cap (a warm tint, never red, never flashing)
            Rect ot = new Rect(BarRect.x + BarRect.width * BattleV2HudLogic.OvertimeStartPosition, BarRect.y, BarRect.width * (1f - BattleV2HudLogic.OvertimeStartPosition), BarRect.height);
            t._overtime = Img(rootGo.transform, "OvertimeRegion", White(), ot); t._overtime.color = new Color(Ember.r, Ember.g, Ember.b, 0.18f);
            t._fill = Img(rootGo.transform, "Progress", filled ?? White(), BarRect); t._fill.type = Image.Type.Filled; t._fill.fillMethod = Image.FillMethod.Horizontal; t._fill.fillOrigin = 0; t._fill.fillAmount = 0f; t._fill.preserveAspect = false;
            t._fill.enabled = true; t._fill.color = filled != null ? Color.white : new Color(0.4f, 0.7f, 0.95f, 0.95f);
            // the siege pressure: a thin strip under the bar from clash 26 that fills with the ramp
            Rect sg = new Rect(BarRect.x + BarRect.width * BattleV2HudLogic.OvertimeStartPosition, SiegeRect.y, BarRect.width * (1f - BattleV2HudLogic.OvertimeStartPosition), SiegeRect.height);
            Image siegeBack = Img(rootGo.transform, "SiegeTrack", White(), sg); siegeBack.color = new Color(0.2f, 0.16f, 0.14f, 0.55f);
            t._siege = Img(rootGo.transform, "SiegePressure", White(), sg); t._siege.type = Image.Type.Filled; t._siege.fillMethod = Image.FillMethod.Horizontal; t._siege.fillAmount = 0f; t._siege.color = EmberStrong;
            // markers: the five reinforcement windows (orbs) and the late-overtime marker
            int[] windows = BattleV2HudLogic.WindowClashes; t._markers = new Image[windows.Length];
            Sprite orbDark = Resources.Load<Sprite>("UI/Battle4DV1/pieces/Orb_Dark"), orbLit = Resources.Load<Sprite>("UI/Battle4DV1/pieces/Orb_Blue"), orbPurple = Resources.Load<Sprite>("UI/Battle4DV1/pieces/Orb_Purple");
            for (int i = 0; i < windows.Length; i++)
            {
                float cx = BarRect.x + BarRect.width * BattleV2HudLogic.Position(windows[i]);
                t._markers[i] = Img(rootGo.transform, "WindowMarker_" + windows[i], orbDark, new Rect(cx - 17f, BarRect.center.y - 17f, 34f, 34f)); t._markers[i].enabled = true; t._markers[i].preserveAspect = true;
                if (orbDark == null) { t._markers[i].sprite = ArcaneUiSprites.Disc(); }
            }
            float lx = BarRect.x + BarRect.width * BattleV2HudLogic.LateOvertimePosition;
            t._lateMarker = Img(rootGo.transform, "LateOvertimeMarker", orbPurple, new Rect(lx - 11f, BarRect.center.y - 11f, 22f, 22f)); t._lateMarker.enabled = true; t._lateMarker.preserveAspect = true;
            if (orbPurple == null) t._lateMarker.sprite = ArcaneUiSprites.Disc();
            t._banner = Txt(rootGo.transform, "WindowBanner", BannerRect, 30, font, TextAnchor.MiddleCenter, Gold); t._banner.text = BattleV2HudLogic.WindowBannerText(); t._banner.gameObject.SetActive(false);
            t._counter = Txt(rootGo.transform, "ClashCounter", CounterRect, 30, font, TextAnchor.MiddleCenter, new Color(1f, 0.93f, 0.7f));
            Rect half = new Rect(ClockRect.x, ClockRect.y, ClockRect.width * 0.5f, ClockRect.height);
            t._combatClock = Txt(rootGo.transform, "CombatClock", half, 24, font, TextAnchor.MiddleRight, new Color(0.9f, 0.92f, 0.96f));
            t._holdClock = Txt(rootGo.transform, "HoldClock", new Rect(half.xMax + 16f, half.y, half.width - 16f, half.height), 24, font, TextAnchor.MiddleLeft, new Color(0.9f, 0.86f, 0.7f));
            return t;
        }

        /// <summary>clashes = resolved clashes (0 in Formation). windowOpen = a reinforcement window is open now.</summary>
        public void Refresh(int clashes, bool windowOpen, BattleV2Clock clock)
        {
            if (_root == null) return;
            _fill.fillAmount = BattleV2HudLogic.ProgressFraction(clashes);
            bool overtime = BattleV2HudLogic.InOvertime(clashes);
            _overtime.color = new Color(Ember.r, Ember.g, Ember.b, overtime ? Ember.a : 0.18f);      // a warm region that deepens once overtime begins; nothing flashes or shakes
            _siege.fillAmount = BattleV2HudLogic.SiegePressure(clashes);
            int[] windows = BattleV2HudLogic.WindowClashes;
            for (int i = 0; i < _markers.Length && i < windows.Length; i++)
            {
                bool reached = BattleV2HudLogic.IsMarkerReached(windows[i], clashes), current = windowOpen && windows[i] == clashes;
                _markers[i].sprite = Resources.Load<Sprite>(current ? "UI/Battle4DV1/pieces/Orb_White" : reached ? "UI/Battle4DV1/pieces/Orb_Blue" : "UI/Battle4DV1/pieces/Orb_Dark") ?? _markers[i].sprite;
                _markers[i].color = current ? new Color(1f, 0.85f, 0.4f, 1f) : reached ? Color.white : Dim;
                _markers[i].rectTransform.localScale = current ? new Vector3(1.25f, 1.25f, 1f) : Vector3.one;
            }
            _lateMarker.color = BattleV2HudLogic.IsMarkerReached(BattleRules.LateOvertimeStart, clashes) ? EmberStrong : Dim;
            _banner.gameObject.SetActive(windowOpen);
            _counter.text = BattleV2HudLogic.ClashText(clashes);
            _combatClock.text = BattleV2HudLogic.CombatTimeText(clashes);
            _holdClock.text = clock != null ? clock.HoldText() : BattleV2HudLogic.HoldTimeText(0f);
        }

        public void SetVisible(bool visible) { if (_root != null) _root.gameObject.SetActive(visible); }

        private static Sprite _white;
        /// <summary>A plain white sprite so a filled or tinted bar still draws where the kit has no piece.</summary>
        private static Sprite White() { if (_white == null) _white = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), new Vector2(0.5f, 0.5f)); return _white; }

        private static Image Img(Transform parent, string name, Sprite sprite, Rect r)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            BattleArenaV3View.SetCanvasRect((RectTransform)go.transform, r);
            Image im = go.GetComponent<Image>(); im.sprite = sprite; im.raycastTarget = false; im.preserveAspect = false; im.enabled = sprite != null;
            return im;
        }

        private static Text Txt(Transform parent, string name, Rect r, int size, Font font, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text)); go.transform.SetParent(parent, false);
            BattleArenaV3View.SetCanvasRect((RectTransform)go.transform, r);
            Text t = go.GetComponent<Text>(); t.font = font; t.fontSize = size; t.fontStyle = FontStyle.Bold; t.alignment = anchor; t.color = color; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;      // P2506: the text FITS or WRAPS inside its box (the Overflow modes let the clash counter, the combat time and PLAYER HOLDS run over their neighbours)
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 16; t.resizeTextMaxSize = size;
            Shadow sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(2f, -2f);
            return t;
        }
    }
}
