using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// The DECK tab (the Deck Builder's own tab) drawn from the Cards3DV1 kit as the approved UX60 DECK layout: ONE backdrop (the Cards3DV1 deck library, bound by DeckShellKit.BindBackdrop) and ONE panel frame
    /// (the same ring on both panels), nothing stacked. LEFT: OWNED CARDS (header ribbon, element / IN DECK / sort chips, a 5 x 3 grid of 2:3 cards). RIGHT: ACTIVE DECK (header ribbon, the DECK 1 / DECK 2 tabs, the DECK INFO
    /// medallion, the slot frames with the deck cards on them, the deck count line and the status line), then the COST SPREAD crest and plate beside the CARDS / AVG COST / ATK / HP totals plate, then AUTO-FILL, its one-line rule and
    /// CONFIRM / SAVE.
    ///
    /// Every child of a panel is placed in PIXELS inside the panel (top-left anchors, pivot (0,1)); the boxes below are the layout and are asserted by Cards3DDeckLayoutTests. All deck logic (the saved deck, confirm,
    /// auto-fill, the Formation tab) is in DeckBuilderPresenter.cs and untouched. The baked Deck_Grid_Baked plate, its tab and list texts, the second panel fill and edge bars, the 10 / 10 validity chip, the element and class
    /// pips and the hidden stats text were deleted, not hidden.
    /// </summary>
    public partial class DeckBuilderPresenter
    {
        private const string C3dPieces = "UI/Cards3DV1/pieces/";

        // ---- canvas boxes (left, top, width, height) in 1920x1080 px; the panels and plates never overlap each other
        public static readonly Vector4 DeckOwnedPanelBox = new Vector4(48f, 140f, 1000f, 908f);
        public static readonly Vector4 DeckPanelBox = new Vector4(1072f, 140f, 800f, 490f);
        /// <summary>Owner direction 2026-11-08: the Deck tab is a playground to compare decks. The compare panel stands directly under the active deck (inline, not a popup) and carries, for DECK 1 and DECK 2 side by side,
        /// the cost curve, element and class split, synergy bonuses, the projected lane totals of the recommended formation and the end totals. It replaces the old cost-spread crest, plate and totals plate.</summary>
        public static readonly Vector4 DeckCompareBox = new Vector4(1072f, 634f, 800f, 304f);      // R4 Deck: ends at 938, above the action rail (942): the content used to run to y 360 of 342 and sat behind AUTO-FILL / SAVE
        public static readonly Vector4 DeckActionRailBox = new Vector4(1072f, 942f, 800f, 90f);
        public static readonly Vector4 DeckRuleBox = new Vector4(1334f, 946f, 236f, 84f);      // R4: ends at x 1570, 27 px before SAVE DECK

        // ---- OWNED CARDS panel, boxes in px from the panel's top-left
        public static readonly Vector4 OwnedHeaderLocal = new Vector4(16f, 14f, 248f, 51f);      // CR-622: Header_Title is 1206 x 257 (4.69:1)
        public static readonly Vector4 OwnedGridLocal = new Vector4(16f, 80f, 968f, 776f);      // CR-1189: 40 px shorter: the last row of names stood on the frame's bottom ornaments
        public const float OwnedChipsX = 268f, OwnedChipsY = 20f, OwnedChipW = 136f, OwnedChipH = 56f, OwnedChipGap = 7f;
        /// <summary>The owned-card cell is 2:3; five columns and three rows fit the grid box (padding and gaps included).</summary>
        public const float OwnedCellW = 146f, OwnedCellH = 219f, OwnedGap = 16f, OwnedPadX = 99f, OwnedPadY = 24f;      // CR-1189: 146 x 219 (2:3); the five columns (770 px) are centred in the 968 px grid (padding 99 each side); three rows plus their labels fit the 776 px viewport      // CR-1164: about 7 percent smaller (was 172 x 258, gap 12) so a one-line name label of OwnedLabelH fits under each tile
        public const float OwnedLabelH = 38f;      // CR-1189: two lines of 12 px

        // ---- ACTIVE DECK panel, boxes in px from the panel's top-left
        public static readonly Vector4 DeckHeaderLocal = new Vector4(16f, 10f, 250f, 54f);
        public const float DeckTabsX = 282f, DeckTabsY = 8f, DeckTabW = 104f, DeckTabH = 66f, DeckTabGap = 6f;
        public const int DeckTabCount = 3;      // DECK 1, DECK 2 (both switch what the panel edits) and the locked third
        public const int DeckSlotCount = 2;
        public const string SecondDeckId = "deck_2";
        public static readonly Vector4 DeckInfoButtonLocal = new Vector4(724f, 12f, 58f, 58f);
        public static readonly Vector4 DeckSlotsLocal = new Vector4(18f, 82f, 764f, 300f);      // CR-840: 16 px shorter so the count line and the status stand inside the panel frame
        public static readonly Vector4 DeckBannerLocal = new Vector4(18f, 386f, 764f, 28f);
        public static readonly Vector4 DeckStatusLocal = new Vector4(18f, 416f, 764f, 54f);      // P2481: the status gets its measured 54 px band below the banner
        public const int DeckColumns = 5;
        public const float DeckSlotGapX = 24f, DeckSlotGapY = 10f, DeckSlotMaxH = 212f;

        // ---- the rail and the summary plates, boxes in px from their own top-left
        public static readonly Vector4 AutoFillLocal = new Vector4(0f, 5f, 250f, 59f);
        public static readonly Vector4 ConfirmLocal = new Vector4(525f, 2f, 275f, 64f);

        private Vector2 _deckTile = new Vector2(129f, 193f);      // one active-deck card (2:3): set from the slot region by ComputeDeckGrid
        private float _deckPadLeft;
        private Image[] _deckSlotFrames, _deckTabImages;
        private Text[] _deckTabLabels;
        private Text _deckBannerText, _sortChipText;
        private readonly List<KeyValuePair<Image, System.Func<bool>>> _deckChips = new List<KeyValuePair<Image, System.Func<bool>>>();

        // ------------------------------------------------------------------------------------------------ small builders (pixel placement inside the parent)

        private static Sprite DeckPiece(string piece) => Resources.Load<Sprite>(C3dPieces + piece);

        private static void DeckPx(RectTransform r, Vector4 box)
        {
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(box.x, -box.y);
            r.sizeDelta = new Vector2(box.z, box.w);
        }

        /// <summary>The box with its left and right edges as FRACTIONS OF THE PARENT's width (so it can never run out of the parent whatever the canvas scale) and its top and height in px; (top-left origin).</summary>
        private static void DeckPxFracX(RectTransform r, Vector4 box, float parentW)
        {
            r.anchorMin = new Vector2(box.x / parentW, 1f); r.anchorMax = new Vector2((box.x + box.z) / parentW, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.offsetMin = new Vector2(0f, -(box.y + box.w)); r.offsetMax = new Vector2(0f, -box.y);
        }

        /// <summary>Footer variant of <see cref="DeckPxFracX"/>: left and right edges are fractions of the parent's width, the bottom edge is px from the parent's bottom.</summary>
        private static void DeckPxBottomFracX(RectTransform r, Vector4 box, float parentW, float parentH)
        {
            float bottom = parentH - box.y - box.w;
            r.anchorMin = new Vector2(box.x / parentW, 0f); r.anchorMax = new Vector2((box.x + box.z) / parentW, 0f);
            r.pivot = new Vector2(0f, 0f);
            r.offsetMin = new Vector2(0f, bottom); r.offsetMax = new Vector2(0f, bottom + box.w);
        }

        /// <summary>The same box anchored to the parent's BOTTOM-left (a footer item: its offset from the edge stays small, so the nested-placement gate reads it as parent-local).</summary>
        private static void DeckPxBottom(RectTransform r, Vector4 box, float parentH)
        {
            r.anchorMin = r.anchorMax = new Vector2(0f, 0f);
            r.pivot = new Vector2(0f, 0f);
            r.anchoredPosition = new Vector2(box.x, parentH - box.y - box.w);
            r.sizeDelta = new Vector2(box.z, box.w);
        }

        /// <summary>The same box anchored to the parent's TOP-right (an item at the far right of a wide panel).</summary>
        private static void DeckPxRight(RectTransform r, Vector4 box, float parentW)
        {
            r.anchorMin = r.anchorMax = new Vector2(1f, 1f);
            r.pivot = new Vector2(1f, 1f);
            r.anchoredPosition = new Vector2(-(parentW - box.x - box.z), -box.y);
            r.sizeDelta = new Vector2(box.z, box.w);
        }

        /// <summary>A kit piece at a box in px from the parent's top-left.</summary>
        private static Image DeckPlate(Transform parent, string name, string piece, Vector4 localBox, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            DeckPx((RectTransform)go.transform, localBox);
            Image img = go.GetComponent<Image>();
            img.sprite = DeckPiece(piece);
            img.type = Image.Type.Simple; img.preserveAspect = false; img.raycastTarget = raycast;
            img.enabled = img.sprite != null;
            return img;
        }

        /// <summary>Cinzel text in a box in px from the parent's top-left; best-fit between 18 px and <paramref name="size"/>, wraps inside its box.</summary>
        private static Text DeckText(Transform parent, string name, string text, int size, TextAnchor anchor, bool bold, Vector4 localBox)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            DeckPx((RectTransform)go.transform, localBox);
            Text t = go.GetComponent<Text>();
            t.font = bold ? HomeArtBoundLayout.CinzelBold() : (HomeArtBoundLayout.CinzelRegular() ?? HomeArtBoundLayout.CinzelBold());
            t.text = text ?? string.Empty;
            t.fontSize = size; t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.alignment = anchor; t.color = DeckShellKit.Ivory;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = size;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>A hex chip that is a button; it shows the active plate while <paramref name="isActive"/> says so.</summary>
        private Button DeckChip(Transform parent, string name, string label, Vector4 localBox, System.Func<bool> isActive, UnityEngine.Events.UnityAction onClick)
        {
            Image img = DeckPlate(parent, name, "Chip_Hex_Inactive", localBox, true);
            DeckPxFracX(img.rectTransform, localBox, DeckOwnedPanelBox.z);
            img.preserveAspect = true;      // CR-658 (P658): the hex art keeps its own ratio (it was stretched to 0.77 in the 136 x 56 box); the box, the label and the hit area stay
            Button b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img; b.transition = Selectable.Transition.None; TouchTarget.Expand(img);      // CR-658: element / deck / sort chips: 88 px hit area
            b.onClick.AddListener(onClick);
            Text chipText = PlateLabel.Add(img.transform, "T_label", label, 16, DeckShellKit.Ivory, TextAnchor.MiddleCenter, 0.14f, 0.2f, 0.86f, 0.8f, true, 16);
            chipText.resizeTextForBestFit = true; chipText.fontSize = 16; chipText.resizeTextMinSize = 14; chipText.resizeTextMaxSize = 16; chipText.horizontalOverflow = HorizontalWrapMode.Wrap; chipText.verticalOverflow = VerticalWrapMode.Truncate; chipText.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 14;      // bounded chip copy
            _deckChips.Add(new KeyValuePair<Image, System.Func<bool>>(img, isActive));
            return b;
        }

        private void RefreshDeckChips()
        {
            foreach (var chip in _deckChips)
            {
                if (chip.Key == null) continue;
                Sprite sp = DeckPiece(chip.Value() ? "Chip_Hex_Active" : "Chip_Hex_Inactive");
                if (sp != null) chip.Key.sprite = sp;
            }
            if (_sortChipText != null) _sortChipText.text = DeckSortModes[_sortMode].ToUpperInvariant();
        }

        /// <summary>The 2:3 card size and left padding that put DeckColumns cards per row, as many rows as the deck cap needs, inside the slot region.</summary>
        private void ComputeDeckGrid()
        {
            _deckTile = DeckCellSize(deckSizeLimit);
            _deckPadLeft = Mathf.Max(0f, (DeckSlotsLocal.z - (DeckColumns * _deckTile.x + (DeckColumns - 1) * DeckSlotGapX)) * 0.5f);
        }

        /// <summary>The 2:3 active-deck card for a deck of this many slots (5 columns, as many rows as the cap needs, all inside the slot region).</summary>
        public static Vector2 DeckCellSize(int deckSlots)
        {
            int slots = Mathf.Clamp(deckSlots, 1, 15);
            int rows = Mathf.CeilToInt(slots / (float)DeckColumns);
            float cellH = Mathf.Min(DeckSlotMaxH, (DeckSlotsLocal.w - (rows - 1) * DeckSlotGapY) / rows, (DeckSlotsLocal.z - (DeckColumns - 1) * DeckSlotGapX) / DeckColumns * 1.5f);
            return new Vector2(cellH * 2f / 3f, cellH);
        }

        // ------------------------------------------------------------------------------------------------ the two panels

        private void BuildCollectionPanel()
        {
            GameObject panelObj = new GameObject("CollectionPanel", typeof(RectTransform), typeof(Image));
            panelObj.transform.SetParent(canvasObj.transform, false);
            DeckShellKit.Place((RectTransform)panelObj.transform, DeckOwnedPanelBox);
            Image panelImg = panelObj.GetComponent<Image>();
            panelImg.raycastTarget = false;
            DeckShellKit.SkinPanel(panelImg, "C_GridPanel_FrameRing");      // the one panel frame of the tab (the active-deck panel wears the same)
            Transform panel = panelObj.transform;

            Image header = DeckPlate(panel, "HeaderPlate", "Header_Title", OwnedHeaderLocal);
            {   // CR-1498 (P1498): OWNED CARDS on ONE line: a fixed 18 px in a 178 px window (best-fit let it wrap to two lines inside the tab)
                Text ownedT = PlateLabel.Add(header.transform, "T_label", StringTable.T("deckbuilderpresenter.owned_cards", "OWNED CARDS"), 18, DeckShellKit.Gold, TextAnchor.MiddleCenter, 0.14f, 0.16f, 0.86f, 0.84f, true, 18);
                ownedT.resizeTextForBestFit = true; ownedT.fontSize = 18; ownedT.resizeTextMinSize = 14; ownedT.resizeTextMaxSize = 18; ownedT.horizontalOverflow = HorizontalWrapMode.Wrap; ownedT.verticalOverflow = VerticalWrapMode.Truncate;
            }      // CR-1450: the window clears the header ribbon's ornaments (OWNED CARDS stood on both ends)      // CR-840: a wider window (it wrapped to two lines over the frame)      // CR-628: inside the ribbon, best-fit 24 to 18

            _deckChips.Clear();
            collectionCellPool.Clear();      // cells of a previous canvas (destroyed on the next frame) must never be reused by this grid: that left the owned grid empty
            string[] elementLabels = { "Andras", "Ktini", "Pnevmas" };
            for (int i = 0; i < elementLabels.Length; i++)
            {
                CardElement element = (CardElement)i;
                DeckChip(panel, "ElementFilter_" + elementLabels[i], elementLabels[i], new Vector4(OwnedChipsX + i * (OwnedChipW + OwnedChipGap), OwnedChipsY, OwnedChipW, OwnedChipH),
                    () => _elementFilter == element, () => { _elementFilter = _elementFilter == element ? (CardElement?)null : element; RefreshCollectionUI(); });
            }
            DeckChip(panel, "InDeckFilter", StringTable.T("deckbuilderpresenter.in_deck_chip", "DECK"), new Vector4(OwnedChipsX + 3f * (OwnedChipW + OwnedChipGap), OwnedChipsY, OwnedChipW, OwnedChipH),
                () => _showInDeck, () => { _showInDeck = !_showInDeck; RefreshCollectionUI(); });
            Button sort = DeckChip(panel, "SortCards", DeckSortModes[_sortMode].ToUpperInvariant(), new Vector4(OwnedChipsX + 4f * (OwnedChipW + OwnedChipGap), OwnedChipsY, OwnedChipW, OwnedChipH),
                () => false, () => { _sortMode = (_sortMode + 1) % DeckSortModes.Length; RefreshCollectionUI(); });
            DeckPxRight((RectTransform)sort.transform, new Vector4(OwnedChipsX + 4f * (OwnedChipW + OwnedChipGap), OwnedChipsY, OwnedChipW, OwnedChipH), DeckOwnedPanelBox.z);
            _sortChipText = sort.GetComponentInChildren<Text>();

            GameObject scrollObj = new GameObject("CollectionScroll", typeof(RectTransform), typeof(ScrollRect));
            scrollObj.transform.SetParent(panel, false);
            DeckPx((RectTransform)scrollObj.transform, OwnedGridLocal);

            GameObject viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportObj.transform.SetParent(scrollObj.transform, false);
            SetNormalizedRect(viewportObj.GetComponent<RectTransform>(), 0f, 0f, 1f, 1f);

            GameObject contentObj = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            contentObj.transform.SetParent(viewportObj.transform, false);
            collectionGridTransform = contentObj.transform;

            RectTransform contentRect = contentObj.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = Vector2.zero;

            GridLayoutGroup ownedGrid = contentObj.GetComponent<GridLayoutGroup>();      // five columns of 2:3 cards
            ownedGrid.cellSize = new Vector2(OwnedCellW, OwnedCellH + OwnedLabelH);      // CR-1164: the card (2:3) and its name label
            ownedGrid.spacing = new Vector2(OwnedGap, OwnedGap);
            ownedGrid.padding = new RectOffset(Mathf.RoundToInt(OwnedPadX), Mathf.RoundToInt(OwnedPadX), Mathf.RoundToInt(OwnedPadY), Mathf.RoundToInt(OwnedPadY));
            ownedGrid.childAlignment = TextAnchor.UpperCenter;      // CR-1450: the five columns are centred by the layout (padding is symmetric), not by a hand-set left offset
            ownedGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            ownedGrid.constraintCount = CollectionColumns;
            ContentSizeFitter ownedFitter = contentObj.GetComponent<ContentSizeFitter>();
            ownedFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            ownedFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            collectionScroll = scrollObj.GetComponent<ScrollRect>();
            collectionScroll.viewport = viewportObj.GetComponent<RectTransform>();
            collectionScroll.content = contentRect;
            BoundedScroll.Configure(collectionScroll, horizontal: false, vertical: true);
            BoundedScroll.AddVerticalScrollCue(collectionScroll);

            collectionEmptyText = CreateTextElement(panel, "EmptyState", StringTable.T("deckbuilderpresenter.no_owned_cards_available", "No owned cards available."), new Vector2(0, 0), 26, TextAnchor.MiddleCenter, new Vector2(780, 120));
            collectionEmptyText.enabled = false;
        }

        private void BuildDeckPanel()
        {
            ComputeDeckGrid();
            GameObject panelObj = new GameObject("DeckPanel", typeof(RectTransform), typeof(Image));
            panelObj.transform.SetParent(canvasObj.transform, false);
            DeckShellKit.Place((RectTransform)panelObj.transform, DeckPanelBox);
            Image panelImg = panelObj.GetComponent<Image>();
            panelImg.raycastTarget = false;
            DeckShellKit.SkinPanel(panelImg, "C_GridPanel_FrameRing");
            Transform panel = panelObj.transform;

            // header: the ACTIVE DECK ribbon, the DECK 1 / DECK 2 tabs (the third is the locked slot; no saved-deck route exists yet, so they are plates, not controls) and the DECK INFO medallion
            Image header = DeckPlate(panel, "HeaderPlate", "Header_Title", DeckHeaderLocal);
            PlateLabel.Add(header.transform, "T_label", StringTable.T("deckbuilderpresenter.active_deck", "ACTIVE DECK"), 24, DeckShellKit.Gold, TextAnchor.MiddleCenter, 0.12f, 0.16f, 0.88f, 0.84f, true, 18);      // CR-628
            string[] tabPiece = { "Tab_Deck_Selected_Glow", "Tab_Deck_Normal_2", "Tab_Deck_Locked_3" };
            string[] tabText = { StringTable.T("deckbuilderpresenter_cards3d.deck_1", "DECK 1"), StringTable.T("deckbuilderpresenter_cards3d.deck_2", "DECK 2"), string.Empty };
            _deckTabImages = new Image[DeckTabCount]; _deckTabLabels = new Text[DeckTabCount];
            for (int i = 0; i < DeckTabCount; i++)
            {
                Image tab = DeckPlate(panel, "DeckTab_" + i, tabPiece[i], new Vector4(DeckTabsX + i * (DeckTabW + DeckTabGap), DeckTabsY, DeckTabW, DeckTabH), raycast: i < DeckSlotCount || MyriadOfDragons.Metagame.ReleaseFlags.BetaUnlockAllEnabled);
                _deckTabImages[i] = tab;
                if (tabText[i].Length > 0)
                    _deckTabLabels[i] = PlateLabel.Add(tab.transform, "T_label", tabText[i], 20, i == 0 ? DeckShellKit.Gold : new Color(0.78f, 0.76f, 0.7f, 1f), TextAnchor.MiddleCenter, 0.10f, 0.18f, 0.90f, 0.82f, true, 18);      // CR-628
                if (i < DeckSlotCount || (i == DeckSlotCount && MyriadOfDragons.Metagame.ReleaseFlags.BetaUnlockAllEnabled))
                {
                    Button tb = tab.gameObject.AddComponent<Button>(); tb.targetGraphic = tab; tb.transition = Selectable.Transition.None; TouchTarget.Expand(tab);      // CR-658
                    int slotIndex = i; tb.onClick.AddListener(() => SelectDeckSlot(Mathf.Min(slotIndex, DeckSlotCount - 1)));
                }
            }
            GameObject infoGo = new GameObject("Btn_DeckInfo", typeof(RectTransform), typeof(Image), typeof(Button));      // GUI-2b: DECK INFO (cost curve, elements, classes, synergy, lane totals) opens as a closable popup
            infoGo.transform.SetParent(panel, false);
            DeckPxRight((RectTransform)infoGo.transform, DeckInfoButtonLocal, DeckPanelBox.z);
            Image infoImg = infoGo.GetComponent<Image>();
            infoImg.sprite = DeckPiece("Icon_Help"); infoImg.preserveAspect = true; infoImg.raycastTarget = true; infoImg.enabled = infoImg.sprite != null;
            Button infoButton = infoGo.GetComponent<Button>();
            infoButton.targetGraphic = infoImg; infoButton.transition = Selectable.Transition.None;
            infoButton.onClick.AddListener(OpenDeckInfoPopup); TouchTarget.Expand(infoImg);      // CR-658

            // the slot frames (the empty slot is the kit "add" frame; a filled one wears its numbered frame under the card)
            var frames = new GameObject("DeckSlotFrames", typeof(RectTransform));
            frames.transform.SetParent(panel, false);
            DeckPx((RectTransform)frames.transform, DeckSlotsLocal);
            int slots = Mathf.Clamp(deckSizeLimit, 1, 15);
            _deckSlotFrames = new Image[slots];
            for (int i = 0; i < slots; i++)
            {
                int col = i % DeckColumns, row = i / DeckColumns;
                Image f = DeckPlate(frames.transform, "SlotFrame_" + i, "Slot_Empty_Add", new Vector4(_deckPadLeft + col * (_deckTile.x + DeckSlotGapX), row * (_deckTile.y + DeckSlotGapY), _deckTile.x, _deckTile.y));
                _deckSlotFrames[i] = f;
            }

            // the scroll surface and its grid sit exactly on the slots
            GameObject scrollObj = new GameObject("DeckScroll", typeof(RectTransform), typeof(ScrollRect));
            scrollObj.transform.SetParent(panel, false);
            DeckPx((RectTransform)scrollObj.transform, DeckSlotsLocal);

            GameObject viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportObj.transform.SetParent(scrollObj.transform, false);
            SetNormalizedRect(viewportObj.GetComponent<RectTransform>(), 0f, 0f, 1f, 1f);

            GameObject contentObj = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            contentObj.transform.SetParent(viewportObj.transform, false);
            deckListTransform = contentObj.transform;

            RectTransform contentRect = contentObj.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = Vector2.zero;

            GridLayoutGroup grid = contentObj.GetComponent<GridLayoutGroup>();
            grid.cellSize = _deckTile;
            grid.spacing = new Vector2(DeckSlotGapX, DeckSlotGapY);
            grid.padding = new RectOffset(Mathf.RoundToInt(_deckPadLeft), 0, 0, 0);
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = DeckColumns;

            ContentSizeFitter fitter = contentObj.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect sr = scrollObj.GetComponent<ScrollRect>();
            sr.viewport = viewportObj.GetComponent<RectTransform>();
            sr.content = contentRect;
            BoundedScroll.Configure(sr, horizontal: false, vertical: true);
            BoundedScroll.AddVerticalScrollCue(sr);

            // the footer: the deck count line (or, while the deck is empty, the hint in its place) and the status line the player reads
            _deckBannerText = DeckText(panel, "DeckBanner", DeckBannerText(), 20, TextAnchor.MiddleCenter, false, DeckBannerLocal);
            _deckBannerText.color = new Color(0.9f, 0.88f, 0.78f);
            DeckPxBottomFracX(_deckBannerText.rectTransform, DeckBannerLocal, DeckPanelBox.z, DeckPanelBox.w);
            deckEmptyText = DeckText(panel, "EmptyDeckState", StringTable.T("deckbuilderpresenter.no_cards_in_the_deck_yet_tap_an_owne", "No cards in the deck yet. Tap an owned card to add it."), 20, TextAnchor.MiddleCenter, false, DeckBannerLocal);
            DeckPxBottomFracX(deckEmptyText.rectTransform, DeckBannerLocal, DeckPanelBox.z, DeckPanelBox.w);
            deckEmptyText.enabled = false;
            deckStatusText = DeckText(panel, "DeckStatus", string.Empty, 20, TextAnchor.MiddleCenter, true, DeckStatusLocal);
            DeckPxBottomFracX(deckStatusText.rectTransform, DeckStatusLocal, DeckPanelBox.z, DeckPanelBox.w);
            deckStatusText.color = Color.white;
        }

        // ------------------------------------------------------------------------------------------------ cost spread, totals, actions

        private RectTransform _compareRoot;
        private Text _recommendedRuleText;

        private void BuildDeckSummary()
        {
            GameObject summary = new GameObject("DeckSummary", typeof(RectTransform));
            summary.transform.SetParent(canvasObj.transform, false);
            UISharedFoundation.StretchFull((RectTransform)summary.transform);
            Transform root = summary.transform;      // as large as the canvas: the canvas-box placement below is exact here

            // COMPARE PANEL: inline under the active deck; rebuilt by RefreshDeckCompare on every deck change
            {   // R4: a dark plate (alpha 0.85) under the statistics block: RefreshDeckCompare destroys every child of DeckCompare, so the plate is a sibling
                var plate = new GameObject("DeckComparePlate", typeof(RectTransform), typeof(Image)); plate.transform.SetParent(root, false);
                DeckShellKit.Place((RectTransform)plate.transform, DeckCompareBox); Image pi = plate.GetComponent<Image>(); pi.color = new Color(0.03f, 0.04f, 0.07f, 0.85f); pi.raycastTarget = false;
                var plate2 = new GameObject("DeckRulePlate", typeof(RectTransform), typeof(Image)); plate2.transform.SetParent(root, false);
                DeckShellKit.Place((RectTransform)plate2.transform, new Vector4(DeckRuleBox.x - 6f, DeckRuleBox.y - 2f, DeckRuleBox.z + 12f, DeckRuleBox.w + 4f)); Image p2 = plate2.GetComponent<Image>(); p2.color = new Color(0.03f, 0.04f, 0.07f, 0.85f); p2.raycastTarget = false;
            }
            GameObject cmp = new GameObject("DeckCompare", typeof(RectTransform), typeof(Image));
            cmp.transform.SetParent(root, false);
            DeckShellKit.Place((RectTransform)cmp.transform, DeckCompareBox);
            Image cmpImg = cmp.GetComponent<Image>(); cmpImg.raycastTarget = false;
            DeckShellKit.SkinPanel(cmpImg, "C_GridPanel_FrameRing");
            _compareRoot = (RectTransform)cmp.transform;

            // what AUTO-FILL does, one short rule beside its button (two lines at the 18 px floor)
            _recommendedRuleText = FormationText(root, "RecommendedRule", RecommendedRuleCopy, DeckRuleBox, 18, TextAnchor.MiddleLeft, false);
            _recommendedRuleText.color = new Color(0.97f, 0.97f, 0.94f);
            _recommendedRuleText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _recommendedRuleText.verticalOverflow = VerticalWrapMode.Truncate;
            _recommendedRuleText.resizeTextForBestFit = true;
            _recommendedRuleText.resizeTextMinSize = 18;
            _recommendedRuleText.resizeTextMaxSize = 22;
        }

        private void BuildActionRail()
        {
            GameObject railObj = new GameObject("ActionRail", typeof(RectTransform), typeof(Image));
            railObj.transform.SetParent(canvasObj.transform, false);
            railObj.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f); // the buttons wear the kit plates
            DeckShellKit.Place((RectTransform)railObj.transform, DeckActionRailBox);
            railObj.GetComponent<Image>().raycastTarget = false;

            // Back is the shared top-left UiBackButton (built after the panels, on top of them); the rail keeps only its other actions.
            UiBackButton.Create(canvasObj.transform, () =>
            {
                if (_deckSlot != 0) SelectDeckSlot(0);      // DECK 2 is a compare draft: leaving always returns to the battle deck first
                // Formation reached from the Deck shell is a tab switch: return to the
                // Deck tab first. A direct Home -> OpenLineup entry keeps the callback to
                // Home and tears down the whole Deck Builder.
                if (_formationRoot != null && !_startOnFormation)
                {
                    ShowCollectionTab();
                    return;
                }
                // CR-194.3: an unconfirmed draft asks before it is discarded
                if (activeDeck.Count > 0 && !IsSavedDeckConfirmedAndMatchingActive())
                {
                    ConfirmModal.Show(canvasObj.transform, StringTable.T("deckbuilderpresenter.leave_the_deck", "Leave the deck?"), StringTable.T("deckbuilderpresenter.your_unconfirmed_deck_changes_will_b", "Your unconfirmed deck changes will be lost."), StringTable.T("deckbuilderpresenter.leave", "LEAVE"), StringTable.T("deckbuilderpresenter.stay", "STAY"), () => { TeardownUI(); onBackToHomeAction?.Invoke(); });
                    return;
                }
                TeardownUI();
                onBackToHomeAction?.Invoke();
            }, "Btn_Back_Rail");

            recommendedDeckButton = CreateButton(railObj.transform, "Btn_Recommended", StringTable.T("deckbuilderpresenter.auto_fill_short", "AUTO-FILL"), Vector2.zero, new Vector2(AutoFillLocal.z, AutoFillLocal.w), new Color(0.08f, 0.34f, 0.3f)).GetComponent<Button>();
            DeckPxFracX(recommendedDeckButton.GetComponent<RectTransform>(), AutoFillLocal, DeckActionRailBox.z);
            TouchTarget.Expand(recommendedDeckButton);      // CR-658: 88 px hit area
            HomeV3UiLibrary.ApplyNavTileButton(recommendedDeckButton, recommendedDeckButton.GetComponent<Image>());
            DeckShellKit.SkinCards3DButton(recommendedDeckButton.GetComponent<Image>(), "Evolution_Button_Silver");      // a Cards3DV1 piece
            recommendedDeckButton.onClick.AddListener(ApplyRecommendedDeck);

            confirmDeckButton = CreateButton(railObj.transform, "Btn_Confirm", StringTable.T("deckbuilderpresenter.save_deck_short", "SAVE DECK"), Vector2.zero, new Vector2(ConfirmLocal.z, ConfirmLocal.w), new Color(0.66f, 0.43f, 0.14f)).GetComponent<Button>();
            DeckPxFracX(confirmDeckButton.GetComponent<RectTransform>(), ConfirmLocal, DeckActionRailBox.z);
            TouchTarget.Expand(confirmDeckButton);      // CR-658
            // Primary CTA on this screen (the actual save action), not a subordinate nav button.
            HomeV3UiLibrary.ApplyPrimaryActionButton(confirmDeckButton, confirmDeckButton.GetComponent<Image>());
            DeckShellKit.SkinCards3DButton(confirmDeckButton.GetComponent<Image>(), "Evolution_Button_Gold");      // the Cards3DV1 gold button
            DeckShellKit.NeutralTint(confirmDeckButton); DeckShellKit.NeutralTint(recommendedDeckButton);      // the kit plates are drawn as they are (a tint turned the gold plate green)
            confirmDeckButton.onClick.AddListener(ConfirmDeck);
        }

        // ------------------------------------------------------------------------------------------------ deck slots and the compare panel

        private readonly List<DeckCardData>[] _slotCards = { new List<DeckCardData>(), new List<DeckCardData>() };
        private int _deckSlot;

        public int DeckSlotForTests => _deckSlot;
        public void SelectDeckSlotForTests(int slot) => SelectDeckSlot(slot);

        /// <summary>The cards of one deck slot: the live editing list for the selected slot, the stored draft for the other.</summary>
        private IReadOnlyList<DeckCardData> CardsOfSlot(int slot) => slot == _deckSlot ? activeDeck : _slotCards[Mathf.Clamp(slot, 0, DeckSlotCount - 1)];

        private void LoadSecondDeck()
        {
            _deckSlot = 0;
            _slotCards[1].Clear();
            SavedDeck saved = profile?.savedDecks?.FirstOrDefault(d => d != null && d.deckId == SecondDeckId);
            if (saved?.cardIds == null) return;
            foreach (string id in saved.cardIds)
                if (ownedCardsById.TryGetValue(id, out DeckCardData c) && _slotCards[1].All(x => x.id != id) && _slotCards[1].Count < deckSizeLimit) _slotCards[1].Add(c);
        }

        /// <summary>DECK 1 / DECK 2: the panel edits the chosen slot. DECK 1 is the battle deck (Confirm saves it as the active deck); DECK 2 saves as a second saved deck and is there to compare against.</summary>
        private void SelectDeckSlot(int slot)
        {
            slot = Mathf.Clamp(slot, 0, DeckSlotCount - 1);
            if (slot == _deckSlot) return;
            _slotCards[_deckSlot] = new List<DeckCardData>(activeDeck);
            _deckSlot = slot;
            activeDeck.Clear(); activeDeck.AddRange(_slotCards[slot]);
            entryStatusOverride = null;
            RefreshAllUI();
        }

        private void RefreshDeckTabs()
        {
            if (_deckTabImages == null) return;
            for (int i = 0; i < DeckSlotCount && i < _deckTabImages.Length; i++)
            {
                if (_deckTabImages[i] == null) continue;
                Sprite sp = DeckPiece(i == _deckSlot ? "Tab_Deck_Selected_Glow" : "Tab_Deck_Normal_" + (i + 1));
                if (sp != null) _deckTabImages[i].sprite = sp;
                if (_deckTabLabels[i] != null) _deckTabLabels[i].color = i == _deckSlot ? DeckShellKit.Gold : new Color(0.78f, 0.76f, 0.7f, 1f);
            }
        }

        /// <summary>The deck's stats BEFORE formation: every card is placed by the recommended formation (strongest first, first lane with room, the same legal slot rules as the board), then DeckInfoStats totals the lanes and synergies.</summary>
        public DeckInfoStats.Result StatsForSlot(int slot)
        {
            IReadOnlyList<DeckCardData> cards = CardsOfSlot(slot);
            var preview = new FormationPreview();
            var entries = new List<DeckInfoStats.CardEntry>();
            var resolved = new List<(DeckCardData data, Card card)>();
            foreach (DeckCardData d in cards.OrderByDescending(c => c.attack + c.health).ThenBy(c => c.id))
            {
                Card c = CardFor(d); if (c == null) continue;
                foreach (Lane lane in FormationPreview.Lanes) if (preview.Place(c, lane)) break;
                resolved.Add((d, c));
            }
            foreach (var (d, c) in resolved)
                entries.Add(new DeckInfoStats.CardEntry(d.cost, d.attack, d.health, c.Element, c.Class, FormationSynergy.TagFor(c), preview.LaneOf(c)));
            return DeckInfoStats.Build(entries, Mathf.Max(1, deckSizeLimit));
        }

        private static Text CmpText(Transform parent, string name, string text, int size, TextAnchor anchor, bool bold, Color color, Vector4 box)
        {
            Text t = DeckText(parent, name, text, size, anchor, bold, box);
            t.color = color; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        /// <summary>CR-609: one row of left-aligned cells in fixed column shares of <paramref name="w"/> (equal when no shares are given), each cell its own best-fit text, so a column lines up from row to row.</summary>
        private static void CmpCells(Transform parent, string name, string[] cells, float x, float y, float w, Color color, float[] shares = null)
        {
            float cx = x;
            for (int i = 0; i < cells.Length; i++)
            {
                float cw = w * (shares != null ? shares[i] : 1f / cells.Length) - 6f;
                // CR-612: each cell is two fixed columns, "NAME|VALUE": the name left, the value right-aligned in its own 30 px, never wrapped
                string[] nv = cells[i].Split('|'); string nm = nv[0], val = nv.Length > 1 ? nv[1] : string.Empty;
                float vw = val.Length > 0 ? 30f : 0f;
                float inset = i > 0 ? 8f : 0f;      // CR-1498: a gap between the previous cell's value and this cell's name ("17HP" ran together)
                int nameSize = 18;      // CR-1498: ONE size per column on every lane row (best-fit made MIDDLE smaller than FRONT)
                Text t = CmpText(parent, name + "_n" + i, nm, nameSize, TextAnchor.MiddleLeft, false, color, new Vector4(cx + inset, y, cw - vw - inset, 24f));
                t.resizeTextForBestFit = false; t.fontSize = nameSize; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
                if (vw > 0f)
                {
                    Text v = CmpText(parent, name + "_v" + i, val, 20, TextAnchor.MiddleRight, false, color, new Vector4(cx + cw + 6f - vw, y, vw, 24f));      // CR-1279: the value ends on the cell edge (no 6 px gap), so it lines up with the CmpRow values above
                    v.resizeTextForBestFit = false; v.fontSize = 18; v.horizontalOverflow = HorizontalWrapMode.Overflow; v.verticalOverflow = VerticalWrapMode.Overflow;
                }
                cx += cw + 6f;
            }
        }

        /// <summary>CR-628: one stat row: the name left, the value right-aligned in its own column, both best-fit 18 and up.</summary>
        private static void CmpRow(Transform parent, string name, string label, string value, float x, float y, float w, Color color)
        {
            Text n = CmpText(parent, name + "_n", label, 20, TextAnchor.MiddleLeft, false, color, new Vector4(x, y, w - 44f, 24f));
            n.resizeTextForBestFit = true; n.resizeTextMinSize = 16; n.resizeTextMaxSize = 18; n.horizontalOverflow = HorizontalWrapMode.Wrap; n.verticalOverflow = VerticalWrapMode.Truncate;
            Text v = CmpText(parent, name + "_v", value, 20, TextAnchor.MiddleRight, false, color, new Vector4(x + w - 40f, y, 40f, 24f));
            v.resizeTextForBestFit = true; v.resizeTextMinSize = 16; v.resizeTextMaxSize = 18; v.horizontalOverflow = HorizontalWrapMode.Overflow; v.verticalOverflow = VerticalWrapMode.Overflow;
        }

        public const float CompareInset = 22f, CompareGap = 16f;
        public static float CompareColW => (DeckCompareBox.z - 2f * CompareInset - CompareGap) * 0.5f;
        public static float CompareColX(int col) => CompareInset + col * (CompareColW + CompareGap);

        /// <summary>Rebuilds the compare panel: DECK 1 on the left, DECK 2 on the right, each with the same rows so the two read straight across.</summary>
        private void RefreshDeckCompare()
        {
            if (_compareRoot == null) return;
            for (int k = _compareRoot.childCount - 1; k >= 0; k--) DestroyDynamicUIObject(_compareRoot.GetChild(k).gameObject);
            DeckInfoStats.Result[] stats = { StatsForSlot(0), StatsForSlot(1) };
            bool bothFilled = stats[0].Count > 0 && stats[1].Count > 0;
            int score0 = stats[0].TotalAttack + stats[0].TotalHealth, score1 = stats[1].TotalAttack + stats[1].TotalHealth;
            int better = !bothFilled || score0 == score1 ? -1 : score0 > score1 ? 0 : 1;
            Color good = new Color(0.6f, 0.95f, 0.6f), plain = new Color(0.98f, 0.97f, 0.94f);
            for (int col = 0; col < DeckSlotCount; col++)
            {
                DeckInfoStats.Result r = stats[col];
                float x = CompareColX(col), w = CompareColW;
                Transform parent = _compareRoot;
                string tag = "_" + col;
                Text head = CmpText(parent, "CompareHead" + tag, StringTable.F("deckbuilderpresenter_cards3d.deck_n", "DECK {0}", col + 1), 24, TextAnchor.MiddleLeft, true, col == _deckSlot ? DeckShellKit.Gold : plain, new Vector4(x, 8f, 150f, 34f));
                head.horizontalOverflow = HorizontalWrapMode.Wrap;
                CmpText(parent, "CompareState" + tag, (col == _deckSlot ? StringTable.T("deckbuilderpresenter_cards3d.editing", "EDITING") + "  " : string.Empty) + r.Count + "/" + deckSizeLimit, 22, TextAnchor.MiddleRight, true, col == _deckSlot ? DeckShellKit.Gold : plain, new Vector4(x + 150f, 8f, w - 150f, 34f));
                if (r.Count == 0)
                {
                    CmpText(parent, "CompareEmpty" + tag, col == 0 ? StringTable.T("deckbuilderpresenter_cards3d.empty_deck_1", "No cards yet. Tap an owned card to add it.") : StringTable.T("deckbuilderpresenter_cards3d.empty_deck_2", "Empty. Tap the DECK 2 tab, then add cards to compare."), 20, TextAnchor.MiddleCenter, false, plain, new Vector4(x + 8f, 80f, w - 16f, 100f));
                    continue;
                }
                CmpText(parent, "CompareTotals" + tag, StringTable.F("deckbuilderpresenter_cards3d.totals", "ATK {0}  HP {1}  EN {2}", r.TotalAttack, r.TotalHealth, r.TotalEnergy), 22, TextAnchor.MiddleLeft, true, better == col ? good : plain, new Vector4(x, 44f, 7 * 42f - 6f, 28f));
                // cost curve: seven bars (7 = 7 and up), counts above, costs under
                const int n = 7;
                float barW = 36f, barGap = 6f, barsTop = 68f, barAreaH = 16f;      // CR-1279: the curve owns y 74..123 (bars 26 px, labels under), the class / element rows start at 128
                int maxCount = 1; for (int i = 1; i <= n; i++) maxCount = Mathf.Max(maxCount, r.Costs[Mathf.Min(i, 6)]);
                Color accent = DeckShellKit.AccentFill(DeckShellTab.Collection);
                for (int i = 0; i < n; i++)
                {
                    int count = r.Costs[Mathf.Min(i + 1, 6)];
                    float bh = count == 0 ? 3f : Mathf.Max(6f, barAreaH * count / maxCount);
                    var bar = new GameObject("CompareCostBar" + tag + "_" + i, typeof(RectTransform), typeof(Image));
                    bar.transform.SetParent(parent, false);
                    DeckPx((RectTransform)bar.transform, new Vector4(x + i * (barW + barGap), barsTop + barAreaH - bh, barW, bh));
                    Image bi = bar.GetComponent<Image>(); bi.raycastTarget = false;
                    bi.color = count == 0 ? new Color(accent.r, accent.g, accent.b, 0.35f) : new Color(Mathf.Min(1f, accent.r + 0.25f), Mathf.Min(1f, accent.g + 0.2f), Mathf.Min(1f, accent.b + 0.2f), 1f);
                    Text lab = CmpText(parent, "CompareCostLabel" + tag + "_" + i, (i + 1) + (i == n - 1 ? "+" : string.Empty) + (count > 0 ? ":" + count : string.Empty), 18, TextAnchor.UpperCenter, true, plain, new Vector4(x + i * (barW + barGap) - 4f, barsTop + barAreaH + 1f, barW + 8f, 22f));
                    lab.horizontalOverflow = HorizontalWrapMode.Wrap; lab.verticalOverflow = VerticalWrapMode.Truncate; lab.resizeTextForBestFit = true; lab.resizeTextMinSize = 18; lab.resizeTextMaxSize = 18; lab.fontSize = 18;
                }
                Text avg = CmpText(parent, "CompareAvg" + tag, StringTable.F("deckbuilderpresenter_cards3d.avg", "AVG {0}", r.AverageCost.ToString("0.0")), 22, TextAnchor.MiddleRight, true, plain, new Vector4(x + 7 * (barW + barGap), barsTop, w - 7 * (barW + barGap), 30f));
                avg.horizontalOverflow = HorizontalWrapMode.Wrap;
                // CR-628: two aligned columns with full words: elements on the left (3 rows), classes on the right (4 rows), one synergy line, then the three lanes
                float y = 106f, half = (w - 12f) * 0.5f, rowH = 24f;      // CR-1279: clear of the cost labels (they end at y 123); one 25 px row pitch for every row
                CardElement[] elems = { CardElement.Andras, CardElement.Ktini, CardElement.Pnevmas };
                CardClass[] clss = { CardClass.Warrior, CardClass.Strategist, CardClass.Knight, CardClass.Perfect };
                for (int i = 0; i < elems.Length; i++) CmpRow(parent, "CompareElement" + tag + "_" + i, elems[i].ToString(), r.Elements[elems[i]].ToString(), x, y + i * rowH, half, plain);
                for (int i = 0; i < clss.Length; i++) CmpRow(parent, "CompareClass" + tag + "_" + i, clss[i].ToString(), r.Classes[clss[i]].ToString(), x + half + 12f, y + i * rowH, half, plain);
                y += 4f * rowH + 3f;
                var lines = r.Synergies.Take(1).Select(sy => FormationSynergy.TagLabel(sy.Family) + " x" + sy.Count + "  +" + sy.AttackBonus + " ATK" + (sy.HealthBonus > 0 ? " +" + sy.HealthBonus + " HP" : string.Empty)).ToList();
                if (lines.Count == 0) lines.Add(StringTable.T("deckbuilderpresenter.no_synergy", "No active synergy"));
                { Text syn = CmpText(parent, "CompareSynergy" + tag + "_0", lines[0], 20, TextAnchor.MiddleLeft, false, new Color(0.80f, 0.97f, 0.95f), new Vector4(x, y, w, 24f)); syn.resizeTextForBestFit = true; syn.resizeTextMinSize = 16; syn.resizeTextMaxSize = 18; syn.horizontalOverflow = HorizontalWrapMode.Wrap; syn.verticalOverflow = VerticalWrapMode.Truncate; }
                y += 24f;
                foreach (Lane lane in FormationPreview.Lanes)
                {
                    DeckInfoStats.LaneTotals lt = r.Lanes[lane];
                    CmpCells(parent, "CompareLane" + tag + "_" + lane, new[] { lane.ToString().ToUpperInvariant(), "ATK|" + lt.Attack, "HP|" + lt.Health, lane == Lane.Back ? "EN|" + lt.Energy : string.Empty }, x, y, w, plain, new[] { 0.25f, 0.2375f, 0.2525f, 0.26f });      // CR-609: lane / ATK / HP / EN in columns; CR-1279: the ATK value ends where the element counts end and the EN value where the class counts end (one grid)
                    y += rowH;
                }
            }
            var divider = new GameObject("CompareDivider", typeof(RectTransform), typeof(Image));
            divider.transform.SetParent(_compareRoot, false);
            DeckPx((RectTransform)divider.transform, new Vector4(CompareColX(1) - CompareGap * 0.5f - 1f, 14f, 2f, 280f));
            Image di = divider.GetComponent<Image>(); di.color = new Color(1f, 0.89f, 0.62f, 0.25f); di.raycastTarget = false;
        }

        /// <summary>Keeps the deck banner current and redraws the compare panel (the one place every deck change lands: add, remove, auto-fill, slot switch).</summary>
        private void RebuildCostCurve()
        {
            if (_deckBannerText != null) _deckBannerText.text = DeckBannerText();
            RefreshDeckTabs();
            RefreshDeckCompare();
        }

        private void RefreshDeckFrames()
        {
            if (_deckSlotFrames != null)
                for (int i = 0; i < _deckSlotFrames.Length; i++)
                {
                    Sprite sp = DeckPiece(i < activeDeck.Count ? "Deck_Slot_" + Mathf.Clamp(i + 1, 1, 12).ToString("00") : "Slot_Empty_Add");
                    _deckSlotFrames[i].sprite = sp; _deckSlotFrames[i].enabled = sp != null;
                }
            if (_deckBannerText != null) _deckBannerText.gameObject.SetActive(activeDeck.Count > 0);      // while the deck is empty its hint stands in the same row
        }
    }
}
