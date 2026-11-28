using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using MyriadOfDragons.Save;
using UnityEngine;

namespace MyriadOfDragons.Purchasing
{
    public enum WalletStatus { Ok, Offline, Unavailable }

    /// <summary>The server's answer to POST /v1/wallet/balance: { paidBalance, debt }. Paid Gems are the server-held bucket (real-money purchases); free Gems stay in the profile.</summary>
    public sealed class WalletBalance
    {
        public WalletStatus Status;
        public long PaidBalance;
        public long Debt;
    }

    /// <summary>The Cloud Code adapter around /v1/wallet/balance. BE adds the real one; <see cref="FakeWallet"/> serves the review build and tests.</summary>
    public interface IWalletBalanceSync
    {
        Task<WalletBalance> FetchAsync();
    }

    /// <summary>The server code of a spend: Success, InsufficientPaid, DebtOutstanding (server codes) plus Offline and Unavailable (client-side, nothing reached the server).</summary>
    public enum WalletSpendCode { Success, InsufficientPaid, DebtOutstanding, Offline, Unavailable }

    /// <summary>The answer to POST /v1/wallet/spend: { code, receiptId, replayed, balance }.</summary>
    public sealed class WalletSpendResult
    {
        public WalletSpendCode Code;
        public string ReceiptId;
        public bool Replayed;
        public long PaidBalance;
        public long Debt;
    }

    public interface IWalletSpendGateway
    {
        /// <summary>Debits <paramref name="amount"/> PAID Gems, idempotent by <paramref name="requestId"/>.</summary>
        Task<WalletSpendResult> SpendAsync(long amount, string reason, string requestId);
    }

    /// <summary>A spend that has been decided but not finished. Written BEFORE the server is called so a crash replays the same split under the same request id.</summary>
    [Serializable]
    public class PendingSpend
    {
        public string requestId;
        public string reason;
        public int amount;
        public int fromFree;
        public int fromPaid;
        public int freeBefore;
        public bool serverAccepted;      // the server took the paid part: what was bought MUST be delivered (see PaidPurchaseRecovery)
        public string kind;              // "shop" or "vip", from the reason
        public string skuId;             // the pack, item or plan id, so a recovery knows what to deliver
        public long createdUtcTicks;
    }

    [Serializable]
    public class WalletLocalState
    {
        public long paid;      // last known server paid balance: a display cache, never an authority
        public long debt;
        public List<PendingSpend> pending = new List<PendingSpend>();
    }

    public interface IWalletLocalStore
    {
        WalletLocalState Load();
        void Save(WalletLocalState state);
    }

    public sealed class MemoryWalletLocalStore : IWalletLocalStore
    {
        private string _json = JsonUtility.ToJson(new WalletLocalState());
        public WalletLocalState Load() => JsonUtility.FromJson<WalletLocalState>(_json) ?? new WalletLocalState();
        public void Save(WalletLocalState state) { _json = JsonUtility.ToJson(state); }
    }

    /// <summary>wallet_&lt;slot&gt;.json beside the save: the cached paid balance, debt and the unfinished spends (one per local save slot).</summary>
    public sealed class FileWalletLocalStore : IWalletLocalStore
    {
        private readonly string _path;
        public FileWalletLocalStore(string slotKey) { _path = Path.Combine(SaveSystem.RootDirectory, "wallet_" + (string.IsNullOrEmpty(slotKey) ? "guest" : slotKey) + ".json"); }

        private string _cachedJson;      // the wallet pill reads this every redraw: parse from memory, read the disk once

        public WalletLocalState Load()
        {
            try
            {
                if (_cachedJson == null) _cachedJson = File.Exists(_path) ? File.ReadAllText(_path) : JsonUtility.ToJson(new WalletLocalState());
                return JsonUtility.FromJson<WalletLocalState>(_cachedJson) ?? new WalletLocalState();
            }
            catch (Exception) { return new WalletLocalState(); }
        }

        public void Save(WalletLocalState state)
        {
            string json = JsonUtility.ToJson(state);
            _cachedJson = json;
            try { Directory.CreateDirectory(Path.GetDirectoryName(_path)); File.WriteAllText(_path, json); } catch (Exception) { }
        }
    }

    /// <summary>In-memory server wallet for the review build and tests. Mirrors the BE rules: spend is idempotent by request id (a replay returns Success, replayed, and debits nothing), rejects with DebtOutstanding while
    /// debt is owed, and with InsufficientPaid when the balance is short.</summary>
    public sealed class FakeWallet : IWalletBalanceSync, IWalletSpendGateway
    {
        public long Paid;
        public long Debt;
        public WalletStatus Reachable = WalletStatus.Ok;      // Offline or Unavailable to simulate a failure
        public int SpendCalls;
        private readonly Dictionary<string, string> _requests = new Dictionary<string, string>();

        public Task<WalletBalance> FetchAsync()
            => Task.FromResult(new WalletBalance { Status = Reachable, PaidBalance = Paid, Debt = Debt });

