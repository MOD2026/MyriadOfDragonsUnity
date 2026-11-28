using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Economy;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using Debug = UnityEngine.Debug;

namespace MyriadOfDragons.UI
{
    public class ShopItemData
    {
        public string id;
        public string title;
        public string description;
        public int goldCost;
        public int gemCost;

        /// <summary>Grants the item's reward and returns whether it could actually be fulfilled.
        /// Returning false (the card reward sequence is exhausted - see
        /// ShopPresenter.TryGrantNextUnownedCard) must leave the profile completely untouched;
        /// AttemptPurchase relies on that to decide whether currency is spent at all.</summary>
        public System.Func<PlayerProfile, bool> onPurchase;

        /// <summary>When true, <see cref="onPurchase"/> already spent currency and saved (e.g. pack receipt).</summary>
        public bool walletCommittedByCallback;

        /// <summary>
        /// When true, omitted from the live Shop grid but still reachable via
        /// <see cref="ShopPresenter.PurchaseForTests"/> (V1 EditMode contracts).
        /// Used to withhold SKUs that violate SHOP_V2_NUMBERS_PACKET without deleting test harnesses.
        /// </summary>
        public bool hideFromShopGrid;

        public ShopItemData(string id, string title, string desc, int goldCost, int gemCost,
            System.Func<PlayerProfile, bool> onPurchase, bool walletCommittedByCallback = false,
            bool hideFromShopGrid = false)
        {
            this.id = id;
            this.title = title;
            this.description = desc;
            this.goldCost = goldCost;
            this.gemCost = gemCost;
            this.onPurchase = onPurchase;
            this.walletCommittedByCallback = walletCommittedByCallback;
            this.hideFromShopGrid = hideFromShopGrid;
        }
    }

    public partial class ShopPresenter : MonoBehaviour
    {
        private GameObject canvasObj;
        private PlayerProfile player;
        private System.Action onBackToHomeAction;
        private System.Action onOpenCollectionAction;
        private System.Action onOpenBazaarAction;
        private System.Action onOpenPermitAction;

        private Text goldText;
        private Text gemsText;
        private Text energyText;
        private Text statusText;
        private Text pityBannerText;
        private readonly List<Text> packPityLineTexts = new List<Text>();
        private readonly Dictionary<int, Image> staminaTierImages = new Dictionary<int, Image>();

        // Selected-product model: catalogue tiles only select; the single primary action buys the selection.
        private ShopItemData selectedItem;
        private bool suppliesCategory;
        private readonly Dictionary<string, GameObject> tileSelectedFrames = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, Image> staminaBackings = new Dictionary<string, Image>();
        private GameObject suppliesBacking;
        private Image detailArt;
        private Text detailArtUnavailableText;
        private Text detailTitle, detailDesc, detailPrice, detailNote, primaryLabel;
        private Button primaryButton;
        private Image primaryPlateImage;
        private string _lastPurchaseFailedItemId;
        private Text tabPacksText, tabSuppliesText, tabFeaturedText;
        private int _shopTab = 1;   // 0 FEATURED, 1 CARD PACKS, 2 SUPPLIES (MS-51)

        private List<ShopItemData> shopItems;
        private PackReceiptResult _pendingPackReceipt;
        private RetentionTelemetryOutbox _telemetryOutbox;

        public GameObject CanvasObjectForTests => canvasObj;

        /// <summary>True while any cached reference into the built screen (canvas, header/status texts,
        /// pity texts, stamina tier images, a pending pack receipt) is still held. Torn-down: all false.</summary>
        public bool HoldsScreenReferencesForTests =>
            canvasObj != null || goldText != null || gemsText != null || energyText != null
            || statusText != null || pityBannerText != null || packPityLineTexts.Count > 0
            || staminaTierImages.Count > 0 || _pendingPackReceipt != null;

        /// <summary>Exposed for tests: inject fake-gateway outbox for Stamina-cap emit checks.</summary>
        public RetentionTelemetryOutbox TelemetryOutboxForTests => _telemetryOutbox;

        public void Initialize(PlayerProfile profile, System.Action onBackToHome, System.Action onOpenCollection = null,
            RetentionTelemetryOutbox telemetryOutbox = null, System.Action onOpenBazaar = null, System.Action onOpenPermit = null)
        {
            this.player = profile;
            QuestChainCounters.Increment("open_shop");
            MyriadOfDragons.Metagame.FunnelTelemetryServices.Record(MyriadOfDragons.Metagame.FunnelSteps.ShopOpen);      // MT-37 funnel
            _ = MyriadOfDragons.Purchasing.WalletRefresh.RefreshAsync();      // MT-20: the paid Gems balance for the header and the affordability check
            this.onBackToHomeAction = onBackToHome;
            this.onOpenCollectionAction = onOpenCollection;
            this.onOpenBazaarAction = onOpenBazaar;
            this.onOpenPermitAction = onOpenPermit;
            _telemetryOutbox = telemetryOutbox ?? new RetentionTelemetryOutbox(RetentionTelemetryGatewayFactory.Create());

            if (player != null)
                ShopStaminaCatalog.NormalizeLadderFields(player);
            // MT-201: the closed-test tester gift (once; edit-mode tests, which build the Shop on exact balances, never reach it)
            int testerGift = Application.isPlaying ? ClosedTestGemGift.TryGrant(player) : 0;

            SetupShopItems();
            BuildUI();
            ScreenInputGuard.Apply(canvasObj);
            RefreshStaminaBuyButtons();
            if (testerGift > 0) SetShopStatus(string.Format(StringTable.T("shoppresenter.tester_gift", "Tester gift: {0} Gems"), testerGift));
            RecoverPaidPurchases();
        }

        /// <summary>MT-23: finishes purchases that were paid but never delivered (potions and stub items here; packs and VIP plans too if the launch recovery could not), then shows a recovered pack's normal reward screen once.</summary>
        private void RecoverPaidPurchases()
        {
            if (player == null) return;
            try
            {
                MyriadOfDragons.Purchasing.PaidPurchaseRecovery.Recover(MyriadOfDragons.Purchasing.WalletServices.Wallet, new MyriadOfDragons.Purchasing.LaunchDelivery(), new ShopItemDelivery(this));
                if (MyriadOfDragons.Purchasing.PaidPurchaseRecovery.RecoveredPackReceipts.Count > 0 && canvasObj != null)
                {
                    PackReceiptResult receipt = MyriadOfDragons.Purchasing.PaidPurchaseRecovery.RecoveredPackReceipts.Dequeue();
                    RefreshPityDisplay();
                    PackOpenOverlayPresenter.Show(canvasObj.transform, receipt, onDismiss: RefreshResourceDisplay,
                        onOpenCollection: onOpenCollectionAction == null ? null : () => { TeardownUI(); onOpenCollectionAction.Invoke(); }, ownershipProfile: player);
                }
                RefreshResourceDisplay();
            }
            catch (System.Exception) { }
        }

        /// <summary>Delivers a paid shop item (Energy Potion, stub item) through its own purchase callback, once.</summary>
        private sealed class ShopItemDelivery : MyriadOfDragons.Purchasing.IPaidDelivery
        {
            private readonly ShopPresenter _shop;
            public ShopItemDelivery(ShopPresenter shop) { _shop = shop; }

