using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.Save;
using MyriadOfDragons.Cards;

namespace MyriadOfDragons.UI
{
    /// <summary>GUI-6: the CARD PACKS tab drawn on the Shop4DV1 clean plate (ShopPacks_CleanPlate_1920x1080: four tall cards, the detail panel, text-free) with live widgets on top: the pack name, draws line and gem price in
    /// the empty slots of the four cards, a live selection ring, and in the detail panel the selected pack's art (PackBody over the plate's baked art), the five rarity cards (baked), seven drop-odds rows from the pack data and
    /// the pity text. All numbers come from the existing pack code (CollectionPackCatalog / PackOddsCopy / CollectionPackReceiptService); prices are the item's frozen gem cost; the purchase path is the existing AttemptPurchase.
    /// Tapping a card selects it; tapping the price of the selected card buys it. Rects are 1920x1080 px, top-left origin.</summary>
    public partial class ShopPresenter
    {
        private const string PlatesRoot = "UI/Shop4DV1/plates/";
        private static readonly float[] PlateCardX = { 75f, 386f, 696f, 1008f }, PlateCardW = { 288f, 288f, 288f, 308f };
        private static readonly float[] PlatePillX = { 92f, 402f, 712f, 1024f }, PlatePillW = { 255f, 255f, 256f, 275f };
        private const float PlateCardTop = 200f, PlateCardH = 650f, PlatePillY = 775f, PlatePillH = 60f;
        private static readonly string[] PlateBodyPiece = { "PackBody_Blue", "PackBody_Green", "PackBody_Red", "PackBody_White" };
        private static readonly Color PlateGold = new Color(1f, 0.86f, 0.5f), PlateIvory = new Color(0.96f, 0.92f, 0.80f), PlateInk = new Color(0.16f, 0.10f, 0.04f);

        private static readonly string[] RarityFrameNames = { "Iron", "Copper", "Emerald", "Sapphire", "Amethyst" };
        private RectTransform _platesRoot;
        private readonly ShopItemData[] _platePacks = new ShopItemData[4];
        private readonly Text[] _plateName = new Text[4], _plateDraws = new Text[4], _platePrice = new Text[4];
        private readonly Image[] _plateRing = new Image[4];
        private Image _plateDetailBody;
        private Text _plateTitle, _plateDetailLine, _platePity;
        private readonly Text[] _plateOddsName = new Text[7], _plateOddsValue = new Text[7];

        private static Text PlateText(Transform parent, string name, float x, float y, float w, float h, int max, Color color, bool bold, TextAnchor anchor, int minFont = 18)
        {
            Text t = Guild3D.Label(parent, name, string.Empty, x, y, w, h, max, color, bold, anchor);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Max(18, minFont); t.resizeTextMaxSize = Mathf.Max(18, max); t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.raycastTarget = false;
            return t;
        }

        private static Button PlateHit(Transform parent, string name, float x, float y, float w, float h, UnityEngine.Events.UnityAction action)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
            Image img = go.GetComponent<Image>(); img.color = new Color(0f, 0f, 0f, 0f); img.raycastTarget = true;
            Button b = go.GetComponent<Button>(); b.targetGraphic = img; b.transition = Selectable.Transition.None; b.onClick.AddListener(action);
            return b;
        }

        /// <summary>Four bars of thickness <paramref name="t"/> round a w x h box (a frame without a sprite).</summary>
        private static void FrameBars(Transform parent, float w, float h, float t, Color c)
        {
            PlateBar(parent, "Top", 0f, 0f, w, t, c); PlateBar(parent, "Bottom", 0f, h - t, w, t, c);
            PlateBar(parent, "Left", 0f, 0f, t, h, c); PlateBar(parent, "Right", w - t, 0f, t, h, c);
        }

