using System;
using System.Threading.Tasks;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.Purchasing
{
    public enum SpendOutcome { Success, NotEnough, DebtOutstanding, Offline, Unavailable, Invalid }

    /// <summary>Neutral wording for a failed Gems spend (no server codes, no amounts of debt).</summary>
    public static class GemsCopy
    {
        public const string NotEnough = "Not enough Gems";
        public const string NeedsAttention = "Account balance needs attention";
        public const string TryLater = "We couldn't process this right now. Please try again later.";

        public static string For(SpendOutcome o)
        {
            switch (o)
            {
                case SpendOutcome.NotEnough: return NotEnough;
                case SpendOutcome.DebtOutstanding: return NeedsAttention;
                case SpendOutcome.Offline: case SpendOutcome.Unavailable: case SpendOutcome.Invalid: return TryLater;
                default: return string.Empty;
            }
        }
    }

    /// <summary>The two-bucket Gems wallet. FREE Gems (campaign, quests, daily login) stay in the profile; PAID Gems (real-money purchases) live on the server and are cached here only for display. The shown balance is the sum.
    /// A spend takes free Gems first and sends the remainder to the server (<see cref="IWalletSpendGateway"/>); the local deduction is committed only after the server accepted the paid part. All rules are plain code.</summary>
    public sealed class GemsWallet
    {
        private readonly Func<int> _getFree;
        private readonly Action<int> _setFree;
        private readonly IWalletBalanceSync _sync;
        private readonly IWalletSpendGateway _spend;
        private readonly IWalletLocalStore _store;

        /// <summary>Raised after the displayed balance may have changed (a refresh, a spend).</summary>
        public event Action Changed;

        public GemsWallet(Func<int> getFreeGems, Action<int> setFreeGems, IWalletBalanceSync sync, IWalletSpendGateway spend, IWalletLocalStore store)
        {
            _getFree = getFreeGems; _setFree = setFreeGems; _sync = sync; _spend = spend; _store = store;
        }

        public long Paid => _store.Load().paid;
        public long Debt => _store.Load().debt;
        public int Free => _getFree();

        /// <summary>Free + paid, for the wallet pill and the Shop header.</summary>
        public int Displayed
        {
            get { long sum = (long)_getFree() + _store.Load().paid; return sum > int.MaxValue ? int.MaxValue : (int)Math.Max(0, sum); }
        }

        /// <summary>While the paid wallet is in debt (a refund took back more than was left) every purchase is blocked until it is cleared.</summary>
        public bool PurchasesBlocked => _store.Load().debt > 0;

        /// <summary>Reads the server balance into the cache. Offline or unavailable changes nothing. True when a fresh value was taken.</summary>
        public async Task<bool> RefreshAsync()
        {
            WalletBalance b;
            try { b = await _sync.FetchAsync(); } catch (Exception) { return false; }
            if (b == null || b.Status != WalletStatus.Ok || b.PaidBalance < 0 || b.Debt < 0) return false;
            WalletLocalState st = _store.Load();
            st.paid = b.PaidBalance; st.debt = b.Debt; _store.Save(st);
            Changed?.Invoke();
            return true;
        }

        public static string NewRequestId() => Guid.NewGuid().ToString("N");

        /// <summary>The request id of an unfinished spend for the same reason (a retry of the same purchase), or null. Reusing it makes the retry replay instead of charging again.</summary>
        public string PendingRequestFor(string reason)
        {
            PendingSpend p = _store.Load().pending.Find(x => x.reason == reason);
            return p != null ? p.requestId : null;
        }

        /// <summary>Pure: how an amount splits, free Gems first.</summary>
        public static void Split(int amount, int free, out int fromFree, out int fromPaid)
        {
            fromFree = Math.Min(Math.Max(0, free), amount);
            fromPaid = amount - fromFree;
        }

        /// <summary>Spends <paramref name="amount"/> Gems. The same <paramref name="requestId"/> on a retry replays safely: the split decided the first time is reused, the server never debits twice, and the free deduction
        /// is applied once. Not enough, debt or no connection: nothing changes.</summary>
        public async Task<SpendOutcome> SpendGemsAsync(int amount, string reason, string requestId, bool deferCompletion = false)
        {
            SpendOutcome outcome = await SpendGemsCoreAsync(amount, reason, requestId, deferCompletion);
            if (outcome == SpendOutcome.Success)      // MT-37 funnel: only the kind word of the reason ("pack", "stamina"), never an id or an amount
            {
                int colon = reason == null ? -1 : reason.IndexOf(':');
                MyriadOfDragons.Metagame.FunnelTelemetryServices.Record(MyriadOfDragons.Metagame.FunnelSteps.GemSpend, string.IsNullOrEmpty(reason) ? "other" : colon > 0 ? reason.Substring(0, colon) : reason);
            }
            return outcome;
        }

        private async Task<SpendOutcome> SpendGemsCoreAsync(int amount, string reason, string requestId, bool deferCompletion)
        {
            if (amount <= 0 || string.IsNullOrEmpty(requestId)) return SpendOutcome.Invalid;
            WalletLocalState st = _store.Load();
            PendingSpend p = st.pending.Find(x => x.requestId == requestId);
            if (p == null)
            {
                if (st.debt > 0) return SpendOutcome.DebtOutstanding;
                int free = _getFree();
                Split(amount, free, out int fromFree, out int fromPaid);
                if (fromPaid == 0)
                {
                    _setFree(free - amount);      // free Gems cover it: nothing leaves the device
                    Changed?.Invoke();
                    return SpendOutcome.Success;
                }
                string kind = null, sku = null;
                int colon = reason == null ? -1 : reason.IndexOf(':');
                if (colon > 0) { kind = reason.Substring(0, colon); sku = reason.Substring(colon + 1); }
                p = new PendingSpend { requestId = requestId, reason = reason, amount = amount, fromFree = fromFree, fromPaid = fromPaid, freeBefore = free, kind = kind, skuId = sku, createdUtcTicks = DateTime.UtcNow.Ticks };
                st.pending.Add(p); _store.Save(st);      // written BEFORE the server call, so a crash replays this exact split
            }

            if (!p.serverAccepted)
            {
                WalletSpendResult r;
                try { r = await _spend.SpendAsync(p.fromPaid, p.reason, p.requestId); } catch (Exception) { return SpendOutcome.Offline; }
                if (r == null) return SpendOutcome.Offline;
                st = _store.Load();
                switch (r.Code)
                {
                    case WalletSpendCode.Success:
                        PendingSpend sp = st.pending.Find(x => x.requestId == requestId);
                        if (sp == null) return SpendOutcome.Invalid;
                        sp.serverAccepted = true; st.paid = r.PaidBalance; st.debt = r.Debt; _store.Save(st);
                        p = sp;
                        break;
                    case WalletSpendCode.InsufficientPaid:
                    case WalletSpendCode.DebtOutstanding:
                        st.pending.RemoveAll(x => x.requestId == requestId);      // the server recorded nothing: forget the attempt
                        st.paid = r.PaidBalance; st.debt = r.Debt; _store.Save(st);
                        Changed?.Invoke();
                        return r.Code == WalletSpendCode.InsufficientPaid ? SpendOutcome.NotEnough : SpendOutcome.DebtOutstanding;
                    case WalletSpendCode.Offline: return SpendOutcome.Offline;
                    default: return SpendOutcome.Unavailable;
                }
            }

            // The server part is done. Commit the free part once: it is applied only while the free balance has not moved below where the spend started, so finishing it again after a crash never deducts twice.
            if (p.fromFree > 0 && _getFree() >= p.freeBefore) _setFree(_getFree() - p.fromFree);
            if (!deferCompletion) CompleteSpend(requestId);
            Changed?.Invoke();
            return SpendOutcome.Success;
        }

        /// <summary>Spends whose paid part the server accepted but whose goods were not yet delivered (copies). These are certain payments, so they are always finished.</summary>
        public System.Collections.Generic.List<PendingSpend> PaidUndelivered()
        {
            var list = new System.Collections.Generic.List<PendingSpend>();
            foreach (PendingSpend p in _store.Load().pending) if (p.serverAccepted) list.Add(p);
            return list;
        }

        /// <summary>Forgets a finished spend. With <c>deferCompletion</c> the caller does this only after what was bought was really delivered (a pack opened), so a failure in between replays the same request instead of charging again.</summary>
        public void CompleteSpend(string requestId)
        {
            WalletLocalState st = _store.Load();
            if (st.pending.RemoveAll(x => x.requestId == requestId) > 0) _store.Save(st);
        }
    }

    /// <summary>Delivers what a paid-but-undelivered spend bought. True = delivered (the entry may be closed); false = cannot yet (try again at the next trigger). Never shows text.</summary>
    public interface IPaidDelivery
    {
        bool TryDeliver(PendingSpend spend);
    }

    /// <summary>A paid purchase must finish by itself: after a crash between the server taking the Gems and the goods being granted, the open wallet entry is found at launch and when the Shop opens and delivered once, then
    /// closed. Only entries the server accepted are recovered (a certain payment). An entry whose outcome is unknown (the call never answered) is NOT replayed here: without a receipt lookup that could charge a player who walked
    /// away, so it waits for the player's own next tap (same request id, replays safely); BE should add a spend-receipt lookup. Delivery is at least once: a crash after the goods were saved but before the entry closed delivers again.</summary>
    public static class PaidPurchaseRecovery
    {
        /// <summary>Pack rewards delivered by a recovery, waiting for the normal reward screen (the Shop shows each once).</summary>
        public static readonly System.Collections.Generic.Queue<MyriadOfDragons.Save.PackReceiptResult> RecoveredPackReceipts = new System.Collections.Generic.Queue<MyriadOfDragons.Save.PackReceiptResult>();

        /// <summary>Tries every paid-undelivered entry once. Returns how many were delivered. A delivery that cannot happen yet (no card database, an item that is not built) keeps its entry for the next trigger; nothing is shown.</summary>
        public static int Recover(GemsWallet wallet, params IPaidDelivery[] deliveries)
        {
            int delivered = 0;
            foreach (PendingSpend p in wallet.PaidUndelivered())
            {
                bool ok = false;
                foreach (IPaidDelivery d in deliveries)
                {
                    try { if (d.TryDeliver(p)) { ok = true; break; } } catch (Exception) { }
                }
                if (!ok) continue;
                wallet.CompleteSpend(p.requestId);
                delivered++;
            }
            return delivered;
        }

        /// <summary>The launch trigger: packs and VIP plans need no screen.</summary>
        public static void RecoverAtLaunch()
        {
            if (!UnityEngine.Application.isPlaying) return;
            try { Recover(WalletServices.Wallet, new LaunchDelivery()); } catch (Exception) { }
        }
    }

    /// <summary>Delivers packs (opened with TryOpenPackPrepaid under the stored receipt id) and VIP plans. Anything else belongs to the Shop (potions, stub items).</summary>
    public sealed class LaunchDelivery : IPaidDelivery
    {
        public bool TryDeliver(PendingSpend p)
        {
            if (p == null || string.IsNullOrEmpty(p.skuId)) return false;
            if (p.kind == "vip")
            {
                MyriadOfDragons.Metagame.VipSubscriptionActionResult r = MyriadOfDragons.Metagame.VipSubscriptionOpenValues.TryApplyPaidPlan(p.skuId);
                return r.Status == MyriadOfDragons.Metagame.VipSubscriptionActionStatus.Applied || r.Status == MyriadOfDragons.Metagame.VipSubscriptionActionStatus.AlreadySubscribed;
            }
            if (p.kind == "shop" && MyriadOfDragons.Save.CollectionPackCatalog.TryGetSku(p.skuId, out _))
            {
                MyriadOfDragons.Save.PlayerProfile profile = MyriadOfDragons.Data.SaveManager.SaveData;
                if (profile == null) return false;
                if (!MyriadOfDragons.UI.ShopPresenter.TryOpenGemPack(profile, p.skuId, p.requestId, out MyriadOfDragons.Save.PackReceiptResult r, true)) return false;
                PaidPurchaseRecovery.RecoveredPackReceipts.Enqueue(r);
                return true;
            }
            return false;
        }
    }

    /// <summary>The shared wallet for the running session: free Gems from the live profile, paid Gems from the server (a fake in the review build, Cloud Code in a real build, Unavailable when the network is off).</summary>
    public static class WalletServices
    {
        private static GemsWallet _wallet;
        private static string _slot;

        public static GemsWallet Wallet
        {
            get
            {
                string slot = SaveManager.ActiveAccountSlotKey;
                if (_wallet == null || slot != _slot)
                {
                    _slot = slot;
                    object gateway = MyriadOfDragons.Metagame.ReviewBuild.IsOn ? (object)new FakeWallet() : new UnityWalletGateway();
                    _wallet = new GemsWallet(
                        () => { PlayerProfile p = SaveManager.SaveData; return p != null ? p.gems : 0; },
                        v => { PlayerProfile p = SaveManager.SaveData; if (p == null) return; p.gems = Math.Max(0, v); SaveSystem.Save(p); },
                        (IWalletBalanceSync)gateway, (IWalletSpendGateway)gateway, new FileWalletLocalStore(slot));
                }
                return _wallet;
            }
        }

        public static void ForTests(GemsWallet wallet) { _wallet = wallet; _slot = SaveManager.ActiveAccountSlotKey; }

        /// <summary>The Gems figure every wallet display should show: free plus paid.</summary>
        public static int DisplayedGems() => Wallet.Displayed;

        /// <summary>The figure to show for a given profile's free Gems: free plus the cached paid balance. Screens that hold their own profile object call this instead of reading <c>profile.gems</c>.</summary>
        public static int DisplayedWith(int freeGems)
        {
            long sum = (long)freeGems + Wallet.Paid;
            return sum > int.MaxValue ? int.MaxValue : (int)Math.Max(0, sum);
        }
    }
}
