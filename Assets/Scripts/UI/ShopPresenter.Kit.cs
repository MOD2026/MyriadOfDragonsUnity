using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.Save;
using System.Collections.Generic;

namespace MyriadOfDragons.UI
{
    /// <summary>GUI-6: the Shop shell around the Shop4DV1 plate views (ShopPresenter.Plates / PlatesSupplies / PlatesFeatured): one plain backdrop under the plates, the live tab labels, the wallet values on the plates' baked pill
    /// frames, the pack popup, the odds sheet, the Gems overlay and the permit placement. The old pack shelf, banners, plaques, supply rows, the ShopKit layer and the Shop3DV1 detail column were removed in this pass.</summary>
    public partial class ShopPresenter
    {
        private Transform _shopV2Layer;
        private static readonly Rect ShopV2DescBox = Rect.MinMaxRect(1440f, 552f, 1820f, 612f);
        private static readonly Rect ShopV2FootnoteBox = Rect.MinMaxRect(1440f, 616f, 1820f, 672f);

        private Transform _shopTabsRoot;
        private readonly List<Text> _plateTabLabels = new List<Text>();
        private readonly List<Image> _plateTabBars = new List<Image>();
        private readonly List<Image> _plateTabPlates = new List<Image>();      // CR-1688 item 6
        private Text _v2GoldValue, _v2GemValue, _v2StaminaValue, _v2MaterialsValue;
        private MetagameWalletStrip _shopWalletStrip;
        private readonly Image[] _v2WalletIcon = new Image[4];
        private readonly Image[] _v2WalletIconBacking = new Image[4];

        /// <summary>The pack body (Shop4DV1) that stands for a pack SKU, in pack order Single Sigil, Scout, Warband, Legion; null for any other item.</summary>
        private static Sprite PackBodyArt(ShopItemData item)
        {
            if (item == null || string.IsNullOrEmpty(item.id)) return null;
            string id = item.id;
            string piece = id.Contains("single") ? "PackBody_Blue" : id.Contains("scout") ? "PackBody_Green" : id.Contains("warband") ? "PackBody_Red" : id.Contains("legion") ? "PackBody_White" : null;
            return piece == null ? null : Resources.Load<Sprite>(PlatesRoot + piece);
        }

