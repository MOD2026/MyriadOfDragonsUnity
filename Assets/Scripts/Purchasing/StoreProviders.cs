using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.CloudCode;

namespace MyriadOfDragons.Purchasing
{
    public enum FakeStoreMode { Success, Cancel, Pending, Fail, AlreadyOwned }

    /// <summary>The review build's and the tests' store: instant, scriptable, no network and no SDK. NextMode applies to the next purchase only.</summary>
    public sealed class FakeStoreProvider : IStorePurchaseProvider
    {
        private readonly List<StoreProduct> _products = new List<StoreProduct>();
        private int _counter;
        public FakeStoreMode NextMode = FakeStoreMode.Success;
        public List<StoreTransaction> RestorableTransactions = new List<StoreTransaction>();
        public readonly List<StoreTransaction> Confirmed = new List<StoreTransaction>();
        public StoreTransaction HeldTransaction;
        public bool ThrowOnConfirm;

        public event Action<StoreTransaction> DeferredPurchaseCompleted;
        public IReadOnlyList<StoreProduct> Products => _products;

        public Task InitializeAsync()
        {
            _products.Clear();
            foreach (PurchaseCatalog.Entry e in PurchaseCatalog.Products) _products.Add(new StoreProduct { ProductId = e.ProductId, StorePrice = e.DisplayPrice });
            return Task.CompletedTask;
        }

        public StoreTransaction NewTransaction(string productId)
        {
            _counter++;
            return new StoreTransaction { productId = productId, transactionId = "fake-" + _counter, receipt = "fake-receipt-" + _counter, store = "fake" };
        }

        public Task<StorePurchaseResult> PurchaseAsync(string productId)
        {
            FakeStoreMode mode = NextMode; NextMode = FakeStoreMode.Success;
            switch (mode)
            {
                case FakeStoreMode.Cancel: return Task.FromResult(StorePurchaseResult.Of(StorePurchaseStatus.Cancelled));
                case FakeStoreMode.Fail: return Task.FromResult(StorePurchaseResult.Of(StorePurchaseStatus.Failed));
                case FakeStoreMode.AlreadyOwned: return Task.FromResult(StorePurchaseResult.Of(StorePurchaseStatus.AlreadyOwned));
                case FakeStoreMode.Pending: HeldTransaction = NewTransaction(productId); return Task.FromResult(StorePurchaseResult.Of(StorePurchaseStatus.Pending));
                default: return Task.FromResult(StorePurchaseResult.Of(StorePurchaseStatus.Purchased, NewTransaction(productId)));
            }
        }

        /// <summary>Tests and the review build: the held payment is approved, as if the parent approved it.</summary>
        public void CompleteHeld()
        {
            StoreTransaction t = HeldTransaction; HeldTransaction = null;
            if (t != null) DeferredPurchaseCompleted?.Invoke(t);
        }

        public Task<IReadOnlyList<StoreTransaction>> RestoreAsync() => Task.FromResult<IReadOnlyList<StoreTransaction>>(new List<StoreTransaction>(RestorableTransactions));

        public Task ConfirmAsync(StoreTransaction t)
        {
            if (ThrowOnConfirm) throw new InvalidOperationException("confirm failed");
            Confirmed.Add(t);
            return Task.CompletedTask;
        }
    }

    /// <summary>A real build without the store package: nothing can be bought and nothing is claimed.</summary>
    public sealed class DisabledStoreProvider : IStorePurchaseProvider
    {
        public event Action<StoreTransaction> DeferredPurchaseCompleted { add { } remove { } }
        public IReadOnlyList<StoreProduct> Products => new List<StoreProduct>();
        public Task InitializeAsync() => Task.CompletedTask;
        public Task<StorePurchaseResult> PurchaseAsync(string productId) => Task.FromResult(StorePurchaseResult.Of(StorePurchaseStatus.Failed));
        public Task<IReadOnlyList<StoreTransaction>> RestoreAsync() => Task.FromResult<IReadOnlyList<StoreTransaction>>(new List<StoreTransaction>());
        public Task ConfirmAsync(StoreTransaction t) => Task.CompletedTask;
    }

    /// <summary>A scripted server for tests and the review build. The review build's instance accepts everything and may grant locally through onAccept (the only place the client ever adds Gems, and only in the review build).</summary>
    public sealed class FakePurchaseServerGateway : IPurchaseServerGateway
    {
        public Func<StoreTransaction, PurchaseServerResult> Rule = t => new PurchaseServerResult { State = PurchaseServerState.Validated, GrantApplied = true };
        public readonly List<string> Seen = new List<string>();
        private readonly HashSet<string> _committed = new HashSet<string>();
        private readonly Action<StoreTransaction> _onAccept;

        public FakePurchaseServerGateway(Action<StoreTransaction> onAccept = null) { _onAccept = onAccept; }