        public Task<WalletSpendResult> SpendAsync(long amount, string reason, string requestId)
        {
            SpendCalls++;
            if (Reachable != WalletStatus.Ok)
                return Task.FromResult(new WalletSpendResult { Code = Reachable == WalletStatus.Offline ? WalletSpendCode.Offline : WalletSpendCode.Unavailable });
            if (_requests.TryGetValue(requestId, out string receipt))
                return Task.FromResult(new WalletSpendResult { Code = WalletSpendCode.Success, ReceiptId = receipt, Replayed = true, PaidBalance = Paid, Debt = Debt });
            if (Debt > 0) return Task.FromResult(new WalletSpendResult { Code = WalletSpendCode.DebtOutstanding, PaidBalance = Paid, Debt = Debt });
            if (Paid < amount) return Task.FromResult(new WalletSpendResult { Code = WalletSpendCode.InsufficientPaid, PaidBalance = Paid, Debt = Debt });
            Paid -= amount;
            string id = "r" + (_requests.Count + 1);
            _requests[requestId] = id;
            return Task.FromResult(new WalletSpendResult { Code = WalletSpendCode.Success, ReceiptId = id, PaidBalance = Paid, Debt = Debt });
        }
    }

    /// <summary>Used when nothing is wired: balance reads and spends report Unavailable, so the client changes nothing.</summary>
    public sealed class UnavailableWallet : IWalletBalanceSync, IWalletSpendGateway
    {
        public Task<WalletBalance> FetchAsync() => Task.FromResult(new WalletBalance { Status = WalletStatus.Unavailable });
        public Task<WalletSpendResult> SpendAsync(long amount, string reason, string requestId) => Task.FromResult(new WalletSpendResult { Code = WalletSpendCode.Unavailable });
    }

    /// <summary>The Cloud Code adapter: module "Wallet", endpoints GetWalletBalance and WalletSpend (PROPOSED names: BE adds the adapter and confirms them). Any failure maps to Offline, so nothing changes.</summary>
    public sealed class UnityWalletGateway : IWalletBalanceSync, IWalletSpendGateway
    {
        [Serializable] private sealed class BalanceReply { public long paidBalance; public long debt; }
        [Serializable] private sealed class SpendReply { public string code; public string receiptId; public bool replayed; public BalanceReply balance; }

        private static async Task<BalanceReply> WalletBalanceCallAsync()
        {
            await new MyriadOfDragons.Social.UnityAuthenticationIdentityBootstrapGateway().BootstrapAsync(System.Threading.CancellationToken.None);
            return await Unity.Services.CloudCode.CloudCodeService.Instance.CallModuleEndpointAsync<BalanceReply>("Wallet", "GetWalletBalance", new Dictionary<string, object>());
        }

        private static async Task<SpendReply> WalletSpendCallAsync(Dictionary<string, object> args)
        {
            await new MyriadOfDragons.Social.UnityAuthenticationIdentityBootstrapGateway().BootstrapAsync(System.Threading.CancellationToken.None);
            return await Unity.Services.CloudCode.CloudCodeService.Instance.CallModuleEndpointAsync<SpendReply>("Wallet", "WalletSpend", args);
        }

        public async Task<WalletBalance> FetchAsync()
        {
            try
            {
                if (!MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Wallet)) return new WalletBalance { Status = WalletStatus.Unavailable };
                BalanceReply r = await MyriadOfDragons.Realm.NetworkTimeout.Run(WalletBalanceCallAsync());      // MT-49: at most 8 s; null = offline
                return r == null ? new WalletBalance { Status = WalletStatus.Offline } : new WalletBalance { Status = WalletStatus.Ok, PaidBalance = r.paidBalance, Debt = r.debt };
            }
            catch (Exception) { return new WalletBalance { Status = WalletStatus.Offline }; }
        }

        public async Task<WalletSpendResult> SpendAsync(long amount, string reason, string requestId)
        {
            try
            {
                if (!MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Wallet)) return new WalletSpendResult { Code = WalletSpendCode.Unavailable };
                var args = new Dictionary<string, object> { { "request", new Dictionary<string, object> { { "Amount", amount }, { "Reason", reason }, { "RequestId", requestId } } } };
                SpendReply r = await MyriadOfDragons.Realm.NetworkTimeout.Run(WalletSpendCallAsync(args));      // MT-49: at most 8 s; null = offline
                if (r == null) return new WalletSpendResult { Code = WalletSpendCode.Offline };
                return new WalletSpendResult { Code = ParseCode(r.code), ReceiptId = r.receiptId, Replayed = r.replayed, PaidBalance = r.balance != null ? r.balance.paidBalance : 0, Debt = r.balance != null ? r.balance.debt : 0 };
            }
            catch (Exception) { return new WalletSpendResult { Code = WalletSpendCode.Offline }; }
        }

        /// <summary>Server code names to the client enum; anything unknown is Unavailable (nothing changes, retry).</summary>
        public static WalletSpendCode ParseCode(string code) => Enum.TryParse(code, true, out WalletSpendCode c) ? c : WalletSpendCode.Unavailable;
    }
}