        /// <summary>Builds the plate layer root: one plain backdrop (the plates are opaque full-screen pictures), the live tabs and the wallet values. The plate views insert themselves above the backdrop and below these.</summary>
        private void BuildShopV2Visuals()
        {
            GameObject root = new GameObject("ShopPlateLayer", typeof(RectTransform));
            root.transform.SetParent(canvasObj.transform, false);
            UISharedFoundation.StretchFull((RectTransform)root.transform);
            _shopV2Layer = root.transform;
            Transform legacyBg = canvasObj.transform.Find("Background");
            root.transform.SetSiblingIndex(legacyBg != null ? legacyBg.GetSiblingIndex() + 1 : 0);

            GameObject backGo = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
            backGo.transform.SetParent(_shopV2Layer, false);
            UISharedFoundation.StretchFull((RectTransform)backGo.transform);
            Image back = backGo.GetComponent<Image>(); back.color = new Color(0.04f, 0.035f, 0.05f, 1f); back.raycastTarget = false;

            // live tabs: label + gold bar + tap area, left of the plates' wallet pills (the Supplies plate bakes its own tab slots, so these are hidden there)
            GameObject tabsGo = new GameObject("ShopTabs", typeof(RectTransform));
            tabsGo.transform.SetParent(_shopV2Layer, false);
            UISharedFoundation.StretchFull((RectTransform)tabsGo.transform);
            _shopTabsRoot = tabsGo.transform;
            bool gemsTab = true;      // P2370: the closed beta shows a preview-only Gems area even while store_iap is OFF
            string[] tabs = gemsTab
                ? new[] { StringTable.T("shoppresenter_kit.featured", "FEATURED"), StringTable.T("shoppresenter_kit.card_packs", "CARD PACKS"), StringTable.T("shoppresenter_kit.supplies", "SUPPLIES"), StringTable.T("shoppresenter_kit.gems", "GEMS") }
                : new[] { StringTable.T("shoppresenter_kit.featured", "FEATURED"), StringTable.T("shoppresenter_kit.card_packs", "CARD PACKS"), StringTable.T("shoppresenter_kit.supplies", "SUPPLIES") };
            _plateTabLabels.Clear(); _plateTabBars.Clear(); _plateTabPlates.Clear();
            for (int i = 0; i < tabs.Length; i++)
            {
                int tabIndex = i;
                float x = 296f + i * 188f;      // CR-1498: pitch 188 (was 200): the four tabs end at x 1040, clear of the shared wallet strip that starts at about 1078
                // a dark plate with a thin gold rim under each tab label: the plates' bright backdrop made the bare text low contrast and blurry
                Image tabPlate = PlateBar(_shopTabsRoot, "TabPlate_" + i, x + 2f, 52f, 178f, 68f, new Color(0.04f, 0.035f, 0.06f, 0.88f));
                Sprite tabArt = DeckShellKit.TabSlotSprite(false);      // CR-1688 item 6: the TabTrio frame art (the same as CARDS / FORMATION / DECK), lit on the open tab; the flat dark plate with the thin rim stays when the art is missing
                if (tabArt != null) { tabPlate.sprite = tabArt; tabPlate.type = Image.Type.Sliced; tabPlate.color = Color.white; }
                else FrameBars(tabPlate.transform, 178f, 68f, 2f, new Color(0.80f, 0.62f, 0.26f, 0.85f));
                _plateTabPlates.Add(tabPlate);
                Text label = Guild3D.Label(_shopTabsRoot, "TabLabelV2_" + i, tabs[i], x + 6f, 60f, 170f, 52f, 28, new Color(1f, 0.86f, 0.45f), true, TextAnchor.MiddleCenter);
                label.raycastTarget = false;
                label.resizeTextForBestFit = false; label.fontSize = 24;      // R4: fixed 24 (best fit reported 10 px for GEMS) label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate;
                Image bar = PlateBar(_shopTabsRoot, "TabBar_" + i, x + 12f, 116f, 158f, 4f, new Color(1f, 0.82f, 0.30f, 1f));
                _plateTabLabels.Add(label); _plateTabBars.Add(bar);
                PlateHit(_shopTabsRoot, "TabHit_" + i, x, 52f, 182f, 72f, () => { if (gemsTab && tabIndex == 3) OpenGemsOverlay(); else SetTab(tabIndex); });
            }
            tabFeaturedText = _plateTabLabels[0]; tabPacksText = _plateTabLabels[1]; tabSuppliesText = _plateTabLabels[2];

            // wallet values on the plates' baked pill frames (positions per plate in AlignWalletToPlate)
            _v2GoldValue = Guild3D.Label(_shopV2Layer, "GoldValue", WalletFormat.Number(player != null ? player.gold : 0), 0f, 0f, 100f, 40f, 24, Color.white, true, TextAnchor.MiddleCenter);
            _v2GemValue = Guild3D.Label(_shopV2Layer, "GemValue", WalletFormat.Number(MyriadOfDragons.Purchasing.WalletServices.DisplayedWith(player != null ? player.gems : 0)), 0f, 0f, 100f, 40f, 24, Color.white, true, TextAnchor.MiddleCenter);
            _v2StaminaValue = Guild3D.Label(_shopV2Layer, "StaminaValue", WalletFormat.Stamina(player != null ? player.stamina : 0, player != null ? player.maxStamina : 0), 0f, 0f, 100f, 40f, 24, Color.white, true, TextAnchor.MiddleCenter);
            _v2MaterialsValue = Guild3D.Label(_shopV2Layer, "MaterialsValue", WalletFormat.Number(player != null ? player.constructionMaterials : 0), 0f, 0f, 100f, 40f, 24, Color.white, true, TextAnchor.MiddleCenter);
            foreach (Text wt in new[] { _v2GoldValue, _v2GemValue, _v2StaminaValue, _v2MaterialsValue })
            {
                wt.raycastTarget = false; wt.resizeTextForBestFit = true; wt.resizeTextMinSize = 18; wt.resizeTextMaxSize = 24;
                wt.horizontalOverflow = HorizontalWrapMode.Wrap; wt.verticalOverflow = VerticalWrapMode.Truncate;
            }
            goldText = _v2GoldValue; gemsText = _v2GemValue; energyText = _v2StaminaValue;
            // The Shop wallet is intentionally only Gold + Gems. Stamina is part of Supplies; Materials are not a Shop wallet value.
            // R4-3: the wallet lives IN the plates' baked pill frames (AlignWalletToPlate puts Gold, Gems, Stamina, Materials in them): ONE set of values per plate, no shared strip floating over the frames, no mask.
            _shopWalletStrip = MetagameWalletStrip.Mount(canvasObj.transform, WalletStripVariant.Shop);      // the re-cut plates have no baked pill frames: the shared Gold + Gems strip (top right, x <= 1856) is the one wallet
            // Runtime icons are authoritative on every plate. Supplies still contains obsolete baked icons, so an opaque well covers each one before the canonical icon is drawn.
            CurrencyKind[] walletKinds = { CurrencyKind.Gold, CurrencyKind.Gems, CurrencyKind.Stamina, CurrencyKind.Materials };
            for (int wi = 0; wi < 4; wi++)
            {
                Image backing = PlateBar(_shopV2Layer, "WalletIconBacking_" + wi, 0f, 0f, 58f, 58f, Color.white);
                backing.sprite = UISharedFoundation.CreateRoundedPanelSprite(
                    new Color(0.025f, 0.025f, 0.04f, 1f),
                    new Color(0.34f, 0.27f, 0.14f, 1f), cornerRadius: 24);
                backing.type = Image.Type.Sliced;
                backing.raycastTarget = false;
                backing.gameObject.SetActive(false);
                _v2WalletIconBacking[wi] = backing;
                Image ic = PlateBar(_shopV2Layer, "WalletIcon_" + wi, 0f, 0f, 36f, 36f, Color.white);
                ic.sprite = CurrencyIcons.Get(walletKinds[wi], 32f); ic.preserveAspect = true; ic.enabled = ic.sprite != null;
                _v2WalletIcon[wi] = ic;
            }

            UpdateShopV2Tabs(_shopTab);
            RefreshOddsSection(selectedItem);
            UiMotionKit.AddPress(_shopV2Layer);
            UiMotionKit.AddPopIn(_shopV2Layer.gameObject);
        }