            public bool TryDeliver(MyriadOfDragons.Purchasing.PendingSpend p)
            {
                if (p == null || p.kind != "shop" || _shop.shopItems == null) return false;
                ShopItemData item = _shop.shopItems.Find(i => i.id == p.skuId);
                if (item == null || item.walletCommittedByCallback || item.onPurchase == null) return false;
                if (!item.onPurchase.Invoke(_shop.player)) return false;
                MyriadOfDragons.Save.SaveSystem.Save(_shop.player);
                return true;
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Exposed for tests: the real "BUY" button calls the private AttemptPurchase()
        /// directly - EditMode tests have no way to click a UI Button, so this is the only way to
        /// exercise the real purchase handler (affordability gate, reward fulfillment, and the
        /// currency-spend-only-on-fulfillment ordering) rather than reimplementing it in a test.
        /// Returns whether the item existed by id - not whether the purchase itself succeeded, so
        /// a test asserts the real, resulting profile state rather than a return value standing
        /// in for it.
        ///
        /// CC12-MS-SHOP-COPY-AND-FALLBACK-FIX-252: gated out of production/release player builds -
        /// does not exist at all outside the Editor or a Development Build, so it cannot be reached
        /// by any production code path. Every real caller is under Assets/Tests/ (17 files,
        /// confirmed by grep before this change), all run with UNITY_EDITOR or DEVELOPMENT_BUILD
        /// defined - no test coverage lost.</summary>
        public bool PurchaseForTests(string itemId, string receiptId = null)
        {
            ShopItemData item = shopItems?.Find(i => i.id == itemId);
            if (item == null) return false;
            AttemptPurchase(item, receiptId);
            return true;
        }
#endif

        /// <summary>
        /// The one card a pack purchase actually placed into cardCollection used to be a single
        /// hardcoded literal per item - "warrior" for the Novice pack (no ownership check, so a
        /// second purchase silently duplicated it), and "dragon" for the Dragon Booster, an id
        /// that reads as a real database entry but is exactly the kind of placeholder grant this
        /// release feature exists to remove (rarity 7, no verified art/balance pass behind it -
        /// excluded by literal id below, not by any new "is this card legitimate" heuristic).
        ///
        /// PlaceholderCardId is the sole, explicit exclusion - not a general rarity/quality
        /// filter (requirement: "no new economy balancing, randomness, rarity system"). The rest
        /// of the sequence is simply CardDatabase.AllCards in its own existing file order, which
        /// is already the deterministic ordering authority other code in this project relies on
        /// (e.g. deck-persistence tests already slice AllCards the same way) - not a second,
        /// hand-maintained id list that could drift out of sync with the real database.
        /// </summary>
        private const string PlaceholderCardId = "dragon";

        /// <summary>
        /// Grants the next real card id from CardDatabase.AllCards (in the database's own fixed
        /// order) that isn't already in profile.cardCollection and isn't the placeholder id -
        /// the one fixed, deterministic reward sequence every card-granting Shop item draws from.
        /// Returns false, touching nothing, if every real card is already owned (sequence
        /// exhausted) - AttemptPurchase relies on this to withhold currency in that case.
        /// </summary>
        private static bool TryGrantNextUnownedCard(PlayerProfile profile)
        {
            CardDatabase database = CardDatabase.Instance;
            if (database == null) return false;

            foreach (Card card in database.AllCards)
            {
                if (card.Retired || card.Id == PlaceholderCardId) continue;
                if (CollectionProgression.OwnsAnyCopy(profile, card.Id)) continue;

                if (CollectionProgression.TryGrantFirstCopy(profile, card.Id, id => database.GetCard(id) != null))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Exposed for tests: overlay draw row after a gem pack purchase.</summary>
        public Transform PackDrawContentForTests =>
            canvasObj != null ? PackOpenOverlayPresenter.DrawContentForTests(canvasObj.transform) : null;

        /// <summary>Exposed for tests: sequential reveal controller on the pack overlay.</summary>
        public PackOpenRevealRunner PackRevealRunnerForTests =>
            canvasObj != null ? PackOpenOverlayPresenter.RevealRunnerForTests(canvasObj.transform) : null;

        /// <summary>Test-only: pin gem-pack <see cref="System.Random"/> so pack draws are
        /// reproducible across EditMode runs (production stays unseeded).</summary>
        private static int? _packRngSeedForTests;

        public static void SetPackRngSeedForTests(int seed) => _packRngSeedForTests = seed;

        public static void ClearPackRngSeedForTests() => _packRngSeedForTests = null;

        /// <summary>Exposed for tests: Shop status line after ladder blocks or successful purchase.</summary>
        public string ShopStatusTextForTests => statusText != null ? statusText.text : null;

        /// <summary>Exposed for tests: whether a live grid tile exists for the SKU (hidden V1 stubs excluded).</summary>
        public bool ShopGridContainsSkuForTests(string skuId) =>
            canvasObj != null && canvasObj.transform.Find($"ShopGrid/ShopCard_{skuId}") != null;

        /// <summary>Exposed for tests: Stamina ladder BUY interactable state after RefreshStaminaBuyButtons.</summary>
        public bool StaminaBuyButtonInteractableForTests(int gemCost)
        {
            if (canvasObj == null) return false;
            if (player == null) return false;
            bool hasNext = ShopStaminaCatalog.TryGetNextGemCost(player, ShopStaminaCatalog.NowUtcTicks(), out int nextCost, out _);
            return hasNext && gemCost == nextCost;
        }

        /// <summary>Exposed for tests: the sku id currently shown in the detail panel.</summary>
        public string SelectedItemIdForTests => selectedItem?.id;

        /// <summary>MT-58: the open tab (0 FEATURED, 1 CARD PACKS, 2 SUPPLIES).</summary>
        public int ShopTabForTests => _shopTab;

        /// <summary>Exposed for tests: select a product exactly as tapping its catalogue tile does.</summary>
        public bool SelectItemForTests(string itemId)
        {
            ShopItemData item = shopItems?.Find(i => i.id == itemId);
            if (item == null || item.hideFromShopGrid) return false;
            SelectItem(item);
            return true;
        }

        private string _currentPurchaseAttemptReceiptId;

        public static bool TryOpenGemPack(PlayerProfile profile, string skuId, string receiptId, out PackReceiptResult result, bool gemsPrepaid = false)
        {
            result = null;
            if (profile == null) return false;
            if (string.IsNullOrEmpty(receiptId))
                throw new System.ArgumentException("receiptId must be a valid non-empty transaction id to ensure idempotency.", nameof(receiptId));

            var rng = _packRngSeedForTests.HasValue
                ? new System.Random(_packRngSeedForTests.Value)
                : new System.Random();
            result = new PackReceiptResult();
            bool opened = gemsPrepaid
                ? CollectionPackReceiptService.TryOpenPackPrepaid(profile, skuId, rng, receiptId, out result)
                : CollectionPackReceiptService.TryOpenPack(profile, skuId, rng, receiptId, out result);
            if (!opened)
            {
                Debug.Log($"Gem pack '{skuId}' could not open: {result.Error}");
                return false;
            }

            return true;
        }

        private void SetupShopItems()
        {
            shopItems = new List<ShopItemData>();

            // --- SHOP_V2_NUMBERS_PACKET locked Packs (prices + draw counts from CollectionPackCatalog) ---
            shopItems.Add(CreateLockedGemPackItem(
                CollectionPackCatalog.SingleSigilSkuId, StringTable.T("shoppresenter.single_sigil", "Single Sigil"),
                // CC12-MS-SHOP-COPY-AND-FALLBACK-FIX-252: "best gem/card value" was an
                // unsubstantiated comparative claim - nothing in CollectionPackCatalog actually
                // compares SingleSigil's GemsPerCard against the other three SKUs to back it.
                // Neutral, contract-backed wording only, matching the sibling packs' own format.
                sku => $"{sku.NormalDrawCount} Normal draw ({sku.GemsPerCard:0.#} Gems/card)."));
            shopItems.Add(CreateLockedGemPackItem(
                CollectionPackCatalog.ScoutCacheSkuId, StringTable.T("shoppresenter.scout_cache", "Scout Cache"),
                sku => $"{sku.NormalDrawCount} Normal + {sku.HighDrawCount} High — at least one {sku.FloorMinRarity}★+ ({sku.GemsPerCard:0.#} Gems/card)."));
            shopItems.Add(CreateLockedGemPackItem(
                CollectionPackCatalog.WarbandCacheSkuId, StringTable.T("shoppresenter.warband_cache", "Warband Cache"),
                sku => $"{sku.NormalDrawCount} Normal + {sku.HighDrawCount} High — at least one {sku.FloorMinRarity}★+ ({sku.GemsPerCard:0.#} Gems/card)."));
            shopItems.Add(CreateLockedGemPackItem(
                CollectionPackCatalog.LegionCacheSkuId, StringTable.T("shoppresenter.legion_cache", "Legion Cache"),
                sku => $"{sku.NormalDrawCount} Normal + {sku.HighDrawCount} High — at least one {sku.FloorMinRarity}★+ ({sku.GemsPerCard:0.#} Gems/card)."));

            if (!CollectionPackCatalog.HasInverseGemPerCardOrdering())
                Debug.LogError("[Shop] CollectionPackCatalog lost inverse gem/card order (SHOP_V2 lock).");

            // --- Resources (SHOP_V2 Stamina ladder — prices/grant/cap from ShopStaminaCatalog) ---
            foreach (int gemCost in ShopStaminaCatalog.GemCosts)
                shopItems.Add(CreateStaminaPotionItem(ShopStaminaCatalog.SkuIdForGemCost(gemCost), gemCost));

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // CC12-MS-SHOP-COPY-AND-FALLBACK-FIX-252: these V1 stub SKUs are already withheld from
            // the visible grid, but were still real entries in `shopItems` in every build, including
            // production - reachable by anything that could call PurchaseForTests (itself now also
            // gated below) or AttemptPurchase with their id directly. Gated here too, so they do not
            // exist in `shopItems` at all outside the Editor or a Development Build - the eight live
            // SKUs are unaffected. UNITY_EDITOR covers every EditMode test run; DEVELOPMENT_BUILD
            // covers PlayMode tests run against a built player - full existing test coverage
            // (17 files under Assets/Tests/ call PurchaseForTests) is preserved in both contexts.
            // --- V1 leftovers withheld from live grid (still PurchaseForTests) ---
            shopItems.Add(new ShopItemData(
                ShopV1StubCatalog.NovicePackId, StringTable.T("shoppresenter.novice_card_pack", "Novice Card Pack"), "V1 stub — withheld (bypasses pack pity).",
                ShopV1StubCatalog.NoviceGoldCost, 0, (p) =>
                {
                    bool granted = TryGrantNextUnownedCard(p);
                    if (granted) Debug.Log("Purchased Novice Card Pack! Added a new card to your collection.");
                    else Debug.Log("Novice Card Pack: your collection already contains every available card.");
                    return granted;
                }, hideFromShopGrid: true));

            shopItems.Add(new ShopItemData(
                ShopV1StubCatalog.DragonBoosterId, StringTable.T("shoppresenter.dragon_booster", "Dragon Booster"), "V1 stub — withheld (beats Singles gem/card).",
                0, ShopV1StubCatalog.DragonBoosterGemCost, (p) =>
                {
                    bool granted = TryGrantNextUnownedCard(p);
                    if (granted) Debug.Log("Purchased Dragon Booster! Added a new card to your collection.");
                    else Debug.Log("Dragon Booster: your collection already contains every available card.");
                    return granted;
                }, hideFromShopGrid: true));

            shopItems.Add(new ShopItemData(
                ShopV1StubCatalog.GoldVaultId, StringTable.T("shoppresenter.gold_vault", "Gold Vault"), "V1 stub — withheld (no Phase-1 Gem→Gold).",
                0, ShopV1StubCatalog.GoldVaultGemCost, (p) =>
                {
                    bool granted = CurrencyManager.AddCurrency(p, CurrencyType.Gold, ShopV1StubCatalog.GoldVaultGoldGrant, persist: false);
                    if (granted) Debug.Log($"Purchased {ShopV1StubCatalog.GoldVaultGoldGrant:N0} Gold!");
                    return granted;
                }, hideFromShopGrid: true));
#endif
        }

        /// <summary>Gem pack tile priced from <see cref="CollectionPackCatalog"/> — sole lock authority.</summary>
        private ShopItemData CreateLockedGemPackItem(string skuId, string title,
            System.Func<CollectionPackSku, string> descriptionFactory)
        {
            if (!CollectionPackCatalog.TryGetSku(skuId, out CollectionPackSku sku))
            {
                Debug.LogError($"[Shop] Missing locked SKU '{skuId}' in CollectionPackCatalog.");
                return new ShopItemData(skuId, title, "Catalog miss", 0, 0, _ => false);
            }

            string description = descriptionFactory(sku);
            return new ShopItemData(skuId, title, description, 0, sku.GemCost, p =>
            {
                string receiptId = _currentPurchaseAttemptReceiptId;
                if (!TryOpenGemPack(p, skuId, receiptId, out PackReceiptResult r, _attemptGemsPrepaid)) return false;
                _pendingPackReceipt = r;
                return true;
            }, walletCommittedByCallback: true);
        }

        /// <summary>SHOP_V2 Stamina ladder row — escalate-in-order + 4/24h cap via <see cref="ShopStaminaCatalog"/>.</summary>
        private ShopItemData CreateStaminaPotionItem(string id, int gemCost)
        {
            int grant = ShopStaminaCatalog.StaminaGrantPerPotion;
            return new ShopItemData(
                id,
                // CC12-MS-PACK-REVEAL-FEEDBACK-270: "Stamina Potion" named a consumable item type
                // this game has no contract for - every other real Stamina surface (AvatarPresenter,
                // CampaignMapPresenter, HomeV3UiLibrary's resource pill) calls this resource plain
                // "Stamina". "Stamina Refill" names the real mechanic (CurrencyManager.RestoreStamina)
                // without inventing fiction. Price/+50 grant/ladder rules are unchanged below.
                $"Stamina Refill ({gemCost})",
                $"+{grant} Stamina ({gemCost} Gems). Next tier only · max {ShopStaminaCatalog.MaxPurchasesPerRollingDay}/24h.",
                0,
                gemCost,
                p =>
                {
                    long now = ShopStaminaCatalog.NowUtcTicks();
                    if (!ShopStaminaCatalog.IsGemCostAllowedNow(p, gemCost, now, out string ladderError))
                    {
                        Debug.Log($"Stamina ladder blocked: {ladderError}");
                        return false;
                    }

                    bool granted = CurrencyManager.RestoreStamina(p, grant, persist: false);
                    if (!granted) return false;

                    ShopStaminaCatalog.RecordSuccessfulPurchase(p, now);
                    Debug.Log($"Restored +{grant} Stamina ({gemCost} Gems)!");
                    return true;
                });
        }

        private void BuildUI()
        {
            TeardownUI();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            staminaTierImages.Clear();

            // 1. Canvas Setup
            canvasObj = new GameObject("ShopCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            // The Shop4 plates contain the approved merchant scene as part of their full-resolution art.
            // Keep it sharp: the global backdrop pass downsamples full-screen images to 480x270 and
            // applies a heavy 0.52 tint, which is appropriate for scenery behind UI but not for this
            // art-led storefront. The plates already carry their own light panel contrast treatment.
            canvasObj.AddComponent<NoBackdropTreatment>();
            CanvasGroup shopEntryGroup = canvasObj.GetComponent<CanvasGroup>();
            if (shopEntryGroup == null) shopEntryGroup = canvasObj.AddComponent<CanvasGroup>();
            canvasObj.AddComponent<UiWhiteImageAudit>().Label = "Shop";
            canvasObj.AddComponent<UITransitionDriver>().Begin(true, false);
            Canvas canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            // Presentation pass: approved entry fade; input is owned only once the screen is fully in.
            if (Application.isPlaying)
                StartCoroutine(ScreenTransitionPresentation.FadeInGated(
                    shopEntryGroup, ScreenTransitionPresentation.EntryFadeMs, MotionPolicy.ReduceMotion));

            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = UISharedFoundation.MatchWidthOrHeight;

            // 2. GUI-6: one plain background under the Shop4DV1 plate views (the V1 shell, status-bar cover, runtime backdrop, kit layer, Home pills and tab hit objects are gone)
            GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgObj.transform.SetParent(canvasObj.transform, false);
            Image bgImg = bgObj.GetComponent<Image>();
            bgImg.color = new Color(0.04f, 0.035f, 0.05f, 1f);
            bgImg.raycastTarget = false;
            UISharedFoundation.StretchFull(bgObj.GetComponent<RectTransform>());

            // HeaderBar stays a full-screen transparent host so MetagameNavigationSpine and other callers keep resolving "HeaderBar/Btn_Back".
            GameObject topBar = new GameObject("HeaderBar", typeof(RectTransform), typeof(Image));
            topBar.transform.SetParent(canvasObj.transform, false);
            Image topBarBg = topBar.GetComponent<Image>();
            topBarBg.color = new Color(0f, 0f, 0f, 0f);
            topBarBg.raycastTarget = false;
            UISharedFoundation.StretchFull(topBar.GetComponent<RectTransform>());

            Text shopTitle = CreateTextElement(topBar.transform, "Title", StringTable.T("shoppresenter.shop", "SHOP"), Vector2.zero, 32, TextAnchor.MiddleCenter).GetComponent<Text>();
            SetScreenRectFromTopLeftPixels(shopTitle.rectTransform, 680f, 40f, 560f, 60f);
            shopTitle.resizeTextForBestFit = true; shopTitle.resizeTextMinSize = 18; shopTitle.resizeTextMaxSize = 32;
            shopTitle.horizontalOverflow = HorizontalWrapMode.Overflow; shopTitle.verticalOverflow = VerticalWrapMode.Overflow;
            shopTitle.raycastTarget = false;

            // The one shared Back (UiBackButton); still resolves as "HeaderBar/Btn_Back".
            Button shopBack = UiBackButton.Create(topBar.transform, () => onBackToHomeAction?.Invoke());
            /* CR-1296: the shared Back plate (arrow on the ornate plate) as on every other screen; the Shop-only empty plate with a plain BACK word is no longer applied */

            // The status copy owns its own text band; the former opaque black shelf hid the approved plate.

            GameObject statusObj = CreateTextElement(canvasObj.transform, "ShopStatus", StringTable.T("shoppresenter.select_a_product_then_press_buy", "Select a product, then press BUY."),
                Vector2.zero, 22, TextAnchor.MiddleCenter);
            statusText = statusObj.GetComponent<Text>();
            statusText.color = new Color(0.9f, 0.82f, 0.64f);
            statusText.resizeTextForBestFit = true;
            statusText.resizeTextMinSize = 18;
            statusText.resizeTextMaxSize = 22;
            SetScreenRectFromTopLeftPixels(statusObj.GetComponent<RectTransform>(), 170f, 946f, 960f, 990f);
            statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
            statusText.verticalOverflow = VerticalWrapMode.Truncate;
            statusObj.SetActive(false);

            // Pity progress is shown ONCE per applicable offer, on its own tile ("PityLine"). The old shop-wide banner sat on top
            // of the tab row (overlapping BAZAAR) and repeated the same figures, so it is gone.

            // 4. Shop Items — packs over left shell wells; stamina ladder over right sidebar rows.
            BuildShopGrid();
            BuildShopV2Visuals();
        }



        private Text CreateNavButton(Transform parent, string name, string label, Vector4 wellPx, System.Action onClick)
        {
            GameObject btn = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
UIInteractionStateAttachment.Attach(btn.GetComponent<Button>(), UIDesignTokens.FrameTier.Tier3Utility);
            btn.transform.SetParent(parent, false);
            SetShellWellPx(btn.GetComponent<RectTransform>(), wellPx);
            ApplyShellWellHitTarget(btn.GetComponent<Button>(), btn.GetComponent<Image>());
            GameObject t = CreateWellText(btn.transform, "Text", label, 26, TextAnchor.MiddleCenter);
            btn.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
            return t.GetComponent<Text>();
        }

        private void SetCategory(bool supplies) => SetTab(supplies ? 2 : 1);

        /// <summary>MS-51: 0 FEATURED (the three caches only), 1 CARD PACKS (Single Sigil and the caches), 2 SUPPLIES (stamina ladder and the Permit row).</summary>
        private void SetTab(int tab)
        {
            _shopTab = tab;
            bool supplies = tab == 2, featured = tab == 0;
            suppliesCategory = supplies;
            // GUI-5.2: the review-build overlay (ShopSuppliesReviewKit: demo values over an opaque cover) is gone; the real rows draw and sell
            if (canvasObj == null) return;
            if (_featuredLayer != null)
            {
                _featuredLayer.SetActive(featured);
                if (featured) _featuredLayer.transform.SetAsFirstSibling(); // selection sparkle is behind tab labels and all kit text
            }
            if (featured && _featuredLayer != null && !MotionPolicy.ReduceMotion)      // CR-241 (6): falling sparkles over the three chest cards
                for (int fx = 0; fx < 3; fx++)
                    RewardFxPlayer.Play(_featuredLayer.transform, new Vector2(260f + fx * 330f, 330f), new[] { new RewardFxLayer(RewardFxPlan.Root + "FX_Sparkle_Fall_160x480_8f", new Vector2(320f, 640f), Vector2.zero, fx * 0.2f) });
            Transform grid = canvasObj.transform.Find("ShopGrid");
            if (grid != null)
            {
                foreach (Transform child in grid)
                {
                    if (!child.name.StartsWith("ShopCard_")) continue;
                    bool isSupply = IsStaminaLadderSku(child.name.Substring("ShopCard_".Length));
                    child.gameObject.SetActive(!featured && isSupply == supplies);
                }
            }
            if (suppliesBacking != null) suppliesBacking.SetActive(supplies);
            if (_permitSection != null) { _permitSection.SetActive(supplies); RefreshPermitSection(); }
            UpdateShopV2Tabs(tab);
            Color on = new Color(1f, 0.86f, 0.45f), off = new Color(0.7f, 0.7f, 0.72f);
            if (tabFeaturedText != null) tabFeaturedText.color = featured ? on : off;
            if (tabPacksText != null) tabPacksText.color = tab == 1 ? on : off;
            if (tabSuppliesText != null) tabSuppliesText.color = supplies ? on : off;

            ShopItemData pick = null;
            if (featured) pick = shopItems.Find(i => i.id == CollectionPackCatalog.ScoutCacheSkuId);
            if (pick == null && supplies && player != null
                && ShopStaminaCatalog.TryGetNextGemCost(player, ShopStaminaCatalog.NowUtcTicks(), out int next, out _))
                pick = shopItems.Find(i => i.id == ShopStaminaCatalog.SkuIdForGemCost(next));
            if (pick == null)
                pick = shopItems.Find(i => !i.hideFromShopGrid && IsStaminaLadderSku(i.id) == supplies);
            SelectItem(pick);
        }

        private void BuildShopGrid()
        {
            packPityLineTexts.Clear();
            staminaTierImages.Clear();
            tileSelectedFrames.Clear();
            staminaBackings.Clear();

            GameObject gridObj = new GameObject("ShopGrid", typeof(RectTransform));
            gridObj.transform.SetParent(canvasObj.transform, false);
            UISharedFoundation.StretchFull(gridObj.GetComponent<RectTransform>());
            suppliesBacking = CreateBacking(gridObj.transform, "SuppliesBacking", 20f, 226f, 1150f, 902f);
            suppliesBacking.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            suppliesBacking.SetActive(false);

            // the legacy detail panel keeps the purchase objects the logic and the tests address, but it is not drawn: the plate views own the detail
            GameObject detailPanel = new GameObject("DetailPanel", typeof(RectTransform));
            detailPanel.transform.SetParent(canvasObj.transform, false);
            SetScreenRectFromTopLeftPixels(detailPanel.GetComponent<RectTransform>(), 1184f, 248f, 1848f, 952f);
            BuildDetailPanel(detailPanel.transform);
            detailPanel.SetActive(false);

            int packIndex = 0, staminaIndex = 0;
            foreach (var item in shopItems)
            {
                if (item == null || item.hideFromShopGrid) continue;
                if (IsStaminaLadderSku(item.id))
                {
                    if (staminaIndex >= 4) continue;
                    CreateStaminaShopCardTile(gridObj.transform, item, 0f, 0f, 1f, 1f, staminaIndex + 1);
                    staminaIndex++;
                }
                else
                {
                    if (packIndex >= 4) continue;
                    CreateGemPackShopCardTile(gridObj.transform, item, 0f, 0f, 1f, 1f);
                    packIndex++;
                }
            }
            SetCategory(false);
            ScreenMotion.Attach(canvasObj.transform, AmbientPreset.GoldDust);
        }


        private GameObject CreateBacking(Transform parent, string name, float l, float t, float r, float b)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            SetScreenRectFromTopLeftPixels(go.GetComponent<RectTransform>(), l, t, r, b);
            Image img = go.GetComponent<Image>();
            img.sprite = null;
            img.color = new Color(0.06f, 0.08f, 0.12f, 1f);
            img.raycastTarget = false;
            return go;
        }

        private void BuildDetailPanel(Transform panel)
        {
            // Panel is (1184,248,664,704); wells are top-left normalised.
            GameObject artObj = new GameObject("DetailArt", typeof(RectTransform), typeof(Image));
            artObj.transform.SetParent(panel, false);
            detailArt = artObj.GetComponent<Image>();
            detailArt.raycastTarget = false;
            detailArt.preserveAspect = true;
            ShopV1UiLibrary.SetNormalizedWellFromTopLeft(artObj.GetComponent<RectTransform>(), new Vector4(0.27f, 0.005f, 0.46f, 0.185f)); // MS-43/46: smaller art so the ODDS section fits above BUY
            detailArtUnavailableText = CreateWellText(artObj.transform, "ArtUnavailable", "ART\nLOADING", 18, TextAnchor.MiddleCenter).GetComponent<Text>();
            detailArtUnavailableText.color = new Color(0.85f, 0.55f, 0.5f, 0.9f);
            detailArtUnavailableText.gameObject.SetActive(false);

            detailTitle = MakeDetailText(panel, "DetailTitle", 34, TextAnchor.MiddleCenter, new Vector4(0.05f, 0.192f, 0.90f, 0.055f));
            detailPrice = MakeDetailText(panel, "DetailPrice", 28, TextAnchor.MiddleCenter, new Vector4(0.05f, 0.247f, 0.90f, 0.045f));
            detailPrice.color = new Color(1f, 0.86f, 0.45f);
            detailDesc = MakeDetailText(panel, "DetailReward", 22, TextAnchor.UpperCenter, new Vector4(0.06f, 0.292f, 0.88f, 0.09f));
            detailNote = MakeDetailText(panel, "DetailNote", 22, TextAnchor.UpperCenter, new Vector4(0.06f, 0.381f, 0.88f, 0.04f));
            detailNote.color = new Color(0.9f, 0.7f, 0.5f);
            // WH-84d: Shop3DV1 owns the seven odds rows. Do not create the legacy
            // OddsSection at all; it is rebuilt during every Shop refresh otherwise.
            BuildPermitSection();

            // Single primary action (1392,840,424,88): visible plate (non-raycast) + one presenter-owned hit target.
            GameObject plate = new GameObject("PrimaryPlate", typeof(RectTransform), typeof(Image));
            plate.transform.SetParent(canvasObj.transform, false);
            SetScreenRectFromTopLeftPixels(plate.GetComponent<RectTransform>(), 1392f, 944f, 1816f, 1032f); // MS-43: moved down; the ODDS section sits above it
            Image plateImg = plate.GetComponent<Image>();
            // WH-68: no ShopV1 green plate; the BUY surface is the gold plate of the ShopV2 detail sheet (this object stays as the non-drawn plate holder)
            plateImg.sprite = null; plateImg.color = new Color(1f, 1f, 1f, 0f);
            plateImg.raycastTarget = false;
            primaryPlateImage = plateImg;

            GameObject buy = new GameObject("Btn_Buy", typeof(RectTransform), typeof(Image), typeof(Button));
UIInteractionStateAttachment.Attach(buy.GetComponent<Button>(), UIDesignTokens.FrameTier.Tier3Utility);
            buy.transform.SetParent(canvasObj.transform, false);
            SetScreenRectFromTopLeftPixels(buy.GetComponent<RectTransform>(), 1392f, 944f, 1816f, 1032f);
            ApplyShellWellHitTarget(buy.GetComponent<Button>(), buy.GetComponent<Image>());
            TouchTarget.Expand(buy.GetComponent<Button>());
            buy.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.004f);
            buy.GetComponent<Image>().raycastTarget = true;
            primaryButton = buy.GetComponent<Button>();
            primaryLabel = CreateWellText(buy.transform, "PriceText", StringTable.T("shoppresenter.buy", "BUY"), 30, TextAnchor.MiddleCenter).GetComponent<Text>();
            PlateTextField.Place(buy.GetComponent<RectTransform>(), primaryLabel,
                PlateTextField.Load("Shop_Stamina_NextButton_BUY", "buy_label"));
            primaryButton.onClick.AddListener(() => { if (selectedItem != null) AttemptPurchase(selectedItem); });
        }

        // ---- MS-50 (MS-48 released): the EVOLUTION PERMIT row in SUPPLIES. A balance, the weekly free claim and a one-line use: no price and no buy button
        // (Permits are never sold). Weekly claim and hoard come from CollectionSchemaRules; the claim is the existing weekly grant (HomePagePresenter.TryClaimManualWeeklyPermits).
        private GameObject _permitSection;
        private Text _permitBalance, _permitStatus;
        private Image[] _permitPips;
        private Button _permitClaimButton;

        public static string PermitUseLine => StringTable.T("shoppresenter.earned_permit_used_with_card_evoluti", "Earned Permit used with card Evolution requirements."); // docs/UI_COPY_D79 shop.item.evolution_permit.purpose

        private void BuildPermitSection()
        {
            _permitSection = new GameObject("PermitSection", typeof(RectTransform));
            _permitSection.transform.SetParent(canvasObj.transform, false);
            UISharedFoundation.StretchFull(_permitSection.GetComponent<RectTransform>());
            Transform root = _permitSection.transform;
            Text title = PermitText(root, "PermitTitle", StringTable.T("shoppresenter.evolution_permit", "EVOLUTION PERMIT"), 1204f, 548f, 628f, 40f, 30, TextAnchor.MiddleLeft);
            title.color = new Color(1f, 0.86f, 0.45f);
            _permitBalance = PermitText(root, "PermitBalance", string.Empty, 1204f, 592f, 628f, 40f, 28, TextAnchor.MiddleLeft);
            // MS-52 (UX72_Supplies): one pip per hoard slot, filled for the balance (the real hoard cap and balance).
            int hoard = CollectionSchemaRules.AscensionPermitHoardCap;
            _permitPips = new Image[hoard];
            for (int i = 0; i < hoard; i++)
            {
                GameObject pip = new GameObject("PermitPip_" + i, typeof(RectTransform), typeof(Image));
                pip.transform.SetParent(root, false);
                SetScreenRectFromTopLeftPixels(pip.GetComponent<RectTransform>(), 1214f + i * 52f, 640f, 1214f + i * 52f + 30f, 670f);
                pip.GetComponent<RectTransform>().localRotation = Quaternion.Euler(0f, 0f, 45f);
                _permitPips[i] = pip.GetComponent<Image>();
                _permitPips[i].raycastTarget = false;
            }
            Text use = PermitText(root, "PermitUse", PermitUseLine, 1204f, 688f, 628f, 60f, 24, TextAnchor.UpperLeft);
            use.horizontalOverflow = HorizontalWrapMode.Wrap;
            Text weekly = PermitText(root, "PermitWeekly", $"Free claim: {CollectionSchemaRules.AscensionPermitsPerTrustedWeek} per week. Holds up to {CollectionSchemaRules.AscensionPermitHoardCap}.",
                1204f, 752f, 628f, 40f, 24, TextAnchor.UpperLeft);
            weekly.horizontalOverflow = HorizontalWrapMode.Wrap;

            GameObject btn = new GameObject("Btn_PermitClaim", typeof(RectTransform), typeof(Image), typeof(Button));
UIInteractionStateAttachment.Attach(btn.GetComponent<Button>(), UIDesignTokens.FrameTier.Tier3Utility);
            btn.transform.SetParent(root, false);
            SetScreenRectFromTopLeftPixels(btn.GetComponent<RectTransform>(), 1264f, 800f, 1772f, 872f);
            Image bi = btn.GetComponent<Image>();
            // WH-72: the visible plate is its own image (Settings3DV1 Header_Primary, drawn under the button) so it always shows; the button itself is the transparent hit region
            GameObject plateGo = new GameObject("PermitClaimPlate", typeof(RectTransform), typeof(Image));
            plateGo.transform.SetParent(root, false);
            plateGo.transform.SetSiblingIndex(btn.transform.GetSiblingIndex());
            SetScreenRectFromTopLeftPixels(plateGo.GetComponent<RectTransform>(), 1264f, 800f, 1772f, 872f);
            Image pi = plateGo.GetComponent<Image>(); pi.sprite = Guild3D.Get(Guild3D.Settings, "Header_Primary"); pi.type = Image.Type.Simple; pi.preserveAspect = true; pi.raycastTarget = false;
            if (pi.sprite == null) pi.color = new Color(0.16f, 0.36f, 0.3f, 1f);
            bi.sprite = null; bi.color = new Color(1f, 1f, 1f, 0.004f);
            _permitClaimButton = btn.GetComponent<Button>();
            _permitClaimButton.gameObject.SetActive(MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled);
            _permitClaimButton.targetGraphic = bi;
            _permitClaimButton.onClick.AddListener(() => { _ = ClaimPermitAsync(); });
            // MS-60: this panel is the ONLY Permit UI. The standalone EXPEDITION PERMIT screen is no longer reachable; the claim runs here (MS-52 server-claim logic unchanged).
            Text bl = CreateWellText(btn.transform, "Text", StringTable.T("shoppresenter.claim_weekly", "CLAIM WEEKLY"), 28, TextAnchor.MiddleCenter).GetComponent<Text>();
            UISharedFoundation.StretchFull(bl.rectTransform);
            _permitStatus = PermitText(root, "PermitStatus", string.Empty, 1204f, 878f, 628f, 58f, 22, TextAnchor.UpperCenter);
            _permitStatus.horizontalOverflow = HorizontalWrapMode.Wrap;
            _permitSection.SetActive(false);
        }

        private Text PermitText(Transform parent, string name, string content, float left, float top, float w, float h, int size, TextAnchor anchor)
        {
            GameObject go = CreateWellText(parent, name, content, size, anchor);
            SetScreenRectFromTopLeftPixels(go.GetComponent<RectTransform>(), left, top, left + w, top + h);
            Text t = go.GetComponent<Text>();
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 18;
            t.resizeTextMaxSize = size;
            t.fontSize = size;
            return t;
        }

        private const string PermitActivityId = "ascensionPermit.weekly";
        private MyriadOfDragons.Empire.IPermitWeekKeyGateway _permitGateway;
        private bool _permitBusy;
        private int _permitGeneration;

        private MyriadOfDragons.Empire.IPermitWeekKeyGateway PermitGateway
        {
            get
            {
                if (_permitGateway == null)
                {
#if MOD_DEMO_DATA
                    _permitGateway = new MyriadOfDragons.Empire.DemoPermitWeekKeyGateway();
#else
                    _permitGateway = MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled
                        ? new MyriadOfDragons.Empire.DemoPermitWeekKeyGateway()
                        : new MyriadOfDragons.Empire.UnityCloudCodePermitWeekKeyGateway();
#endif
                }
                return _permitGateway;
            }
        }

        public void SetPermitGatewayForTests(MyriadOfDragons.Empire.IPermitWeekKeyGateway gateway) => _permitGateway = gateway;

#if MOD_DEMO_DATA
        private static string PermitStatusPrefix => string.Empty;
#else
        private const string PermitStatusPrefix = "";
#endif

        private void SetPermitStatus(string message) { if (_permitStatus != null) _permitStatus.text = PermitStatusPrefix + message; }

        private async System.Threading.Tasks.Task RefreshPermitStatusAsync()
        {
            int generation = _permitGeneration;
            try
            {
                var result = await PermitGateway.GetStatusAsync(PermitActivityId, System.Threading.CancellationToken.None).ConfigureAwait(true);
                if (generation != _permitGeneration || _permitStatus == null) return;
                if (result == null || !string.IsNullOrEmpty(result.errorCode)) { SetPermitStatus(StringTable.T("shoppresenter.weekly_claim_status_unavailable", "Weekly claim status loads when you reconnect")); return; }
                SetPermitStatus(result.claimedThisWeek ? StringTable.T("shoppresenter.weekly_claimed", "This week's claim is taken.") : StringTable.T("shoppresenter.weekly_ready", "Weekly claim ready."));      // the raw week key (e.g. "demo-week") is not player copy
                if (_permitClaimButton != null) _permitClaimButton.interactable = !result.claimedThisWeek;
            }
            catch (System.Exception) { if (generation == _permitGeneration) SetPermitStatus(StringTable.T("shoppresenter.weekly_claim_status_unavailable", "Weekly claim status loads when you reconnect")); }
        }

        private async System.Threading.Tasks.Task ClaimPermitAsync()
        {
            if (_permitBusy) return;
            _permitBusy = true;
            int generation = _permitGeneration;
            try
            {
                var result = await PermitGateway.ClaimWeeklyAsync(PermitActivityId, System.Threading.CancellationToken.None).ConfigureAwait(true);
                if (generation != _permitGeneration) return;
                if (result == null || (!result.success && !result.alreadyClaimed)) { SetPermitStatus(StringTable.T("shoppresenter.claim_unavailable_right_now", "The claim didn't go through. Tap to try again.")); return; }
                if (result.success && !result.alreadyClaimed)
                {
                    // MS-52 (D94): the server claim is the source of truth; credit the local balance once per server week key.
                    PlayerProfile profile = player;
                    if (CollectionAscensionPermits.CreditFromServerClaim(profile, result.granted, result.weekKey) > 0)
                        MyriadOfDragons.Data.SaveManager.Save();
                    SetPermitStatus($"Granted {result.granted}. " + StringTable.T("shoppresenter.weekly_claimed", "This week's claim is taken."));
                }
                else SetPermitStatus(StringTable.T("shoppresenter.weekly_claimed", "This week's claim is taken."));
                if (_permitClaimButton != null) _permitClaimButton.interactable = false;
                RefreshPermitSection();
            }
            catch (System.Exception) { if (generation == _permitGeneration) SetPermitStatus(StringTable.T("shoppresenter.claim_unavailable_right_now", "The claim didn't go through. Tap to try again.")); }
            finally { if (generation == _permitGeneration) _permitBusy = false; }
        }

        private void RefreshPermitSection()
        {
            if (_permitBalance == null) return;
            if (_permitSection != null && _permitSection.activeInHierarchy) _ = RefreshPermitStatusAsync();
            int balance = player != null ? player.ascensionPermitBalance : 0;
            _permitBalance.text = $"Owned: {balance} / {CollectionSchemaRules.AscensionPermitHoardCap}";
            if (_permitPips != null)
                for (int i = 0; i < _permitPips.Length; i++)
                    if (_permitPips[i] != null) _permitPips[i].color = i < balance ? new Color(1f, 0.82f, 0.3f, 1f) : new Color(0.36f, 0.33f, 0.30f, 1f);
        }

        // ---- MS-43: ODDS section (store rule: the odds of a random paid item are shown BEFORE purchase). Above the BUY plate, on the Packs detail panel.
        private GameObject _oddsSection;
        private Text _oddsRarity, _oddsStandard, _oddsPremium, _oddsFootnote;

        private void BuildOddsSection()
        {
            _oddsSection = new GameObject("OddsSection", typeof(RectTransform));
            _oddsSection.transform.SetParent(canvasObj.transform, false);
            UISharedFoundation.StretchFull(_oddsSection.GetComponent<RectTransform>());
            GameObject oddsPlate = new GameObject("OddsTablePlate", typeof(RectTransform), typeof(Image));
            oddsPlate.transform.SetParent(_oddsSection.transform, false);
            SetScreenRectFromTopLeftPixels(oddsPlate.GetComponent<RectTransform>(), 1260f, 530f, 1720f, 742f);
            Image oddsImage = oddsPlate.GetComponent<Image>(); oddsImage.sprite = null; oddsImage.preserveAspect = false; oddsImage.color = new Color(1f, 1f, 1f, 0f); /* WH-68: the odds rows are drawn on the ShopV2 sheet; the ShopV1 odds plate is gone */ oddsImage.raycastTarget = false;
            Text title = OddsText("OddsTitle", StringTable.T("shoppresenter.odds", "ODDS"), 1228f, 540f, 580f, 34f, 28, TextAnchor.MiddleLeft);
            title.color = new Color(1f, 0.86f, 0.45f);
            // Three aligned columns, one line per rarity (27 px pitch at 22 px): rarity | standard draws | premium draws.
            _oddsRarity = OddsText("OddsRarity", string.Empty, 1228f, 574f, 170f, 216f, 22, TextAnchor.UpperLeft);
            _oddsStandard = OddsText("OddsStandard", string.Empty, 1408f, 574f, 190f, 216f, 22, TextAnchor.UpperRight);
            _oddsPremium = OddsText("OddsPremium", string.Empty, 1610f, 574f, 198f, 216f, 22, TextAnchor.UpperRight);
            _oddsFootnote = OddsText("OddsFootnote", string.Empty, 1228f, 796f, 580f, 144f, 22, TextAnchor.UpperLeft);
            _oddsFootnote.horizontalOverflow = HorizontalWrapMode.Wrap;
            _oddsFootnote.verticalOverflow = VerticalWrapMode.Truncate;
            _oddsFootnote.color = new Color(0.92f, 0.88f, 0.78f);
            _oddsSection.SetActive(false);
        }

        private Text OddsText(string name, string content, float left, float top, float w, float h, int size, TextAnchor anchor)
        {
            GameObject go = CreateWellText(_oddsSection.transform, name, content, size, anchor);
            SetScreenRectFromTopLeftPixels(go.GetComponent<RectTransform>(), left, top, left + w, top + h);
            Text t = go.GetComponent<Text>();
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 18;
            t.resizeTextMaxSize = size;
            t.fontSize = size;
            return t;
        }

        /// <summary>Fills the ODDS section for a random pack (every figure from the pack code, see <see cref="PackOddsCopy"/>); hides it for anything else.</summary>
        private void RefreshOddsSection(ShopItemData item)
        {
            if (_oddsSection == null) return;
            // Shop3DV1 owns the complete detail panel; the legacy ODDS text must never
            // appear alongside its seven Rewards_Row pieces.
            if (item == null || !CollectionPackCatalog.TryGetSku(item.id, out CollectionPackSku sku))
            {
                _oddsSection.SetActive(false);
                return;
            }
            _oddsSection.SetActive(true);
            bool hasPremium = sku.HighDrawCount > 0;
            // First line of each column is its header, then the seven rarities.
            _oddsRarity.text = "Rarity\n" + PackOddsCopy.RarityColumn();
            _oddsStandard.text = PackOddsCopy.StandardHeader(sku) + "\n" + PackOddsCopy.ChanceColumn(PackDrawKind.Normal);
            _oddsPremium.text = hasPremium ? PackOddsCopy.PremiumHeader(sku) + "\n" + PackOddsCopy.ChanceColumn(PackDrawKind.High) : string.Empty;
            string floor = PackOddsCopy.FloorLine(sku);
            _oddsFootnote.text = PackOddsCopy.PityLine(sku) + (string.IsNullOrEmpty(floor) ? string.Empty : "\n" + floor);
        }

        public string OddsTextForTests => _oddsSection != null && _oddsSection.activeSelf
            ? string.Join("|", _oddsRarity.text, _oddsStandard.text, _oddsPremium.text, _oddsFootnote.text)
            : null;

        private Text MakeDetailText(Transform parent, string name, int size, TextAnchor anchor, Vector4 well)
        {
            GameObject go = CreateWellText(parent, name, string.Empty, size, anchor);
            ShopV1UiLibrary.SetNormalizedWellFromTopLeft(go.GetComponent<RectTransform>(), well);
            Text t = go.GetComponent<Text>();
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 18;
            t.resizeTextMaxSize = size;
            return t;
        }

        // ---- MS-51 (UX77_Featured_Caches): the FEATURED tab. Three cards, the existing Scout / Warband / Legion caches only (no bundles, no value claims, no Single Sigil);
        // each card shows the real product art, the item's name, what the SKU contains (its real draw counts and floor) and its real Gem price. Selecting a card fills the
        // detail panel on the right (ODDS and BUY), exactly as a pack tile does.
        private GameObject _featuredLayer;
        private readonly Dictionary<string, GameObject> _featuredFrames = new Dictionary<string, GameObject>();





        private void SelectItem(ShopItemData item)
        {
            selectedItem = item;
            foreach (var kv in _featuredFrames)
                if (kv.Value != null) kv.Value.SetActive(item != null && kv.Key == item.id && _shopTab == 0);
            foreach (var kv in tileSelectedFrames)
                if (kv.Value != null) kv.Value.SetActive(_shopV2Layer == null && item != null && kv.Key == item.id); // WH-70: the flat gold frame is not drawn on the V2 screen (the selected pack object / supply row is lit instead)
            UpdateShopV2Selection(item);
            RefreshDetailPanel();
        }

        private void RefreshDetailPanel()
        {
            if (detailTitle == null) return;
            ShopItemData item = selectedItem;
            if (item == null)
            {
                detailTitle.text = StringTable.T("shoppresenter.select_a_product", "Select a product");
                detailPrice.text = detailDesc.text = detailNote.text = string.Empty;
                if (detailArt != null) detailArt.color = new Color(0, 0, 0, 0);
                if (primaryButton != null) primaryButton.interactable = false;
                RefreshOddsSection(null);
                return;
            }

            bool stamina = IsStaminaLadderSku(item.id);
            RefreshOddsSection(stamina ? null : item);
            // CC12-MS-SHOP-AUDIT-FIX-235 / 239: no dragon_eggs/home_icon_shop_v3 fallback - a
            // missing approved asset shows a truthful unavailable state and blocks purchase below,
            // same as the catalogue tile's own ArtUnavailable placeholder.
            bool hasArt = HasApprovedProductArt(item);
            // WH-68: no ShopV2 piece exists for the stamina refill art (the V2 supply row plate carries its own), so the detail shows none for SUPPLIES (listed for UX)
            Sprite art = stamina ? null : hasArt ? PackBodyArt(item) : null;
            detailArt.sprite = art;
            detailArt.color = art != null ? Color.white : new Color(0, 0, 0, 0);
            if (detailArtUnavailableText != null) detailArtUnavailableText.gameObject.SetActive(!stamina && !hasArt);

            detailTitle.text = stamina ? $"Stamina Refill +{ShopStaminaCatalog.StaminaGrantPerPotion}" : item.title;
            string price = item.goldCost > 0 ? $"{item.goldCost} Gold" : $"{item.gemCost} Gems";
            detailPrice.text = price;
            detailDesc.text = item.description;

            string note = string.Empty;
            bool canBuy = true;
            if (!stamina && !hasArt)
            {
                canBuy = false;
                note = StringTable.T("shoppresenter.product_art_unavailable_purchase_dis", "Product art is loading. Purchase opens when it's ready.");
            }
            else if (stamina)
            {
                if (!ShopStaminaCatalog.IsGemCostAllowedNow(player, item.gemCost, ShopStaminaCatalog.NowUtcTicks(), out string err))
                {
                    canBuy = false;
                    note = err ?? StringTable.T("shoppresenter.not_available_yet", "Check back later.");
                }
            }
            else if (CollectionPackCatalog.TryGetSku(item.id, out CollectionPackSku sku) && sku.HighDrawCount > 0)
            {
                note = PityText(CollectionPackPityCopy.FormatPackTileLine(player));
            }
            detailNote.text = note;
            primaryButton.interactable = canBuy;
            primaryLabel.text = StringTable.T("shoppresenter.buy", "BUY"); // MS-35 DUP-7: one label for every buy control (the price is shown in the detail panel)
            // CC12-MS-SHOP-PRESENTATION-FIX-237 / 239: a distinct visual error state after failed
            // fulfillment for THIS same item, using existing Shop visual authority (no new art) -
            // cleared the moment the player picks a different item or this item's canBuy state
            // changes again. Retry eligibility itself is unchanged - still exactly canBuy, above.
            bool showError = _lastPurchaseFailedItemId == item.id;
            // WH-70: dark lettering on the gold BUY plate (readable); dimmed only when the purchase is disabled
            primaryLabel.color = !canBuy ? new Color(0.38f, 0.35f, 0.32f, 0.9f)
                : showError ? new Color(0.62f, 0.1f, 0.05f)
                : new Color(0.20f, 0.10f, 0.02f);
            // primaryButton's own Image is the near-invisible hit target (ApplyShellWellHitTarget
            // already drives its color via Selectable.Transition.ColorTint) - the visible control
            // is the separate PrimaryPlate image, tinted directly here instead.
            if (primaryPlateImage != null) primaryPlateImage.color = new Color(1f, 1f, 1f, 0f);
        }

        // A catalogue tile is a (non-BUY) selection hit target.




        /// <summary>GUI-6: a supply tile is only the data / hit object the ladder logic and tests address (ShopGrid/ShopCard_&lt;id&gt;); the Supplies plate view draws the row.</summary>
        private void CreateStaminaShopCardTile(Transform parent, ShopItemData item, float leftPx, float topPx, float rightPx, float bottomPx, int staminaTierIndex1Based)
        {
            GameObject cardObj = new GameObject($"ShopCard_{item.id}", typeof(RectTransform), typeof(Image));
            cardObj.transform.SetParent(parent, false);
            cardObj.transform.localScale = Vector3.one;
            Image cardBg = cardObj.GetComponent<Image>(); cardBg.color = new Color(1f, 1f, 1f, 0f); cardBg.raycastTarget = false;
            staminaTierImages[staminaTierIndex1Based] = cardBg;
            SetScreenRectFromTopLeftPixels(cardObj.GetComponent<RectTransform>(), leftPx, topPx, rightPx, bottomPx);
            staminaBackings[item.id] = cardBg;
        }


        /// <summary>GUI-6: a pack tile is only the data / hit object (ShopGrid/ShopCard_&lt;id&gt;); the plate views draw the card.</summary>
        private void CreateGemPackShopCardTile(Transform parent, ShopItemData item, float leftPx, float topPx, float rightPx, float bottomPx)
        {
            GameObject cardObj = new GameObject($"ShopCard_{item.id}", typeof(RectTransform), typeof(Image));
            cardObj.transform.SetParent(parent, false);
            cardObj.transform.localScale = Vector3.one;
            Image img = cardObj.GetComponent<Image>(); img.color = new Color(1f, 1f, 1f, 0f); img.raycastTarget = false;
            SetScreenRectFromTopLeftPixels(cardObj.GetComponent<RectTransform>(), leftPx, topPx, rightPx, bottomPx);
        }


        private GameObject CreateWellText(Transform parent, string objectName, string content, int fontSize, TextAnchor alignment)
        {
            GameObject textObj = new GameObject(objectName, typeof(RectTransform), typeof(Text));
            textObj.transform.SetParent(parent, false);
            textObj.transform.localScale = Vector3.one;

            Text txt = textObj.GetComponent<Text>();
            txt.text = content;
            txt.font = BodyFont.Regular();
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = alignment;
            txt.color = Color.white;
            txt.supportRichText = true;
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 18;
            txt.resizeTextMaxSize = Mathf.Max(18, fontSize);
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Truncate;
            txt.raycastTarget = false;
            UISharedFoundation.ApplyTextShadow(txt);

            RectTransform rect = textObj.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            return textObj;
        }

        /// <summary>Invisible hit-target over shell/tile chrome. Must NOT call
        /// <see cref="HomeV3UiLibrary.ApplyNavTileButton"/> — that path assigns
        /// ui_button_secondary_* when sprite is null and paints a second empty bordered box on
        /// top of the already-drawn Shop V1 art.</summary>
        private static void ApplyShellWellHitTarget(Button button, Image targetGraphic)
        {
            if (button == null || targetGraphic == null) return;
            targetGraphic.sprite = null;
            targetGraphic.color = new Color(1f, 1f, 1f, 0.01f);
            targetGraphic.type = Image.Type.Simple;
            button.targetGraphic = targetGraphic;
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.35f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 0.5f);
            colors.selectedColor = colors.normalColor;
            colors.disabledColor = new Color(1f, 1f, 1f, 0.01f);
            button.colors = colors;
        }

        private static void SetShellWellPx(RectTransform rect, Vector4 leftTopWidthHeight)
        {
            if (rect == null) return;
            float left = leftTopWidthHeight.x;
            float top = leftTopWidthHeight.y;
            float right = left + leftTopWidthHeight.z;
            float bottom = top + leftTopWidthHeight.w;
            rect.anchorMin = new Vector2(left / 1920f, 1f - bottom / 1080f);
            rect.anchorMax = new Vector2(right / 1920f, 1f - top / 1080f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static Text PlaceHeaderResourcePill(Transform parent, string name, string pillSprite,
            string label, string value, Vector4 wellPx)
        {
            GameObject host = new GameObject(name, typeof(RectTransform));
            host.transform.SetParent(parent, false);
            SetShellWellPx(host.GetComponent<RectTransform>(), wellPx);
            Text valueText = HomeV3UiLibrary.CreateResourcePill(host.transform, "UI/Chrome3DV1/pieces/Wallet_Pill_Normal", label, value, wellPx.z);
            // Climb to ResourcePill root — valueText may sit under ResourceTextPlate after contrast
            // plates were added; stretching the text plate alone left the pill art unscaled and the
            // samples still reading bright backing pixels.
            Transform climb = valueText != null ? valueText.transform : null;
            while (climb != null && climb.name != "ResourcePill")
                climb = climb.parent;
            RectTransform pillRect = climb as RectTransform;
            if (pillRect != null)
            {
                pillRect.anchorMin = Vector2.zero;
                pillRect.anchorMax = Vector2.one;
                pillRect.offsetMin = Vector2.zero;
                pillRect.offsetMax = Vector2.zero;
                pillRect.sizeDelta = Vector2.zero;
            }
            return valueText;
        }

        private static void SetScreenRectFromTopLeftPixels(RectTransform rect, float left, float top, float right, float bottom)
        {
            rect.anchorMin = new Vector2(left / 1920f, 1f - bottom / 1080f);
            rect.anchorMax = new Vector2(right / 1920f, 1f - top / 1080f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// CurrencyManager is the sole wallet authority for this transaction: affordability reads
        /// (GetBalance), the reward's own currency/stamina grants (AddCurrency/RestoreStamina,
        /// called from inside each ShopItemData.onPurchase with persist:false), and the final cost
        /// deduction (SpendCurrency, also persist:false) all go through it - ShopPresenter itself
        /// never writes player.gold/gems/stamina directly. Every CurrencyManager call in this
        /// transaction defers its own save so the whole purchase (reward + cost) commits in the
        /// single SaveSystem.Save below, not several partial writes.
        /// </summary>
        private void AttemptPurchase(ShopItemData item, string receiptId = null)
        {
            _currentPurchaseAttemptReceiptId = string.IsNullOrEmpty(receiptId)
                ? System.Guid.NewGuid().ToString("N")
                : receiptId;

            // CC12-MS-SHOP-AUDIT-FIX-235 / 237 / 239 / 240 / 241 / 247: lock the one real Buy
            // control the instant processing starts - AttemptPurchase is entirely synchronous
            // today (no await anywhere in it), so no genuine double-tap race exists on the main
            // thread, but this still removes any visible window where the control looks tappable
            // while already committed, and is restored unconditionally in `finally` below (every
            // real exit path: success, each failure return, or an exception) via RefreshDetailPanel.
            //
            // Timeout/cancellation recovery: a synchronous C# method on Unity's main thread cannot
            // itself be interrupted mid-call by a timer (nothing else runs until it returns), so a
            // real mid-purchase timeout isn't implementable without converting this to async - out
            // of scope for a presentation-defect fix. What IS added is a genuine, bounded watchdog:
            // StartPurchaseLockWatchdog schedules a forced recovery a few seconds out; the `finally`
            // block below cancels it on every real exit. In normal operation it never fires (the
            // synchronous call returns, hits `finally`, and cancels it within the same frame). It
            // exists for the one case that previous rereads of this exact method found real
            // evidence of elsewhere in this codebase (RetentionTelemetryOutbox.FlushAsync,
            // UnityCloudCodeMailGateway.CallAsync - both lacked ANY timeout and hung) - if a future
            // change makes this path genuinely async and a callback is ever dropped, the Buy control
            // self-recovers instead of staying silently locked forever.
            StartPurchaseLockWatchdog();
            if (primaryButton != null) primaryButton.interactable = false;

            try
            {
                var totalSw = Stopwatch.StartNew();
                WhHangProfileTrace.Mark($"AttemptPurchase.enter id={item?.id}");

            // Insufficient currency changes nothing - checked, and returned on, before any
            // profile mutation or reward attempt.
            if (item.goldCost > 0 && CurrencyManager.GetBalance(player, CurrencyType.Gold) < item.goldCost)
            {
                SetShopStatus($"Not enough Gold for {item.title}.");
                _lastPurchaseFailedItemId = item.id;
                WhHangProfileTrace.Mark("AttemptPurchase.exit_insufficient_gold", totalSw.ElapsedMilliseconds);
                return;
            }

            // MT-20: Gems are free (profile) + paid (server wallet). A purchase whose paid part was already taken (re-entry after PrepayThenBuyAsync) skips the balance check and the spend below.
            bool prepaid = item.gemCost > 0 && _prepaidItemId == item.id;
            _prepaidItemId = null;
            _attemptGemsPrepaid = prepaid;
            if (item.gemCost > 0 && !prepaid && MyriadOfDragons.Purchasing.WalletServices.Wallet.PurchasesBlocked)
            {
                SetShopStatus(MyriadOfDragons.Purchasing.GemsCopy.NeedsAttention);
                _lastPurchaseFailedItemId = item.id;
                return;
            }

            if (item.gemCost > 0 && !prepaid && MyriadOfDragons.Purchasing.WalletServices.DisplayedWith(CurrencyManager.GetBalance(player, CurrencyType.Gems)) < item.gemCost)
            {
                SetShopStatus($"Not enough Gems for {item.title}.");
                _lastPurchaseFailedItemId = item.id;
                WhHangProfileTrace.Mark("AttemptPurchase.exit_insufficient_gems", totalSw.ElapsedMilliseconds);
                return;
            }

            if (IsStaminaLadderSku(item.id))
            {
                long now = ShopStaminaCatalog.NowUtcTicks();
                if (!ShopStaminaCatalog.IsGemCostAllowedNow(player, item.gemCost, now, out string ladderError))
                {
                    SetShopStatus(ladderError ?? StringTable.T("shoppresenter.stamina_refill_not_available", "Stamina refill isn't ready yet. Try again shortly."));
                    // Daily 4/24h cap only — wrong-tier ladder blocks are not daily_cap_reached.
                    if (!ShopStaminaCatalog.TryGetNextGemCost(player, now, out _, out _))
                    {
                        var emitSw = Stopwatch.StartNew();
                        WhHangProfileTrace.Mark("AttemptPurchase.before_EmitStaminaDailyCapReached");
                        EmitStaminaDailyCapReached();
                        WhHangProfileTrace.Mark("AttemptPurchase.after_EmitStaminaDailyCapReached", emitSw.ElapsedMilliseconds);
                    }
                    RefreshStaminaBuyButtons();
                    _lastPurchaseFailedItemId = item.id;
                    WhHangProfileTrace.Mark("AttemptPurchase.exit_ladder_block", totalSw.ElapsedMilliseconds);
                    return;
                }
            }

            // MT-20: the free Gems do not cover it, so the shortfall comes from the server wallet. The server part is taken FIRST (idempotent by request id; a retry of the same item replays), then this method runs again
            // with the Gems already paid. Items whose fulfilment can fail (packs) pay inside their own callback instead (walletCommittedByCallback).
            if (item.gemCost > 0 && !prepaid && CurrencyManager.GetBalance(player, CurrencyType.Gems) < item.gemCost)
            {
                if (!_prepayInFlight) PrepayThenBuyAsync(item);
                return;
            }

            // The reward is fulfilled BEFORE any currency is spent, and only currency is spent
            // if it actually was fulfilled - a card-granting item whose reward sequence is
            // exhausted (TryGrantNextUnownedCard returns false, having touched nothing) must not
            // spend the player's Gold/Gems for nothing. Existing non-card items (Gold Vault,
            // Energy Potion) always return true and are unaffected by this ordering change.
            var fulfillSw = Stopwatch.StartNew();
            WhHangProfileTrace.Mark("AttemptPurchase.before_onPurchase");
            bool fulfilled = item.onPurchase != null && item.onPurchase.Invoke(player);
            WhHangProfileTrace.Mark($"AttemptPurchase.after_onPurchase fulfilled={fulfilled}", fulfillSw.ElapsedMilliseconds);
            if (!fulfilled)
            {
                SetShopStatus($"{item.title}: could not be fulfilled — no currency spent.");
                RefreshStaminaBuyButtons();
                _lastPurchaseFailedItemId = item.id;
                WhHangProfileTrace.Mark("AttemptPurchase.exit_unfulfilled", totalSw.ElapsedMilliseconds);
                return;
            }

            if (!item.walletCommittedByCallback)
            {
                var spendSw = Stopwatch.StartNew();
                WhHangProfileTrace.Mark("AttemptPurchase.before_SpendCurrency");
                if (item.goldCost > 0) CurrencyManager.SpendCurrency(player, CurrencyType.Gold, item.goldCost, persist: false);
                if (item.gemCost > 0 && !prepaid) CurrencyManager.SpendCurrency(player, CurrencyType.Gems, item.gemCost, persist: false);
                WhHangProfileTrace.Mark("AttemptPurchase.after_SpendCurrency", spendSw.ElapsedMilliseconds);

                var saveSw = Stopwatch.StartNew();
                WhHangProfileTrace.Mark($"AttemptPurchase.before_SaveSystem.Save path={SaveSystem.SavePath}");
                MyriadOfDragons.Save.SaveSystem.Save(player);
                WhHangProfileTrace.Mark("AttemptPurchase.after_SaveSystem.Save", saveSw.ElapsedMilliseconds);
            }
            else
            {
                WhHangProfileTrace.Mark("AttemptPurchase.skip_wallet_commit walletCommittedByCallback=true");
            }

            _lastPurchaseFailedItemId = null;
            if (_pendingPackReceipt != null && _pendingPackReceipt.Success && canvasObj != null)
            {
                PackReceiptResult receipt = _pendingPackReceipt;
                _pendingPackReceipt = null;
                RefreshPityDisplay();
                var overlaySw = Stopwatch.StartNew();
                WhHangProfileTrace.Mark("AttemptPurchase.before_PackOpenOverlay");
                PackOpenOverlayPresenter.Show(
                    canvasObj.transform,
                    receipt,
                    onDismiss: RefreshResourceDisplay,
                    onOpenCollection: onOpenCollectionAction == null
                        ? null
                        : () =>
                        {
                            TeardownUI();
                            onOpenCollectionAction.Invoke();
                        },
                    ownershipProfile: player,
                    onDrawAgain: () => AttemptPurchase(item),
                    drawAgainGems: item.gemCost,
                    drawAgainBlockedReason: CurrencyManager.GetBalance(player, CurrencyType.Gems) < item.gemCost ? StringTable.T("shoppresenter.draw_again_no_gems", "Not enough Gems") : null);      // P2665: DRAW AGAIN
                WhHangProfileTrace.Mark("AttemptPurchase.after_PackOpenOverlay", overlaySw.ElapsedMilliseconds);
                SetShopStatus($"Opened {item.title}.");
            }
            else
            {
                _pendingPackReceipt = null;
                WhHangProfileTrace.Mark("AttemptPurchase.before_SetShopStatus_Purchased");
                SetShopStatus($"Purchased {item.title}.");
                WhHangProfileTrace.Mark("AttemptPurchase.after_SetShopStatus_Purchased");
                var refreshSw = Stopwatch.StartNew();
                WhHangProfileTrace.Mark("AttemptPurchase.before_RefreshResourceDisplay");
                RefreshResourceDisplay();
                WhHangProfileTrace.Mark("AttemptPurchase.after_RefreshResourceDisplay", refreshSw.ElapsedMilliseconds);
                refreshSw.Restart();
                WhHangProfileTrace.Mark("AttemptPurchase.before_RefreshStaminaBuyButtons");
                RefreshStaminaBuyButtons();
                WhHangProfileTrace.Mark("AttemptPurchase.after_RefreshStaminaBuyButtons", refreshSw.ElapsedMilliseconds);
                // This is deliberately after fulfillment, wallet commit/save, and both display
                // refreshes: cosmetic confirmation must never imply a failed or partial purchase.
                PurchaseSuccessRevealPresenter.Show(canvasObj != null ? canvasObj.transform : null, item.title);
            }

            WhHangProfileTrace.Mark("AttemptPurchase.exit_ok", totalSw.ElapsedMilliseconds);
            }
            finally
            {
                _currentPurchaseAttemptReceiptId = null;
                CancelPurchaseLockWatchdog();
                // Restores primaryButton.interactable from current canBuy/error state - every real
                // exit path (success, each failure return, or an exception) lands here.
                RefreshDetailPanel();
            }
        }

        private string _prepaidItemId;
        private bool _attemptGemsPrepaid;
        private bool _prepayInFlight;

        /// <summary>Takes the server-wallet part of a Gems purchase (free Gems first, then paid), then completes the purchase. Not enough Gems, debt and no connection each change nothing and show a neutral line.</summary>
        private async void PrepayThenBuyAsync(ShopItemData item)
        {
            if (_prepayInFlight) return;
            _prepayInFlight = true;
            try
            {
                MyriadOfDragons.Purchasing.GemsWallet wallet = MyriadOfDragons.Purchasing.WalletServices.Wallet;
                string reason = "shop:" + item.id;
                string requestId = wallet.PendingRequestFor(reason) ?? MyriadOfDragons.Purchasing.GemsWallet.NewRequestId();
                // a pack's request id is its receipt id, and the wallet entry stays open until the pack is really opened (a failure in between replays, never charges twice)
                MyriadOfDragons.Purchasing.SpendOutcome outcome = await wallet.SpendGemsAsync(item.gemCost, reason, requestId, item.walletCommittedByCallback);
                if (canvasObj == null) return;
                if (outcome != MyriadOfDragons.Purchasing.SpendOutcome.Success)
                {
                    SetShopStatus(outcome == MyriadOfDragons.Purchasing.SpendOutcome.NotEnough ? $"Not enough Gems for {item.title}." : MyriadOfDragons.Purchasing.GemsCopy.For(outcome));
                    _lastPurchaseFailedItemId = item.id;
                    RefreshResourceDisplay();
                    return;
                }
                _prepaidItemId = item.id;
                _lastPurchaseFailedItemId = null;
                AttemptPurchase(item, item.walletCommittedByCallback ? requestId : null);
                if (item.walletCommittedByCallback && _lastPurchaseFailedItemId != item.id) wallet.CompleteSpend(requestId);
            }
            finally { _prepayInFlight = false; }
        }

        private const float PurchaseLockWatchdogSeconds = 8f;

        private void StartPurchaseLockWatchdog()
        {
            CancelInvoke(nameof(RecoverFromStuckPurchaseLock));
            Invoke(nameof(RecoverFromStuckPurchaseLock), PurchaseLockWatchdogSeconds);
        }

        private void CancelPurchaseLockWatchdog() => CancelInvoke(nameof(RecoverFromStuckPurchaseLock));

        /// <summary>Fires only if AttemptPurchase's own `finally` never ran (it always does on a
        /// normal synchronous return or a thrown exception - this is a watchdog for a future async
        /// regression, not a path exercised in normal operation today). Never touches currency,
        /// receipt, pity or stamina state - those are only ever mutated inside AttemptPurchase
        /// itself, which by definition did not complete if this fires.</summary>
        private void RecoverFromStuckPurchaseLock()
        {
            _currentPurchaseAttemptReceiptId = null;
            if (selectedItem != null) _lastPurchaseFailedItemId = selectedItem.id;
            SetShopStatus(StringTable.T("shoppresenter.purchase_timed_out_please_try_again", "Purchase timed out - please try again."));
            RefreshDetailPanel();
        }

        /// <summary>Real retention-telemetry emit for Shop Stamina 4/24h cap (register: remaining
        /// Metagame-owned call sites). Same Enqueue+FlushAsync shape as EmpireExpeditionPresenter.</summary>
        private void EmitStaminaDailyCapReached()
        {
            if (_telemetryOutbox == null) return;
            string playerId = RetentionTelemetryPlayerId.CurrentOrEmpty();
            _telemetryOutbox.Enqueue(RetentionTelemetryEvents.DailyCapReached(
                playerId, "shop_stamina", "DailyStaminaRefillCapReached"));
            _ = _telemetryOutbox.FlushAsync(System.Threading.CancellationToken.None);
        }

        private static bool IsStaminaLadderSku(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            foreach (int gemCost in ShopStaminaCatalog.GemCosts)
            {
                if (string.Equals(itemId, ShopStaminaCatalog.SkuIdForGemCost(gemCost), System.StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        /// <summary>CC12-MS-SHOP-AUDIT-FIX-235 / 239: the one real test for whether a pack SKU has
        /// its approved ShopV1 product art - stamina ladder SKUs use the shared stamina icon
        /// instead and are not covered by this check. No generic fallback is ever consulted here.</summary>
        private static bool HasApprovedProductArt(ShopItemData item)
        {
            if (item == null) return false;
            if (IsStaminaLadderSku(item.id)) return true;
            return PackBodyArt(item) != null; // WH-68: the approved art is the ShopV2 pack object
        }

        private void RefreshStaminaBuyButtons()
        {
            if (canvasObj == null || player == null) return;

            long now = ShopStaminaCatalog.NowUtcTicks();
            bool hasNext = ShopStaminaCatalog.TryGetNextGemCost(player, now, out int nextCost, out _);

            if (_platesSupRoot != null && _platesSupRoot.gameObject.activeSelf) RefreshPlatesSupplies();
            RefreshDetailPanel();
        }

        private void SetShopStatus(string message)
        {
            if (statusText != null)
            {
                statusText.text = message ?? string.Empty;
                statusText.gameObject.SetActive(!string.IsNullOrEmpty(message));
            }
            Debug.Log(message);
        }

        private void RefreshResourceDisplay()
        {
            if (goldText != null) goldText.text = WalletFormat.Number(player.gold);
            if (gemsText != null) gemsText.text = WalletFormat.Number(MyriadOfDragons.Purchasing.WalletServices.DisplayedWith(player.gems));
            if (energyText != null) energyText.text = WalletFormat.Stamina(player.stamina, player.maxStamina);
            RefreshShopV2Wallet();
            RefreshPityDisplay();
        }

        private void RefreshPityDisplay()
        {
            if (pityBannerText != null)
                pityBannerText.text = CollectionPackPityCopy.FormatShopBanner(player);

            string tileLine = PityText(CollectionPackPityCopy.FormatPackTileLine(player));
            for (int i = 0; i < packPityLineTexts.Count; i++)
            {
                if (packPityLineTexts[i] != null)
                    packPityLineTexts[i].text = tileLine;
            }
            RefreshDetailPanel();
        }

        private GameObject CreateTextElement(Transform parent, string objectName, string content, Vector2 position, int fontSize, TextAnchor alignment)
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
            // CC12-MS-SHOP-AUDIT-FIX-235 / 239: ShopStatus and PityProgress (this helper's only two
            // callers) are decorative status text, never a hit target - Unity's Text default is
            // raycastTarget = true, so both were silently eating taps meant for whatever sits
            // beneath them. Explicit now; hit geometry/ownership elsewhere is unchanged.
            txt.raycastTarget = false;

            RectTransform rect = textObj.GetComponent<RectTransform>();
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(280, 80);

            return textObj;
        }

        public void TeardownUI()
        {
            CloseGemsOverlay();      // MT-81
            CancelPurchaseLockWatchdog();
            packPityLineTexts.Clear();
            pityBannerText = null;
            staminaTierImages.Clear();
            tileSelectedFrames.Clear();
            staminaBackings.Clear();
            selectedItem = null;
            detailArt = null; detailTitle = detailDesc = detailPrice = detailNote = primaryLabel = null; _featuredLayer = null; _featuredFrames.Clear(); tabFeaturedText = null; _oddsSection = null; _oddsRarity = _oddsStandard = _oddsPremium = _oddsFootnote = null; _permitSection = null; _permitPips = null; _permitBalance = _permitStatus = null; _permitClaimButton = null;
            _platesRoot = null; _plateDetailBody = null; _platesSupRoot = null; _platesFeatRoot = null; _featBody = null;
            _plateTabLabels.Clear(); _plateTabBars.Clear(); _shopTabsRoot = null; _v2GoldValue = _v2GemValue = _v2StaminaValue = null;
            primaryButton = null; tabPacksText = tabSuppliesText = null; suppliesBacking = null;
            // Header/status texts live in the canvas being torn down; a late refresh (e.g. after a
            // pack-open dismissal) must find nothing rather than write into a dying screen.
            goldText = null;
            gemsText = null;
            energyText = null;
            statusText = null;
            _pendingPackReceipt = null;
            if (canvasObj == null) return;
            // Deferred Destroy in Play Mode: hide first so the outgoing canvas (and any raycast layer in
            // it) is never live beside its replacement.
            canvasObj.SetActive(false);
            if (Application.isPlaying) Destroy(canvasObj);
            else DestroyImmediate(canvasObj);
            canvasObj = null;
        }

        private void OnDestroy()
        {
            TeardownUI();
        }
    }
}
