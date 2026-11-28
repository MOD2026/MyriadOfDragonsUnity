using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.CloudCode;
using UnityEngine;

namespace MyriadOfDragons.Realm
{
    /// <summary>The Realm service's result codes (CloudCode/RealmService RealmResultCode) plus Offline for a call that never reached the server. Anything unknown is Unavailable.</summary>
    public enum RealmCode { Success, Conflict, Occupied, StaleVersion, CooldownActive, Unavailable, StorageFailure, EmergencyDisabled, Locked, Expired, Offline }

    /// <summary>One answer from a Realm mutation: the code and, when the server recorded it, the receipt (Replayed = this request id had been answered before).</summary>
    public sealed class RealmResult
    {
        public RealmCode Code;
        public string ReceiptId;
        public bool Replayed;
        public long ServerUtcMs;      // the server's clock, when the endpoint returns it (Daily Login)
        public string AttachmentKind;      // MailClaim: the server-stored grant metadata (null when none is stored)
        public long AttachmentAmount;
        public bool Ok => Code == RealmCode.Success;
        public static RealmResult Success(string receipt = null, bool replayed = false) => new RealmResult { Code = RealmCode.Success, ReceiptId = receipt, Replayed = replayed };
        public static RealmResult Of(RealmCode code) => new RealmResult { Code = code };
    }

    /// <summary>Neutral wording shared by every Realm-backed screen: no server codes, no internals.</summary>
    public static class RealmCopy
    {
        public const string Neutral = "We couldn't process this right now. Please try again later.";
        public const string Conflict = "That changed while you were away. Please check and try again.";

        public static string For(RealmCode code)
        {
            switch (code)
            {
                case RealmCode.Success: return string.Empty;
                case RealmCode.Conflict: case RealmCode.Occupied: case RealmCode.StaleVersion: case RealmCode.CooldownActive: return Conflict;
                default: return Neutral;
            }
        }
    }

    /// <summary>Request ids for Realm mutations. A retry of the same intent must carry the same id (the server replays it); <see cref="Intent"/> keeps one id per intent key until it succeeds.</summary>
    public static class RealmRequestIds
    {
        private static readonly Dictionary<string, string> Open = new Dictionary<string, string>();

        public static string New() => Guid.NewGuid().ToString("N");

        /// <summary>The id for this intent: the same one until <see cref="Done"/> is called, so a retry replays instead of repeating.</summary>
        public static string Intent(string key)
        {
            if (!Open.TryGetValue(key, out string id)) { id = New(); Open[key] = id; }
            return id;
        }

        public static void Done(string key) { Open.Remove(key); }
        public static void ClearForTests() { Open.Clear(); }
    }

    /// <summary>The Cloud Code adapter around the Realm service routes (docs/REALM_CLIENT_ROUTES.md, BE-51): module "Realm", the function name is the route name, the argument is the camelCase JSON object, the mutation reply is
    /// <c>{ code, receipt }</c>. The argument is passed under the name "request" (NOT VERIFIED: the doc does not name the wrapper). Any failure is Offline, never a thrown error, so a screen shows its neutral line and changes nothing.</summary>
    public static class RealmCloudCode
    {
        public const string Module = "Realm";

        [Serializable] public sealed class Receipt { public string receiptId; public bool replayed; }
        [Serializable] private sealed class Reply { public string code; public Receipt receipt; public long serverUtcMs; public string attachmentKind; public long attachmentAmount; }

        /// <summary>The DailyLoginClaim reply: <c>{ result, serverUtcMs }</c>, where result is the mutation result (code, receipt).</summary>
        [Serializable] public sealed class DailyResult { public string code; public Receipt receipt; }
        [Serializable] public sealed class DailyReply { public DailyResult result; public long serverUtcMs; }

        public static RealmCode ParseCode(string code) => Enum.TryParse(code, true, out RealmCode c) ? c : RealmCode.Unavailable;

        /// <summary>A Realm function with its own reply shape (MailInbox, DailyLoginClaim, AccountDeletionStatus). Null = the call did not complete (network off, not signed in, any exception).</summary>
        /// <summary>MT-49 test seam: replaces the Unity sign-in and Cloud Code call with a fake that may never answer. Null in the player.</summary>
        public static Func<string, Dictionary<string, object>, Task<object>> TransportForTests;