        private void UpdateShopV2Tabs(int tab)
        {
            for (int i = 0; i < _plateTabLabels.Count; i++)
            {
                if (_plateTabLabels[i] != null) _plateTabLabels[i].color = i == tab ? new Color(1f, 0.92f, 0.62f) : new Color(0.78f, 0.68f, 0.48f, 0.85f);
                if (_plateTabBars[i] != null) _plateTabBars[i].enabled = i == tab;
                if (i < _plateTabPlates.Count && _plateTabPlates[i] != null && _plateTabPlates[i].sprite != null) { Sprite art = DeckShellKit.TabSlotSprite(i == tab); if (art != null) _plateTabPlates[i].sprite = art; }
            }
            if (_shopTabsRoot != null) _shopTabsRoot.gameObject.SetActive(tab != 2);      // the Supplies plate bakes its own tab slots
            AlignWalletToPlate(tab);
            {   // R4: the Featured and Supplies plates bake their own empty back frame; the shared Back plate (9-sliced) is sized onto it, so there is ONE plate, not a second one half behind it
                Transform backT = canvasObj != null ? canvasObj.transform.Find("HeaderBar/Btn_Back") : null;
                RectTransform backRt = backT != null ? backT as RectTransform : null;
                if (backRt != null)
                {
                    if (tab == 2) { backRt.anchoredPosition = new Vector2(34f, -22f); backRt.sizeDelta = new Vector2(248f, 66f); }
                    else { backRt.anchoredPosition = new Vector2(UiBackButton.LeftPx, -UiBackButton.TopPx); backRt.sizeDelta = new Vector2(UiBackButton.WidthPx, UiBackButton.HeightPx); }
                }
            }
            // the legacy BUY hit object (Btn_Buy) stays for the purchase logic and tests, but the plates draw their own price pills: its label sat half-hidden under the Pity box, and its hit area covered it
            if (primaryLabel != null) primaryLabel.enabled = false;
            if (primaryButton != null) { Image legacyBuy = primaryButton.GetComponent<Image>(); if (legacyBuy != null) legacyBuy.raycastTarget = true; }
            SetPlatesSuppliesVisible(tab == 2);
            SetPlatesFeaturedVisible(tab == 0);
            SetPlatesPacksVisible(tab == 1);
            LayoutShopV2Detail(tab == 2);
        }

