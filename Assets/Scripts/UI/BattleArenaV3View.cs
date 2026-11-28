using System.Collections.Generic;
using MyriadOfDragons.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-87a: the STATIC layers of the BATTLE ARENA V3 screen, built procedurally from the approved kit (Assets/Resources/UI/BattleArenaV3): backdrop + stage floor, the per-row ATK / OVF chips and
    /// centre row labels, the Avatar rings + name plates + HP grooves, the 12-orb timeline, the spell-rail frame and the player's HAND rail (frame, header and 9 cell rects). Presentation only: it holds
    /// references and exposes setters; the live numbers come from GameBootstrap (BattleController state). Legacy uGUI, no scenes or prefabs.
    /// </summary>
    public sealed class BattleArenaV3View
    {
        public RectTransform Backdrop, Stage, HandRail, HandHeaderRect, SpellRail;
        public readonly Text[] PlayerAtk = new Text[3], PlayerOvf = new Text[3], EnemyAtk = new Text[3], EnemyOvf = new Text[3];
        public Text PlayerName, PlayerHp, EnemyName, EnemyHp, HandHeader, SkillActivationToast;
        public Image SkillActivationRing, SkillActivationBadge, SkillAshPips, ReinforcementBadge, LastStandFrame;
        public GrooveFill PlayerFill, EnemyFill;
        private Image[] _adaptiveClashMarkers; private Image _adaptiveThreeStarPip, _adaptiveTwoStarPip;
        public readonly List<RectTransform> HandCells = new List<RectTransform>();   // CR-95: ONE column, grows with the hand
        public GameObject HandChevron, HandTrack;
        public RectTransform HandContent; public ScrollRect HandScroll; private RectTransform _thumb;
        public readonly Image[] SpellIcons = new Image[6];
        public readonly Image[] SpellBadges = new Image[6];
        public readonly BattleGauge[,] AtkGauge = new BattleGauge[2, 3], OvfGauge = new BattleGauge[2, 3];
        public readonly Image[,] SpellPips = new Image[6, 5]; public readonly Image[] SpellSweep = new Image[6]; public readonly Image[] SpellRing = new Image[6];
        /// <summary>CR-313: the gem pips of spell i (its Energy cost), centred under its orb inside the slot.</summary>
        public void PlacePips(int i, int count)
        {
            Vector2 sc = BattleArenaV3Layout.SpellRect(i).center;      // CR-1988 (P2250): the socket centre through the accessor (today's SpellSocketCenter while no phone layout is set)
            for (int pi = 0; pi < 5; pi++) if (SpellPips[i, pi] != null) SetCanvasRect(SpellPips[i, pi].rectTransform, new Rect(sc.x + (pi - (count - 1) * 0.5f) * 13f - 5f, sc.y + 28f, 10f, 10f));
        }

        /// <summary>CR-87a / CR-1988 (P2260): the layers of spell socket i. Build makes the first four on today's column; the phone path makes sockets 4 and 5 lazily (<see cref="EnsureSpellSockets"/>), collapsed until placed.</summary>
        private void BuildSpellSocket(Transform parent, Font display, int i)
        {
                Vector2 sc = BattleArenaV3Layout.SpellSocketCenter(i); float half = BattleArenaV3Layout.SpellSocketRect(i).width * 0.5f;
                Image socketDisc = NewImage(parent, "SpellSocketPlate_" + i, ArcaneUiSprites.Disc(), BattleArenaV3Layout.SpellSocketRect(i)); socketDisc.color = new Color(1f, 1f, 1f, 0f); SpellPlates[i] = socketDisc;      // CR-538: borderless: the disc draws only as the armed glow
                float ic = Mathf.Min(BattleArenaV3Layout.SpellSocketRect(i).height - 16f, 84f); /* P2524: an 80 px spell icon in its 96 px socket (it was 56 px) */ Rect icr = new Rect(sc.x - ic * 0.5f, sc.y - 8f - ic * 0.5f, ic, ic);      // CR-313: the spell art sits INSIDE its slot, the gem pips below it
                SpellIcons[i] = NewImage(parent, "SpellSocketIcon_" + i, null, icr); SpellIcons[i].preserveAspect = true;
                SpellBadges[i] = NewImage(parent, "SpellSocketBadge_" + i, EmpireSpriteLoader.Load("UI/Battle3DV1/pieces/Plate_Diamond_Blank"), new Rect(sc.x - 26f, sc.y + half - 22f, 52f, 40f));      // the Energy cost on a gem badge
                SpellLabels[i] = NewText(parent, "SpellSocketCost_" + i, new Rect(sc.x - 20f, sc.y + half - 20f, 40f, 34f), 22, Color.white, display, TextAnchor.MiddleCenter); SpellLabels[i].enabled = false;      // CR-181: cost = gem pips, cooldown = a sweep; no numbers
                for (int pi = 0; pi < 5; pi++) { SpellPips[i, pi] = NewImage(parent, "SpellPip_" + i + "_" + pi, ArcaneUiSprites.Disc(), new Rect(sc.x - 20f + pi * 8.5f, sc.y + half - 8f, 7f, 7f)); SpellPips[i, pi].enabled = false; SpellPips[i, pi].color = new Color(0.45f, 0.85f, 1f); }
                SpellSweep[i] = NewImage(parent, "SpellSweep_" + i, ArcaneUiSprites.Disc(), icr); SpellSweep[i].type = Image.Type.Filled; SpellSweep[i].fillMethod = Image.FillMethod.Radial360; SpellSweep[i].fillOrigin = 2; SpellSweep[i].fillClockwise = false; SpellSweep[i].color = new Color(0f, 0f, 0f, 0.6f); SpellSweep[i].enabled = false;
                SpellRing[i] = NewImage(parent, "SpellCooldownRing_" + i, Resources.Load<Sprite>("UI/Battle3DV1/pieces/Ring_Cooldown") ?? CooldownRing(), new Rect(icr.x - 4f, icr.y - 4f, ic + 8f, ic + 8f)); SpellRing[i].type = Image.Type.Filled; SpellRing[i].fillMethod = Image.FillMethod.Radial360; SpellRing[i].fillOrigin = 2; SpellRing[i].fillClockwise = false; SpellRing[i].enabled = false;
                SpellPlus[i] = NewText(parent, "SpellSocketPlus_" + i, new Rect(sc.x - half, sc.y - half, half * 2f, half * 2f), 40, new Color(0.7f, 0.66f, 0.55f, 0.45f), display, TextAnchor.MiddleCenter);
                SpellPlus[i].text = "+"; SpellPlus[i].gameObject.SetActive(false); SpellLabels[i].text = string.Empty;
                    }

        /// <summary>Makes the socket layers up to n (at most 6) that do not exist yet.</summary>
        public void EnsureSpellSockets(Transform parent, Font display, int n)
        {
            for (int i = 0; i < Mathf.Min(n, SpellPlates.Length); i++) if (SpellPlates[i] == null) { BuildSpellSocket(parent, display, i); RePlaceSpellSockets(); }
        }

        /// <summary>
        /// CR-1988 (P2250): puts every spell socket layer (plate, icon, cost badge, cost label, gem pips, sweep, cooldown ring, plus sign) on the rect of <see cref="BattleArenaV3Layout.SpellRect"/>, with the same offsets Build uses.
        /// A socket whose rect is empty (the phone's fourth socket, or any socket in the placing layout) collapses to nothing. With no phone layout set this restores today's positions.
        /// </summary>
        public void RePlaceSpellSockets()
        {
            for (int i = 0; i < SpellPlates.Length; i++)
            {
                if (SpellPlates[i] == null) continue;
                Rect r = BattleArenaV3Layout.SpellRect(i); bool on = r.width > 0f;
                Vector2 sc = r.center; float half = r.width * 0.5f, ic = on ? Mathf.Max(0f, Mathf.Min(r.height - 24f, 64f)) : 0f;
                Rect icr = on ? new Rect(sc.x - ic * 0.5f, sc.y - 8f - ic * 0.5f, ic, ic) : default;
                if (on && BattleArenaV3Layout.Phone != null) { icr = BattleHudPlacing.CenteredIn(r, BattleHudPlacing.PhoneSpellIconArt); ic = icr.width; }      // CR-1988 (P2261): the spell icon is 92 x 115 centred in its 126 cell
                SetCanvasRect(SpellPlates[i].rectTransform, on ? r : default);
                SetCanvasRect(SpellIcons[i].rectTransform, icr);
                SetCanvasRect(SpellBadges[i].rectTransform, on ? new Rect(sc.x - 26f, sc.y + half - 22f, 52f, 40f) : default);
                SetCanvasRect(SpellLabels[i].rectTransform, on ? new Rect(sc.x - 20f, sc.y + half - 20f, 40f, 34f) : default);
                for (int pi = 0; pi < 5; pi++) if (SpellPips[i, pi] != null) SetCanvasRect(SpellPips[i, pi].rectTransform, on ? new Rect(sc.x - 20f + pi * 8.5f, sc.y + half - 8f, 7f, 7f) : default);
                SetCanvasRect(SpellSweep[i].rectTransform, icr);
                SetCanvasRect(SpellRing[i].rectTransform, on ? new Rect(icr.x - 4f, icr.y - 4f, ic + 8f, ic + 8f) : default);
                SetCanvasRect(SpellPlus[i].rectTransform, on ? new Rect(sc.x - half, sc.y - half, half * 2f, half * 2f) : default);
            }
        }
        private static Sprite _edgeShade;
        private static Sprite EdgeShadeSprite()
        {
            if (_edgeShade != null) return _edgeShade;
            var tex = new Texture2D(96, 54, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < 54; y++) for (int x = 0; x < 96; x++)
            {
                float dx = Mathf.Abs((x + 0.5f) / 96f * 2f - 1f), dy = Mathf.Abs((y + 0.5f) / 54f * 2f - 1f);
                float d = Mathf.Max(Mathf.Clamp01((dx - 0.5f) / 0.5f), Mathf.Clamp01((dy - 0.6f) / 0.4f)); d = d * d * (3f - 2f * d);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, d));
            }
            tex.Apply(); return _edgeShade = Sprite.Create(tex, new Rect(0, 0, 96, 54), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite _cdRing;
        private static Sprite CooldownRing()
        {
            if (_cdRing != null) return _cdRing;
            const int N = 128; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f, d = Mathf.Sqrt(dx * dx + dy * dy); tex.SetPixel(x, y, new Color(1f, 0.82f, 0.35f, Mathf.Clamp01(1f - Mathf.Abs(d - 0.93f) / 0.06f))); }
            tex.Apply(); return _cdRing = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        }
        public readonly Image[] Footprints = new Image[9]; public bool Armed; private Image _dropTile;
        private readonly Image[] _laneGlow = new Image[3];
        private readonly Image[] _recessGlow = new Image[18];
        private Transform _glowRoot;
        /// <summary>CR-359: every recess breathes: a soft blue (player) or red (enemy) glow behind its ring rises and falls over 3.2 s; steady under Reduced Motion.</summary>
        public void Breathe(float time)
        {
            if (_glowRoot == null) return;
            bool moving = MotionKit.Allowed;
            for (int i = 0; i < _recessGlow.Length; i++)
            {
                Image g = _recessGlow[i]; if (g == null) continue;
                float a = moving ? 0.05f + 0.20f * MotionKit.Wave(time + i * 0.37f, MotionKit.BreathPeriod) : 0.12f;
                Color c = g.color; c.a = a; g.color = c;
            }
        }
        private void OnMotionTime(float t) { if (_glowRoot == null) { MotionKit.TimeSet -= OnMotionTime; return; } Breathe(t); }
        public void SetLaneGlow(float alpha) { foreach (Image g in _laneGlow) if (g != null) { Color c = g.color; c.a = alpha; g.color = c; } }
        private readonly Image[] _enemyFoot = new Image[9]; private readonly Image[] _marks = new Image[18];
        private readonly Text[] _ringLabels = new Text[3];
        /// <summary>CR-310: the numeral in each reinforcement slot's count ring (copies of that card in the hand); null / 0 hides it.</summary>
        public void SetRingCounts(int[] counts)
        {
            if (_phoneHidden) counts = null;      // CR-1988 (P2253): no count rings on the phone
            for (int i = 0; i < 3; i++) if (_ringLabels[i] != null) { bool on = counts != null && i < counts.Length && counts[i] > 0; _ringLabels[i].gameObject.SetActive(on); if (on) _ringLabels[i].text = counts[i].ToString(); }
        }
        /// <summary>CR-515: the first-session tutorial's anchors of this screen (invisible rects over the hand tray, the player's rings, the lane legend, the energy orb and the clash counter), and the scopes that unregister them.</summary>
        public readonly List<GuidedTutorial.TutorialAnchorScope> TutorialScopes = new List<GuidedTutorial.TutorialAnchorScope>();
        public RectTransform TutorialHand, TutorialRings, TutorialLegend, TutorialEnergy, TutorialClash;
        /// <summary>CR-536: one anchor per player ring row (0 Front, 1 Middle, 2 Back), over the three painted rings of that row.</summary>
        public readonly RectTransform[] TutorialLaneRings = new RectTransform[3];
        /// <summary>CR-536: the round plate behind each of the four spell sockets (gold while its spell is armed and waiting for a target).</summary>
        /// <summary>CR-541: the two avatar rings (the cast sequence lunges / recoils the ring and its portrait).</summary>
        public RectTransform PlayerRingRt, EnemyRingRt;
        private Vector2 _playerLastStandRingPosition, _enemyLastStandRingPosition;
        private bool _lastStandPositionsCaptured;
        public readonly Image[] SpellPlates = new Image[6];
        public readonly List<RectTransform> TrayCells = new List<RectTransform>(); private GameObject _trayStack, _trayFrame, _laneLegend; private Text _trayCount;
        /// <summary>CR-308: a plinth recess is drawn only on an EMPTY slot (a unit stands on its own base; never a plinth stacked on a tile frame).</summary>
        public void SetOccupancy(bool[] player, bool[] enemy)
        {
            for (int i = 0; i < 9; i++)
            {
                bool pe = player == null || i >= player.Length || !player[i], ee = enemy == null || i >= enemy.Length || !enemy[i];
                // CR-311: the recess is painted into the floor and the ownership ring stays on an occupied slot too: nothing to hide
                _ = pe; _ = ee;
            }
        }
        private static RectTransform AnchorRect(Transform parent, string name, Rect r)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; SetCanvasRect(rt, r); return rt;
        }

        /// <summary>CR-515: invisible rects (no graphic, nothing to hit) where the first-session tutorial points: the hand tray, the player's nine rings, the energy orb, the clash counter; the lane legend gets a clear button over its three plates so a tap on it is reported. They are registered under the tutorial's anchor ids.</summary>
        private void BuildTutorialAnchors(Transform parent)
        {
            Rect hand = BattleArenaV3Layout.TrayCell(0), rings = BattleArenaV3Layout.PlayerPlinth(0, 0), legend = BattleLaneLegend.PlateRect(0);
            for (int i = 1; i < BattleArenaV3Layout.TrayCount; i++) { Rect c = BattleArenaV3Layout.TrayCell(i); hand = Rect.MinMaxRect(Mathf.Min(hand.xMin, c.xMin), Mathf.Min(hand.yMin, c.yMin), Mathf.Max(hand.xMax, c.xMax), Mathf.Max(hand.yMax, c.yMax)); }
            for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) { Rect p = BattleArenaV3Layout.PlinthEllipse(BattleArenaV3Layout.PlayerPlinth(r, c)); rings = Rect.MinMaxRect(Mathf.Min(rings.xMin, p.xMin), Mathf.Min(rings.yMin, p.yMin), Mathf.Max(rings.xMax, p.xMax), Mathf.Max(rings.yMax, p.yMax)); }
            for (int i = 1; i < 3; i++) { Rect c = BattleLaneLegend.PlateRect(i); legend = Rect.MinMaxRect(Mathf.Min(legend.xMin, c.xMin), Mathf.Min(legend.yMin, c.yMin), Mathf.Max(legend.xMax, c.xMax), Mathf.Max(legend.yMax, c.yMax)); }
            TutorialHand = AnchorRect(parent, "TutorialAnchor_Hand", hand);
            TutorialRings = AnchorRect(parent, "TutorialAnchor_Rings", rings);
            string[] laneIds = { GuidedTutorial.TutorialAnchorIds.FormationFrontRing, GuidedTutorial.TutorialAnchorIds.FormationMiddleRing, GuidedTutorial.TutorialAnchorIds.FormationBackRing };
            string[] laneNames = { "Front", "Middle", "Back" };
            for (int lr = 0; lr < 3; lr++)
            {
                Rect row = BattleArenaV3Layout.PlinthEllipse(BattleArenaV3Layout.PlayerPlinth(lr, 0));
                for (int lc = 1; lc < 3; lc++) { Rect q = BattleArenaV3Layout.PlinthEllipse(BattleArenaV3Layout.PlayerPlinth(lr, lc)); row = Rect.MinMaxRect(Mathf.Min(row.xMin, q.xMin), Mathf.Min(row.yMin, q.yMin), Mathf.Max(row.xMax, q.xMax), Mathf.Max(row.yMax, q.yMax)); }
                TutorialLaneRings[lr] = AnchorRect(parent, "TutorialAnchor_" + laneNames[lr] + "Ring", row);
                TutorialScopes.Add(new GuidedTutorial.TutorialAnchorScope().Bind(laneIds[lr], TutorialLaneRings[lr]));
            }
            TutorialEnergy = AnchorRect(parent, "TutorialAnchor_Energy", BattleArenaV3Layout.EnergyOrbSocket);
            TutorialClash = AnchorRect(parent, "TutorialAnchor_Clash", BattleCombatHud.ClashLabelRect);
            Transform legendParent = _laneLegend != null ? _laneLegend.transform : parent;      // under the legend root: it is hidden with it outside placing
            TutorialLegend = AnchorRect(legendParent, "TutorialAnchor_Legend", legend);
            var tap = TutorialLegend.gameObject.AddComponent<Image>(); tap.color = new Color(0f, 0f, 0f, 0f); tap.raycastTarget = true;
            TutorialLegend.gameObject.AddComponent<Button>().targetGraphic = tap;
            TutorialScopes.Add(GuidedTutorial.TutorialAdapters.BindFirstSessionFormation(TutorialHand, TutorialRings, TutorialLegend, null, null));
            TutorialScopes.Add(GuidedTutorial.TutorialAdapters.BindFirstSessionBattle(TutorialEnergy, null, TutorialClash));
        }

        /// <summary>CR-515: unregisters this screen's tutorial anchors (the screen is closing).</summary>
        public void DisposeTutorialAnchors() { foreach (GuidedTutorial.TutorialAnchorScope s in TutorialScopes) s.Dispose(); TutorialScopes.Clear(); }

        /// <summary>CR-308: Placing shows the hand tray (nine HandCard_Frame tiles); Combat collapses it to the card-stack icon with the count.</summary>
        public void SetTray(bool placing, int handCount)
        {
            foreach (RectTransform c in TrayCells) if (c != null) c.gameObject.SetActive(placing && !_phoneHidden);
            if (_trayFrame != null) _trayFrame.SetActive(placing && !_phoneHidden);
            if (_phoneHidden)
            {      // CR-1988 (P2253): the phone hand row exists while placing; the reinforcement cells are shown by GameBootstrap only while a window is open
                if (PhoneHandViewport != null) PhoneHandViewport.gameObject.SetActive(placing && handCount > 0);
                foreach (RectTransform c in PhoneReinforceCells) if (c != null && placing) c.gameObject.SetActive(false);
            }
            if (TutorialHand != null) TutorialHand.gameObject.SetActive(placing);      // CR-515: the tutorial's hand and rings anchors exist only while placing
            if (TutorialRings != null) TutorialRings.gameObject.SetActive(placing);
            foreach (RectTransform lane in TutorialLaneRings) if (lane != null) lane.gameObject.SetActive(placing);
            if (_laneLegend != null) _laneLegend.SetActive(placing);      // CR-470: hidden in combat      // CR-463: the frame follows the tray
            if (_trayStack != null) { _trayStack.SetActive(false); if (_trayCount != null) { _trayCount.text = handCount.ToString(); _trayCount.gameObject.SetActive(false); } }      // CR-620: no collapsed card stack on the arena (the approved scene has none)
        }
        /// <summary>CR-307: the gold drop-target tile on the player's slot (row 0 Front .. 2, column 0..2); row below 0 hides it.</summary>
        public void SetDropTarget(int row, int col)
        {
            if (_dropTile == null) return;
            bool on = row >= 0 && row < 3 && col >= 0 && col < 3; _dropTile.gameObject.SetActive(on);
            if (on) { Rect el = BattleArenaV3Layout.PlinthEllipse(BattleArenaV3Layout.PlayerLanePlinth(row, col)); SetCanvasRect(_dropTile.rectTransform, new Rect(el.x - 6f, el.y - 6f, el.width + 12f, el.height + 12f)); }
        }
        public string PlayerHpTip = string.Empty, EnemyHpTip = string.Empty;
        public readonly Text[] SpellLabels = new Text[6], SpellPlus = new Text[6];
        private Image[] _orbs; private Image _marker, _railGlow;
        private Sprite _orbEmpty, _orbLit, _orbWhite;
        private int[] _clashOutcome = new int[12];      // +1 the player won the clash, -1 lost, 0 even / not yet

        /// <summary>The painted slot frame as a 9-slice with the centre NOT drawn (the kit's stepped inner edges stay hidden): blue = player, red = enemy.</summary>
        public static void ApplySlotFrame(Image img, bool enemy)
        {
            Sprite s = Load(enemy ? "BA_SlotFrame_Red_Portrait3x4" : "BA_SlotFrame_Blue_Portrait3x4");
            img.sprite = s; img.enabled = s != null;
            img.type = Image.Type.Sliced; img.fillCenter = false; img.pixelsPerUnitMultiplier = 2.6f; img.color = Color.white;
        }

        /// <summary>The value field of a Chip_Attack / Chip_Star piece (the part right of its icon).</summary>
        private static Rect ChipValueRect(Rect chip) => chip.width < chip.height * 1.3f ? new Rect(chip.x + chip.width * 0.2f, chip.y + chip.height * 0.2f, chip.width * 0.6f, chip.height * 0.6f) : new Rect(chip.x + chip.width * 0.38f, chip.y + chip.height * 0.1f, chip.width * 0.5f, chip.height * 0.8f);      // a round gem chip centres its value; a plate chip puts it right of the icon

        // ---- CR-287 B: the backdrop follows the stage's LOCATION (the same art the Story uses), darkened in code, with a deterministic pan and zoom per stage
        private Sprite _defaultBackdrop; private GameObject _stageShade;

        /// <summary>The Story location art of a campaign stage id ("c-n"), or null for no art (the dark arena stays). Chapter 1: stages 1-2 the volcanic path, 3-4 the stronghold gate, the rest the orc volcanic path; chapter 2 the Ashes of Boiotia; later chapters have no art yet.</summary>
        /// <summary>The chapter number of a campaign stage id ("c-n"), 0 when it has none.</summary>
        public static int ChapterOfStage(string stageId)
        {
            if (string.IsNullOrEmpty(stageId)) return 0;
            string[] p = stageId.Split('-'); return p.Length == 2 && int.TryParse(p[0], out int ch) ? ch : 0;
        }

        private static readonly string[] ChapterLocations =
        {
            "CelestialGate", "AshfallWatchpost", "OlympusAshenGate", "VolcanoBridge", "EmberThreshingFloor", "BoiotiasEmberSpine", "ShipwreckBeach", "WindwardBastion", "BoiotiasSeaWall", "SnowPass", "SkylineWatchpost", "BoiotiasSummitStand",
            "InnerGate", "CinderlitAmphitheater", "GodsreachSanctum", "StormCastle", "ApollosBrokenCourt", "ApollosStormworks", "AegisOuterCourt", "AthenasWarHall", "CitadelHeart", "ThroneHall", "ThronewardCauseway", "ThroneDais",
            "StormpriceCauseway", "ThePriceCourt", "TheReckoningDais", "HostwardMarch", "TheHostCourt", "TheHostDais", "OlympianOutriderPost", "TheAnswerCourt", "TheJudgmentDais", "PantheonRuinMarch", "ThePantheonCourt", "TheFallenDais",
            "GodlessCauseway", "TheGodlessCourt", "TheGodlessDais", "HollowCrownMarch", "TheHollowCourt", "TheHollowDais", "AshenBannerMarch", "TheAshenCourt", "TheAshenDais", "SilentThroneMarch", "SilentCourt", "TheSilentDais"
        };

        public static string LocationArtFor(string stageId)
        {
            if (string.IsNullOrEmpty(stageId)) return null;
            string[] p = stageId.Split('-'); if (p.Length != 2 || !int.TryParse(p[0], out int ch) || !int.TryParse(p[1], out int n)) return null;
            if (ch == 1) return n <= 2 ? "UI/StoryBackdrops/Chapter1_VolcanicPath_1920x1080" : n <= 4 ? "UI/StoryBackdrops/UX37_CH1_Stage2_StrongholdGate_1920x1080" : "UI/StoryBackdrops/UX37_CH1_Stage1_OrcVolcanicPath_1920x1080";
            if (ch == 2) return "UI/StoryBackdrops/UX37_CH2_AshesOfBoiotia_1920x1080";
            if (ch >= 3 && ch <= 18) return "UI/StoryBackdrops/Story_CH" + ch.ToString("00") + "_L" + (n <= 10 ? 1 : n <= 20 ? 2 : 3) + "_" + ChapterLocations[(ch - 3) * 3 + (n <= 10 ? 0 : n <= 20 ? 1 : 2)] + "_1920x1080";      // CR-308
            if (ch >= 3 && ch <= 10)      // CR-291: Story_CHxx_L1..L3 by stage group (1-10, 11-20, 21-30)
            {
                int loc = n <= 10 ? 1 : n <= 20 ? 2 : 3; string prefix = "Story_CH" + ch.ToString("00") + "_L" + loc + "_";
                foreach (string f in StoryChapterFiles) if (f.Contains("/" + prefix)) return f;
            }
            return null;
        }

        private static readonly string[] StoryChapterFiles =
        {
            "UI/StoryBackdrops/Story_CH03_L1_CelestialGate_1920x1080",
            "UI/StoryBackdrops/Story_CH03_L2_AshfallWatchpost_1920x1080",
            "UI/StoryBackdrops/Story_CH03_L3_OlympusAshenGate_1920x1080",
            "UI/StoryBackdrops/Story_CH04_L1_VolcanoBridge_1920x1080",
            "UI/StoryBackdrops/Story_CH04_L2_EmberThreshingFloor_1920x1080",
            "UI/StoryBackdrops/Story_CH04_L3_BoiotiasEmberSpine_1920x1080",
            "UI/StoryBackdrops/Story_CH05_L1_ShipwreckBeach_1920x1080",
            "UI/StoryBackdrops/Story_CH05_L2_WindwardBastion_1920x1080",
            "UI/StoryBackdrops/Story_CH05_L3_BoiotiasSeaWall_1920x1080",
            "UI/StoryBackdrops/Story_CH06_L1_SnowPass_1920x1080",
            "UI/StoryBackdrops/Story_CH06_L2_SkylineWatchpost_1920x1080",
            "UI/StoryBackdrops/Story_CH06_L3_BoiotiasSummitStand_1920x1080",
            "UI/StoryBackdrops/Story_CH07_L1_InnerGate_1920x1080",
            "UI/StoryBackdrops/Story_CH07_L2_CinderlitAmphitheater_1920x1080",
            "UI/StoryBackdrops/Story_CH07_L3_GodsreachSanctum_1920x1080",
            "UI/StoryBackdrops/Story_CH08_L1_StormCastle_1920x1080",
            "UI/StoryBackdrops/Story_CH08_L2_ApollosBrokenCourt_1920x1080",
            "UI/StoryBackdrops/Story_CH08_L3_ApollosStormworks_1920x1080",
            "UI/StoryBackdrops/Story_CH09_L1_AegisOuterCourt_1920x1080",
            "UI/StoryBackdrops/Story_CH09_L2_AthenasWarHall_1920x1080",
            "UI/StoryBackdrops/Story_CH09_L3_CitadelHeart_1920x1080",
            "UI/StoryBackdrops/Story_CH10_L1_ThroneHall_1920x1080",
            "UI/StoryBackdrops/Story_CH10_L2_ThronewardCauseway_1920x1080",
            "UI/StoryBackdrops/Story_CH10_L3_ThroneDais_1920x1080"
        };

        /// <summary>Deterministic per-stage view of the art: zoom 1.10..1.28 and a pan inside the overscan, from a hash of the stage id.</summary>
        public static void StageView(string stageId, out float zoom, out float panX, out float panY)
        {
            uint h = 2166136261u; foreach (char c in stageId ?? string.Empty) h = (h ^ c) * 16777619u;
            zoom = 1.10f + (h % 19u) / 100f; panX = ((h >> 8) % 201u - 100f) / 100f; panY = ((h >> 16) % 201u - 100f) / 100f;
        }

        /// <summary>Swaps the backdrop for a campaign stage (null or no art: back to the dark arena). A dark overlay and a vignette keep the lanes, cards and HP bars readable.</summary>
        public void ApplyStageBackdrop(string stageId)
        {
            if (Backdrop == null) return;
            Image bg = Backdrop.GetComponent<Image>(); if (bg == null) return;
            if (_defaultBackdrop == null) _defaultBackdrop = bg.sprite;
            if (_stageShade != null) { if (Application.isPlaying) Object.Destroy(_stageShade); else Object.DestroyImmediate(_stageShade); _stageShade = null; }
            string path = LocationArtFor(stageId); Sprite art = path != null ? Resources.Load<Sprite>(path) : null;
            Sprite use = art != null ? art : _defaultBackdrop; if (use == null) return;
            bg.sprite = use;
            float bw = use.rect.width, bh = use.rect.height, cover = Mathf.Max(1920f / bw, 1080f / bh);
            float zoom = 1f, px = 0f, py = 0f; if (art != null) StageView(stageId, out zoom, out px, out py);
            Backdrop.sizeDelta = new Vector2(bw * cover * zoom, bh * cover * zoom);
            Backdrop.anchoredPosition = new Vector2(px * (zoom - 1f) * 0.5f * bw * cover, py * (zoom - 1f) * 0.5f * bh * cover);
            _stageShade = new GameObject("StageShade", typeof(RectTransform)); _stageShade.transform.SetParent(Backdrop.parent, false);
            _stageShade.transform.SetSiblingIndex(art == null && Stage != null && Stage.parent == Backdrop.parent ? Stage.GetSiblingIndex() + 1 : Backdrop.GetSiblingIndex() + 1);      // P2651: the default arena's blocky edges are in the stage layer: its edge shade stands just above the stage
            var sr = (RectTransform)_stageShade.transform; sr.anchorMin = Vector2.zero; sr.anchorMax = Vector2.one; sr.offsetMin = sr.offsetMax = Vector2.zero;
            if (art != null)      // P2651: the default arena has no flat darkening (its centre is the lit stage floor), only the edge vignettes below
            {
                Image flat = new GameObject("Dark", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); flat.transform.SetParent(sr, false); flat.color = new Color(0.02f, 0.03f, 0.05f, 0.62f); flat.raycastTarget = false;
                var fr = (RectTransform)flat.transform; fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = fr.offsetMax = Vector2.zero;
            }
            Image vig = new GameObject("Vignette", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); vig.transform.SetParent(sr, false); vig.sprite = VignetteSprite(); vig.color = Color.white; vig.raycastTarget = false;
            var vr = (RectTransform)vig.transform; vr.anchorMin = Vector2.zero; vr.anchorMax = Vector2.one; vr.offsetMin = vr.offsetMax = Vector2.zero;
            if (art == null)      // P2651: the default arena art is low resolution at its left, right and bottom edges (blocky pixels, owner_battle_combat_1920): a second, stronger vignette and dark edge bands cover them
            {
                Image vig2 = new GameObject("VignetteEdge", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); vig2.transform.SetParent(sr, false); vig2.sprite = VignetteSprite(); vig2.color = Color.white; vig2.raycastTarget = false;
                var v2 = (RectTransform)vig2.transform; v2.anchorMin = Vector2.zero; v2.anchorMax = Vector2.one; v2.offsetMin = v2.offsetMax = Vector2.zero;
                float[] stepW = { 90f, 150f, 210f }, stepA = { 0.5f, 0.3f, 0.16f };      // three overlapping bands per edge: a stepped fade (strong at the screen edge), not one hard bar
                for (int st = 0; st < 3; st++)
                    foreach (var band in new[] { new Rect(0f, 0f, stepW[st], 1080f), new Rect(1920f - stepW[st], 0f, stepW[st], 1080f), new Rect(0f, 1080f - stepW[st], 1920f, stepW[st]) })
                    {
                        Image b = new GameObject("EdgeBand", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); b.transform.SetParent(sr, false); b.color = new Color(0.02f, 0.025f, 0.04f, stepA[st]); b.raycastTarget = false;
                        var br2 = (RectTransform)b.transform; br2.anchorMin = new Vector2(band.xMin / 1920f, 1f - band.yMax / 1080f); br2.anchorMax = new Vector2(band.xMax / 1920f, 1f - band.yMin / 1080f); br2.offsetMin = br2.offsetMax = Vector2.zero;
                    }
            }
        }

        private static Sprite _vignette;
        private static Sprite VignetteSprite()
        {
            if (_vignette != null) return _vignette;
            const int N = 64; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false); tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f; float d = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - 0.55f) / 0.9f); tex.SetPixel(x, y, new Color(0f, 0f, 0f, d * d * 0.8f)); }
            tex.Apply(); return _vignette = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite Load(string name) => Resources.Load<Sprite>(BattleArenaV3Layout.ResourceRoot + name);

        public static void SetCanvasRect(RectTransform rt, Rect r)
        {
            rt.anchorMin = new Vector2(r.xMin / 1920f, 1f - r.yMax / 1080f);
            rt.anchorMax = new Vector2(r.xMax / 1920f, 1f - r.yMin / 1080f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static Sprite _ownerP, _ownerE, _goldRing;
        /// <summary>CR-583: the player's plinth ring exactly as the battle draws it, for the Formation board.</summary>
        public static Sprite PlayerRingForFormation() => OwnerRing(false);
        /// <summary>CR-311: the ownership ring around a painted recess (170 x 126), in code: blue = a SOLID ring with a square pip, red = a DASHED ring with a diamond notch on top and a triangle pip.</summary>
        private static Sprite OwnerRing(bool enemy)
        {
            if (enemy ? _ownerE != null : _ownerP != null) return enemy ? _ownerE : _ownerP;
            const int W = 340, H = 252; var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color c0 = enemy ? new Color(1f, 0.32f, 0.28f) : new Color(0.4f, 0.7f, 1f);
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float px = x + 0.5f - W * 0.5f, py = y + 0.5f - H * 0.5f, dx = px / (W * 0.5f), dy = py / (H * 0.5f), d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.965f) / 0.022f);
                if (enemy) { float ang = Mathf.Atan2(dy, dx) + Mathf.PI; if (Mathf.FloorToInt(ang / (Mathf.PI * 2f) * 28f) % 2 == 0) a = 0f; }
                float glow = Mathf.Clamp01(1f - Mathf.Abs(d - 0.985f) / 0.07f) * 0.25f; if (a < glow) a = glow;
                bool pip = enemy ? (Mathf.Abs(px) + Mathf.Abs(py - 119f) * 1.3f < 13f) || (px > 150f && px < 172f && Mathf.Abs(py) < (172f - px) * 0.55f)
                                 : Mathf.Abs(px + 160f) < 8f && Mathf.Abs(py) < 8f;
                tex.SetPixel(x, y, new Color(c0.r, c0.g, c0.b, pip ? 1f : a));
            }
            tex.Apply(); Sprite sp = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
            if (enemy) _ownerE = sp; else _ownerP = sp; return sp;
        }

        /// <summary>CR-311: the gold drop-target highlight, an ellipse ring with a soft fill and a down arrow, drawn in code on the recess (170 x 126).</summary>
        private static Sprite GoldRing()
        {
            if (_goldRing != null) return _goldRing;
            const int W = 340, H = 252; var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float px = x + 0.5f - W * 0.5f, py = y + 0.5f - H * 0.5f, dx = px / (W * 0.5f), dy = py / (H * 0.5f), d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.95f) / 0.05f); if (d < 0.95f) a = Mathf.Max(a, 0.16f);
                float glow = Mathf.Clamp01(1f - Mathf.Abs(d - 1f) / 0.12f) * 0.45f; a = Mathf.Max(a, glow);
                bool arrow = (Mathf.Abs(px) < 9f && py > 20f && py < 80f) || (py > -14f && py <= 20f && Mathf.Abs(px) < (py + 14f) * 0.9f + 1f && py < 20f);
                tex.SetPixel(x, y, arrow ? new Color(1f, 0.9f, 0.5f, 1f) : new Color(1f, 0.82f, 0.3f, a));
            }
            tex.Apply(); return _goldRing = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        }

        private static readonly Sprite[] _plinths = new Sprite[2];
        /// <summary>CR-301: a round plinth recess (dark inside, soft rim) with a blue (player) or red (enemy) ring, generated once.</summary>
        private static Sprite PlinthSprite(bool enemy)
        {
            // CR-304/307: the ownership MARKS only (the ring is in the Plinth piece): player = a square corner pip; enemy = a diamond notch on top + a triangle pip at the right end
            int k = enemy ? 1 : 0; if (_plinths[k] != null) return _plinths[k];
            const int W = 128, H = 64; var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color ring = enemy ? new Color(1f, 0.35f, 0.3f) : new Color(0.45f, 0.72f, 1f);
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float px = x - W * 0.5f, py = y - H * 0.5f; bool pip;
                if (!enemy) pip = Mathf.Abs(px + 54f) < 9f && Mathf.Abs(py - 2f) < 9f;
                else pip = (Mathf.Abs(px) + Mathf.Abs(py - 27f) * 1.4f < 14f) || (px > 42f && px < 62f && Mathf.Abs(py) < (62f - px) * 0.6f);
                tex.SetPixel(x, y, pip ? new Color(ring.r, ring.g, ring.b, 1f) : Color.clear);
            }
            tex.Apply(); return _plinths[k] = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite _capShield, _capBlade, _iconUndo, _iconCheck;
        /// <summary>CR-304: HP bar end caps: the player's has a shield notch (a V cut in a squared end), the enemy's a blade point.</summary>
        public static Sprite HpCap(bool enemy)
        {
            if (enemy ? _capBlade != null : _capShield != null) return enemy ? _capBlade : _capShield;
            const int N = 32; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N, v = Mathf.Abs((y + 0.5f) / N * 2f - 1f); bool on;
                if (enemy) on = v < (1f - u);
                else on = u < 0.9f && !(u > 0.55f && v < (u - 0.55f) * 1.4f);
                tex.SetPixel(x, y, on ? Color.white : Color.clear);
            }
            tex.Apply(); Sprite sp = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
            if (enemy) _capBlade = sp; else _capShield = sp; return sp;
        }

        /// <summary>CR-304: icon glyphs drawn in code (no text): a return arrow (UNDO) and a check mark (CONFIRM).</summary>
        public static Sprite Glyph(bool check)
        {
            if (check ? _iconCheck != null : _iconUndo != null) return check ? _iconCheck : _iconUndo;
            const int N = 64; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float px = x + 0.5f, py = y + 0.5f; float a = 0f;
                if (check) a = Mathf.Max(SegA(px, py, 12, 34, 26, 18, 4.5f), SegA(px, py, 26, 18, 54, 50, 4.5f));
                else
                {
                    float dx = px - 34f, dy = py - 30f, d = Mathf.Sqrt(dx * dx + dy * dy), ang = Mathf.Atan2(dy, dx);
                    if (Mathf.Abs(d - 18f) < 4f && (ang > -2.2f && ang < 1.9f)) a = 1f;
                    a = Mathf.Max(a, SegA(px, py, 14, 34, 22, 46, 4.5f), SegA(px, py, 14, 34, 28, 30, 4.5f));
                }
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply(); Sprite sp = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
            if (check) _iconCheck = sp; else _iconUndo = sp; return sp;
        }
        private static float SegA(float px, float py, float ax, float ay, float bx, float by, float r)
        {
            float vx = bx - ax, vy = by - ay, t = Mathf.Clamp01(((px - ax) * vx + (py - ay) * vy) / (vx * vx + vy * vy)); float cx = ax + vx * t - px, cy = ay + vy * t - py;
            return Mathf.Clamp01(r + 0.5f - Mathf.Sqrt(cx * cx + cy * cy));
        }

        private static Image NewImage(Transform parent, string name, Sprite sprite, Rect r, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            SetCanvasRect((RectTransform)go.transform, r);
            Image im = go.GetComponent<Image>();
            im.sprite = sprite; im.raycastTarget = raycast; im.preserveAspect = false; im.enabled = sprite != null;
            return im;
        }

        private static Text NewText(Transform parent, string name, Rect r, int size, Color color, Font font, TextAnchor anchor, bool bold = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            SetCanvasRect((RectTransform)go.transform, r);
            Text t = go.GetComponent<Text>();
            t.font = font; t.fontSize = size; t.color = color; t.alignment = anchor; t.raycastTarget = false;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            var ol = go.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.9f); ol.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        /// <summary>Builds the whole static arena under <paramref name="parent"/> (the battle presentation root). The first two children are the backdrop and the stage floor, so everything else draws over them.</summary>
        /// <summary>CR-90: a continuous cobblestone PLATFORM generated once (jittered-grid Voronoi cells with darker mortar, a worn rim, edges feathered into the backdrop). The kit's BA_StageFloor turned out to be a
        /// crop of the scenery, not a floor, so it is not used; this stands in until a painted floor is delivered.</summary>
        private static Rect AvatarField(Rect piece, float x0, float y0, float x1, float y1) => new Rect(piece.x + x0 * piece.width, piece.y + y0 * piece.height, (x1 - x0) * piece.width, (y1 - y0) * piece.height);

        private static Sprite StonePlatform()
        {
            const int w = 740, h = 356, cell = 26;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            int gx = w / cell + 3, gy = h / cell + 3;
            var pts = new Vector2[gx, gy]; var tone = new float[gx, gy];
            var rng = new System.Random(4242);
            for (int j = 0; j < gy; j++)
                for (int i = 0; i < gx; i++) { pts[i, j] = new Vector2((i - 1 + 0.15f + 0.7f * (float)rng.NextDouble()) * cell, (j - 1 + 0.15f + 0.7f * (float)rng.NextDouble()) * cell); tone[i, j] = (float)rng.NextDouble(); }
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int ci = x / cell + 1, cj = y / cell + 1;
                    float d1 = 1e9f, d2 = 1e9f; int bi = ci, bj = cj;
                    for (int dj = -1; dj <= 1; dj++)
                        for (int di = -1; di <= 1; di++)
                        {
                            Vector2 p = pts[ci + di, cj + dj];
                            float d = (p.x - x) * (p.x - x) + (p.y - y) * (p.y - y);
                            if (d < d1) { d2 = d1; d1 = d; bi = ci + di; bj = cj + dj; } else if (d < d2) d2 = d;
                        }
                    float edge = Mathf.Sqrt(d2) - Mathf.Sqrt(d1);              // small near a cell border
                    float mortar = Mathf.Clamp01(edge / 3.2f);
                    float t0 = tone[bi, bj];
                    float lum = Mathf.Lerp(0.34f, 0.50f, t0) * Mathf.Lerp(0.55f, 1f, mortar);
                    // worn rim: darker toward the platform edge, alpha feathered into the backdrop
                    float ex = Mathf.Min(x, w - 1 - x) / 96f, ey = Mathf.Min(y, h - 1 - y) / 80f; // CR-91: a wide, soft fade into the backdrop (no visible rectangle)
                    float e = Mathf.Clamp01(Mathf.Min(ex, ey));
                    float a = Mathf.SmoothStep(0f, 1f, e) * 0.9f;
                    float rim = 1f;
                    px[y * w + x] = new Color(lum * 1.05f * rim, lum * 0.97f * rim, lum * 0.88f * rim, a);
                }
            tex.SetPixels(px); tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static void AddPortrait(Transform parent, string name, Sprite portrait, Rect ring)
        {
            if (portrait == null) return;
            // a disc mask centred in the ring (the painted ring's hole is about 62% of its size): the portrait fills it, the ring draws above
            float inner = ring.width * 0.64f;
            Rect r = new Rect(ring.center.x - inner * 0.5f, ring.center.y - inner * 0.5f, inner, inner);
            var maskGo = new GameObject(name + "Mask", typeof(RectTransform), typeof(Image), typeof(Mask));
            maskGo.transform.SetParent(parent, false);
            SetCanvasRect((RectTransform)maskGo.transform, r);
            Image mi = maskGo.GetComponent<Image>(); mi.sprite = ArcaneUiSprites.Disc(); mi.raycastTarget = false;
            maskGo.GetComponent<Mask>().showMaskGraphic = false;
            var pg = new GameObject(name, typeof(RectTransform), typeof(Image));
            pg.transform.SetParent(maskGo.transform, false);
            // CR-90: the portrait art carries a baked name label along its bottom edge ("DEMON QUEEN" read as "EMON QUEE" through the ring): shift the picture up so that strip falls below the circle
            var pr = (RectTransform)pg.transform; pr.anchorMin = new Vector2(-0.1f, -0.2f); pr.anchorMax = new Vector2(1.1f, 1.0f); pr.offsetMin = pr.offsetMax = Vector2.zero;
            Image pi = pg.GetComponent<Image>(); pi.sprite = portrait; pi.preserveAspect = true; pi.raycastTarget = false;
        }

        /// <summary>CR-629: the ring rect that centres AddPortrait on a Battle4DV1 avatar plate's own socket (the portrait mask is 0.64 of the ring rect, so the rect is the socket window / 0.64).</summary>
        private static Rect SocketRing(Rect plate, string plateName)
        {
            PlateField f = PlateTextField.Load(plateName, "avatar_socket", "UI/plate_text_fields_battle4dv1");
            float cx = plate.x + (f.x0 + f.x1) * 0.5f * plate.width, cy = plate.y + (f.y0 + f.y1) * 0.5f * plate.height;
            float size = Mathf.Max((f.x1 - f.x0) * plate.width, (f.y1 - f.y0) * plate.height) / 0.64f;
            return new Rect(cx - size * 0.5f, cy - size * 0.5f, size, size);
        }

        public static BattleArenaV3View Build(RectTransform parent, Font font, Font displayFont, Sprite playerPortrait = null, Sprite enemyPortrait = null)
        {
            var v = new BattleArenaV3View();
            Font display = displayFont != null ? displayFont : font;

            // (1) backdrop: full-bleed, scaled to COVER 1920x1080 keeping its 1672x941 aspect (no stretch), centred; the stage floor under both sides
            Sprite back = EmpireSpriteLoader.Load("UI/Battle3DV1/pieces/Backdrop_Arena_Dark_NoGrid") ?? Resources.Load<Sprite>("UI/BattleKit/Battle_Backdrop_Clean_1920x1080") ?? Load("BA_Backdrop");      // CR-179: the dark arena without a painted grid (1672x941, covered up to 1920x1080 = x1.148)      // CR-175.1c: the dark arena (APPROVED_ART/BATTLE/05_BattleBackground_Clean, 1920x1080)
            var bgGo = new GameObject("ArenaBackdrop", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(parent, false);
            var br = (RectTransform)bgGo.transform;
            br.anchorMin = br.anchorMax = br.pivot = new Vector2(0.5f, 0.5f);
            float bw = back != null ? back.rect.width : 1672f, bh = back != null ? back.rect.height : 941f;
            float cover = Mathf.Max(1920f / bw, 1080f / bh);
            br.sizeDelta = new Vector2(bw * cover, bh * cover);
            Image bgImg = bgGo.GetComponent<Image>(); bgImg.sprite = back; bgImg.raycastTarget = false; bgImg.preserveAspect = false; bgImg.enabled = back != null;
            v.Backdrop = br;
            // CR-311: the UX-260 arena floor (the recesses are painted): the chapter backdrop behind, this plate on top; rings, drop target and lane glow are code
            bool paintedPlate = BattlePlateSlots.PaintedPlateLoaded;      // CR-536: the clean plate (FINAL_BATTLE_PLATE_CLEAN, 3 x 3 painted rings per side) is the floor; it is full-bleed and carries its own sky and arena
            Image floorImg = BattlePlateSlots.AddFloor(parent, "ArenaStageFloor", (rt, fr0) => SetCanvasRect(rt, fr0)); v.Stage = floorImg.rectTransform;      // CR-615: the one shared floor (plate rect, feathered edge, MISSING ART when Plate_Final is absent), the same call the Formation makes
            Image shade = NewImage(parent, "BoardShade", EdgeShadeSprite(), new Rect(0f, 0f, 1920f, 1080f)); shade.color = new Color(0f, 0f, 0f, 0f); shade.raycastTarget = false;      // CR-364: the heavy marble frame outside the board recedes (about 40 percent darker toward the edges)
            for (int gr = 0; gr < 3; gr++)
            {
                v._laneGlow[gr] = NewImage(parent, "LaneGlow_" + gr, CombatFx.Glow(), new Rect(330f, BattleArenaV3Layout.RowY(gr) - 100f, 1260f, 200f)); v._laneGlow[gr].enabled = true; v._laneGlow[gr].color = new Color(1f, 0.82f, 0.35f, 0f);
            }
            for (int fr = 0; fr < 3; fr++)
                for (int fc = 0; fc < 3; fc++)
                    foreach (bool en in new[] { false, true })
                    {
                        Rect cell = en ? BattleArenaV3Layout.EnemyPlinth(fr, fc) : BattleArenaV3Layout.PlayerPlinth(fr, fc);
                        Rect pe = BattleArenaV3Layout.PlinthEllipse(cell);
                        Image gl = NewImage(parent, (en ? "EnemyGlow_" : "PlayerGlow_") + fr + fc, CombatFx.Glow(), new Rect(pe.center.x - pe.width * 0.8f, pe.center.y - pe.height * 0.9f, pe.width * 1.6f, pe.height * 1.8f)); gl.color = en ? new Color(1f, 0.35f, 0.3f, 0.12f) : new Color(0.35f, 0.62f, 1f, 0.12f); v._recessGlow[(en ? 9 : 0) + fr * 3 + fc] = gl;      // CR-359
                        Image fp = NewImage(parent, (en ? "EnemyRing_" : "PlayerRing_") + fr + fc, OwnerRing(en), pe); fp.color = Color.white;
                        if (paintedPlate) { gl.enabled = false; fp.enabled = false; }      // CR-536: the plate paints the rings; the code rings and recess glows stay as objects (their pulse code is unchanged) but draw nothing
                        if (!en) v.Footprints[fr * 3 + fc] = fp; else v._enemyFoot[fr * 3 + fc] = fp;
                    }
            v._dropTile = NewImage(parent, "DropTargetRing", GoldRing(), new Rect(0f, 0f, 10f, 10f)); v._dropTile.gameObject.SetActive(false);
            parent.gameObject.AddComponent<FootprintPulse>().View = v;
            BattleArenaV3Layout.LogBattleAlign();      // CR-608
            v._glowRoot = parent; MotionKit.TimeSet += v.OnMotionTime; v.Breathe(MotionKit.CurrentTime);

            // (3) chips + centre row labels
            Sprite atkChip = EmpireSpriteLoader.Load("UI/Battle3DV1/pieces/Chip_Attack") ?? Load("BA_Chip_ATK_Blue"), ovfChip = EmpireSpriteLoader.Load("UI/Battle3DV1/pieces/Chip_Overflow_Red") ?? EmpireSpriteLoader.Load("UI/Battle3DV1/pieces/Chip_Star") ?? Load("BA_Chip_OVF_Red");
            // CR-298: no FRONT / MIDDLE / BACK labels, no per-lane stat bars (the exact values are the press-and-hold tips)

            // (5) Avatar rings + name plates + HP groove rects (live values set by SetAvatar)
            Image pPlate = NewImage(parent, "PlayerNamePlate", Resources.Load<Sprite>("UI/Battle4DV1/pieces/AvatarPlate_Left") ?? EmpireSpriteLoader.Load("UI/Battle3DV1/pieces/Plate_Name_Player_Blue"), BattleArenaV3Layout.PlayerPlate);      // CR-177 E: the Battle3DV1 avatar pieces (ring, name, HP bar in one)
            // CR-1688 item 4: AvatarPlate_Right has a baked, empty portrait orb on its LEFT end (the enemy portrait stands in its own ring at the right). The orb is cut off: the plate is drawn from art x 192 of 530 (the end of the orb), on the same scale, so the bar keeps its place and nothing is left empty.
            Sprite ePlateArt = Resources.Load<Sprite>("UI/Battle4DV1/pieces/AvatarPlate_Right");
            Rect ePlateRect = BattleArenaV3Layout.EnemyPlate;
            if (ePlateArt != null)
            {
                float cutShare = 192f / 530f, cutPx = Mathf.Round(ePlateArt.rect.width * cutShare);
                try
                {
                    Sprite cropped = Sprite.Create(ePlateArt.texture, new Rect(ePlateArt.rect.x + cutPx, ePlateArt.rect.y, ePlateArt.rect.width - cutPx, ePlateArt.rect.height), new Vector2(0.5f, 0.5f), ePlateArt.pixelsPerUnit);
                    float shift = cutPx / ePlateArt.rect.width * ePlateRect.width;
                    ePlateRect = new Rect(ePlateRect.x + shift, ePlateRect.y, ePlateRect.width - shift, ePlateRect.height); ePlateArt = cropped;
                }
                catch (System.ArgumentException) { }
            }
            Image ePlate = NewImage(parent, "EnemyNamePlate", ePlateArt ?? EmpireSpriteLoader.Load("UI/Battle3DV1/pieces/Plate_Name_Enemy_Red"), ePlateRect);
            v.PlayerFill = GrooveFill.Create(parent, "PlayerHpFill", BattleArenaV3Layout.Groove(false), new Color(0.86f, 0.18f, 0.16f), false);
            v.EnemyFill = GrooveFill.Create(parent, "EnemyHpFill", BattleArenaV3Layout.Groove(true), new Color(0.86f, 0.18f, 0.16f), true);
            // CR-463: the large rings (about 200 px) when the art exists; otherwise the compact rings drawn as before (the ring is part of the avatar piece)
            // CR-629: the player's large ring is no longer loaded: AvatarPlate_Left carries its own ring at the left end of the plate, and the portrait is centred in that ring's socket.
            // The enemy keeps its large ring: AvatarPlate_Right is drawn with its ring on the LEFT of the plate, the opposite end to the enemy HUD, so retiring it would move the enemy portrait off the HUD corner.
            bool plateRing = pPlate.sprite != null && Resources.Load<Sprite>("UI/Battle4DV1/pieces/AvatarPlate_Left") == pPlate.sprite;
            Sprite bigPlayerRing = plateRing ? null : OptionalBattleArt.LargeRing(false, OptionalBattleArt.ResourcesLoader), bigEnemyRing = OptionalBattleArt.LargeRing(true, OptionalBattleArt.ResourcesLoader);
            Rect playerRingRect = bigPlayerRing != null ? OptionalBattleArt.LargeRingRect(BattleArenaV3Layout.PlayerRing) : plateRing ? SocketRing(BattleArenaV3Layout.PlayerPlate, "AvatarPlate_Left") : BattleArenaV3Layout.PlayerRing, enemyRingRect = bigEnemyRing != null ? OptionalBattleArt.LargeRingRect(BattleArenaV3Layout.EnemyRing) : BattleArenaV3Layout.EnemyRing;
            AddPortrait(parent, "PlayerPortrait", playerPortrait, playerRingRect); // B5: the portrait inside the ring
            AddPortrait(parent, "EnemyPortrait", enemyPortrait, enemyRingRect);
            v.PlayerRingRt = NewImage(parent, "PlayerAvatarRing", bigPlayerRing, playerRingRect).rectTransform;
            v.EnemyRingRt = NewImage(parent, "EnemyAvatarRing", bigEnemyRing, enemyRingRect).rectTransform;
            v._playerLastStandRingPosition = v.PlayerRingRt.anchoredPosition;
            v._enemyLastStandRingPosition = v.EnemyRingRt.anchoredPosition;
            v._lastStandPositionsCaptured = true;
            Rect pp = BattleArenaV3Layout.PlayerPlate, ep = BattleArenaV3Layout.EnemyPlate;
            v.PlayerName = NewText(parent, "PlayerName", AvatarField(pp, 0.3594f, 0.625f, 0.876f, 0.80f), 24, new Color(0.96f, 0.92f, 0.82f), display, TextAnchor.MiddleLeft);
            v.PlayerHp = NewText(parent, "PlayerHpText", AvatarField(pp, 0.396f, 0.37f, 0.876f, 0.57f), 22, Color.white, display, TextAnchor.MiddleCenter);      // CR-1144: the HP numerals stand ON the bar (centred), so the name has the whole lower band and the two never collide ("COMMANDER1200/1200")
            v.EnemyName = NewText(parent, "EnemyName", AvatarField(ep, 0.10f, 0.93f, 0.62f, 1.12f), 24, new Color(0.96f, 0.92f, 0.82f), display, TextAnchor.MiddleLeft);
            v.EnemyHp = NewText(parent, "EnemyHpText", AvatarField(ep, 0.14f, 0.37f, 0.62f, 0.57f), 22, Color.white, display, TextAnchor.MiddleRight);
            v.SkillActivationToast = NewText(parent, "SkillActivationToast", new Rect(560f, 890f, 800f, 62f), 28, new Color(1f, 0.88f, 0.45f), display, TextAnchor.MiddleCenter);
            v.SkillActivationToast.enabled = false;
            v.SkillActivationRing = NewImage(parent, "SkillActivationRing", null, new Rect(0f, 0f, 1f, 1f), false);
            v.SkillActivationBadge = NewImage(parent, "SkillActivationBadge", null, new Rect(0f, 0f, 1f, 1f), false);
            v.SkillAshPips = NewImage(parent, "SkillAshPips", null, new Rect(0f, 0f, 1f, 1f), false);
            v.LastStandFrame = NewImage(parent, "LastStandFrame", null, new Rect(0f, 0f, 1f, 1f), false);
            v.SkillActivationRing.enabled = false; v.SkillActivationBadge.enabled = false; v.SkillAshPips.enabled = false; v.LastStandFrame.enabled = false;
            foreach (Text nt in new[] { v.PlayerName, v.EnemyName }) { nt.alignment = TextAnchor.MiddleCenter; nt.resizeTextForBestFit = true; nt.resizeTextMinSize = 14; nt.resizeTextMaxSize = 24; nt.horizontalOverflow = HorizontalWrapMode.Wrap; nt.verticalOverflow = VerticalWrapMode.Truncate; }
            v.PlayerName.text = StringTable.T("battlearenav3view.you", "You"); v.EnemyName.text = StringTable.T("battlearenav3view.enemy", "Enemy");
            // CR-1035 (P1035): the plate shows the avatar name (left) and the HP numerals (right) in its lower band, under the bar (CR-298 had hidden both: bars only); the hold tip stays
            foreach (Text nt2 in new[] { v.PlayerName, v.EnemyName }) { nt2.alignment = nt2 == v.EnemyName ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;      // CR-1119: the enemy plate has its portrait orb on the right: its name and HP stand under the plate, right-aligned (names up to 14 characters)
                 nt2.fontSize = 20; LocaleFit.FitLine(nt2, 20, nt2.rectTransform.rect.width > 24f ? nt2.rectTransform.rect.width : 120f, true, false); }
            foreach (Text ht in new[] { v.PlayerHp, v.EnemyHp }) { ht.alignment = TextAnchor.MiddleCenter; ht.fontSize = 20; var hol = ht.gameObject.AddComponent<Outline>(); hol.effectColor = new Color(0f, 0f, 0f, 0.95f); hol.effectDistance = new Vector2(1.5f, -1.5f); ht.horizontalOverflow = HorizontalWrapMode.Overflow; ht.verticalOverflow = VerticalWrapMode.Overflow; ht.enabled = true; }
            v.BuildAdaptiveClashMarkerRow(parent);
            foreach (Text nt3 in new[] { v.PlayerName, v.EnemyName }) nt3.enabled = true;
            HoldTip.Root = parent;
            foreach (bool en in new[] { false, true })
            {
                Image hold = NewImage(parent, en ? "EnemyHpHold" : "PlayerHpHold", null, en ? ep : pp, raycast: true); hold.enabled = true; hold.color = new Color(0f, 0f, 0f, 0f);
                bool captured = en; hold.gameObject.AddComponent<HoldTip>().Source = () => captured ? v.EnemyHpTip : v.PlayerHpTip;
            }

            // (4) the 12-orb timeline
            Image timelineFrame = NewImage(parent, "TimelineBar", Resources.Load<Sprite>("UI/Battle4DV1/pieces/Timeline_Strip_Empty") ?? EmpireSpriteLoader.Load("UI/Battle3DV1/pieces/Bar_Timeline"), BattleArenaV3Layout.TimelineBar);      timelineFrame.enabled = false;      // CR-343: the mock has no frame strip, only the twelve orbs
            // CR-298: the strip is only the frame: twelve small orbs of my own (Orb_Dark idle, Orb_Blue won, tinted red when lost, Orb_White on a reinforcement window)
            {   // CR-308: the strip is the FRAME only: a dark inset covers its nine baked channel orbs, the twelve orbs below are ours
                Rect tb = BattleArenaV3Layout.TimelineBar;
                Image chCover = NewImage(parent, "TimelineChannelCover", null, new Rect(tb.x + 0.21f * tb.width, tb.y + 0.29f * tb.height, 0.575f * tb.width, 0.42f * tb.height)); chCover.enabled = false; chCover.color = new Color(0.098f, 0.094f, 0.1f, 1f);
            }
            foreach (float[] sk in new[] { new[] { 0.0813f, 0.2049f }, new[] { 0.787f, 0.9106f } })      // CR-313: the frame's two baked end orbs are covered too (one strip, twelve orbs, no baked ones)
            {
                Image endCover = NewImage(parent, "TimelineEndCover", ArcaneUiSprites.Disc(), new Rect(BattleArenaV3Layout.TimelineBar.x + sk[0] * BattleArenaV3Layout.TimelineBar.width, BattleArenaV3Layout.TimelineBar.y + 0.192f * BattleArenaV3Layout.TimelineBar.height, (sk[1] - sk[0]) * BattleArenaV3Layout.TimelineBar.width, 0.608f * BattleArenaV3Layout.TimelineBar.height));
                endCover.enabled = false; endCover.color = new Color(0.085f, 0.085f, 0.095f, 1f);
            }
            v._orbEmpty = Resources.Load<Sprite>("UI/Battle4DV1/pieces/Orb_Dark") ?? Load("BA_Orb_Empty"); v._orbLit = Resources.Load<Sprite>("UI/Battle4DV1/pieces/Orb_Blue") ?? Load("BA_Orb_Lit");
            v._orbWhite = Resources.Load<Sprite>("UI/Battle4DV1/pieces/Orb_White");
            v._orbs = new Image[BattleArenaV3Layout.OrbCount];
            for (int i = 0; i < v._orbs.Length; i++)
            {
                Vector2 c = BattleArenaV3Layout.OrbCenter(i);
                float h = BattleArenaV3Layout.OrbSize * 0.5f;
                v._orbs[i] = NewImage(parent, "TimelineOrb_" + (i + 1), v._orbEmpty, new Rect(c.x - h, c.y - h, BattleArenaV3Layout.OrbSize, BattleArenaV3Layout.OrbSize));
            }
            Vector2 mc = BattleArenaV3Layout.OrbCenter(0); float mh = BattleArenaV3Layout.OrbSize * 0.5f;
            v._marker = NewImage(parent, "TimelineMarker", Resources.Load<Sprite>("UI/Battle4DV1/pieces/Orb_White") ?? Load("BA_Orb_CurrentTick_Marker"), new Rect(mc.x - mh, mc.y - mh, mh * 2f, mh * 2f)); v._marker.preserveAspect = true;      // CR-629: Battle4DV1 Orb_White (130 x 143) is the marker, drawn at its own ratio; the pulse code is unchanged
            v._marker.gameObject.SetActive(false);

            // (6) spell rail frame (the existing spell orbs are laid over its three sockets by GameBootstrap)
            Image rail = NewImage(parent, "ArenaSpellRailFrame", ArcaneUiSprites.Disc(), BattleArenaV3Layout.SpellRail); rail.color = new Color(0.04f, 0.05f, 0.09f, 0.72f);      // CR-508d: the painted column frame is vertical: the horizontal row has a soft dark backing and a disc under each socket (no art yet)
            v.SpellRail = rail.rectTransform;
            for (int i = 0; i < BattleArenaV3Layout.SpellSocketCount; i++) v.BuildSpellSocket(parent, display, i);

            // (7) the player's hand rail on the right: soft glow at reinforcement ticks, frame, header, 9 cell rects, chevron + scroll track
            v._railGlow = NewImage(parent, "HandRailGlow", CombatFx.Glow(), new Rect(BattleArenaV3Layout.HandRail.x - 30f, BattleArenaV3Layout.HandRail.y - 30f, BattleArenaV3Layout.HandRail.width + 60f, BattleArenaV3Layout.HandRail.height + 60f));
            v._railGlow.color = new Color(1f, 0.82f, 0.38f, 0f);
            // CR-96: the rail is ONE painted sprite (BA_HandRail_OneColumn: nine wells, header notch, arrow housings, scroll groove), scaled uniformly; the tiles sit exactly on its wells
            Image handRail = NewImage(parent, "ArenaHandRail", Resources.Load<Sprite>("UI/Battle4DV1/pieces/ReinforceColumn_Frame") ?? EmpireSpriteLoader.Load("UI/Battle3DV1/pieces/Rail_Reserve"), BattleArenaV3Layout.HandPanel, raycast: false);      // CR-110: a soft translucent panel behind the large cards, not the painted rail
            handRail.enabled = true; handRail.color = Color.white; handRail.preserveAspect = false;
            v.HandRail = handRail.rectTransform;
            v.HandHeader = NewText(parent, "HandHeader", BattleArenaV3Layout.HandHeader, 22, new Color(0.96f, 0.9f, 0.7f), display, TextAnchor.MiddleCenter);
            v.HandHeaderRect = v.HandHeader.rectTransform;

            var vpGo = new GameObject("HandViewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image), typeof(ScrollRect));
            vpGo.transform.SetParent(parent, false);
            SetCanvasRect((RectTransform)vpGo.transform, BattleArenaV3Layout.HandViewport);
            vpGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);                // lets an empty part of the rail take the drag
            var content = new GameObject("HandContent", typeof(RectTransform));
            content.transform.SetParent(vpGo.transform, false);
            v.HandContent = (RectTransform)content.transform;
            v.HandContent.anchorMin = new Vector2(0f, 1f); v.HandContent.anchorMax = new Vector2(1f, 1f); v.HandContent.pivot = new Vector2(0f, 1f);
            v.HandContent.offsetMin = v.HandContent.offsetMax = Vector2.zero; v.HandContent.sizeDelta = new Vector2(0f, BattleArenaV3Layout.HandViewport.height);
            v.HandScroll = vpGo.GetComponent<ScrollRect>();
            v.HandScroll.viewport = (RectTransform)vpGo.transform; v.HandScroll.content = v.HandContent;
            v.HandScroll.horizontal = false; v.HandScroll.vertical = true; v.HandScroll.movementType = ScrollRect.MovementType.Clamped; v.HandScroll.scrollSensitivity = 30f;
            v.HandScroll.onValueChanged.AddListener(_ => v.UpdateThumb());

            // the scroll groove is part of the art: the thumb rides inside it (draggable), the arrow housings are tappable (one tile per tap)
            Image thumb = NewImage(parent, "HandScrollThumb", null, BattleArenaV3Layout.HandScrollTrack, raycast: true); thumb.enabled = true; thumb.color = new Color(0.95f, 0.8f, 0.4f, 0.95f);
            v._thumb = thumb.rectTransform; v.HandTrack = thumb.gameObject;
            thumb.gameObject.AddComponent<HandThumbDrag>().Owner = v;
            v.HandChevron = v.MakeArrow(parent, "HandUpArrow", BattleArenaV3Layout.HandUpArrow, -1f).gameObject;
            v.MakeArrow(parent, "HandDownArrow", BattleArenaV3Layout.HandDownArrow, +1f);
            v.EnsureHandCells(BattleArenaV3Layout.HandCells);
            for (int ri = 0; ri < 3; ri++) { v._ringLabels[ri] = NewText(parent, "RingCount_" + ri, BattleArenaV3Layout.RingRect(ri), 26, Color.white, display, TextAnchor.MiddleCenter); v._ringLabels[ri].gameObject.SetActive(false); }
            Sprite trayFrame = OptionalBattleArt.HandTrayFrame(OptionalBattleArt.ResourcesLoader);      // CR-463: the tray frame behind the hand cards when its art exists, else nothing
            if (trayFrame != null) v._trayFrame = NewImage(parent, "TrayFrame", trayFrame, OptionalBattleArt.TrayFrameRect()).gameObject;
            v._laneLegend = BattleLaneLegend.Build(parent, display);      // CR-470: the lane rules (Front +1 ATK, Middle +1 HP, Back +2 Energy per clash), shown while placing
            for (int ti = 0; ti < BattleArenaV3Layout.TrayCount; ti++)      // CR-308: the hand tray along the bottom
            {
                var tcell = new GameObject("TrayCell_" + ti, typeof(RectTransform)); tcell.transform.SetParent(parent, false);
                SetCanvasRect((RectTransform)tcell.transform, BattleArenaV3Layout.TrayCell(ti)); v.TrayCells.Add((RectTransform)tcell.transform);
            }
            v.BuildTutorialAnchors(parent);      // CR-515
            {
                Image stack = NewImage(parent, "TrayStack", Resources.Load<Sprite>("UI/Battle4DV1/pieces/CardStack_Icon"), BattleArenaV3Layout.TrayStack); v._trayStack = stack.gameObject;
                Rect sr0 = BattleArenaV3Layout.TrayStack;
                v._trayCount = NewText(parent, "TrayCount", new Rect(sr0.x + 0.5596f * sr0.width, sr0.y + 0.5531f * sr0.height, 0.3945f * sr0.width, 0.3805f * sr0.height), 26, Color.white, display, TextAnchor.MiddleCenter);
                v._trayStack.SetActive(false); v._trayCount.gameObject.SetActive(false);
            }
            v.BuildPiles(parent, display);
            return v;
        }

        // CR-269: the deck piles: the player's draw pile (the blue dragon back) under the hand rail, the opponent's hidden hand (the red flame back) beside the clash counter; each a small stack with its real count
        private GameObject _minePile, _theirPile; private Text _mineCount, _theirCount;
        private void BuildPiles(Transform parent, Font display)
        {
            Sprite blue = Resources.Load<Sprite>("UI/Cards3DV1/pieces/CardBack_Dragon_Blue"), red = Resources.Load<Sprite>("UI/Cards3DV1/pieces/CardBack_Flame_Red");
            _minePile = MakePile(parent, "DeckPile_Player", blue, 1760f, 836f, display, out _mineCount);
            _theirPile = MakePile(parent, "HiddenHand_Enemy", red, 1330f, 104f, display, out _theirCount);
        }

        private static GameObject MakePile(Transform parent, string name, Sprite back, float x, float y, Font display, out Text count)
        {
            var root = new GameObject(name, typeof(RectTransform)); root.transform.SetParent(parent, false);
            SetCanvasRect((RectTransform)root.transform, new Rect(0f, 0f, 1920f, 1080f));
            for (int i = 0; i < 3; i++) NewImage(root.transform, "Card_" + i, back, new Rect(x + i * 6f, y + (2 - i) * 4f - 0f, 56f, 90f));
            count = NewText(root.transform, "Count", new Rect(x + 76f, y + 30f, 48f, 36f), 26, new Color(0.96f, 0.9f, 0.7f), display, TextAnchor.MiddleLeft);
            return root;
        }

        /// <summary>CR-269: the real draw-pile counts; a pile with no cards is hidden.</summary>
        public void SetPiles(int mine, int theirs)
        {
            if (_minePile != null) { _minePile.SetActive(mine > 0); _mineCount.text = mine.ToString(); }
            if (_theirPile != null) { _theirPile.SetActive(theirs > 0); _theirCount.text = theirs.ToString(); }
        }

        /// <summary>Makes sure the single tile column has at least <paramref name="n"/> cells, and sizes the scroll content to the hand.</summary>
        public void EnsureHandCells(int n)
        {
            while (HandCells.Count < n)
            {
                int i = HandCells.Count;
                var cell = new GameObject("HandCell_" + i, typeof(RectTransform));
                cell.transform.SetParent(HandContent, false);
                var r = (RectTransform)cell.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
                r.sizeDelta = new Vector2(BattleArenaV3Layout.HandTile, BattleArenaV3Layout.HandTileH);
                r.anchoredPosition = new Vector2(0f, -i * BattleArenaV3Layout.HandPitch);
                HandCells.Add(r);
            }
            float h = Mathf.Max(BattleArenaV3Layout.HandViewport.height, n * BattleArenaV3Layout.HandPitch);
            HandContent.sizeDelta = new Vector2(0f, h);
            UpdateThumb();
        }

        private Image MakeArrow(Transform parent, string name, Rect r, float direction)
        {
            Image im = NewImage(parent, name, null, r, raycast: true); im.enabled = true; im.color = new Color(0f, 0f, 0f, 0.001f);
            var b = im.gameObject.AddComponent<Button>(); b.targetGraphic = im; b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => ScrollByTiles(direction));
            if (r.width <= 0f || r.height <= 0f) { im.raycastTarget = false; b.interactable = false; }      // a zero-area arrow is not a control (the hand scrolls by its thumb)
            return im;
        }

        /// <summary>Scrolls the hand by one tile (<paramref name="direction"/> -1 = up, +1 = down), clamped.</summary>
        public void ScrollByTiles(float direction)
        {
            if (HandContent == null) return;
            float max = Mathf.Max(0f, HandContent.sizeDelta.y - BattleArenaV3Layout.HandViewport.height);
            Vector2 p = HandContent.anchoredPosition; p.y = Mathf.Clamp(p.y + direction * BattleArenaV3Layout.HandPitch, 0f, max);
            HandContent.anchoredPosition = p; UpdateThumb();
        }

        /// <summary>Dragging the thumb: the pointer's y inside the groove sets the scroll position.</summary>
        public void DragThumbTo(float screenY, Camera cam)
        {
            Rect tr = BattleArenaV3Layout.HandScrollTrack;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(HandRail.parent as RectTransform, new Vector2(0f, screenY), cam, out Vector2 local);
            // local is centre-origin canvas units: convert to a 0..1 position along the groove (top = 0)
            float yTop = 540f - local.y;
            float t = Mathf.Clamp01((yTop - tr.y) / tr.height);
            HandScroll.verticalNormalizedPosition = 1f - t;
            UpdateThumb();
        }

        private void UpdateThumb()
        {
            if (_thumb == null || HandScroll == null) return;
            Rect tr = BattleArenaV3Layout.HandScrollTrack;
            float view = BattleArenaV3Layout.HandViewport.height, content = Mathf.Max(view, HandContent.sizeDelta.y);
            float ratio = view / content, th = Mathf.Max(28f, tr.height * ratio);
            float top = tr.y + (tr.height - th) * (1f - Mathf.Clamp01(HandScroll.verticalNormalizedPosition));
            SetCanvasRect(_thumb, new Rect(tr.x, top, tr.width, th));
        }

        public const float AtkGaugeMax = 30f, OvfGaugeMax = 12f;
        public void SetChips(Lane lane, bool enemy, int atk, int ovf)
        {
            int row = (int)lane, s = enemy ? 1 : 0;
            if (AtkGauge[s, row] != null) { AtkGauge[s, row].SetFraction(atk / AtkGaugeMax); AtkGauge[s, row].Tip = StringTable.F("battlearenav3view.lane_attack", "Lane attack {0}", atk); }
            if (OvfGauge[s, row] != null) { OvfGauge[s, row].SetFraction(ovf / OvfGaugeMax); OvfGauge[s, row].Tip = StringTable.F("battlearenav3view.overflow", "Overflow {0}\nNotches: clashes 6, 9, 12 (overtime tiers)", ovf); }
        }

        /// <summary>CR-1035: the avatar names on the two plates (empty keeps the current one).</summary>
        public void SetNames(string player, string enemy)
        {
            if (PlayerName != null && !string.IsNullOrEmpty(player) && PlayerName.text != player) { PlayerName.text = player; LocaleFit.FitLine(PlayerName, 20, PlayerName.rectTransform.rect.width > 24f ? PlayerName.rectTransform.rect.width : 120f, true, false); }
            if (EnemyName != null && !string.IsNullOrEmpty(enemy) && EnemyName.text != enemy) { EnemyName.text = enemy; LocaleFit.FitLine(EnemyName, 20, EnemyName.rectTransform.rect.width > 24f ? EnemyName.rectTransform.rect.width : 120f, true, false); }
        }

        /// <summary>Presentation-only skill activation text. Flags keep the existing battle unchanged when disabled.</summary>
        public void ShowSkillActivationToast(string archetype, int value, int usesRemaining, RectTransform activatingCard = null)
        {
            if (SkillActivationToast == null) return;
            bool enabled = MyriadOfDragons.Metagame.ReleaseFlags.CardSkillsEnabled;
            if (!enabled) { SkillActivationToast.enabled = false; return; }
            SkillActivationToast.text = BattleSkillToastPresenter.Localized(archetype, value, usesRemaining);
            SkillActivationToast.enabled = !string.IsNullOrEmpty(SkillActivationToast.text);
            SkillOverlayDecision decision = SkillOverlayPresenter.Decide(SkillOverlayPresenter.Load(), new SkillActivationEvent { Archetype = archetype, AshPips = usesRemaining });
            if (activatingCard == null) { SkillActivationRing.enabled = false; SkillActivationBadge.enabled = false; SkillAshPips.enabled = false; return; }
            ShowOverlay(SkillActivationRing, decision.RingPath, activatingCard, new Vector2(1.2f, 1.2f), Vector2.zero);
            ShowOverlay(SkillActivationBadge, decision.OverlayPath, activatingCard, new Vector2(0.42f, 0.42f), new Vector2(0.34f, 0.34f));
            ShowOverlay(SkillAshPips, decision.AshPipsPath + "_" + Mathf.Clamp(usesRemaining, 0, 4), activatingCard, new Vector2(0.52f, 0.28f), new Vector2(0f, -0.38f));
        }

        public void HideSkillActivationToast()
        {
            if (SkillActivationToast != null) SkillActivationToast.enabled = false;
            if (SkillActivationRing != null) SkillActivationRing.enabled = false;
            if (SkillActivationBadge != null) SkillActivationBadge.enabled = false;
            if (SkillAshPips != null) SkillAshPips.enabled = false;
        }

        private static void ShowOverlay(Image image, string resourcePath, RectTransform target, Vector2 scale, Vector2 offset)
        {
            if (image == null || target == null || string.IsNullOrEmpty(resourcePath)) return;
            image.transform.SetParent(target, false);
            RectTransform r = image.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(offset.x * target.rect.width, offset.y * target.rect.height); r.sizeDelta = new Vector2(target.rect.width * scale.x, target.rect.height * scale.y);
            image.sprite = Resources.Load<Sprite>(resourcePath); image.enabled = image.sprite != null; image.raycastTarget = false;
        }

        /// <summary>FR-1799: moves only the existing Avatar portrait/ring to the board centre for the visual last stand. HUD bars remain in their approved plates.</summary>
        public void SetLastStandAvatar(bool enemy, bool active, float scale)
        {
            RectTransform ring = enemy ? EnemyRingRt : PlayerRingRt;
            if (ring == null) return;
            if (!_lastStandPositionsCaptured) return;
            if (LastStandFrame != null)
            {
                LastStandFrame.transform.SetParent(ring.parent, false);
                LastStandFrame.rectTransform.anchoredPosition = ring.anchoredPosition;
                LastStandFrame.rectTransform.sizeDelta = ring.sizeDelta * 1.18f;
                LastStandFrame.sprite = Resources.Load<Sprite>("UI/BattleSkillOverlays/LastStand_AvatarFrame");
                LastStandFrame.enabled = active && MyriadOfDragons.Metagame.ReleaseFlags.BattleLastStandVisualEnabled && LastStandFrame.sprite != null;
                LastStandFrame.transform.SetAsLastSibling();
            }
            Transform portrait = ring.parent != null ? ring.parent.Find(enemy ? "EnemyPortrait" : "PlayerPortrait") : null;
            RectTransform portraitRect = portrait as RectTransform;
            Vector2 original = enemy ? _enemyLastStandRingPosition : _playerLastStandRingPosition;
            ring.anchoredPosition = active ? new Vector2(960f, 455f) : original;
            ring.localScale = active ? Vector3.one * scale : Vector3.one;
            if (portraitRect != null)
            {
                portraitRect.anchoredPosition = active ? new Vector2(960f, 455f) : original;
                portraitRect.localScale = active ? Vector3.one * scale : Vector3.one;
            }
        }

        public void SetAvatar(bool enemy, int hp, int max, bool instant)
        {
            Text t = enemy ? EnemyHp : PlayerHp;
            if (t != null)
            {
                // Campaign keeps the enemy bar and clash markers, but does not expose the
                // enemy's absolute HP. The player's Avatar remains numeric.
                t.text = Mathf.Max(0, hp) + "/" + max;      // P2364 (owner): the enemy bar shows current/max in the tutorial and the campaign too (the "does not expose absolute HP" rule is superseded)
                t.enabled = true;
            }
            if (enemy) EnemyHpTip = StringTable.F("battlearenav3view.enemy_hp", "Enemy HP {0} / {1}", Mathf.Max(0, hp), max); else PlayerHpTip = StringTable.F("battlearenav3view.your_hp", "Your HP {0} / {1}", Mathf.Max(0, hp), max);
            GrooveFill f = enemy ? EnemyFill : PlayerFill;
            float frac = max > 0 ? Mathf.Max(0, hp) / (float)max : 0f;
            if (f != null) { if (instant) f.SetInstant(frac); else f.DrainTo(frac); }
        }

        /// <summary>Lights orbs 1..tick, marks the current one; clashes 7-9 and 10-12 carry a subtle tint (overtime multipliers).</summary>
        /// <summary>CR-298: records who won each resolved clash (from the combat ledger) so the orbs show blue for a win, red for a loss.</summary>
        public void SetClashOutcomes(IReadOnlyList<CombatTickRecord> ledger)
        {
            for (int i = 0; i < _clashOutcome.Length; i++) _clashOutcome[i] = 0;
            if (ledger == null) return;
            foreach (CombatTickRecord r in ledger) if (r.TickNumber >= 1 && r.TickNumber <= 12) _clashOutcome[r.TickNumber - 1] = r.DamageToEnemyAvatar > r.DamageToPlayerAvatar ? 1 : r.DamageToEnemyAvatar < r.DamageToPlayerAvatar ? -1 : 0;
        }

        /// <summary>P2428: hides (or restores) the classic clash timeline (the strip, its covers, the twelve orbs and the marker) while the V2 continuous timeline is in force.</summary>
        public void SetLegacyTimelineVisible(bool visible)
        {
            if (Stage == null || Stage.parent == null) return;
            Transform parent = Stage.parent;
            for (int c = 0; c < parent.childCount; c++)
            {
                Transform child = parent.GetChild(c);
                string n = child.name;
                if (n == "TimelineBar" || n == "TimelineChannelCover" || n == "TimelineEndCover" || n == "TimelineMarker" || n.StartsWith("TimelineOrb_", System.StringComparison.Ordinal))
                    if (child.gameObject.activeSelf != visible) child.gameObject.SetActive(visible);
            }
        }

        public void SetTimeline(int tick)
        {
            int tier = tick >= 10 ? 2 : tick >= 7 ? 1 : 0;
            for (int g = 0; g < 2; g++) for (int gr = 0; gr < 3; gr++) if (OvfGauge[g, gr] != null) OvfGauge[g, gr].SetTier(tier);
            if (_orbs == null) return;
            for (int i = 0; i < _orbs.Length; i++)
            {
                bool window = (i == 3 || i == 7) && i >= tick && _orbWhite != null;      // clashes 4 and 8: a reinforcement window, white until played
                bool played = i < tick;
                _orbs[i].sprite = window ? _orbWhite : played && _clashOutcome[i] != 0 ? _orbLit : _orbEmpty;
                _orbs[i].color = window ? new Color(1f, 0.8f, 0.3f, 1f) : played && _clashOutcome[i] < 0 ? new Color(1f, 0.25f, 0.2f, 1f) : Color.white;      // CR-313: the reinforcement orbs 4 and 8 are GOLD until played      // lost: the blue orb tinted red
            }
            if (_marker != null)
            {
                bool show = tick >= 1;
                _marker.gameObject.SetActive(show);
                if (show)
                {
                    Vector2 c = BattleArenaV3Layout.OrbCenter(Mathf.Clamp(tick, 1, _orbs.Length) - 1);
                    SetCanvasRect(_marker.rectTransform, new Rect(c.x - 40f, c.y - 40f, 80f, 80f));
                }
            }
        }

        private void BuildAdaptiveClashMarkerRow(Transform parent)
        {
            _adaptiveClashMarkers = new Image[28];
            Rect plate = BattleArenaV3Layout.EnemyPlate;
            float left = plate.x + 96f, y = plate.y + plate.height + 8f, pitch = 11f;
            for (int i = 0; i < _adaptiveClashMarkers.Length; i++)
            {
                _adaptiveClashMarkers[i] = NewImage(parent, "AdaptiveClashMarker_" + i, ArcaneUiSprites.Disc(), new Rect(left + i * pitch, y, 8f, 8f));
                _adaptiveClashMarkers[i].color = new Color(0.25f, 0.27f, 0.34f, 0.9f); _adaptiveClashMarkers[i].enabled = false;
            }
            _adaptiveThreeStarPip = NewImage(parent, "AdaptiveThreeStarPip", ArcaneUiSprites.Disc(), new Rect(left, y - 8f, 8f, 4f)); _adaptiveThreeStarPip.color = new Color(1f, 0.83f, 0.25f); _adaptiveThreeStarPip.enabled = false;
            _adaptiveTwoStarPip = NewImage(parent, "AdaptiveTwoStarPip", ArcaneUiSprites.Disc(), new Rect(left, y + 12f, 8f, 4f)); _adaptiveTwoStarPip.color = new Color(0.7f, 0.7f, 0.78f); _adaptiveTwoStarPip.enabled = false;
        }

        public void SetAdaptiveClashMarkers(int targetTicks, int currentClash)
        {
            if (_adaptiveClashMarkers == null) return;
            bool on = MyriadOfDragons.Metagame.ReleaseFlags.AdaptiveEnemyHpEnabled;
            AdaptiveClashMarkerLayout layout = AdaptiveClashMarkerLayout.Build(targetTicks, currentClash, _adaptiveClashMarkers.Length);
            for (int i = 0; i < _adaptiveClashMarkers.Length; i++)
            {
                bool visible = on && i < layout.Count; _adaptiveClashMarkers[i].enabled = visible;
                if (!visible) continue;
                _adaptiveClashMarkers[i].color = i == layout.CurrentIndex ? new Color(1f, 0.84f, 0.28f) : i < layout.CurrentIndex ? new Color(0.25f, 0.62f, 1f) : new Color(0.25f, 0.27f, 0.34f, 0.9f);
            }
            _adaptiveThreeStarPip.enabled = on && layout.ThreeStarPip >= 0; _adaptiveTwoStarPip.enabled = on && layout.TwoStarPip >= 0;
            Rect plate = BattleArenaV3Layout.EnemyPlate; float left = plate.x + 96f, y = plate.y + plate.height + 8f, pitch = 11f;
            if (_adaptiveThreeStarPip.enabled) SetCanvasRect(_adaptiveThreeStarPip.rectTransform, new Rect(left + layout.ThreeStarPip * pitch, y - 8f, 8f, 4f));
            if (_adaptiveTwoStarPip.enabled) SetCanvasRect(_adaptiveTwoStarPip.rectTransform, new Rect(left + layout.TwoStarPip * pitch, y + 12f, 8f, 4f));
        }

        /// <summary>Soft gold glow on the hand rail while a reinforcement window (clash 4 / 8) is open.</summary>
        public void SetWindowGlow(bool open)
        {
            if (_phoneHidden) open = false;      // CR-1988 (P2253): the glow is shaped like the rail frame: hidden on the phone
            if (_railGlow != null) _railGlow.color = new Color(1f, 0.82f, 0.38f, open ? 0.55f : 0f);
        }

        // ---- CR-1988 (P2253, chunk 2b): the phone path of the hand and the reinforcement cards. Nothing below runs unless GameBootstrap sets a phone layout. ----
        private bool _phoneHidden;
        public bool PhoneHidden => _phoneHidden;
        public ScrollRect PhoneHandScroll; public RectTransform PhoneHandViewport, PhoneHandContent;
        public readonly List<RectTransform> PhoneHandCells = new List<RectTransform>(), PhoneReinforceCells = new List<RectTransform>();
        private const float PhoneCell = 126f, PhonePeek = 40f;
        /// <summary>The pitch of the phone hand cells: five full cells and PhonePeek px of the sixth fit the hand region of the phone layout (127.6 px for 678 px).</summary>
        public static float PhonePitch()
        {
            Rect first = BattleArenaV3Layout.HandCellRect(0), last = BattleArenaV3Layout.HandCellRect(4);
            return last.width > 0f ? (last.xMax - first.xMin - PhonePeek) / 5f : PhoneCell + 12f;
        }

        /// <summary>Phone: no column frame, no rail glow, no tray frame, no count rings, no scroll rail; the Windows pieces come back when the phone layout goes off.</summary>
        public void SetPhoneHidden(bool hidden)
        {
            _phoneHidden = hidden;
            if (HandRail != null) HandRail.gameObject.SetActive(!hidden);
            if (HandScroll != null) HandScroll.gameObject.SetActive(!hidden);
            if (_railGlow != null) { _railGlow.gameObject.SetActive(!hidden); if (hidden) _railGlow.color = new Color(1f, 0.82f, 0.38f, 0f); }
            if (_trayFrame != null && hidden) _trayFrame.SetActive(false);
            if (hidden) SetRingCounts(null);
            if (!hidden) { if (PhoneHandViewport != null) PhoneHandViewport.gameObject.SetActive(false); foreach (RectTransform c in PhoneReinforceCells) if (c != null) c.gameObject.SetActive(false); }
        }

        /// <summary>
        /// The phone hand: a horizontal scroll row over the five hand cells of the phone layout, x 324..1002 (678 px). The cells are 126 px wide at a pitch of (678 - 40) / 5 = 127.6 px, so five cells show fully and the sixth peeks its first 40 px as the
        /// swipe cue, all inside that region (the Auto-Formation cell starts at 1014). No frame, no arrows, no dots. The three reinforcement cells are plain rects at the phone Reinforce1-3 rects. Idempotent: it builds once and re-places on every call.
        /// </summary>
        public void EnsurePhoneObjects()
        {
            Transform parent = Stage.parent;
            if (PhoneHandViewport == null)
            {
                var vp = new GameObject("PhoneHandViewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image), typeof(ScrollRect));
                vp.transform.SetParent(parent, false);
                Image vpImage = vp.GetComponent<Image>(); vpImage.color = new Color(1f, 1f, 1f, 0.004f); vpImage.raycastTarget = true;
                PhoneHandViewport = (RectTransform)vp.transform;
                var content = new GameObject("PhoneHandContent", typeof(RectTransform)); content.transform.SetParent(vp.transform, false);
                PhoneHandContent = (RectTransform)content.transform;
                PhoneHandContent.anchorMin = new Vector2(0f, 0f); PhoneHandContent.anchorMax = new Vector2(0f, 1f); PhoneHandContent.pivot = new Vector2(0f, 0.5f); PhoneHandContent.anchoredPosition = Vector2.zero;
                PhoneHandScroll = vp.GetComponent<ScrollRect>();
                PhoneHandScroll.horizontal = true; PhoneHandScroll.vertical = false; PhoneHandScroll.movementType = ScrollRect.MovementType.Clamped; PhoneHandScroll.inertia = true;
                PhoneHandScroll.viewport = PhoneHandViewport; PhoneHandScroll.content = PhoneHandContent;
                vp.SetActive(false);
            }
            while (PhoneReinforceCells.Count < 3)
            {
                var cell = new GameObject("PhoneReinforceCell_" + PhoneReinforceCells.Count, typeof(RectTransform)); cell.transform.SetParent(parent, false);
                PhoneReinforceCells.Add((RectTransform)cell.transform); cell.SetActive(false);
            }
            Rect first = BattleArenaV3Layout.HandCellRect(0), last = BattleArenaV3Layout.HandCellRect(4);
            if (last.width > 0f) SetCanvasRect(PhoneHandViewport, new Rect(first.x, first.y, last.xMax - first.x, first.height));
            for (int i = 0; i < 3; i++) SetCanvasRect(PhoneReinforceCells[i], BattleArenaV3Layout.ReinforceR(i));
        }

        /// <summary>Hand cell i of the phone row (126 x 126 at <see cref="PhonePitch"/> inside the scroll content); the content grows to n cells.</summary>
        public void EnsurePhoneHandCells(int n)
        {
            while (PhoneHandCells.Count < n)
            {
                int i = PhoneHandCells.Count;
                var cell = new GameObject("PhoneHandCell_" + i, typeof(RectTransform)); cell.transform.SetParent(PhoneHandContent, false);
                var r = (RectTransform)cell.transform; r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f); r.pivot = new Vector2(0f, 0.5f); r.sizeDelta = new Vector2(PhoneCell, PhoneCell);
                PhoneHandCells.Add(r);
            }
            float pitch = PhonePitch();
            for (int i = 0; i < PhoneHandCells.Count; i++) PhoneHandCells[i].anchoredPosition = new Vector2(i * pitch, 0f);
            int shown = Mathf.Max(5, n);
            PhoneHandContent.sizeDelta = new Vector2((shown - 1) * pitch + PhoneCell, 0f);
        }

        /// <summary>The tutorial anchors follow the phone cells: the hand anchor covers the five phone hand cells, the energy anchor the phone orb. With no phone layout they return to today's rects.</summary>
        public void RePlaceTutorialAnchors()
        {
            if (TutorialEnergy != null) SetCanvasRect(TutorialEnergy, BattleArenaV3Layout.EnergyRect);
            if (TutorialHand == null) return;
            Rect hand;
            if (BattleArenaV3Layout.Phone != null && BattleArenaV3Layout.HandCellRect(4).width > 0f) hand = Rect.MinMaxRect(BattleArenaV3Layout.HandCellRect(0).xMin, BattleArenaV3Layout.HandCellRect(0).yMin, BattleArenaV3Layout.HandCellRect(4).xMax, BattleArenaV3Layout.HandCellRect(4).yMax);
            else
            {
                hand = BattleArenaV3Layout.TrayCell(0);
                for (int i = 1; i < BattleArenaV3Layout.TrayCount; i++) { Rect c = BattleArenaV3Layout.TrayCell(i); hand = Rect.MinMaxRect(Mathf.Min(hand.xMin, c.xMin), Mathf.Min(hand.yMin, c.yMin), Mathf.Max(hand.xMax, c.xMax), Mathf.Max(hand.yMax, c.yMax)); }
            }
            SetCanvasRect(TutorialHand, hand);
        }
    }

    /// <summary>CR-96: lets the hand rail's scroll thumb be dragged.</summary>
    public sealed class HandThumbDrag : MonoBehaviour, UnityEngine.EventSystems.IDragHandler
    {
        public BattleArenaV3View Owner;
        public void OnDrag(UnityEngine.EventSystems.PointerEventData e) { if (Owner != null) Owner.DragThumbTo(e.position.y, e.pressEventCamera); }
    }

    /// <summary>CR-87a: an HP fill inside a painted groove that drains smoothly (CombatPresentationTimeline.HpFill, 0.25 s). Reduced Motion snaps.</summary>
    public sealed class GrooveFill : MonoBehaviour
    {
        private RectTransform _fill; private Image _fillImage; private bool _art;
        private float _from = 1f, _to = 1f, _t = CombatPresentationTimeline.HpDrainSeconds, _shown = 1f;

        /// <summary>CR-307: the HP bar of an avatar plate from the HpGauge pieces: Empty under, Blue / Red on top; the gauge is drawn so its fill window matches the plate's hp well, and the fill is measured from that window.</summary>
        public static GrooveFill Create(Transform parent, string name, Rect groove, Color color, bool enemy = false)
        {
            Sprite empty = Resources.Load<Sprite>("UI/Battle4DV1/pieces/HpGauge_Empty"), full = Resources.Load<Sprite>("UI/Battle4DV1/pieces/HpGauge_" + (enemy ? "Red" : "Blue"));
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            bool art = empty != null && full != null;
            if (art)
            {
                float gw = groove.width / (UnitHpBar.GaugeFillX1 - UnitHpBar.GaugeFillX0), gh = gw * 103f / 630f;
                BattleArenaV3View.SetCanvasRect((RectTransform)go.transform, new Rect(groove.x - UnitHpBar.GaugeFillX0 * gw, groove.center.y - gh * 0.5f, gw, gh));
                var back = new GameObject("Back", typeof(RectTransform), typeof(Image)); back.transform.SetParent(go.transform, false);
                var br = (RectTransform)back.transform; br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.offsetMin = br.offsetMax = Vector2.zero;
                Image bi = back.GetComponent<Image>(); bi.sprite = empty; bi.raycastTarget = false;
            }
            else BattleArenaV3View.SetCanvasRect((RectTransform)go.transform, groove);
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(go.transform, false);
            var fr = (RectTransform)fill.transform;
            fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = fr.offsetMax = Vector2.zero; fr.pivot = new Vector2(0f, 0.5f);
            Image im = fill.GetComponent<Image>(); im.raycastTarget = false;
            if (art)
            {      // P2338 (B3): the fill is the well (the window of the gauge rect), the coloured part of the piece stretched over it, so a full bar reaches the end of the well
                fr.anchorMin = new Vector2(UnitHpBar.GaugeFillX0, 0f); fr.anchorMax = new Vector2(UnitHpBar.GaugeFillX1, 1f); fr.offsetMin = fr.offsetMax = Vector2.zero;
                im.sprite = UnitHpBar.GaugeWindow(enemy) ?? full; im.type = Image.Type.Filled; im.fillMethod = Image.FillMethod.Horizontal; im.fillOrigin = 0; im.color = Color.white;
            }
            else im.color = color;
            GrooveFill g = go.AddComponent<GrooveFill>();
            g._fill = fr; g._fillImage = im; g._art = art; g.Apply();
            return g;
        }

        public void SetInstant(float frac) { _shown = _from = _to = Mathf.Clamp01(frac); _t = CombatPresentationTimeline.HpDrainSeconds; Apply(); }

        public void DrainTo(float frac)
        {
            _from = _shown; _to = Mathf.Clamp01(frac); _t = 0f;
            if (MotionPolicy.ReduceMotion) SetInstant(frac);
        }

        private void Update()
        {
            if (_t >= CombatPresentationTimeline.HpDrainSeconds) return;
            _t += Time.deltaTime; _shown = CombatPresentationTimeline.HpFill(_from, _to, _t); Apply();
        }

        private void Apply()
        {
            if (_fill == null) return;
            if (_art) _fillImage.fillAmount = Mathf.Clamp01(_shown);
            else _fill.anchorMax = new Vector2(Mathf.Max(0.001f, _shown), 1f);
        }
    }
}