        /// <summary>MT-55: which release flag gates a Realm route (the Realm flag always applies as well). One place, so a gate is never scattered over the callers.</summary>
        public static MyriadOfDragons.Metagame.ReleaseFlags.Module ModuleOf(string endpoint)
        {
            string e = endpoint ?? string.Empty;
            if (e.StartsWith("Guild", StringComparison.Ordinal)) return MyriadOfDragons.Metagame.ReleaseFlags.Module.Guild;
            if (e.StartsWith("Mail", StringComparison.Ordinal)) return MyriadOfDragons.Metagame.ReleaseFlags.Module.Mail;
            if (e.StartsWith("DailyLogin", StringComparison.Ordinal)) return MyriadOfDragons.Metagame.ReleaseFlags.Module.DailyLogin;
            if (e.StartsWith("Safety", StringComparison.Ordinal)) return MyriadOfDragons.Metagame.ReleaseFlags.Module.Safety;
            if (e.StartsWith("Account", StringComparison.Ordinal)) return MyriadOfDragons.Metagame.ReleaseFlags.Module.Account;
            if (e.StartsWith("Chat", StringComparison.Ordinal)) return MyriadOfDragons.Metagame.ReleaseFlags.Module.Chat;      // order 3: ChatTranslate
            return MyriadOfDragons.Metagame.ReleaseFlags.Module.Realm;
        }

        public static bool RouteEnabled(string endpoint) =>
            MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Realm) && MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(ModuleOf(endpoint));

        public static async Task<T> CallRawAsync<T>(string endpoint, Dictionary<string, object> request) where T : class
        {
            try
            {
                if (MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled) return null;
                if (!RouteEnabled(endpoint)) return null;
                if (TransportForTests != null) return (T)await NetworkTimeout.Run(TransportForTests(endpoint, request)).ConfigureAwait(false);      // MT-49: gives up after at most 8 s; null = offline
                return await NetworkTimeout.Run(LiveCallAsync<T>(endpoint, request)).ConfigureAwait(false);      // MT-49: gives up after at most 8 s; null = offline
            }
            catch (Exception) { return null; }
        }

        private static async Task<T> LiveCallAsync<T>(string endpoint, Dictionary<string, object> request) where T : class
        {
            await new MyriadOfDragons.Social.UnityAuthenticationIdentityBootstrapGateway().BootstrapAsync(System.Threading.CancellationToken.None);
            return await CloudCodeService.Instance.CallModuleEndpointAsync<T>(Module, endpoint, new Dictionary<string, object> { { "request", request } });
        }

        public static async Task<RealmResult> CallAsync(string endpoint, Dictionary<string, object> request)
        {
            if (!RouteEnabled(endpoint)) return RealmResult.Of(RealmCode.Unavailable);
            Reply r = await CallRawAsync<Reply>(endpoint, request);
            if (r == null) return RealmResult.Of(RealmCode.Offline);
            return new RealmResult { Code = ParseCode(r.code), ReceiptId = r.receipt != null ? r.receipt.receiptId : null, Replayed = r.receipt != null && r.receipt.replayed, ServerUtcMs = r.serverUtcMs, AttachmentKind = r.attachmentKind, AttachmentAmount = r.attachmentAmount };
        }
    }

    /// <summary>MT-49: every call on the startup path that waits on the network gives up after at most 8 seconds, so the app reaches Home with its cached data when the network never answers. A call that times out returns null, which every caller already treats as "offline"; the screens then show the neutral line (OfflineRetryState.Line).</summary>
    public static class NetworkTimeout
    {
        public const int MaxMs = 8000;

        /// <summary>Tests shorten the wait; 0 = use the real limit. Never above <see cref="MaxMs"/>.</summary>
        public static int OverrideMsForTests;

        public static int LimitMs => OverrideMsForTests > 0 ? Math.Min(OverrideMsForTests, MaxMs) : MaxMs;

        /// <summary>Waits for the task for at most <see cref="LimitMs"/>. Null when it did not finish in time; the late result (or error) is dropped.</summary>
        public static async Task<T> Run<T>(Task<T> task) where T : class
        {
            Task winner = await Task.WhenAny(task, Task.Delay(LimitMs)).ConfigureAwait(false);
            if (winner != task)
            {
                _ = task.ContinueWith(t => { Exception ignored = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                return null;
            }
            return await task.ConfigureAwait(false);
        }

        /// <summary>Same for a call with no result: false when it did not finish in time.</summary>
        public static async Task<bool> Run(Task task)
        {
            Task winner = await Task.WhenAny(task, Task.Delay(LimitMs)).ConfigureAwait(false);
            if (winner != task)
            {
                _ = task.ContinueWith(t => { Exception ignored = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                return false;
            }
            await task.ConfigureAwait(false);
            return true;
        }
    }
}