        private void UpdateShopV2Selection(ShopItemData item)
        {
            // Re-assert the tab roots on every selection/refresh; plate rebuilds can reactivate stale tab children.
            UpdateShopV2Tabs(_shopTab);
            if (_platesRoot != null && _platesRoot.gameObject.activeSelf) RefreshPlatesPacks();
            if (_platesSupRoot != null && _platesSupRoot.gameObject.activeSelf) RefreshPlatesSupplies();
            if (_platesFeatRoot != null && _platesFeatRoot.gameObject.activeSelf) RefreshPlatesFeatured();
        }

        private void RefreshShopV2Wallet()
        {
            if (_v2GoldValue != null) _v2GoldValue.text = WalletFormat.Number(player.gold);
            if (_v2GemValue != null) _v2GemValue.text = WalletFormat.Number(MyriadOfDragons.Purchasing.WalletServices.DisplayedWith(player.gems));
            if (_v2StaminaValue != null) _v2StaminaValue.text = WalletFormat.Stamina(player.stamina, player.maxStamina);
            if (_v2MaterialsValue != null) _v2MaterialsValue.text = WalletFormat.Number(player.constructionMaterials);
            if (_shopWalletStrip != null) _shopWalletStrip.Refresh();      // CR-1450: the shared strip carries the wallet
        }

        private System.Collections.IEnumerator PurchaseAfter(ShopItemData item, float seconds)
        {
            float t = 0f; while (t < seconds) { t += Time.unscaledDeltaTime; yield return null; }
            AttemptPurchase(item);
        }

        private GameObject _packPopup;

        public GameObject PackPopupForTests => _packPopup;

        /// <summary>MT-69: a tap on a product selects it; a cache or pack also opens its popup (art, odds, BUY). A supply row is not a pack and keeps its own flow.</summary>
        private void PackTapped(ShopItemData item)
        {
            SelectItem(item);
            if (item != null && !IsStaminaLadderSku(item.id)) OpenPackPopup(item);
        }

        public void OpenPackPopup(ShopItemData item)
        {
            if (item == null || canvasObj == null || !CollectionPackCatalog.TryGetSku(item.id, out CollectionPackSku sku)) return;
            if (_packPopup != null) UnityEngine.Object.DestroyImmediate(_packPopup);
            bool affordable = item.gemCost <= MyriadOfDragons.Purchasing.WalletServices.DisplayedWith(player != null ? player.gems : 0);
            ShopItemData chosen = item;
            _packPopup = ShopPackPopup.Build(canvasObj.transform, item.title, sku, player, PackBodyArt(item), item.gemCost, affordable, () => { _packPopup = null; SelectItem(chosen); AttemptPurchase(chosen); }, () => _packPopup = null);
        }

