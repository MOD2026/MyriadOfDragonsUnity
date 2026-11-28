using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.UI
{
    /// <summary>GUI-6: the SUPPLIES tab on the Shop4DV1 v2 plate (Supplies_CleanPlate_1920x1080_v2: the empty row panel, the permit art with its count box, the empty parchment) with live widgets on top. The four REAL refill rows
    /// (the stamina ladder items, frozen prices) are laid out with the SupplyRow pieces: the tier the ladder allows now = SupplyRow_Normal, the others = SupplyRow_Locked, the tapped one = SupplyRow_Selected. Tapping a row selects
    /// it; tapping the price of the selected row buys it through the existing AttemptPurchase. The real Evolution Permit section (count, pips, claim) is placed in the plate's permit box by LayoutShopV2Detail. The tab strip and the
    /// wallet values are drawn on the plate's own baked frames. Rects are 1920x1080 px, top-left origin.</summary>
    public partial class ShopPresenter
    {
        private const float SupRowX = 378f, SupRowW = 672f, SupRowH = 92f, SupRowTop = 282f, SupRowPitch = 100f;      // P2601: 4 stamina rows + 3 Gem offers
        private const int SupRows = 7;
        private int _supOfferSel = -1;
        private RectTransform _platesSupRoot;
        private readonly ShopItemData[] _supItems = new ShopItemData[4];
        private readonly Image[] _supRow = new Image[SupRows], _supGem = new Image[SupRows], _supIcon = new Image[SupRows];
        private readonly Text[] _supName = new Text[SupRows], _supAmount = new Text[SupRows], _supLine = new Text[SupRows], _supPrice = new Text[SupRows];

        private void SetPlatesSuppliesVisible(bool visible)
        {
            if (visible && _platesSupRoot == null && _shopV2Layer != null && shopItems != null) BuildPlatesSupplies();
            if (_platesSupRoot != null) _platesSupRoot.gameObject.SetActive(visible);
            if (visible && canvasObj != null && shopItems != null)
            {
                Transform grid = canvasObj.transform.Find("ShopGrid");
                if (grid != null) foreach (ShopItemData it in shopItems) if (it != null && IsStaminaLadderSku(it.id)) { Transform card = grid.Find("ShopCard_" + it.id); if (card != null) foreach (Text lt in card.GetComponentsInChildren<Text>(true)) lt.enabled = false; }
            }
            if (visible) RefreshPlatesSupplies();
        }

        /// <summary>Puts the wallet values (Gold, Gems, Stamina, Materials) of the V2 layer onto the baked pill frames of the open plate. Packs bakes four empty frames and Featured three (no Materials pill there, so that value hides);
        /// all three get canonical runtime currency icons. Supplies' obsolete baked icons are covered by runtime wells.</summary>
        private void AlignWalletToPlate(int tab)
        {
            if (_shopV2Layer == null) return;
            for (int hi = 0; hi < 4; hi++)
            {   // the shared MetagameWalletStrip shows the wallet; the plates' own values / icons stay hidden
                Text[] hv = { _v2GoldValue, _v2GemValue, _v2StaminaValue, _v2MaterialsValue };
                if (hv[hi] != null) hv[hi].gameObject.SetActive(false);
                if (_v2WalletIcon[hi] != null) _v2WalletIcon[hi].gameObject.SetActive(false);
                if (_v2WalletIconBacking[hi] != null) _v2WalletIconBacking[hi].gameObject.SetActive(false);
            }
        }

        private void BuildPlatesSupplies()
        {
            int n = 0;
            for (int i = 0; i < 4; i++) _supItems[i] = null;
            List<ShopItemData> ladder = new List<ShopItemData>();
            foreach (ShopItemData item in shopItems) if (item != null && !item.hideFromShopGrid && IsStaminaLadderSku(item.id)) ladder.Add(item);
            ladder.Sort((a, b) => a.gemCost.CompareTo(b.gemCost));
            foreach (ShopItemData item in ladder) if (n < 4) _supItems[n++] = item;

            GameObject rootGo = new GameObject("ShopSuppliesPlate", typeof(RectTransform));
            rootGo.transform.SetParent(_shopV2Layer, false);
            Transform shelfBackdrop = _shopV2Layer.Find("Backdrop");
            rootGo.transform.SetSiblingIndex(shelfBackdrop != null ? shelfBackdrop.GetSiblingIndex() + 1 : 0);
            _platesSupRoot = (RectTransform)rootGo.transform;
            UISharedFoundation.StretchFull(_platesSupRoot);
            Transform r = _platesSupRoot;

            GameObject plateGo = new GameObject("Plate", typeof(RectTransform), typeof(Image)); plateGo.transform.SetParent(r, false);
            UISharedFoundation.StretchFull((RectTransform)plateGo.transform);
            Image plate = plateGo.GetComponent<Image>(); plate.sprite = Resources.Load<Sprite>(PlatesRoot + "Supplies_CleanPlate_1920x1080_v2"); plate.preserveAspect = false; plate.raycastTarget = false; plate.enabled = plate.sprite != null;

            // the plate's own tab slots (the third, SUPPLIES, is baked as selected): labels + hit areas
            string[] tabText = { StringTable.T("shoppresenter_kit.featured", "FEATURED"), StringTable.T("shoppresenter_kit.card_packs", "CARD PACKS"), StringTable.T("shoppresenter_kit.supplies", "SUPPLIES") };
            float[] tabX = { 372f, 722f, 1128f }, tabW = { 342f, 394f, 370f };
            for (int i = 0; i < 3; i++)
            {
                int ti = i;
                Text lbl = PlateText(r, "TabLabel_" + i, tabX[i], 168f, tabW[i], 58f, 30, i == 2 ? PlateGold : new Color(1f, 0.86f, 0.45f), true, TextAnchor.MiddleCenter); lbl.text = tabText[i];
                if (i < 2) PlateHit(r, "TabHit_" + i, tabX[i], 160f, tabW[i], 74f, () => SetTab(ti));
            }
            {   // P2665: the Supplies plate bakes only three tab slots: GEMS is drawn on the kit tab art beside them so every shop page shows all four tabs
                Image gemsTab = PlateBar(r, "TabPlate_Gems", 1514f, 162f, 336f, 70f, Color.white);
                Sprite gemsArt = DeckShellKit.TabSlotSprite(false); if (gemsArt != null) { gemsTab.sprite = gemsArt; gemsTab.type = Image.Type.Sliced; } else gemsTab.color = new Color(0.04f, 0.035f, 0.06f, 0.88f);
                Text gemsLbl = PlateText(r, "TabLabel_Gems", 1514f, 168f, 336f, 58f, 30, new Color(1f, 0.86f, 0.45f), true, TextAnchor.MiddleCenter); gemsLbl.text = StringTable.T("shoppresenter_kit.gems", "GEMS");
                PlateHit(r, "TabHit_Gems", 1514f, 160f, 336f, 74f, () => OpenGemsOverlay());
            }

            for (int i = 0; i < SupRows; i++)
            {
                int k = i;
                float y = SupRowTop + i * SupRowPitch;
                _supRow[i] = PlateBar(r, "SupplyRow_" + i, SupRowX, y, SupRowW, SupRowH, Color.white);
                _supRow[i].preserveAspect = false;
                _supIcon[i] = PlateBar(r, "SupplyIcon_" + i, SupRowX + 28f, y + 14f, 92f, SupRowH - 28f, Color.white);
                _supIcon[i].sprite = CurrencyIcons.Get(i < 4 ? CurrencyKind.Stamina : CurrencyKind.Materials, 128f); _supIcon[i].preserveAspect = true; _supIcon[i].enabled = _supIcon[i].sprite != null;
                _supName[i] = PlateText(r, "SupplyName_" + i, SupRowX + 0.235f * SupRowW, y + 7f, 0.5f * SupRowW, 32f, 20, PlateInk, true, TextAnchor.MiddleLeft, 15);
                _supAmount[i] = PlateText(r, "SupplyAmount_" + i, SupRowX + 0.235f * SupRowW, y + 33f, 0.5f * SupRowW, 28f, 18, PlateInk, false, TextAnchor.MiddleLeft, 15);
                _supLine[i] = PlateText(r, "SupplyLine_" + i, SupRowX + 0.235f * SupRowW, y + 58f, 0.5f * SupRowW + 40f, 26f, 15, new Color(0.16f, 0.11f, 0.06f), false, TextAnchor.UpperLeft, 14);
                foreach (Text lt in new[] { _supName[i], _supAmount[i], _supLine[i] }) { var lsh = UISharedFoundation.PlainShadow(lt.gameObject, false); if (lsh != null) lsh.enabled = false; }      // P2665: no black shadow on the light plates
                float px = SupRowX + 0.753f * SupRowW, pw = 0.21f * SupRowW, py = y + 0.24f * SupRowH, ph = 0.52f * SupRowH;
                _supGem[i] = PlateBar(r, "SupplyGem_" + i, px + 8f, py + (ph - 28f) * 0.5f, 28f, 28f, Color.white);
                _supGem[i].sprite = CurrencyIcons.Get(CurrencyKind.Gems, 64f); _supGem[i].preserveAspect = true; _supGem[i].enabled = _supGem[i].sprite != null;
                _supPrice[i] = PlateText(r, "SupplyPrice_" + i, px + 40f, py, pw - 48f, ph, 26, Color.white, true, TextAnchor.MiddleCenter);
                if (i < 4)
                {
                    PlateHit(r, "SupplyRowHit_" + i, SupRowX, y, SupRowW, SupRowH, () => { _supOfferSel = -1; if (_supItems[k] != null) SelectItem(_supItems[k]); });
                    PlateHit(r, "SupplyBuyHit_" + i, px, py, pw, ph, () => { ShopItemData it = _supItems[k]; if (it == null) return; _supOfferSel = -1; if (selectedItem == it) AttemptPurchase(it); else SelectItem(it); });
                }
                else
                {
                    PlateHit(r, "SupplyRowHit_" + i, SupRowX, y, SupRowW, SupRowH, () => { _supOfferSel = k - 4; RefreshPlatesSupplies(); });
                    PlateHit(r, "SupplyBuyHit_" + i, px, py, pw, ph, () => { if (_supOfferSel != k - 4) { _supOfferSel = k - 4; RefreshPlatesSupplies(); } else BuySupplyOffer(ShopSupplyOffers.All[k - 4]); });
                }
            }

            // the parchment: the permit's copy (static); the live count, pips and claim stand in the permit box
            Text infoTitle = PlateText(r, "InfoTitle", 1508f, 290f, 360f, 44f, 28, PlateInk, true, TextAnchor.MiddleCenter); infoTitle.text = StringTable.T("shoppresenter.evolution_permit", "EVOLUTION PERMIT");
            Text infoPurpose = PlateText(r, "InfoPurpose", 1512f, 336f, 352f, 54f, 22, new Color(0.45f, 0.22f, 0.05f), true, TextAnchor.UpperCenter, 18); infoPurpose.text = StringTable.T("shopplates.permit_purpose", "Needed to evolve a card past its level cap");      // P2665: what it is for, in one line
            { var psh = UISharedFoundation.PlainShadow(infoPurpose.gameObject, false); if (psh != null) psh.enabled = false; }
            Text infoBody = PlateText(r, "InfoBody", 1512f, 396f, 352f, 280f, 22, PlateInk, false, TextAnchor.UpperLeft);
            infoBody.text = StringTable.T("shopplates.permit_body", "An official permit issued by the Royal Council, used to perform Hero Evolution.\n\nEvolution allows a hero to break beyond their current limits, increasing their max level and unlocking new potential.");
            infoBody.text = infoBody.text.Replace("\\n", "\n");
            Text howTitle = PlateText(r, "InfoHow", 1512f, 690f, 352f, 36f, 24, PlateInk, true, TextAnchor.MiddleLeft); howTitle.text = StringTable.T("shopplates.how_to_obtain", "How to Obtain");
            Text howBody = PlateText(r, "InfoHowBody", 1512f, 732f, 352f, 160f, 22, PlateInk, false, TextAnchor.UpperLeft);
            howBody.text = StringTable.F("shopplates.permit_how3", "Claim up to {0} Evolution Permits each week. Hold up to {1}. Claims pause while you are at the cap.\n\nAlso available in special events and limited offers.", MyriadOfDragons.Save.CollectionSchemaRules.AscensionPermitsPerTrustedWeek, MyriadOfDragons.Save.CollectionSchemaRules.AscensionPermitHoardCap);      // CR-565: the weekly claim is 4 and the hoard cap 8 (the old copy said "up to 8 per week")
            howBody.text = howBody.text.Replace("\\n", "\n");
        }

        private void RefreshPlatesSupplies()
        {
            if (_platesSupRoot == null) return;
            bool hasNext = player != null && ShopStaminaCatalog.TryGetNextGemCost(player, ShopStaminaCatalog.NowUtcTicks(), out int nextCost, out _);
            int next = 0; if (hasNext) ShopStaminaCatalog.TryGetNextGemCost(player, ShopStaminaCatalog.NowUtcTicks(), out next, out _);
            for (int i = 0; i < 4; i++)
            {
                ShopItemData it = _supItems[i];
                bool has = it != null;
                bool locked = has && !(hasNext && it.gemCost == next);
                bool selected = has && it == selectedItem && !locked;
                string piece = selected ? "SupplyRow_Selected" : "SupplyRow_Normal";      // P2665: ONE row style for every row (locked / capped rows only dim a little)
                if (_supRow[i] != null) { _supRow[i].sprite = Resources.Load<Sprite>(PlatesRoot + piece); _supRow[i].enabled = has && _supRow[i].sprite != null; _supRow[i].color = locked ? new Color(0.82f, 0.82f, 0.82f, 1f) : Color.white; }
                Color ink = locked ? new Color(0.22f, 0.19f, 0.16f) : PlateInk;      // darker than before: the greyed locked plate made the 0.40 grey text unreadable
                if (_supName[i] != null) { _supName[i].text = has ? StringTable.F("shopplates.refill_n", "STAMINA REFILL {0}", i + 1) : string.Empty; _supName[i].color = ink; }
                if (_supAmount[i] != null) { _supAmount[i].text = has ? StringTable.F("shopplates.plus_stamina", "+{0} Stamina", ShopStaminaCatalog.StaminaGrantPerPotion) : string.Empty; _supAmount[i].color = ink; }
                if (_supLine[i] != null) { _supLine[i].text = has ? StringTable.F("shopplates.refill_ladder", "Next tier only. Max {0} / 24 h.", ShopStaminaCatalog.MaxPurchasesPerRollingDay) : string.Empty; _supLine[i].color = locked ? new Color(0.12f, 0.09f, 0.06f) : new Color(0.16f, 0.11f, 0.06f); }
                if (_supPrice[i] != null) _supPrice[i].text = has ? it.gemCost.ToString() : string.Empty;
                if (_supGem[i] != null) _supGem[i].enabled = has && _supGem[i].sprite != null;
            }
            long now = ShopStaminaCatalog.NowUtcTicks();
            for (int o = 0; o < ShopSupplyOffers.All.Length; o++)
            {
                int i = 4 + o; SupplyOffer offer = ShopSupplyOffers.All[o];
                SupplyBuyStatus st = player != null ? ShopSupplyOffers.Check(player, offer, now) : SupplyBuyStatus.UnknownOffer;
                bool blocked = st == SupplyBuyStatus.CapReached || st == SupplyBuyStatus.NoConstruction;
                bool selected = _supOfferSel == o && !blocked;
                string piece = selected ? "SupplyRow_Selected" : "SupplyRow_Normal";
                if (_supRow[i] != null) { _supRow[i].sprite = Resources.Load<Sprite>(PlatesRoot + piece); _supRow[i].enabled = _supRow[i].sprite != null; _supRow[i].color = blocked ? new Color(0.82f, 0.82f, 0.82f, 1f) : Color.white; }
                Color ink = blocked ? new Color(0.22f, 0.19f, 0.16f) : PlateInk;
                int left = ShopSupplyOffers.Remaining(offer, now);
                string window = offer.Window == SupplyWindow.UtcDay ? StringTable.T("shopplates.per_day", "day") : StringTable.T("shopplates.per_week", "week");
                string amount = offer.Kind == SupplyOfferKind.Materials ? StringTable.F("shopplates.offer_" + offer.Key + ".effect", "+{0} Materials", offer.Materials.ToString("N0")) : StringTable.F("shopplates.offer_" + offer.Key + ".effect", "-{0} h construction time", offer.HoursRemoved);
                string line = st == SupplyBuyStatus.NoConstruction ? StringTable.T("shopplates.no_construction", "No construction is running")
                    : st == SupplyBuyStatus.CapReached ? StringTable.F("shopplates.cap_reached", "Limit reached. Resets {0}.", offer.Window == SupplyWindow.UtcDay ? StringTable.T("shopplates.resets_daily", "daily") : StringTable.T("shopplates.resets_weekly", "weekly"))
                    : StringTable.F("shopplates.cap_left", "{0} left this UTC {1} (limit {2})", left, window, offer.Cap);
                if (_supName[i] != null) { _supName[i].text = OfferName(offer); _supName[i].color = ink; }
                if (_supAmount[i] != null) { _supAmount[i].text = amount; _supAmount[i].color = ink; }
                if (_supLine[i] != null) { _supLine[i].text = line; _supLine[i].color = blocked ? new Color(0.12f, 0.09f, 0.06f) : new Color(0.16f, 0.11f, 0.06f); }
                if (_supPrice[i] != null) _supPrice[i].text = offer.GemCost.ToString();
                if (_supGem[i] != null) _supGem[i].enabled = _supGem[i].sprite != null;
            }
        }

        private static string OfferName(SupplyOffer offer) => StringTable.T("shopplates.offer_" + offer.Key + ".name", offer.Title);

        private void BuySupplyOffer(SupplyOffer offer)
        {
            if (player == null || offer == null) return;
            SupplyBuyStatus st = ShopSupplyOffers.TryBuy(player, offer, ShopStaminaCatalog.NowUtcTicks());
            if (st == SupplyBuyStatus.Bought) { SaveSystem.Save(player); SetShopStatus(StringTable.F("shopplates.offer_bought", "{0} purchased.", OfferName(offer))); }
            else SetShopStatus(st == SupplyBuyStatus.NotEnoughGems ? StringTable.F("shopplates.offer_no_gems", "Not enough Gems for {0}.", OfferName(offer))
                : st == SupplyBuyStatus.NoConstruction ? StringTable.T("shopplates.no_construction", "No construction is running")
                : StringTable.F("shopplates.offer_cap", "{0}: limit reached for this window.", OfferName(offer)));
            if (_shopWalletStrip != null) _shopWalletStrip.Refresh();
            RefreshPlatesSupplies();
        }
    }
}
