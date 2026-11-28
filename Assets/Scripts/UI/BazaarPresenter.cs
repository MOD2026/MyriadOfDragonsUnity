using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// BAZAAR V1 art shell wired to <see cref="IBazaarGateway"/>. Wallet reads, Browse and
    /// List/Buy/Cancel use the gateway contract. Production Collection ItemInstance creation and
    /// seller-filtered queries remain deferred; the closed-test gateway supplies a local duplicate-only
    /// seller candidate and filters its in-memory listing feed to the local seller.
    /// </summary>
    public class BazaarPresenter : MonoBehaviour
    {
        public const string CanvasName = "BazaarCanvas";

        /// <summary>Placeholder instance id until Collection can mint real ItemInstances.</summary>
        public const string DeferredInstanceIdPlaceholder = "collection-pending-instance";

        private GameObject _canvasObj;
        private System.Action _onBack;
        private Text _statusText;
        private IBazaarGateway _gateway;
        private CancellationTokenSource _cts;
        private int _activeTab;
        private int _selectedWell = -1;
        private string _selectedListingId = string.Empty;
        private bool _busy;
        private Text[] _wellTexts;
        private List<BazaarListingSummaryDto> _browseListings = new();

        private const int SandboxAskCredits = 100;
        private readonly HashSet<string> _listedSandboxCardIds = new HashSet<string>(System.StringComparer.Ordinal);
        private MyriadOfDragons.Save.CardProgressionRecord _sellCandidate;
        private bool IsSandboxGateway => _gateway is MyriadOfDragons.Metagame.DemoData.DemoBazaarGateway;

        public GameObject CanvasObjectForTests => _canvasObj;
        public string StatusTextForTests => _statusText != null ? _statusText.text : null;
        public int ActiveTabForTests => _activeTab;
        public string SelectedListingIdForTests => _selectedListingId ?? string.Empty;
        public int BrowseListingCountForTests => _browseListings.Count;
        public bool ListingsStaleForTests => _listingsStale;
        public string DetailListedTextForTests => _detailListed != null ? _detailListed.text : null;
        public string DetailTitleTextForTests => _detailTitle != null ? _detailTitle.text : null;
        public string HintTextForTests => _hintText != null ? _hintText.text : null;

        public void Initialize(System.Action onBack, IBazaarGateway gateway = null)
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled && !MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled) { onBack?.Invoke(); return; }
            _onBack = onBack;
            _listedSandboxCardIds.Clear();
            if (MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled)
                _gateway = gateway ?? new MyriadOfDragons.Metagame.DemoData.DemoBazaarGateway();
#if MOD_DEMO_DATA
            else
            _gateway = gateway ?? new MyriadOfDragons.Metagame.DemoData.DemoBazaarGateway();
#else
            else _gateway = gateway ?? new UnityCloudCodeBazaarGateway();
#endif
            BuildUI();
#if MOD_DEMO_DATA
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(_canvasObj != null ? _canvasObj.transform : null, _gateway is MyriadOfDragons.Metagame.DemoData.IDemoDataSource, 70f); // below the centred header title, not over it
            GuildKit.MoveDemoTagTopRight(_canvasObj.transform);
