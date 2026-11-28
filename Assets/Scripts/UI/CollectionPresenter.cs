using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>Collection grid sort modes (Block X). Default preserves load order.</summary>
    public enum CollectionSortMode
    {
        Default = 0,
        NameAscending = 1,
        RarityDescending = 2,
    }

    /// <summary>
    /// Read-only Collection screen for P1 Task 1.
    /// Displays owned cards from <see cref="PlayerProfile.cardProgression"/> (V1) or legacy list.
    /// V1 duplicates can be burned or evolved via atomic save services.
    /// </summary>
    public partial class CollectionPresenter : MonoBehaviour
    {
        private GameObject _canvasObj;
        private Action _onBackToHomeAction;
        private Action _onOpenDeckBuilderAction;

        public GameObject CanvasObjectForTests => _canvasObj;

        private Text _ownedCountText;
        private MetagameWalletStrip _walletStrip;
        public MetagameWalletStrip WalletStripForTests => _walletStrip;
        private Text _permitPillText;
        private InputField _searchInput;
        private Transform _gridRoot;
        private Text _emptyStateText;
        private RectTransform _emptyStateRegion;

        /// <summary>Empty grid when the player owns nothing.</summary>
        public static string EmptyNoOwnedCopy => StringTable.T("collectionpresenter.no_owned_cards_to_display", "No owned cards to display.");
        /// <summary>Empty grid when search and/or class filter hide every owned card.</summary>
        public static string EmptyNoMatchCopy => StringTable.T("collectionpresenter.no_cards_match_your_search_or_filter", "No cards match your search or filter.");

        /// <summary>Null = All classes. Block V class filter.</summary>
        private CardClass? _classFilter;
        // MS-62: STATE chips (All / In deck / Can evolve / New). "New" = owned now but not in the set of cards seen when the Cards screen first opened this session
        // (no saved "new" flag exists and no Save change is allowed, so this is session-only).
        public enum StateFilter { All, InDeck, CanEvolve, New }
        private StateFilter _stateFilter = StateFilter.All;
        private readonly System.Collections.Generic.List<KeyValuePair<StateFilter, Image>> _stateChips = new System.Collections.Generic.List<KeyValuePair<StateFilter, Image>>();
        private static System.Collections.Generic.HashSet<string> _sessionSeenCardIds;
        private CollectionSortMode _sortMode = CollectionSortMode.Default;

        private Transform _detailActionsRoot;      // the panel of the BURN menu
        private Text _detailStatusText;            // the reason / cost / result line under the EVOLVE button
        private string _detailBodyCopy;            // the detail text of the selected card (what the tests read); the screen draws it in the name banner, the skill rows and the Evolve block
        private string _evolveCostLabel;           // "Evolve (500g + 1 Sacrifice)": the live cost of the next step
        private OwnedCardViewModel _selectedCard;

        private readonly List<OwnedCardViewModel> _allCards = new List<OwnedCardViewModel>();
        private readonly List<OwnedCardViewModel> _filteredCards = new List<OwnedCardViewModel>();

        private ICardFilter _filter = new NoOpCardFilter();
        private ICardSort _sort = new NoOpCardSort();

        private Action _onOpenFormationAction;

        public void Initialize(Action onBackToHome, Action onOpenDeckBuilder, Action onOpenFormation = null)
        {
            _onBackToHomeAction = onBackToHome;
            _onOpenDeckBuilderAction = onOpenDeckBuilder;
            _onOpenFormationAction = onOpenFormation;

            BuildUI();
            MyriadOfDragons.UI.GuidedTutorial.MetagameCoachMarks.ShowIfFirst(_canvasObj, "evolution");
            LoadOwnedCards();
            if (_sessionSeenCardIds == null) _sessionSeenCardIds = new System.Collections.Generic.HashSet<string>(_allCards.Select(c => c.CardId));
            ApplySearchFilterSortAndRender();
            if (_allCards.Count > 0) ShowDetail(_allCards[0]);
            UiMotionKit.AddGlowToButtons(_canvasObj.transform, "Btn_Evolve");
            UiMotionKit.AddPopIn(_canvasObj);
        }

        private void BuildUI()
        {
            TeardownUI();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();

            _canvasObj = new GameObject("CollectionCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvasObj.AddComponent<CanvasGroup>();
            _canvasObj.AddComponent<UITransitionDriver>().Begin(true, false);
            Canvas canvas = _canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            MotionKitDepth.Attach(_canvasObj.transform);

            CanvasScaler scaler = _canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = UISharedFoundation.MatchWidthOrHeight;

            // ONE backdrop: the tab's own Cards3DV1 library study (DeckShellKit.BindBackdrop); the flat token colour only shows if the sprite is missing
            GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgObj.transform.SetParent(_canvasObj.transform, false);
            Image bgImg = bgObj.GetComponent<Image>();
            Color panelBackground = UIFrozenTokens.ColorBackground;
            bgImg.color = new Color(panelBackground.r, panelBackground.g, panelBackground.b, 1f);
            bgImg.raycastTarget = false;
            DeckShellKit.BindBackdrop(bgImg, DeckShellTab.Cards);
            UISharedFoundation.StretchFull(bgObj.GetComponent<RectTransform>());

            BuildTabRail();            // the shell: CARDS / FORMATION / DECK
            BuildCardColumns();        // left: the big card; middle: name banner, art banner, skills and the Evolve block (CollectionPresenter.Cards3D.cs)
            BuildGridPanel();          // right: filter / search / sort chips, state chips and the owned-cards grid
            // R4: BS-DECISIONS-1 locks Cards = no wallet pills (Permits stay on the left column's pill); _walletStrip stays null, all uses are null-guarded.
            BuildBurnMenu();           // above everything but the Back button
            BuildBottomButtons();
            UiMotionKit.AddPress(_canvasObj.transform);
            UiMotionKit.AddGlare(_canvasObj.transform, "Card_");
            ClearCardDetail();
            ShowFirstCardInspection();      // CR-1567: the one-card inspection of the first session (once, skippable)
        }

        /// <summary>The shell tabs. The DECK tab is the screen's one route to the Deck Builder (it keeps the route name OpenDeckBuilderButton); FORMATION is the existing pre-battle formation entry.</summary>
        private void BuildTabRail()
        {
            DeckShellKit.BuildTabs(_canvasObj.transform, DeckShellTab.Cards, null,
                () => { if (_onOpenFormationAction != null) _onOpenFormationAction(); },
                () => { if (_onOpenDeckBuilderAction != null) _onOpenDeckBuilderAction(); }, includeCollection: true, collectionTabName: "OpenDeckBuilderButton");
        }

        private void RefreshGoldPill()
        {
            if (_walletStrip != null) _walletStrip.Refresh();
        }

        private void RefreshPermitPill()
        {
            if (_permitPillText == null) return;
            PlayerProfile profile = SaveManager.SaveData;
            int balance = profile != null ? profile.ascensionPermitBalance : 0;
            _permitPillText.text = $"{balance}/{CollectionSchemaRules.AscensionPermitHoardCap}";      // (CR-607: shown in full: its rect ends before the pill cap)
        }

        private void RefreshCurrencyPills()
        {
            RefreshGoldPill();
            RefreshPermitPill();
        }

        // ---- the right column: the owned-cards grid panel (px from the panel's top-left)
        public const float GridViewLeft = 20f, GridViewTop = 134f, GridViewW = 588f, GridViewH = 722f;      // R4: 42 px shorter: the OWNED pill lives BELOW the grid, never over a card row
        public static readonly Vector4 C3dStateChipRowLocal = new Vector4(12f, 80f, 0f, 56f);      // x, y, (width follows the chips), height

        private void BuildGridPanel()
        {
            GameObject panelObj = new GameObject("GridPanel", typeof(RectTransform), typeof(Image));
            panelObj.transform.SetParent(_canvasObj.transform, false);
            DeckShellKit.Place((RectTransform)panelObj.transform, C3dGridPanelBox);
            Image gridImg = panelObj.GetComponent<Image>();
            DeckShellKit.SkinPanel(gridImg, "C_GridPanel_FrameRing");      // the one panel frame of the tab (the middle column wears the same)
            gridImg.raycastTarget = false;
            Transform panel = panelObj.transform;
            Vector4 pb = C3dGridPanelBox;

            // chips: Filter (cycles the class filter), Search (the live search input) and Sort (cycles the sort mode)
            _c3dFilter = BuildChip(panel, "ChipFilter", "Chip_Filter", new Vector4(C3dChipFilterBox.x - pb.x, C3dChipFilterBox.y - pb.y, C3dChipFilterBox.z, C3dChipFilterBox.w), CycleClassFilter);
            _searchInput = BuildSearchChip(panel, "ChipSearch", new Vector4(C3dChipSearchBox.x - pb.x, C3dChipSearchBox.y - pb.y, C3dChipSearchBox.z, C3dChipSearchBox.w));
            _searchInput.onValueChanged.AddListener(_ => ApplySearchFilterSortAndRender());
            _c3dSort = BuildChip(panel, "ChipSort", "Chip_Sort", new Vector4(C3dChipSortBox.x - pb.x, C3dChipSortBox.y - pb.y, C3dChipSortBox.z, C3dChipSortBox.w), CycleSortMode);
            BuildStateChips(panel, C3dStateChipRowLocal);
            RefreshCards3DChips();

            GameObject scrollObj = new GameObject("CollectionScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollObj.transform.SetParent(panel, false);
            scrollObj.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.08f);
            PlaceLocal((RectTransform)scrollObj.transform, GridViewLeft, GridViewTop, GridViewW, GridViewH);

            GameObject viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportObj.transform.SetParent(scrollObj.transform, false);
            RectTransform viewportRect = viewportObj.GetComponent<RectTransform>();
            UISharedFoundation.StretchFull(viewportRect);

            GameObject contentObj = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            contentObj.transform.SetParent(viewportObj.transform, false);
            _gridRoot = contentObj.transform;

            RectTransform contentRect = contentObj.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = new Vector2(0f, 0f);

            GridLayoutGroup grid = contentObj.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(_tileW, _tileH);
            grid.spacing = new Vector2(GridGap, GridGap);
            grid.padding = new RectOffset((int)GridPad, (int)GridPad, (int)GridPad, (int)GridPad);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;      // UX60 shows FOUR columns

            ContentSizeFitter fitter = contentObj.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect sr = scrollObj.GetComponent<ScrollRect>();
            sr.viewport = viewportRect;
            sr.content = contentRect;
            BoundedScroll.Configure(sr, horizontal: false, vertical: true);
            BoundedScroll.AddVerticalScrollCue(sr);

            // the owned count under the grid
            _ownedCountText = CreateTextElement(panel, "OwnedCount", StringTable.T("collectionpresenter.owned_0", "Owned: 0"), Vector2.zero, 20, TextAnchor.MiddleCenter, new Vector2(GridViewW, 30f));
            PlaceLocal(_ownedCountText.rectTransform, GridViewLeft + (GridViewW - 190f) * 0.5f, GridViewTop + GridViewH + 6f, 190f, 30f);      // CR-840: a small pill on the viewport's lower edge (below the grid it stood on the panel's bottom frame)
            {   // the backing is a sibling drawn just under the text (a Text cannot carry an Image)
                var pg = new GameObject("OwnedCountBacking", typeof(RectTransform), typeof(Image)); pg.transform.SetParent(panel, false);
                PlaceLocal((RectTransform)pg.transform, GridViewLeft + (GridViewW - 190f) * 0.5f, GridViewTop + GridViewH + 6f, 190f, 30f);
                Image pill = pg.GetComponent<Image>(); pill.color = new Color(0.03f, 0.05f, 0.09f, 0.88f); pill.raycastTarget = false;
                pg.transform.SetSiblingIndex(_ownedCountText.transform.GetSiblingIndex());
                // CR-1296: the pill floated over the last visible row (names clipped under it): it shows only when the list is scrolled to its end, where the 56 px bottom padding leaves it clear of every card row
                var pillBack = pg; var pillText = _ownedCountText.gameObject; var pillScroll = sr;
                UnityEngine.Events.UnityAction<Vector2> pillSync = _ => { bool atEnd = pillScroll.verticalNormalizedPosition <= 0.03f || pillScroll.content == null || pillScroll.content.rect.height <= pillScroll.viewport.rect.height + 1f; pillBack.SetActive(atEnd); pillText.SetActive(atEnd); };
                pillBack.SetActive(true); pillText.SetActive(true);      // R4: always shown, below the viewport
            }
            _ownedCountText.color = new Color(0.98f, 0.94f, 0.84f, 1f);
            _ownedCountText.font = HomeArtBoundLayout.CinzelBold();
            _ownedCountText.raycastTarget = false;

            // Empty grid routes through the shared UIEmptyState region. The region is built on demand in RenderGrid because the copy and the
            // illustration differ between "owns nothing" and "filter hides everything" - see there.
            GameObject emptyObj = new GameObject("EmptyState", typeof(RectTransform));
            emptyObj.transform.SetParent(panel, false);
            _emptyStateRegion = emptyObj.GetComponent<RectTransform>();
            _emptyStateRegion.anchorMin = new Vector2(0.04f, 0.04f);
            _emptyStateRegion.anchorMax = new Vector2(0.96f, 0.96f);
            _emptyStateRegion.offsetMin = Vector2.zero;
            _emptyStateRegion.offsetMax = Vector2.zero;
            emptyObj.SetActive(false);
        }

        private static void PlaceLocal(RectTransform r, float left, float top, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(left, -top);
            r.sizeDelta = new Vector2(w, h);
        }

        /// <summary>The shared top-left Back. The tab strip above carries FORMATION and DECK.</summary>
        private void BuildBottomButtons()
        {
            UiBackButton.Create(_canvasObj.transform, () => _onBackToHomeAction?.Invoke(), "BackButton");
        }

        /// <summary>Distinct owned-card count, defined exactly as the list LoadOwnedCards builds (the Owned: N figure).
        /// Shared with the Avatar screen so both read the same source of truth (V1 progression vs legacy list).</summary>
        public static int CountOwnedCards(PlayerProfile profile)
        {
            if (profile == null) return 0;
            int n = 0;
            if (profile.UsesCollectionV1 && profile.cardProgression != null)
            {
                foreach (CardProgressionRecord r in profile.cardProgression)
                    if (r != null && !string.IsNullOrEmpty(r.cardId) && r.copyCount >= 1) n++;
                return n;
            }
            if (profile.cardCollection == null) return 0;
            foreach (string id in profile.cardCollection) if (!string.IsNullOrEmpty(id)) n++;
            return n;
        }

        private void LoadOwnedCards()
        {
            _allCards.Clear();

            PlayerProfile profile = SaveManager.SaveData;
            if (profile == null) return;
            if (Application.isPlaying && CountOwnedCards(profile) == 0 && GameBootstrap.Instance != null) GameBootstrap.Instance.EnsureOwnedCardsForScreens();      // CR-583

            CardDatabase db = EnsureCardDatabase();

            if (profile.UsesCollectionV1 && profile.cardProgression != null)
            {
                foreach (CardProgressionRecord record in profile.cardProgression)
                {
                    if (record == null || string.IsNullOrEmpty(record.cardId) || record.copyCount < 1) continue;
                    TryAddOwnedCard(db, record.cardId, record.copyCount, record.evolutionStep);
                }

                return;
            }

            if (profile.cardCollection == null) return;

            foreach (string cardId in profile.cardCollection)
            {
                if (string.IsNullOrEmpty(cardId)) continue;
                TryAddOwnedCard(db, cardId, 1, 0);
            }
        }

        private void TryAddOwnedCard(CardDatabase db, string cardId, int copyCount, int evolutionStep)
        {
            Card resolved = db != null ? db.GetCard(cardId) : null;
            string displayName = resolved != null ? resolved.DisplayName : cardId;
            if (copyCount > 1) displayName += $" ×{copyCount}";

            (int adjustedAttack, int adjustedHealth) = resolved != null
                ? EvolutionStatBonus.Adjusted(resolved, evolutionStep)
                : (0, 0);
            _allCards.Add(new OwnedCardViewModel
            {
                CardId = cardId,
                DisplayName = displayName,
                CopyCount = copyCount,
                Class = resolved != null ? resolved.Class : (CardClass?)null,
                Archetype = resolved != null ? resolved.Class.ToString() : "Unknown",
                Rarity = resolved != null ? resolved.Rarity : 0,
                Cost = resolved != null ? resolved.ResourceCost : 0,
                Attack = adjustedAttack,
                Health = adjustedHealth,
                EvolutionStep = evolutionStep,
                Art = (db != null && resolved != null) ? db.GetArt(resolved) : null,
            });
        }

        private CardDatabase EnsureCardDatabase()
        {
            if (CardDatabase.Instance != null)
            {
                return CardDatabase.Instance;
            }

            GameObject dbGo = new GameObject("CollectionCardDatabase");
            CardDatabase db = dbGo.AddComponent<CardDatabase>();
            db.Initialize();
            return db;
        }

        private void ApplySearchFilterSortAndRender()
        {
            _filteredCards.Clear();

            IEnumerable<OwnedCardViewModel> query = _allCards;

            string search = _searchInput != null ? _searchInput.text : string.Empty;
            if (!string.IsNullOrWhiteSpace(search))
            {
                string needle = search.Trim();
                query = query.Where(c =>
                    c.DisplayName.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0
                    || c.CardId.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0
                    || c.Archetype.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            _filter = _classFilter.HasValue
                ? (ICardFilter)new ClassCardFilter(_classFilter.Value)
                : new NoOpCardFilter();
            _sort = CreateSortForMode(_sortMode);
            query = _filter.Apply(query);
            query = ApplyStateFilter(query);
            query = _sort.Apply(query);

            _filteredCards.AddRange(query);

            RenderGrid();
            UpdateOwnedCount();
            ScreenMotion.Attach(_canvasObj.transform, AmbientPreset.WarmDust);
            ShineSweepDriver.AttachToMatching(_canvasObj.transform, name =>
                name.StartsWith("OwnedCard_") ||
                name.StartsWith("Reward") || name.StartsWith("StateChip_"));
        }

        private void RenderGrid()
        {
            // Snapshot first: DestroyImmediate (Edit Mode) mutates the child list while it is enumerated.
            var oldTiles = new System.Collections.Generic.List<GameObject>();
            foreach (Transform child in _gridRoot) oldTiles.Add(child.gameObject);
            foreach (GameObject tile in oldTiles) TransientUiDestroy.Discard(tile);

            bool hasAny = _filteredCards.Count > 0;
            if (_emptyStateRegion != null) _emptyStateRegion.gameObject.SetActive(!hasAny);

            if (!hasAny)
            {
                BuildEmptyState(_allCards.Count == 0);
                return;
            }

            // The region is what gets deactivated, not the title Text inside it, so the title
            // would still report activeSelf==true to EmptyStateTextForTests. Drop the reference
            // instead: a populated grid must read back as "no empty state", exactly as before.
            _emptyStateText = null;

            ApplyAdaptiveGridLayout(_filteredCards.Count);
            foreach (OwnedCardViewModel card in _filteredCards)
            {
                GameObject tile = CreateCardTile(_gridRoot, card);
                tile.GetComponent<Button>().onClick.AddListener(() => ShowDetail(card));
            }
        }

        /// <summary>
        /// Renders the empty grid through the shared <see cref="UIEmptyState"/> region.
        ///
        /// Both states are <see cref="EmptyStateKind.Waiting"/> deliberately. Neither is Actionable:
        /// "you own no cards" resolves by playing, not by pressing anything here, and an Actionable
        /// clear-filter variant would need a new player-facing button label, which is not this
        /// change's to invent (board, 2026-08-28).
        ///
        /// The two public copy constants are passed through VERBATIM as the title - three assertions
        /// in CollectionClassFilterTests read them back off this Text via EmptyStateTextForTests, so
        /// the strings and the no-owned/no-match distinction are contract, not cosmetics.
        ///
        /// Only the filtered case gets art: empty_state_collection_filter_v1 depicts a filter that
        /// matched nothing. There is no registered illustration for "owns nothing at all", and
        /// reusing the filter one there would state something false about why the grid is empty.
        /// </summary>
        private void BuildEmptyState(bool ownsNothing)
        {
            if (_emptyStateRegion == null) return;

            for (int i = _emptyStateRegion.childCount - 1; i >= 0; i--)
            {
                TransientUiDestroy.Discard(_emptyStateRegion.GetChild(i).gameObject);
            }

            UIEmptyState.Build(
                _emptyStateRegion,
                EmptyStateKind.Waiting,
                ownsNothing ? EmptyNoOwnedCopy : EmptyNoMatchCopy,
                explanation: null,
                statusLine: null,
                illustrationPath: ownsNothing ? null : UIEmptyState.IllustrationCollectionFilter);

            Transform title = _emptyStateRegion.Find("EmptyState_Title");
            _emptyStateText = title != null ? title.GetComponent<Text>() : null;
        }

        private GameObject CreateCardTile(Transform parent, OwnedCardViewModel card)
        {
            GameObject tileObj = new GameObject($"OwnedCard_{card.CardId}", typeof(RectTransform), typeof(Image), typeof(Button));
UIInteractionStateAttachment.Attach(tileObj.GetComponent<Button>(), UIDesignTokens.FrameTier.Tier3Utility);
            tileObj.transform.SetParent(parent, false);
            tileObj.transform.localScale = Vector3.one;
            Vector2 tileSize = new Vector2(_tileW, _tileH); // matches the grid cell
            tileObj.GetComponent<RectTransform>().sizeDelta = tileSize;

            Image hit = tileObj.GetComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0.01f);
            Button tileBtn = tileObj.GetComponent<Button>();
            tileBtn.targetGraphic = hit;
            // The tile's own Graphic (hit) is a near-invisible hit-catcher (alpha 0.01) - the
            // visible card art lives in child Images this controller doesn't touch, so press here
            // reads mainly as the scale squish, not a color darken. Still real, visible feedback
            // (the whole tile including its art scales down), just via a different channel than
            // most buttons. Tier3Utility: grid content, not the screen's singular CTA.
            tileObj.AddComponent<InteractionStateController>().Tier = UIDesignTokens.FrameTier.Tier3Utility;

            Card resolved = EnsureCardDatabase()?.GetCard(card.CardId);
            string tileName = resolved != null ? resolved.DisplayName : card.DisplayName;
            var tileContent = CardTileCompositionV1.ContentFromCard(
                card.CardId,
                tileName,
                card.Cost,
                card.Attack,
                card.Health,
                resolved,
                card.Art);
            // Approved authority: rarity frames (Common/Rare/Epic/Legendary) + the existing CardArt/*.jpg, art aspect preserved inside
            // the frame window. The generic V1 composition tile is not used here.

            // CR-26: the ONE card face (KIT_CARD_FACE_V2) via CardTileView: rarity frame 1-7, window-cropped art, cost diamond, sword / heart plates, name band.
            RectTransform face = CardTileView.Build(tileObj.transform, resolved, tileName, card.Cost, card.Attack, card.Health, card.Art,
                CardTileSize.Collection, CardTileState.Normal, sizeOverride: new Vector2(_tileW, _tileCardH), evolutionStep: card.EvolutionStep);
            face.anchorMin = new Vector2(0f, _tileLabelsH / _tileH); face.anchorMax = Vector2.one; face.offsetMin = Vector2.zero; face.offsetMax = Vector2.zero;
            if (_compactTiles) AddCompactInDeckMark(tileObj.transform, card);
            else
            {
                AddTileLayerLabels(tileObj.transform, card, resolved);
            }
            Card tileBase = resolved;
            (int tileAttackBonus, int tileHealthBonus) = tileBase != null ? EvolutionStatBonus.BonusFor(tileBase.Attack, tileBase.BaseHealth, card.EvolutionStep) : (0, 0);
            if (tileAttackBonus > 0 || tileHealthBonus > 0)
            {
                AddStatArrow(tileObj.transform, tileAttackBonus > 0 ? new Vector2(46f, _tileLabelsH + 8f) : new Vector2(122f, _tileLabelsH + 8f));
            }

            return tileObj;
        }

        // MS-47: the two layers under every card. LAYER 1 = STATE (evolution step, in deck), gold; LAYER 2 = TYPE (the class, the card's family), teal.
        private const float GridGap = 8f, GridPad = 4f;
        private float _tileW = 134f, _tileCardH = 188f, _tileLabelsH = 44f, _tileH = 232f;
        private bool _compactTiles;
        public int GridColumnsForTests { get; private set; }

        /// <summary>Clean v2 uses five 150x210 portrait cards. The grid is pooled by the ScrollRect
        /// path and keeps the 5:7 art aspect while labels stay in the lower band.</summary>
        public static int ColumnsFor(int count, out float cellW, out float cardH, out float labelsH)
        {
            cellW = 134f; cardH = 188f; labelsH = 44f;      // GUI-2c: UX60 shows FOUR columns; 4 x (134 + 8) + 8 fits the 580 px viewport (five 150 px cells were clipped at the right edge)
            return 4;
        }

        private void ApplyAdaptiveGridLayout(int count)
        {
            int cols = ColumnsFor(count, out _tileW, out _tileCardH, out _tileLabelsH);
            _tileH = _tileCardH + _tileLabelsH;
            _compactTiles = cols >= 5;
            GridColumnsForTests = cols;
            GridLayoutGroup grid = _gridRoot.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(_tileW, _tileH);
            grid.spacing = new Vector2(GridGap, GridGap);
            grid.padding = new RectOffset((int)GridPad, (int)GridPad, (int)GridPad, (int)GridPad + 56);      // CR-633: 56 px of bottom padding so the scroll content ends above the panel frame and the final row can be scrolled fully into view
            grid.constraintCount = cols;
            grid.childAlignment = TextAnchor.UpperCenter;
        }

        private void AddCompactInDeckMark(Transform tile, OwnedCardViewModel card)
        {
            if (!IsInActiveDeck(card.CardId)) return;
            Image mark = new GameObject("InDeckPlate", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            mark.transform.SetParent(tile, false); mark.color = new Color(1f, 0.82f, 0.35f, 0.95f); mark.raycastTarget = false;
            RectTransform r = mark.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(4f, -4f); r.sizeDelta = new Vector2(18f, 18f);
            r.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        private IEnumerable<OwnedCardViewModel> ApplyStateFilter(IEnumerable<OwnedCardViewModel> query)
        {
            switch (_stateFilter)
            {
                case StateFilter.InDeck: return query.Where(c => IsInActiveDeck(c.CardId));
                case StateFilter.CanEvolve:
                    return query.Where(c =>
                    {
                        PlayerProfile p = SaveManager.SaveData;
                        return p != null && p.UsesCollectionV1 && CollectionEvolutionPreview.Evaluate(p, c.CardId, ResolveRarity(c.CardId)).CanEvolve;
                    });
                case StateFilter.New:
                    return query.Where(c => _sessionSeenCardIds != null && !_sessionSeenCardIds.Contains(c.CardId));
                default: return query;
            }
        }

        /// <summary>BLDFN: the active state chip (All / In deck / Can evolve / New), read by the building-function click tests.</summary>
        public StateFilter StateFilterForTests => _stateFilter;

        /// <summary>BLDFN: the card whose detail (and skill panel) is shown, or null.</summary>
        public string SelectedCardIdForTests => _selectedCard != null ? _selectedCard.CardId : null;

        public void SetStateFilterForTests(StateFilter filter) { _stateFilter = filter; RefreshStateChips(); ApplySearchFilterSortAndRender(); }

        private void BuildStateChips(Transform parent, Vector4 rowBox)
        {
            string[] labels = { "All", StringTable.T("collectionpresenter.in_deck_505", "In deck"), StringTable.T("collectionpresenter.can_evolve", "Can evolve"), "New" };
            string[] shown = { "All", StringTable.T("collectionpresenter.chip_deck", "Deck"), StringTable.T("collectionpresenter.chip_evolve", "Evolve"), "New" };      // CR-607: one short word per chip (the long forms wrapped onto two lines and left the plate)
            StateFilter[] values = { StateFilter.All, StateFilter.InDeck, StateFilter.CanEvolve, StateFilter.New };
            float[] widths = C3dStateChipWidths;      // (labels at 18 px)
            float x = rowBox.x;
            _stateChips.Clear();
            for (int i = 0; i < labels.Length; i++)
            {
                Image img = C3dPlate(parent, "StateChip_" + labels[i], "Chip_Hex_Inactive", new Vector4(x, rowBox.y, widths[i], rowBox.w), raycast: true);
                x += widths[i] + C3dStateChipGap;
                Button btn = img.gameObject.AddComponent<Button>();
                btn.targetGraphic = img; btn.transition = Selectable.Transition.None; TouchTarget.Expand(img);      // CR-658: the state chips: 88 px hit area
                StateFilter captured = values[i];
                btn.onClick.AddListener(() => { _stateFilter = captured; RefreshStateChips(); ApplySearchFilterSortAndRender(); });
                // CR-605: the label has its own explicit rect inside the hex's inner window (the measured-field lookup left these four chips blank)
                {   // CR-1513 (P1513 item 2): the hex plate is drawn at its own aspect, TOP-aligned in the chip rect, so a narrow chip's plate is shorter than the rect (ALL / DECK / NEW about 27 px, EVOLVE about 47): the label window is a share of the DRAWN plate, not of the rect
                    float drawn = 1f;
                    if (img.sprite != null && img.sprite.rect.width > 0f) drawn = Mathf.Clamp01(Mathf.Min(rowBox.w, widths[i] * img.sprite.rect.height / img.sprite.rect.width) / rowBox.w);
                    PlateLabel.Add(img.transform, "T_label", shown[i], 20, DeckShellKit.Ivory, TextAnchor.MiddleCenter, 0.19f, 0.10f * drawn, 0.81f, 0.90f * drawn, true, 16);
                }      // CR-840: clear of the hex ornaments
                _stateChips.Add(new KeyValuePair<StateFilter, Image>(captured, img));
            }
            RefreshStateChips();
        }

        private void RefreshStateChips()
        {
            foreach (var chip in _stateChips)
            {
                if (chip.Value == null) continue;
                Sprite sp = C3dSprite(chip.Key == _stateFilter ? "Chip_Hex_Active" : "Chip_Hex_Inactive");
                if (sp != null) chip.Value.sprite = sp;
            }
        }
        private static readonly Color StateColor = new Color(1f, 0.88f, 0.55f, 1f);
        private static readonly Color TypeColor = new Color(0.62f, 0.92f, 0.9f, 1f);

        private static bool IsInActiveDeck(string cardId)
        {
            PlayerProfile p = SaveManager.SaveData;
            return p != null && p.activeDeckCardIds != null && p.activeDeckCardIds.Contains(cardId);
        }

        private static int EvolutionStepOf(string cardId)
        {
            PlayerProfile p = SaveManager.SaveData;
            CardProgressionRecord r = p != null && p.UsesCollectionV1 ? CollectionProgression.FindRecordForTests(p, cardId) : null;
            return r != null ? r.evolutionStep : 0;
        }

        private static void AddStatArrow(Transform parent, Vector2 position)
        {
            GameObject go = new GameObject("EvolvedStatArrow", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(0f, 0f); rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition = position; rect.sizeDelta = new Vector2(18f, 18f);
            Image image = go.GetComponent<Image>(); image.sprite = Resources.Load<Sprite>("UI/Cards3DV1/pieces/Evolution_Arrow"); image.color = Color.white; image.preserveAspect = true; image.raycastTarget = false;      // CR-619: the Cards3DV1 gold chevron replaces the DeckBuilderKit tray arrow
            go.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        private void AddTileLayerLabels(Transform tile, OwnedCardViewModel card, Card resolved)
        {
            bool inDeck = IsInActiveDeck(card.CardId);
            Text state = CreateTextElement(tile, "LayerState", $"Evo {EvolutionStepOf(card.CardId)}", Vector2.zero, 18, TextAnchor.MiddleCenter, new Vector2(_tileW, 22f));
            state.enabled = false;      // CR-1144 (P1128): the labels area under the tile carries the card NAME now (two lines); the evolution step is in the detail panel
            state.font = HomeArtBoundLayout.CinzelBold(); state.color = StateColor; state.raycastTarget = false;
            state.resizeTextForBestFit = true; state.resizeTextMinSize = 18; state.resizeTextMaxSize = 18; state.horizontalOverflow = HorizontalWrapMode.Wrap; state.verticalOverflow = VerticalWrapMode.Truncate;
            RectTransform sr = state.rectTransform;
            sr.anchorMin = new Vector2(0f, 0f); sr.anchorMax = new Vector2(1f, 0f); sr.pivot = new Vector2(0.5f, 0f);
            sr.anchoredPosition = new Vector2(0f, 22f); sr.sizeDelta = new Vector2(0f, 22f);
            Text type = CreateTextElement(tile, "LayerType", !string.IsNullOrEmpty(card.DisplayName) ? card.DisplayName : (resolved != null ? resolved.Class.ToString() : card.Archetype), Vector2.zero, 18, TextAnchor.MiddleCenter, new Vector2(_tileW, 44f));
            type.font = HomeArtBoundLayout.CinzelBold(); type.color = new Color(0.96f, 0.92f, 0.8f, 1f); type.raycastTarget = false; type.alignment = TextAnchor.LowerCenter;      // CR-1286: the names stand at the bottom of their area, clear of the rarity crown that hangs below a tile;      // CR-1144 (P1128): the card name under the tile, up to two lines at 18 px, clipped to the 44 px label area
            type.resizeTextForBestFit = true; type.resizeTextMinSize = 16; type.resizeTextMaxSize = 18; type.horizontalOverflow = HorizontalWrapMode.Wrap; type.verticalOverflow = VerticalWrapMode.Truncate;
            RectTransform tr = type.rectTransform;
            tr.anchorMin = new Vector2(0f, 0f); tr.anchorMax = new Vector2(1f, 0f); tr.pivot = new Vector2(0.5f, 0f);
            tr.anchoredPosition = Vector2.zero; tr.sizeDelta = new Vector2(0f, 44f);
            {   // CR-1427 (P1427): rarity is the COLOUR of the name plate (1 grey .. 7 pale white-gold) with readable text on it; no frame, crown, letter or glow
                int rar = Mathf.Clamp(card.Rarity > 0 ? card.Rarity : (resolved != null ? resolved.Rarity : 1), 1, 7);
                var pl = new GameObject("RarityPlate", typeof(RectTransform), typeof(Image)); pl.transform.SetParent(tile, false);
                var pr = (RectTransform)pl.transform; pr.anchorMin = new Vector2(0f, 0f); pr.anchorMax = new Vector2(1f, 0f); pr.pivot = new Vector2(0.5f, 0f); pr.anchoredPosition = Vector2.zero; pr.sizeDelta = new Vector2(0f, 44f);
                Image pi = pl.GetComponent<Image>(); pi.color = ColorSafety.RarityColor(rar); pi.raycastTarget = false;
                pl.transform.SetSiblingIndex(type.transform.GetSiblingIndex());
                type.color = ColorSafety.RarityTextColor(rar);
            }
            if (inDeck)
            {
                Text badge = CreateTextElement(tile, "InDeckBadge", StringTable.T("collectionpresenter.in_deck", "IN DECK"), Vector2.zero, 22, TextAnchor.MiddleCenter, new Vector2(66f, 20f));
                badge.font = HomeArtBoundLayout.CinzelBold(); badge.color = new Color(0.12f, 0.08f, 0.02f); badge.raycastTarget = false;
                badge.resizeTextForBestFit = true; badge.resizeTextMinSize = 12; badge.resizeTextMaxSize = 14; badge.horizontalOverflow = HorizontalWrapMode.Wrap; badge.verticalOverflow = VerticalWrapMode.Truncate;
                Image bg = new GameObject("InDeckPlate", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                bg.transform.SetParent(tile, false); bg.color = new Color(1f, 0.82f, 0.35f, 0.95f); bg.raycastTarget = false;
                RectTransform br = bg.rectTransform;
                br.anchorMin = br.anchorMax = new Vector2(0f, 1f); br.pivot = new Vector2(0f, 1f);
                br.anchorMin = br.anchorMax = new Vector2(1f, 1f); br.pivot = new Vector2(1f, 1f); br.anchoredPosition = new Vector2(-2f, -4f); br.sizeDelta = new Vector2(66f, 20f);      // R4: top-RIGHT, clear of the rarity number at the top-left
                badge.transform.SetParent(bg.transform, false);
                UISharedFoundation.StretchFull(badge.rectTransform);
            }
        }

        private void HighlightSelectedTile(string cardId)
        {
            if (_gridRoot == null) return;
            foreach (Transform tile in _gridRoot)
            {
                // CR-26: the selected tile shows the face's selection glow.
                Image ring = tile.Find("CardTile/SelectedRing")?.GetComponent<Image>();
                if (ring != null) ring.enabled = tile.name == "OwnedCard_" + cardId && ring.sprite != null;
            }
        }

        private void ShowDetail(OwnedCardViewModel card)
        {
            _selectedCard = card;
            CloseBurnMenu();
            HighlightSelectedTile(card.CardId);

            PlayerProfile profile = SaveManager.SaveData;
            CardProgressionRecord record = profile != null && profile.UsesCollectionV1
                ? CollectionProgression.FindRecordForTests(profile, card.CardId)
                : null;

            // the detail text of the card (what DetailBodyTextForTests reads): archetype, stats, skill, lane, synergy and, from the real wallet, the Forge / Dust parts
            var body = new System.Text.StringBuilder();
            Card resolvedCard = EnsureCardDatabase()?.GetCard(card.CardId);
            body.AppendLine($"{card.Archetype}   ·   In deck: {(IsInActiveDeck(card.CardId) ? "yes" : "no")}");
            body.AppendLine($"Cost {card.Cost}   ATK {card.Attack}   HP {card.Health}");
            string skill = CardSkillCopy.Describe(resolvedCard); // MS-41: the card's skill, the same words as the battle screen
            if (!string.IsNullOrEmpty(skill)) { body.AppendLine(); body.AppendLine(StringTable.F("collectionpresenter.skill", "Skill: {0}", skill)); }
            string lane = CardLaneHint.For(resolvedCard);
            if (!string.IsNullOrEmpty(lane)) body.AppendLine(StringTable.F("collectionpresenter.suggested_lane", "Suggested lane: {0}", lane));
            if (resolvedCard != null)
            {
                SkillTag tag = FormationSynergy.TagFor(resolvedCard);
                if (tag != SkillTag.None) body.AppendLine(StringTable.F("collectionpresenter.synergy_tag", "Synergy tag: {0}", System.Text.RegularExpressions.Regex.Replace(tag.ToString(), "(?<=[a-z])(?=[A-Z])", " ")));
            }
            if (record != null)
            {
                // Owner decision 2026-10-07 (Decision B): Training XP only once non-zero; wallet parts only when non-zero.
                if (profile.collectionWallet != null)
                {
                    int rarity = ResolveRarity(card.CardId);
                    int dust = CollectionEvolutionRules.GetDustBalance(profile.collectionWallet, rarity);
                    var walletParts = new System.Collections.Generic.List<string>();
                    if (profile.collectionWallet.forgeCredits != 0) walletParts.Add($"Forge Credit: {profile.collectionWallet.forgeCredits}");
                    if (dust != 0) walletParts.Add($"Dust ({rarity}★): {dust}");
                    if (profile.collectionWallet.genericSacrificeCredits != 0) walletParts.Add($"Sacrifice support: {profile.collectionWallet.genericSacrificeCredits}");
                    if (walletParts.Count > 0)
                    {
                        body.AppendLine(string.Join("   ", walletParts));
                        body.AppendLine("<size=18><color=#B8B0A0>" + CollectionPlayerCopy.ForgeDustWalletCaption + "</color></size>");
                    }
                }
            }
            _detailBodyCopy = body.ToString().TrimEnd();

            RefreshCards3D(card);                              // the columns, the Evolve block and its status line
            RebuildDetailActions(card, record, profile);       // the BURN button and its menu
        }

        /// <summary>MS-62: one checklist line, "Name  HAVE h / NEED n" with HAVE green when met and red when short.</summary>
        public static string ReqLine(string name, int have, int need)
        {
            string color = have >= need ? "#6FE08A" : "#FF7070";
            string mark = have >= need ? "✓" : "✕";
            return $"<color={color}>{mark}</color>  {name,-18} HAVE <color={color}>{have}</color> / NEED {need}";
        }

        /// <summary>The BURN button and its four-path menu. Burn is offered only with a surplus copy; the EVOLVE button itself is built once and refreshed by RefreshCards3D.</summary>
        private void RebuildDetailActions(OwnedCardViewModel card, CardProgressionRecord record, PlayerProfile profile)
        {
            var oldActions = new System.Collections.Generic.List<GameObject>();
            foreach (Transform child in _detailActionsRoot) if (child.name != "KitRing" && child.name != "KitFill") oldActions.Add(child.gameObject);      // the menu's own frame stays
            foreach (GameObject action in oldActions) TransientUiDestroy.Discard(action);
            CloseBurnMenu();

            bool offerBurn = profile != null && profile.UsesCollectionV1 && record != null && card.CopyCount >= 2;
            if (_c3dBurnButton != null) _c3dBurnButton.gameObject.SetActive(offerBurn);
            if (!offerBurn) return;

            // Training action icon (CardTraining ActionStates 4-cell: ready / in-progress / level-100 cap / disabled), from the real MaxCardLevel cap.
            int trainingCell = record.cardLevel >= CollectionSchemaRules.MaxCardLevel ? 2 /* level-100 cap */ : 0 /* ready */;
            Vector2 size = new Vector2(220f, 52f);
            GameObject trainingBtn = CreateDetailActionButton(StringTable.T("collectionpresenter.burn_xp", "Burn → XP"), new Vector2(16f, 16f), new Color(0.22f, 0.38f, 0.28f),
                () => AttemptBurn(CollectionBurnPath.TrainingXp), size,
                CropCc10Cell("UI/CC10/CardTraining/ActionStates_4State_" + Cc10ArtSuffix(), trainingCell, 4));

            // XP track icon (CardTraining XPTrack 3-cell) from the real trainingXp vs the published CollectionTrainingRules formula.
            if (trainingBtn != null && record.cardLevel < CollectionSchemaRules.MaxCardLevel)
            {
                int xpCell = record.trainingXp >= CollectionTrainingRules.XpCostForNextLevel(record.cardLevel) ? 1 : 0;
                Sprite xpIcon = CropCc10Cell("UI/CC10/CardTraining/XPTrack_3State_" + Cc10ArtSuffix(), xpCell, 3);
                if (xpIcon != null)
                {
                    var xpGo = new GameObject("XpTrackIcon", typeof(RectTransform), typeof(Image));
                    xpGo.transform.SetParent(trainingBtn.transform, false);
                    var xpRect = (RectTransform)xpGo.transform;
                    xpRect.anchorMin = xpRect.anchorMax = new Vector2(1f, 0.5f);
                    xpRect.pivot = new Vector2(1f, 0.5f);
                    xpRect.anchoredPosition = new Vector2(-8f, 0f);
                    xpRect.sizeDelta = new Vector2(28f, 28f);
                    Image xpImg = xpGo.GetComponent<Image>();
                    xpImg.sprite = xpIcon;
                    xpImg.preserveAspect = true;
                    xpImg.raycastTarget = false;
                }
            }
            CreateDetailActionButton(StringTable.T("collectionpresenter.burn_sacrifice", "Burn → Sacrifice"), new Vector2(16f, 76f), new Color(0.28f, 0.32f, 0.42f),
                () => AttemptBurn(CollectionBurnPath.GenericSacrifice), size);
            CreateDetailActionButton(StringTable.T("collectionpresenter.burn_forge", "Burn → Forge"), new Vector2(16f, 136f), new Color(0.38f, 0.28f, 0.2f),
                () => AttemptBurn(CollectionBurnPath.ForgeCredit), size);
            CreateDetailActionButton(StringTable.T("collectionpresenter.burn_dust", "Burn → Dust"), new Vector2(16f, 196f), new Color(0.32f, 0.28f, 0.38f),
                () => AttemptBurn(CollectionBurnPath.Dust), size);
        }

        private static string Cc10ArtSuffix() => MotionPolicy.ReduceMotion ? "ReducedMotion" : "Normal";

        private static readonly Dictionary<string, Sprite> Cc10CellCache = new Dictionary<string, Sprite>();

        /// <summary>Crops one 128x128 cell from an approved CC10 state atlas (CC10_APPROVED_RUNTIME_
        /// ART_HANDOFF_2026-09-27.md) - non-raycast, decorative only; the real Button beside/behind it
        /// keeps the tap and its own >=56x56 hit region untouched.</summary>
        private static Sprite CropCc10Cell(string resourcePath, int cellIndex, int cellCount)
        {
            string sourcePath = resourcePath;
            Sprite atlas = Resources.Load<Sprite>(resourcePath);
            if (atlas == null && resourcePath.EndsWith("ReducedMotion", StringComparison.Ordinal))
            {
                sourcePath = resourcePath.Substring(0, resourcePath.Length - "ReducedMotion".Length) + "Normal";
                atlas = Resources.Load<Sprite>(sourcePath);
            }
            if (atlas == null) return null;
            cellIndex = Mathf.Clamp(cellIndex, 0, cellCount - 1);
            string key = sourcePath + "#" + cellIndex;
            if (Cc10CellCache.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            Sprite crop = Sprite.Create(atlas.texture, new Rect(cellIndex * 128, 0, 128, 128), new Vector2(0.5f, 0.5f), atlas.pixelsPerUnit);
            crop.name = key;
            Cc10CellCache[key] = crop;
            return crop;
        }

        /// <summary>Evolve button cost label using live Gold due after Forge/Dust offsets.</summary>
        public static string FormatEvolveButtonLabel(PlayerProfile profile, int rarity, int evolutionStep)
        {
            int baseGold = CollectionEvolutionRules.GoldCostForNextStep(rarity, evolutionStep);
            int goldDue = CollectionEvolutionRules.ComputeGoldDue(
                profile, rarity, baseGold, out _, out _);
            int sacrificeRequired = CollectionEvolutionRules.GenericSacrificeCreditsRequired(evolutionStep);
            bool needsPermit = CollectionEvolutionRules.RequiresAscensionPermit(evolutionStep);

            var costParts = new System.Collections.Generic.List<string>();
            if (goldDue < baseGold)
                costParts.Add($"{goldDue}g (was {baseGold}g)");
            else
                costParts.Add($"{goldDue}g");

            if (sacrificeRequired > 0)
                costParts.Add($"{sacrificeRequired} Sacrifice");
            if (needsPermit)
                costParts.Add("Permit");

            return $"Evolve ({string.Join(" + ", costParts)})";
        }

        private GameObject CreateDetailActionButton(string label, Vector2 pos, Color tint, UnityEngine.Events.UnityAction action, Vector2 size, Sprite stateIcon = null)
        {
            GameObject btnObj = CreateButton(_detailActionsRoot, label.Replace(" ", ""), label, Vector2.zero, size, tint);
            PlaceLocal((RectTransform)btnObj.transform, pos.x, pos.y, size.x, size.y); // MS-44: pos is the top-left px inside the detail container
            DeckShellKit.SkinCards3DButton(btnObj.GetComponent<Image>(), "Evolution_Button_Silver"); DeckShellKit.NeutralTint(btnObj.GetComponent<Button>());      // CR-177 D3: a Cards3DV1 piece, not the flat Collection plate
            Text btnLabel = btnObj.GetComponentInChildren<Text>();
            if (btnLabel != null)
            {
                btnLabel.fontSize = 22;
                btnLabel.resizeTextForBestFit = true;
                btnLabel.resizeTextMinSize = 22;
                btnLabel.resizeTextMaxSize = 22;
                btnLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
                btnLabel.verticalOverflow = VerticalWrapMode.Overflow;
                btnLabel.raycastTarget = false;
                btnLabel.resizeTextMinSize = 18;
                UISharedFoundation.StretchFull(btnLabel.rectTransform);
                btnLabel.rectTransform.offsetMin = new Vector2(stateIcon != null ? 44f : 8f, 0f); btnLabel.rectTransform.offsetMax = new Vector2(-40f, 0f);      // clear of the state icon (left) and the XP track icon (right)
            }
            btnObj.GetComponent<Button>().onClick.AddListener(action);
            // Burn/Evolve - real currency/collection-consequential actions, the actual purpose of
            // this screen's detail panel.
            btnObj.AddComponent<InteractionStateController>().Tier = UIDesignTokens.FrameTier.Tier2Section;

            if (stateIcon != null)
            {
                var iconGo = new GameObject("StateIcon", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(btnObj.transform, false);
                var iconRect = (RectTransform)iconGo.transform;
                iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
                iconRect.pivot = new Vector2(0f, 0.5f);
                iconRect.anchoredPosition = new Vector2(8f, 0f);
                iconRect.sizeDelta = new Vector2(32f, 32f);
                Image iconImg = iconGo.GetComponent<Image>();
                iconImg.sprite = stateIcon;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false; // decorative only - the Button itself keeps the tap and its own hit region
            }
            return btnObj;
        }

        private void AttemptBurn(CollectionBurnPath path)
        {
            if (_selectedCard == null) return;
            PlayerProfile profile = SaveManager.SaveData;
            string receiptId = System.Guid.NewGuid().ToString("N");
            if (!CollectionBurnService.TryBurnCopy(profile, _selectedCard.CardId, path, receiptId, out CollectionBurnReceiptResult result))
            {
                _detailStatusText.text = result.Error == CollectionBurnError.InsufficientCopies
                    ? CollectionPlayerCopy.BurnEmptyState
                    : result.Error == CollectionBurnError.BurnRefusedDailyXpCap      // CR-1810: the daily XP cap is spent: the duplicate is kept (key for ST; English fallback)
                        ? StringTable.T("collection.burn_xp_cap_reached", "Daily XP limit reached. The duplicate is kept.")
                        : CollectionPlayerCopy.BurnUnavailable;
                return;
            }

            CloseBurnMenu();
            SaveManager.Save();
            string burnMessage = $"Burned 1 copy → +{result.YieldAmount}.";
            RefreshCurrencyPills();
            LoadOwnedCards();
            ApplySearchFilterSortAndRender();
            OwnedCardViewModel refreshed = _allCards.Find(c => c.CardId == _selectedCard.CardId);
            if (refreshed != null) { ShowDetail(refreshed); _detailStatusText.text = burnMessage; }
        }

        private void AttemptEvolve()
        {
            if (_selectedCard == null) return;
            PlayerProfile profile = SaveManager.SaveData;
            string receiptId = System.Guid.NewGuid().ToString("N");
            if (!CollectionEvolutionService.TryEvolve(profile, _selectedCard.CardId, receiptId, out CollectionEvolutionReceiptResult result))
            {
                _detailStatusText.text = IsEvolutionShortage(result.Error)
                    ? CollectionPlayerCopy.EvolutionShortage
                    : CollectionPlayerCopy.EvolveUnavailable;
                return;
            }

            SaveManager.Save();
            string evolveMessage = $"Evolved to step {result.EvolutionStepAfter} (−{result.GoldSpent} Gold).";
            RefreshCurrencyPills();
            LoadOwnedCards();
            ApplySearchFilterSortAndRender();
            OwnedCardViewModel refreshed = _allCards.Find(c => c.CardId == _selectedCard.CardId);
            if (refreshed != null) { ShowDetail(refreshed); _detailStatusText.text = evolveMessage; }
            Card evolvedCard = EnsureCardDatabase()?.GetCard(_selectedCard.CardId);      // CR-211 (8): the success moment on the Cards3DV1 swap plate
            EvolutionSuccessPopup.Show(_canvasObj.transform, evolvedCard, refreshed != null ? refreshed.Art : null, result.EvolutionStepBefore, result.EvolutionStepAfter, null);
        }

        private static bool IsEvolutionShortage(CollectionEvolutionError error) =>
            error == CollectionEvolutionError.InsufficientGold
            || error == CollectionEvolutionError.InsufficientCopies
            || error == CollectionEvolutionError.InsufficientSacrificeCredits
            || error == CollectionEvolutionError.PermitRequired;

        /// <summary>Exposed for EditMode: detail body after ShowDetail.</summary>
        public string DetailBodyTextForTests => _detailBodyCopy;

        /// <summary>Exposed for EditMode: empty-state copy currently shown (null if grid has tiles).</summary>
        public string EmptyStateTextForTests =>
            _emptyStateText != null && _emptyStateText.gameObject.activeSelf ? _emptyStateText.text : null;

        /// <summary>Exposed for EditMode: visible grid card ids after search/filter/sort.</summary>
        public IReadOnlyList<string> VisibleCardIdsForTests =>
            _filteredCards.Select(c => c.CardId).ToList();

        /// <summary>Exposed for EditMode: class filter label (e.g. "Filter: All").</summary>
        public string ClassFilterLabelForTests => FormatClassFilterLabel();

        /// <summary>Exposed for EditMode: sort label (e.g. "Sort: Default").</summary>
        public string SortLabelForTests => FormatSortLabel();

        /// <summary>Exposed for EditMode: set class filter (null = All) and re-render.</summary>
        public void SetClassFilterForTests(CardClass? classFilter)
        {
            _classFilter = classFilter;
            RefreshCards3DChips();
            ApplySearchFilterSortAndRender();
        }

        /// <summary>Exposed for EditMode: set sort mode and re-render.</summary>
        public void SetSortModeForTests(CollectionSortMode mode)
        {
            _sortMode = mode;
            RefreshCards3DChips();
            ApplySearchFilterSortAndRender();
        }

        /// <summary>Exposed for EditMode: set search box text and re-render.</summary>
        public void SetSearchTextForTests(string search)
        {
            if (_searchInput != null) _searchInput.text = search ?? string.Empty;
            ApplySearchFilterSortAndRender();
        }

        /// <summary>BLDFN: the Prison's SKILLS opens the Cards screen with the first card selected, so its skill panel (UPGRADE / TRAIN) is the thing shown.</summary>
        public void ShowFirstCardForSkills()
        {
            OwnedCardViewModel first = _filteredCards != null && _filteredCards.Count > 0 ? _filteredCards[0] : _allCards != null && _allCards.Count > 0 ? _allCards[0] : null;
            if (first != null) ShowDetail(first);
        }

        /// <summary>Exposed for EditMode: select owned card by id and refresh detail panel.</summary>
        public void ShowDetailForTests(string cardId)
        {
            OwnedCardViewModel card = _allCards.Find(c => c.CardId == cardId);
            if (card != null) ShowDetail(card);
        }

        /// <summary>Exposed for EditMode: the live cost label of the next evolution step ("Evolve (500g + 1 Sacrifice)"), also drawn under the EVOLVE button when the evolution can happen.</summary>
        public string EvolveButtonLabelForTests() => _evolveCostLabel;

        private static int ResolveRarity(string cardId)
        {
            CardDatabase db = CardDatabase.Instance;
            Card card = db != null ? db.GetCard(cardId) : null;
            return card?.Rarity ?? 1;
        }

        private void UpdateOwnedCount()
        {
            _ownedCountText.text = $"Owned: {_allCards.Count}";
        }

        private void CycleSortMode()
        {
            int next = ((int)_sortMode + 1) % 3;
            _sortMode = (CollectionSortMode)next;
            RefreshCards3DChips();
            ApplySearchFilterSortAndRender();
        }

        private string FormatClassFilterLabel() =>
            _classFilter.HasValue ? $"Filter: {_classFilter.Value}" : StringTable.T("collectionpresenter.filter_all", "Filter: All");

        private string FormatSortLabel()
        {
            switch (_sortMode)
            {
                case CollectionSortMode.NameAscending: return "Sort: Name A-Z";
                case CollectionSortMode.RarityDescending: return "Sort: Rarity";
                default: return "Sort: Default";
            }
        }

        private static ICardSort CreateSortForMode(CollectionSortMode mode)
        {
            switch (mode)
            {
                case CollectionSortMode.NameAscending: return new NameAscendingSort();
                case CollectionSortMode.RarityDescending: return new RarityDescendingSort();
                default: return new NoOpCardSort();
            }
        }

        private GameObject CreateButton(Transform parent, string name, string label, Vector2 position, Vector2 size, Color color)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
UIInteractionStateAttachment.Attach(btnObj.GetComponent<Button>(), UIDesignTokens.FrameTier.Tier3Utility);
            btnObj.transform.SetParent(parent, false);
            btnObj.transform.localScale = Vector3.one;

            btnObj.GetComponent<Image>().color = color;
            // None, not Unity's default ColorTint - some callers (CreateDetailActionButton) never
            // apply an ApplyXActionButton helper afterward, so without this they'd silently keep
            // the default and fight InteractionStateController over Image.color. Callers that DO
            // apply SpriteSwap afterward simply override this, which is harmless.
            btnObj.GetComponent<Button>().transition = Selectable.Transition.None;

            RectTransform rect = btnObj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            CreateTextElement(btnObj.transform, "Text", label, Vector2.zero, 24, TextAnchor.MiddleCenter, size);
            return btnObj;
        }

        private Text CreateTextElement(Transform parent, string objectName, string content, Vector2 position, int fontSize,
            TextAnchor alignment, Vector2 size)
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
            txt.raycastTarget = false; // labels never own input; parent Button/panel Graphic does
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 18;
            txt.resizeTextMaxSize = fontSize;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Truncate;

            RectTransform rect = textObj.GetComponent<RectTransform>();
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            return txt;
        }

        private sealed class OwnedCardViewModel
        {
            public string CardId;
            public int CopyCount = 1;
            public string DisplayName;
            public CardClass? Class;
            public string Archetype;
            public int Rarity;
            public int Cost;
            public int Attack;
            public int Health;
            public int EvolutionStep;
            public Sprite Art;
        }

        // Reusable interfaces for filter/sort (Blocks V/X).
        private interface ICardFilter
        {
            IEnumerable<OwnedCardViewModel> Apply(IEnumerable<OwnedCardViewModel> cards);
        }

        private interface ICardSort
        {
            IEnumerable<OwnedCardViewModel> Apply(IEnumerable<OwnedCardViewModel> cards);
        }

        private sealed class NoOpCardFilter : ICardFilter
        {
            public IEnumerable<OwnedCardViewModel> Apply(IEnumerable<OwnedCardViewModel> cards) => cards;
        }

        private sealed class ClassCardFilter : ICardFilter
        {
            private readonly CardClass _required;

            public ClassCardFilter(CardClass required) => _required = required;

            public IEnumerable<OwnedCardViewModel> Apply(IEnumerable<OwnedCardViewModel> cards) =>
                cards.Where(c => c.Class.HasValue && c.Class.Value == _required);
        }

        private sealed class NoOpCardSort : ICardSort
        {
            public IEnumerable<OwnedCardViewModel> Apply(IEnumerable<OwnedCardViewModel> cards) => cards;
        }

        private sealed class NameAscendingSort : ICardSort
        {
            public IEnumerable<OwnedCardViewModel> Apply(IEnumerable<OwnedCardViewModel> cards) =>
                cards.OrderBy(c => c.DisplayName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(c => c.CardId, StringComparer.OrdinalIgnoreCase);
        }

        private sealed class RarityDescendingSort : ICardSort
        {
            public IEnumerable<OwnedCardViewModel> Apply(IEnumerable<OwnedCardViewModel> cards) =>
                cards.OrderByDescending(c => c.Rarity)
                    .ThenBy(c => c.DisplayName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(c => c.CardId, StringComparer.OrdinalIgnoreCase);
        }

        public void TeardownUI()
        {
            if (_canvasObj == null) return;
            if (_c3dViewer != null) _c3dViewer.Clear();
            _canvasObj.SetActive(false);
            if (Application.isPlaying) Destroy(_canvasObj);
            else DestroyImmediate(_canvasObj);
            _canvasObj = null;
            _detailActionsRoot = null;
            _burnMenu = null;
        }

        private void OnDestroy()
        {
            TeardownUI();
        }
    }
}