        public Task<PurchaseServerResult> ValidateAndGrantAsync(string requestId, StoreTransaction t)
        {
            Seen.Add(t.transactionId);
            PurchaseServerResult r = Rule(t);
            if (r.Accepted)
            {
                if (!_committed.Add(t.transactionId)) return Task.FromResult(new PurchaseServerResult { State = PurchaseServerState.AlreadyCommitted });      // replay: no second grant
                _onAccept?.Invoke(t);
            }
            return Task.FromResult(r);
        }
    }

    /// <summary>The Realm service's IAP redemption through Cloud Code (docs/REALM_CLIENT_ROUTES.md, BE-70): module Realm, function IapRedeem, body { receiptToken, purchaseToken, productId, orderId, packageName, requestId }, reply { code, receiptId, paidBalance, replayed, detail }.
    /// The client maps code == "Success" (replayed = the server had already committed this request) and keeps receiptId and paidBalance; there is no granted or gemsGranted field. FAILS CLOSED: any problem is Unavailable, so the receipt stays in the ledger and is retried.</summary>
    public sealed class UnityPurchaseServerGateway : IPurchaseServerGateway
    {
        /// <summary>The Cloud Code module and function. BE-70 lists IapRedeem and IapRefundNotice in module Realm; the function names are PENDING until BE-73 registers them (see <see cref="NamesPending"/>): conform these constants if BE-73 changes them.</summary>
        public const string Module = "Realm", Function = "IapRedeem", RefundFunction = "IapRefundNotice";

        /// <summary>The Realm module registers IapRedeem and IapRefundNotice; the client keeps the feature separately gated by the Wallet release flag.</summary>
        public const bool NamesPending = false;

        [Serializable]
        private sealed class Reply { public string code; public string receiptId; public long paidBalance; public bool replayed; public string detail; }

        public async Task<PurchaseServerResult> ValidateAndGrantAsync(string requestId, StoreTransaction t)
        {
            try
            {
                if (!MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Wallet)) return new PurchaseServerResult();
                var request = new Dictionary<string, object>
                {
                    { "receiptToken", GooglePlayReceipt.TokenForServer(t.receipt) }, { "purchaseToken", GooglePlayReceipt.TokenForServer(t.receipt) }, { "productId", t.productId }, { "orderId", t.transactionId }, { "packageName", UnityEngine.Application.identifier }, { "requestId", requestId },
                };
                Reply r = await MyriadOfDragons.Realm.RealmCloudCode.CallRawAsync<Reply>(Function, request);      // gated by the Realm module flag; null = the call did not complete
                if (r == null) return new PurchaseServerResult();
                return MapReply(r.code, r.receiptId, r.paidBalance, r.replayed);
            }
            catch (Exception) { return new PurchaseServerResult(); }
        }

        /// <summary>Maps the Realm IAP reply. Success = Validated, or AlreadyCommitted when replayed; "Conflict" = Conflict (stays awaiting); the refund family = Refunded/Revoked; an invalid receipt = Invalid; PURCHASE_LIMIT_REACHED keeps its code so the ceiling shows; anything else is Unavailable (retry).</summary>
        public static PurchaseServerResult MapReply(string code, string receiptId, long paidBalance, bool replayed)
        {
            string c = (code ?? string.Empty).Replace("_", string.Empty);
            PurchaseServerState state;
            if (string.Equals(c, "Success", StringComparison.OrdinalIgnoreCase)) state = replayed ? PurchaseServerState.AlreadyCommitted : PurchaseServerState.Validated;
            else if (string.Equals(c, "Conflict", StringComparison.OrdinalIgnoreCase)) state = PurchaseServerState.Conflict;
            else if (string.Equals(c, "Refunded", StringComparison.OrdinalIgnoreCase)) state = PurchaseServerState.Refunded;
            else if (string.Equals(c, "Revoked", StringComparison.OrdinalIgnoreCase)) state = PurchaseServerState.Revoked;
            else if (string.Equals(c, "Invalid", StringComparison.OrdinalIgnoreCase) || string.Equals(c, "InvalidReceipt", StringComparison.OrdinalIgnoreCase)) state = PurchaseServerState.Invalid;
            else state = PurchaseServerState.Unavailable;
            bool ok = state == PurchaseServerState.Validated || state == PurchaseServerState.AlreadyCommitted;
            return new PurchaseServerResult { State = state, ErrorCode = ok ? null : code, GrantApplied = ok, ReceiptId = receiptId, PaidBalance = paidBalance, Replayed = replayed };
        }

        /// <summary>The server state names (IapAuthorityState) to the client enum; anything unknown is Unavailable (retry).</summary>
        public static PurchaseServerState Parse(string state)
        {
            return Enum.TryParse(state, true, out PurchaseServerState s) ? s : PurchaseServerState.Unavailable;
        }
    }
}
