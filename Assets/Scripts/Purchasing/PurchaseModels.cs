using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace MyriadOfDragons.Purchasing
{
    /// <summary>The approved public-beta catalog mirrored for the CLIENT (docs/IAP_PLAN_2026-10-18.md, CloudCode/MonetizationContracts ApprovedIapCatalog). The server is authoritative: this mirror is used only to
    /// show prices before the store answers and for the local ceiling pre-check. A test compares the ids and prices with the server catalog by eye, not by code (the server project is not referenced).</summary>
    public static class PurchaseCatalog
    {
        public const int RollingCeilingUsdCents = 4999;
        public const int CeilingWindowDays = 30;

        public sealed class Entry
        {
            public string ProductId;
            public int PriceUsdCents;
            public int GemGrant;
            public bool OncePerAccount;
            public string DisplayPrice => "$" + (PriceUsdCents / 100) + "." + (PriceUsdCents % 100).ToString("00");
        }

        public static readonly IReadOnlyList<Entry> Products = new[]
        {
            new Entry { ProductId = "gems_150", GemGrant = 150, PriceUsdCents = 99 },
            new Entry { ProductId = "gems_750", GemGrant = 750, PriceUsdCents = 499 },
            new Entry { ProductId = "gems_1500", GemGrant = 1500, PriceUsdCents = 999 },
            new Entry { ProductId = "gems_3000", GemGrant = 3000, PriceUsdCents = 1999 },
            new Entry { ProductId = "gems_7500", GemGrant = 7500, PriceUsdCents = 4999 },
            new Entry { ProductId = "monthly_gem_ledger", PriceUsdCents = 999 },
            new Entry { ProductId = "first_muster_bundle", GemGrant = 670, PriceUsdCents = 999, OncePerAccount = true },
        };

        public static Entry Find(string productId)
        {
            foreach (Entry e in Products) if (e.ProductId == productId) return e;
            return null;
        }
    }

    /// <summary>A product as the store reports it (the localised price string comes from the store, never from the client).</summary>
    public sealed class StoreProduct
    {
        public string ProductId;
        public string StorePrice;
    }

    /// <summary>A completed store transaction: what the server needs to validate it.</summary>
    [Serializable]
    public sealed class StoreTransaction
    {
        public string productId;
        public string transactionId;
        public string receipt;
        public string store;
    }

    public enum StorePurchaseStatus { Purchased, Cancelled, Pending, Failed, AlreadyOwned }

    public sealed class StorePurchaseResult
    {
        public StorePurchaseStatus Status;
        public StoreTransaction Transaction;
        public static StorePurchaseResult Of(StorePurchaseStatus s, StoreTransaction t = null) => new StorePurchaseResult { Status = s, Transaction = t };
    }

    /// <summary>The store behind the purchase service. Real: Unity IAP v5 (UnityIapProvider, MOD_STORE_IAP). Review build and tests: FakeStoreProvider.</summary>
    public interface IStorePurchaseProvider
    {
        Task InitializeAsync();
        IReadOnlyList<StoreProduct> Products { get; }
        /// <summary>Opens the store sheet. Pending = the store holds the payment (for example parental approval); the completed transaction arrives later through <see cref="DeferredPurchaseCompleted"/>.</summary>
        Task<StorePurchaseResult> PurchaseAsync(string productId);
        /// <summary>The player's earlier transactions that the store can replay (restore purchases).</summary>
        Task<IReadOnlyList<StoreTransaction>> RestoreAsync();
        /// <summary>Tells the store the server has granted this transaction: consumes / acknowledges it. Never called before the server confirms.</summary>
        Task ConfirmAsync(StoreTransaction transaction);
        event Action<StoreTransaction> DeferredPurchaseCompleted;
    }

    public enum PurchaseServerState { Unavailable, Invalid, Conflict, Validated, AlreadyCommitted, Refunded, Revoked }

    /// <summary>The server's answer to a receipt (CloudCode IapValidationResult). ErrorCode PURCHASE_LIMIT_REACHED = over the rolling ceiling.</summary>
    public sealed class PurchaseServerResult
    {
        public PurchaseServerState State = PurchaseServerState.Unavailable;
        public string ErrorCode;
        public bool GrantApplied;
        public string ReceiptId;      // the server's receipt for this redemption (BE-70)
        public long PaidBalance;      // the paid Gems balance after the redemption
        public bool Replayed;      // the server had already committed this request id
        public const string LimitReachedCode = "PURCHASE_LIMIT_REACHED";
        public bool Accepted => State == PurchaseServerState.Validated || State == PurchaseServerState.AlreadyCommitted;
        public bool OverLimit => string.Equals(ErrorCode, LimitReachedCode, StringComparison.Ordinal);
    }

    public interface IPurchaseServerGateway
    {
        /// <summary>The server validates the receipt with the store and grants. The request id makes a retry idempotent.</summary>
        Task<PurchaseServerResult> ValidateAndGrantAsync(string requestId, StoreTransaction transaction);
    }

    /// <summary>What the player is told. Maps one to one onto the Gems tab states.</summary>
    public enum PurchaseOutcome { Success, Cancelled, Pending, Failed, AlreadyOwned, OverLimit, AgeRequired, UnderAge, Offline, Refunded }

    /// <summary>The monthly Gem ledger as the device knows it from its own receipts. The server is authoritative for expiry and refunds (NOT VERIFIED against it); this only drives what the Gems tab shows.</summary>
    public enum SubscriptionState { None, Active, Expired, Refunded }

    public struct SubscriptionInfo
    {
        public SubscriptionState State;
        public int DaysLeft;
        public const string ProductId = "monthly_gem_ledger";
        public const int DurationDays = 30;
    }
}
