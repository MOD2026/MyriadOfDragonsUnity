using System;
using System.Threading.Tasks;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Purchasing
{
    /// <summary>The composition root: which store and server the running build uses. The review build uses the fake store and a fake server that also adds the Gems locally (the only place the client ever grants);
    /// a real build with MOD_STORE_IAP uses Unity IAP and the Cloud Code server; a real build without the package gets a disabled store (nothing can be bought, nothing is claimed).</summary>
    public static class PurchaseServices
    {
        private static PurchaseService _current;
        private static Task _init;

        /// <summary>Raised after a purchase was granted (the server confirmed): screens that show the wallet refresh themselves.</summary>
        public static event Action WalletMayHaveChanged;

        public static PurchaseService Current
        {
            get
            {
                if (_current == null)
                {
                    _current = Create();
                    _init = _current.InitializeAsync();
                }
                return _current;
            }
        }

        public static void SetForTests(PurchaseService service) { _current = service; _init = Task.CompletedTask; }

        /// <summary>MT-85: purchases left unfinished by the last run (paid but not yet confirmed by the server, or approved by a parent later) are resumed when the game starts, not only when the Gems tab is opened. Nothing happens unless the wallet module is on.</summary>
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartAtLaunch()
        {
            if (!UnityEngine.Application.isPlaying) return;
            if (!MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Wallet)) return;
            PurchaseService unused = Current;      // creating it initialises the store and replays every entry still awaiting the server
        }

        /// <summary>True when a restore can be offered: the wallet module is on and a store is behind the service.</summary>
        public static bool StoreAvailable => MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Wallet) && Current.StoreAvailable;

        private static PurchaseService Create()
        {
            IStorePurchaseProvider store;
            IPurchaseServerGateway server;
            if (MyriadOfDragons.Metagame.ReviewBuild.IsOn)
            {
                store = new FakeStoreProvider();
                server = new FakePurchaseServerGateway(GrantForReviewBuild);
            }
            else
            {
#if MOD_STORE_IAP
                store = new UnityIapProvider();
#else
                store = new DisabledStoreProvider();
#endif
                server = new UnityPurchaseServerGateway();
            }
            return new PurchaseService(store, server, new PurchaseLedger(), () => AgeGate.PurchaseDecisionNow(), async () => { await WalletRefresh.RefreshAsync(); WalletMayHaveChanged?.Invoke(); });
        }

        private static void GrantForReviewBuild(StoreTransaction t)
        {
            PurchaseCatalog.Entry e = PurchaseCatalog.Find(t.productId);
            if (e == null || e.GemGrant <= 0) return;
            MyriadOfDragons.Save.PlayerProfile p = MyriadOfDragons.Data.SaveManager.SaveData;
            if (p == null) return;
            p.AddGems(e.GemGrant);
            MyriadOfDragons.Save.SaveSystem.Save(p);
        }
    }

    /// <summary>The Gems tab's price source: the store's localised price when the store has answered, else the catalog's dollar price.</summary>
    public sealed class StorePriceProvider : ShopGemsKit.IPriceProvider
    {
        private readonly PurchaseService _service;
        public StorePriceProvider(PurchaseService service) { _service = service; }
        public string StorePrice(string productId, string fallbackUsd)
        {
            string p = _service != null ? _service.PriceFor(productId) : null;
            return string.IsNullOrEmpty(p) ? fallbackUsd : p;
        }
    }
}
