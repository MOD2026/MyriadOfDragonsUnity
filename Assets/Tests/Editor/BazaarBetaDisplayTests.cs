using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Interim beta display (docs/BAZAAR_BETA_DISPLAY_DECISION_2026-10-05.md): today's listing feed has no card
    /// identity, so the screen shows price/age only, never raw ids, and Buy is browse-only. Relationship
    /// assertions only - no balance magnitudes.
    /// </summary>
    public class BazaarBetaDisplayTests
    {
        private const string DistinctiveInstance = "inst-ZQX7731-secretInstance";
        private const string DistinctiveSeller = "sellerZQX9914-secretSeller";
        private const long NowMs = 1_800_000_000_000L;

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDBazaarBeta_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            BazaarPresenter.DisplayClockMsForTests = () => NowMs;
            BazaarPresenter.IdentityPredicateOverrideForTests = null;
        }

        [TearDown]
        public void TearDown()
        {
            BazaarPresenter.DisplayClockMsForTests = null;
            BazaarPresenter.IdentityPredicateOverrideForTests = null;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private sealed class Gateway : IBazaarGateway
        {
            public List<BazaarListingSummaryDto> Listings = new List<BazaarListingSummaryDto>();
            public int BuyCalls;

            public Task<BazaarWalletResult> GetWalletAsync(CancellationToken ct) =>
                Task.FromResult(new BazaarWalletResult { balanceCredits = 7 });
            public Task<BazaarListingResult> ListItemAsync(string i, int a, CancellationToken ct) =>
                Task.FromResult(new BazaarListingResult { success = false, errorCode = "X" });
            public Task<BazaarBuyResult> BuyItemAsync(string l, string k, CancellationToken ct)
            {
                BuyCalls++;
                return Task.FromResult(new BazaarBuyResult { success = false, errorCode = "X" });
            }
            public Task<BazaarCancelResult> CancelListingAsync(string l, CancellationToken ct) =>
                Task.FromResult(new BazaarCancelResult { success = false, errorCode = "X" });
            public Task<BazaarListingsQueryResult> QueryListingsAsync(int p, string t, CancellationToken ct) =>
                Task.FromResult(new BazaarListingsQueryResult { success = true, listings = Listings });
        }

        private static BazaarListingSummaryDto Listing(string id, int ask, long createdMs) =>
            new BazaarListingSummaryDto
            {
                listingId = id,
                instanceId = DistinctiveInstance + "-" + id,
                sellerId = DistinctiveSeller + "-" + id,
                askCredits = ask,
                createdUtcMs = createdMs,
            };

        private BazaarPresenter Open(Gateway g)
        {
            var go = new GameObject("BazaarBetaHost");
            _spawned.Add(go);
            var p = go.AddComponent<BazaarPresenter>();
            p.Initialize(null, g);
            return p;
        }

        private static Gateway TwoListings() => new Gateway
        {
            Listings = new List<BazaarListingSummaryDto>
            {
                Listing("a", 4321, NowMs - 5L * 60_000L),
                Listing("b", 987, NowMs - 3L * 3_600_000L),
            },
        };

        private static Transform Well(BazaarPresenter p, int i) =>
            p.CanvasObjectForTests.transform.Find($"ListingGrid/ListingWell_{i}");

        private static IEnumerable<string> AllText(BazaarPresenter p) =>
            p.CanvasObjectForTests.GetComponentsInChildren<Text>(true).Select(t => t.text ?? string.Empty);

        private static string Txt(Transform root, string child) => root.Find(child).GetComponent<Text>().text;

        [Test]
        public void NoRenderedText_LeaksInstanceOrSellerIds_AndTruthfulLabelsAreShown()
        {
            BazaarPresenter p = Open(TwoListings());
            Well(p, 0).GetComponent<Button>().onClick.Invoke();   // also fills the detail well + status line
            Well(p, 1).GetComponent<Button>().onClick.Invoke();

            foreach (string text in AllText(p))
            {
                StringAssert.DoesNotContain("ZQX", text, "Raw instance/seller id leaked into rendered text.");
                StringAssert.DoesNotContain(DistinctiveInstance, text);
                StringAssert.DoesNotContain(DistinctiveSeller, text);
                StringAssert.DoesNotContain("Item ", text);
            }
            Assert.IsTrue(AllText(p).Contains(BazaarPresenter.CardIdentityUnavailableLabel));
            Assert.IsTrue(AllText(p).Contains("Seller: Anonymous"));
            Assert.AreEqual(BazaarPresenter.CardIdentityUnavailableLabel, Txt(Well(p, 0), "Placeholder"));
            Assert.AreEqual("Seller: Anonymous", Txt(Well(p, 0), "Seller"));
            Assert.AreEqual(BazaarPresenter.CardIdentityUnavailableLabel, p.DetailTitleTextForTests);
            StringAssert.DoesNotContain("ZQX", p.StatusTextForTests);
        }

        [Test]
        public void Price_ShowsAskCredits_LabelledMarketCredits_OnTileAndDetail()
        {
            BazaarPresenter p = Open(TwoListings());
            string tile0 = Txt(Well(p, 0), "Price"), tile1 = Txt(Well(p, 1), "Price");
            StringAssert.Contains("4321", tile0);
            StringAssert.Contains("Market Credits", tile0);
            StringAssert.Contains("987", tile1);
            StringAssert.DoesNotContain("4321", tile1, "A tile shows its own price, not another listing's.");

            Well(p, 0).GetComponent<Button>().onClick.Invoke();
            StringAssert.Contains("4321", p.CanvasObjectForTests.transform.Find("SelectedPanel/DetailPrice").GetComponent<Text>().text);
            StringAssert.Contains("4321", p.CanvasObjectForTests.transform.Find("SelectedPanel/DetailArtPrice").GetComponent<Text>().text);
        }

        [Test]
        public async Task Buy_IsNonInteractive_WithoutIdentity_AndEnablingIsDrivenBySinglePredicate()
        {
            Gateway g = TwoListings();
            BazaarPresenter p = Open(g);
            Button buy = p.CanvasObjectForTests.transform.Find("SelectedPanel/Btn_PrimaryAction").GetComponent<Button>();

            Assert.IsFalse(BazaarPresenter.HasServerCardIdentity(g.Listings[0]), "Today's DTO carries no card identity.");
            Assert.IsFalse(BazaarPresenter.HasServerCardIdentity(null));

            Well(p, 0).GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual("a", p.SelectedListingIdForTests);
            Assert.IsFalse(buy.interactable, "Browse-only: Buy must be disabled.");
            Assert.IsFalse(buy.targetGraphic.raycastTarget, "Disabled Buy must not own a raycast.");
            Assert.Less(buy.GetComponentInChildren<Text>().color.a, 1f, "Disabled Buy must look disabled.");
            Assert.IsTrue(buy.transform.Find("DisabledVeil").gameObject.activeSelf);

            await p.RunPrimaryActionForTests();
            Assert.AreEqual(0, g.BuyCalls, "A browse-only listing must never reach the Buy gateway call.");

            // A future contract extension flips the one predicate; nothing else changes.
            BazaarPresenter.IdentityPredicateOverrideForTests = l => l != null && l.listingId == "a";
            Well(p, 0).GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(buy.interactable);
            Assert.IsTrue(buy.targetGraphic.raycastTarget);
            Assert.IsFalse(buy.transform.Find("DisabledVeil").gameObject.activeSelf);
            Well(p, 1).GetComponent<Button>().onClick.Invoke();   // predicate false for "b"
            Assert.IsFalse(buy.interactable);
        }

        [Test]
        public void EmptyWells_AreQuietPlaceholders_NotControls_AndShowNoListingData()
        {
            BazaarPresenter p = Open(TwoListings());
            for (int i = 2; i < BazaarOpenValues.ShellListingWellCount; i++)
            {
                Transform w = Well(p, i);
                Assert.IsNull(w.GetComponent<Selectable>(), $"Well {i} must not be a Selectable.");
                Assert.IsNull(w.GetComponent<Button>(), $"Well {i} must not be a Button.");
                Assert.AreEqual(BazaarPresenter.EmptyWellLabel, Txt(w, "Placeholder"));
                foreach (Graphic gr in w.GetComponentsInChildren<Graphic>(true))
                    Assert.IsFalse(gr.raycastTarget, $"Well {i} graphic '{gr.name}' must not receive raycasts.");
                foreach (string hidden in new[] { "Seller", "Price", "Listed", "PriceIcon" })
                    Assert.IsFalse(w.Find(hidden).gameObject.activeSelf, $"Well {i} must not show '{hidden}'.");
                foreach (Text t in w.GetComponentsInChildren<Text>(false))
                {
                    StringAssert.DoesNotContain("Credits", t.text);
                    StringAssert.DoesNotContain("Seller", t.text);
                    StringAssert.DoesNotContain("BUY", t.text);
                }
            }
            // Filled wells stay real controls.
            Assert.IsNotNull(Well(p, 0).GetComponent<Button>());
            Assert.IsTrue(Well(p, 0).GetComponent<Image>().raycastTarget);
        }

        [Test]
        public void ListingAge_DerivesFromCreatedUtcMs_AndGatesNothing()
        {
            var g = new Gateway
            {
                Listings = new List<BazaarListingSummaryDto>
                {
                    Listing("m", 10, NowMs - 5L * 60_000L),
                    Listing("h", 10, NowMs - 3L * 3_600_000L),
                    Listing("d", 10, NowMs - 2L * 86_400_000L),
                },
            };
            BazaarPresenter p = Open(g);
            string m = Txt(Well(p, 0), "Listed"), h = Txt(Well(p, 1), "Listed"), d = Txt(Well(p, 2), "Listed");
            StringAssert.Contains("m ago", m);
            StringAssert.Contains("h ago", h);
            StringAssert.Contains("d ago", d);
            Assert.AreNotEqual(m, h);
            Assert.AreNotEqual(h, d);

            // Pure formatter: older createdUtcMs never yields a smaller bucket.
            long Mins(long created) => (NowMs - created) / 60_000L;
            Assert.Greater(Mins(g.Listings[2].createdUtcMs), Mins(g.Listings[1].createdUtcMs));
            // MT-87: D441 reworded the line; the relationship is "no age shown, and it tells the player what to do", not the old text.
            string noAge = BazaarPresenter.FormatListedAge(0, NowMs);
            Assert.IsNotEmpty(noAge);
            StringAssert.DoesNotContain("unavailable", noAge.ToLowerInvariant());
            StringAssert.Contains("reconnect", noAge.ToLowerInvariant());

            // Display clock moves -> text moves; selection and Buy state do not.
            Button buy = p.CanvasObjectForTests.transform.Find("SelectedPanel/Btn_PrimaryAction").GetComponent<Button>();
            Well(p, 0).GetComponent<Button>().onClick.Invoke();
            bool buyBefore = buy.interactable;
            BazaarPresenter.DisplayClockMsForTests = () => NowMs + 10L * 86_400_000L;
            Well(p, 0).GetComponent<Button>().onClick.Invoke();
            StringAssert.Contains("d ago", p.DetailListedTextForTests);
            Assert.AreEqual(buyBefore, buy.interactable, "Age is formatting only; it must not gate Buy.");
            Assert.AreEqual("m", p.SelectedListingIdForTests);
        }
    }
}
