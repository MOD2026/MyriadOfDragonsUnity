using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.UI
{
    /// <summary>GUI-6: the FEATURED tab on the Shop4DV1 FeaturedCaches clean plate (three chest cards, the detail panel) with live widgets: the cache name, a draws line and the gem price in each card's empty slots, a live selection
    /// ring, and in the detail panel the selected cache's body over the plate's baked art, its name, three facts from the pack data and the BUY price pill. The three caches are the pack items after Single Sigil. Prices are the frozen
    /// item costs; BUY is the existing AttemptPurchase. Rects are 1920x1080 px, top-left origin.</summary>
    public partial class ShopPresenter
    {
        private static readonly float[] FeatCardX = { 62f, 490f, 905f }, FeatCardW = { 412f, 400f, 407f };
        private static readonly float[] FeatNameX = { 97f, 524f, 942f }, FeatNameW = { 340f, 334f, 335f };
        private static readonly float[] FeatSmallX = { 168f, 594f, 1010f }, FeatSmallW = { 198f, 196f, 198f };
        private static readonly float[] FeatPillX = { 107f, 537f, 952f }, FeatPillW = { 319f, 310f, 316f };
        private RectTransform _platesFeatRoot;
        private readonly ShopItemData[] _featItems = new ShopItemData[3];
        private readonly Text[] _featName = new Text[3], _featDraws = new Text[3], _featPrice = new Text[3];
        private readonly Image[] _featRing = new Image[3];
        private Image _featBody;
        private Text _featTitle, _featSmall, _featBuy;
        private readonly Text[] _featFact = new Text[3];

        private void SetPlatesFeaturedVisible(bool visible)
        {
            if (visible && _platesFeatRoot == null && _shopV2Layer != null && shopItems != null) BuildPlatesFeatured();
            if (_platesFeatRoot != null) _platesFeatRoot.gameObject.SetActive(visible);
            if (visible) RefreshPlatesFeatured();
        }

        private void BuildPlatesFeatured()
        {
            int n = 0, skipped = 0;
            for (int i = 0; i < 3; i++) _featItems[i] = null;
            foreach (ShopItemData item in shopItems)
            {
                if (item == null || item.hideFromShopGrid || IsStaminaLadderSku(item.id)) continue;
                if (skipped < 1) { skipped++; continue; }      // Single Sigil is a CARD PACKS item only
                if (n < 3) _featItems[n++] = item;
            }
            GameObject rootGo = new GameObject("ShopFeaturedPlate", typeof(RectTransform));
            rootGo.transform.SetParent(_shopV2Layer, false);
            Transform shelfBackdrop = _shopV2Layer.Find("Backdrop");
            rootGo.transform.SetSiblingIndex(shelfBackdrop != null ? shelfBackdrop.GetSiblingIndex() + 1 : 0);
            _platesFeatRoot = (RectTransform)rootGo.transform;
            UISharedFoundation.StretchFull(_platesFeatRoot);
            Transform r = _platesFeatRoot;

            GameObject plateGo = new GameObject("Plate", typeof(RectTransform), typeof(Image)); plateGo.transform.SetParent(r, false);
            UISharedFoundation.StretchFull((RectTransform)plateGo.transform);
            Image plate = plateGo.GetComponent<Image>(); plate.sprite = Resources.Load<Sprite>(PlatesRoot + "FeaturedCaches_CleanPlate_1920x1080"); plate.preserveAspect = false; plate.raycastTarget = false; plate.enabled = plate.sprite != null;

            for (int i = 0; i < 3; i++)
            {
                int k = i;
                _featName[i] = PlateText(r, "CacheName_" + i, FeatNameX[i], 560f, FeatNameW[i], 46f, 30, PlateGold, true, TextAnchor.MiddleCenter);
                _featDraws[i] = PlateText(r, "CacheDraws_" + i, FeatSmallX[i], 734f, FeatSmallW[i], 44f, 20, PlateIvory, false, TextAnchor.MiddleCenter, 13);
                Image gem = PlateBar(r, "CacheGem_" + i, FeatPillX[i] + FeatPillW[i] * 0.5f - 62f, 802f, 36f, 36f, Color.white);
                gem.sprite = CurrencyIcons.Get(CurrencyKind.Gems, 64f); gem.preserveAspect = true; gem.enabled = gem.sprite != null;
                _featPrice[i] = PlateText(r, "CachePrice_" + i, FeatPillX[i] + FeatPillW[i] * 0.5f - 22f, 796f, 150f, 48f, 32, PlateInk, true, TextAnchor.MiddleLeft);
                PlateHit(r, "CacheCardHit_" + i, FeatCardX[i], 300f, FeatCardW[i], 480f, () => { if (_featItems[k] != null) SelectItem(_featItems[k]); });
                PlateHit(r, "CacheBuyHit_" + i, FeatPillX[i], 790f, FeatPillW[i], 60f, () => { ShopItemData it = _featItems[k]; if (it == null) return; if (selectedItem == it) AttemptPurchase(it); else SelectItem(it); });
                Image ring = PlateBar(r, "SelectRing_" + i, FeatCardX[i] - 4f, 512f, FeatCardW[i] + 8f, 368f, Color.clear);
                FrameBars(ring.transform, FeatCardW[i] + 8f, 368f, 5f, new Color(1f, 0.82f, 0.30f, 1f));
                _featRing[i] = ring; ring.gameObject.SetActive(false);
            }

            // detail: the selected cache's body over the plate's baked art (window x 1352-1900, y 100-392)
            GameObject win = new GameObject("DetailArtWindow", typeof(RectTransform), typeof(RectMask2D)); win.transform.SetParent(r, false);
            RectTransform wr = (RectTransform)win.transform; wr.anchorMin = wr.anchorMax = new Vector2(0f, 1f); wr.pivot = new Vector2(0f, 1f); wr.anchoredPosition = new Vector2(1354f, -102f); wr.sizeDelta = new Vector2(544f, 288f);
            GameObject bodyGo = new GameObject("CacheBody", typeof(RectTransform), typeof(Image)); bodyGo.transform.SetParent(win.transform, false);
            RectTransform br = (RectTransform)bodyGo.transform; br.anchorMin = br.anchorMax = new Vector2(0f, 1f); br.pivot = new Vector2(0f, 1f); br.sizeDelta = new Vector2(544f, 544f * 805f / 390f); br.anchoredPosition = new Vector2(0f, 0.10f * br.sizeDelta.y);
            _featBody = bodyGo.GetComponent<Image>(); _featBody.preserveAspect = false; _featBody.raycastTarget = false;

            _featTitle = PlateText(r, "DetailName", 1400f, 396f, 460f, 54f, 34, PlateGold, true, TextAnchor.MiddleCenter);
            for (int i = 0; i < 3; i++) _featFact[i] = PlateText(r, "DetailFact_" + i, 1416f, 642f + 40f * i, 456f, 38f, 22, PlateIvory, false, TextAnchor.MiddleLeft, 16);
            _featSmall = PlateText(r, "DetailSmall", 1492f, 788f, 270f, 46f, 22, PlateIvory, false, TextAnchor.MiddleCenter, 13);
            Image buyGem = PlateBar(r, "DetailBuyGem", 1560f, 868f, 42f, 42f, Color.white); buyGem.sprite = CurrencyIcons.Get(CurrencyKind.Gems, 64f); buyGem.preserveAspect = true; buyGem.enabled = buyGem.sprite != null;
            _featBuy = PlateText(r, "DetailBuy", 1610f, 856f, 230f, 66f, 36, PlateInk, true, TextAnchor.MiddleLeft);
            PlateHit(r, "DetailBuyHit", 1396f, 850f, 462f, 78f, () => { if (selectedItem != null && System.Array.IndexOf(_featItems, selectedItem) >= 0) AttemptPurchase(selectedItem); });
        }

        private void RefreshPlatesFeatured()
        {
            if (_platesFeatRoot == null) return;
            ShopItemData sel = null;
            for (int i = 0; i < 3; i++) if (_featItems[i] != null && _featItems[i] == selectedItem) sel = selectedItem;
            if (sel == null) { sel = _featItems[0]; if (sel != null) selectedItem = sel; }
            for (int i = 0; i < 3; i++)
            {
                ShopItemData it = _featItems[i];
                bool has = it != null && CollectionPackCatalog.TryGetSku(it.id, out CollectionPackSku sku);
                _featName[i].text = it != null ? it.title : string.Empty;
                if (has) { CollectionPackCatalog.TryGetSku(it.id, out CollectionPackSku s2); _featDraws[i].text = PlateDrawsShort(s2); } else _featDraws[i].text = string.Empty;
                _featPrice[i].text = it != null ? it.gemCost.ToString() : string.Empty;
                bool affordable = it != null && it.gemCost <= MyriadOfDragons.Purchasing.WalletServices.DisplayedWith(player != null ? player.gems : 0);
                _featPrice[i].color = affordable ? PlateInk : new Color(0.55f, 0.08f, 0.08f);
                if (_featRing[i] != null) _featRing[i].gameObject.SetActive(it != null && it == sel);
            }
            if (sel != null && CollectionPackCatalog.TryGetSku(sel.id, out CollectionPackSku ssku))
            {
                int idx = System.Array.IndexOf(_featItems, sel);
                _featTitle.text = sel.title;
                _featSmall.text = PlateDrawsShort(ssku);
                if (_featBody != null) { _featBody.sprite = Resources.Load<Sprite>(PlatesRoot + PlateBodyPiece[Mathf.Clamp(idx + 1, 0, 3)]); _featBody.enabled = _featBody.sprite != null; }
                CollectionPackOdds.EffectiveOdds eo = CollectionPackOdds.EffectiveChances(ssku);
                _featFact[0].text = PackOddsCopy.DrawsLine(ssku);
                _featFact[1].text = StringTable.F("shopplates.feat_effective", "5 star or better: {0} per purchase", PackOddsCopy.Pct(eo.AtLeast5Star));      // R4: the long sentence ran past the panel edge (it stays in the odds sheet)
                _featFact[2].text = ssku.HighDrawCount <= 0 ? PackOddsCopy.PityLine(ssku) : StringTable.F("shopplates.feat_pity", "Pity: 5 star or better within {0} premium draws", MyriadOfDragons.Save.CollectionSchemaRules.HighPityMissesFor5StarPlus);
                _featBuy.text = sel.gemCost.ToString();
            }
        }
    }
}
