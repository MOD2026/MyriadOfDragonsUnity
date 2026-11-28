using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Data;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Memory Expedition play screen — 3-round match grid wired to
    /// <see cref="MemoryExpeditionService"/> / <see cref="MemoryExpedition"/>.
    /// </summary>
    public class MemoryExpeditionPresenter : MonoBehaviour
    {
        public const string CanvasName = "MemoryExpeditionCanvas";

        private GameObject _canvasObj;
        private Action _onBack;
        private Text _statusText;
        private Text _roundText;
        private MemoryExpeditionState _state;
        private readonly List<Text> _tileLabels = new List<Text>();
        private readonly List<Button> _tileButtons = new List<Button>();
        private readonly List<Image> _tileImages = new List<Image>();

        // The state colour lives on a child fill, not on the tile's own Image: InteractionStateController
        // caches that Image's colour as its base and would overwrite a state change to it.
        public static readonly Color TileHiddenColor = new Color(0f, 0f, 0f, 0f);
        public static readonly Color TileSelectedColor = new Color(0.35f, 0.85f, 0.95f, 0.38f);
        public static readonly Color TileMatchedColor = new Color(0.10f, 0.55f, 0.35f, 0.55f);

        public Color TileColorForTests(int i) => i >= 0 && i < _tileImages.Count && _tileImages[i] != null ? _tileImages[i].color : Color.clear;
        public string TileFaceForTests(int i) => i >= 0 && i < _tileLabels.Count && _tileLabels[i] != null ? _tileLabels[i].text : null;
        private Button _claimButton;
        private Text _claimLabel;
        private GameObject _routeDetailsPanel;
        private GameObject _routeResultPanel;

        public static string ClaimLabelText => StringTable.T("memoryexpeditionpresenter.claim_rewards", "CLAIM REWARDS");
        public static string ClaimedLabelText => StringTable.T("memoryexpeditionpresenter.rewards_claimed", "REWARDS CLAIMED");
        private DateTime _utcNowForTests = DateTime.MinValue;

        public GameObject CanvasObjectForTests => _canvasObj;
        public bool HoldsScreenReferencesForTests =>
            _canvasObj != null || _claimButton != null || _claimLabel != null || _statusText != null
            || _roundText != null || _tileLabels.Count > 0 || _tileButtons.Count > 0 || _tileImages.Count > 0;
        public string StatusTextForTests => _statusText != null ? _statusText.text : null;
        public MemoryExpeditionState StateForTests => _state;
        public int TileCountForTests => _tileLabels.Count;

        /// <summary>Run-over states the presenter can actually reach from the stored run: out of mistakes
        /// (RunFailed) or all rounds cleared. Read straight from the existing state - nothing derived
        /// or invented.</summary>
        public bool RunOverForTests => IsRunOver();
        public bool ClaimInteractableForTests => _claimButton != null && _claimButton.interactable;
        public string ClaimLabelForTests => _claimLabel != null ? _claimLabel.text : null;
        public bool AnyTileInteractableForTests => _tileButtons.Any(b => b != null && b.interactable);
        public bool TilesDimmedForTests => _tileLabels.Count > 0 && _tileLabels.All(t => t != null && t.color.r < 0.9f);

        private bool IsRunOver() =>
            _state != null && (_state.RunFailed || _state.HighestRoundCleared >= MemoryExpedition.Rounds.Length);

        public void Initialize(Action onBack)
        {
            _onBack = onBack;
            BuildUI();
            ScreenInputGuard.Apply(_canvasObj);
        }

        /// <summary>Inject UTC for EditMode (mirrors Daily Login test seams).</summary>
        public void SetUtcNowForTests(DateTime utcNow) => _utcNowForTests = utcNow;

        public MemoryExpeditionTapResult TapTileForTests(int tileIndex) => TapTile(tileIndex);

        public MemoryExpeditionClaimResult ClaimForTests() => ClaimRewards();

        public void ShowRouteDetailsForCapture()
        {
            if (_routeDetailsPanel != null) _routeDetailsPanel.SetActive(true);
            if (_routeResultPanel != null) _routeResultPanel.SetActive(true);
        }

        private DateTime NowUtc() =>
            _utcNowForTests == DateTime.MinValue ? DateTime.UtcNow : _utcNowForTests;

        private void BuildUI()
        {
            TeardownUI();
            // 2026-09-29: Deliberately NO CleanupStaleMetagameCanvases - this screen is now also opened
            // as a popup from Empire's Chip_Memory (EmpireCanvas must stay alive underneath), the exact
            // same reasoning SoloCircuitPresenter already documents for its own identical convention.
            // TeardownUI() above already handles this screen's own staleness.

            PlayerProfile profile = SaveManager.SaveData;
            _state = MemoryExpeditionService.EnsureRun(profile, NowUtc());
            if (profile != null)
                SaveManager.Save();

            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            canvas.sortingOrder = 12;
            GuildKitSkin.Attach(_canvasObj); // WH-22: Cinzel 22px+, kit-framed panels
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(_canvasObj.transform, true);
            GuildKit.MoveDemoTagTopRight(_canvasObj.transform);      // CLOSED TEST DATA: rewards are local sandbox data

            GameObject bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(bg.GetComponent<RectTransform>());
            // WH-29: the approved Tree of Knowledge clean backdrop with its selection shell (three arched windows, title bar, bottom bar); the
            // old route-choice shell and finished backdrop are replaced. If the backdrop piece is missing the old shell stays as the fallback.
            if (ExpeditionKit.AddFullScreen(_canvasObj.transform, ExpeditionKit.MemoryBackdrop, ExpeditionKit.MemoryShell, bg.transform.GetSiblingIndex()))
            {
                Image bgImage = bg.GetComponent<Image>();
                bgImage.sprite = null; bgImage.color = Color.clear; bgImage.raycastTarget = false;
            }
            else
            {
                MemoryExpeditionUiLibrary.ApplyFullscreenShell(bg.GetComponent<Image>(), new Color(0.08f, 0.09f, 0.12f));
                RuntimeBackdropLibrary.TryInsertBehind(_canvasObj.transform, bg.transform, "MemoryExpedition", "MemoryExpedition");
            }

            BuildHeader();
            BuildHud();
            // CR-157: the progress column is built again. WH-29 had removed the call (the old shell baked the ring chain), then WH-56 moved the round counter INTO the left ring and pinned it in Wh56LayoutTests, but the column was never rebuilt: the ring stayed empty and RoundRingText did not exist.
            BuildProgressColumn();
            BuildRoutePicker();
            BuildClaimBar();
            RefreshHud();
        }

        private void BuildHeader()
        {
            GameObject topBar = new GameObject("MemoryExpeditionHeader", typeof(RectTransform), typeof(Image));
            topBar.transform.SetParent(_canvasObj.transform, false);
            Image topBg = topBar.GetComponent<Image>();
            topBg.color = Color.clear;
            topBg.raycastTarget = false;
            SetNorm(topBar.GetComponent<RectTransform>(), 0f, 0.90f, 1f, 1f);

            UiBackButton.Create(topBar.transform, () =>
            {
                TeardownUI();
                _onBack?.Invoke();
            });

            Text title = UISharedFoundation.CreateText(topBar.transform, "Title", StringTable.T("memoryexpeditionpresenter.memory_expedition", "MEMORY EXPEDITION"),
                UITextRole.Display, TextAnchor.MiddleCenter, Color.white, true,
                new Vector2(640f, 48f));
            title.fontSize = 30;
            title.fontStyle = FontStyle.Bold;
            SetNorm(title.rectTransform, 0.28f, 0.15f, 0.72f, 0.9f);

            // No wallet strip here: Memory Expedition is a secondary screen (final wallet rule, 42e3942e). The two 520x64
            // scrims that used to sit under that wallet line were left behind darkening the header with nothing under them;
            // they are removed with it.

            _statusText = UISharedFoundation.CreateText(topBar.transform, "StatusLine", string.Empty,
                UITextRole.Caption, TextAnchor.MiddleRight, Color.white, true,
                new Vector2(520f, 40f));
            _statusText.fontSize = 22;
            _statusText.fontStyle = FontStyle.Bold;
            SetNorm(_statusText.rectTransform, 0.72f, 0.1f, 0.98f, 0.9f);
        }

        // The shell's left column: a top ring (the round) and a chain of eight rings (matched pairs of the current round).
        /// <summary>Developer-only: draws the state legend rows and the empty progress bar. Never on for players.</summary>
        public static bool ShowDebugStateLegend = false;
        private const int ChainRings = 8;
        private static readonly float[] ChainRingY = { 280f, 333f, 384f, 437f, 491f, 544f, 597f, 651f };
        private readonly List<Image> _chainLights = new List<Image>();
        private Text _roundRingText, _pairsRingText, _clearedRingText;

        private static Rect NativeBox(float cx, float cy, float w, float h) =>
            Rect.MinMaxRect((cx - w / 2f) / ShellW, 1f - (cy + h / 2f) / ShellH, (cx + w / 2f) / ShellW, 1f - (cy - h / 2f) / ShellH);

        private void BuildProgressColumn()
        {
            _chainLights.Clear();
            GameObject col = new GameObject("ProgressColumn", typeof(RectTransform));
            col.transform.SetParent(_canvasObj.transform, false);
            SetNorm(col.GetComponent<RectTransform>(), 0f, 0f, 1f, 1f);

            RingPlate(col.transform, "RoundRingPlate", StringTable.T("memoryexpeditionpresenter.ring_round", "ROUND"), 128f, 176f);      // R4: the three counters sit on labelled plates
            RingPlate(col.transform, "PairsRingPlate", StringTable.T("memoryexpeditionpresenter.ring_pairs", "PAIRS"), 130f, 875f);
            // CARDFIX: the third counter (CLEARED) is dropped: the bottom bar already carries "Cleared n/3", so the screen said it twice.
            Rect top = NativeBox(128f, 190f, 92f, 44f);
            _roundRingText = UISharedFoundation.CreateText(col.transform, "RoundRingText", string.Empty, UITextRole.Body, TextAnchor.MiddleCenter,
                new Color(0.80f, 0.95f, 0.90f), true, new Vector2(100f, 60f));
            _roundRingText.fontSize = 24;
            _roundRingText.fontStyle = FontStyle.Bold;
            _roundRingText.raycastTarget = false;
            UISharedFoundation.ApplyTextShadow(_roundRingText);
            SetNorm(_roundRingText.rectTransform, top.xMin, top.yMin, top.xMax, top.yMax);

            // Bottom-left ring: matched pairs of this round; bottom-right ring: rounds cleared (both from the stored run).
            _pairsRingText = RingText(col.transform, "PairsRingText", NativeBox(130f, 889f, 100f, 44f));

            for (int i = 0; i < ChainRings; i++)
            {
                GameObject light = new GameObject("ChainLight_" + i, typeof(RectTransform), typeof(Image));
                light.transform.SetParent(col.transform, false);
                Image img = light.GetComponent<Image>();
                img.sprite = DiscSprite();
                img.color = new Color(0.35f, 0.85f, 0.95f, 0.10f);
                img.raycastTarget = false;
                Rect box = NativeBox(128f, ChainRingY[i], 24f, 24f);
                SetNorm(light.GetComponent<RectTransform>(), box.xMin, box.yMin, box.xMax, box.yMax);
                _chainLights.Add(img);
            }
            RefreshProgressColumn();
        }

        private void RingPlate(Transform parent, string name, string caption, float cx, float cy)
        {
            Image plate = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            plate.transform.SetParent(parent, false); plate.raycastTarget = false;
            Sprite plateArt = Resources.Load<Sprite>("UI/ExpeditionScreens3DV1/pieces/Plate_Name_Arch_Normal");      // CARDFIX: same carved plate as the route name plates, not a plain dark rectangle
            plate.sprite = plateArt; plate.preserveAspect = false; plate.color = plateArt != null ? Color.white : new Color(0.03f, 0.06f, 0.10f, 0.92f);
            Rect pr = NativeBox(cx, cy + 14f, 124f, 80f); SetNorm(plate.rectTransform, pr.xMin, pr.yMin, pr.xMax, pr.yMax);
            Text cap = UISharedFoundation.CreateText(plate.transform, "Caption", caption, UITextRole.Caption, TextAnchor.MiddleCenter, new Color(0.96f, 0.88f, 0.62f), true, new Vector2(110f, 26f));
            cap.fontSize = 16; cap.resizeTextForBestFit = false; cap.raycastTarget = false;
            SetNorm(cap.rectTransform, 0f, -0.36f, 1f, -0.02f);      // the caption sits just under the carved plate, the counter inside it
        }

        private Text RingText(Transform parent, string name, Rect box)
        {
            Text t = UISharedFoundation.CreateText(parent, name, string.Empty, UITextRole.Body, TextAnchor.MiddleCenter,
                new Color(0.80f, 0.95f, 0.90f), true, new Vector2(100f, 60f));
            t.fontSize = 24;
            t.fontStyle = FontStyle.Bold;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = false; t.fontSize = 24;      // R4: fixed size, never best-fit
            t.raycastTarget = false;
            UISharedFoundation.ApplyTextShadow(t);
            SetNorm(t.rectTransform, box.xMin, box.yMin, box.xMax, box.yMax);
            return t;
        }

        private void RefreshProgressColumn()
        {
            if (_state == null || _roundRingText == null) return;
            _roundRingText.text = _state.CurrentRound + "/" + MemoryExpedition.Rounds.Length;
            MemoryExpeditionRoundRules rules = MemoryExpedition.RulesForRound(_state.CurrentRound);
            int matchedPairs = 0;
            if (rules != null)
                for (int i = 0; i < rules.TileCount; i++)
                    if (MemoryExpedition.IsTileResolved(_state, i)) matchedPairs++;
            matchedPairs /= 2;
            // The chain of eight rings is the mistakes budget: lit = mistakes still available (it empties as mistakes are spent).
            int lit = Mathf.Clamp(_state.MistakesRemaining, 0, ChainRings);
            for (int i = 0; i < _chainLights.Count; i++)
                if (_chainLights[i] != null) _chainLights[i].color = i < lit ? new Color(0.35f, 0.95f, 0.85f, 0.95f) : new Color(0.35f, 0.85f, 0.95f, 0.10f);
            if (_pairsRingText != null) _pairsRingText.text = matchedPairs + "/" + (rules != null ? rules.Pairs : 0);
            if (_clearedRingText != null) _clearedRingText.text = _state.HighestRoundCleared + "/" + MemoryExpedition.Rounds.Length;
        }

        private void BuildHud()
        {
            GameObject hud = new GameObject("RunHud", typeof(RectTransform));
            hud.transform.SetParent(_canvasObj.transform, false);
            // Own plate: the shell's bottom bar (native 1672x941: x 245-900, y 830-898), not the top frame band.
            Rect hudBox = ExpeditionKit.Norm(480f, 932f, 450f, 83f); // the selection shell's bottom bar, left half (x 464-1447, y 924-1023)
            SetNorm(hud.GetComponent<RectTransform>(), hudBox.xMin, hudBox.yMin, hudBox.xMax, hudBox.yMax);

            // WH-47: the round line sits on its own painted plate on the shell bottom bar (one object: plate image, label child), shrunk to fit, never over a ring
            var plateGo = new GameObject("RoundPlate", typeof(RectTransform), typeof(Image));
            plateGo.transform.SetParent(hud.transform, false);
            Image roundPlate = plateGo.GetComponent<Image>();
            roundPlate.raycastTarget = false;
            roundPlate.color = Color.clear; // WH-56: no extra pill over the carved bar; the round counter lives in the left ring, the bar carries the cleared line
            SetNorm(plateGo.GetComponent<RectTransform>(), 0.04f, 0.1f, 0.96f, 0.9f);
            _roundText = UISharedFoundation.CreateText(plateGo.transform, "RoundLine", string.Empty,
                UITextRole.Body, TextAnchor.MiddleCenter, Color.white, true,
                new Vector2(700f, 36f));
            _roundText.fontSize = 22;
            _roundText.fontStyle = FontStyle.Bold;
            _roundText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _roundText.verticalOverflow = VerticalWrapMode.Truncate;
            _roundText.resizeTextForBestFit = true; _roundText.resizeTextMinSize = 18; _roundText.resizeTextMaxSize = 22;
            SetNorm(_roundText.rectTransform, 0.1f, 0.12f, 0.9f, 0.88f); // fully inside the plate border
        }

        // The shell (native 1672x941) has THREE arched windows separated by two pillars. Tiles sit inside the windows (inset from the frame
        // band, never across a pillar): columns are shared out over the windows by width. Rects are native shell pixels, top-left origin.
        private static readonly Rect[] ShellWindows =
        {
            // The approved selection shell (1920x1080): the three arched openings measured from its alpha channel, inset below the arch curves.
            new Rect(416f, 340f, 222f, 430f), new Rect(855f, 360f, 206f, 410f), new Rect(1280f, 340f, 220f, 430f),
        };
        private const float ShellW = 1920f, ShellH = 1080f, TileGapPx = 12f;

        /// <summary>How many tile columns each window gets (largest-remainder by window width, at least one each).</summary>
        public static int[] ColumnsPerWindow(int cols)
        {
            float total = 0f;
            foreach (Rect w in ShellWindows) total += w.width;
            var counts = new int[ShellWindows.Length];
            var remainder = new float[ShellWindows.Length];
            int used = 0;
            for (int i = 0; i < counts.Length; i++)
            {
                float ideal = cols * ShellWindows[i].width / total;
                counts[i] = Mathf.Max(1, Mathf.FloorToInt(ideal));
                remainder[i] = ideal - Mathf.Floor(ideal);
                used += counts[i];
            }
            while (used < cols)
            {
                int best = 0;
                for (int i = 1; i < counts.Length; i++) if (remainder[i] > remainder[best]) best = i;
                counts[best]++; remainder[best] = -1f; used++;
            }
            while (used > cols)
            {
                int most = 0;
                for (int i = 1; i < counts.Length; i++) if (counts[i] > counts[most]) most = i;
                counts[most]--; used--;
            }
            return counts;
        }

        /// <summary>Normalised (0-1, bottom-left origin) rect of one tile cell inside its window.</summary>
        private static Rect TileCell(int row, int col, int rows, int cols)
        {
            int[] perWindow = ColumnsPerWindow(cols);
            int window = 0, local = col;
            while (window < perWindow.Length - 1 && local >= perWindow[window]) { local -= perWindow[window]; window++; }
            Rect w = ShellWindows[window];
            float cw = w.width / perWindow[window], ch = w.height / rows;
            float x0 = w.x + local * cw + TileGapPx * 0.5f, y0 = w.y + row * ch + TileGapPx * 0.5f;
            float x1 = w.x + (local + 1) * cw - TileGapPx * 0.5f, y1 = w.y + (row + 1) * ch - TileGapPx * 0.5f;
            return Rect.MinMaxRect(x0 / ShellW, 1f - y1 / ShellH, x1 / ShellW, 1f - y0 / ShellH);
        }

        private static Sprite _cardBack, _disc;

        /// <summary>The face-down card: the right-hand framed emblem of the shell's own emblem atlas (thorn ring around a crystal).</summary>
        private static Sprite CardBack()
        {
            if (_cardBack != null) return _cardBack;
            Sprite atlas = MemoryExpeditionUiLibrary.Load("memory_expedition_route_emblems_atlas_v2_rgba");
            if (atlas == null || atlas.texture == null) return null;
            Texture2D tex = atlas.texture;
            float sx = tex.width / 1672f, sy = tex.height / 941f;
            _cardBack = Sprite.Create(tex, new Rect(1108f * sx, tex.height - 782f * sy, 508f * sx, 636f * sy), new Vector2(0.5f, 0.5f), 100f);
            return _cardBack;
        }

        private static Sprite DiscSprite()
        {
            if (_disc != null) return _disc;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x + 0.5f - n * 0.5f, dy = y + 0.5f - n * 0.5f;
                    float a = Mathf.Clamp01(n * 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            _disc = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return _disc;
        }

        private void BuildGrid()
        {
            _tileLabels.Clear();
            _tileButtons.Clear();
            _tileImages.Clear();
            Transform old = _canvasObj.transform.Find("TileGrid");
            if (old != null) TransientUiDestroy.Discard(old.gameObject);

            if (_state == null) return;
            MemoryExpeditionRoundRules rules = MemoryExpedition.RulesForRound(_state.CurrentRound);
            if (rules == null) return;

            GameObject grid = new GameObject("TileGrid", typeof(RectTransform));
            grid.transform.SetParent(_canvasObj.transform, false);
            SetNorm(grid.GetComponent<RectTransform>(), 0f, 0f, 1f, 1f);

            int rows = rules.Rows;
            int cols = rules.Columns;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int tileIndex = r * cols + c;
                    Rect cell = TileCell(r, c, rows, cols);

                    GameObject tile = new GameObject($"Tile_{tileIndex}", typeof(RectTransform), typeof(Image), typeof(Button));
                    tile.transform.SetParent(grid.transform, false);
                    Image img = tile.GetComponent<Image>();
                    // Not ApplyFramedPanel: this is a near-square memory-match tile, not a wide
                    // row - the real ListRow/ContentPanel art's border insets are proportioned
                    // for a wide/thin or large shape and would deform below the manifest's own
                    // minimum-rect floors at this tile's real size. Token color only.
                    // Face-down card back (art from the shell's emblem atlas) instead of a flat dark rectangle.
                    Sprite back = CardBack();
                    img.sprite = back;
                    img.preserveAspect = true;
                    img.color = back != null ? Color.white : UIFrozenTokens.ColorPanel;
                    Button btn = tile.GetComponent<Button>();
                    btn.targetGraphic = img;
                    // None, not Unity's default ColorTint - no ApplyXActionButton helper is called
                    // for this tile (token color only, see comment above). Safe to cache a static
                    // base color here: RefreshTiles only ever mutates the child label's text, never
                    // this tile's own Image.color, so nothing external fights the controller for it.
                    btn.transition = Selectable.Transition.None;
                    _tileButtons.Add(btn);
                    tile.AddComponent<InteractionStateController>().Tier = UIDesignTokens.FrameTier.Tier3Utility;
                    int captured = tileIndex;
                    btn.onClick.AddListener(() => TapTile(captured));
                    RectTransform tileRect = tile.GetComponent<RectTransform>();
                    SetNorm(tileRect, cell.xMin, cell.yMin, cell.xMax, cell.yMax);

                    // Real resolved size, not a formula assuming a fixed 1920x1080 canvas (CC
                    // 2026-08-27, "800x800 @ (200,200)" was found identical at three call sites -
                    // a scrim's parent must be measured, not assumed. An earlier attempt at this
                    // fix computed from a hardcoded 1920x1080 literal and was WRONG by exactly the
                    // canvas's own real-vs-assumed scale ratio - .rect is the actual resolved size
                    // right now, correct regardless of what the canvas turns out to be.
                    //
                    // MEMORY-EXPEDITION-OVERLAP-FIX-001: position must be Vector2.zero, not
                    // tileSize*0.5f. AddLocalGradientScrim's scrim container always stretches to
                    // exactly match its parent (this tile) and is centered at the CONTAINER's own
                    // local origin regardless of the tile's own pivot - so anchoredPosition=zero
                    // is already the tile's true center. Passing tileSize*0.5f as the position
                    // shifted every tile's two decorative scrims by half a tile's width/height
                    // toward its top-right corner, spilling into the neighboring tile above/right
                    // - and for the top row, into Btn_Back's own corner zone
                    // (MemoryExpeditionLayoutTests.MemoryExpedition_NeverDrawsArtOnTopOfAnInteractiveControl,
                    // measured: a 94.21x96.26 GradientScrim at (166.40, 342.40) overlapping
                    // Btn_Back at (30.00, 428.00, 160.00, 56.00)).
                    // The two per-tile gradient scrims that used to sit here rendered as a black square
                    // behind every face (a card-back with a hole in it) and carried no contrast the
                    // white shadowed face text needs. The tile's own state colour (RefreshTiles) is the
                    // face now.
                    GameObject fillGo = new GameObject("StateFill", typeof(RectTransform), typeof(Image));
                    fillGo.transform.SetParent(tile.transform, false);
                    SetNorm(fillGo.GetComponent<RectTransform>(), 0f, 0f, 1f, 1f);
                    Image fill = fillGo.GetComponent<Image>();
                    fill.sprite = CardBack();
                    fill.preserveAspect = true;
                    fill.color = TileHiddenColor;
                    fill.raycastTarget = false;
                    _tileImages.Add(fill);
                    Text label = UISharedFoundation.CreateText(tile.transform, "Face", "?",
                        UITextRole.Title, TextAnchor.MiddleCenter, Color.white, true,
                        new Vector2(80f, 80f));
                    label.fontSize = 28;
                    UISharedFoundation.ApplyTextShadow(label);
                    SetNorm(label.rectTransform, 0.1f, 0.1f, 0.9f, 0.9f);
                    _tileLabels.Add(label);
                }
            }

            RefreshTiles();
        }

        // WH-91: Memory Expedition is the Tree of Knowledge route picker, not a tile-flip game.
        private void BuildRoutePicker()
        {
            _tileLabels.Clear(); _tileButtons.Clear(); _tileImages.Clear();
            GameObject routes = new GameObject("TreeOfKnowledgeRoutes", typeof(RectTransform));
            routes.transform.SetParent(_canvasObj.transform, false);
            SetNorm(routes.GetComponent<RectTransform>(), 0f, 0f, 1f, 1f);
            string[] names = { StringTable.T("memoryexpeditionpresenter.available", "AVAILABLE"), StringTable.T("memoryexpeditionpresenter.locked", "LOCKED"), StringTable.T("memoryexpeditionpresenter.empty", "EMPTY") };
            string[] states = { "Normal", "Locked", "Normal" };
            // Leave the 20..260 px state column clear and reserve the right detail column.
            float[] xs = { 520f, 900f, 1280f };
            for (int i = 0; i < 3; i++)
            {
                string state = states[i];
                GameObject arch = new GameObject("RouteArch_" + i, typeof(RectTransform), typeof(Image));
                arch.transform.SetParent(routes.transform, false);
                SetNorm(arch.GetComponent<RectTransform>(), (xs[i] - 180f) / ShellW, 0.23f, (xs[i] + 180f) / ShellW, 0.82f);
                Image archImage = arch.GetComponent<Image>();
                archImage.sprite = Resources.Load<Sprite>("UI/ExpeditionScreens3DV1/pieces/Arch_Frame_" + state);
                archImage.preserveAspect = false; archImage.color = Color.white; archImage.raycastTarget = true;
                Button routeButton = arch.AddComponent<Button>();
                routeButton.targetGraphic = archImage;
                routeButton.transition = Selectable.Transition.None;
                routeButton.onClick.AddListener(ShowRouteDetailsForCapture);
                Image medallion = KitImage(routes.transform, "StateMedallion_" + i, Resources.Load<Sprite>("UI/ExpeditionScreens3DV1/pieces/Row_Route_" + (i == 0 ? "Available" : i == 1 ? "Locked" : "Empty")));
                SetNorm(medallion.rectTransform, (xs[i] - 50f) / ShellW, 0.205f, (xs[i] + 50f) / ShellW, 0.255f);
                GameObject plate = new GameObject("RouteName", typeof(RectTransform), typeof(Image));
                plate.transform.SetParent(routes.transform, false);
                SetNorm(plate.GetComponent<RectTransform>(), (xs[i] - 150f) / ShellW, 0.75f, (xs[i] + 150f) / ShellW, 0.84f);
                Image plateImage = plate.GetComponent<Image>();
                plateImage.sprite = Resources.Load<Sprite>("UI/ExpeditionScreens3DV1/pieces/Plate_Name_Arch_" + state);
                plateImage.preserveAspect = false; plateImage.color = Color.white;
                Text name = UISharedFoundation.CreateText(plate.transform, "Text", StringTable.F("memoryexpeditionpresenter.route", "ROUTE {0}  {1}", (i + 1), names[i]), UITextRole.Body, TextAnchor.MiddleCenter, Color.white, true, new Vector2(260f, 36f));
                name.fontSize = 16; SetNorm(name.rectTransform, 0.05f, 0.15f, 0.95f, 0.85f);
                for (int n = 0; n < 5; n++)
                {
                    GameObject node = new GameObject("RouteNode_" + i + "_" + n, typeof(RectTransform), typeof(Image));
                    node.transform.SetParent(routes.transform, false);
                    SetNorm(node.GetComponent<RectTransform>(), (xs[i] - 30f) / ShellW, (0.31f + n * 0.095f), (xs[i] + 30f) / ShellW, (0.31f + n * 0.095f) + 0.055f);
                    Image nodeImage = node.GetComponent<Image>();
                    nodeImage.sprite = Resources.Load<Sprite>("UI/ExpeditionScreens3DV1/pieces/Round_Frame_" + (i == 0 && n == 0 ? "Available" : i == 1 ? "Locked" : "Normal"));
                    nodeImage.preserveAspect = false; nodeImage.color = Color.white; nodeImage.raycastTarget = false;
                }
            }
            string[] routeStates = { "Available", "Locked", "Empty", "Loading", "Error" };
            // CARDFIX: the Error/Loading/Empty/Locked/Available rows are a developer state legend; the player only sees the real per-route chips above. Debug flag only.
            for (int si = 0; si < (ShowDebugStateLegend ? routeStates.Length : 0); si++)
            {
                Image row = KitImage(routes.transform, "StateRow_" + routeStates[si], Resources.Load<Sprite>("UI/ExpeditionScreens3DV1/pieces/Row_Route_" + routeStates[si]));
                row.preserveAspect = false; SetNorm(row.rectTransform, 0.015f, 0.18f + si * 0.105f, 0.19f, 0.27f + si * 0.105f);
                {   // R4: every route row says what it is
                    Image lp = new GameObject("RowLabelPlate", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    lp.transform.SetParent(row.transform, false); lp.color = new Color(0.03f, 0.06f, 0.10f, 0.85f); lp.raycastTarget = false; SetNorm(lp.rectTransform, 0.10f, 0.22f, 0.70f, 0.78f);
                    Text rl = UISharedFoundation.CreateText(lp.transform, "Label", routeStates[si].ToUpperInvariant(), UITextRole.Caption, TextAnchor.MiddleCenter, new Color(0.96f, 0.92f, 0.80f), true, new Vector2(150f, 30f));
                    rl.fontSize = 16; rl.resizeTextForBestFit = false; rl.raycastTarget = false; SetNorm(rl.rectTransform, 0f, 0f, 1f, 1f);
                }
            }
            Image details = KitImage(routes.transform, "Panel_Route_Details", Resources.Load<Sprite>("UI/ExpeditionScreens3DV1/pieces/Panel_Route_Details"));
            details.preserveAspect = false; details.color = Color.white; SetNorm(details.rectTransform, 0.77f, 0.18f, 0.985f, 0.34f);
            _routeDetailsPanel = details.gameObject; _routeDetailsPanel.SetActive(false);
            Image result = KitImage(routes.transform, "Panel_Route_Result", Resources.Load<Sprite>("UI/ExpeditionScreens3DV1/pieces/Panel_Route_Result"));
            result.preserveAspect = false; result.color = Color.white; SetNorm(result.rectTransform, 0.77f, 0.37f, 0.985f, 0.53f);
            _routeResultPanel = result.gameObject; _routeResultPanel.SetActive(false);
            if (ShowDebugStateLegend)      // CARDFIX: the empty heading bar under the title carried no text; debug only
            {
                Image progress = new GameObject("RouteProgress", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                progress.transform.SetParent(routes.transform, false); SetNorm(progress.rectTransform, 0.30f, 0.86f, 0.70f, 0.92f);
                progress.sprite = Resources.Load<Sprite>("UI/ExpeditionScreens3DV1/pieces/Row_Progress_Wide"); progress.preserveAspect = false; progress.color = Color.white;
            }
        }

        private static Image KitImage(Transform parent, string name, Sprite sprite)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>(); image.sprite = sprite; image.color = Color.white; image.raycastTarget = false;
            return image;
        }

        private void BuildClaimBar()
        {
            GameObject bar = new GameObject("ClaimBar", typeof(RectTransform));
            bar.transform.SetParent(_canvasObj.transform, false);
            Rect claimBox = ExpeditionKit.Norm(950f, 932f, 482f, 83f); // the selection shell's bottom bar, right half
            SetNorm(bar.GetComponent<RectTransform>(), claimBox.xMin, claimBox.yMin, claimBox.xMax, claimBox.yMax);

            GameObject claim = new GameObject("Btn_Claim", typeof(RectTransform), typeof(Image), typeof(Button));
            claim.transform.SetParent(bar.transform, false);
            Image img = claim.GetComponent<Image>();
            HomeV3UiLibrary.ApplyPrimaryActionButton(claim.GetComponent<Button>(), img);
            _claimButton = claim.GetComponent<Button>();
            _claimButton.onClick.AddListener(() => ClaimRewards());
            SetNorm(claim.GetComponent<RectTransform>(), 0f, 0f, 1f, 1f);
            _claimLabel = UISharedFoundation.CreateText(claim.transform, "Text", ClaimLabelText, UITextRole.Body,
                TextAnchor.MiddleCenter, Color.white, true, new Vector2(320f, 40f));
            _claimLabel.fontSize = 24;
            _claimLabel.fontStyle = FontStyle.Bold;
            _claimLabel.raycastTarget = false;
            UISharedFoundation.StretchFull(_claimLabel.rectTransform);
            claim.AddComponent<InteractionStateController>().Tier = UIDesignTokens.FrameTier.Tier1Hero;
        }

        private MemoryExpeditionTapResult TapTile(int tileIndex)
        {
            PlayerProfile profile = SaveManager.SaveData;
            MemoryExpeditionTapResult result = MemoryExpeditionService.TapTile(profile, tileIndex, NowUtc());
            _state = profile?.ToMemoryExpeditionState();
            if (profile != null)
                SaveManager.Save();

            // Round advance rebuilds the grid (size may change).
            if (result.Status == MemoryExpeditionTapStatus.RoundCleared && !result.RunOver)
                BuildGrid();
            else
                RefreshTiles();

            RefreshHud();
            if (!string.IsNullOrEmpty(result.Message))
                SetStatus(result.Message);
            else
                SetStatus(StatusFor(result.Status));
            return result;
        }

        private MemoryExpeditionClaimResult ClaimRewards()
        {
            PlayerProfile profile = SaveManager.SaveData;
            MemoryExpeditionClaimResult result = MemoryExpeditionService.ClaimRewards(profile, NowUtc());
            _state = profile?.ToMemoryExpeditionState();
            if (profile != null)
                SaveManager.Save();
            RefreshHud();
            SetStatus(result.Message ?? result.Status.ToString());
            return result;
        }

        /// <summary>Reflects the stored run in the controls: once the run is over the tiles stop looking
        /// live, and once rewards are claimed the Claim control says so instead of offering a second
        /// (already-rejected) claim. Purely presentational - the service still owns every rule.</summary>
        private void RefreshRunControls()
        {
            if (_state == null) return;
            bool over = IsRunOver();
            foreach (Button b in _tileButtons)
                if (b != null) b.interactable = !over;
            // Tiles use Transition.None, so a disabled tile would look identical - dim the face too.
            foreach (Text face in _tileLabels)
                if (face != null) face.color = over ? new Color(0.62f, 0.62f, 0.66f, 1f) : Color.white;

            bool claimable = over && !_state.RewardClaimed;
            if (_claimButton != null)
            {
                _claimButton.interactable = claimable;
                _claimButton.gameObject.SetActive(claimable);
            }
            if (_claimLabel != null) _claimLabel.text = ClaimLabelText;
        }

        private void RefreshHud()
        {
            RefreshProgressColumn();
            RefreshRunControls();
            if (_roundText == null || _state == null) return;
            string fail = _state.RunFailed ? " · " + StringTable.T("memoryexpeditionpresenter.failed", "FAILED") : string.Empty;
            string claimed = _state.RewardClaimed ? " · " + StringTable.T("memoryexpeditionpresenter.claimed", "CLAIMED") : string.Empty;
            _roundText.text =
                $"Cleared {_state.HighestRoundCleared}/{MemoryExpedition.Rounds.Length}{fail}{claimed}";
        }

        private void RefreshTiles()
        {
            if (_state == null || _tileLabels.Count == 0) return;
            MemoryExpeditionRoundRules rules = MemoryExpedition.RulesForRound(_state.CurrentRound);
            if (rules == null) return;
            int[] layout = MemoryExpedition.LayoutFor(_state.Seed, _state.CurrentRound);

            for (int i = 0; i < _tileLabels.Count && i < rules.TileCount; i++)
            {
                Text label = _tileLabels[i];
                if (label == null) continue;
                bool revealed = MemoryExpedition.IsTileResolved(_state, i);
                bool selected = _state.FirstSelectedTile == i;
                if (revealed || selected)
                    label.text = layout[i].ToString();
                else
                    label.text = "?";
                // The tile itself says which state it is in: face-down, picked, or matched.
                if (i < _tileImages.Count && _tileImages[i] != null)
                    _tileImages[i].color = revealed ? TileMatchedColor : selected ? TileSelectedColor : TileHiddenColor;
            }
        }

        private static string StatusFor(MemoryExpeditionTapStatus status) => status switch
        {
            MemoryExpeditionTapStatus.FirstTileSelected => StringTable.T("memoryexpeditionpresenter.pick_a_second_tile", "Pick a second tile."),
            MemoryExpeditionTapStatus.Matched => StringTable.T("memoryexpeditionpresenter.match", "Match!"),
            MemoryExpeditionTapStatus.Mismatched => "Mismatch.",
            MemoryExpeditionTapStatus.RoundCleared => StringTable.T("memoryexpeditionpresenter.round_cleared", "Round cleared."),
            MemoryExpeditionTapStatus.RunFailed => StringTable.T("memoryexpeditionpresenter.run_failed", "Run failed."),
            _ => status.ToString(),
        };

        private void SetStatus(string message)
        {
            if (_statusText != null)
                _statusText.text = message ?? string.Empty;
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
            _tileLabels.Clear();
            _tileButtons.Clear();
            _tileImages.Clear();
            _claimButton = null;
            _claimLabel = null;
            _statusText = null;
            _roundText = null;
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
