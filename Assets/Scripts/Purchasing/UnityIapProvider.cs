#if MOD_STORE_IAP
// FR: this file compiles ONLY after the Unity IAP package is added and MOD_STORE_IAP is defined (docs/IAP_CLIENT_PLAN_2026-10-18.md). It wraps Unity IAP v5 (UnityIAPServices.StoreController).
// The v5 member names below were written from memory of the 5.0 API and were NEVER COMPILED against the package: FR adjusts them to the installed version. The rest of the purchase code does not depend on them.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine.Purchasing;

namespace MyriadOfDragons.Purchasing
{
    public sealed class UnityIapProvider : IStorePurchaseProvider
    {
        private StoreController _store;
        private readonly List<StoreProduct> _products = new List<StoreProduct>();
        private readonly Dictionary<string, PendingOrder> _pending = new Dictionary<string, PendingOrder>();
        private TaskCompletionSource<StorePurchaseResult> _purchase;
        private string _purchaseProductId;

        public event Action<StoreTransaction> DeferredPurchaseCompleted;
        public IReadOnlyList<StoreProduct> Products => _products;

        public async Task InitializeAsync()
        {
            _store = UnityIAPServices.StoreController();
            _store.OnPurchasePending += OnPending;
            _store.OnPurchaseFailed += OnFailed;
            _store.OnPurchaseDeferred += o => _purchase?.TrySetResult(StorePurchaseResult.Of(StorePurchaseStatus.Pending));
            _store.OnProductsFetched += fetched =>
            {
                _products.Clear();
                foreach (Product p in fetched) _products.Add(new StoreProduct { ProductId = p.definition.id, StorePrice = p.metadata.localizedPriceString });
            };
            await _store.Connect();
            var defs = new List<ProductDefinition>();
            foreach (PurchaseCatalog.Entry e in PurchaseCatalog.Products) defs.Add(new ProductDefinition(e.ProductId, e.ProductId == "monthly_gem_ledger" ? ProductType.Subscription : e.OncePerAccount ? ProductType.NonConsumable : ProductType.Consumable));
            _store.FetchProducts(defs);
        }

        private static StoreTransaction ToTransaction(PendingOrder o, string productId)
            => new StoreTransaction { productId = productId, transactionId = o.Info.TransactionID, receipt = GooglePlayReceipt.TokenForServer(o.Info.Receipt), store = "GooglePlay" };      // MT-85: the server verifies the Play purchase TOKEN, not Unity's wrapper

        private void OnPending(PendingOrder order)
        {
            string productId = order.CartOrdered.Items()[0].Product.definition.id;
            StoreTransaction t = ToTransaction(order, productId);
            _pending[t.transactionId] = order;
            if (_purchase != null && _purchaseProductId == productId) _purchase.TrySetResult(StorePurchaseResult.Of(StorePurchaseStatus.Purchased, t));
            else DeferredPurchaseCompleted?.Invoke(t);      // a deferred, restored or interrupted purchase: the service sends it to the server
        }

        private void OnFailed(FailedOrder order)
        {
            StorePurchaseStatus s = order.FailureReason == PurchaseFailureReason.UserCancelled ? StorePurchaseStatus.Cancelled
                : order.FailureReason == PurchaseFailureReason.DuplicateTransaction ? StorePurchaseStatus.AlreadyOwned : StorePurchaseStatus.Failed;
            _purchase?.TrySetResult(StorePurchaseResult.Of(s));
        }

        public Task<StorePurchaseResult> PurchaseAsync(string productId)
        {
            _purchase = new TaskCompletionSource<StorePurchaseResult>(); _purchaseProductId = productId;
            _store.PurchaseProduct(productId);
            return _purchase.Task;
        }

        public Task<IReadOnlyList<StoreTransaction>> RestoreAsync()
        {
            var done = new TaskCompletionSource<IReadOnlyList<StoreTransaction>>();
            _store.RestoreTransactions((ok, error) => done.TrySetResult(new List<StoreTransaction>()));      // restored orders arrive through OnPending and are handled as deferred completions
            return done.Task;
        }

        public Task ConfirmAsync(StoreTransaction t)
        {
            if (_pending.TryGetValue(t.transactionId, out PendingOrder order)) { _store.ConfirmPurchase(order); _pending.Remove(t.transactionId); }
            return Task.CompletedTask;
        }
    }
}
#endif
