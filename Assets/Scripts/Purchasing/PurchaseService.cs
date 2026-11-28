using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MyriadOfDragons.Account;

namespace MyriadOfDragons.Purchasing
{
    /// <summary>The client side of real-money purchases, in plain testable code. THE CLIENT NEVER GRANTS: the flow is store purchase -> ledger entry (AwaitingServer) -> server ValidateAndGrant -> only when the
    /// server accepts: confirm (consume / acknowledge) with the store and mark the ledger entry Granted. A refused or unreachable server leaves the store transaction unconfirmed (the store refunds an
    /// unacknowledged purchase after its own deadline) and, if only unreachable, the ledger entry is replayed at the next start (crash recovery) or restore. Checks before the store sheet opens: age
    /// (PurchaseGate) and the rolling ceiling (the server still decides).</summary>
    public sealed class PurchaseService
    {
        private readonly IStorePurchaseProvider _provider;
        private readonly IPurchaseServerGateway _gateway;
        private readonly PurchaseLedger _ledger;
        private readonly Func<PurchaseDecision> _age;
        private readonly Func<DateTime> _now;
        private readonly Action _onGranted;
        private bool _initialized;

        /// <summary>Raised for every finished attempt (a tap, a deferred purchase that completed later, a recovered entry). The Gems tab listens to this.</summary>
        public event Action<PurchaseOutcome, string> OutcomeChanged;

        public PurchaseService(IStorePurchaseProvider provider, IPurchaseServerGateway gateway, PurchaseLedger ledger, Func<PurchaseDecision> age, Action onGranted = null, Func<DateTime> now = null)
        {
            _provider = provider; _gateway = gateway; _ledger = ledger; _age = age; _onGranted = onGranted; _now = now ?? (() => DateTime.UtcNow);
        }

        public IReadOnlyList<StoreProduct> Products => _provider.Products;

        /// <summary>MT-85: false for a build with no store behind it (the disabled provider): the Restore button is not offered there.</summary>
        public bool StoreAvailable => !(_provider is DisabledStoreProvider);

        /// <summary>The store's localised price when it has one, else the catalog's dollar price (shown before the store answers).</summary>
        public string PriceFor(string productId)
        {
            foreach (StoreProduct p in _provider.Products) if (p.ProductId == productId && !string.IsNullOrEmpty(p.StorePrice)) return p.StorePrice;
            PurchaseCatalog.Entry e = PurchaseCatalog.Find(productId);
            return e != null ? e.DisplayPrice : string.Empty;
        }

        public async Task InitializeAsync()
        {
            if (_initialized) return;
            await _provider.InitializeAsync();
            _provider.DeferredPurchaseCompleted += OnDeferred;
            _initialized = true;
            await RecoverAsync();
        }

        /// <summary>Crash recovery: every receipt still awaiting the server is sent again. Safe to repeat (the request id makes the server replay idempotent).</summary>
        public async Task RecoverAsync()
        {
            foreach (LedgerEntry e in _ledger.Awaiting())
            {
                var tx = new StoreTransaction { productId = e.productId, transactionId = e.transactionId, receipt = e.receipt, store = e.store };
                PurchaseOutcome o = await ProcessAsync(tx, e.priceUsdCents);
                if (o == PurchaseOutcome.Success) MyriadOfDragons.Metagame.FunnelTelemetryServices.Record(MyriadOfDragons.Metagame.FunnelSteps.IapSuccess);      // MT-37 funnel: a recovered purchase finished
                Raise(o, e.productId);
            }
        }

        public async Task<PurchaseOutcome> BuyAsync(string productId)
        {
            MyriadOfDragons.Metagame.FunnelTelemetryServices.Record(MyriadOfDragons.Metagame.FunnelSteps.IapStart);      // MT-37 funnel
            PurchaseOutcome o = await BuyCoreAsync(productId);
            if (o == PurchaseOutcome.Success) MyriadOfDragons.Metagame.FunnelTelemetryServices.Record(MyriadOfDragons.Metagame.FunnelSteps.IapSuccess);
            else if (o == PurchaseOutcome.Failed) MyriadOfDragons.Metagame.FunnelTelemetryServices.Record(MyriadOfDragons.Metagame.FunnelSteps.IapFail, o.ToString());
            Raise(o, productId);
            return o;
        }

        private async Task<PurchaseOutcome> BuyCoreAsync(string productId)
        {
            PurchaseCatalog.Entry entry = PurchaseCatalog.Find(productId);
            if (entry == null) return PurchaseOutcome.Failed;
            PurchaseDecision decision = _age();
            if (decision == PurchaseDecision.AgeRequired) return PurchaseOutcome.AgeRequired;
            if (decision == PurchaseDecision.UnderAge) return PurchaseOutcome.UnderAge;
            if (entry.OncePerAccount && _ledger.HasGranted(productId)) return PurchaseOutcome.AlreadyOwned;
            if (productId == SubscriptionInfo.ProductId && GetSubscription().State == SubscriptionState.Active) return PurchaseOutcome.AlreadyOwned;      // a renewal comes from the store, not from buying again
            if (_ledger.SpentInWindow(_now(), PurchaseCatalog.CeilingWindowDays) + entry.PriceUsdCents > PurchaseCatalog.RollingCeilingUsdCents) return PurchaseOutcome.OverLimit;

            StorePurchaseResult r;
            try { r = await _provider.PurchaseAsync(productId); }
            catch (Exception) { return PurchaseOutcome.Failed; }

            switch (r.Status)
            {
                case StorePurchaseStatus.Cancelled: return PurchaseOutcome.Cancelled;
                case StorePurchaseStatus.AlreadyOwned: return PurchaseOutcome.AlreadyOwned;
                case StorePurchaseStatus.Pending: return PurchaseOutcome.Pending;      // the store holds the payment: the finished transaction arrives through DeferredPurchaseCompleted
                case StorePurchaseStatus.Purchased: return await ProcessAsync(r.Transaction, entry.PriceUsdCents);
                default: return PurchaseOutcome.Failed;
            }
        }

