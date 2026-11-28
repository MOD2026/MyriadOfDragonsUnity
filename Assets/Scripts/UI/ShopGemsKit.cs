using System;
using System.Collections.Generic;

namespace MyriadOfDragons.UI
{
    /// <summary>Public-beta Gems offers and purchase-state copy. CR owns ShopPresenter wiring;
    /// this kit deliberately has no Unity IAP dependency and is demo-data only.</summary>
    public static class ShopGemsKit
    {
        public const decimal RollingThirtyDayCeilingUsd = 49.99m;
        public const int MonthlyLedgerDays = 30;
        public const int MonthlyLedgerGemsPerDay = 50;

        public interface IPriceProvider
        {
            string StorePrice(string productId, string fallbackUsd);
        }

        public sealed class DefaultPriceProvider : IPriceProvider
        {
            public string StorePrice(string productId, string fallbackUsd) => fallbackUsd;
        }

        public sealed class Offer
        {
            public string ProductId;
            public string PriceUsd;
            public string Price(IPriceProvider provider) => (provider ?? new DefaultPriceProvider()).StorePrice(ProductId, PriceUsd);
        }

        public static readonly IReadOnlyList<Offer> GemPacks = new[]
        {
            new Offer { ProductId = "gems_150", PriceUsd = "$0.99", },
            new Offer { ProductId = "gems_750", PriceUsd = "$4.99", },
            new Offer { ProductId = "gems_1500", PriceUsd = "$9.99", },
            new Offer { ProductId = "gems_3000", PriceUsd = "$19.99", },
            new Offer { ProductId = "gems_7500", PriceUsd = "$49.99", },
        };

        public static string MonthlyLedgerCopy(int daysLeft) =>
            StringTable.F("shopgemskit.9_99_50_gems_a_day_30_days", "$9.99  •  50 Gems a day  •  30 days  •  {0} days left", Math.Max(0, daysLeft));

        public static string FirstMusterBundleCopy => StringTable.T("shopgemskit.9_99_1_scout_cache_670_gems_1_energy", "$9.99  •  1 Scout Cache  •  670 Gems  •  1 Energy Potion");
        public static string SpendCeilingCopy => StringTable.T("shopgemskit.49_99_maximum_spend_in_any_rolling_3", "$49.99 maximum spend in any rolling 30-day period");
        public static string RestorePurchasesCopy => StringTable.T("shopgemskit.restore_purchases", "RESTORE PURCHASES");
        public static string OddsDisclosureCopy => StringTable.T("shopgemskit.rarity_bands_exact_odds_pity_counter", "Rarity bands • exact odds • pity counter • duplicate conversion");

        public enum PurchaseState { Idle, Pending, Success, Failed, AlreadyOwned, SpendLimitReached, Refunded, BalanceAttention }

        public static string StateCopy(PurchaseState state) => state switch
        {
            PurchaseState.Pending => StringTable.T("shopgemskit.purchase_pending_we_will_add_gems_af", "Purchase pending. We will add Gems after the store confirms it."),
            PurchaseState.Success => StringTable.T("shopgemskit.purchase_complete_gems_added", "Purchase complete. Gems added."),
            PurchaseState.Failed => StringTable.T("shopgemskit.purchase_failed_retry", "Purchase did not complete. Nothing was charged. Tap BUY to try again."),      // MT-86: a failure says what happened and what to do
            PurchaseState.AlreadyOwned => StringTable.T("shopgemskit.this_offer_is_already_owned", "This offer is already owned."),
            PurchaseState.Refunded => StringTable.T("shopgemspresenter.this_purchase_was_refunded", "This purchase was refunded."),
            PurchaseState.BalanceAttention => MyriadOfDragons.Purchasing.GemsCopy.NeedsAttention,
            PurchaseState.SpendLimitReached => StringTable.T("shopgemskit.this_purchase_would_exceed_the_month", "This purchase would exceed the monthly spending limit."),
            _ => string.Empty,
        };

        public static bool ShowFirstMusterBundle(bool alreadyOwned) => !alreadyOwned;
    }
}
