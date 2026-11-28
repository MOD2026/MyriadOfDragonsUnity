using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-266: the Shop GEMS tab on the Shop backdrop. Five Gems_Pack_* cards at their own aspect (the pack name on the card's own plate, its price on a Buy_Normal plate under it), the Monthly Gem Ledger and
    /// First Muster Bundle plates, a State_* strip, the restore link, the rolling-limit line and an odds disclosure that opens ABOVE the cards. Text sits only in measured windows (plate_text_fields_shop3dv1.json).
    /// ShopPresenter owns the production shell; this surface is demo-data (no store SDK).</summary>
    public sealed class ShopGemsPresenter : MonoBehaviour
    {
        public GameObject CanvasObjectForTests => _canvas;
        private GameObject _canvas;
        private Transform _oddsHost;
        private bool _oddsOpen;
        private ShopGemsKit.PurchaseState _state = ShopGemsKit.PurchaseState.Idle;      // nothing is shown until something happens
        private string _lastReceipt;
        private MyriadOfDragons.Purchasing.PurchaseService _service;
        private string _messageOverride;
        private bool _busy;
        private Transform _stateHost;
        private const string K = "Shop3DV1", Fields = "UI/plate_text_fields_shop3dv1";
        private static readonly Color Gold = new Color(1f, 0.88f, 0.55f), Ivory = new Color(0.96f, 0.92f, 0.80f);

        private Text _goldValue, _gemValue, _staminaValue, _materialsValue;
        private MyriadOfDragons.Save.PlayerProfile _profile;
        private static readonly Color PanelInk = new Color(0.04f, 0.035f, 0.06f, 0.96f), CardInk = new Color(0.07f, 0.07f, 0.12f, 0.98f), Rim = new Color(0.80f, 0.62f, 0.26f, 0.90f);

        public void Initialize(Action onBack = null, ShopGemsKit.IPriceProvider prices = null, MyriadOfDragons.Save.PlayerProfile profile = null, Action<int> onTab = null)
        {
            MyriadOfDragons.Metagame.FunnelTelemetryServices.Record(MyriadOfDragons.Metagame.FunnelSteps.ShopOpen);      // MT-37 funnel
            // COMPLIANCE/IAP: the purchase service (fake store in the review build, Unity IAP in a real build with the package, a disabled store otherwise)
            _service = MyriadOfDragons.Purchasing.PurchaseServices.Current;
            _service.OutcomeChanged += OnOutcome;
            if (prices == null) prices = new MyriadOfDragons.Purchasing.StorePriceProvider(_service);
            _profile = profile ?? MyriadOfDragons.Data.SaveManager.SaveData;
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("ShopGemsCanvas", new Vector2(1920, 1080));
            _canvas = canvas.gameObject;
            canvas.sortingOrder = 30;      // CR-436: above the Shop canvas (10); at the default order the Gems surface opened BEHIND the Shop and the GEMS tab looked dead
            Transform r = _canvas.transform;

            // QA-G12: the same shell as the other three Shop tabs: the Shop4DV1 clean plate as the scene, a dark panel over its baked cards, the tab strip, the wallet pills and BACK
            var bdGo = new GameObject("Backdrop", typeof(RectTransform), typeof(Image)); bdGo.transform.SetParent(r, false); StretchFull((RectTransform)bdGo.transform);
            Image bd = bdGo.GetComponent<Image>(); bd.sprite = Resources.Load<Sprite>("UI/Shop4DV1/plates/ShopPacks_CleanPlate_1920x1080_v2"); bd.preserveAspect = false; bd.raycastTarget = true;
            if (bd.sprite == null) bd.color = new Color(0.04f, 0.035f, 0.05f, 1f);
            bool iap = MyriadOfDragons.Metagame.ReleaseFlags.StoreIapAvailable;
            if (iap) { Bar(r, "GemsPanel", 60f, 140f, 1840f, 910f, PanelInk); Frame(r, 60f, 140f, 1840f, 910f, 3f, Rim); }      // R4: wide enough to hide the Shop's right info frame behind it. P2681: the closed-beta page has no flat panel: it uses the plate's own baked card slots and detail frame
            BuildTabsAndWallet(r, onTab);
            if (!iap)
            {
                BuildClosedBetaPreview(r, onBack);
                return;
            }

            string[] grants = { StringTable.T("shopgemspresenter.150_gems", "150 GEMS"), StringTable.T("shopgemspresenter.750_gems", "750 GEMS"), StringTable.T("shopgemspresenter.1_500_gems", "1,500 GEMS"), StringTable.T("shopgemspresenter.3_000_gems", "3,000 GEMS"), StringTable.T("shopgemspresenter.7_500_gems", "7,500 GEMS") };
            const float CW = 330f, CH = 340f, GapX = 25f, X0 = 85f, Y0 = 160f;
            for (int i = 0; i < 5; i++)
            {
                float x = X0 + i * (CW + GapX);
                Bar(r, "Card" + i, x, Y0, CW, CH, CardInk); Frame(r, x, Y0, CW, CH, 2f, Rim);
                string piece = "Gems_Pack_" + (i + 1);
                float aw = 270f, ah = aw * 195f / 188f;      // the pack art at its own aspect; only the pile shows (its baked empty plates start at about 62 percent of its height)
                var holder = new GameObject("PackMask" + i, typeof(RectTransform), typeof(RectMask2D)); holder.transform.SetParent(r, false);
                Guild3D.PlaceTopLeft((RectTransform)holder.transform, x + (CW - aw) * 0.5f, Y0 + 8f, aw, ah * 0.62f);
                Guild3D.Piece(holder.transform, "Pack" + i, K, piece, 0f, 0f, aw, ah);
                float nw = 290f, nh = nw * 80f / 385f, pw = 290f, ph = pw * 88f / 384f, px = x + (CW - nw) * 0.5f;
                float ny = Y0 + 8f + ah * 0.62f + 8f;
                Image nameP = Guild3D.Piece(r, "NamePlate" + i, K, "Plate_Name_Gold", px, ny, nw, nh);
                PlateField nf = PlateTextField.Load("Plate_Name_Gold", "name_window", Fields);
                Fit(Guild3D.Label(nameP.transform, "Name", grants[i], nf.x0 * nw, nf.y0 * nh, (nf.x1 - nf.x0) * nw, (nf.y1 - nf.y0) * nh, 26, new Color(0.2f, 0.12f, 0.02f), true), 20, 26);
                Image buy = Guild3D.Piece(r, "Buy" + i, K, "Plate_Price_Blue", px, ny + nh + 6f, pw, ph, true);
                PlateField bl = PlateTextField.Load("Plate_Price_Blue", "price_window", Fields);
                string price = ShopGemsKit.GemPacks[i].Price(prices);
                Fit(Guild3D.Label(buy.transform, "Price", price, bl.x0 * pw, bl.y0 * ph, (bl.x1 - bl.x0) * pw, (bl.y1 - bl.y0) * ph, 28, Color.white, true), 20, 28);
                string packId = ShopGemsKit.GemPacks[i].ProductId;
                buy.gameObject.AddComponent<Button>().onClick.AddListener(() => Buy(packId));
            }

            // the two bundle cards: art and BUY on the left, the copy on the right inside the card (never over the art)
            Fit(Guild3D.Label(r, "BundlesHeader", StringTable.T("shopgemspresenter.bundles", "BUNDLES"), 85f, 516f, 400f, 44f, 28, Gold, true, TextAnchor.MiddleLeft), 20, 28);
            BuildBundle(r, "Ledger", "Gems_Ledger_Plate", 558f, 259f, 85f, 640f, StringTable.T("shopgemspresenter.monthly_gem_ledger_title", "MONTHLY GEM LEDGER"), ShopGemsKit.MonthlyLedgerCopy(LedgerDaysLeft()), "monthly_gem_ledger", "BuyWide_85");
            BuildBundle(r, "Bundle", "Gems_Bundle_Plate", 550f, 258f, 975f, 640f, StringTable.T("shopgemspresenter.first_muster_bundle_title", "FIRST MUSTER BUNDLE"), ShopGemsKit.FirstMusterBundleCopy, "first_muster_bundle", "BuyWide_975");

            // the purchase-state strip (State_* toast) sits in the band above the bundles, right side
            _stateHost = new GameObject("StateHost", typeof(RectTransform)).transform; _stateHost.SetParent(r, false); StretchFull((RectTransform)_stateHost);
            BuildState();

            // bottom row: the spending limit, the Scout Cache odds, RESTORE PURCHASES and ODDS, each with its own room
            const float RowY = 922f;
            float lw0 = 640f, lh0 = lw0 * 112f / 588f;
            Image limit = Guild3D.Piece(r, "Limit", K, "Strip_AgeSpend_Limit", 85f, RowY, lw0, lh0);      // CR-273: account status left, the rolling limit right
            PlateField l1 = PlateTextField.Load("Strip_AgeSpend_Limit", "text_window_1", Fields), l2 = PlateTextField.Load("Strip_AgeSpend_Limit", "text_window_2", Fields);
            Fit(Guild3D.Label(limit.transform, "Account", StringTable.T("shopgemspresenter.spending_limit", "Spending limit"), l1.x0 * lw0, l1.y0 * lh0, (l1.x1 - l1.x0) * lw0, (l1.y1 - l1.y0) * lh0, 22, Ivory, true, TextAnchor.MiddleLeft), 20, 22);
            Fit(Guild3D.Label(limit.transform, "Rolling", StringTable.T("shopgemspresenter.49_99_per_rolling_30_days", "$49.99 per rolling 30 days"), l2.x0 * lw0, l2.y0 * lh0, (l2.x1 - l2.x0) * lw0, (l2.y1 - l2.y0) * lh0, 20, Gold, true, TextAnchor.MiddleCenter), 20, 20);
            {   // CR-331: the First Muster Bundle holds a random Scout Cache: its per-rarity odds stay on the screen, on their own plate
                if (MyriadOfDragons.Save.CollectionPackCatalog.TryGetSku(MyriadOfDragons.Save.CollectionPackCatalog.ScoutCacheSkuId, out MyriadOfDragons.Save.CollectionPackSku scout))
                {
                    string[] rows = PackOddsCopy.CompactRows(MyriadOfDragons.Save.PackDrawKind.Normal);
                    Bar(r, "BundleOddsPlate", 740f, RowY, 450f, lh0, CardInk); Frame(r, 740f, RowY, 450f, lh0, 2f, Rim);
                    Text ot = Guild3D.Label(r, "BundleOdds", StringTable.T("shopgemspresenter.scout_cache_odds", "Scout Cache odds:") + System.Environment.NewLine + rows[0] + System.Environment.NewLine + rows[1] + "  " + rows[2], 752f, RowY + 4f, 430f, lh0 - 8f, 20, Ivory, false, TextAnchor.MiddleLeft);
                    ot.resizeTextForBestFit = false; ot.fontSize = 20; ot.horizontalOverflow = HorizontalWrapMode.Wrap; ot.verticalOverflow = VerticalWrapMode.Overflow;
                }
            }
            float rw = 330f, rh = rw * 120f / 363f, ow = 220f, oh = ow * 120f / 363f, by = RowY + (lh0 - rh) * 0.5f;
            Button restore = Guild3D.PieceButton(r, "Restore", K, "Buy_Normal", 1205f, by, rw, rh, Restore);
            PlateField rf = PlateTextField.Load("Buy_Normal", "label", Fields);
            Text restoreLabel = Guild3D.Label(restore.transform, "Text", ShopGemsKit.RestorePurchasesCopy, rf.x0 * rw, rf.y0 * rh, (rf.x1 - rf.x0) * rw, (rf.y1 - rf.y0) * rh, 20, Color.white, true);
            Fit(restoreLabel, 20, 20); restoreLabel.horizontalOverflow = HorizontalWrapMode.Overflow;

            // the odds disclosure: a toggle whose panel opens ABOVE the cards (never over a price)
            Button odds = Guild3D.PieceButton(r, "OddsToggle", K, "Buy_Normal", 1555f, by, ow, oh, () => { _oddsOpen = !_oddsOpen; BuildOdds(); });
            Fit(Guild3D.Label(odds.transform, "Text", StringTable.T("shopgemspresenter.odds", "ODDS"), rf.x0 * ow, rf.y0 * oh, (rf.x1 - rf.x0) * ow, (rf.y1 - rf.y0) * oh, 24, Color.white, true), 20, 24);
            _oddsHost = new GameObject("OddsHost", typeof(RectTransform)).transform; _oddsHost.SetParent(r, false); StretchFull((RectTransform)_oddsHost);
            BuildOdds();
            _ = CheckBalanceAsync();

            // BACK on the shared Shop back plate
            Sprite backPlate = Resources.Load<Sprite>("UI/ShopKit/Shop_BackButton_Empty");
            Button back = Guild3D.PieceButton(r, "Btn_Back", K, "Buy_Normal", 24f, 24f, 200f, 62f, () => onBack?.Invoke());
            Image backImg = back.GetComponent<Image>(); if (backPlate != null) { backImg.sprite = backPlate; backImg.color = Color.white; }
            Fit(Guild3D.Label(back.transform, "Text", StringTable.T("shopgemspresenter.back", "BACK"), 60f, 8f, 120f, 46f, 24, new Color(1f, 0.9f, 0.62f), true), 20, 24);
        }

        private void BuildClosedBetaPreview(Transform r, Action onBack)
        {
            // P2681: the page sits on the Packs plate like the other tabs: the three Gem packs fill the plate's first three baked card slots, a note fills the fourth and the baked detail frame on the right carries the heading and the explanation (no flat panel, no empty ghost frame).
            float[] cx = { 75f, 386f, 696f, 1008f }, cw = { 288f, 288f, 288f, 308f };
            const float top = 200f;
            string[] grants = { StringTable.T("shopgemspresenter.150_gems", "150 GEMS"), StringTable.T("shopgemspresenter.750_gems", "750 GEMS"), StringTable.T("shopgemspresenter.1_500_gems", "1,500 GEMS") };
            string[] values = { StringTable.T("shopgemspresenter.value_starter", "Starter"), StringTable.T("shopgemspresenter.value_popular", "Popular"), StringTable.T("shopgemspresenter.value_best", "Best value") };
            string[] art = { "UI/Shop4DV1/gems/Gem_Pack_Small", "UI/Shop4DV1/gems/Gem_Pack_Medium", "UI/Shop4DV1/gems/Gem_Pack_Large" };
            Color ink = new Color(1f, 0.92f, 0.70f, 1f);
            for (int i = 0; i < 3; i++)
            {
                float x = cx[i], w = cw[i];
                Sprite sp = Resources.Load<Sprite>(art[i]);
                Image pack = Bar(r, "ClosedBetaGemPack_" + i, x + 24f, top + 40f, w - 48f, 250f, Color.white);
                pack.sprite = sp; pack.preserveAspect = true; pack.enabled = sp != null; pack.raycastTarget = false;
                Fit(Guild3D.Label(r, "ClosedBetaGemAmount_" + i, grants[i], x + 14f, top + 330f, w - 28f, 64f, 34, Gold, true, TextAnchor.MiddleCenter), 24, 34);
                Fit(Guild3D.Label(r, "ClosedBetaGemValue_" + i, values[i], x + 14f, top + 400f, w - 28f, 44f, 26, ink, true, TextAnchor.MiddleCenter), 22, 26);
                Text disabled = Fit(Guild3D.Label(r, "ClosedBetaGemState_" + i, StringTable.T("shopgemspresenter.unavailable_in_closed_beta", "Unavailable in Closed Beta"), x + 20f, top + 466f, w - 40f, 100f, 26, Gold, true, TextAnchor.MiddleCenter), 22, 26);      // below the rule, above the plate's empty price pill
                disabled.raycastTarget = false;
            }
            Image cover4 = Bar(r, "ClosedBetaNoteCover", cx[3] + 12f, top + 12f, cw[3] - 24f, 560f, new Color(0.05f, 0.045f, 0.06f, 1f));      // the plate bakes a Legion Cache picture in this slot: it is not for sale here
            Text note = Fit(Guild3D.Label(r, "ClosedBetaFreeGems", StringTable.T("shopgemspresenter.closed_beta_free_gems_note", "Testers receive free Gems."), cx[3] + 22f, top + 200f, cw[3] - 44f, 190f, 30, ink, true, TextAnchor.MiddleCenter), 24, 30);
            note.raycastTarget = false;
            Fit(Guild3D.Label(r, "GemsHeader", StringTable.T("shopgemspresenter.closed_beta_header", "GEMS"), 1385f, 112f, 500f, 64f, 40, Gold, true, TextAnchor.MiddleCenter), 28, 40);
            Bar(r, "ClosedBetaDetailCover", 1378f, 426f, 512f, 584f, new Color(0.05f, 0.055f, 0.07f, 1f));      // the plate's empty odds rows and pity box are not used on this page
            Text yourGems = Fit(Guild3D.Label(r, "YourGemsLabel", StringTable.T("shopgemspresenter.your_gems", "YOUR GEMS"), 1395f, 520f, 480f, 50f, 30, Gold, true, TextAnchor.MiddleCenter), 24, 30); yourGems.raycastTarget = false;
            Text yourGemsValue = Fit(Guild3D.Label(r, "YourGemsValue", WalletFormat.Number(MyriadOfDragons.Purchasing.WalletServices.DisplayedWith((_profile ?? new MyriadOfDragons.Save.PlayerProfile()).gems)), 1395f, 576f, 480f, 90f, 64, ink, true, TextAnchor.MiddleCenter), 40, 64); yourGemsValue.raycastTarget = false;
            Text sub = Fit(Guild3D.Label(r, "GemsSubHeader", StringTable.T("shopgemspresenter.closed_beta_purchases_unavailable", "Gem purchases are unavailable in the closed beta. Testers receive free Gems."), 1395f, 230f, 480f, 220f, 28, ink, false, TextAnchor.UpperCenter), 22, 28);
            sub.raycastTarget = false;
            UiBackButton.Create(r, () => onBack?.Invoke());      // R4: the same arrow Back plate as every other Shop tab
        }

        private static Image Bar(Transform p, string n, float x, float y, float w, float h, Color c)
        {
            var go = new GameObject(n, typeof(RectTransform), typeof(Image)); go.transform.SetParent(p, false);
            Guild3D.PlaceTopLeft((RectTransform)go.transform, x, y, w, h);
            Image i = go.GetComponent<Image>(); i.color = c; i.raycastTarget = false; return i;
        }

        private static void Frame(Transform p, float x, float y, float w, float h, float t, Color c)
        {
            Bar(p, "FrameTop", x, y, w, t, c); Bar(p, "FrameBottom", x, y + h - t, w, t, c); Bar(p, "FrameLeft", x, y, t, h, c); Bar(p, "FrameRight", x + w - t, y, t, h, c);
        }

        /// <summary>Every text on this screen is at least 20 px: best-fit only between 20 and its design size.</summary>
        private static Text Fit(Text t, int min, int max)
        {
            t.resizeTextForBestFit = true; t.resizeTextMinSize = min; t.resizeTextMaxSize = max; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// <summary>The shared Shop tab strip (FEATURED / CARD PACKS / SUPPLIES / GEMS, GEMS selected) and the wallet values on the plate's baked pill frames.</summary>
        private void BuildTabsAndWallet(Transform r, Action<int> onTab)
        {
            string[] tabs = { StringTable.T("shoppresenter_kit.featured", "FEATURED"), StringTable.T("shoppresenter_kit.card_packs", "CARD PACKS"), StringTable.T("shoppresenter_kit.supplies", "SUPPLIES"), StringTable.T("shoppresenter_kit.gems", "GEMS") };
            for (int i = 0; i < tabs.Length; i++)
            {
                int ti = i; float x = 298f + i * 188f; bool sel = i == 3;
                Sprite tabArt = DeckShellKit.TabSlotSprite(sel);      // P2681: the same tab plates as FEATURED / CARD PACKS / SUPPLIES
                Image plate = Bar(r, "TabPlate_" + i, x, 52f, 178f, 68f, new Color(0.04f, 0.035f, 0.06f, 0.88f));
                if (tabArt != null) { plate.sprite = tabArt; plate.color = Color.white; plate.type = Image.Type.Simple; } else Frame(plate.transform, 0f, 0f, 188f, 68f, 2f, new Color(0.80f, 0.62f, 0.26f, 0.85f));
                Text lb = Guild3D.Label(r, "TabLabel_" + i, tabs[i], x + 4f, 60f, 170f, 52f, 24, sel ? new Color(1f, 0.92f, 0.62f) : new Color(0.78f, 0.68f, 0.48f, 0.85f), true);
                lb.resizeTextForBestFit = false; lb.fontSize = 24; lb.horizontalOverflow = HorizontalWrapMode.Overflow;
                if (sel) Bar(r, "TabBar_" + i, x + 10f, 116f, 158f, 4f, new Color(1f, 0.82f, 0.30f, 1f));
                var hit = Bar(r, "TabHit_" + i, x, 52f, 180f, 72f, Color.clear); hit.raycastTarget = true;
                Button b = hit.gameObject.AddComponent<Button>(); b.targetGraphic = hit; b.transition = Selectable.Transition.None;
                if (!sel) b.onClick.AddListener(() => onTab?.Invoke(ti));
                else b.onClick.AddListener(() => { RefreshWallet(); _gemsTabTapCount++; });      // BTNFIX: the current GEMS tab had no listener at all (a dead tap); tapping it now refreshes the wallet and is counted
            }
            // the re-cut plate has no baked pill frames: the shared Gold + Gems strip (top right, inside the safe area) is the wallet
            MetagameWalletStrip.Mount(r, WalletStripVariant.Shop, () => _profile);
            _goldValue = null; _gemValue = null; _staminaValue = null; _materialsValue = null;
            RefreshWallet();
        }

        private int _gemsTabTapCount;
        public int GemsTabTapCountForTests => _gemsTabTapCount;

        private void RefreshWallet()
        {
            if (_goldValue == null) return;
            var p = _profile ?? new MyriadOfDragons.Save.PlayerProfile();
            _goldValue.text = WalletFormat.Number(p.gold);
            _gemValue.text = WalletFormat.Number(MyriadOfDragons.Purchasing.WalletServices.DisplayedWith(p.gems));
            if (_staminaValue != null) _staminaValue.text = WalletFormat.Stamina(p.stamina, p.maxStamina);
            if (_materialsValue != null) _materialsValue.text = WalletFormat.Number(p.constructionMaterials);
        }

        private void BuildBundle(Transform r, string name, string piece, float srcW, float srcH, float x, float y, string title, string copy, string productId, string buyName)
        {
            const float W = 860f, H = 260f;
            Bar(r, name + "Card", x, y, W, H, CardInk); Frame(r, x, y, W, H, 2f, Rim);
            float aw = 450f, ah = aw * srcH / srcW;      // the offer art (only its top 64 percent, above its baked empty plate)
            var holder = new GameObject(name, typeof(RectTransform), typeof(RectMask2D)); holder.transform.SetParent(r, false);
            Guild3D.PlaceTopLeft((RectTransform)holder.transform, x + 12f, y + 10f, aw, ah * 0.64f);
            Guild3D.Piece(holder.transform, "Art", K, piece, 0f, 0f, aw, ah);
            float bw = 220f, bh = bw * 120f / 363f;
            Image b = Guild3D.Piece(r, buyName, K, "Buy_Normal", x + 12f + (aw - bw) * 0.5f, y + H - bh - 14f, bw, bh, true);
            PlateField bf = PlateTextField.Load("Buy_Normal", "label", Fields);
            Fit(Guild3D.Label(b.transform, "Text", StringTable.T("shopgemspresenter.buy", "BUY"), bf.x0 * bw, bf.y0 * bh, (bf.x1 - bf.x0) * bw, (bf.y1 - bf.y0) * bh, 24, Color.white, true), 20, 24);
            b.gameObject.AddComponent<Button>().onClick.AddListener(() => Buy(productId));
            // the copy: the title, the price, then one line per part of the offer
            float tx = x + aw + 36f, tw = W - aw - 36f - 24f;
            string[] parts = copy.Split('•');
            Fit(Guild3D.Label(r, name + "Title", title, tx, y + 14f, tw, 70f, 28, Gold, true, TextAnchor.MiddleLeft), 20, 28);
            Fit(Guild3D.Label(r, name + "Price", parts[0].Trim(), tx, y + 90f, tw, 40f, 30, Ivory, true, TextAnchor.MiddleLeft), 20, 30);
            var rest = new System.Text.StringBuilder();
            for (int i = 1; i < parts.Length; i++) { if (i > 1) rest.Append('\n'); rest.Append(parts[i].Trim()); }
            Text body = Fit(Guild3D.Label(r, name + "Text", rest.ToString(), tx, y + 134f, tw, H - 134f - 12f, 22, Ivory, false, TextAnchor.UpperLeft), 20, 22);
            body.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private static void StretchFull(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }

        public static string AgeRequiredCopy => StringTable.T("shopgemspresenter.add_your_date_of_birth_in_your_accou", "Add your date of birth in your account to buy.");
        public static string UnderAgeCopy => StringTable.T("shopgemspresenter.purchases_are_not_available_for_this", "Purchases are turned off for this account.");
        public static string RefundedCopy => StringTable.T("shopgemspresenter.this_purchase_was_refunded", "This purchase was refunded.");
        public static string OfflineCopy => StringTable.T("shopgemspresenter.offline_retry", "We couldn't reach the store. Nothing was charged. Check your connection and tap BUY to try again.");

        /// <summary>The days left shown on the monthly ledger plate: the offer length before a purchase, the real days left while active, 0 once expired or refunded.</summary>
        private int LedgerDaysLeft()
        {
            if (_service == null) return ShopGemsKit.MonthlyLedgerDays;
            MyriadOfDragons.Purchasing.SubscriptionInfo s = _service.GetSubscription();
            return s.State == MyriadOfDragons.Purchasing.SubscriptionState.Active ? s.DaysLeft : s.State == MyriadOfDragons.Purchasing.SubscriptionState.None ? ShopGemsKit.MonthlyLedgerDays : 0;
        }

        /// <summary>A short neutral reference for a store transaction id: four hex characters of its hash, never the raw id.</summary>
        public static string ShortReceipt(string id)
        {
            if (string.IsNullOrEmpty(id)) return string.Empty;
            uint h = 2166136261u;
            foreach (char c in id) h = unchecked((h ^ c) * 16777619u);
            return (h & 0xFFFFu).ToString("X4");
        }

        private static string StateLabel(ShopGemsKit.PurchaseState s)
        {
            switch (s)
            {
                case ShopGemsKit.PurchaseState.Success: return "COMPLETE";
                case ShopGemsKit.PurchaseState.Refunded: return "REFUNDED";
                case ShopGemsKit.PurchaseState.BalanceAttention: return "ATTENTION";
                case ShopGemsKit.PurchaseState.Pending: return "PENDING";
                case ShopGemsKit.PurchaseState.AlreadyOwned: return "OWNED";
                case ShopGemsKit.PurchaseState.SpendLimitReached: return "LIMIT";
                default: return "FAILED";
            }
        }

        private async void Buy(string productId)
        {
            if (_busy || _service == null) return;
            if (MyriadOfDragons.Purchasing.WalletServices.Wallet.PurchasesBlocked) { _messageOverride = null; _state = ShopGemsKit.PurchaseState.BalanceAttention; BuildState(); return; }      // a refund left the paid balance in debt: nothing can be bought until it is cleared
            _busy = true; _messageOverride = null; _state = ShopGemsKit.PurchaseState.Pending; BuildState();
            try { await _service.BuyAsync(productId); }      // the result arrives through OnOutcome
            finally { _busy = false; }
        }

        private async void Restore()
        {
            if (_busy || _service == null) return;
            _busy = true; _messageOverride = null; _state = ShopGemsKit.PurchaseState.Pending; BuildState();
            try { await _service.RestoreAsync(); }
            finally { _busy = false; }
        }

        private void OnOutcome(MyriadOfDragons.Purchasing.PurchaseOutcome outcome, string productId)
        {
            if (_stateHost == null) return;
            _messageOverride = null;
            switch (outcome)
            {
                case MyriadOfDragons.Purchasing.PurchaseOutcome.Success: _state = ShopGemsKit.PurchaseState.Success; _lastReceipt = _service.LastReceiptId(productId); break;
                case MyriadOfDragons.Purchasing.PurchaseOutcome.Pending: _state = ShopGemsKit.PurchaseState.Pending; break;
                case MyriadOfDragons.Purchasing.PurchaseOutcome.Cancelled: _state = ShopGemsKit.PurchaseState.Idle; break;
                case MyriadOfDragons.Purchasing.PurchaseOutcome.AlreadyOwned: _state = ShopGemsKit.PurchaseState.AlreadyOwned; break;
                case MyriadOfDragons.Purchasing.PurchaseOutcome.OverLimit: _state = ShopGemsKit.PurchaseState.SpendLimitReached; break;
                case MyriadOfDragons.Purchasing.PurchaseOutcome.AgeRequired:
                    _state = ShopGemsKit.PurchaseState.Failed; _messageOverride = AgeRequiredCopy;
                    AgeStepFlow.Show(gameObject, () => { _state = ShopGemsKit.PurchaseState.Idle; _messageOverride = null; BuildState(); });      // the date-of-birth step; the player taps Buy again afterwards
                    break;
                case MyriadOfDragons.Purchasing.PurchaseOutcome.Refunded: _state = ShopGemsKit.PurchaseState.Refunded; break;
                case MyriadOfDragons.Purchasing.PurchaseOutcome.UnderAge: _state = ShopGemsKit.PurchaseState.Failed; _messageOverride = UnderAgeCopy; break;
                case MyriadOfDragons.Purchasing.PurchaseOutcome.Offline: _state = ShopGemsKit.PurchaseState.Failed; _messageOverride = OfflineCopy; break;
                default: _state = ShopGemsKit.PurchaseState.Failed; break;
            }
            BuildState(); RefreshWallet();
        }

        private void OnDestroy() { if (_service != null) _service.OutcomeChanged -= OnOutcome; }

        /// <summary>Reads the paid-Gems balance and shows the attention state when a refund left it in debt (purchases are blocked until it is cleared).</summary>
        private async System.Threading.Tasks.Task CheckBalanceAsync()
        {
            try { await MyriadOfDragons.Purchasing.WalletRefresh.RefreshAsync(); } catch (Exception) { }
            if (this == null || _stateHost == null) return;
            if (MyriadOfDragons.Purchasing.WalletServices.Wallet.PurchasesBlocked && _state == ShopGemsKit.PurchaseState.Idle) { _state = ShopGemsKit.PurchaseState.BalanceAttention; BuildState(); }
        }

        public ShopGemsKit.PurchaseState StateForTests => _state;
        public System.Threading.Tasks.Task BuyForTests(string productId) { Buy(productId); return System.Threading.Tasks.Task.CompletedTask; }
        public void RestoreForTests() { Restore(); }
        public void OpenOddsForTests() { _oddsOpen = true; BuildOdds(); }

        private void BuildState()
        {
            for (int i = _stateHost.childCount - 1; i >= 0; i--) DestroyImmediate(_stateHost.GetChild(i).gameObject);
            if (_state == ShopGemsKit.PurchaseState.Idle) return;      // nothing to show yet
            const float W = 540f, H = W * 124f / 585f;      // CR-273: Strip_State_Toast, the state word and its copy in the text window
            Image st = Guild3D.Piece(_stateHost, "State", K, "Strip_State_Toast", 1300f, 510f, W, H);
            PlateField tw = PlateTextField.Load("Strip_State_Toast", "text_window", Fields);
            string body = _messageOverride ?? ShopGemsKit.StateCopy(_state);
            string head = _state == ShopGemsKit.PurchaseState.Success ? body : StateLabel(_state) + ": " + body;      // a success line says it once
            if (_state == ShopGemsKit.PurchaseState.Success && !string.IsNullOrEmpty(_lastReceipt)) head += "  " + StringTable.F("shopgemspresenter.receipt", "Receipt {0}", ShortReceipt(_lastReceipt));
            Text t = Guild3D.Label(st.transform, "Label", head, tw.x0 * W, tw.y0 * H, (tw.x1 - tw.x0) * W, (tw.y1 - tw.y0) * H, 20, Ivory, true, TextAnchor.MiddleLeft);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.resizeTextForBestFit = true; t.resizeTextMinSize = 20; t.resizeTextMaxSize = 20;
        }

        private void BuildOdds()
        {
            for (int i = _oddsHost.childCount - 1; i >= 0; i--) DestroyImmediate(_oddsHost.GetChild(i).gameObject);
            if (!_oddsOpen) return;
            const float W = 372f, H = 541f, X = 774f, Y = 270f;      // QA-G12: a centred sheet over a dim (tap anywhere to close), so it never sits half over a price
            Image dim = Bar(_oddsHost, "OddsDim", 0f, 0f, 1920f, 1080f, new Color(0f, 0f, 0f, 0.6f)); dim.raycastTarget = true;
            dim.gameObject.AddComponent<Button>().onClick.AddListener(() => { _oddsOpen = false; BuildOdds(); });
            Image panel = Guild3D.Piece(_oddsHost, "Odds", K, "Panel_Odds_Tall", X, Y, W, H);
            // CR-271: gem packs are not random; the odds of the random caches are the real ones from the pack code
            var lines = new string[6];
            int n = 0;
            foreach (MyriadOfDragons.Save.CollectionPackSku k in MyriadOfDragons.Save.CollectionPackCatalog.AllSkus)
            {
                if (n >= 4) break;
                MyriadOfDragons.Save.CollectionPackOdds.EffectiveOdds e = MyriadOfDragons.Save.CollectionPackOdds.EffectiveChances(k);
                string nm = k.SkuId.Replace("pack_", string.Empty).Replace("_", " ");
                lines[n++] = char.ToUpperInvariant(nm[0]) + nm.Substring(1) + " " + (e.AtLeast5Star * 100.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "% / " + (e.AtLeast7Star * 100.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "%";
            }
            lines[4] = StringTable.T("shopgemspresenter.5_star_7_star_per_cache", "5 star+ / 7 star per cache");
            lines[5] = StringTable.T("shopgemspresenter.gem_packs_are_not_random", "Gem packs are not random");
            for (int i = 0; i < 6; i++)
            {
                PlateField f = PlateTextField.Load("Panel_Odds_Tall", "row_" + (i + 1), Fields);
                Text t = Guild3D.Label(panel.transform, "Row_" + i, lines[i], f.x0 * W + 36f, f.y0 * H, (f.x1 - f.x0) * W - 40f, (f.y1 - f.y0) * H, 20, Ivory, false, TextAnchor.MiddleLeft);
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 20;
            }
        }
    }
}