        private GameObject _oddsOverlay;

        /// <summary>CR-271: opens the full ODDS &amp; CONTENTS sheet for the selected cache.</summary>
        public void OpenOddsOverlay()
        {
            if (selectedItem == null || !CollectionPackCatalog.TryGetSku(selectedItem.id, out CollectionPackSku sku)) return;
            if (_oddsOverlay != null) UnityEngine.Object.DestroyImmediate(_oddsOverlay);
            _oddsOverlay = ShopOddsOverlay.Build(canvasObj.transform, selectedItem.title, sku, player, () => _oddsOverlay = null);
        }

        private void PlaceCanvasPx(RectTransform rt, Rect r)
        {
            SetScreenRectFromTopLeftPixels(rt, r.xMin, r.yMin, r.xMax, r.yMax);
        }

        private GameObject _gemsHost;

        public void OpenGemsOverlay()
        {
            if (_gemsHost != null) return;      // MT-81: a second tap on GEMS never stacks a second overlay
            var host = new GameObject("ShopGemsHost");
            _gemsHost = host;
            var g = host.AddComponent<ShopGemsPresenter>();
            g.Initialize(() => { if (g != null && g.CanvasObjectForTests != null) DestroyImmediate(g.CanvasObjectForTests); DestroyImmediate(host); _gemsHost = null; }, null, player, tab => { CloseGemsOverlay(); SetTab(tab); });      // QA-G12: the Gems sheet wears the shop tab strip; a tap on another tab closes it and opens that tab
        }

        /// <summary>MT-81: the Gems overlay belongs to the Shop. When the Shop closes by any route (its Back, a smoke recovery, a destroy) the overlay goes with it; before, it was left over every other screen, took the "top Back" and kept Home from being drawn.</summary>
        private void CloseGemsOverlay()
        {
            if (_gemsHost == null) return;
            var g = _gemsHost.GetComponent<ShopGemsPresenter>();
            if (g != null && g.CanvasObjectForTests != null) DestroyImmediate(g.CanvasObjectForTests);
            DestroyImmediate(_gemsHost);
            _gemsHost = null;
        }

        public bool GemsOverlayOpenForTests => _gemsHost != null;

        /// <summary>Capture/tests seam: selects the PACKS (false) or STAMINA REFILLS (true) view exactly as the tab does.</summary>
        public void SelectCategoryForTests(bool supplies) => SetCategory(supplies);

        /// <summary>Capture seam: 0 FEATURED, 1 CARD PACKS, 2 SUPPLIES.</summary>
        public void SelectTabForTests(int tab) => SetTab(tab);

        /// <summary>The pity line without the star glyph (a missing glyph drew a box): "5★+" reads "5 star+".</summary>
        public static string PityText(string text) => text == null ? string.Empty : text.Replace("\u2605", " " + StringTable.T("shoppresenter_kit.star_word", "star"));

