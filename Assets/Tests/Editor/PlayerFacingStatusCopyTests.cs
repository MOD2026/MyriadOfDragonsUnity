using System;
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
    /// <summary>Bazaar/Friends never draw raw exceptions, error codes, "null response", or placeholder ids.</summary>
    public class PlayerFacingStatusCopyTests
    {
        private GameObject _go;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDStatus_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            _go = new GameObject("StatusHarness");
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null) UnityEngine.Object.DestroyImmediate(_go);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static void AssertClean(GameObject canvas)
        {
            foreach (Text t in canvas.GetComponentsInChildren<Text>(true))
            {
                if (!t.enabled) continue;
                Assert.IsFalse(ServiceStatusCopy.LooksLikeDiagnostic(t.text), t.name + ": " + t.text);
                StringAssert.DoesNotContain("boom", t.text);
                StringAssert.DoesNotContain("listingId", t.text);
                StringAssert.DoesNotContain("[runtime]", t.text);
            }
        }

        private sealed class ThrowingBazaar : IBazaarGateway
        {
            public Task<BazaarWalletResult> GetWalletAsync(CancellationToken c) => throw new InvalidOperationException("boom");
            public Task<BazaarListingResult> ListItemAsync(string i, int a, CancellationToken c) => Task.FromResult<BazaarListingResult>(null);
            public Task<BazaarBuyResult> BuyItemAsync(string l, string k, CancellationToken c) => Task.FromResult(new BazaarBuyResult { errorCode = "INSTANCE_NOT_FOUND" });
            public Task<BazaarCancelResult> CancelListingAsync(string l, CancellationToken c) => Task.FromResult(new BazaarCancelResult { errorCode = "X_NOT_FOUND" });
            public Task<BazaarListingsQueryResult> QueryListingsAsync(int p, string t, CancellationToken c) => throw new InvalidOperationException("boom");
        }

        [Test]
        public async Task Bazaar_TabsAndFailures_ShowOnlyPlayerFacingCopy()
        {
            var b = _go.AddComponent<BazaarPresenter>();
            b.Initialize(null, new ThrowingBazaar());
            GameObject canvas = b.CanvasObjectForTests;
            AssertClean(canvas);
            foreach (string tab in new[] { "Tab_Sell", "Tab_Wallet" })
            {
                canvas.transform.Find("TabStrip/" + tab)?.GetComponent<Button>()?.onClick.Invoke();
                await Task.Yield();
                AssertClean(canvas);
            }
            await b.RefreshBrowseForTests();
            AssertClean(canvas);
            Assert.AreEqual(ServiceStatusCopy.Unavailable, b.StatusTextForTests);
            await b.RefreshWalletForTests();
            await b.ListDeferredInstanceForTests(100); // null response
            AssertClean(canvas);
            await b.BuySelectedForTests("L1");
            await b.CancelSelectedForTests("L1");
            AssertClean(canvas);
        }

        [Test]
        public void Diagnostics_AreDetected_AndPlayerCopyIsNot()
        {
            foreach (string bad in new[] { "Browse: null response.", "x errorCode=1", "[runtime]", "CLEAR (shell)", "placeholder instance 'a'", "collection-pending-instance" })
                Assert.IsTrue(ServiceStatusCopy.LooksLikeDiagnostic(bad), bad);
            Assert.IsFalse(ServiceStatusCopy.LooksLikeDiagnostic(ServiceStatusCopy.Unavailable));
            Assert.IsFalse(ServiceStatusCopy.LooksLikeDiagnostic("Bought for 100 credits"));
        }

        private sealed class ThrowingFriends : IFriendsGateway
        {
            public Task<FriendGatewayResult> AddFriendAsync(string t, CancellationToken c) => throw new InvalidOperationException("boom");
            public Task<FriendGatewayResult> AcceptFriendAsync(string t, CancellationToken c) => throw new InvalidOperationException("boom");
            public Task<FriendGatewayResult> DeclineFriendAsync(string t, CancellationToken c) => throw new InvalidOperationException("boom");
            public Task<FriendGatewayResult> RemoveFriendAsync(string t, CancellationToken c) => throw new InvalidOperationException("boom");
            public Task<ListFriendsGatewayResult> ListFriendsAsync(CancellationToken c) => Task.FromResult<ListFriendsGatewayResult>(null);
            public Task<GiftGatewayResult> SendDailyGiftAsync(string t, CancellationToken c) => throw new InvalidOperationException("boom");
        }

        [Test]
        public async Task Friends_Failures_ShowOnlyPlayerFacingCopy()
        {
            var f = _go.AddComponent<FriendsPresenter>();
            f.Initialize(null, new ThrowingFriends());
            await f.RefreshFriendsForTests();
            StringAssert.DoesNotContain("null response", f.StatusTextForTests);
            await f.AddFriendForTests("acct-1");
            StringAssert.DoesNotContain("boom", f.StatusTextForTests);
            AssertClean(f.CanvasObjectForTests);
        }

        [Test]
        public void EmpireExpedition_StageCard_HasNoShellTag()
        {
            var e = _go.AddComponent<EmpireExpeditionPresenter>();
            e.Initialize(null);
            foreach (Text t in e.CanvasObjectForTests.GetComponentsInChildren<Text>(true))
                StringAssert.DoesNotContain("(shell)", t.text);
            AssertClean(e.CanvasObjectForTests);
        }
    }
}
