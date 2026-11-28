using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Data;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.UI
{
    public class DeckCardData
    {
        public string id;
        public string cardName;
        public string archetype;
        public int cost;
        public int attack;
        public int health;
        public int evolutionStep;
        public string artPath;
        public CardElement element;
        public int rarity;

        public DeckCardData(string id, string name, string archetype, int cost, int atk, int hp, string artPath, int evolutionStep = 0)
        {
            this.id = id;
            this.cardName = name;
            this.archetype = archetype;
            this.cost = cost;
            this.attack = atk;
            this.health = hp;
            this.evolutionStep = evolutionStep;
            this.artPath = artPath;
        }
    }

    /// <summary>Pure v1 deck-builder rules and viewport calculations.  The presenter owns only
    /// binding; these methods are deliberately independent of uGUI so the deck rules stay easy
    /// to verify without opening a scene.</summary>
    public static class DeckBuilderSpec
    {
        public const int DeckSize = 10;

        public static bool IsValidDeck(IReadOnlyList<DeckCardData> cards, int capacity = DeckSize)
        {
            if (cards == null || cards.Count != capacity) return false;
            var ids = new HashSet<string>();
            for (int i = 0; i < cards.Count; i++)
                if (cards[i] == null || string.IsNullOrEmpty(cards[i].id) || !ids.Add(cards[i].id)) return false;
            return true;
        }

        public static List<DeckCardData> AutoFill(IEnumerable<DeckCardData> owned, int capacity = DeckSize)
        {
            var result = new List<DeckCardData>();
            if (owned == null || capacity <= 0) return result;
            foreach (DeckCardData card in owned.Where(c => c != null).OrderByDescending(c => c.attack + c.health).ThenBy(c => c.cost).ThenBy(c => c.cardName))
            {
                if (result.Any(c => c.id == card.id)) continue;
                result.Add(card);
                if (result.Count == capacity) break;
            }
            return result;
        }

        /// <summary>Returns the bounded number of reusable cells.  It is independent of the
        /// collection size, so a 500-card collection never creates 500 GameObjects.</summary>
        public static int VisibleCellCount(int cardCount, int columns, int visibleRows, int bufferRows = 1)
        {
            if (cardCount <= 0 || columns <= 0 || visibleRows <= 0) return 0;
            return Mathf.Min(cardCount, columns * (visibleRows + Mathf.Max(0, bufferRows)));
        }

        public static List<DeckCardData> FilterAndSort(IEnumerable<DeckCardData> source, CardElement? element, string sort)
        {
            IEnumerable<DeckCardData> q = source ?? Enumerable.Empty<DeckCardData>();
            if (element.HasValue) q = q.Where(c => c != null && c.element == element.Value);
            if (string.Equals(sort, "cost", System.StringComparison.OrdinalIgnoreCase)) q = q.OrderBy(c => c.cost);
            else if (string.Equals(sort, "atk", System.StringComparison.OrdinalIgnoreCase)) q = q.OrderByDescending(c => c.attack);
            else if (string.Equals(sort, "hp", System.StringComparison.OrdinalIgnoreCase)) q = q.OrderByDescending(c => c.health);
            else if (string.Equals(sort, "rarity", System.StringComparison.OrdinalIgnoreCase)) q = q.OrderByDescending(c => c.rarity);
            return q.ToList();
        }

        public static List<DeckCardData> FilterAndSort(IEnumerable<DeckCardData> source, IReadOnlyCollection<string> deckIds, bool inDeckOnly, CardElement? element, string sort)
        {
            HashSet<string> ids = new HashSet<string>(deckIds ?? System.Array.Empty<string>());
            IEnumerable<DeckCardData> filtered = (source ?? Enumerable.Empty<DeckCardData>())
                .Where(c => c != null && (!inDeckOnly || ids.Contains(c.id)));      // CC13: the pool shows EVERY owned card by default (the player must never face an empty pool); IN DECK narrows it to the deck
            return FilterAndSort(filtered, element, sort);
        }
    }

    public partial class DeckBuilderPresenter : MonoBehaviour
    {
        public const float FormationPlaqueWidthForTests = 168f;      // CR-622: Plaque_Lane_* art is about 2.4:1 (359 x 149); CR-1210: 154 x 64 so the plaque stands clear above the top slot cards and the Avatar block
        /// <summary>The lane plaques stand inside the 48 px safe margin.</summary>
        public const float PlaqueLeft = 48f, PlaqueCaptionWidth = 104f, PlaqueMinX = 24f;      // the bonus caption stays left of the board edge (x 155): two lines at 18 px
        private GameObject canvasObj;
        private System.Action onBackToHomeAction;
        private System.Action onOpenCollectionAction;

        private PlayerProfile profile;
        private CardDatabase cardDatabase;
        private int deckSizeLimit = PlayerEmpireData.DeckSlotsForBarracksLevel(1);

        private readonly List<DeckCardData> ownedCollectionCards = new List<DeckCardData>();
        private readonly Dictionary<string, DeckCardData> ownedCardsById = new Dictionary<string, DeckCardData>();
        private readonly List<DeckCardData> activeDeck = new List<DeckCardData>();
        private MetagameWalletStrip walletStrip;
        public MetagameWalletStrip WalletStripForTests => walletStrip;
        private Transform collectionGridTransform;
        private ScrollRect collectionScroll;
        private readonly List<GameObject> collectionCellPool = new List<GameObject>();
        private const int CollectionColumns = 5, CollectionVisibleRows = 3, CollectionBufferRows = 1;
        private CardElement? _elementFilter;
        private bool _showInDeck;
        private int _sortMode;
        private int _rarityOnlyForTests;      // P2677: 0 = off; a test shows only this rarity in the owned list so a Rare card is in the visible window
        public void ShowOnlyRarityForTests(int rarity) { _rarityOnlyForTests = rarity; RefreshCollectionCells(); }
        private List<DeckCardData> OnlyTestRarity(List<DeckCardData> list) => _rarityOnlyForTests > 0 ? list.Where(c => c.rarity == _rarityOnlyForTests).ToList() : list;
        private static readonly string[] DeckSortModes = { "cost", "atk", "hp", "rarity" };
        private Transform deckListTransform;
        private Text collectionEmptyText;
        private Text deckEmptyText;
        private Text deckStatusText;
        private Button confirmDeckButton;
        private Button recommendedDeckButton;
        private string entryStatusOverride;

        /// <summary>Soft first-open / incomplete-deck guidance — Campaign and To Battle need a confirmed deck.
        /// Literal kept for EditMode Soft asserts; live status uses <see cref="FormatConfirmedDeckRequiredGuidance"/>.</summary>
        public static string ConfirmedDeckRequiredGuidance =>
            StringTable.T("deckbuilderpresenter.confirm_and_save_a_deck_before_campa", "Confirm and save a deck before Campaign or a battle.");

        public static string FormatConfirmedDeckRequiredGuidance(int deckSlots) =>
            $"Confirm and save a {deckSlots}-card deck before Campaign or a battle.";

        public Text DeckStatusTextForTests => deckStatusText;

        /// <summary>entryStatusMessage: an optional one-time message shown on the existing status
        /// surface (deckStatusText) instead of the normal GetConfirmStatusText() readout, for a
        /// caller that redirected the player here for a specific reason - currently Home's "To
        /// Battle" gate, which needs to say why Deck Builder opened rather than Battle. Not a new
        /// status surface: BuildUI/UpdateDeckUIState still own deckStatusText, and the very next
        /// deck edit (add/remove a card) replaces this override with the normal readout, same as
        /// it always has.</summary>
        public void Initialize(System.Action onBackToHome, string entryStatusMessage = null,
            System.Action onOpenCollection = null, bool startOnFormation = false)
        {
            _startOnFormation = startOnFormation;
            this.onBackToHomeAction = onBackToHome;
            this.onOpenCollectionAction = onOpenCollection;
            this.entryStatusOverride = entryStatusMessage;

            LoadProfileState();
            LoadOwnedCollectionCards();
            LoadSavedDeck();
            LoadSecondDeck();
            BuildUI();
            if (_startOnFormation) ShowFormationTab();

            // Landing state for a redirect ("you need a deck to play"): when the player has no working deck yet but does
            // own cards, stage the recommended deck as an UNCONFIRMED draft so the screen opens full with Confirm one tap
            // away, instead of a mostly empty panel. Nothing is saved until the player confirms; the status copy is unchanged.
            if (!string.IsNullOrEmpty(entryStatusOverride) && activeDeck.Count == 0 && ownedCollectionCards.Count > 0)
            {
                ApplyRecommendedDeck();
            }
            if (startOnFormation) MyriadOfDragons.UI.GuidedTutorial.MetagameCoachMarks.ShowIfFirst(canvasObj, "lineup");

            if (!string.IsNullOrEmpty(entryStatusOverride) && deckStatusText != null)
            {
                deckStatusText.text = entryStatusOverride;
            }
        }

        /// <summary>Exposed for tests: builds a deck from the given owned card ids and saves
        /// it - the same effect as tapping each card in the collection panel and then Confirm/
        /// Save, without needing to simulate UI Button clicks (which EditMode tests have no way
        /// to do). Reuses the real, private AddCardToDeck/ConfirmDeck path exactly as the UI
        /// does, including CanAddCard's own ownership/uniqueness/capacity checks - an id that
        /// isn't owned or is already in the deck is silently skipped, same as a real tap on an
        /// already-added or unowned card would be.</summary>
        public void SetAndConfirmDeckForTests(IEnumerable<string> cardIds)
        {
            activeDeck.Clear();
            foreach (string cardId in cardIds)
            {
                if (ownedCardsById.TryGetValue(cardId, out DeckCardData card))
                {
                    AddCardToDeck(card);
                }
            }

            ConfirmDeck();
        }

        private void LoadProfileState()
        {
            profile = SaveManager.SaveData;
            if (profile == null)
            {
                deckSizeLimit = PlayerEmpireData.DeckSlotsForBarracksLevel(1);
                return;
            }

            profile.ApplyDataToEmpire();
            if (profile.Empire != null && profile.Empire.DeckSlotCount > 0)
            {
                deckSizeLimit = profile.Empire.DeckSlotCount;
            }
            else
            {
                deckSizeLimit = PlayerEmpireData.DeckSlotsForBarracksLevel(1);
            }
        }

        private void LoadOwnedCollectionCards()
        {
            ownedCollectionCards.Clear();
            ownedCardsById.Clear();

            if (profile == null)
            {
                return;
            }

            if (Application.isPlaying && CollectionPresenter.CountOwnedCards(profile) == 0 && GameBootstrap.Instance != null) GameBootstrap.Instance.EnsureOwnedCardsForScreens();      // CR-583
            cardDatabase = EnsureCardDatabase();
            HashSet<string> seenIds = new HashSet<string>();

            if (profile.UsesCollectionV1 && profile.cardProgression != null)
            {
                foreach (CardProgressionRecord record in profile.cardProgression)
                {
                    if (record == null || string.IsNullOrEmpty(record.cardId) || record.copyCount < 1)
                    {
                        continue;
                    }

                    TryAddOwnedCardById(record.cardId, seenIds);
                }

                return;
            }

            if (profile.cardCollection == null)
            {
                return;
            }

            foreach (string cardId in profile.cardCollection)
            {
                TryAddOwnedCardById(cardId, seenIds);
            }
        }

        private void TryAddOwnedCardById(string cardId, HashSet<string> seenIds)
        {
            if (string.IsNullOrEmpty(cardId) || !seenIds.Add(cardId))
            {
                return;
            }

            Card resolved = cardDatabase != null ? cardDatabase.GetCard(cardId) : null;
            if (resolved == null)
            {
                return;
            }

            int evolutionStep = EvolutionStatBonus.StepOf(profile, resolved.Id);
            (int adjustedAttack, int adjustedHealth) = EvolutionStatBonus.Adjusted(resolved, evolutionStep);
            ownedCollectionCards.Add(new DeckCardData(
                resolved.Id,
                resolved.DisplayName,
                resolved.Class.ToString(),
                resolved.ResourceCost,
                adjustedAttack,
                adjustedHealth,
                resolved.ResourcePath(), evolutionStep));
            DeckCardData added = ownedCollectionCards[ownedCollectionCards.Count - 1];
            added.element = resolved.Element;
            added.rarity = resolved.Rarity;

            DeckCardData owned = ownedCollectionCards[ownedCollectionCards.Count - 1];
            owned.element = resolved.Element;
            owned.rarity = resolved.Rarity;

            ownedCardsById[resolved.Id] = ownedCollectionCards[ownedCollectionCards.Count - 1];
        }

        private void LoadSavedDeck()
        {
            activeDeck.Clear();

            if (profile == null || profile.activeDeckCardIds == null)
            {
                return;
            }

            HashSet<string> seenIds = new HashSet<string>();
            foreach (string cardId in profile.activeDeckCardIds)
            {
                if (string.IsNullOrEmpty(cardId) || !seenIds.Add(cardId))
                {
                    continue;
                }

                if (!ownedCardsById.TryGetValue(cardId, out DeckCardData card))
                {
                    continue;
                }

                activeDeck.Add(card);
                if (activeDeck.Count >= deckSizeLimit)
                {
                    break;
                }
            }
        }

        private CardDatabase EnsureCardDatabase()
        {
            if (cardDatabase != null)
            {
                return cardDatabase;
            }

            if (CardDatabase.Instance != null)
            {
                cardDatabase = CardDatabase.Instance;
                return cardDatabase;
            }

            GameObject databaseObject = new GameObject("DeckBuilderCardDatabase");
            cardDatabase = databaseObject.AddComponent<CardDatabase>();
            cardDatabase.Initialize();
            return cardDatabase;
        }

        private void BuildUI()
        {
            TeardownUI();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();

            canvasObj = new GameObject("DeckBuilderCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObj.AddComponent<CanvasGroup>();
            canvasObj.AddComponent<UITransitionDriver>().Begin(true, false);
            ScreenMotion.Attach(canvasObj.transform, AmbientPreset.WarmDust);
            MotionKitDepth.Attach(canvasObj.transform);
            canvasObj.transform.SetParent(transform, false);
            Canvas canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = UISharedFoundation.MatchWidthOrHeight;

            // ONE backdrop: the tab's own Cards3DV1 deck library (DeckShellKit.BindBackdrop); the flat token colour only shows if the sprite is missing
            GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgObj.transform.SetParent(canvasObj.transform, false);
            Image bgImg = bgObj.GetComponent<Image>();
            bgImg.color = UIFrozenTokens.ColorBackground;
            // The full-screen shell must own otherwise-empty taps so they cannot fall through
            // to the Home/Empire canvas that remains underneath this screen.
            bgImg.raycastTarget = true;
            SetNormalizedRect(bgObj.GetComponent<RectTransform>(), 0f, 0f, 1f, 1f);
            DeckShellKit.BindBackdrop(bgImg, DeckShellTab.Collection);

            // the header band (0,0,1920,96) is the container of the shell tabs and carries nothing of its own: the tab strip is the header
            GameObject topBar = new GameObject("HeaderBar", typeof(RectTransform), typeof(Image));
            topBar.transform.SetParent(canvasObj.transform, false);
            Image topBarBg = topBar.GetComponent<Image>();
            topBarBg.sprite = null;
            topBarBg.color = new Color(0f, 0f, 0f, 0f);
            topBarBg.raycastTarget = false; // decorative; no control is parented to it
            SetScreenRectFromTopLeftPixels(topBar.GetComponent<RectTransform>(), 0f, 0f, 1920f, 96f); // V3 handoff header (0,0,1920,96)

            // D42 shell: CARDS (Collection) / FORMATION (the existing pre-battle formation entry) / DECK (this screen, selected).
            BuildShellTabs(DeckShellTab.Collection);

            BuildCollectionPanel();
            BuildDeckPanel();
            BuildDeckSummary();
            BuildActionRail();
            UiMotionKit.AddPress(canvasObj.transform);
            UiMotionKit.AddGlowToButtons(canvasObj.transform, "Btn_SaveFormation", "Btn_Confirm");
            UiMotionKit.AddGlare(canvasObj.transform, "CardTile_", "DeckSlot_");
            UiMotionKit.AddPopIn(canvasObj);

            foreach (Text lt in canvasObj.GetComponentsInChildren<Text>(true))
            {   // R4: best fit shrank the Deck plate labels to 7-10 px in the owner view; they are fixed 18 / 20 px (the plates are wide enough)
                string ln = lt.name, parent = lt.transform.parent != null ? lt.transform.parent.name : string.Empty;
                int fs = (ln == "T_label" && (parent == "HeaderPlate" || parent == "SortCards" || parent.StartsWith("DeckTab_"))) ? 18 : 0;      // the AUTO-FILL / SAVE DECK labels stay best-fit: a fixed size made them draw tiny
                if (fs > 0)
                {   // the action-rail button labels sit under a scaled parent: compensate so the DRAWN size is 20 px
                    float rel = Mathf.Max(0.1f, lt.rectTransform.lossyScale.x / Mathf.Max(0.0001f, canvasObj.transform.lossyScale.x));
                    lt.resizeTextForBestFit = false; lt.fontSize = Mathf.RoundToInt(fs / rel);
                }
            }
            // R4-17: no wallet strip on Formation or Deck (owner round 4: it floated over the hand tray and the buttons); `walletStrip` stays null and every use is null-guarded.
            RefreshAllUI();
        }

        /// <summary>Columns that actually fit the grid's real width, so the grid fills its surface instead of leaving a
        /// fixed 4/2-column strip with dead space beside it.</summary>
        private static int FittedColumns(float availableWidthPx, GridLayoutGroup grid)
        {
            float cell = Mathf.Max(1f, grid.cellSize.x + grid.spacing.x);
            float usable = availableWidthPx - grid.padding.left - grid.padding.right + grid.spacing.x;
            return Mathf.Max(1, Mathf.FloorToInt(usable / cell));
        }

        // ---- D44 (MS-29): the FORMATION tab is a deck summary + launcher into the EXISTING pre-battle formation screen (no lane board is embedded here) ----
        private bool _startOnFormation;
        private Transform _shellTabsHost;
        private GameObject _formationRoot;

        private void BuildShellTabs(DeckShellTab selected)
        {
            if (_shellTabsHost != null) DestroyImmediate(_shellTabsHost.gameObject);
            _shellTabsHost = DeckShellKit.BuildTabs(canvasObj.transform, selected,
                () => { if (onOpenCollectionAction == null) return; TeardownUI(); onOpenCollectionAction.Invoke(); },
                selected == DeckShellTab.Formation ? (UnityEngine.Events.UnityAction)null : ShowFormationTab,
                selected == DeckShellTab.Collection ? (UnityEngine.Events.UnityAction)null : ShowCollectionTab);
        }

        private void SetBackdropAccent(DeckShellTab tab)
        {
            Transform bg = canvasObj != null ? canvasObj.transform.Find("Background") : null;
            if (bg != null) DeckShellKit.BindBackdrop(bg.GetComponent<Image>(), tab);
        }

        private void SetCollectionViewActive(bool active)
        {
            foreach (string n in new[] { "CollectionPanel", "DeckPanel", "DeckSummary", "ActionRail", "Btn_Back_Rail" })
            {
                Transform t = canvasObj != null ? canvasObj.transform.Find(n) : null;
                // The shared Back is a canvas-level control (Btn_Back_Rail) and stays live; the rail's AUTO-FILL / CONFIRM belong to the Deck tab only.
                if (t != null && n != "Btn_Back_Rail") t.gameObject.SetActive(active);
            }
        }

        public void ShowCollectionTab()
        {
            if (canvasObj == null) return;
            if (_formationRoot != null) { DestroyImmediate(_formationRoot); _formationRoot = null; }
            SetCollectionViewActive(true);
            SetBackdropAccent(DeckShellTab.Collection);
            BuildShellTabs(DeckShellTab.Collection);
        }

        // ---- MS-41 (D64): the FORMATION tab is an embedded 3x3 PREVIEW board (rows Front / Middle / Back, three slots each, the battle's lane bonuses).
        // It does not change the saved deck, the match rules or the in-battle formation. Tap a deck card then a tile, or drag a card onto a tile.
        private readonly FormationPreview _preview = new FormationPreview();
        private Card _fpSelected;
        private int _trayPage;
        private string _fpMessage = string.Empty;

        public FormationPreview FormationPreviewForTests => _preview;
        public GameObject CanvasObjectForTests => canvasObj;      // P2672: the committed P2674 click test reads it; it was missing, which broke the Tests.Editor compile for every run
        public void SelectFormationCardForTests(Card c) { _fpSelected = c; }

        public void ShowFormationTab()
        {
            if (canvasObj == null) return;
            if (_formationRoot != null) DestroyImmediate(_formationRoot);
            SetCollectionViewActive(false);
            SetBackdropAccent(DeckShellTab.Formation);
            BuildShellTabs(DeckShellTab.Formation);

            _formationRoot = new GameObject("FormationTab", typeof(RectTransform));
            _formationRoot.transform.SetParent(canvasObj.transform, false);
            UISharedFoundation.StretchFull((RectTransform)_formationRoot.transform);
            FormationSession.RestoreInto(_preview, CardDatabase.Instance); // CR-54: the session lineup survives leaving the tab
            DropStaleFormationCards();
            if (!_preview.AllPlaced.Any() && activeDeck != null && activeDeck.Count > 0)
                FillFormation(false);
            else
                RebuildFormationBoard();
            RaiseFormationHeader();
        }

        /// <summary>CR-603: the formation root is created after the Back button and the wallet strip, so the board (and its corner crystals) drew over both. The header controls go back on top.</summary>
        private void RaiseFormationHeader()
        {
            if (canvasObj == null) return;
            Transform back = canvasObj.transform.Find("Btn_Back_Rail"); if (back != null) back.SetAsLastSibling();
            if (walletStrip != null) walletStrip.transform.SetAsLastSibling();
        }

        /// <summary>Stable public entry used by smoke routes and external UI callers.</summary>
        public void OpenLineup() => ShowFormationTab();

        /// <summary>Fills empty formation slots from the current deck using the real slot-weight
        /// rules. This is intentionally separate from ApplyRecommendedDeck, which changes the
        /// saved deck rather than the Lineup board.</summary>
        public void AutoFillFormation() => FillFormation(false);

        /// <summary>Places the strongest available cards first, then uses the same legal slot
        /// placement as AUTO. The recommendation is deterministic and never bypasses the board
        /// rules.</summary>
        public void ApplyRecommendedFormation() => FillFormation(true);

        private void FillFormation(bool recommended)
        {
            _preview.Clear();
            _fpSelected = null;
            IEnumerable<DeckCardData> source = recommended
                ? activeDeck.OrderByDescending(c => c.attack + c.health).ThenBy(c => c.id)
                : activeDeck;
            foreach (DeckCardData data in source)
            {
                Card card = CardFor(data);
                if (card == null) continue;
                bool placed = false;
                foreach (Lane lane in FormationPreview.Lanes)
                    if (_preview.Place(card, lane)) { placed = true; break; }
                if (!placed) break;
            }
            _fpMessage = string.Empty;
            RebuildFormationBoard();
        }

        /// <summary>The preview only ever holds cards of the CURRENT deck; a card removed from the deck since the last visit leaves the board.</summary>
        private void DropStaleFormationCards()
        {
            var inDeck = new HashSet<string>(activeDeck.Select(c => c.id));
            foreach (Card placed in _preview.AllPlaced.ToList())
                if (!inDeck.Contains(placed.Id)) _preview.Remove(placed);
            if (_fpSelected != null && !inDeck.Contains(_fpSelected.Id)) _fpSelected = null;
        }

        private Card CardFor(DeckCardData c) => EnsureCardDatabase()?.GetCard(c.id);

        private void RebuildFormationBoard()
        {
            if (_formationRoot == null) return;
            if (_fpSelected == null)
            {
                DeckCardData first = activeDeck.FirstOrDefault();
                if (first != null) _fpSelected = CardFor(first);
            }
            FormationSession.Capture(_preview); // CR-54: every Place / Remove redraws the board, so the session lineup is always current
            Transform root = _formationRoot.transform;
            // WH-49: the old lane rows, lane badges and the Lineup arena layer that MS bound here were destroyed by the clear below (so the arena never showed twice or at all);
            // the arena is now added AFTER the clear and is the board itself.
            DeckShellKit.HideLegacyPanelChrome(root, "FormationTray");
            for (int k = root.childCount - 1; k >= 0; k--) DestroyDynamicUIObject(root.GetChild(k).gameObject);

            // the five standing figures populate the empty arena; once cards are placed their own figures stand on the cells instead, so the floor is left clear
            // CR-167: no decorative figures on the empty board (the mock shows figures only on their slots); an empty-state hint stands in
            if (false)      // CR-170: the right panel already carries the empty-state hint
            {
                DeckShellKit.AddScrim(root, "Scrim_Hint", new Vector4(210f, 196f, 600f, 40f));
                Text hint0 = FormationText(root, "EmptyHint", StringTable.T("deckbuilderpresenter.pick_a_card_below_then_tap_a_slot", "Pick a card below, then tap a slot."), new Vector4(216f, 197f, 588f, 38f), 22, TextAnchor.MiddleCenter, false);
                hint0.resizeTextForBestFit = true; hint0.resizeTextMinSize = 18; hint0.resizeTextMaxSize = 22; hint0.horizontalOverflow = HorizontalWrapMode.Wrap; hint0.verticalOverflow = VerticalWrapMode.Truncate;
            }
            // CR-197: no old title plate on the board: the tab strip says LINEUP
            AddFormationFloor(root);      // GUI-4: the SAME painted plate the battle draws (BattlePlateSlots, boardScale about the centre); the old teal stone slab only when no painted plate is loaded
            Transform bgT = canvasObj.transform.Find("Background");
            if (bgT != null) BindFormationBackdrop(bgT.GetComponent<Image>());      // CR-583: the battle's own arena backdrop (the Lineup study room only when it is missing)
            BuildFormationSidePanel(root);
            // ---- board panel (left): title, lane plates with their bonus, three slot tiles each, lane ATK / HP totals (UX60 FORMATION)
            FormationText(root, "BoardTitle", StringTable.T("deckbuilderpresenter.lineup", "LINEUP"), new Vector4(130f, 152f, 440f, 34f), 28, TextAnchor.MiddleCenter, true).gameObject.SetActive(false);
            Text note = FormationText(root, "BoardNote", StringTable.T("deckbuilderpresenter.place_cards_in_lanes_to_see_boosts", "Place cards in lanes to see boosts."), new Vector4(110f, 192f, 480f, 30f), 22, TextAnchor.UpperCenter, false);
            note.horizontalOverflow = HorizontalWrapMode.Wrap; note.verticalOverflow = VerticalWrapMode.Truncate;
            note.resizeTextForBestFit = true; note.resizeTextMinSize = 18; note.resizeTextMaxSize = 22; // one fixed rect, two lines at 18 px
            note.color = new Color(0.82f, 0.84f, 0.8f, 1f); note.gameObject.SetActive(false);      // CR-188: the hint sat across the title plate
            // WH-49: the board is the kit arena at its natural size; the three banner name fields carry the lane names; nine invisible hit areas sit over the floor cells.
            // CR-164: the arena is the Lineup3DV1 backdrop (the screen Background) with the five standing figures on its floor; the 3x3 board is nine translucent cells over it, the lane names beside them.
            const float cardW = 100f, cardH = 150f;
            var alignCard = new Vector2?[9]; var alignSize = new Vector2[9];      // CR-615 / CR-641
            for (int r = 0; r < FormationPreview.LaneCount; r++)
            {
                Lane lane = FormationPreview.Lanes[r];
                string laneName = lane == Lane.Back ? StringTable.T("deckbuilderpresenter.back", "BACK") : lane.ToString().ToUpperInvariant();
                int laneCol = FormationAxis.ColumnOf(r);      // CR-1177 (P1177): a lane is a COLUMN (Front nearest the centre), its slots run top to bottom;      // GUI-4: row = lane, Front on the TOP row as in Battle (BattleArenaV3Layout: row 0 Front); column 0 is the outermost ring
                float RowScale(int sr) => BattlePlateSlots.PaintedPlateLoaded ? BattlePlateSlots.Current.FigureScale[Mathf.Clamp(sr, 0, 2)] : 1f;
                // slot cells: a rarity 5+ card takes two of the lane's three slots (LaneState rule)
                int slot = 0;
                foreach (Card placed in _preview.CardsIn(lane))
                {
                    for (int w = 0; w < placed.SlotWeight && slot + w < LaneState.MaxSlots; w++)
                        BuildFormationTile(root, lane, slot + w, FormationHitBox(slot + w, laneCol), placed);
                    Rect first = FormationRing(slot, laneCol);
                    Rect last = FormationRing(Mathf.Min(slot + placed.SlotWeight - 1, LaneState.MaxSlots - 1), laneCol);
                    DeckCardData data = activeDeck.FirstOrDefault(c => c.id == placed.Id);
                    if (data != null)
                    {   // CR-190: a full card face (shared CardFaceKitV2 tile) of about 110 x 150 px stands on its cell(s); no standee, no text in the cell
                        float cx = (first.center.x + last.center.x) * 0.5f;      // R4 audit: the slots of a lane run left to right now, so a two-slot card is centred between them horizontally
                        // Owner QA 2026-11-08: a placed card STANDS on its ring like a battle unit (feet on the ring centre) and is at most 1.15 x the ring pitch wide, so it can never ride up over the board's top edge
                        float pitch = Mathf.Abs(FormationRing(slot, 1).center.x - FormationRing(slot, 0).center.x);
                        if (pitch < 1f) pitch = first.width;
                        float tileW = 146f, ts = tileW / 104f, tileH = 146f * ts;
                        float cy = (first.center.y + last.center.y) * 0.5f;      // CR-603: centred on the slot circle (the slot rect centre); FormationTileCenterY stays for the tests that read it
                        RectTransform face = CardTileView.Build(root, placed, placed.DisplayName, placed.ResourceCost, placed.Attack, placed.Health, (cardDatabase != null ? cardDatabase.GetArt(placed) : null) ?? CardFaceArt.FigureSprite(placed.Id), CardTileSize.Deck, placed == _fpSelected ? CardTileState.Selected : CardTileState.Normal, true, new Vector2(tileW, tileH), false, false, data.evolutionStep);      // CR-197: the face fills the well (the shared face scales inside its box, so the box is larger than the card)
                        DeckShellKit.Place(face, new Vector4(cx - tileW * 0.5f, cy - tileH * 0.5f, tileW, tileH));
                        // R4: AddBoardGoldFrame(face) is OFF: Deck_Slot_01 has an OPAQUE dark centre, so it covered the placed card's art and the board showed empty gold frames      // CR-1688 item 3: the Deck screen's gold frame art on a placed board card (it had only the thin white outline)
                        for (int ww = 0; ww < placed.SlotWeight && slot + ww < LaneState.MaxSlots; ww++) alignCard[(slot + ww) * 3 + laneCol] = new Vector2(face.anchoredPosition.x, -face.anchoredPosition.y);      // CR-615: where the card really stands
                        for (int ww2 = 0; ww2 < placed.SlotWeight && slot + ww2 < LaneState.MaxSlots; ww2++) alignSize[(slot + ww2) * 3 + laneCol] = face.sizeDelta;
                        StripCardInput(face.gameObject);
                    }
                    Transform slotTarget = root.Find($"FormationTile_{lane}_{slot}");
                    if (slotTarget != null) slotTarget.SetAsLastSibling();
                    slot += placed.SlotWeight;
                }
                for (; slot < LaneState.MaxSlots; slot++)
                {
                    BuildFormationTile(root, lane, slot, FormationHitBox(slot, laneCol), null);
                    Transform slotTarget = root.Find($"FormationTile_{lane}_{slot}");
                    if (slotTarget != null) slotTarget.SetAsLastSibling();
                }

                // lane line under the arena: bonus caption, lane ATK / HP (one text, one fixed rect)
                Text laneLine = FormationText(root, "LaneLine_" + lane, StringTable.F("deckbuilderpresenter.atk", "{0}   {1}   ATK {2}   HP {3}", laneName, FormationPreview.LaneBonusCaption(lane), _preview.LaneAttack(lane), _preview.LaneHealth(lane)),
                    new Vector4(186f, 694f + r * 32f, 880f, 32f), 22, TextAnchor.MiddleLeft, false);
                laneLine.gameObject.SetActive(false);      // CR-170: the per-lane totals sat over the stone board; Board Totals (right) carries them
                laneLine.horizontalOverflow = HorizontalWrapMode.Wrap; laneLine.verticalOverflow = VerticalWrapMode.Truncate;
                laneLine.resizeTextForBestFit = true; laneLine.resizeTextMinSize = 18; laneLine.resizeTextMaxSize = 22;
            }

            LogFormationAlign(alignCard, alignSize);      // CR-615 / CR-641
            // CR-173 follow-up: the name plates are drawn AFTER every figure (the figures no longer cover them) and sit 30 px below the slot, clear of the frame's lower ornament
            for (int r2 = 0; r2 < FormationPreview.LaneCount; r2++)
            {
                Lane lane2 = FormationPreview.Lanes[r2];
                int laneCol2 = FormationAxis.ColumnOf(r2);
                Rect lead = FormationTableRing(0, laneCol2);      // GUI-4: the plaque stands in the left margin of its row (x 8-158), clear of the rings
                string plaquePiece = "Plaque_Lane_" + lane2;
                const float plaqueH = 70f;      // CR-605: taller (was 62) so the bonus caption sits ON the plaque under the lane name
                float plaqueY = 259f + r2 * 216f;      // R4 audit: centred on its flat lane row (row centres 300 / 500 / 700)
                float plaqueX = 556f;      // ends at x 724, clear of the first slot (ring starts at x 760)
                DeckShellKit.AddPiece(root, "Plaque_" + lane2, "UI/Lineup3DV1/pieces/" + plaquePiece, new Vector4(plaqueX, plaqueY, FormationPlaqueWidthForTests, plaqueH));
                Text pt = FormationText(root, "PlaqueText_" + lane2, lane2.ToString().ToUpperInvariant(), new Vector4(plaqueX + 0.34f * FormationPlaqueWidthForTests, plaqueY + 0.18f * plaqueH, 0.62f * FormationPlaqueWidthForTests, 0.64f * plaqueH), 20, TextAnchor.MiddleCenter, true);      // keep the full lane label inside its plate
                pt.horizontalOverflow = HorizontalWrapMode.Wrap; pt.verticalOverflow = VerticalWrapMode.Truncate; pt.resizeTextForBestFit = true; pt.resizeTextMinSize = 18; pt.resizeTextMaxSize = 20;      // lane name stays within its measured plaque field
                // the lane bonus, exact copy from LaneBonusCaption (FRONT +1 ATK / MIDDLE +1 HP / BACK +2 Energy per clash), 18 px, under the plaque
                string laneBonus = lane2 == Lane.Back ? "+1 RESOURCE PER CLASH" : lane2 == Lane.Middle ? "+1 HP" : "+1 ATK";
                float rowCy = 294f + r2 * 216f;
                Image hex = DeckShellKit.AddPiece(root, "LaneBonusHex_" + lane2, "UI/Lineup3DV1/pieces/Lane_Bonus_Hex", new Vector4(1500f, rowCy - 40f, 110f, 110f));      // the hex socket behind the row's bonus
                if (hex != null) hex.preserveAspect = true;
                Text lbCap = FormationText(root, "LaneBonusCaption_" + lane2, StringTable.T("deckbuilderpresenter.lane_bonus", "LANE BONUS"), new Vector4(1488f, rowCy - 72f, 134f, 30f), 18, TextAnchor.MiddleCenter, true);
                lbCap.resizeTextForBestFit = true; lbCap.resizeTextMinSize = 16; lbCap.resizeTextMaxSize = 18; lbCap.horizontalOverflow = HorizontalWrapMode.Wrap; lbCap.verticalOverflow = VerticalWrapMode.Truncate;
                string laneBonusText = lane2 == Lane.Back ? "+1 RES" : lane2 == Lane.Middle ? "+1 HP" : "+1 ATK";
                Text lbVal = FormationText(root, "LaneBonusValue_" + lane2, laneBonusText, new Vector4(1514f, rowCy - 10f, 82f, 50f), 20, TextAnchor.MiddleCenter, true);
                lbVal.color = DeckShellKit.Gold; lbVal.resizeTextForBestFit = true; lbVal.resizeTextMinSize = 16; lbVal.resizeTextMaxSize = 24; lbVal.horizontalOverflow = HorizontalWrapMode.Wrap; lbVal.verticalOverflow = VerticalWrapMode.Truncate;
            }

            // ---- The approved formation shell keeps selection details in the left panel; the former hero/synergy chrome is not shown here.
            // R4-16b: the selected-card details and the synergy list no longer stand over the board (the board now fills x 536..1632, y 192..836, and the old hero / info / synergy panels at y 100..389 covered its top row).
            // They live in the free zones: a one-line strip above the board (y 100..186), and the right column under AUTO / RESET (x 1636..1856).
            const float stripX = 560f, stripY = 100f, rightX = 1636f, rightW = 220f;
            if (_fpSelected != null)
            {
                DeckCardData sel = activeDeck.FirstOrDefault(c => c.id == _fpSelected.Id);
                Sprite figure = CardFaceArt.FigureSprite(_fpSelected.Id);
                DeckShellKit.AddScrim(root, "Scrim_SelectedStrip", new Vector4(stripX - 8f, stripY - 6f, 1088f, 90f));
                if (figure != null)
                {
                    var pg = new GameObject("HeroPortrait", typeof(RectTransform), typeof(Image)); pg.transform.SetParent(root, false);
                    DeckShellKit.Place((RectTransform)pg.transform, new Vector4(stripX, stripY, 70f, 78f));
                    Image pim = pg.GetComponent<Image>(); pim.sprite = figure; pim.preserveAspect = true; pim.raycastTarget = false;
                }
                Text hname = FormationText(root, "HeroName", _fpSelected.DisplayName, new Vector4(stripX + 80f, stripY, 300f, 36f), 24, TextAnchor.MiddleLeft, true);
                hname.resizeTextForBestFit = true; hname.resizeTextMinSize = 18; hname.resizeTextMaxSize = 24; hname.verticalOverflow = VerticalWrapMode.Truncate;
                DeckCardData heroData = sel ?? new DeckCardData(_fpSelected.Id, _fpSelected.DisplayName, _fpSelected.Class.ToString(), _fpSelected.ResourceCost, _fpSelected.Attack, _fpSelected.Health, string.Empty);
                Text stats = FormationText(root, "HeroStats", StringTable.F("deckbuilderpresenter.hero_stats", "ATK {0}   HP {1}", heroData.attack, heroData.health), new Vector4(stripX + 80f, stripY + 40f, 300f, 36f), 22, TextAnchor.MiddleLeft, true);
                stats.resizeTextForBestFit = true; stats.resizeTextMinSize = 18; stats.resizeTextMaxSize = 22; stats.verticalOverflow = VerticalWrapMode.Truncate;
                string heroSkill = CardSkillCopy.Describe(_fpSelected);
                Text skill = FormationText(root, "HeroSkill", StringTable.F("deckbuilderpresenter.skill", "Skill: {0}", string.IsNullOrEmpty(heroSkill) ? "—" : heroSkill), new Vector4(stripX + 400f, stripY, 680f, 78f), 20, TextAnchor.MiddleLeft, false);
                skill.resizeTextForBestFit = true; skill.resizeTextMinSize = 18; skill.resizeTextMaxSize = 22; skill.horizontalOverflow = HorizontalWrapMode.Wrap; skill.verticalOverflow = VerticalWrapMode.Truncate;
                skill.color = new Color(0.95f, 0.90f, 0.79f);
                if (_preview.IsPlaced(_fpSelected))
                    AddFormationButton(root, "Btn_RemoveFromBoard", StringTable.T("deckbuilderpresenter.remove", "REMOVE"), new Vector4(rightX, 628f, rightW, 56f), () => { _preview.Remove(_fpSelected); _fpMessage = string.Empty; RebuildFormationBoard(); });
                else
                {
                    Text hint = FormationText(root, "SelHint", string.IsNullOrEmpty(_fpMessage) ? StringTable.T("deckbuilderpresenter.tap_a_cell_or_drag_this_card_onto_on", "Tap a cell, or drag this card onto one.") : _fpMessage, new Vector4(rightX, 628f, rightW, 72f), 20, TextAnchor.UpperCenter, false);
                    hint.horizontalOverflow = HorizontalWrapMode.Wrap; hint.verticalOverflow = VerticalWrapMode.Truncate; hint.resizeTextForBestFit = true; hint.resizeTextMinSize = 18; hint.resizeTextMaxSize = 20; hint.color = new Color(0.95f, 0.82f, 0.55f);
                }
            }
            // synergy rows: the squad's three largest synergy groups, class icon + one fitted line each, in the right column below the selection hint
            var groups = _preview.AllPlaced.GroupBy(FormationSynergy.TagFor).Where(g => g.Key != SkillTag.None).OrderByDescending(g => g.Count()).Take(3).ToList();
            for (int si = 0; si < groups.Count; si++)
            {
                var g = groups[si]; SynergyBonus gb = FormationSynergy.Calculate(g);
                Card first = g.First();
                float rowY = 708f + si * 44f;
                Image icon = DeckShellKit.AddPiece(root, "SynergyIcon_" + si, "UI/Cards3DV1/pieces/" + ("Class_" + first.Class), new Vector4(rightX, rowY + 4f, 36f, 36f));
                icon.preserveAspect = true;
                Text st = FormationText(root, "SynergyText_" + si, $"{SplitCamel(g.Key.ToString())} x{g.Count()}   " + (gb.HasAny ? $"+{gb.AttackBonus} ATK" + (gb.HealthBonus > 0 ? $" +{gb.HealthBonus} HP" : string.Empty) : StringTable.T("deckbuilderpresenter.needs_2", "needs 2")), new Vector4(rightX + 42f, rowY, rightW - 42f, 44f), 18, TextAnchor.MiddleLeft, true);
                st.fontSize = 18; st.resizeTextForBestFit = true; st.resizeTextMinSize = 18; st.resizeTextMaxSize = 18; st.horizontalOverflow = HorizontalWrapMode.Wrap; st.verticalOverflow = VerticalWrapMode.Truncate;
            }
            // GUI-2: DECK INFO is no longer drawn on FORMATION (it covered the hero and synergy panels); UX60 FORMATION is lanes, tray, hero and synergy only
            // CR-628: the action row stands on the floor strip under the rings (y 744..800), three Cards3DV1 gold plates at their own 4.3:1 ratio (241 x 56): nothing over a ring, no flat grey
            AddFormationButton(root, "Btn_Auto", StringTable.T("deckbuilderpresenter.auto", "AUTO FORMATION"),
                new Vector4(1636f, 400f, 220f, 96f), AutoFillFormation, "Evolution_Button_Gold");      // R4 audit: a taller plate so the two-line label sits inside it
            AddFormationButton(root, "Btn_Reset", StringTable.T("deckbuilderpresenter.reset", "RESET"),
                new Vector4(1636f, 516f, 220f, 96f), () => { _preview.Clear(); _fpSelected = null; _fpMessage = string.Empty; RebuildFormationBoard(); }, "Evolution_Button_Gold");
            AddFormationTextButton(root, "Btn_Recommended", StringTable.T("deckbuilderpresenter.recommended", "RECOMMENDED"),
                new Vector4(128f, 714f, 260f, 30f), ApplyRecommendedFormation);      // R4: inside the left frame (it ends at y 836)
            AddFormationTextButton(root, "Btn_SaveFormation", StringTable.T("deckbuilderpresenter.save", "SAVE"),
                new Vector4(128f, 746f, 260f, 30f), ConfirmDeck);

            // ---- the deck as a tray of cards (tap to select, drag onto a tile); cards already on the board are dimmed
            // CR-170.3: the deck tray is Tray_6Slot (six slots per page, paged by two arrows; slot rects from the piece's measured slot_1..6). Cards stand in the slots.
            const float trayW = 1820f, trayH = 232f, trayX = 48f, trayY = 840f;      // R4: ends at y 1072 (it ran to 1092, past the 1080 screen edge)
            DeckShellKit.AddPiece(root, "FormationTray", "UI/Lineup3DV1/pieces/Tray_Hand_13", new Vector4(trayX, trayY, trayW, trayH));
            Text trayCount = FormationText(root, "FormationDeckCardCount", StringTable.F("deckbuilderpresenter.formation_deck_cards", "DECK CARDS {0}/{1}", activeDeck.Count, deckSizeLimit), new Vector4(48f, 812f, 300f, 26f), 18, TextAnchor.MiddleLeft, true);
            trayCount.resizeTextForBestFit = true; trayCount.resizeTextMinSize = 16; trayCount.resizeTextMaxSize = 18; trayCount.verticalOverflow = VerticalWrapMode.Truncate;
            int pages = Mathf.Max(1, Mathf.CeilToInt(Mathf.Min(activeDeck.Count, deckSizeLimit) / 10f));
            _trayPage = Mathf.Clamp(_trayPage, 0, pages - 1);
            const float cw = 100f, ch = 140f;
            for (int s = 0; s < 10; s++)
            {
                int i = _trayPage * 10 + s;
                if (i >= activeDeck.Count || i >= deckSizeLimit) break;
                PlateField slot = PlateTextField.Load("Tray_Hand_13", "slot_" + (s + 1), "UI/plate_text_fields_lineup3dv1");
                float cxm = trayX + (slot.x0 + slot.x1) * 0.5f * trayW, cym = trayY + (slot.y0 + slot.y1) * 0.5f * trayH;
                DeckCardData data = activeDeck[i];
                Card real = CardFor(data);
                GameObject face = CreateCardVisual("DeckStripCard_" + i, data, true);
                face.transform.SetParent(root, false);
                DeckShellKit.Place((RectTransform)face.transform, new Vector4(cxm - cw * 0.5f, cym - ch * 0.5f, cw, ch));
                foreach (string nameLayer in new[] { "Name", "NameBand" }) { Transform nl = face.transform.Find(nameLayer); if (nl != null) nl.gameObject.SetActive(false); }      // CR-633: a 100 x 140 tray tile is too small for a name: the best-fit name was clipped into the top of the frame, so the tray shows art, cost and stats only (the selected card's name is on the hero panel)
                if (real != null)
                {
                    Lane? preferred = _preview.LaneOf(real);
                    string laneText = preferred.HasValue ? preferred.Value.ToString().ToUpperInvariant() : CardLaneHint.For(real).Split(' ')[0].ToUpperInvariant();
                    // CR-605: the full word (FRONT / MIDDLE / BACK) ran across the top of the art; it is now the lane's initial on a small dark plate in the top-right corner (the cost orb is top-left)
                    var chipPlate = new GameObject("LaneChipPlate", typeof(RectTransform), typeof(Image)); chipPlate.transform.SetParent(face.transform, false);
                    RectTransform cpr = (RectTransform)chipPlate.transform; cpr.anchorMin = new Vector2(0.70f, 0.86f); cpr.anchorMax = new Vector2(0.98f, 0.99f); cpr.offsetMin = cpr.offsetMax = Vector2.zero;
                    Image cpi = chipPlate.GetComponent<Image>(); cpi.color = new Color(0.02f, 0.03f, 0.06f, 0.82f); cpi.raycastTarget = false;
                    Text laneChip = FormationText(chipPlate.transform, "LaneChip", laneText.Substring(0, 1), new Vector4(0f, 0f, 0f, 0f), 18, TextAnchor.MiddleCenter, true);
                    RectTransform chipRt = laneChip.rectTransform;
                    chipRt.anchorMin = Vector2.zero; chipRt.anchorMax = Vector2.one; chipRt.offsetMin = chipRt.offsetMax = Vector2.zero;
                    laneChip.fontSize = 18; laneChip.resizeTextForBestFit = true; laneChip.resizeTextMinSize = 12; laneChip.resizeTextMaxSize = 18; laneChip.verticalOverflow = VerticalWrapMode.Overflow;
                }
                if (real == null) { StripCardInput(face); continue; }
                bool placed = _preview.IsPlaced(real);
                if (placed) face.AddComponent<CanvasGroup>().alpha = 0.72f;
                if (real == _fpSelected) AddSelectionRing(root, new Vector4(cxm - cw * 0.5f - 6f, cym - ch * 0.5f - 6f, cw + 12f, ch + 12f));
                Button fb = face.GetComponent<Button>();
                fb.onClick.RemoveAllListeners();
                Card captured = real;
                fb.onClick.AddListener(() => { _fpSelected = captured; _fpMessage = string.Empty; RebuildFormationBoard(); });
                FormationCardDrag drag = face.AddComponent<FormationCardDrag>();
                drag.Bind(root, real, DropFormationCard);
            }
            if (pages > 1)
            {
                AddFormationButton(root, "Btn_TrayPrev", "<", new Vector4(64f, 916f, 60f, 60f), () => { _trayPage = (_trayPage + pages - 1) % pages; RebuildFormationBoard(); });
                AddFormationButton(root, "Btn_TrayNext", ">", new Vector4(1792f, 916f, 60f, 60f), () => { _trayPage = (_trayPage + 1) % pages; RebuildFormationBoard(); });
            }
        }

        private GameObject _deckInfoPopup;

        /// <summary>GUI-2b: the DECK INFO sheet (cost curve, elements, classes, synergy, lane totals) as a popup on the DECK tab; one popup at a time, the dim or CLOSE removes it.</summary>
        private void OpenDeckInfoPopup()
        {
            if (canvasObj == null) return;
            if (_deckInfoPopup != null) { TransientUiDestroy.Now(_deckInfoPopup); _deckInfoPopup = null; return; }
            _deckInfoPopup = new GameObject("DeckInfoPopup", typeof(RectTransform), typeof(Image), typeof(Button));
            _deckInfoPopup.transform.SetParent(canvasObj.transform, false);
            UISharedFoundation.StretchFull((RectTransform)_deckInfoPopup.transform);
            Image dim = _deckInfoPopup.GetComponent<Image>(); dim.color = new Color(0f, 0f, 0f, 0.7f); dim.raycastTarget = true;
            Button dimButton = _deckInfoPopup.GetComponent<Button>(); dimButton.targetGraphic = dim; dimButton.transition = Selectable.Transition.None;
            dimButton.onClick.AddListener(() => { if (_deckInfoPopup != null) { TransientUiDestroy.Now(_deckInfoPopup); _deckInfoPopup = null; } });
            BuildDeckInfoPanel(_deckInfoPopup.transform, 710f, 240f);
            GameObject close = CreateButton(_deckInfoPopup.transform, "Btn_DeckInfoClose", StringTable.T("shopoddsoverlay.close", "CLOSE"), Vector2.zero, new Vector2(220f, 56f), new Color(0.24f, 0.20f, 0.12f));
            DeckShellKit.Place((RectTransform)close.transform, new Vector4(850f, 690f, 220f, 56f));
            close.GetComponent<Button>().onClick.AddListener(() => { if (_deckInfoPopup != null) { TransientUiDestroy.Now(_deckInfoPopup); _deckInfoPopup = null; } });
        }

        private void BuildDeckInfoPanel(Transform root, float x, float y)
        {
            const float w = 500f, h = 430f;
            DeckShellKit.AddPiece(root, "DeckInfoPanel", "UI/Lineup3DV1/pieces/Panel_Right", new Vector4(x, y, w, h));
            List<DeckInfoStats.CardEntry> entries = new List<DeckInfoStats.CardEntry>();
            foreach (DeckCardData d in activeDeck.Take(10))
            {
                Card c = CardFor(d); if (c == null) continue;
                (int adjustedAttack, int adjustedHealth) = EvolutionStatBonus.Adjusted(c, d.evolutionStep);
                entries.Add(new DeckInfoStats.CardEntry(c.ResourceCost, adjustedAttack, adjustedHealth, c.Element, c.Class, FormationSynergy.TagFor(c), _preview.LaneOf(c)));
            }
            DeckInfoStats.Result stats = DeckInfoStats.Build(entries);
            Text title = FormationText(root, "DeckInfoTitle", StringTable.T("deckbuilderpresenter.deck_info", "DECK INFO"), new Vector4(x + 24f, y + 18f, w - 48f, 34f), 28, TextAnchor.MiddleLeft, true);
            Text count = FormationText(root, "DeckInfoCount", stats.Validity, new Vector4(x + 350f, y + 18f, 120f, 34f), 22, TextAnchor.MiddleRight, true);
            Text curve = FormationText(root, "DeckInfoCostCurve", StringTable.F("deckbuilderpresenter.cost_curve", "COST CURVE  AVG {0:0.0}", stats.AverageCost), new Vector4(x + 24f, y + 62f, w - 48f, 28f), 20, TextAnchor.MiddleLeft, false);
            string costs = ""; for (int i = 1; i <= 6; i++) costs += i + ":" + stats.Costs[i] + (i == 6 ? "+" : "  ");
            FormationText(root, "DeckInfoCostBars", costs, new Vector4(x + 24f, y + 90f, w - 48f, 28f), 20, TextAnchor.MiddleLeft, false);
            string elements = string.Join("   ", new[] { CardElement.Andras, CardElement.Pnevmas, CardElement.Ktini }.Select(e => e + " " + stats.Elements[e]));
            FormationText(root, "DeckInfoElements", elements, new Vector4(x + 24f, y + 128f, w - 48f, 30f), 20, TextAnchor.MiddleLeft, false);
            string classes = string.Join("   ", new[] { CardClass.Warrior, CardClass.Strategist, CardClass.Knight, CardClass.Perfect }.Select(c => c + " " + stats.Classes[c]));
            FormationText(root, "DeckInfoClasses", classes, new Vector4(x + 24f, y + 160f, w - 48f, 30f), 18, TextAnchor.MiddleLeft, false);
            string synergy = stats.Synergies.Count == 0 ? StringTable.T("deckbuilderpresenter.no_synergy", "No active synergy") : string.Join("  ", stats.Synergies.Take(3).Select(s => FormationSynergy.TagLabel(s.Family) + " x" + s.Count + " +" + s.AttackBonus + " ATK" + (s.HealthBonus > 0 ? " +" + s.HealthBonus + " HP" : string.Empty)));
            FormationText(root, "DeckInfoSynergy", synergy, new Vector4(x + 24f, y + 198f, w - 48f, 54f), 18, TextAnchor.UpperLeft, false);
            int row = 0;
            foreach (Lane lane in FormationPreview.Lanes)
            {
                DeckInfoStats.LaneTotals lt = stats.Lanes[lane];
                float laneY = y + 270f + row * 38f;
                FormationText(root, "DeckInfoLaneName_" + lane, lane.ToString().ToUpperInvariant(), new Vector4(x + 24f, laneY, 150f, 30f), 20, TextAnchor.MiddleLeft, false);
                string values = "ATK " + lt.Attack + "   HP " + lt.Health + (lane == Lane.Back ? "   RESOURCE " + lt.Energy : string.Empty);
                Text laneValues = FormationText(root, "DeckInfoLaneValues_" + lane, values, new Vector4(x + 180f, laneY, w - 204f, 30f), 20, TextAnchor.MiddleRight, false);
                laneValues.resizeTextForBestFit = true; laneValues.resizeTextMinSize = 18; laneValues.resizeTextMaxSize = 20; laneValues.horizontalOverflow = HorizontalWrapMode.Wrap; laneValues.verticalOverflow = VerticalWrapMode.Truncate;
                row++;
            }
        }

        /// <summary>CR-615: "[FORMATIONALIGN] slot=r/c ringCentre=(x,y) cardCentre=(x,y) d=px" for the 9 slots, then TOTAL offSlot (d above 12 px). An empty slot has no card: its cardCentre is shown as "-" and not counted.</summary>
        private static void LogFormationAlign(Vector2?[] cards, Vector2[] sizes)
        {
            int off = 0, n = 0, off6 = 0;
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                {
                    Vector2 ring = FormationRing(r, c).center; Vector2? cd = cards[r * 3 + c];
                    BattlePlateSlots.Table pt = BattlePlateSlots.Current; if (pt.Detected != null) ring = BattlePlateSlots.PlateToCanvas(pt.Detected[r * 3 + c]);      // CR-628: the ring centre is the one FITTED ON THE PAINTED PNG (not the table), so offSlot=0 means the card stands on the painted ring
                    if (!cd.HasValue) { Debug.Log("[FORMATIONALIGN] slot=" + r + "/" + c + " ringCentre=(" + ring.x.ToString("0") + "," + ring.y.ToString("0") + ") cardCentre=- d=-"); continue; }
                    if (r > 0 && cards[(r - 1) * 3 + c].HasValue && cards[(r - 1) * 3 + c].Value == cd.Value) continue;      // the second slot of a double-slot card: logged with the first
                    if (r < 2 && cards[(r + 1) * 3 + c].HasValue && cards[(r + 1) * 3 + c].Value == cd.Value) { Vector2 ring2 = pt.Detected != null ? BattlePlateSlots.PlateToCanvas(pt.Detected[(r + 1) * 3 + c]) : FormationRing(r + 1, c).center; ring = (ring + ring2) * 0.5f; }      // a double-slot card stands between its two rings
                    float d = Vector2.Distance(ring, cd.Value); n++; if (d > 12f) off++;
                    float dx = cd.Value.x - ring.x, dy = cd.Value.y - ring.y; if (Mathf.Abs(dx) > 6f || Mathf.Abs(dy) > 6f) off6++;
                    Vector2 sz = sizes != null ? sizes[r * 3 + c] : Vector2.zero;
                    Debug.Log("[FORMATIONALIGN] slot=" + r + "/" + c + " cardRect=(" + (cd.Value.x - sz.x * 0.5f).ToString("0") + "," + (cd.Value.y - sz.y * 0.5f).ToString("0") + "," + sz.x.ToString("0") + "," + sz.y.ToString("0") + ") cardCentre=(" + cd.Value.x.ToString("0") + "," + cd.Value.y.ToString("0") + ") ringCentre(fit)=(" + ring.x.ToString("0") + "," + ring.y.ToString("0") + ") dx=" + dx.ToString("0.0") + " dy=" + dy.ToString("0.0") + " d=" + d.ToString("0"));      // CR-641: per card, in canvas px
                }
            BattlePlateSlots.LogPlateFit();      // CR-617: the table against the painted rings
            Debug.Log("[FORMATIONALIGN] TOTAL cards=" + n + " off6px=" + off6 + " offSlot=" + off + " plate=" + BattlePlateSlots.Current.Id + " painted=" + BattlePlateSlots.PaintedPlateLoaded);
        }

        private static Vector4 ToBox(Rect r) => new Vector4(r.x, r.y, r.width, r.height);

        /// <summary>GUI-4: the battle plate as the Formation floor, drawn exactly as the battle draws it (full screen scaled by boardScale about the centre).</summary>
        private static void AddFormationFloor(Transform root)
        {
            // R4 audit: no perspective stone slab (its cells never lined up with the slot frames): three flat lane bands, one per row, each with a thin gold rim
            float[] bandY = { 294f, 510f, 726f };
            for (int b = 0; b < 3; b++)
            {
                float by = bandY[b] - 104f;
                DeckShellKit.AddScrim(root, "FormationLaneBand_" + b, new Vector4(540f, by, 1090f, 208f));
                Color rim = new Color(0.80f, 0.62f, 0.26f, 0.85f);
                foreach (Vector4 edge in new[] { new Vector4(540f, by, 1090f, 3f), new Vector4(540f, by + 205f, 1090f, 3f), new Vector4(540f, by, 3f, 208f), new Vector4(1627f, by, 3f, 208f) })
                {
                    var eg = new GameObject("FormationLaneRim", typeof(RectTransform), typeof(Image)); eg.transform.SetParent(root, false);
                    DeckShellKit.Place((RectTransform)eg.transform, edge);
                    Image ei = eg.GetComponent<Image>(); ei.color = rim; ei.raycastTarget = false;
                }
            }
        }

        /// <summary>GUI-4: ring k of the player side of the battle plate (row = lane, column = slot, Config/battle_plate_slots.json), or the old stone-board cell when no painted plate is loaded.</summary>
        private static Rect FormationTableRing(int row, int col) { BattlePlateSlots.Table t = BattlePlateSlots.Current; Vector2[] b = t.FileBlue ?? t.Blue; Vector2 c = b[row * 3 + col], s = t.Rings[Mathf.Clamp(row, 0, 2)]; return new Rect(c.x - s.x * 0.5f, c.y - s.y * 0.5f, s.x, s.y); }      // CR-1502: the centres as the file lists them (the plaques stay put)      // CR-615: the table's ring, in the same canvas pixels the battle uses

        /// <summary>CR-1498 (P1498 item 1): the ring a Formation tile stands on = the ring PAINTED on the plate: the centre fitted on the plate PNG (<c>Table.Detected</c>, run through the plate's board transform), at the table's ring size. The table's own blue centres sit about (+50, -24 / -2 / +21) px off the painted rings, so tiles placed from the table floated up and to the left of them (tour 4db5). Without detected centres, or without the painted plate, the table ring.</summary>
        private static Rect FormationRing(int row, int col)
        {
            // R4 audit: THREE FLAT LANE ROWS as in formation.png: the lane (Front, Middle, Back top to bottom) is the visual row, its three slots run left to right; `row` here is the slot index, `col` the lane's board column.
            float[] xs = { 850f, 1110f, 1370f };
            float[] ys = { 294f, 510f, 726f };
            int laneRow = FormationAxis.LaneSlotOf(0, Mathf.Clamp(col, 0, 2)).laneIndex;
            return new Rect(xs[Mathf.Clamp(row, 0, 2)] - 75f, ys[Mathf.Clamp(laneRow, 0, 2)] - 95f, 150f, 190f);      // R4: ONE slot size (150 x 190) on a common 3x3 grid, centred in its 208 px lane band
            /*
            Rect t = FormationTableRing(row, col);
            BattlePlateSlots.Table pt = BattlePlateSlots.Current;
            int i = Mathf.Clamp(row, 0, 2) * 3 + Mathf.Clamp(col, 0, 2);
            if (pt.Detected == null || pt.Detected.Length < 9 || !BattlePlateSlots.PaintedPlateLoaded) return t;
            Rect r = BattlePlateSlots.Current.SlotRect(false, row, col);      // CR-1502: the table itself now holds the painted centres
            // CR-1513 (P1513 item 3): measured on tour d6f2f21aa (blueness of the ring glow, arc midpoints): x matches the detected centres, y is 31 px lower at row 0, about 18 at row 1 and 6 at row 2: ring y = 540 + (y - 540) x 0.893 + 17.5 (a vertical scale 0.75 about the middle plus 17.5, not the plate's 0.84). Tiles and hit boxes follow the ring that is drawn.
            float cy = 540f + (r.center.y - 540f) * 0.893f + 17.5f;
            return new Rect(r.center.x - r.width * 0.5f, cy - r.height * 0.5f, r.width, r.height);*/

        }


        /// <summary>CR-583: the Formation's Background is the battle's arena backdrop (the same sprite BattleArenaV3View.Build binds), so the floor sits on the same dark arena in both screens.</summary>
        private static void BindFormationBackdrop(Image background)
        {
            if (background == null) return;
            Sprite back = EmpireSpriteLoader.Load("UI/Battle3DV1/pieces/Backdrop_Arena_Dark_NoGrid");
            if (back == null) { DeckShellKit.BindLineupBackdrop(background); return; }
            background.sprite = back; background.type = Image.Type.Simple; background.preserveAspect = false; background.color = Color.white; background.raycastTarget = false;
        }

        private void BuildFormationSidePanel(Transform root)
        {
            DeckShellKit.AddPiece(root, "FormationSidePanel", "UI/Lineup3DV1/pieces/Panel_Right", new Vector4(48f, 192f, 420f, 644f));
            FormationText(root, "FormationTitle", StringTable.T("deckbuilderpresenter.formation", "FORMATION"), new Vector4(150f, 256f, 232f, 36f), 24, TextAnchor.MiddleCenter, true);      // R4-16: inside the panel art's baked header plate (canvas x 167-383, y 242-343), not over its top ornament
            int placedCount = _preview.AllPlaced.Count();
            int deckCount = Mathf.Min(activeDeck.Count, deckSizeLimit);
            Text summary = FormationText(root, "FormationDeckSummary", StringTable.F("deckbuilderpresenter.formation_on_board", "ON BOARD {0}/{1}", placedCount, deckCount)      /* P2682: the strip under the board says DECK CARDS n/10 (the whole deck); this is how many of them stand on the board */, new Vector4(150f, 296f, 232f, 32f), 20, TextAnchor.MiddleCenter, true);
            summary.resizeTextForBestFit = true; summary.resizeTextMinSize = 16; summary.resizeTextMaxSize = 20; summary.horizontalOverflow = HorizontalWrapMode.Wrap; summary.verticalOverflow = VerticalWrapMode.Truncate;
            string[] bonusLabels = { "FRONT", "MIDDLE", "BACK" };
            string[] bonusValues = { "+1 ATK PER CLASH", "+1 HP PER CLASH", "+1 RESOURCE PER CLASH" };
            for (int bonusIndex = 0; bonusIndex < bonusLabels.Length; bonusIndex++)
            {
                float bonusY = 366f + bonusIndex * 74f;      // R4-16: below the header plate
                DeckShellKit.AddPiece(root, "FormationBonusIcon_" + bonusIndex, "UI/Lineup3DV1/pieces/Class_Socket", new Vector4(82f, bonusY + 8f, 42f, 42f));
                FormationText(root, "FormationBonusTitle_" + bonusIndex, bonusLabels[bonusIndex], new Vector4(140f, bonusY, 280f, 26f), 18, TextAnchor.MiddleLeft, true);
                Text bonusValue = FormationText(root, "FormationBonusValue_" + bonusIndex, bonusValues[bonusIndex], new Vector4(140f, bonusY + 28f, 280f, 30f), 16, TextAnchor.MiddleLeft, false);
                bonusValue.resizeTextForBestFit = true; bonusValue.resizeTextMinSize = 14; bonusValue.resizeTextMaxSize = 16; bonusValue.horizontalOverflow = HorizontalWrapMode.Wrap; bonusValue.verticalOverflow = VerticalWrapMode.Truncate;
            }
            DeckShellKit.AddPiece(root, "FormationClashWindow", "UI/Lineup3DV1/pieces/Panel_Totals", new Vector4(78f, 596f, 360f, 116f));
            FormationText(root, "FormationClashLabel", StringTable.T("deckbuilderpresenter.clash_window_v3", "YOU VS ENEMY")      /* P2682: says what the two plates are; the enemy side is "?" until the battle sets it */, new Vector4(96f, 632f, 324f, 24f), 16, TextAnchor.MiddleCenter, true);
            DeckShellKit.AddPiece(root, "FormationPlayerEmblem", "UI/Battle4DV1/pieces/AvatarPlate_Left", new Vector4(106f, 662f, 80f, 36f));
            FormationText(root, "FormationVs", "VS", new Vector4(218f, 662f, 80f, 34f), 18, TextAnchor.MiddleCenter, true);
            {   // R4: the clash window shows values: your board totals on the left plate, the enemy side stays "?" until a battle sets it
                int myAtk = 0, myHp = 0; foreach (Lane cl in FormationPreview.Lanes) { myAtk += _preview.LaneAttack(cl); myHp += _preview.LaneHealth(cl); }
                Text mine = FormationText(root, "FormationPlayerValue", myAtk + "/" + myHp, new Vector4(140f, 662f, 52f, 36f), 16, TextAnchor.MiddleCenter, true);
                Text theirs = FormationText(root, "FormationEnemyValue", "?", new Vector4(322f, 662f, 52f, 36f), 16, TextAnchor.MiddleCenter, true);
                foreach (Text vt in new[] { mine, theirs }) { vt.resizeTextForBestFit = true; vt.resizeTextMinSize = 14; vt.resizeTextMaxSize = 16; vt.horizontalOverflow = HorizontalWrapMode.Wrap; vt.verticalOverflow = VerticalWrapMode.Truncate; }
            }
            DeckShellKit.AddPiece(root, "FormationEnemyEmblem", "UI/Battle4DV1/pieces/AvatarPlate_Right", new Vector4(330f, 662f, 80f, 36f));
        }

        /// <summary>Canvas box (left, top, width, height) of the Avatar HUD strip on the FORMATION tab: the battle's AvatarPlate_Left piece (573 x 208) plus the energy row under it; inside the 24 px margin and clear of the first ring column.</summary>
        public static readonly Vector4 AvatarHudBox = new Vector4(64f, 140f, 260f, 260f * 208f / 573f + 38f);      // CR-607: 260 wide (y 140-234, energy row to y 272) so the left column stacks avatar / energy / plaques without overlap      // CR-603: below the Back button, left aligned at x 64

        /// <summary>The player's Avatar as the battle HUD shows it: portrait ring, HP bar and an energy row. It is a HUD frame beside the board, not a unit on it.</summary>
        private void AddAvatarHud(Transform root)
        {
            Sprite plateSprite = Resources.Load<Sprite>("UI/Battle4DV1/pieces/AvatarPlate_Left");
            float pw = AvatarHudBox.z, ph = pw * 208f / 573f;
            Transform h = root;      // canvas-box placement (the formation root is as large as the canvas); the HUD is named AvatarHud* and sits inside AvatarHudBox
            float ox = AvatarHudBox.x, oy = AvatarHudBox.y;
            Image plate = new GameObject("AvatarHudPlate", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            plate.transform.SetParent(h, false); DeckShellKit.Place(plate.rectTransform, new Vector4(ox + 0f, oy + 0f, pw, ph));
            plate.sprite = plateSprite; plate.raycastTarget = false; plate.enabled = plateSprite != null;
            if (plateSprite == null) { plate.enabled = true; plate.color = new Color(0.05f, 0.05f, 0.08f, 0.8f); }
            PlateField sock = PlateTextField.Load("AvatarPlate_Left", "avatar_socket", "UI/plate_text_fields_battle4dv1"), well = PlateTextField.Load("AvatarPlate_Left", "hp_well", "UI/plate_text_fields_battle4dv1");
            Sprite portrait = Resources.Load<Sprite>("UI/Portraits/Paladin");
            if (portrait != null)
            {
                var mask = new GameObject("AvatarHudPortraitMask", typeof(RectTransform), typeof(Image), typeof(Mask));
                mask.transform.SetParent(h, false);
                DeckShellKit.Place((RectTransform)mask.transform, new Vector4(ox + sock.x0 * pw, oy + sock.y0 * ph, (sock.x1 - sock.x0) * pw, (sock.y1 - sock.y0) * ph));
                Image mi = mask.GetComponent<Image>(); mi.sprite = ArcaneUiSprites.Disc(); mi.raycastTarget = false; mask.GetComponent<Mask>().showMaskGraphic = false;
                var pg = new GameObject("AvatarHudPortrait", typeof(RectTransform), typeof(Image));
                pg.transform.SetParent(mask.transform, false);
                var pr = (RectTransform)pg.transform; pr.anchorMin = new Vector2(-0.1f, -0.2f); pr.anchorMax = new Vector2(1.1f, 1f); pr.offsetMin = pr.offsetMax = Vector2.zero;
                Image pi = pg.GetComponent<Image>(); pi.sprite = portrait; pi.preserveAspect = true; pi.raycastTarget = false;
            }
            int hp = profile != null && profile.Empire != null ? profile.Empire.StartingAvatarHealth : 0, cap = profile != null && profile.Empire != null ? profile.Empire.ResourceCap : 0, start = profile != null && profile.Empire != null ? profile.Empire.Turn1Resource : 0;
            Text name = FormationText(h, "AvatarHudName", StringTable.T("deckbuilderpresenter.avatar_hud", "AVATAR"), Vector4.zero, 22, TextAnchor.MiddleLeft, true);
            float nameX = ox + Mathf.Max(well.x0, sock.x1 + 0.02f) * pw;      // CR-605: starts right of the portrait socket, never on the portrait
            float nameTop = oy + 0.03f * ph, nameH = Mathf.Max(24f, oy + well.y0 * ph - nameTop - 3f);      // CR-628: the name ends above the HP bar (it used 0.30 of the plate and its lower half stood on the bar)
            DeckShellKit.Place(name.rectTransform, new Vector4(nameX, nameTop, ox + well.x1 * pw - nameX, nameH));
            DeckShellKit.AddScrim(h, "Scrim_AvatarName", new Vector4(nameX - 4f, nameTop - 1f, ox + well.x1 * pw - nameX + 8f, nameH + 2f)); { Transform scn = h.Find("Scrim_AvatarName"); if (scn != null) scn.SetSiblingIndex(name.transform.GetSiblingIndex()); }
            name.resizeTextForBestFit = true; name.resizeTextMinSize = 18; name.resizeTextMaxSize = 22; name.verticalOverflow = VerticalWrapMode.Truncate;
            GrooveFill bar = GrooveFill.Create(h, "AvatarHudHp", new Rect(ox + well.x0 * pw, oy + well.y0 * ph, (well.x1 - well.x0) * pw, (well.y1 - well.y0) * ph), new Color(0.86f, 0.18f, 0.16f), false);
            bar.SetInstant(1f);
            Text hpText = FormationText(h, "AvatarHudHpText", "HP " + hp, Vector4.zero, 22, TextAnchor.MiddleCenter, true);
            DeckShellKit.Place(hpText.rectTransform, new Vector4(ox + well.x0 * pw, oy + well.y0 * ph, (well.x1 - well.x0) * pw, (well.y1 - well.y0) * ph));
            hpText.resizeTextForBestFit = false; hpText.fontSize = Mathf.Clamp(Mathf.FloorToInt((well.y1 - well.y0) * ph * 0.95f), 14, 22); hpText.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 14; hpText.horizontalOverflow = HorizontalWrapMode.Overflow; hpText.verticalOverflow = VerticalWrapMode.Overflow;      /* CR-1450: the HP number is sized to the plate's HP well (it stood 22 px tall on a 17 px well and crossed the plate) */      // CR-928: the HP well is 17 px tall
            // energy row under the plate: the battle's orb and the avatar's opening / maximum resource
            var orbGo = new GameObject("AvatarHudOrb", typeof(RectTransform), typeof(Image)); orbGo.transform.SetParent(h, false);
            DeckShellKit.Place((RectTransform)orbGo.transform, new Vector4(ox + 10f, oy + ph + 4f, 30f, 30f));
            Image orb = orbGo.GetComponent<Image>(); orb.sprite = Resources.Load<Sprite>("UI/Battle4DV1/pieces/Energy_Orb"); orb.preserveAspect = true; orb.raycastTarget = false; orb.enabled = orb.sprite != null;
            Text en = FormationText(h, "AvatarHudEnergy", StringTable.F("deckbuilderpresenter.avatar_hud_energy", "RESOURCE {0} / {1}", start, cap), Vector4.zero, 22, TextAnchor.MiddleLeft, true);
            DeckShellKit.Place(en.rectTransform, new Vector4(ox + 46f, oy + ph + 8f, 190f, 28f));      // P2354: a dedicated energy band below the HP well
            DeckShellKit.AddScrim(h, "Scrim_AvatarEnergy", new Vector4(ox + 4f, oy + ph + 6f, 232f, 32f)); { Transform sce = h.Find("Scrim_AvatarEnergy"); if (sce != null) sce.SetSiblingIndex(orbGo.transform.GetSiblingIndex()); }      // CR-605: a dark plate under the orb and the label
            en.resizeTextForBestFit = true; en.resizeTextMinSize = 18; en.resizeTextMaxSize = 20; en.horizontalOverflow = HorizontalWrapMode.Wrap; en.verticalOverflow = VerticalWrapMode.Truncate;
        }

        /// <summary>A placed card is never wider than 1.15 x the ring pitch (the gap between neighbouring ring centres).</summary>
        public const float FormationTilePitchFactor = 1.15f;
        public static float FormationTileMaxWidth(float ringPitch) => FormationTilePitchFactor * ringPitch;

        /// <summary>Canvas y (top-left origin) of the centre of a card tile of height tileH whose FEET stand on the ring centre (painted plate: feet 11 px x scale below the tile's own centre line), kept under the 96 px header.</summary>
        public static float FormationTileCenterY(float ringCenterY, float tileH, float scale, bool painted)
        {
            float cy = painted ? ringCenterY - (tileH * 0.5f - 11f * scale) : ringCenterY - 4f;
            return Mathf.Max(cy, 100f + tileH * 0.5f);
        }

        /// <summary>The tap area of a slot: the ring plus the card standing on it.</summary>
        private static Vector4 FormationHitBox(int row, int col)
        {
            Rect r = FormationRing(row, col);
            return ToBox(r);      // R4: the hit box IS the slot (no extension upward)
        }

        private void BuildFormationTile(Transform root, Lane lane, int slotIndex, Vector4 box, Card occupant)
        {
            GameObject tile = new GameObject($"FormationTile_{lane}_{slotIndex}", typeof(RectTransform), typeof(Image), typeof(Button));
UIInteractionStateAttachment.Attach(tile.GetComponent<Button>(), UIDesignTokens.FrameTier.Tier3Utility);
            tile.transform.SetParent(root, false);
            DeckShellKit.Place((RectTransform)tile.transform, box);
            Image img = tile.GetComponent<Image>();
            img.sprite = occupant == null ? (Resources.Load<Sprite>("UI/Lineup3DV1/pieces/Empty_Slot_Crosshair") ?? Resources.Load<Sprite>("UI/Lineup3DV1/pieces/Cell_Frame_1")) : null;
            img.preserveAspect = occupant == null;
            img.color = occupant == null && img.sprite != null ? Color.white : new Color(0f, 0f, 0f, 0f); // Formation uses the approved empty Battle4DV1 slot; occupied tiles remain transparent hit areas.
            img.raycastTarget = true;
            Button b = tile.GetComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            tile.AddComponent<FormationTileTarget>().Lane = lane;
            Lane captureLane = lane;
            Card captureOccupant = occupant;
            b.onClick.AddListener(() =>
            {
                if (captureOccupant != null) { _fpSelected = captureOccupant; _fpMessage = string.Empty; RebuildFormationBoard(); return; }
                if (_fpSelected != null) DropFormationCard(_fpSelected, captureLane);
            });
            // The tile is drawn first; the occupant's face is added after it, above, and takes no input (the tile owns the tap).
        }

        /// <summary>Places (or moves) a card onto a lane of the preview board, or says why not. Tap and drag both land here.</summary>
        private void DropFormationCard(Card card, Lane lane)
        {
            if (card == null) return;
            _fpSelected = card;
            if (_preview.Place(card, lane)) _fpMessage = string.Empty;
            else _fpMessage = StringTable.F("deckbuilderpresenter.no_room_in_the", "No room in the {0} lane (three slots; a 5-star or higher card takes two).", (lane == Lane.Back ? StringTable.T("deckbuilderpresenter.back_line", "Back line") : lane.ToString()));
            RebuildFormationBoard();
        }

        private static void StripCardInput(GameObject face)
        {
            Button fb = face.GetComponent<Button>();
            if (fb != null) DestroyImmediate(fb);
            foreach (Graphic g in face.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
        }

        private static void AddSelectionRing(Transform root, Vector4 box)
        {
            // CR-634: the selection highlight is the Cards3DV1 Frame_Reveal_Glow (transparent centre, alpha 0 at the middle), drawn at its own ratio and centred on the card box: the card art, number and stat badges stay visible
            GameObject go = new GameObject("SelectionRing", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(root, false);
            DeckShellKit.Place((RectTransform)go.transform, box);
            Image ring = go.GetComponent<Image>();
            ring.sprite = EmpireSpriteLoader.Load("UI/Cards3DV1/pieces/Frame_Reveal_Glow"); ring.type = Image.Type.Simple; ring.preserveAspect = true; ring.color = Color.white; ring.enabled = ring.sprite != null;
            ring.raycastTarget = false;
        }

        private static void AddFormationButton(Transform root, string name, string label, Vector4 box, UnityEngine.Events.UnityAction onClick, string cards3dPiece = "Evolution_Button_Silver")
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
UIInteractionStateAttachment.Attach(go.GetComponent<Button>(), UIDesignTokens.FrameTier.Tier3Utility);
            go.transform.SetParent(root, false);
            DeckShellKit.Place((RectTransform)go.transform, box);
            Image img = go.GetComponent<Image>();
            if (label.Length > 2) DeckShellKit.SkinCards3DButton(img, cards3dPiece);      // CR-197: a Cards3DV1 kit button, not the old brass plate
            else DeckShellKit.SkinButton(img, "Collection_UpgradeButton_Empty", false);
            if (img.sprite == null) img.color = new Color(0.66f, 0.43f, 0.1f, 0.95f);
            Button b = go.GetComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(onClick);
            TouchTarget.Expand(img);      // CR-522: Auto / Recommended / Save / Remove / tray arrows: 88 px hit area
            if (name == "Btn_Auto" || name == "Btn_Recommended" || name == "Btn_SaveFormation") img.raycastPadding = new Vector4(0f, -70f, 0f, 0f); // AD-61: preserve the visible 241x56 plate while extending only downward to y=870.
            else if (name == "Btn_TrayPrev" || name == "Btn_TrayNext") img.raycastPadding = new Vector4(-33f, -33f, -33f, -33f); // AD-62: 126x126 centred hit region.
            Text t = FormationText(go.transform, "Text", label, new Vector4(0f, 0f, 0f, 0f), 24, TextAnchor.MiddleCenter, true);
            UISharedFoundation.StretchFull(t.rectTransform);
            if (label.Length > 6) { t.rectTransform.offsetMin = new Vector2(24f, 0f); t.rectTransform.offsetMax = new Vector2(-24f, 0f); }      // CR-1450: a long label (RECOMMENDED) is padded 24 px each side inside the button's ornaments, never touching them
            t.color = new Color(0.12f, 0.08f, 0.02f);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = 24; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;      // CR-628
        }

        private static void AddFormationTextButton(Transform root, string name, string label, Vector4 box, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            UIInteractionStateAttachment.Attach(go.GetComponent<Button>(), UIDesignTokens.FrameTier.Tier3Utility);
            go.transform.SetParent(root, false);
            DeckShellKit.Place((RectTransform)go.transform, box);
            Button button = go.GetComponent<Button>();
            button.transition = Selectable.Transition.None;
            Image hit = go.GetComponent<Image>(); hit.color = new Color(1f, 1f, 1f, 0.004f); hit.raycastTarget = true; go.GetComponent<CanvasRenderer>().cullTransparentMesh = false; button.targetGraphic = hit;      // BTNFIX: a text-only button had no Graphic at all, so a tap at its centre hit nothing
            button.onClick.AddListener(onClick);
            Text text = FormationText(go.transform, "Text", label, new Vector4(0f, 0f, 0f, 0f), 18, TextAnchor.MiddleCenter, false);
            UISharedFoundation.StretchFull(text.rectTransform);
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 14;
            text.resizeTextMaxSize = 18;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.color = DeckShellKit.Ivory;
        }

        private static string SplitCamel(string s) => System.Text.RegularExpressions.Regex.Replace(s, "(?<=[a-z])(?=[A-Z])", " ").ToUpperInvariant();

        /// <summary>Cinzel text at a canvas box (left, top, width, height); best-fit to an 18 px floor and clipped to the box.</summary>
        private static Text FormationText(Transform parent, string name, string content, Vector4 box, int size, TextAnchor anchor, bool bold)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            if (box.z > 0f) DeckShellKit.Place((RectTransform)go.transform, box);
            Text t = go.GetComponent<Text>();
            t.font = bold ? HomeArtBoundLayout.CinzelBold() : HomeArtBoundLayout.CinzelRegular();
            t.text = content;
            t.fontSize = Mathf.Max(18, size);
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.alignment = anchor;
            t.color = DeckShellKit.Ivory;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 18;
            t.resizeTextMaxSize = Mathf.Max(18, size);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>MS-62: what AUTO-FILL does today (BS-18 will define the final rule; this states the existing logic in ApplyRecommendedDeck).</summary>
        public static string RecommendedRuleCopy => StringTable.T("deckbuilderpresenter.fills_your_strongest_cards_saved_on", "Fills your strongest cards. Saved on confirm.");

        /// <summary>MS-62: "Deck n / slots", then the next paid Barracks milestone that adds a slot (PlayerEmpireData paid milestones).</summary>
        private string DeckBannerText()
        {
            int level = profile != null && profile.Empire != null ? profile.Empire.BarracksLevel : 1;
            string next = PlayerEmpireData.TryGetNextDeckSlotMilestone(level, out int msLevel, out int msSlots)
                ? $"next slot at Barracks Lv {msLevel}"
                : StringTable.T("deckbuilderpresenter.barracks_at_its_last_slot_milestone", "Barracks at its last slot milestone");
            return $"Deck {activeDeck.Count} / {deckSizeLimit}   ·   {next}";
        }

        private void RefreshCollectionUI()
        {
            RefreshDeckChips();
            List<DeckCardData> visible = OnlyTestRarity(DeckBuilderSpec.FilterAndSort(ownedCollectionCards, activeDeck.Select(c => c.id).ToArray(), _showInDeck, _elementFilter, DeckSortModes[_sortMode]));
            bool hasCards = visible.Count > 0;
            if (collectionEmptyText != null)
            {
                collectionEmptyText.enabled = !hasCards;
            }

            if (!hasCards)
            {
                foreach (GameObject cell in collectionCellPool) if (cell != null) cell.SetActive(false);
                return;
            }
            RefreshCollectionCells(visible);
        }

        /// <summary>The owned-card grid: one tile per visible card inside a GridLayoutGroup content (the same proven path as the Cards tab and the active deck). The earlier recycled pool with hand-positioned cells never drew
        /// in the real render (the tiles were created but the manually sized content left them outside what the scroll view showed), so the grid is laid out by the layout group and rebuilt on every refresh.</summary>
        private void RefreshCollectionCells(List<DeckCardData> visible = null)
        {
            if (collectionGridTransform == null) return;
            visible = visible ?? OnlyTestRarity(DeckBuilderSpec.FilterAndSort(ownedCollectionCards, activeDeck.Select(c => c.id).ToArray(), _showInDeck, _elementFilter, DeckSortModes[_sortMode]));
            RectTransform contentRt0 = collectionGridTransform as RectTransform;
            bool wasAtTop = contentRt0 == null || contentRt0.anchoredPosition.y < 1f;      // R4: a list that was at the top stays at the top after a rebuild (the first row's badges were clipped)
            DestroyAllChildren(collectionGridTransform);
            collectionCellPool.Clear();
            foreach (DeckCardData card in visible)
            {
                GameObject cell = CreateCardVisual("Card_" + card.id, card, false);
                cell.transform.SetParent(collectionGridTransform, false);
                cell.transform.localScale = Vector3.one;
                collectionCellPool.Add(cell);
                Button btn = cell.GetComponent<Button>();
                DeckCardData captured = card;
                btn.onClick.AddListener(() => AddCardToDeck(captured));
                btn.interactable = CanAddCard(captured);
            }
            RectTransform content = collectionGridTransform as RectTransform;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            if (wasAtTop && content != null && collectionScroll != null) { collectionScroll.StopMovement(); Canvas.ForceUpdateCanvases(); collectionScroll.verticalNormalizedPosition = 1f; }      // R4: the ScrollRect kept normalized position 0 while the content grew from empty to 85 cards, so the list opened at its END (cost 6-7 cards, first row clipped); it opens at the top
        }

        private void RefreshDeckUI()
        {
            DestroyAllChildren(deckListTransform);

            if (deckEmptyText != null)
            {
                deckEmptyText.enabled = activeDeck.Count == 0;
            }

            for (int i = 0; i < activeDeck.Count; i++)
            {
                var card = activeDeck[i];
                int index = i;

                GameObject rowObj = CreateCardVisual($"DeckRow_{i}", card, true);
                rowObj.transform.SetParent(deckListTransform, false);
                rowObj.transform.localScale = Vector3.one;

                Button btn = rowObj.GetComponent<Button>();
                btn.onClick.AddListener(() => RemoveCardFromDeck(index));
            }

            // MS-41: the empty slots are drawn too, so a part-built deck still shows its whole 10-slot shape instead of an empty lower half.
            for (int i = activeDeck.Count; i < deckSizeLimit; i++)
            {
                // WH-49c: the baked slot frame is the empty slot; this is an invisible spacer that keeps the grid cell
                GameObject slot = new GameObject($"DeckSlot_{i}", typeof(RectTransform));
                slot.transform.SetParent(deckListTransform, false);
                slot.transform.localScale = Vector3.one;
            }

            UpdateDeckUIState();
        }

        /// <summary>CR-1688 item 3: the gold frame piece the Deck screen draws behind its cards (Cards3DV1 Deck_Slot_01), laid over a placed Formation card, stretched to the tile; no input.</summary>
        private static void AddBoardGoldFrame(RectTransform face)
        {
            Sprite sp = Resources.Load<Sprite>("UI/Cards3DV1/pieces/Deck_Slot_01");
            if (face == null || sp == null) return;
            var go = new GameObject("BoardGoldFrame", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(face, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(-3f, -3f); rt.offsetMax = new Vector2(3f, 3f);
            Image im = go.GetComponent<Image>(); im.sprite = sp; im.raycastTarget = false; im.preserveAspect = false; im.color = Color.white;
        }

        private void AddCardToDeck(DeckCardData card)
        {
            if (!CanAddCard(card))
            {
                UpdateDeckUIState();
                return;
            }

            activeDeck.Add(card);
            RefreshAllUI();
        }

        private void RemoveCardFromDeck(int index)
        {
            if (index >= 0 && index < activeDeck.Count)
            {
                activeDeck.RemoveAt(index);
                RefreshAllUI();
            }
        }

        private void ApplyRecommendedDeck()
        {
            activeDeck.Clear();
            activeDeck.AddRange(DeckBuilderSpec.AutoFill(ownedCollectionCards, deckSizeLimit));

            RefreshAllUI();
        }

        private void ConfirmDeck()
        {
            if (!CanConfirmDeck())
            {
                UpdateDeckUIState();
                return;
            }

            if (profile == null)
            {
                return;
            }

            if (_deckSlot == 1)
            {
                // DECK 2 is the compare draft: it saves as a second saved deck and never touches the battle deck
                SavedDecks.Upsert(profile, SecondDeckId, "Deck 2", activeDeck.Select(c => c.id), null, p => { SaveManager.Save(); return true; });
                UpdateDeckUIState();
                return;
            }

            profile.activeDeckCardIds.Clear();
            foreach (DeckCardData card in activeDeck)
            {
                profile.activeDeckCardIds.Add(card.id);
            }

            SaveManager.Save();
            { int lineup = 0; foreach (Lane bl in FormationPreview.Lanes) lineup += FormationSession.IdsFor(bl).Count; BetaLog.Event("formation_saved", "deck=" + activeDeck.Count + " lineup=" + lineup); }      // CR-1585
            QuestChainCounters.Increment("save_formation");
            UpdateDeckUIState();
        }

        private void RefreshAllUI()
        {
            if (walletStrip != null) walletStrip.Refresh();
            RefreshCollectionUI();
            RefreshDeckUI();
        }

        private void UpdateDeckUIState()
        {
            if (deckStatusText != null)
            {
                deckStatusText.text = GetConfirmStatusText();
            }

            RebuildCostCurve();
            RefreshDeckFrames();
            RefreshDeckChips();

            if (confirmDeckButton != null)
            {
                confirmDeckButton.interactable = CanConfirmDeck();
            }

            if (recommendedDeckButton != null)
            {
                recommendedDeckButton.interactable = ownedCollectionCards.Count > 0;
            }
        }

        private bool CanConfirmDeck()
        {
            if (ownedCollectionCards.Count == 0)
            {
                return false;
            }

            if (activeDeck.Count != deckSizeLimit)
            {
                return false;
            }

            HashSet<string> seenIds = new HashSet<string>();
            foreach (DeckCardData card in activeDeck)
            {
                if (!ownedCardsById.ContainsKey(card.id) || !seenIds.Add(card.id))
                {
                    return false;
                }
            }

            return true;
        }

        private bool CanAddCard(DeckCardData card)
        {
            if (card == null || activeDeck.Count >= deckSizeLimit)
            {
                return false;
            }

            return !IsCardInDeck(card.id);
        }

        private bool IsCardInDeck(string cardId)
        {
            foreach (DeckCardData card in activeDeck)
            {
                if (card.id == cardId)
                {
                    return true;
                }
            }

            return false;
        }

        private string GetConfirmStatusText()
        {
            string guidance = FormatConfirmedDeckRequiredGuidance(deckSizeLimit);

            if (ownedCollectionCards.Count == 0)
            {
                return $"{guidance} No owned cards are available yet.";
            }

            if (activeDeck.Count < deckSizeLimit)
            {
                int missingCards = deckSizeLimit - activeDeck.Count;
                return $"{guidance} Add {missingCards} more card{(missingCards == 1 ? string.Empty : "s")} ({activeDeck.Count}/{deckSizeLimit}).";
            }

            if (!CanConfirmDeck())
            {
                return $"{guidance} Deck must contain unique owned cards only.";
            }

            if (_deckSlot == 1)
                return IsSavedDeckConfirmedAndMatchingActive()
                    ? StringTable.T("deckbuilderpresenter.deck_2_saved", "Deck 2 saved. It is for comparing: Deck 1 is the battle deck.")
                    : StringTable.T("deckbuilderpresenter.deck_2_unsaved", "Deck 2 is complete. Confirm to save it, then compare it with Deck 1.");

            if (IsSavedDeckConfirmedAndMatchingActive())
            {
                return StringTable.T("deckbuilderpresenter.deck_confirmed_and_ready_for_campaig", "Deck confirmed and ready for Campaign and battles.");
            }

            return StringTable.T("deckbuilderpresenter.deck_complete_tap_confirm_save_deck", "Deck complete — tap Confirm / Save Deck before Campaign or a battle.");
        }

        /// <summary>True when the profile already has a legal confirmed deck that matches the
        /// current builder selection (post-Confirm Soft status).</summary>
        private bool IsSavedDeckConfirmedAndMatchingActive()
        {
            List<string> savedIds = _deckSlot == 1 ? profile?.savedDecks?.FirstOrDefault(d => d != null && d.deckId == SecondDeckId)?.cardIds : profile?.activeDeckCardIds;
            if (savedIds == null || savedIds.Count != deckSizeLimit)
                return false;
            if (activeDeck.Count != deckSizeLimit)
                return false;

            var saved = new HashSet<string>(savedIds);
            if (saved.Count != deckSizeLimit)
                return false;

            foreach (DeckCardData card in activeDeck)
            {
                if (card == null || !saved.Contains(card.id))
                    return false;
            }

            return true;
        }

        /// <summary>Active Deck tile (2:3). Five of these plus 12px spacing and 8px padding fit the 758px deck viewport.</summary>
        public static readonly Vector2 CompactTilePx = new Vector2(136f, 204f);

        /// <summary>Normalised regions inside the frame's drawn rectangle (TileFace): cost row, art window, name band, stat band.
        /// They never overlap each other and all stay inside the frame interior.</summary>
        public readonly struct TileRegion
        {
            public readonly float left, bottom, right, top;
            public TileRegion(float l, float b, float r, float t) { left = l; bottom = b; right = r; top = t; }
        }
        // Fractions of the frame's INTERIOR box (see FrameInterior): cost row, art window, name band, stat band.
        public static readonly TileRegion TileCost = new TileRegion(0.03f, 0.86f, 0.36f, 0.97f);
        public static readonly TileRegion TileArt = new TileRegion(0.06f, 0.44f, 0.94f, 0.84f);
        public static readonly TileRegion TileName = new TileRegion(0.04f, 0.30f, 0.96f, 0.42f);
        public static readonly TileRegion TileAtk = new TileRegion(0.04f, 0.13f, 0.50f, 0.28f);
        public static readonly TileRegion TileHp = new TileRegion(0.50f, 0.13f, 0.96f, 0.28f);

        /// <summary>The dark interior of each approved rarity frame, as fractions of the frame image (measured from the frame art:
        /// the frames are asymmetric inside their images, so one shared inset would put text on the rim of some rarities).
        /// x0/x1 are the interior's left/right; y0/y1 its bottom/top (the centre ornaments intrude only at the very ends).</summary>
        public static Rect FrameInterior(int rarity)
        {
            float x0, x1;
            if (rarity >= 6) { x0 = 0.188f; x1 = 0.725f; }        // Legendary_Card_Frame (400x460)
            else if (rarity >= 4) { x0 = 0.200f; x1 = 0.853f; }    // Epic_Card_Frame
            else if (rarity >= 3) { x0 = 0.197f; x1 = 0.818f; }    // Rare_Card_Frame
            else { x0 = 0.238f; x1 = 0.903f; }                     // Common_Card_Frame
            const float pad = 0.02f, y0 = 0.15f, y1 = 0.85f;
            return Rect.MinMaxRect(x0 + pad, y0, x1 - pad, y1);
        }

        /// <summary>Places a region of the frame's drawn rectangle (centered in the 2:3 tile) as anchors on the tile.</summary>
        private static void PlaceInFace(RectTransform rt, Vector2 tile, float faceW, float faceH, TileRegion r, Rect interior)
        {
            float x0 = (tile.x - faceW) * 0.5f / tile.x, y0 = (tile.y - faceH) * 0.5f / tile.y;
            float fx = faceW / tile.x, fy = faceH / tile.y;
            // region (0..1 inside the interior) -> face fraction -> tile anchors
            float L = interior.xMin + r.left * interior.width, R = interior.xMin + r.right * interior.width;
            float B = interior.yMin + r.bottom * interior.height, T = interior.yMin + r.top * interior.height;
            SetLocalNormalisedRect(rt, x0 + L * fx, y0 + B * fy, x0 + R * fx, y0 + T * fy);
        }

        /// <summary>Text can never spill out of its rect: best-fit shrinks it down to a readable floor, and anything longer is clipped by the rect.</summary>
        private static void FitTextInRect(Text text, int maxSize)
        {
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 18;
            text.resizeTextMaxSize = maxSize;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
        }

        private GameObject CreateCardVisual(string objectName, DeckCardData card, bool compact)
        {
            // Approved rarity frames + existing CardArt/*.jpg (aspect preserved); no generic V1 composition tile.
            Vector2 cardSize = compact ? _deckTile : new Vector2(OwnedCellW, OwnedCellH); // 2:3; a card is built at its real cell size (a face built larger and squeezed cuts its name band and text off)
            GameObject cardObj = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
UIInteractionStateAttachment.Attach(cardObj.GetComponent<Button>(), UIDesignTokens.FrameTier.Tier3Utility);
            cardObj.GetComponent<RectTransform>().sizeDelta = compact ? cardSize : new Vector2(cardSize.x, cardSize.y + OwnedLabelH);      // CR-1164: an owned cell is the card plus its name label

            Image cardHit = cardObj.GetComponent<Image>();
            cardHit.color = new Color(1f, 1f, 1f, 0.01f);
            Button cardButton = cardObj.GetComponent<Button>();
            cardButton.targetGraphic = cardHit;
            cardButton.transition = Selectable.Transition.ColorTint;
            cardButton.colors = new ColorBlock
            {
                normalColor = Color.white,
                highlightedColor = new Color(0.8f, 1f, 1f, 1f),
                pressedColor = new Color(0.7f, 0.9f, 0.95f, 1f),
                selectedColor = Color.white,
                disabledColor = new Color(0.45f, 0.48f, 0.5f, 1f),
                colorMultiplier = 1f,
                fadeDuration = 0.08f
            };

            Card resolvedForTile = cardDatabase != null ? cardDatabase.GetCard(card.id) : null;
            Sprite fallbackArt = resolvedForTile != null && cardDatabase != null ? cardDatabase.GetArt(resolvedForTile) : null;
            var tileContent = CardTileCompositionV1.ContentFromCard(
                card.id,
                card.cardName,
                card.cost,
                card.attack,
                card.health,
                resolvedForTile,
                fallbackArt);

            // CR-26: the ONE card face (KIT_CARD_FACE_V2) via CardTileView: rarity frame 1-7, window-cropped art, cost diamond, sword / heart plates, name band.
            // A card already in the deck shows the selection glow (a variant of the same face, never a second border).
            bool inDeck = !compact && IsCardInDeck(card.id);
            RectTransform face = CardTileView.Build(cardObj.transform, resolvedForTile, card.cardName, card.cost, card.attack, card.health, fallbackArt,
                compact ? CardTileSize.DeckCompact : CardTileSize.Deck, CardTileState.Normal, compact: compact, sizeOverride: cardSize, evolutionStep: card.evolutionStep); // compact = the Board face: cost, attack and health plates, no name band at this size
            face.anchorMin = Vector2.zero; face.anchorMax = Vector2.one; face.offsetMin = Vector2.zero; face.offsetMax = Vector2.zero;
            if (!compact)
            {   // CR-1164 (P1164): the card at the top of the cell, its name (one line, clipped to the cell) under it
                face.anchorMin = new Vector2(0f, 1f); face.anchorMax = new Vector2(1f, 1f); face.offsetMin = new Vector2(0f, -cardSize.y); face.offsetMax = Vector2.zero;
                var clip = new GameObject("NameLabel", typeof(RectTransform), typeof(RectMask2D)); clip.transform.SetParent(cardObj.transform, false);
                var cr = (RectTransform)clip.transform; cr.anchorMin = new Vector2(0f, 0f); cr.anchorMax = new Vector2(1f, 0f); cr.pivot = new Vector2(0.5f, 0f); cr.sizeDelta = new Vector2(0f, OwnedLabelH); cr.anchoredPosition = Vector2.zero;
                var tg = new GameObject("Text", typeof(RectTransform), typeof(Text)); tg.transform.SetParent(clip.transform, false);
                var tr = (RectTransform)tg.transform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
                Text nl = tg.GetComponent<Text>(); nl.font = HomeArtBoundLayout.CinzelBold() ?? MyriadOfDragons.UI.BodyFont.Regular(); nl.fontStyle = FontStyle.Bold; nl.alignment = TextAnchor.MiddleCenter; nl.color = new Color(0.96f, 0.92f, 0.8f, 1f); nl.raycastTarget = false;
                nl.text = card.cardName ?? string.Empty; nl.horizontalOverflow = HorizontalWrapMode.Overflow; nl.verticalOverflow = VerticalWrapMode.Overflow;
                tg.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 12;      // card names keep their small-size exception (CR-669; CR-1189: down to 12 px): the skin does not lift it
                float labelW = cardSize.x - 6f;      // CR-1189: the largest size from 16 px down to 12 px at which the MEASURED name fits one line; if 12 px does not fit, two lines of 12 px (the label is 30 px high); never cut
                bool twoLines;
                {   // CR-1427 (P1427): the name plate is coloured by rarity with readable text; a card in the active deck keeps its blue name (CR-1279) on a darkened plate; no blue glow
                    int rar = Mathf.Clamp(card.rarity > 0 ? card.rarity : 1, 1, 7);
                    var pl = new GameObject("RarityPlate", typeof(RectTransform), typeof(Image)); pl.transform.SetParent(clip.transform, false); pl.transform.SetAsFirstSibling();
                    var pr = (RectTransform)pl.transform; pr.anchorMin = Vector2.zero; pr.anchorMax = Vector2.one; pr.offsetMin = pr.offsetMax = Vector2.zero;
                    Image pi = pl.GetComponent<Image>(); pi.raycastTarget = false; pi.color = inDeck ? Color.Lerp(ColorSafety.RarityColor(rar), Color.black, 0.62f) : ColorSafety.RarityColor(rar);
                    nl.color = inDeck ? new Color(0.62f, 0.8f, 1f, 1f) : ColorSafety.RarityTextColor(rar);
                }
                twoLines = false; nl.fontSize = 14; tg.GetComponent<CinzelScreenSkin.SmallTextFloor>().Min = 14;      // CR-1450: ONE name size (14 px) on every card; a name wider than the plate is cut with an ellipsis, never shrunk to a different size
                nl.horizontalOverflow = HorizontalWrapMode.Overflow; nl.verticalOverflow = VerticalWrapMode.Overflow; nl.alignment = TextAnchor.MiddleCenter;
                {
                    string full = nl.text; int keep = full.Length;
                    while (keep > 1 && (nl.preferredWidth > labelW || (nl.text = full.Substring(0, keep) + (keep < full.Length ? "…" : string.Empty)) == null)) { keep--; nl.text = full.Substring(0, keep) + "…"; if (nl.preferredWidth <= labelW) break; }
                }
            }
            if (card.evolutionStep >= EvolutionStatBonus.BonusStep)
            {
                Card tileBase = resolvedForTile;
                (int tileAttackBonus, int tileHealthBonus) = tileBase != null ? EvolutionStatBonus.BonusFor(tileBase.Attack, tileBase.BaseHealth, card.evolutionStep) : (0, 0);
                if (tileAttackBonus > 0) AddStatArrow(cardObj.transform, new Vector2(28f, 24f + (compact ? 0f : OwnedLabelH)));
                if (tileHealthBonus > 0) AddStatArrow(cardObj.transform, new Vector2(cardSize.x - 28f, 24f + (compact ? 0f : OwnedLabelH)));
            }

            return cardObj;
        }

        private static void AddStatArrow(Transform parent, Vector2 position)
        {
            GameObject go = new GameObject("EvolvedStatArrow", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(0f, 0f); rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition = position; rect.sizeDelta = new Vector2(18f, 18f);
            Image image = go.GetComponent<Image>(); image.sprite = Resources.Load<Sprite>("UI/Cards3DV1/pieces/Evolution_Arrow"); image.color = Color.white; image.preserveAspect = true; image.raycastTarget = false;      // CR-619: the Cards3DV1 gold chevron replaces the DeckBuilderKit tray arrow
            go.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        private static void SetLocalNormalisedRect(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetScreenRectFromTopLeftPixels(RectTransform rect, float left, float top, float right, float bottom)
        {
            rect.anchorMin = new Vector2(left / 1920f, 1f - bottom / 1080f);
            rect.anchorMax = new Vector2(right / 1920f, 1f - top / 1080f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetNormalizedRect(RectTransform rect, float left, float bottom, float right, float top)
        {
            SetLocalNormalisedRect(rect, left, bottom, right, top);
        }

        /// <summary>Destroys every dynamically-created UI GameObject directly parented under
        /// root - only ever called on collectionGridTransform/deckListTransform, whose entire
        /// contents this class builds itself each refresh, never a project asset or
        /// scene-authored object. Snapshots children before destroying rather than iterating
        /// root's own child enumerator while mutating it - required for correctness under
        /// DestroyDynamicUIObject's DestroyImmediate path (which removes a child from its
        /// parent immediately, unlike Destroy's end-of-frame removal), not just a style
        /// preference.</summary>
        private void DestroyAllChildren(Transform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                DestroyDynamicUIObject(root.GetChild(i).gameObject);
            }
        }

        /// <summary>Destroys a dynamically-created Deck Builder UI GameObject safely in both
        /// Play Mode and EditMode. EditMode tests (DeckPersistenceTests) drive this presenter's
        /// real refresh/confirm/back-button paths directly - Destroy() only schedules removal
        /// for the end of the current frame, which never arrives outside Play Mode, and Unity
        /// logs an error ("Destroy may not be called from edit mode!") if it's used there
        /// anyway. Every call site this feeds is a card entry, a deck row, or the whole
        /// dynamically-built DeckBuilderCanvas - never a project asset or scene-authored
        /// object, so DestroyImmediate is safe here specifically.</summary>
        private void DestroyDynamicUIObject(GameObject target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                // Destroy() lands at the end of the frame: hide first so the outgoing canvas/row is never
                // live beside its replacement.
                target.SetActive(false);
                TransientUiDestroy.Now(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }

        private Text CreateTextElement(Transform parent, string objectName, string content, Vector2 position, int fontSize, TextAnchor alignment)
        {
            return CreateTextElement(parent, objectName, content, position, fontSize, alignment, new Vector2(500, 60));
        }

        private Text CreateTextElement(Transform parent, string objectName, string content, Vector2 position, int fontSize, TextAnchor alignment, Vector2 size)
        {
            GameObject textObj = new GameObject(objectName, typeof(RectTransform), typeof(Text));
            textObj.transform.SetParent(parent, false);
            textObj.transform.localScale = Vector3.one;

            Text txt = textObj.GetComponent<Text>();
            txt.text = content;
            txt.font = BodyFont.Regular();
            txt.fontSize = fontSize;
            txt.alignment = alignment;
            txt.color = Color.white;
            txt.supportRichText = true;
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 18;
            txt.resizeTextMaxSize = Mathf.Max(18, fontSize);
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Truncate;
            // Labels are decorative — root Button/Image must own the click hit.
            txt.raycastTarget = false;

            RectTransform rect = textObj.GetComponent<RectTransform>();
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            return txt;
        }

        private GameObject CreateButton(Transform parent, string name, string label, Vector2 position, Vector2 size, Color color)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
UIInteractionStateAttachment.Attach(btnObj.GetComponent<Button>(), UIDesignTokens.FrameTier.Tier3Utility);
            btnObj.transform.SetParent(parent, false);
            btnObj.transform.localScale = Vector3.one;

            btnObj.GetComponent<Image>().color = color;

            RectTransform rect = btnObj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            Text btnText = CreateTextElement(btnObj.transform, "Text", label, Vector2.zero, 24, TextAnchor.MiddleCenter, new Vector2(Mathf.Max(40f, size.x - 48f), size.y));
            btnText.resizeTextForBestFit = true; btnText.resizeTextMinSize = 18; btnText.resizeTextMaxSize = 24; // long captions stay inside the plate
            btnText.horizontalOverflow = HorizontalWrapMode.Wrap; btnText.verticalOverflow = VerticalWrapMode.Truncate;
            btnText.color = Color.white;
            btnText.fontStyle = FontStyle.Bold;
            UISharedFoundation.AddLocalGradientScrim(btnObj.transform, Vector2.zero, size, UISharedFoundation.GradientDirection.TopToBottom, 0.95f);
            return btnObj;
        }

        public void TeardownUI()
        {
            if (canvasObj == null) return;
            canvasObj.SetActive(false);
            DestroyDynamicUIObject(canvasObj);
            canvasObj = null;
        }

        private void OnDestroy()
        {
            TeardownUI();
        }
    }

    /// <summary>MS-41: marks a Formation preview tile with its lane so a drag can find where it was dropped.</summary>
    public sealed class FormationTileTarget : MonoBehaviour
    {
        public Lane Lane;
    }

    /// <summary>MS-41: drag a deck card onto a Formation preview tile. A ghost follows the pointer; on release the first tile under it receives the card.</summary>
    public sealed class FormationCardDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerUpHandler
    {
        private Transform _root;
        private Card _card;
        private System.Action<Card, Lane> _onDrop;
        private RectTransform _ghost;
        private RectTransform _canvasRect;
        private Canvas _canvas;

        public void Bind(Transform root, Card card, System.Action<Card, Lane> onDrop)
        {
            _root = root; _card = card; _onDrop = onDrop;
        }

        /// <summary>Owner QA 2026-11-08: a drag ghost must never outlive its drag. It is destroyed on any pointer up, on end-drag, and when this card is disabled or destroyed (the board rebuilds mid-drag).</summary>
        public bool HasGhostForTests => _ghost != null;
        private void DestroyGhost()
        {
            if (_ghost != null) TransientUiDestroy.Now(_ghost.gameObject);
            _ghost = null;
        }

        public void OnPointerUp(PointerEventData eventData) => DestroyGhost();
        private void OnDisable() => DestroyGhost();
        private void OnDestroy() => DestroyGhost();

        public void OnBeginDrag(PointerEventData eventData)
        {
            DestroyGhost();
            _canvas = GetComponentInParent<Canvas>();
            _canvasRect = _canvas != null ? (RectTransform)_canvas.transform : null;
            if (_canvasRect == null || _root == null) return;
            GameObject ghost = new GameObject("FormationDragGhost", typeof(RectTransform), typeof(Image));
            ghost.transform.SetParent(_canvas.transform, false);
            _ghost = (RectTransform)ghost.transform;
            _ghost.sizeDelta = new Vector2(100f, 150f);
            Image gi = ghost.GetComponent<Image>();
            gi.color = new Color(1f, 0.86f, 0.4f, 0.55f);
            gi.raycastTarget = false;
            Move(eventData);
        }

        public void OnDrag(PointerEventData eventData) => Move(eventData);

        private void Move(PointerEventData eventData)
        {
            if (_ghost == null || _canvasRect == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, eventData.position, _canvas.worldCamera, out Vector2 local))
                _ghost.anchoredPosition = local;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            DestroyGhost();
            if (EventSystem.current == null || _onDrop == null || _card == null) return;
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(eventData, hits);
            foreach (RaycastResult h in hits)
            {
                FormationTileTarget target = h.gameObject.GetComponentInParent<FormationTileTarget>();
                if (target != null) { _onDrop(_card, target.Lane); return; }
            }
        }
    }
}