        private async void OnDeferred(StoreTransaction tx)
        {
            PurchaseCatalog.Entry entry = PurchaseCatalog.Find(tx != null ? tx.productId : null);
            PurchaseOutcome o = tx == null || entry == null ? PurchaseOutcome.Failed : await ProcessAsync(tx, entry.PriceUsdCents);
            Raise(o, tx != null ? tx.productId : null);
        }

        /// <summary>Restore: replays the store's earlier transactions through the same server check. Granted ones are skipped; the server replays an already-committed receipt without granting twice.</summary>
        public async Task<PurchaseOutcome> RestoreAsync()
        {
            IReadOnlyList<StoreTransaction> txs;
            try { txs = await _provider.RestoreAsync(); }
            catch (Exception) { Raise(PurchaseOutcome.Failed, null); return PurchaseOutcome.Failed; }
            PurchaseOutcome result = PurchaseOutcome.Success;
            foreach (StoreTransaction tx in txs ?? new List<StoreTransaction>())
            {
                PurchaseCatalog.Entry entry = PurchaseCatalog.Find(tx.productId);
                if (entry == null) continue;
                PurchaseOutcome o = await ProcessAsync(tx, entry.PriceUsdCents);
                if (o == PurchaseOutcome.Failed) result = PurchaseOutcome.Failed;
                else if (o == PurchaseOutcome.Refunded && result == PurchaseOutcome.Success) result = PurchaseOutcome.Refunded;
                else if (o == PurchaseOutcome.Pending && result == PurchaseOutcome.Success) result = PurchaseOutcome.Pending;
            }
            Raise(result, null);
            return result;
        }

        private async Task<PurchaseOutcome> ProcessAsync(StoreTransaction tx, int priceCents)
        {
            LedgerEntry existing = _ledger.FindByTransaction(tx.transactionId);
            if (existing != null && existing.State == LedgerState.Granted) return PurchaseOutcome.Success;      // duplicate receipt: already granted, never twice
            if (existing != null && existing.State == LedgerState.Rejected) return PurchaseOutcome.Failed;
            LedgerEntry entry = existing ?? _ledger.AddAwaiting(Guid.NewGuid().ToString("N"), tx, priceCents, _now());      // written BEFORE the server is asked

            PurchaseServerResult res;
            try { res = await _gateway.ValidateAndGrantAsync(entry.requestId, tx); }
            catch (Exception) { res = new PurchaseServerResult(); }

            if (res.Accepted)
            {
                _ledger.SetState(entry, LedgerState.Granted);
                try { await _provider.ConfirmAsync(tx); } catch (Exception) { /* the server already granted; the store will offer the transaction again and the server will replay it */ }
                _onGranted?.Invoke();
                return PurchaseOutcome.Success;
            }
            if (res.OverLimit) { _ledger.SetState(entry, LedgerState.Rejected); return PurchaseOutcome.OverLimit; }
            if (res.State == PurchaseServerState.Refunded || res.State == PurchaseServerState.Revoked)
            {
                _ledger.SetState(entry, LedgerState.Refunded);      // the store or the server took the purchase back: it no longer counts as owned or against the ceiling
                return PurchaseOutcome.Refunded;
            }
            if (res.State == PurchaseServerState.Invalid)
            {
                _ledger.SetState(entry, LedgerState.Rejected);      // not confirmed with the store: nothing is granted
                return PurchaseOutcome.Failed;
            }
            return PurchaseOutcome.Pending;      // Unavailable or Conflict: the entry stays AwaitingServer and is replayed
        }

        /// <summary>The monthly ledger from the device's receipts: Active while the newest granted receipt is under 30 days old (a renewal is a new receipt and restarts the count), Expired after, Refunded when the newest
        /// receipt was refunded or revoked, None when never bought.</summary>
        /// <summary>The store transaction id of the newest ledger entry for a product: the receipt reference shown on the Gems tab after a purchase.</summary>
        public string LastReceiptId(string productId) { LedgerEntry e = _ledger.Latest(productId); return e != null ? e.transactionId : null; }

        public SubscriptionInfo GetSubscription()
        {
            LedgerEntry e = _ledger.Latest(SubscriptionInfo.ProductId);
            if (e == null) return new SubscriptionInfo { State = SubscriptionState.None };
            if (e.State == LedgerState.Refunded) return new SubscriptionInfo { State = SubscriptionState.Refunded };
            if (e.State != LedgerState.Granted) return new SubscriptionInfo { State = SubscriptionState.None };
            int left = SubscriptionInfo.DurationDays - (int)Math.Floor((_now() - e.CreatedUtc).TotalDays);
            return left > 0 ? new SubscriptionInfo { State = SubscriptionState.Active, DaysLeft = left } : new SubscriptionInfo { State = SubscriptionState.Expired };
        }

        private void Raise(PurchaseOutcome o, string productId) => OutcomeChanged?.Invoke(o, productId);
    }
}