#endif
        }

        public Task<BazaarWalletResult> RefreshWalletForTests() => RefreshWalletAsync();

        public Task<BazaarListingResult> ListDeferredInstanceForTests(int askCredits = 100) =>
            ListItemAsync(DeferredInstanceIdPlaceholder, askCredits);

        public Task<BazaarBuyResult> BuySelectedForTests(string listingId = null) =>
            BuyItemAsync(string.IsNullOrWhiteSpace(listingId) ? _selectedListingId : listingId);

        public Task<BazaarCancelResult> CancelSelectedForTests(string listingId = null) =>
            CancelListingAsync(string.IsNullOrWhiteSpace(listingId) ? _selectedListingId : listingId);

        public Task RunPrimaryActionForTests() => RunPrimaryActionAsync();

        public Task<BazaarListingsQueryResult> RefreshBrowseForTests() => RefreshBrowseAsync();

        private void BuildUI()
        {
            TeardownUI();
            _cts = new CancellationTokenSource();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();

            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            CinzelScreenSkin.Attach(_canvasObj); // MS-24: Cinzel face, 22 px floor
            canvas.sortingOrder = 12;

            // Opaque theme backing under preserveAspect shell art — kills camera clear-color
            // (sky-blue) letterbox bleed on non-16:9 viewports (same class of fix as e57aa02).
            Color shellFallback = new Color(0.08f, 0.09f, 0.12f);
            GameObject backing = new GameObject("BackgroundBacking", typeof(RectTransform), typeof(Image));
            backing.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(backing.GetComponent<RectTransform>());
            Image backingImg = backing.GetComponent<Image>();
            backingImg.color = new Color(shellFallback.r, shellFallback.g, shellFallback.b, 1f);
            backingImg.raycastTarget = false;

            GameObject bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(bg.GetComponent<RectTransform>());
            // MT-206: the requested UX63 shell is a clean transparent runtime layer: no listing, wallet, price or player data is baked into it.
            Image bgImage = bg.GetComponent<Image>();
            bgImage.sprite = Resources.Load<Sprite>("UI/BazaarV1/bazaar_catalog_shell_v2_rgba");
            bgImage.preserveAspect = false;
            bgImage.color = bgImage.sprite != null ? Color.white : shellFallback;
            bgImage.raycastTarget = false;

            BuildHeader();
            BuildTabs();
            BuildListingGrid();
            BuildSelectedPanel();
            BuildHintPlate();
            MakeDecorationNonRaycast();
            SelectTab(0);
        }

        private void MakeDecorationNonRaycast()
        {
            foreach (Graphic g in _canvasObj.GetComponentsInChildren<Graphic>(true))
                if (g.GetComponentInParent<Selectable>(true) == null) g.raycastTarget = false;
        }

        // ---- 1920x1080 pixel placement helpers (all shell wells were measured on the approved RGBA shell) ----

        /// <summary>Anchors <paramref name="rect"/> to a top-left pixel box (l,t,r,b), relative to a parent that itself spans
        /// <paramref name="parentPx"/> (also l,t,r,b in canvas pixels).</summary>
        private static void SetPx(RectTransform rect, Vector4 px, Vector4 parentPx)
        {
            float pw = parentPx.z - parentPx.x, ph = parentPx.w - parentPx.y;
            rect.anchorMin = new Vector2((px.x - parentPx.x) / pw, 1f - (px.w - parentPx.y) / ph);
            rect.anchorMax = new Vector2((px.z - parentPx.x) / pw, 1f - (px.y - parentPx.y) / ph);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static readonly Vector4 CanvasPx = new Vector4(0f, 0f, 1920f, 1080f);
        private static readonly Vector4 HeaderPx = new Vector4(0f, 24f, 1920f, 132f);            // header band y 24..132
        private static readonly Vector4 TabStripPx = new Vector4(56f, 160f, 1236f, 232f);         // the shell's two tab wells: left x 100-548 (y 160-240), long x 580-1232 (y 170-233)
        private static readonly Vector4 PanelPx = new Vector4(1262f, 148f, 1856f, 1036f);         // 36% detail column
        private static readonly Vector4 HintPx = new Vector4(318f, 932f, 1198f, 1024f);          // covers the shell's three unused footer pills (x 320-1195)
        private static readonly Vector4 WalletPillPx = new Vector4(55f, 935f, 315f, 1020f);       // the shell's blue footer pill

        /// <summary>Pixel placement inside the parent's own rect (top-left origin): children never use fractions of the canvas.</summary>
        private static void SetLocal(RectTransform r, float x0, float y0, float x1, float y1)
        {
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x0, -y0);
            r.sizeDelta = new Vector2(x1 - x0, y1 - y0);
        }

        private static Font Title => HomeArtBoundLayout.CinzelBold();

        private static Text MakeText(Transform parent, string name, string content, int size, TextAnchor anchor, Color color, bool bold = true, Font font = null)
        {
            Text t = UISharedFoundation.CreateText(parent, name, content, UITextRole.Body, anchor, color, true, new Vector2(200f, 40f));
            if (font != null) t.font = font;
            t.fontSize = size;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.raycastTarget = false;
            return t;
        }

        private static readonly Color Cream = new Color(0.94f, 0.90f, 0.78f);
        private static readonly Color Gold = new Color(1f, 0.84f, 0.42f);

        private static Image MakeCoin(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = Resources.Load<Sprite>("UI/Bazaar3DV1/pieces/Coin_Large");
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.color = img.sprite != null ? Color.white : new Color(0, 0, 0, 0);
            return img;
        }

        private void BuildHeader()
        {
            // Transparent host: the approved shell paints the header wells (icon octagon, left pill, title, right pill).
            GameObject topBar = new GameObject("BazaarHeader", typeof(RectTransform));
            topBar.transform.SetParent(_canvasObj.transform, false);
            SetPx(topBar.GetComponent<RectTransform>(), HeaderPx, CanvasPx);

            Image coin = MakeCoin(topBar.transform, "HeaderIcon");
            SetPx(coin.rectTransform, new Vector4(232f, 46f, 288f, 102f), HeaderPx);

            // The one shared Back (160x96 at 48,32), parented to the full-canvas root so its position is canvas-absolute.
            UiBackButton.Create(_canvasObj.transform, () =>
            {
                TeardownUI();
                _onBack?.Invoke();
            });

            Text title = MakeText(topBar.transform, "Title", StringTable.T("bazaarpresenter.bazaar", "BAZAAR"), 36, TextAnchor.MiddleLeft, Cream, true, Title);
            SetPx(title.rectTransform, new Vector4(304f, 46f, 540f, 110f), HeaderPx);

            // The shell's long header frame (x 560-1360) carries the active tab's subtitle; the right pill carries the status/count.
            _subtitleText = MakeText(topBar.transform, "Subtitle", string.Empty, 28, TextAnchor.MiddleCenter, Cream, true, Title);
            _subtitleText.resizeTextForBestFit = true;
            _subtitleText.resizeTextMinSize = 22;
            _subtitleText.resizeTextMaxSize = 28;
            SetPx(_subtitleText.rectTransform, new Vector4(590f, 46f, 1340f, 110f), HeaderPx);

            _statusText = MakeText(topBar.transform, "StatusLine", "Ready.", 22, TextAnchor.MiddleCenter, Color.white, true, HomeArtBoundLayout.CinzelRegular());
            _statusText.resizeTextForBestFit = true;
            _statusText.resizeTextMinSize = 18;
            _statusText.resizeTextMaxSize = 24;
            _statusText.verticalOverflow = VerticalWrapMode.Truncate;
            _statusText.verticalOverflow = VerticalWrapMode.Truncate;
            SetPx(_statusText.rectTransform, new Vector4(1494f, 0f, 1816f, 128f), HeaderPx);
        }

        private Text _subtitleText;
        private readonly List<Text> _tabTexts = new List<Text>();
        private readonly List<Image> _tabImages = new List<Image>(); // the kit plate of each tab: glowing when active

        private void BuildTabs()
        {
            GameObject tabs = new GameObject("TabStrip", typeof(RectTransform));
            tabs.transform.SetParent(_canvasObj.transform, false);
            SetPx(tabs.GetComponent<RectTransform>(), TabStripPx, CanvasPx);
            string[] labels = { "Browse", "Sell", StringTable.T("bazaarpresenter.my_listings", "My Listings"), "Wallet" };
            // Browse and Sell share the shell's highlighted left well; My Listings and Wallet share the long well. Boxes are centred on the wells' mid-line (y 200).
            Vector4[] boxes =
            {
                new Vector4(100f, 168f, 324f, 232f),
                new Vector4(326f, 168f, 548f, 232f),
                new Vector4(580f, 168f, 902f, 232f),
                new Vector4(910f, 168f, 1232f, 232f),
            };
            _tabTexts.Clear();
            _tabImages.Clear();
            for (int i = 0; i < labels.Length; i++)
            {
                int idx = i;
                GameObject tab = new GameObject($"Tab_{labels[i].Replace(" ", "")}", typeof(RectTransform), typeof(Image), typeof(Button));
                tab.transform.SetParent(tabs.transform, false);
                Image img = tab.GetComponent<Image>();
                img.color = new Color(1f, 1f, 1f, 0f);
                _tabImages.Add(img);
                Button btn = tab.GetComponent<Button>();
                btn.targetGraphic = img;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => SelectTab(idx));
                SetPx(tab.GetComponent<RectTransform>(), boxes[i], TabStripPx);
                Text t = MakeText(tab.transform, "Text", labels[i].ToUpperInvariant(), 26, TextAnchor.MiddleCenter, Cream, true, Title);
                UISharedFoundation.StretchFull(t.rectTransform);
                _tabTexts.Add(t);
            }
        }

        // The approved catalog shell art (bazaar_catalog_shell_v2_rgba, drawn 1920x1080) bakes SIX listing
        // frames: three per row at x 88-431 / 477-820 / 866-1209 (343 wide, pitch 389) and two rows at
        // y 279-557 / 578-856 (278 tall, pitch 299). These are the measured frame edges.
        private const float GridLeftPx = 56f, GridTopPx = 236f, GridWidthPx = 1179f, GridHeightPx = 660f;
        private const float FrameColPitchPx = 401f, FrameRowPitchPx = 342f;
        // Well inside its frame: centered horizontally (300 of 343) and seated in the frame's recess
        // vertically (43px below the ornamented top edge, 8px above the bottom edge).
        private const float WellInsetXPx = 0f, WellWidthPx = 377f, WellTopPx = 0f, WellBottomPx = 318f; // the well IS the kit tile now

        private sealed class WellView
        {
            public Text Name, Seller, Price, Listed, Rarity, Stats;
            public Image Coin, Hit, Art;
            public float Dy;
            public GameObject Root;
            public GameObject Selected;
        }

        private WellView[] _wells;

        private void BuildListingGrid()
        {
            GameObject grid = new GameObject("ListingGrid", typeof(RectTransform));
            grid.transform.SetParent(_canvasObj.transform, false);
            SetNorm(grid.GetComponent<RectTransform>(),
                GridLeftPx / 1920f, 1f - (GridTopPx + GridHeightPx) / 1080f,
                (GridLeftPx + GridWidthPx) / 1920f, 1f - GridTopPx / 1080f);
            _wellTexts = new Text[BazaarOpenValues.ShellListingWellCount];
            _wells = new WellView[BazaarOpenValues.ShellListingWellCount];
            for (int i = 0; i < BazaarOpenValues.ShellListingWellCount; i++)
            {
                int col = i % 3;
                int row = i / 3;
                // Button is added only while the well holds a listing (SetWellFilled): an empty well is not a Selectable.
                GameObject well = new GameObject($"ListingWell_{i}", typeof(RectTransform), typeof(Image));
                well.transform.SetParent(grid.transform, false);
                Image img = well.GetComponent<Image>();
                img.color = new Color(1f, 1f, 1f, 0f); // hit target only: the shell's own frame is the tile chrome
                float wx0 = col * FrameColPitchPx + WellInsetXPx;
                float wy0 = row * FrameRowPitchPx + WellTopPx;
                SetNorm(well.GetComponent<RectTransform>(),
                    wx0 / GridWidthPx, 1f - (row * FrameRowPitchPx + WellBottomPx) / GridHeightPx,
                    (wx0 + WellWidthPx) / GridWidthPx, 1f - wy0 / GridHeightPx);

                var view = new WellView { Root = well, Hit = img };
                view.Dy = row == 0 ? 0f : -43f;      // the bottom row's baked frame starts 43 px higher than the top row's
                Transform ct = well.transform;
                // All children are pixel boxes inside the 377x318 well (the shell frame's recess is about x 44-364, y 54-309 of it).
                GameObject artGo = new GameObject("CardArt", typeof(RectTransform), typeof(Image));
                artGo.transform.SetParent(ct, false);
                view.Art = artGo.GetComponent<Image>();
                view.Art.preserveAspect = true;
                view.Art.raycastTarget = false;
                SetLocal(view.Art.rectTransform, 50f, 56f + view.Dy, 150f, 204f + view.Dy);
                // "Placeholder" is the tile's headline: "No listing" when empty, the card name when filled.
                view.Name = MakeText(ct, "Placeholder", EmptyWellLabel, 26, TextAnchor.MiddleCenter, Cream, true, Title);
                view.Name.resizeTextForBestFit = true;
                view.Name.resizeTextMinSize = 22;
                view.Name.resizeTextMaxSize = 26;
                view.Name.verticalOverflow = VerticalWrapMode.Truncate;
                SetLocal(view.Name.rectTransform, 40f, 70f + view.Dy, 340f, 250f + view.Dy);
                view.Rarity = MakeText(ct, "Rarity", string.Empty, 22, TextAnchor.MiddleLeft, Cream, true, Title);
                SetLocal(view.Rarity.rectTransform, 156f, 122f + view.Dy, 364f, 150f + view.Dy);
                view.Stats = MakeText(ct, "Stats", string.Empty, 22, TextAnchor.MiddleLeft, Color.white, true, HomeArtBoundLayout.CinzelRegular());
                view.Stats.horizontalOverflow = HorizontalWrapMode.Overflow;
                SetLocal(view.Stats.rectTransform, 156f, 154f + view.Dy, 364f, 182f + view.Dy);
                view.Coin = MakeCoin(ct, "PriceIcon");
                SetLocal(view.Coin.rectTransform, 52f, 208f + view.Dy, 98f, 254f + view.Dy);
                view.Price = MakeText(ct, "Price", string.Empty, 26, TextAnchor.MiddleLeft, Gold, true, Title);
                view.Price.resizeTextForBestFit = true;
                view.Price.resizeTextMinSize = 22;
                view.Price.resizeTextMaxSize = 24;
                view.Price.verticalOverflow = VerticalWrapMode.Truncate;
                SetLocal(view.Price.rectTransform, 104f, 210f + view.Dy, 364f, 252f + view.Dy);
                view.Seller = MakeText(ct, "Seller", string.Empty, 22, TextAnchor.MiddleLeft, new Color(0.86f, 0.87f, 0.92f), false, HomeArtBoundLayout.CinzelRegular());
                SetLocal(view.Seller.rectTransform, 52f, 256f + view.Dy, 364f, 282f + view.Dy);
                view.Listed = MakeText(ct, "Listed", string.Empty, 22, TextAnchor.MiddleLeft, new Color(0.80f, 0.82f, 0.88f), false, HomeArtBoundLayout.CinzelRegular());
                SetLocal(view.Listed.rectTransform, 52f, 282f + view.Dy, 364f, 308f + view.Dy);

                view.Selected = new GameObject("SelectedRing", typeof(RectTransform));
                view.Selected.transform.SetParent(well.transform, false);
                SetLocal(view.Selected.GetComponent<RectTransform>(), 24f, 43f + view.Dy, 376f, 321f + view.Dy);      // the tile's own baked frame (x 78-435), not the whole well
                Color ring = new Color(1f, 0.84f, 0.42f, 1f);
                AddBar(view.Selected.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -4), Vector2.zero, ring);
                AddBar(view.Selected.transform, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 4), ring);
                AddBar(view.Selected.transform, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(4, 0), ring);
                AddBar(view.Selected.transform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-4, 0), Vector2.zero, ring);
                view.Selected.SetActive(false);

                _wells[i] = view;
                _wellTexts[i] = view.Name;
                SetWellFilled(i, null);
            }
        }

        private static void AddBar(Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color color)
        {
            GameObject bar = new GameObject("Bar", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(parent, false);
            RectTransform r = bar.GetComponent<RectTransform>();
            r.anchorMin = aMin; r.anchorMax = aMax; r.offsetMin = oMin; r.offsetMax = oMax;
            Image i = bar.GetComponent<Image>();
            i.color = color;
            i.raycastTarget = false;
        }

        // ---- beta display (docs/BAZAAR_BETA_DISPLAY_DECISION_2026-10-05.md) ----
        // Today's QueryBazaarListings carries only listingId/instanceId/sellerId/askCredits/createdUtcMs. The screen
        // never renders instanceId or sellerId, never invents a card name, and never lets Buy act on a listing whose
        // card identity the server did not provide.
        public static string EmptyWellLabel => StringTable.T("bazaarpresenter.no_listing", "No listing");
        public static string CardIdentityUnavailableLabel => StringTable.T("bazaarpresenter.card_identity_unavailable", "Card details load when you reconnect");
        public static string AnonymousSellerLabel => StringTable.T("bazaarpresenter.seller_anonymous", "Seller: Anonymous");

        /// <summary>The single browse-only rule. False for every listing the current DTO can express; a future contract
        /// extension (cardDefinitionId etc.) changes this one method and Buy enables without any other rewrite.</summary>
        public static bool HasServerCardIdentity(BazaarListingSummaryDto listing)
        {
            if (listing != null && !string.IsNullOrEmpty(listing.cardId)) return true; // the listing itself names its card (closed-test sandbox feed)
#if MOD_DEMO_DATA
            if (IsDemoListing(listing)) return true; // DEMO build: the demo gateway's listings carry demo card names (labelled DEMO DATA on screen)
#endif
            return listing != null && (IdentityPredicateOverrideForTests?.Invoke(listing) ?? false);
        }

#if MOD_DEMO_DATA
        private static bool IsDemoListing(BazaarListingSummaryDto l) =>
            l != null && !string.IsNullOrEmpty(l.listingId) && l.listingId.StartsWith("demo-listing-", System.StringComparison.Ordinal);

        /// <summary>Demo card name: a real card display name from the card database picked by the listing number, so the demo screen shows real card
        /// names instead of "Card identity unavailable". Only reached for the demo gateway's listings.</summary>
        private static string DemoCardName(BazaarListingSummaryDto l)
        {
            const string ownedCopyPrefix = "sandbox-owned-copy-";
            if (!string.IsNullOrEmpty(l.instanceId) && l.instanceId.StartsWith(ownedCopyPrefix, System.StringComparison.Ordinal))
                return CardDisplayName(l.instanceId.Substring(ownedCopyPrefix.Length));

            int n = 0;
            string id = l.listingId ?? string.Empty;
            for (int i = "demo-listing-".Length; i < id.Length && char.IsDigit(id[i]); i++) n = n * 10 + (id[i] - '0');
            var db = MyriadOfDragons.Cards.CardDatabase.Instance;
            if (db != null && db.AllCards != null && db.AllCards.Count > 0)
                return db.AllCards[System.Math.Abs(n) % db.AllCards.Count].DisplayName;
            return StringTable.F("bazaarpresenter.demo_card", "Card {0}", n);
        }

#endif

        private static string CardDisplayName(string cardId)
        {
            MyriadOfDragons.Cards.CardDatabase db = MyriadOfDragons.Cards.CardDatabase.Instance;
            MyriadOfDragons.Cards.Card card = db != null ? db.GetCard(cardId) : null;
            return card != null && !string.IsNullOrWhiteSpace(card.DisplayName) ? card.DisplayName : cardId;
        }

        private static bool HasCardArtData(BazaarListingSummaryDto l) => l != null && !string.IsNullOrEmpty(l.cardId) && !string.IsNullOrWhiteSpace(l.cardName);

        private static string RarityLabel(string rarity)
        {
            if (string.IsNullOrEmpty(rarity)) return string.Empty;
            string key = rarity.ToLowerInvariant();
            return StringTable.T("bazaarpresenter.rarity_" + key, char.ToUpperInvariant(key[0]) + key.Substring(1));
        }

        private static Color RarityColor(string rarity)
        {
            switch ((rarity ?? string.Empty).ToLowerInvariant())
            {
                case "uncommon": return new Color(0.50f, 0.88f, 0.52f);
                case "rare": return new Color(0.50f, 0.70f, 1f);
                case "epic": return new Color(0.80f, 0.56f, 1f);
                case "legendary": return new Color(1f, 0.68f, 0.28f);
                default: return new Color(0.84f, 0.84f, 0.80f);
            }
        }

        private static string StatsLine(BazaarListingSummaryDto l) =>
            StringTable.F("bazaarpresenter.card_stats", "ATK {0}   HP {1}", l.attack, l.health);

        /// <summary>Test seam standing in for a future server-provided identity field.</summary>
        public static System.Func<BazaarListingSummaryDto, bool> IdentityPredicateOverrideForTests;

        /// <summary>Display-only wall clock (milliseconds) used solely to format "Listed Xh ago". It gates nothing.</summary>
        public static System.Func<long> DisplayClockMsForTests;

        private static long DisplayNowMs() =>
            DisplayClockMsForTests != null ? DisplayClockMsForTests() : System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        /// <summary>Formats a listing's age from its server timestamp (relative to <paramref name="nowMs"/>). Formatting only.</summary>
        public static string FormatListedAge(long createdUtcMs, long nowMs)
        {
            if (createdUtcMs <= 0) return StringTable.T("bazaarpresenter.listing_age_unavailable", "Listing time loads when you reconnect");
            long mins = System.Math.Max(0L, (nowMs - createdUtcMs) / 60000L);
            if (mins < 1) return StringTable.T("bazaarpresenter.listed_just_now", "Listed just now");
            if (mins < 60) return $"Listed {mins}m ago";
            if (mins < 60 * 24) return $"Listed {mins / 60}h ago";
            return $"Listed {mins / (60 * 24)}d ago";
        }

        private static string CardTitle(BazaarListingSummaryDto l)
        {
            if (l != null && !string.IsNullOrWhiteSpace(l.cardName)) return l.cardName;
#if MOD_DEMO_DATA
            if (IsDemoListing(l)) return DemoCardName(l);
#endif
            return HasServerCardIdentity(l) ? StringTable.T("bazaarpresenter.card_listing", "Card listing") : CardIdentityUnavailableLabel;
        }

        private static readonly Color QuietEmpty = new Color(0.94f, 0.90f, 0.78f, 0.35f);

        private void SetWellFilled(int index, BazaarListingSummaryDto listing)
        {
            WellView v = _wells[index];
            bool filled = listing != null;
            Sprite fig = filled && HasCardArtData(listing) ? CardFaceArt.FigureSprite(listing.cardId) : null;
            bool hasCard = filled && HasCardArtData(listing);
            v.Art.gameObject.SetActive(fig != null);
            v.Art.sprite = fig;
            v.Rarity.gameObject.SetActive(hasCard);
            v.Stats.gameObject.SetActive(hasCard);
            v.Seller.gameObject.SetActive(filled);
            v.Price.gameObject.SetActive(filled);
            v.Listed.gameObject.SetActive(filled);
            v.Coin.gameObject.SetActive(filled);
            Button btn = v.Root.GetComponent<Button>();
            if (filled)
            {
                if (btn == null)
                {
                    btn = v.Root.AddComponent<Button>();
                    btn.targetGraphic = v.Hit;
                    btn.transition = Selectable.Transition.None;
                    int slot = index;
                    btn.onClick.AddListener(() => SelectListingWell(slot));
                }
                v.Hit.raycastTarget = true;
            }
            else
            {
                if (btn != null) DestroyImmediate(btn);
                v.Hit.raycastTarget = false;
            }

            if (!filled)
            {
                v.Name.text = EmptyWellLabel;
                v.Name.color = QuietEmpty;
                v.Name.alignment = TextAnchor.MiddleCenter;
                SetLocal(v.Name.rectTransform, 40f, 70f + v.Dy, 340f, 250f + v.Dy);
                return;
            }

            v.Name.text = CardTitle(listing);
            v.Name.color = Cream;
            v.Name.alignment = TextAnchor.MiddleLeft;
            if (hasCard)
            {
                float left = fig != null ? 156f : 52f;
                SetLocal(v.Name.rectTransform, left, 50f + v.Dy, 364f, 120f + v.Dy);
                SetLocal(v.Rarity.rectTransform, left, 122f + v.Dy, 364f, 150f + v.Dy);
                SetLocal(v.Stats.rectTransform, left, 154f + v.Dy, 364f, 182f + v.Dy);
                string rarityCue = CardFaceKitV2.RarityCueForName(listing.rarity);      // CR-516: same one-letter cue as the card faces
                v.Rarity.text = (rarityCue.Length > 0 ? rarityCue + "  " : string.Empty) + RarityLabel(listing.rarity);
                v.Rarity.color = RarityColor(listing.rarity);
                v.Stats.text = StatsLine(listing);
            }
            else
                SetLocal(v.Name.rectTransform, 52f, 58f + v.Dy, 364f, 200f + v.Dy);
            v.Seller.text = AnonymousSellerLabel;
            v.Price.text = $"{listing.askCredits} Market Credits";
            v.Listed.text = FormatListedAge(listing.createdUtcMs, DisplayNowMs());
        }

        // ---- detail column (shell wells measured on the approved RGBA shell) ----
        private Text _detailTitle, _detailSeller, _detailListed, _detailPrice, _primaryLabel;
        private Image _detailArtCoin, _detailPriceCoin, _detailCard;
        private Text _walletPillText;
        private Text _detailArtPrice;
        private GameObject _primaryButtonObj;
        private Button _primaryButton;
        private Image _primaryHit;
        private Image _primaryDim;
        private Text _hintText;

        private static readonly Vector4 DetailArtCoinTextPx = new Vector4(1350f, 430f, 1785f, 545f);
        private static readonly Vector4 DetailArtCardTextPx = new Vector4(1350f, 482f, 1785f, 552f);

        private void BuildSelectedPanel()
        {
            GameObject panel = new GameObject("SelectedPanel", typeof(RectTransform));
            panel.transform.SetParent(_canvasObj.transform, false);
            SetPx(panel.GetComponent<RectTransform>(), PanelPx, CanvasPx);

            // Big art frame: the asking price is the only item data the listing feed carries, so it leads.
            _detailArtCoin = MakeCoin(panel.transform, "DetailArt");
            SetPx(_detailArtCoin.rectTransform, new Vector4(1440f, 200f, 1690f, 420f), PanelPx);
            GameObject cardGo = new GameObject("DetailCard", typeof(RectTransform), typeof(Image));
            cardGo.transform.SetParent(panel.transform, false);
            _detailCard = cardGo.GetComponent<Image>();
            _detailCard.preserveAspect = true;
            _detailCard.raycastTarget = false;
            SetPx(_detailCard.rectTransform, new Vector4(1400f, 186f, 1730f, 476f), PanelPx);
            cardGo.SetActive(false);
            _detailArtPrice = MakeText(panel.transform, "DetailArtPrice", string.Empty, 44, TextAnchor.MiddleCenter, Gold, true, Title);
            _detailArtPrice.resizeTextForBestFit = true;
            _detailArtPrice.resizeTextMinSize = 22;
            _detailArtPrice.resizeTextMaxSize = 44;
            _detailArtPrice.verticalOverflow = VerticalWrapMode.Truncate;
            SetPx(_detailArtPrice.rectTransform, DetailArtCoinTextPx, PanelPx);

            _detailTitle = MakeText(panel.transform, "Details", StringTable.T("bazaarpresenter.loading", "Loading…"), 30, TextAnchor.MiddleCenter, Cream, true, Title);
            _detailTitle.resizeTextForBestFit = true;
            _detailTitle.resizeTextMinSize = 22;
            _detailTitle.resizeTextMaxSize = 30;
            _detailTitle.verticalOverflow = VerticalWrapMode.Truncate;
            SetPx(_detailTitle.rectTransform, new Vector4(1304f, 584f, 1839f, 650f), PanelPx);
            _detailSeller = MakeText(panel.transform, "DetailSeller", string.Empty, 24, TextAnchor.MiddleCenter, Color.white, false, HomeArtBoundLayout.CinzelRegular());
            SetPx(_detailSeller.rectTransform, new Vector4(1304f, 670f, 1839f, 717f), PanelPx);
            _detailListed = MakeText(panel.transform, "DetailListed", string.Empty, 24, TextAnchor.MiddleCenter, Color.white, false, HomeArtBoundLayout.CinzelRegular());
            SetPx(_detailListed.rectTransform, new Vector4(1304f, 734f, 1839f, 780f), PanelPx);
            _detailPrice = MakeText(panel.transform, "DetailPrice", string.Empty, 26, TextAnchor.MiddleLeft, Gold, true, Title);
            SetPx(_detailPrice.rectTransform, new Vector4(1310f, 803f, 1726f, 866f), PanelPx);
            _detailPriceCoin = MakeCoin(panel.transform, "DetailPriceCoin");
            SetPx(_detailPriceCoin.rectTransform, new Vector4(1746f, 810f, 1836f, 858f), PanelPx);

            // One primary action over the shell's green plate. Its label is the truthful verb for the active tab.
            GameObject action = new GameObject("Btn_PrimaryAction", typeof(RectTransform), typeof(Image), typeof(Button));
            action.transform.SetParent(panel.transform, false);
            Image aImg = action.GetComponent<Image>();
            aImg.color = new Color(1f, 1f, 1f, 0f);
            Button ab = action.GetComponent<Button>();
            ab.targetGraphic = aImg;
            ab.transition = Selectable.Transition.None;
            ab.onClick.AddListener(() => _ = RunPrimaryActionAsync());
            _primaryButton = ab;
            _primaryHit = aImg;
            SetPx(action.GetComponent<RectTransform>(), new Vector4(1371f, 892f, 1745f, 972f), PanelPx);
            _primaryLabel = MakeText(action.transform, "Text", StringTable.T("bazaarpresenter.buy", "BUY"), 34, TextAnchor.MiddleCenter, Color.white, true, Title);
            UISharedFoundation.StretchFull(_primaryLabel.rectTransform);
            Outline labelOutline = _primaryLabel.gameObject.AddComponent<Outline>();
            labelOutline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            labelOutline.effectDistance = new Vector2(1.5f, -1.5f);
            _primaryButtonObj = action;

            // Dim veil over the shell's green plate while the action is unavailable. Never a raycast target.
            GameObject dim = new GameObject("DisabledVeil", typeof(RectTransform), typeof(Image));
            dim.transform.SetParent(action.transform, false);
            UISharedFoundation.StretchFull(dim.GetComponent<RectTransform>());
            _primaryDim = dim.GetComponent<Image>();
            _primaryDim.color = new Color(0.04f, 0.045f, 0.06f, 0.62f);
            _primaryDim.raycastTarget = false;
            dim.transform.SetAsFirstSibling();
            dim.SetActive(false);
        }

        /// <summary>The selected browse listing, or null.</summary>
        private BazaarListingSummaryDto SelectedBrowseListing() =>
            string.IsNullOrEmpty(_selectedListingId) ? null : _browseListings.Find(l => l.listingId == _selectedListingId);

        /// <summary>Only actions backed by the active tab's current data are live.</summary>
        private bool PrimaryActionAvailable()
        {
            switch (_activeTab)
            {
                case 0: return HasServerCardIdentity(SelectedBrowseListing());
                case 1: return IsSandboxGateway && _sellCandidate != null;
                case 2: return !string.IsNullOrWhiteSpace(_selectedListingId);
                case 3: return true;
                default: return false;
            }
        }

        private void RefreshPrimaryAction()
        {
            if (_primaryButton == null) return;
            bool on = PrimaryActionAvailable();
            _primaryButton.interactable = on;
            _primaryHit.raycastTarget = on;
            _primaryDim.gameObject.SetActive(!on);
            _primaryLabel.color = on ? Color.white : new Color(1f, 1f, 1f, 0.5f);
        }

        /// <summary>The shell's bottom row of four painted pills has no runtime meaning; one flat plate carries the hint line.</summary>
        private void BuildHintPlate()
        {
            GameObject plate = new GameObject("HintPlate", typeof(RectTransform), typeof(Image));
            plate.transform.SetParent(_canvasObj.transform, false);
            SetPx(plate.GetComponent<RectTransform>(), HintPx, CanvasPx);
            Image pi = plate.GetComponent<Image>();
            pi.color = new Color(0.07f, 0.08f, 0.11f, 1f); // opaque: hides the shell's three empty footer pills behind one clean strip
            pi.raycastTarget = false;
            Color edge = new Color(0.70f, 0.56f, 0.28f, 0.55f);
            AddBar(plate.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -2), Vector2.zero, edge);
            AddBar(plate.transform, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 2), edge);
            AddBar(plate.transform, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(2, 0), edge);
            AddBar(plate.transform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-2, 0), Vector2.zero, edge);
            _hintText = MakeText(plate.transform, "HintText", string.Empty, 24, TextAnchor.MiddleCenter, new Color(0.85f, 0.85f, 0.80f), false, HomeArtBoundLayout.CinzelRegular());
            _hintText.resizeTextForBestFit = true;
            _hintText.resizeTextMinSize = 22;
            _hintText.resizeTextMaxSize = 24;
            _hintText.verticalOverflow = VerticalWrapMode.Truncate;
            SetLocal(_hintText.rectTransform, 18f, 6f, HintPx.z - HintPx.x - 18f, HintPx.w - HintPx.y - 6f);

            // Wallet readout in the shell's blue footer pill: coin + balance.
            GameObject pill = new GameObject("WalletPill", typeof(RectTransform));
            pill.transform.SetParent(_canvasObj.transform, false);
            SetPx(pill.GetComponent<RectTransform>(), WalletPillPx, CanvasPx);
            Image pillCoin = MakeCoin(pill.transform, "WalletCoin");
            SetLocal(pillCoin.rectTransform, 22f, 17f, 72f, 67f);
            _walletPillText = MakeText(pill.transform, "WalletAmount", "—", 30, TextAnchor.MiddleLeft, Gold, true, Title);
            _walletPillText.resizeTextForBestFit = true;
            _walletPillText.resizeTextMinSize = 22;
            _walletPillText.resizeTextMaxSize = 30;
            _walletPillText.verticalOverflow = VerticalWrapMode.Truncate;
            SetLocal(_walletPillText.rectTransform, 82f, 12f, 244f, 72f);
        }

        private void ApplyTabChrome()
        {
            string[] verbs = { StringTable.T("bazaarpresenter.buy", "BUY"), string.Empty, StringTable.T("bazaarpresenter.cancel", "CANCEL"), string.Empty };
            string[] subtitles =
            {
                StringTable.T("bazaarpresenter.subtitle_browse", "Cards listed by other riders"),
                StringTable.T("bazaarpresenter.subtitle_sell", "Offer a spare copy"),
                StringTable.T("bazaarpresenter.subtitle_my_listings", "Listings you have posted"),
                StringTable.T("bazaarpresenter.subtitle_wallet", "Your Market Credits"),
            };
            string[] hints =
            {
                StringTable.T("bazaarpresenter.browse_hint", "Select a card to see its details, then press BUY."),
                StringTable.T("bazaarpresenter.sell_not_available_yet", "Check back later."),
                StringTable.T("bazaarpresenter.my_listings_select_a_listing_then_ca", "My Listings — select a listing, then CANCEL."),
                StringTable.T("bazaarpresenter.wallet_your_market_credits_balance", "Wallet — your Market Credits balance."),
            };
            if (IsSandboxGateway)
            {
                verbs[1] = StringTable.T("bazaarpresenter.list", "LIST");
                hints[1] = StringTable.T("bazaarpresenter.sandbox_sell_rule", "Spare copies only — you keep 1. Equipped or evolved cards cannot be listed.");
            }
            if (_subtitleText != null) _subtitleText.text = subtitles[_activeTab];
            if (_walletPillText != null) _walletPillText.text = _walletBalance.HasValue ? _walletBalance.Value.ToString() : "—";
            for (int i = 0; i < _tabTexts.Count; i++)
                _tabTexts[i].color = i == _activeTab ? Gold : Cream;
            for (int i = 0; i < _tabImages.Count; i++)
            {
                _tabImages[i].sprite = null;
                _tabImages[i].type = Image.Type.Simple;
                _tabImages[i].color = i == _activeTab ? new Color(1f, 0.84f, 0.42f, 0.16f) : new Color(1f, 1f, 1f, 0f);
            }
            if (_primaryButtonObj != null)
            {
                _primaryButtonObj.SetActive(!string.IsNullOrEmpty(verbs[_activeTab]));
                _primaryLabel.text = verbs[_activeTab];
            }
            RefreshPrimaryAction();
            if (_hintText != null && _listingsStale && _activeTab == 0)
                _hintText.text = StringTable.T("bazaarpresenter.listings_outdated_u2014_tap_browse_t", "Listings outdated \u2014 tap BROWSE to refresh.");
            else if (_hintText != null)
                _hintText.text = hints[_activeTab];
        }

        private void SelectTab(int tabIndex)
        {
            _activeTab = Mathf.Clamp(tabIndex, 0, 3);
            ApplyTabChrome();
            ClearWellSelection();
            switch (_activeTab)
            {
                case 0:
                    _selectedListingId = string.Empty;
                    _ = RefreshBrowseAsync();
                    break;
                case 1:
                    if (IsSandboxGateway) ShowSandboxSellCandidate();
                    else
                    {
                        SetDetails(StringTable.T("bazaarpresenter.sell_not_available_yet", "Check back later."));
                        SetStatus(string.Empty);
                    }
                    break;
                case 2:
                    SetDetails(StringTable.T("bazaarpresenter.my_listings", "My Listings"));
                    SetStatus(string.Empty);
                    _selectedListingId = string.Empty;
                    if (IsSandboxGateway) _ = RefreshSandboxMyListingsAsync();
                    break;
                case 3:
                    SetDetails("Wallet");
                    SetStatus(string.Empty);
                    _ = RefreshWalletAsync();
                    break;
            }
            RefreshPrimaryAction();
        }

        private void ClearWellSelection()
        {
            _selectedWell = -1;
            if (_wells == null) return;
            foreach (WellView v in _wells) if (v != null && v.Selected != null) v.Selected.SetActive(false);
        }

        private void SelectListingWell(int wellIndex)
        {
            ClearWellSelection();
            _selectedWell = wellIndex;
            if (_activeTab == 0 && wellIndex >= 0 && wellIndex < _browseListings.Count)
            {
                BazaarListingSummaryDto listing = _browseListings[wellIndex];
                _selectedListingId = listing.listingId;
                _wells[wellIndex].Selected.SetActive(true);
                SetListingDetails(listing);
                SetStatus($"Listing selected — ask {listing.askCredits}");
                RefreshPrimaryAction();
                return;
            }

            if (_activeTab == 1 && IsSandboxGateway && wellIndex == 0 && _sellCandidate != null)
            {
                ShowSandboxSellCandidate();
                return;
            }

            if (_activeTab == 2 && wellIndex >= 0 && wellIndex < _browseListings.Count)
            {
                BazaarListingSummaryDto listing = _browseListings[wellIndex];
                _selectedListingId = listing.listingId;
                _wells[wellIndex].Selected.SetActive(true);
                SetListingDetails(listing);
                SetStatus($"Your listing — ask {listing.askCredits}");
                RefreshPrimaryAction();
                return;
            }

            // Honest empty catalog: do not invent listing-well-N ids for Buy/Cancel.
            _selectedListingId = string.Empty;
            SetDetails(string.Empty);
            SetStatus(StringTable.T("bazaarpresenter.no_listing_here", "No listing here."));
        }

        private void SetListingDetails(BazaarListingSummaryDto listing)
        {
            SetDetailLines(CardTitle(listing), AnonymousSellerLabel,
                FormatListedAge(listing.createdUtcMs, DisplayNowMs()),
                $"Ask: {listing.askCredits} Market Credits", listing.askCredits.ToString(), true, listing);
        }

        private void SetDetailLines(string title, string seller, string listed, string price, string bigPrice, bool coin, BazaarListingSummaryDto card = null)
        {
            if (_detailTitle == null) return;
            Sprite fig = HasCardArtData(card) ? CardFaceArt.FigureSprite(card.cardId) : null;
            if (_detailCard != null)
            {
                _detailCard.sprite = fig;
                _detailCard.gameObject.SetActive(fig != null);
            }
            if (fig != null)
            {
                _detailArtCoin.gameObject.SetActive(false);
                _detailArtPrice.fontSize = 28; _detailArtPrice.resizeTextMaxSize = 28;
                _detailArtPrice.color = RarityColor(card.rarity);
                SetPx(_detailArtPrice.rectTransform, DetailArtCardTextPx, PanelPx);
                bigPrice = (string.IsNullOrEmpty(card.rarity) ? string.Empty : RarityLabel(card.rarity) + "   ") + StatsLine(card);
            }
            else
            {
                _detailArtCoin.gameObject.SetActive(true);
                _detailArtPrice.fontSize = 44; _detailArtPrice.resizeTextMaxSize = 44;
                _detailArtPrice.color = Gold;
                SetPx(_detailArtPrice.rectTransform, DetailArtCoinTextPx, PanelPx);
            }
            _detailTitle.text = ServiceStatusCopy.LooksLikeDiagnostic(title) ? string.Empty : (title ?? string.Empty);
            // The shell paints these bars whether or not a listing is selected; an em dash reads as "nothing here" rather than an empty box.
            _detailSeller.text = string.IsNullOrEmpty(seller) ? "—" : seller;
            _detailListed.text = string.IsNullOrEmpty(listed) ? "—" : listed;
            _detailPrice.text = string.IsNullOrEmpty(price) ? "—" : price;
            _detailArtPrice.text = string.IsNullOrEmpty(bigPrice) ? "—" : bigPrice;
            _detailArtCoin.color = coin ? Color.white : new Color(1f, 1f, 1f, 0.28f);
            _detailPriceCoin.gameObject.SetActive(coin);
        }

        /// <summary>Returns one spare copy that the closed-test seller may list. The last copy, every card used by any saved deck,
        /// and every evolved card stay ineligible. This is a read-only presenter rule; the fake gateway owns the sandbox listing.</summary>
        private MyriadOfDragons.Save.CardProgressionRecord FindSandboxSellCandidate()
        {
            MyriadOfDragons.Save.PlayerProfile profile = MyriadOfDragons.Data.SaveManager.SaveData;
            if (profile == null || profile.cardProgression == null) return null;

            var equipped = new HashSet<string>(System.StringComparer.Ordinal);
            if (profile.activeDeckCardIds != null)
                foreach (string cardId in profile.activeDeckCardIds)
                    if (!string.IsNullOrWhiteSpace(cardId)) equipped.Add(cardId);
            if (profile.savedDecks != null)
                foreach (MyriadOfDragons.Save.SavedDeck deck in profile.savedDecks)
                    if (deck != null && deck.cardIds != null)
                        foreach (string cardId in deck.cardIds)
                            if (!string.IsNullOrWhiteSpace(cardId)) equipped.Add(cardId);

            foreach (MyriadOfDragons.Save.CardProgressionRecord record in profile.cardProgression)
            {
                if (record == null || string.IsNullOrWhiteSpace(record.cardId)) continue;
                if (record.copyCount <= 1 || record.evolutionStep > 0) continue;
                if (equipped.Contains(record.cardId) || _listedSandboxCardIds.Contains(record.cardId)) continue;
                return record;
            }
            return null;
        }

        private void ShowSandboxSellCandidate(bool preserveStatus = false)
        {
            ClearWellSelection();
            _selectedListingId = string.Empty;
            _sellCandidate = FindSandboxSellCandidate();
            for (int i = 0; i < _wells.Length; i++) SetWellFilled(i, null);

            if (_sellCandidate == null)
            {
                SetDetails(StringTable.T("bazaarpresenter.no_eligible_duplicates", "No eligible spare copies. You always keep your last copy."));
                if (!preserveStatus) SetStatus(StringTable.T("bazaarpresenter.sell_rule_short", "Equipped and evolved cards cannot be listed."));
                RefreshPrimaryAction();
                return;
            }

            var display = new BazaarListingSummaryDto
            {
                listingId = "demo-listing-sell-candidate",
                instanceId = "sandbox-owned-copy-" + _sellCandidate.cardId,
                sellerId = MyriadOfDragons.Metagame.DemoData.DemoBazaarGateway.LocalSellerId,
                askCredits = SandboxAskCredits,
                createdUtcMs = DisplayNowMs(),
            };
            MyriadOfDragons.Cards.Card ownedCard = MyriadOfDragons.Cards.CardDatabase.Instance != null ? MyriadOfDragons.Cards.CardDatabase.Instance.GetCard(_sellCandidate.cardId) : null;
            if (ownedCard != null)
            {
                display.cardId = _sellCandidate.cardId;
                display.cardName = ownedCard.DisplayName;
                display.attack = ownedCard.Attack;
                display.health = ownedCard.Health;
                display.rarity = ownedCard.Rarity <= 2 ? "common" : ownedCard.Rarity == 3 ? "uncommon" : ownedCard.Rarity <= 5 ? "rare" : ownedCard.Rarity == 6 ? "epic" : "legendary";
            }
            SetWellFilled(0, display);
            _wells[0].Name.text = CardDisplayName(_sellCandidate.cardId);
            _wells[0].Seller.text = $"Owned: {_sellCandidate.copyCount} · Keeps 1";
            _wells[0].Price.text = $"Ask: {SandboxAskCredits} Market Credits";
            _wells[0].Listed.text = StringTable.T("bazaarpresenter.eligible_duplicate", "Not equipped · Not evolved");
            _wells[0].Selected.SetActive(true);
            _selectedWell = 0;
            SetDetailLines(CardDisplayName(_sellCandidate.cardId), $"Owned: {_sellCandidate.copyCount} copies · 1 stays",
                StringTable.T("bazaarpresenter.eligible_duplicate", "Not equipped · Not evolved"),
                $"Ask: {SandboxAskCredits} Market Credits", SandboxAskCredits.ToString(), true, display);
            if (!preserveStatus) SetStatus(StringTable.T("bazaarpresenter.one_eligible_duplicate", "1 eligible spare copy."));
            RefreshPrimaryAction();
        }

        private async Task<BazaarListingsQueryResult> RefreshSandboxMyListingsAsync()
        {
            if (!BeginBusy(StringTable.T("bazaarpresenter.loading_my_listings", "Loading your listings…")))
                return new BazaarListingsQueryResult { errorCode = StringTable.T("bazaarpresenter.busy", "BUSY") };
            try
            {
                BazaarListingsQueryResult result = await _gateway.QueryListingsAsync(BazaarOpenValues.ShellListingWellCount, null, Token).ConfigureAwait(true);
                if (_canvasObj == null)
                    return result ?? new BazaarListingsQueryResult { errorCode = "CANCELLED" };
                _browseListings = result != null && result.success && result.listings != null
                    ? result.listings.FindAll(l => string.Equals(l.sellerId, MyriadOfDragons.Metagame.DemoData.DemoBazaarGateway.LocalSellerId, System.StringComparison.Ordinal))
                    : new List<BazaarListingSummaryDto>();
                ClearWellSelection();
                _selectedListingId = string.Empty;
                for (int i = 0; i < _wells.Length; i++) SetWellFilled(i, i < _browseListings.Count ? _browseListings[i] : null);
                if (result == null || !result.success)
                {
                    SetStatus(ServiceStatusCopy.Unavailable);
                    SetDetails(ServiceStatusCopy.Unavailable);
                }
                else
                {
                    SetStatus($"{_browseListings.Count} active listing{(_browseListings.Count == 1 ? string.Empty : "s")}.");
                    SetDetails(_browseListings.Count == 0
                        ? StringTable.T("bazaarpresenter.no_personal_listings", "You have no active listings.")
                        : StringTable.T("bazaarpresenter.select_personal_listing", "Select your listing to cancel it."));
                }
                RefreshPrimaryAction();
                return result;
            }
            catch (System.Exception)
            {
                SetStatus(ServiceStatusCopy.Unavailable);
                SetDetails(ServiceStatusCopy.Unavailable);
                return new BazaarListingsQueryResult { errorCode = "CLIENT_EXCEPTION" };
            }
            finally
            {
                EndBusy();
            }
        }

        private async Task<BazaarListingsQueryResult> RefreshBrowseAsync()
        {
            if (!BeginBusy(StringTable.T("bazaarpresenter.loading_listings", "Loading listings…")))
                return new BazaarListingsQueryResult { errorCode = StringTable.T("bazaarpresenter.busy", "BUSY") };
            try
            {
                BazaarListingsQueryResult result = await _gateway.QueryListingsAsync(BazaarOpenValues.ShellListingWellCount, null, Token).ConfigureAwait(true);
                if (_canvasObj == null)
                    return result ?? new BazaarListingsQueryResult { errorCode = "CANCELLED" };
                _browseListings = result != null && result.success && result.listings != null
                    ? result.listings
                    : new List<BazaarListingSummaryDto>();

                ClearWellSelection();
                // A successful browse clears the outdated state; a failed retry while already outdated stays outdated.
                if (result != null && result.success) _listingsStale = false;
                for (int i = 0; i < _wells.Length; i++)
                    SetWellFilled(i, i < _browseListings.Count ? _browseListings[i] : null);
                if (_listingsStale)
                    for (int i = 0; i < _wells.Length; i++) _wells[i].Name.text = StringTable.T("bazaarpresenter.outdated", "Outdated");

                if (result == null)
                {
                    SetStatus(ServiceStatusCopy.Unavailable);
                    SetDetails(ServiceStatusCopy.Unavailable);
                }
                else if (!result.success)
                {
                    SetStatus(ServiceStatusCopy.Unavailable);
                    SetDetails(ServiceStatusCopy.Unavailable);
                }
                else
                {
                    SetStatus($"{_browseListings.Count} active listings.");
                    RefreshPrimaryAction();
                    SetDetails(_browseListings.Count == 0
                        ? StringTable.T("sandbox.bazaar.empty", "No listings right now.")
                        : _browseListings.Exists(HasServerCardIdentity)
                            ? StringTable.T("bazaarpresenter.select_a_card_to_view_it", "Select a card to view it.")
                            : StringTable.T("bazaarpresenter.select_a_listing_to_view_it_buying_i", "Select a listing to view it. Buying is browse-only for now."));
                    if (!_walletBalance.HasValue)
                    {
                        try
                        {
                            BazaarWalletResult first = await _gateway.GetWalletAsync(Token).ConfigureAwait(true);
                            if (_canvasObj != null && first != null && string.IsNullOrEmpty(first.errorCode))
                            {
                                _walletBalance = first.balanceCredits;
                                if (_walletPillText != null) _walletPillText.text = first.balanceCredits.ToString();
                            }
                        }
                        catch (System.Exception) { /* the pill keeps its dash; the Wallet tab reports the failure */ }
                    }
                    // Sandbox: the detail panel opens on the first card instead of empty (live feeds keep the explicit tap).
                    if (IsSandboxGateway && _activeTab == 0 && _canvasObj != null && _browseListings.Count > 0 && string.IsNullOrEmpty(_selectedListingId))
                    {
                        SelectListingWell(0);
                        SetStatus($"{_browseListings.Count} active listings.");
                    }
                }

                return result;
            }
            catch (System.Exception ex)
            {
                SetStatus(ServiceStatusCopy.Unavailable);
                return new BazaarListingsQueryResult { errorCode = "CLIENT_EXCEPTION" };
            }
            finally
            {
                EndBusy();
            }
        }

        private async Task RunPrimaryActionAsync()
        {
            if (_busy) return;
            switch (_activeTab)
            {
                case 0:
                    if (!PrimaryActionAvailable())
                    {
                        SetStatus(string.IsNullOrEmpty(_selectedListingId) ? StringTable.T("bazaarpresenter.select_a_listing_first", "Select a listing first.") : StringTable.T("bazaarpresenter.browse_only_u2014_buying_is_not_avai", "Browse listings here."));
                        break;
                    }
                    await BuyItemAsync(_selectedListingId).ConfigureAwait(true);
                    break;
                case 1:
                    if (!IsSandboxGateway)
                    {
                        SetStatus(ServiceStatusCopy.Unavailable);
                        break;
                    }
                    if (_sellCandidate == null)
                    {
                        SetStatus(StringTable.T("bazaarpresenter.no_eligible_duplicates", "No eligible spare copies."));
                        break;
                    }
                    string listedCardId = _sellCandidate.cardId;
                    BazaarListingResult listed = await ListItemAsync("sandbox-owned-copy-" + listedCardId, SandboxAskCredits).ConfigureAwait(true);
                    if (listed != null && listed.success)
                    {
                        _listedSandboxCardIds.Add(listedCardId);
                        ShowSandboxSellCandidate();
                    }
                    break;
                case 2:
                    await CancelListingAsync(_selectedListingId).ConfigureAwait(true);
                    break;
                case 3:
                    await RefreshWalletAsync().ConfigureAwait(true);
                    break;
            }
        }

        private async Task<BazaarWalletResult> RefreshWalletAsync()
        {
            if (!BeginBusy(StringTable.T("bazaarpresenter.loading_wallet", "Loading wallet…")))
                return new BazaarWalletResult { errorCode = StringTable.T("bazaarpresenter.busy", "BUSY") };
            try
            {
                BazaarWalletResult result = await _gateway.GetWalletAsync(Token).ConfigureAwait(true);
                if (_canvasObj == null)
                    return result ?? new BazaarWalletResult { errorCode = "CANCELLED" };
                if (result == null)
                {
                    SetStatus(ServiceStatusCopy.Unavailable);
                    return new BazaarWalletResult { errorCode = "NULL_RESPONSE" };
                }

                if (!string.IsNullOrEmpty(result.errorCode))
                {
                    SetStatus(ServiceStatusCopy.Unavailable);
                    SetDetails(string.Empty);
                }
                else
                {
                    _walletBalance = result.balanceCredits;
                    ApplyTabChrome();
                    SetStatus($"Wallet: {result.balanceCredits} Market Credits");
                    SetDetailLines("Wallet", string.Empty, string.Empty, $"{result.balanceCredits} Market Credits", result.balanceCredits.ToString(), true);
                }

                return result;
            }
            catch (System.Exception ex)
            {
                SetStatus(ServiceStatusCopy.Unavailable);
                return new BazaarWalletResult { errorCode = "CLIENT_EXCEPTION" };
            }
            finally
            {
                EndBusy();
            }
        }

        private async Task<BazaarListingResult> ListItemAsync(string instanceId, int askCredits)
        {
            if (!BeginBusy(StringTable.T("bazaarpresenter.listing_item", "Listing item…")))
                return new BazaarListingResult { errorCode = StringTable.T("bazaarpresenter.busy", "BUSY") };
            try
            {
                BazaarListingResult result = await _gateway.ListItemAsync(instanceId, askCredits, Token).ConfigureAwait(true);
                if (_canvasObj == null)
                    return result ?? new BazaarListingResult { errorCode = "CANCELLED" };
                if (result == null)
                {
                    SetStatus(ServiceStatusCopy.Unavailable);
                    return new BazaarListingResult { errorCode = "NULL_RESPONSE" };
                }

                if (result.success)
                {
                    SetStatus($"Listed (fee {result.goldFeeDue}g)");
                    SetDetailLines(StringTable.T("bazaarpresenter.item_listed", "Item listed"), string.Empty, string.Empty, $"Fee: {result.goldFeeDue} Gold", string.Empty, false);
                    await RefreshAfterTransactionAsync().ConfigureAwait(true);
                }
                else
                {
                    SetStatus(ServiceStatusCopy.Unavailable);
                    SetDetails(string.Empty);
                }
                return result;
            }
            catch (System.Exception ex)
            {
                SetStatus(ServiceStatusCopy.Unavailable);
                return new BazaarListingResult { errorCode = "CLIENT_EXCEPTION" };
            }
            finally
            {
                EndBusy();
            }
        }

        private async Task<BazaarBuyResult> BuyItemAsync(string listingId)
        {
            if (string.IsNullOrWhiteSpace(listingId))
            {
                SetStatus(StringTable.T("bazaarpresenter.select_a_listing_first", "Select a listing first."));
                return new BazaarBuyResult { errorCode = "INVALID_REQUEST" };
            }

            if (!BeginBusy(StringTable.T("bazaarpresenter.buying", "Buying…")))
                return new BazaarBuyResult { errorCode = StringTable.T("bazaarpresenter.busy", "BUSY") };
            try
            {
                string idempotencyKey = System.Guid.NewGuid().ToString("N");
                BazaarBuyResult result = await _gateway.BuyItemAsync(listingId, idempotencyKey, Token).ConfigureAwait(true);
                if (_canvasObj == null)
                    return result ?? new BazaarBuyResult { errorCode = "CANCELLED" };
                if (result == null)
                {
                    SetStatus(ServiceStatusCopy.Unavailable);
                    return new BazaarBuyResult { errorCode = "NULL_RESPONSE" };
                }

                if (result.success)
                {
                    SetStatus($"Bought for {result.pricePaidCredits} credits");
                    BazaarListingSummaryDto sold = _browseListings.Find(l => l.listingId == listingId);
                    SetDetailLines(StringTable.T("bazaarpresenter.purchase_complete", "Purchase complete"), sold != null ? CardTitle(sold) : string.Empty, "Sold",
                        $"Paid: {result.pricePaidCredits} Market Credits", result.pricePaidCredits.ToString(), true, sold);
                    await RefreshAfterTransactionAsync().ConfigureAwait(true);
                }
                else if (string.Equals(result.errorCode, "INSUFFICIENT_FUNDS", System.StringComparison.Ordinal))
                {
                    SetStatus(StringTable.T("bazaarpresenter.not_enough_credits", "Not enough Market Credits."));
                }
                else
                {
                    SetStatus(ServiceStatusCopy.Unavailable);
                    SetDetails(string.Empty);
                }
                return result;
            }
            catch (System.Exception ex)
            {
                SetStatus(ServiceStatusCopy.Unavailable);
                return new BazaarBuyResult { errorCode = "CLIENT_EXCEPTION" };
            }
            finally
            {
                EndBusy();
            }
        }

        private async Task<BazaarCancelResult> CancelListingAsync(string listingId)
        {
            if (string.IsNullOrWhiteSpace(listingId))
            {
                SetStatus(StringTable.T("bazaarpresenter.select_a_listing_first", "Select a listing first."));
                return new BazaarCancelResult { errorCode = "INVALID_REQUEST" };
            }

            if (!BeginBusy(StringTable.T("bazaarpresenter.cancelling", "Cancelling…")))
                return new BazaarCancelResult { errorCode = StringTable.T("bazaarpresenter.busy", "BUSY") };
            try
            {
                BazaarCancelResult result = await _gateway.CancelListingAsync(listingId, Token).ConfigureAwait(true);
                if (_canvasObj == null)
                    return result ?? new BazaarCancelResult { errorCode = "CANCELLED" };
                if (result == null)
                {
                    SetStatus(ServiceStatusCopy.Unavailable);
                    return new BazaarCancelResult { errorCode = "NULL_RESPONSE" };
                }

                if (result.success)
                {
                    SetStatus(StringTable.T("bazaarpresenter.listing_cancelled", "Listing cancelled."));
                    SetDetailLines(StringTable.T("bazaarpresenter.listing_cancelled_449", "Listing cancelled"), string.Empty, string.Empty, string.Empty, string.Empty, false);
                    await RefreshAfterTransactionAsync().ConfigureAwait(true);
                }
                else
                {
                    SetStatus(ServiceStatusCopy.Unavailable);
                    SetDetails(string.Empty);
                }
                return result;
            }
            catch (System.Exception ex)
            {
                SetStatus(ServiceStatusCopy.Unavailable);
                return new BazaarCancelResult { errorCode = "CLIENT_EXCEPTION" };
            }
            finally
            {
                EndBusy();
            }
        }

        private int? _walletBalance;

        private bool _listingsStale;

        /// <summary>After a successful BUY/LIST/CANCEL: re-query the listing feed (the sold/cancelled listing drops out, a new one
        /// appears), clear the now-stale selection, and re-read the wallet. The transaction's own status/result text is preserved.
        /// If either refresh fails, the grid is marked outdated (never shown as current), the selection is cleared so the old
        /// action cannot repeat, and the detail region says how to retry (the existing Browse refresh).</summary>
        private async Task RefreshAfterTransactionAsync()
        {
            bool listingsOk = false, walletOk = false;
            try
            {
                BazaarListingsQueryResult q = await _gateway.QueryListingsAsync(BazaarOpenValues.ShellListingWellCount, null, Token).ConfigureAwait(true);
                if (_canvasObj == null) return;
                if (q != null && q.success)
                {
                    listingsOk = true;
                    _listingsStale = false;
                    _browseListings = q.listings ?? new List<BazaarListingSummaryDto>();
                    if (_activeTab == 2 && IsSandboxGateway)
                        _browseListings = _browseListings.FindAll(l => string.Equals(l.sellerId, MyriadOfDragons.Metagame.DemoData.DemoBazaarGateway.LocalSellerId, System.StringComparison.Ordinal));
                    ClearWellSelection();
                    _selectedListingId = string.Empty;
                    for (int i = 0; i < _wells.Length; i++)
                        SetWellFilled(i, i < _browseListings.Count ? _browseListings[i] : null);
                }

                BazaarWalletResult w = await _gateway.GetWalletAsync(Token).ConfigureAwait(true);
                if (_canvasObj == null) return;
                if (w != null && string.IsNullOrEmpty(w.errorCode))
                {
                    walletOk = true;
                    _walletBalance = w.balanceCredits;
                }
            }
            catch (System.Exception)
            {
                if (_canvasObj == null) return;
            }

            if (!listingsOk) MarkListingsStale();
            if (!walletOk) _walletBalance = null; // an old balance must not read as current
            if (!listingsOk || !walletOk)
                _detailListed.text = !listingsOk
                    ? StringTable.T("bazaarpresenter.listings_outdated_u2014_tap_browse", "Listings outdated \u2014 tap BROWSE")
                    : StringTable.T("bazaarpresenter.wallet_not_refreshed_u2014_tap_walle", "Wallet not refreshed \u2014 tap WALLET");
            ApplyTabChrome();
        }

        /// <summary>The feed could not be re-read: every tile becomes "Outdated", nothing is selectable, the old ids are dropped.</summary>
        private void MarkListingsStale()
        {
            _listingsStale = true;
            _browseListings = new List<BazaarListingSummaryDto>();
            _selectedListingId = string.Empty;
            ClearWellSelection();
            for (int i = 0; i < _wells.Length; i++)
            {
                SetWellFilled(i, null);
                _wells[i].Name.text = StringTable.T("bazaarpresenter.outdated", "Outdated");
            }
            RefreshPrimaryAction();
        }

        private bool BeginBusy(string message)
        {
            if (_busy) return false;
            _busy = true;
            SetStatus(message);
            return true;
        }

        private void EndBusy() => _busy = false;

        private CancellationToken Token =>
            _cts != null ? _cts.Token : CancellationToken.None;

        private void SetStatus(string message)
        {
            if (_statusText != null)
                _statusText.text = ServiceStatusCopy.LooksLikeDiagnostic(message) ? ServiceStatusCopy.Unavailable : (message ?? string.Empty);
        }

        private void SetDetails(string message) =>
            SetDetailLines(message, string.Empty, string.Empty, string.Empty, string.Empty, false);

        private static void SetNorm(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public void TeardownUI()
        {
            if (_cts != null)
            {
                _cts.Cancel();
                _cts.Dispose();
                _cts = null;
            }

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