        /// <summary>WH-68: the detail copy per tab. PACKS / FEATURED: reward line and footnote under the sheet. SUPPLIES: the refill copy is one line each under the sheet and the Evolution Permit block takes
        /// the rest of the frame, so nothing overlaps (UX72: the permit sits in the detail column).</summary>
        private void LayoutShopV2Detail(bool supplies)
        {
            if (canvasObj == null) return;
            // the earlier featured layer keeps hit targets only: its copy (names, contents, prices) is drawn by the V2 columns
            if (_featuredLayer != null) foreach (Text t in _featuredLayer.GetComponentsInChildren<Text>(true)) t.enabled = false;
            // WH-70: every detail text wraps inside the frame (x 1430-1830) and is clamped to its box; on SUPPLIES the refill sentence is dropped (the row already says it) and only the permit essentials stay
            if (detailDesc != null) { PlaceCanvasPx(detailDesc.rectTransform, ShopV2DescBox); detailDesc.gameObject.SetActive(!supplies); }
            if (detailNote != null) { PlaceCanvasPx(detailNote.rectTransform, ShopV2FootnoteBox); detailNote.gameObject.SetActive(true); }
            if (!supplies || _permitSection == null) return;
            void At(string name, Rect r) { Transform t = _permitSection.transform.Find(name); if (t != null) PlaceCanvasPx((RectTransform)t, r); }
            void Hide(string name) { Transform t = _permitSection.transform.Find(name); if (t != null) t.gameObject.SetActive(false); }
            if (detailNote != null) detailNote.gameObject.SetActive(false); // the refill sentence is on the status plate under the list
            At("PermitTitle", Rect.MinMaxRect(1100f, 318f, 1460f, 362f));      // GUI-6: on the Supplies plate's permit art
            At("PermitBalance", Rect.MinMaxRect(1100f, 762f, 1460f, 798f));
            foreach (string nm in new[] { "PermitTitle", "PermitBalance", "PermitStatus" }) { Transform tt = _permitSection.transform.Find(nm); Text tx = tt != null ? tt.GetComponent<Text>() : null; if (tx != null) { tx.font = HomeArtBoundLayout.CinzelBold(); if (nm != "PermitTitle") tx.color = PlateIvory; tx.alignment = TextAnchor.MiddleCenter; tx.horizontalOverflow = HorizontalWrapMode.Wrap; tx.verticalOverflow = VerticalWrapMode.Truncate; tx.resizeTextForBestFit = true; tx.resizeTextMinSize = 18; tx.resizeTextMaxSize = 26; } }
            for (int i = 0; _permitPips != null && i < _permitPips.Length; i++)
            {
                Transform pip = _permitSection.transform.Find("PermitPip_" + i);
                if (pip != null) PlaceCanvasPx((RectTransform)pip, Rect.MinMaxRect(1142f + i * 38f, 724f, 1170f + i * 38f, 752f));      // clear of the box's top rim
            }
            Hide("PermitUse"); Hide("PermitWeekly");
            Rect claimRow = Rect.MinMaxRect(1160f, 806f, 1400f, 880f);
            At("PermitClaimPlate", claimRow); At("Btn_PermitClaim", claimRow);
            At("PermitStatus", Rect.MinMaxRect(1100f, 890f, 1460f, 985f));
            Transform lbl = _permitSection.transform.Find("Btn_PermitClaim/Text"); Text lt = lbl != null ? lbl.GetComponent<Text>() : null; if (lt != null) { lt.horizontalOverflow = HorizontalWrapMode.Wrap; lt.verticalOverflow = VerticalWrapMode.Truncate; lt.resizeTextForBestFit = true; lt.resizeTextMinSize = 18; lt.resizeTextMaxSize = 22; lt.fontSize = 22; lt.font = HomeArtBoundLayout.CinzelBold(); lt.color = PlateIvory; }
        }

        public const string SingleSigilPityNoteKey = "shoppresenter.single_sigil_pity_note";

        public const string SingleSigilPityNoteEnglish = "Single Sigil does not advance High-Draw pity.";

        public static bool ShowsSingleSigilPityNoteForTests(string sku) => string.Equals(sku, "pack_single_sigil", System.StringComparison.OrdinalIgnoreCase);

        public static Rect SingleSigilPityNoteRectForTests(Rect oddsRows, Rect buyWindow)
        {
            float top = oddsRows.yMax + 8f;
            float bottom = Mathf.Min(buyWindow.yMin - 8f, top + 48f);
            if (bottom <= top)
            {
                bottom = oddsRows.yMin - 8f;
                top = bottom - 40f;
            }
            return Rect.MinMaxRect(oddsRows.xMin + 12f, top, oddsRows.xMax - 12f, bottom);
        }
    }
}