        private static Image PlateBar(Transform parent, string name, float x, float y, float w, float h, Color c)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
            Image img = go.GetComponent<Image>(); img.color = c; img.raycastTarget = false;
            return img;
        }

        /// <summary>Builds the Packs plate view once (under the V2 layer, below the tab strip, the wallet and Back) and shows or hides it with the tab.</summary>
        private void SetPlatesPacksVisible(bool visible)
        {
            if (visible && _platesRoot == null && _shopV2Layer != null && shopItems != null) BuildPlatesPacks();
            if (_platesRoot != null) _platesRoot.gameObject.SetActive(visible);
            if (visible) RefreshPlatesPacks();
        }

        private void BuildPlatesPacks()
        {
            int n = 0;
            for (int i = 0; i < _platePacks.Length; i++) _platePacks[i] = null;
            foreach (ShopItemData item in shopItems)
            {
                if (item == null || item.hideFromShopGrid || IsStaminaLadderSku(item.id) || n >= 4) continue;
                _platePacks[n++] = item;
            }
            GameObject rootGo = new GameObject("ShopPacksPlate", typeof(RectTransform));
            rootGo.transform.SetParent(_shopV2Layer, false);
            Transform shelfBackdrop = _shopV2Layer.Find("Backdrop");
            rootGo.transform.SetSiblingIndex(shelfBackdrop != null ? shelfBackdrop.GetSiblingIndex() + 1 : 0);      // above the layer backdrop, under the tab strip, the wallet pills and Back, which stay the shared controls
            _platesRoot = (RectTransform)rootGo.transform;
            UISharedFoundation.StretchFull(_platesRoot);
            Transform r = _platesRoot;

            GameObject plateGo = new GameObject("Plate", typeof(RectTransform), typeof(Image)); plateGo.transform.SetParent(r, false);
            UISharedFoundation.StretchFull((RectTransform)plateGo.transform);
            Image plate = plateGo.GetComponent<Image>(); plate.sprite = Resources.Load<Sprite>(PlatesRoot + "ShopPacks_CleanPlate_1920x1080_v2"); plate.preserveAspect = false; plate.raycastTarget = false; plate.enabled = plate.sprite != null;

            for (int i = 0; i < 4; i++)
            {
                int k = i;
                float cx = PlateCardX[i] + PlateCardW[i] * 0.5f;
            _plateName[i] = PlateText(r, "PackName_" + i, PlateCardX[i] + 14f, 569f, PlateCardW[i] - 28f, 104f, 36, PlateGold, true, TextAnchor.MiddleCenter);
                _plateDraws[i] = PlateText(r, "PackDraws_" + i, PlateCardX[i] + 14f, 686f, PlateCardW[i] - 28f, 84f, 26, PlateIvory, false, TextAnchor.MiddleCenter, 22);
                Image gem = PlateBar(r, "PackGem_" + i, PlatePillX[i] + 22f, PlatePillY + 10f, 40f, 40f, Color.white);
                gem.sprite = CurrencyIcons.Get(CurrencyKind.Gems, 64f); gem.preserveAspect = true; gem.enabled = gem.sprite != null;
                _platePrice[i] = PlateText(r, "PackPrice_" + i, PlatePillX[i] + 66f, PlatePillY + 4f, PlatePillW[i] - 90f, PlatePillH - 8f, 32, PlateInk, true, TextAnchor.MiddleCenter);
                PlateHit(r, "PackCardHit_" + i, PlateCardX[i], PlateCardTop, PlateCardW[i], PlatePillY - PlateCardTop - 6f, () => { if (_platePacks[k] != null) SelectItem(_platePacks[k]); });
                PlateHit(r, "PackBuyHit_" + i, PlatePillX[i], PlatePillY, PlatePillW[i], PlatePillH, () => { ShopItemData it = _platePacks[k]; if (it == null) return; if (selectedItem == it) AttemptPurchase(it); else SelectItem(it); });
                // the live selection ring: four gold bars round the card
                float rx = PlateCardX[i] - 4f, rw = PlateCardW[i] + 8f;
                Image ring = PlateBar(r, "SelectRing_" + i, rx, PlateCardTop - 4f, rw, PlateCardH + 8f, Color.clear);
                FrameBars(ring.transform, rw, PlateCardH + 8f, 5f, new Color(1f, 0.82f, 0.30f, 1f));
                _plateRing[i] = ring;
                ring.gameObject.SetActive(false);
            }

            // detail panel: the selected pack's body over the plate's baked art (window x 1374-1890, y 96-412)
            GameObject win = new GameObject("DetailArtWindow", typeof(RectTransform), typeof(RectMask2D)); win.transform.SetParent(r, false);
            RectTransform wr = (RectTransform)win.transform; wr.anchorMin = wr.anchorMax = new Vector2(0f, 1f); wr.pivot = new Vector2(0f, 1f); wr.anchoredPosition = new Vector2(1414f, -150f); wr.sizeDelta = new Vector2(440f, 212f);      // the art sits below the name slot (title above it) and above the draws line, so neither overlaps it
            GameObject bodyGo = new GameObject("PackBody", typeof(RectTransform), typeof(Image)); bodyGo.transform.SetParent(win.transform, false);
            RectTransform bodyRt = (RectTransform)bodyGo.transform; bodyRt.anchorMin = bodyRt.anchorMax = new Vector2(0f, 1f); bodyRt.pivot = new Vector2(0f, 1f); bodyRt.sizeDelta = new Vector2(440f, 440f * 805f / 390f); bodyRt.anchoredPosition = new Vector2(0f, 0.10f * bodyRt.sizeDelta.y);
            _plateDetailBody = bodyGo.GetComponent<Image>(); _plateDetailBody.preserveAspect = false; _plateDetailBody.raycastTarget = false;

            for (int i = 0; i < 5; i++)
            {
                float cx = 1632f + (i - 2) * 104f - 44f;
                Image back = PlateBar(r, "RarityBack_" + i, cx + 5f, 478f, 78f, 112f, Color.white); back.sprite = Resources.Load<Sprite>("UI/Cards3DV1/pieces/CardBack_Full"); back.preserveAspect = true; back.enabled = back.sprite != null;
                Image frame = PlateBar(r, "RarityFrame_" + i, cx, 470f, 88f, 128f, Color.white); frame.sprite = Resources.Load<Sprite>("UI/Cards3DV1/pieces/Frame_Rarity" + (i + 1) + "_" + RarityFrameNames[i]); frame.preserveAspect = true; frame.enabled = frame.sprite != null;
            }
            _plateTitle = PlateText(r, "DetailTitle", 1400f, 90f, 470f, 64f, 40, PlateGold, true, TextAnchor.MiddleCenter, 24);
            _plateDetailLine = PlateText(r, "DetailLine", 1400f, 364f, 470f, 48f, 26, PlateIvory, false, TextAnchor.MiddleCenter, 22);
            Text feat = PlateText(r, "FeaturedLabel", 1400f, 424f, 470f, 36f, 26, PlateIvory, false, TextAnchor.MiddleCenter); feat.text = StringTable.T("shopplates.featured_rewards", "Featured Rewards");
            Text oddsLabel = PlateText(r, "OddsLabel", 1400f, 598f, 470f, 32f, 24, PlateIvory, false, TextAnchor.MiddleLeft, 20); oddsLabel.text = StringTable.T("shopplates.drop_odds_per_draw", "Drop Odds (per draw)");
            for (int i = 0; i < 7; i++)
            {
                _plateOddsName[i] = PlateText(r, "OddsRarity_" + i, 1404f, 632f + 30f * i, 240f, 30f, 24, PlateIvory, false, TextAnchor.MiddleLeft, 20);
                _plateOddsValue[i] = PlateText(r, "OddsValue_" + i, 1640f, 632f + 30f * i, 230f, 30f, 24, PlateIvory, false, TextAnchor.MiddleRight, 20);
            }
            Text pityTitle = PlateText(r, "PityTitle", 1414f, 864f, 440f, 36f, 26, PlateGold, true, TextAnchor.MiddleLeft, 22); pityTitle.text = StringTable.T("shopplates.pity_system", "Pity System");
            _platePity = PlateText(r, "PityText", 1414f, 902f, 450f, 88f, 22, PlateIvory, false, TextAnchor.UpperLeft, 20);
            foreach (Text pt in r.GetComponentsInChildren<Text>(true))
            {   // R4: fixed sizes (not best fit) for the Card Packs lines: best fit reported 9-11 px for them in the owner view; they are 22 / 20 px design size
                string pn = pt.name;
                int fixedSize = pn.StartsWith("PackDraws_") || pn == "DetailLine" || pn == "OddsLabel" || pn.StartsWith("OddsRarity_") || pn.StartsWith("OddsValue_") ? 22 : pn == "PityTitle" ? 24 : pn == "PityText" ? 20 : 0;
                if (fixedSize > 0) { pt.resizeTextForBestFit = false; pt.fontSize = fixedSize; }
            }
        }

        private GameObject _packShowcase;

        /// <summary>P2665: three example 6- and 7-star cards from the card data (the first by name: two 7-star and one 6-star when they exist) on the card face kit, in the band the Single Sigil panel left empty.</summary>
        private void RefreshPackShowcase(bool show)
        {
            if (_platesRoot == null) return;
            if (_packShowcase == null)
            {
                var root = new GameObject("PackShowcase", typeof(RectTransform)); root.transform.SetParent(_platesRoot, false);
                RectTransform rr = (RectTransform)root.transform; rr.anchorMin = rr.anchorMax = new Vector2(0f, 1f); rr.pivot = new Vector2(0f, 1f); rr.anchoredPosition = new Vector2(1400f, -420f); rr.sizeDelta = new Vector2(470f, 172f);
                Text label = PlateText(root.transform, "ShowcaseLabel", 0f, 0f, 470f, 32f, 24, PlateIvory, false, TextAnchor.MiddleCenter); label.resizeTextForBestFit = false; label.fontSize = 22; label.text = StringTable.T("shopplates.showcase", "Rare pulls you can draw");
                CardDatabase cdb = CardDatabase.Instance;
                var picks = new System.Collections.Generic.List<Card>();
                if (cdb != null)
                {
                    var rare = new System.Collections.Generic.List<Card>(); foreach (Card c in cdb.AllCards) if (c != null && c.Rarity >= 6) rare.Add(c);
                    rare.Sort((a, b) => b.Rarity != a.Rarity ? b.Rarity.CompareTo(a.Rarity) : string.CompareOrdinal(a.Id, b.Id));
                    Card six = rare.Find(c => c.Rarity == 6); var seven = rare.FindAll(c => c.Rarity == 7);
                    if (seven.Count > 0) picks.Add(seven[0]); if (six != null) picks.Add(six); if (seven.Count > 1) picks.Add(seven[1]);
                    foreach (Card c in rare) { if (picks.Count >= 3) break; if (!picks.Contains(c)) picks.Add(c); }
                }
                const float cw = 90f, ch = 128f, gap = 30f; float x0 = (470f - (3f * cw + 2f * gap)) * 0.5f;
                for (int i = 0; i < picks.Count && i < 3; i++)
                {
                    var holder = new GameObject("ShowcaseCard_" + i, typeof(RectTransform)); holder.transform.SetParent(root.transform, false);
                    RectTransform hr = (RectTransform)holder.transform; hr.anchorMin = hr.anchorMax = new Vector2(0f, 1f); hr.pivot = new Vector2(0f, 1f); hr.anchoredPosition = new Vector2(x0 + i * (cw + gap), -42f); hr.sizeDelta = new Vector2(cw, ch);
                    Card cd = picks[i];
                    CardFaceKitV2.Build(hr, new Vector2(cw, ch), new CardFaceSpec { Card = cd, Name = cd.DisplayName, Cost = cd.ResourceCost, Attack = cd.Attack, Health = cd.Health, Art = cdb.GetArt(cd), Style = CardFaceStyle.Grid });
                }
                _packShowcase = root;
            }
            _packShowcase.SetActive(show);
        }

        private void RefreshPlatesPacks()
        {
            if (_platesRoot == null) return;
            ShopItemData sel = null;
            for (int i = 0; i < 4; i++) if (_platePacks[i] != null && _platePacks[i] == selectedItem) sel = selectedItem;
            if (sel == null) { sel = _platePacks[0]; if (sel != null && (selectedItem == null || IsStaminaLadderSku(selectedItem.id))) SelectItemQuiet(sel); }
            for (int i = 0; i < 4; i++)
            {
                ShopItemData it = _platePacks[i];
                bool has = it != null && CollectionPackCatalog.TryGetSku(it.id, out CollectionPackSku sku);
                if (_plateName[i] != null) _plateName[i].text = it != null ? it.title : string.Empty;
                if (has)
                {
                    CollectionPackCatalog.TryGetSku(it.id, out CollectionPackSku s2);
                    _plateDraws[i].text = PlateDrawsLine(s2);
                }
                else if (_plateDraws[i] != null) _plateDraws[i].text = string.Empty;
                if (_platePrice[i] != null)
                {
                    _platePrice[i].text = it != null ? it.gemCost.ToString() : string.Empty;
                    bool affordable = it != null && it.gemCost <= MyriadOfDragons.Purchasing.WalletServices.DisplayedWith(player != null ? player.gems : 0);
                    _platePrice[i].color = affordable ? PlateInk : new Color(0.30f, 0.02f, 0.02f);      // R4: darker maroon for contrast on the gold plate
                }
                if (_plateRing[i] != null) _plateRing[i].gameObject.SetActive(it != null && it == sel);
            }
            if (sel != null && CollectionPackCatalog.TryGetSku(sel.id, out CollectionPackSku ssku))
            {
                int idx = System.Array.IndexOf(_platePacks, sel);
                bool singleDraw = ssku.TotalDrawCount == 1;
                for (int i = 0; i < 5; i++)
                {
                    Transform back = _platesRoot.Find("RarityBack_" + i), frame = _platesRoot.Find("RarityFrame_" + i);
                    if (back != null) back.gameObject.SetActive(!singleDraw);
                    if (frame != null) frame.gameObject.SetActive(!singleDraw);
                }
                Transform featuredLabel = _platesRoot.Find("FeaturedLabel");
                if (featuredLabel != null) featuredLabel.gameObject.SetActive(!singleDraw);
                RefreshPackShowcase(singleDraw);      // P2665: a single draw has no featured rewards: its empty band shows three 6- and 7-star cards you can draw
                _plateTitle.text = sel.title;
                _plateDetailLine.text = PlateDrawsLine(ssku);
                if (_plateDetailBody != null) { _plateDetailBody.sprite = Resources.Load<Sprite>(PlatesRoot + PlateBodyPiece[Mathf.Clamp(idx, 0, 3)]); _plateDetailBody.enabled = _plateDetailBody.sprite != null; }
                PackDrawKind kind = ssku.NormalDrawCount > 0 ? PackDrawKind.Normal : PackDrawKind.High;
                for (int rar = 1; rar <= PackOddsCopy.RarityCount && rar <= 7; rar++)
                {
                    _plateOddsName[rar - 1].text = PackOddsCopy.RarityLabel(rar);
                    _plateOddsValue[rar - 1].text = PackOddsCopy.FormatChance(CollectionPackReceiptService.RarityChanceBasisPoints(kind, rar));
                }
                _platePity.text = PackOddsCopy.PityLine(ssku);
            }
        }

        /// <summary>UX77 line under a pack: "5 draws incl. 1 High, 2-star floor".</summary>
        /// <summary>R4: the Featured plates are narrow: draws and High count only (the floor is on the Card Packs tab and in the odds sheet), so nothing is cut.</summary>
        private static string PlateDrawsShort(CollectionPackSku sku)
        {
            int total = sku.NormalDrawCount + sku.HighDrawCount;      // P2653: a short form that fits the cache pill on ONE line ("20 draws · 4 High"); the long "incl." wording is on the detail and Card Packs lines
            if (total == 1) return StringTable.T("shopplates.one_draw", "1 draw");
            return sku.HighDrawCount > 0 ? StringTable.F("shopplates.draws_high_short", "{0} draws · {1} High", total, sku.HighDrawCount) : StringTable.F("shopplates.draws", "{0} draws", total);
        }

        private static string PlateDrawsLine(CollectionPackSku sku)
        {
            int total = sku.NormalDrawCount + sku.HighDrawCount;
            string draws = total == 1 ? StringTable.T("shopplates.one_draw", "1 draw") : sku.HighDrawCount > 0 ? StringTable.F("shopplates.draws_incl_high", "{0} draws incl. {1} High", total, sku.HighDrawCount) : StringTable.F("shopplates.draws", "{0} draws", total);
            return sku.FloorMinRarity > 0 && sku.NormalDrawCount + sku.HighDrawCount > 1 ? draws + ", " + StringTable.F("shopplates.star_floor", "{0}-star floor", sku.FloorMinRarity) : draws;
        }

        private void SelectItemQuiet(ShopItemData item) { selectedItem = item; }

        /// <summary>The shared Back wearing the Chrome3DV1 Back_Normal control.</summary>
        private static void SkinBackShop(Button back)
        {
            if (back == null) return;
            Sprite plate = Resources.Load<Sprite>("UI/Chrome3DV1/pieces/Back_Normal");
            Image img = back.GetComponent<Image>();
            if (img == null || plate == null) return;
            img.sprite = plate; img.type = Image.Type.Simple; img.preserveAspect = false; img.color = Color.white;
            RectTransform rt = (RectTransform)back.transform;
            rt.sizeDelta = new Vector2(160f, 96f);      // CR-603: the shared Back size
            Transform icon = back.transform.Find("Icon");
            if (icon != null) icon.gameObject.SetActive(false);
            Transform label = back.transform.Find("Text");
            if (label != null)
            {
                RectTransform lr = (RectTransform)label;
                lr.anchorMin = new Vector2(0.30f, 0.12f); lr.anchorMax = new Vector2(0.90f, 0.88f); lr.offsetMin = lr.offsetMax = Vector2.zero;
                Text t = label.GetComponent<Text>();
                if (t != null) { t.enabled = true; t.color = new Color(1f, 0.9f, 0.62f); t.text = StringTable.T("common.back", "BACK"); t.alignment = TextAnchor.MiddleCenter; t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = 24; }
            }
        }
    }
}
