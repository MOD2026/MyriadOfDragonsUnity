using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-177 E3: the always-on energy and clash readout of BattleArena_V3 on the Battle3DV1 pieces: the Energy_Orb_Bar at the bottom centre with the SHARED Energy in its orb (spells and reinforcements spend it)
    /// and the current clash (n / 12) with the next reinforcement window in its wells. Presentation only: <see cref="GameBootstrap"/> feeds it values each refresh.
    /// </summary>
    public sealed class BattleCombatHud
    {
        private const string Pieces = "UI/Battle3DV1/pieces/";
        public static Rect EnergyBar => BattleArenaV3Layout.EnergyRect;      // CR-307: the orb lives in the skill column socket (no bottom bar)
        public static readonly int[] WindowOrbs = { 3, 7 };      // clash 4 and clash 8 (orbs are zero-based)

        /// <summary>CR-187: the TWO persistent numerals of the Battle HUD: a small clash counter beside the timeline and the reinforcement count on the right rail.</summary>
        public static readonly Rect ClashLabelRect = new Rect(800f, 100f, 320f, 44f), TickerRect = new Rect(560f, ClashLabelRect.yMax + 52f, 800f, 40f), ReinforcementLabelRect = new Rect(1616f, 850f, 232f, 44f);      // CR-608: right edge x 1848, inside the safe area (was 1868)      // FR: inside the strip column (x 1688..1872), on its own dark plate: it used to run out to x 1890 across the plate edge
        public static string ClashText(int tick, int max) => StringTable.F("battlecombathud.clash", "Clash {0}/{1}", Mathf.Clamp(tick, 0, max), max);
        public static string ReinforcementText(int count) => StringTable.F("battlecombathud.reinforcements", "Reinforcements {0}", Mathf.Max(0, count));
        private Text _clashLabel, _reinfLabel; private Image _reinfPlate;
        /// <summary>CR-538: the enemy's Energy orb under the enemy portrait (the same orb art, tinted red); Combat only.</summary>
        public static readonly Rect EnemyOrb = new Rect(1744f, 190f, 104f, 104f);
        private Image _enemyOrb, _enemyDrain; private Text _enemyEnergyText, _enemyEnergyCaption;      // CR-1035
        private Image _drain, _hold; private readonly Image[] _pips = new Image[4]; private string _tip = string.Empty;

        /// <summary>CR-1988 (P2269): puts the orb's drain cover and its hit area on the orb of the CURRENT layout (the phone cell and art, or today's socket). The HUD is built once, so a layout change after the build (the phone formation row, then an old combat layout when the phone row does not fit) must move it.</summary>
        public void RePlaceEnergy()
        {
            Rect orb = EnergyBar;
            Rect orbArt = BattleArenaV3Layout.Phone != null ? BattleHudPlacing.CenteredIn(orb, BattleHudPlacing.PhoneEnergyArt) : orb;
            if (_drain != null) BattleArenaV3View.SetCanvasRect(_drain.rectTransform, new Rect(orbArt.center.x - orbArt.width * 0.42f, orbArt.center.y - orbArt.width * 0.42f, orbArt.width * 0.84f, orbArt.width * 0.84f));
            if (_hold != null) BattleArenaV3View.SetCanvasRect(_hold.rectTransform, orb);
        }

        public static BattleCombatHud Build(RectTransform parent, Font display)
        {
            var h = new BattleCombatHud();
            Transform t = parent;
            // CR-181: the orb is a fill gauge: a dark radial cover drains the baked orb as Energy is spent; four gem pips in the wells light toward the next reinforcement window
            Rect orb = EnergyBar;
            Rect orbArt = BattleArenaV3Layout.Phone != null ? BattleHudPlacing.CenteredIn(orb, BattleHudPlacing.PhoneEnergyArt) : orb;      // CR-1988 (P2261): on the phone the drawn orb is 104 x 106 inside the 126 hit cell
            h._drain = Img(t, "EnergyDrain", ArcaneUiSprites.Disc(), new Rect(orbArt.center.x - orbArt.width * 0.42f, orbArt.center.y - orbArt.width * 0.42f, orbArt.width * 0.84f, orbArt.width * 0.84f)); h._drain.enabled = true;
            h._drain.type = Image.Type.Filled; h._drain.fillMethod = Image.FillMethod.Radial360; h._drain.fillOrigin = 2; h._drain.fillClockwise = false; h._drain.color = new Color(0.02f, 0.05f, 0.12f, 0.72f); h._drain.fillAmount = 0f;
            for (int i = 0; i < 4; i++) h._pips[i] = Img(t, "WindowPip_" + i, null, new Rect(0f, 0f, 1f, 1f));      // CR-307: no pips (the timeline carries the windows)
            Image clashPlate = Img(t, "ClashPlate", ArcaneUiSprites.Disc(), ClashLabelRect); clashPlate.enabled = false;      // CR-364: no plate: the label sits on the art with a shadow
                  // CR-347: a dark plate under the label, clear of the orb row (y >= 100)
            h._clashLabel = Txt(t, "ClashLabel", ClashLabelRect, 26, display, TextAnchor.MiddleCenter); h._clashLabel.resizeTextMinSize = 26; h._clashLabel.color = new Color(1f, 0.93f, 0.7f); { var cs = h._clashLabel.gameObject.AddComponent<UnityEngine.UI.Shadow>(); cs.effectColor = new Color(0f, 0f, 0f, 0.9f); cs.effectDistance = new Vector2(2f, -3f); }
            h._reinfPlate = Img(t, "ReinforcementLabelPlate", ArcaneUiSprites.Disc(), new Rect(ReinforcementLabelRect.x - 4f, ReinforcementLabelRect.y - 2f, ReinforcementLabelRect.width + 8f, ReinforcementLabelRect.height + 4f)); h._reinfPlate.enabled = true; h._reinfPlate.color = new Color(0.03f, 0.04f, 0.07f, 0.88f); h._reinfPlate.gameObject.SetActive(false);      // FR: a dark pill behind the label so it never reads over the bright plate edge
            h._reinfLabel = Txt(t, "ReinforcementLabel", ReinforcementLabelRect, 21, display, TextAnchor.MiddleCenter); h._reinfLabel.color = new Color(1f, 0.93f, 0.7f); h._reinfLabel.horizontalOverflow = HorizontalWrapMode.Overflow; h._reinfLabel.gameObject.SetActive(false);      // CR-308: the count lives in the ring of each reinforcement slot
                 h._reinfLabel.resizeTextForBestFit = false;
            h._enemyOrb = Img(t, "EnemyEnergyOrb", Resources.Load<Sprite>("UI/Battle4DV1/pieces/Energy_Orb") ?? Resources.Load<Sprite>(Pieces + "Orb_Energy_Ring"), EnemyOrb); h._enemyOrb.color = new Color(1f, 0.42f, 0.38f, 1f); h._enemyOrb.preserveAspect = true; h._enemyOrb.enabled = false;
            h._enemyDrain = Img(t, "EnemyEnergyDrain", ArcaneUiSprites.Disc(), new Rect(EnemyOrb.x + EnemyOrb.width * 0.08f, EnemyOrb.y + EnemyOrb.height * 0.08f, EnemyOrb.width * 0.84f, EnemyOrb.height * 0.84f)); h._enemyDrain.enabled = false;
            h._enemyDrain.type = Image.Type.Filled; h._enemyDrain.fillMethod = Image.FillMethod.Radial360; h._enemyDrain.fillOrigin = 2; h._enemyDrain.fillClockwise = false; h._enemyDrain.color = new Color(0.12f, 0.02f, 0.02f, 0.72f);
            h._enemyEnergyText = Txt(t, "EnemyEnergyText", new Rect(EnemyOrb.x, EnemyOrb.y + EnemyOrb.height * 0.3f, EnemyOrb.width, EnemyOrb.height * 0.4f), 26, display, TextAnchor.MiddleCenter); h._enemyEnergyText.enabled = false;
            h._enemyEnergyCaption = Txt(t, "EnemyEnergyCaption", new Rect(EnemyOrb.x - 8f, EnemyOrb.yMax + 2f, EnemyOrb.width + 16f, 26f), 18, display, TextAnchor.MiddleCenter); h._enemyEnergyCaption.text = StringTable.T("battlecombathud.enemy_energy", "RESOURCE"); h._enemyEnergyCaption.color = new Color(1f, 0.78f, 0.72f); h._enemyEnergyCaption.horizontalOverflow = HorizontalWrapMode.Overflow; h._enemyEnergyCaption.verticalOverflow = VerticalWrapMode.Overflow; h._enemyEnergyCaption.enabled = false;      // CR-1035: the red "0" under the enemy portrait is the enemy's energy
            h._enemyOrb.raycastTarget = true; h._enemyOrb.gameObject.AddComponent<HoldTip>().Source = () => StringTable.T("battlecombathud.enemy_energy_tip", "Enemy Resource");
            Image hit = Img(t, "EnergyHold", null, orb); h._hold = hit; hit.enabled = true; hit.color = new Color(0f, 0f, 0f, 0f); hit.raycastTarget = true;
            hit.gameObject.AddComponent<HoldTip>().Source = () => h._tip;
            return h;
        }

        /// <summary>P2428 (Battle V2): no Energy anywhere: the orb's drain cover and hit area, the enemy's orb and the legacy clash label are hidden (the V2 timeline carries the counter). False puts them back.</summary>
        public void SetV2Hidden(bool hidden)
        {
            _v2Hidden = hidden;
            if (_drain != null) _drain.gameObject.SetActive(!hidden);
            if (_hold != null) _hold.gameObject.SetActive(!hidden);
            if (_enemyOrb != null) _enemyOrb.gameObject.SetActive(!hidden);
            if (_enemyDrain != null) _enemyDrain.gameObject.SetActive(!hidden);
            if (_enemyEnergyText != null) _enemyEnergyText.gameObject.SetActive(!hidden);
            if (_enemyEnergyCaption != null) _enemyEnergyCaption.gameObject.SetActive(!hidden);
            if (_clashLabel != null) _clashLabel.gameObject.SetActive(!hidden);
        }
        private bool _v2Hidden;

        public void SetEnemyEnergy(int value, int max, bool show)
        {
            if (_v2Hidden) return;
            _enemyOrb.enabled = show && _enemyOrb.sprite != null; _enemyDrain.enabled = show; _enemyEnergyText.enabled = show; if (_enemyEnergyCaption != null) _enemyEnergyCaption.enabled = show;
            if (!show) return;
            _enemyDrain.fillAmount = max > 0 ? 1f - Mathf.Clamp01(value / (float)max) : 0f;
            _enemyEnergyText.text = value.ToString();
        }

        public void SetReinforcements(int count) { _reinfLabel.text = ReinforcementText(count); }

        /// <summary>CR-539: reinforcements are paid from RESOURCE (the engine's own rule), so the strip shows the Resource left, never Energy.</summary>
        public void SetReinforcementResource(int resource, bool show)
        {
            show = false;      // CR-620: the RESOURCE line is not part of the approved scene; the energy orb already shows the Resource while placing
            _reinfLabel.gameObject.SetActive(show); if (_reinfPlate != null) _reinfPlate.gameObject.SetActive(show);
            if (show) _reinfLabel.text = StringTable.F("battlecombathud.resource", "Resource {0}", Mathf.Max(0, resource));
        }

        /// <summary>P2433: under the V2 rules (the tutorial too) the orb's meter is the Resource (current of the cap), never Energy.</summary>
        public void SetResourceMeter(int resource, int cap)
        {
            _drain.fillAmount = cap > 0 ? 1f - Mathf.Clamp01(resource / (float)cap) : 0f;
            _tip = StringTable.F("battle.v2.resource", "RESOURCE {0} / {1}", Mathf.Max(0, resource), Mathf.Max(0, cap));
        }

        public void SetEnergy(int value, int max)
        {
            _drain.fillAmount = max > 0 ? 1f - Mathf.Clamp01(value / (float)max) : 0f;
            _tip = StringTable.F("battlecombathud.energy", "Resource {0} / {1}", value, max);
        }

        /// <summary>tick = clashes resolved so far (0 in formation): the pips light 1..4 toward clash 4, then toward clash 8; all out afterwards.</summary>
        public void SetClash(int tick, int max, bool windowOpen, bool inCombat = false)
        {
            _clashLabel.text = ClashText(tick, max);
            int toward = tick < 4 ? tick : tick < 8 ? tick - 4 : 0;
            for (int i = 0; i < 4; i++)
                _pips[i].color = windowOpen ? new Color(1f, 0.85f, 0.4f) : i < toward ? new Color(1f, 0.82f, 0.4f) : new Color(0.25f, 0.3f, 0.4f, 0.8f);
            int nextWindow = tick < 4 ? 4 : tick < 8 ? 8 : 0;
            _tip += windowOpen ? "\n" + StringTable.T("battlecombathud.nreinforcement_window_open", "Reinforcements ready") : nextWindow > 0 ? "\n" + StringTable.F("battlecombathud.nnext_reinforcement_window_clash", "Next reinforcement: Clash {0}", nextWindow) : "";
        }

        private static Rect Field(Rect r, float x0, float y0, float x1, float y1) => new Rect(r.x + r.width * x0, r.y + r.height * y0, r.width * (x1 - x0), r.height * (y1 - y0));

        private static Image Img(Transform parent, string name, Sprite sprite, Rect r)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            BattleArenaV3View.SetCanvasRect((RectTransform)go.transform, r);
            Image im = go.GetComponent<Image>(); im.sprite = sprite; im.raycastTarget = false; im.preserveAspect = false; im.enabled = sprite != null;
            return im;
        }

        private static Text Txt(Transform parent, string name, Rect r, int size, Font font, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            BattleArenaV3View.SetCanvasRect((RectTransform)go.transform, r);
            Text t = go.GetComponent<Text>(); t.font = font; t.fontSize = size; t.fontStyle = FontStyle.Bold; t.alignment = anchor; t.color = new Color(0.96f, 0.92f, 0.82f); t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = size; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }
    }
}
