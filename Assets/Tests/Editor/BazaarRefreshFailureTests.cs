using System.Collections.Generic;
using System.IO;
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
    /// <summary>A BUY/LIST/CANCEL that succeeds but whose follow-up refresh fails must not present stale listings as current.</summary>
    public class BazaarRefreshFailureTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDBazaarRefreshFail_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private sealed class Gateway : IBazaarGateway
        {
            public int QueryCalls;
            public bool FailQueriesAfterFirst = true;
            public bool FailWallet;

            public Task<BazaarWalletResult> GetWalletAsync(CancellationToken ct) =>
                Task.FromResult(FailWallet ? new BazaarWalletResult { errorCode = "X" } : new BazaarWalletResult { balanceCredits = 500 });

            public Task<BazaarListingResult> ListItemAsync(string i, int a, CancellationToken ct) =>
                Task.FromResult(new BazaarListingResult { success = true, listingId = "L" });

            public Task<BazaarBuyResult> BuyItemAsync(string l, string k, CancellationToken ct) =>
                Task.FromResult(new BazaarBuyResult { success = true, listingId = l, pricePaidCredits = 40 });

            public Task<BazaarCancelResult> CancelListingAsync(string l, CancellationToken ct) =>
                Task.FromResult(new BazaarCancelResult { success = true });

            public Task<BazaarListingsQueryResult> QueryListingsAsync(int p, string t, CancellationToken ct)
            {
                QueryCalls++;
                if (FailQueriesAfterFirst && QueryCalls > 1)
                    return Task.FromResult(new BazaarListingsQueryResult { success = false, errorCode = "DOWN" });
                return Task.FromResult(new BazaarListingsQueryResult
                {
                    success = true,
                    listings = new List<BazaarListingSummaryDto>
                    {
                        new BazaarListingSummaryDto { listingId = "a", instanceId = "inst-1", sellerId = "s1", askCredits = 40, createdUtcMs = 1 },
                        new BazaarListingSummaryDto { listingId = "b", instanceId = "inst-2", sellerId = "s2", askCredits = 80, createdUtcMs = 1 },
                    },
                });
            }
        }

        private BazaarPresenter Open(Gateway g)
        {
            var go = new GameObject("BazaarRefreshFailHost");
            _spawned.Add(go);
            var p = go.AddComponent<BazaarPresenter>();
            p.Initialize(null, g);
            return p;
        }

        [Test]
        public async Task BuySucceeds_ButRefreshFails_MarksListingsOutdated_ClearsSelection_KeepsResult_AndBrowseRetries()
        {
            var g = new Gateway();
            BazaarPresenter p = Open(g);
            Transform canvas = p.CanvasObjectForTests.transform;
            Assert.AreEqual(2, p.BrowseListingCountForTests, "Setup: first browse loads two listings.");

            canvas.Find("ListingGrid/ListingWell_0").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual("a", p.SelectedListingIdForTests);

            BazaarBuyResult buy = await p.BuySelectedForTests();
            Assert.IsTrue(buy.success, "The transaction itself succeeded.");

            Assert.IsTrue(p.ListingsStaleForTests, "The follow-up refresh failed: the grid must be marked outdated.");
            Assert.AreEqual(string.Empty, p.SelectedListingIdForTests, "The old selection cannot be repeated.");
            Assert.AreEqual(0, p.BrowseListingCountForTests, "Stale listings are dropped, not shown as current.");
            Assert.AreEqual("Outdated", canvas.Find("ListingGrid/ListingWell_0/Placeholder").GetComponent<Text>().text);
            StringAssert.Contains("Bought for 40", p.StatusTextForTests, "The confirmed result is preserved.");
            Assert.AreEqual("Purchase complete", p.DetailTitleTextForTests);
            StringAssert.Contains("BROWSE", p.DetailListedTextForTests, "The detail region names the retry path.");
            StringAssert.Contains("outdated", p.HintTextForTests);

            BazaarBuyResult again = await p.BuySelectedForTests();
            Assert.AreEqual("INVALID_REQUEST", again.errorCode, "A second BUY on the cleared selection is refused.");

            g.FailQueriesAfterFirst = false;
            canvas.Find("TabStrip/Tab_Browse").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(p.ListingsStaleForTests, "The existing Browse refresh clears the outdated state.");
            Assert.AreEqual(2, p.BrowseListingCountForTests);
        }

        [Test]
        public async Task WalletRefreshFails_ClearsTheOldBalance_AndSaysSo()
        {
            var g = new Gateway { FailQueriesAfterFirst = false };
            BazaarPresenter p = Open(g);
            p.CanvasObjectForTests.transform.Find("ListingGrid/ListingWell_0").GetComponent<Button>().onClick.Invoke();
            g.FailWallet = true;
            await p.BuySelectedForTests();
            Assert.IsFalse(p.ListingsStaleForTests, "Listings did refresh.");
            StringAssert.Contains("Wallet", p.DetailListedTextForTests);
            StringAssert.DoesNotContain("Wallet:", p.HintTextForTests, "No stale balance is shown as current.");
        }
    }
}
