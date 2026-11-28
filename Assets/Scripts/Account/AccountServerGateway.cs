using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.CloudCode;

namespace MyriadOfDragons.Account
{
    /// <summary>What the BE Account module answered (CloudCode/Account/AccountContracts.cs AccountAuthorityResult). Field names are lower camel; the serializer matching is NOT VERIFIED against a deployed module.</summary>
    [Serializable]
    public sealed class AccountServerResult
    {
        public bool success;
        public string state;
        public string errorCode;
        public string requestId;
        public string exportRequestId;
        public string exportJson;      // MT-43: the account data as JSON when the server has it ready (state Ready); empty until then
        public long serverUtcMs;
        public long graceEndsUtcMs;      // MT-25: AccountDeletionStatus; 0 = not given
        public string receiptId;
        public long stateVersion;
        public List<string> retainedCategories;

        public static AccountServerResult Offline() => new AccountServerResult { success = false, state = "Offline", errorCode = "OFFLINE" };
    }

    public interface IAccountServerGateway
    {
        Task<AccountServerResult> RequestDeletionAsync(string requestId, long expectedStateVersion);
        Task<AccountServerResult> GetDeletionStatusAsync(string requestId);
        Task<AccountServerResult> RequestExportAsync(string requestId);
    }

    /// <summary>Account deletion with its grace period: request, status and cancel (the server allows a cancel while the request is still pending, 30 days).</summary>
    public interface IAccountDeletionGateway : IAccountServerGateway
    {
        Task<AccountServerResult> CancelDeletionAsync(string requestId);
    }

    /// <summary>In-memory deletion service for tests and the review build: idempotent by request id, 30-day grace, cancel only while pending and before the date. The clock is injectable.</summary>
    public sealed class FakeAccountDeletionGateway : IAccountDeletionGateway
    {
        public Func<DateTime> Clock = () => DateTime.UtcNow;
        public bool Offline;
        public string State = "None";      // None, Pending, Cancelled
        public string RequestId;
        public long ExecuteAfterUtcMs;
        public int Requests;

        private static long Ms(DateTime utc) => new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeMilliseconds();

        private AccountServerResult Answer(bool ok, string state, string error = null) => new AccountServerResult { success = ok, state = state, errorCode = error, requestId = RequestId, serverUtcMs = Ms(Clock()), graceEndsUtcMs = State == "Pending" ? ExecuteAfterUtcMs : 0L, stateVersion = ExecuteAfterUtcMs };

        public Task<AccountServerResult> RequestDeletionAsync(string requestId, long expectedStateVersion)
        {
            if (Offline) return Task.FromResult(AccountServerResult.Offline());
            if (State == "Pending" && requestId == RequestId) return Task.FromResult(Answer(true, "Pending"));      // a retry replays
            if (State == "Pending") return Task.FromResult(Answer(false, "Rejected", "CONFLICT"));
            State = "Pending"; RequestId = requestId; Requests++;
            ExecuteAfterUtcMs = Ms(Clock()) + AccountCompliancePolicy.GraceDays * 86400000L;
            return Task.FromResult(Answer(true, "Pending"));
        }

        public Task<AccountServerResult> GetDeletionStatusAsync(string requestId)
            => Task.FromResult(Offline ? AccountServerResult.Offline() : Answer(true, State));

        public Task<AccountServerResult> CancelDeletionAsync(string requestId)
        {
            if (Offline) return Task.FromResult(AccountServerResult.Offline());
            if (State != "Pending" || Ms(Clock()) >= ExecuteAfterUtcMs) return Task.FromResult(Answer(false, "Rejected", "CONFLICT"));
            State = "Cancelled";
            return Task.FromResult(Answer(true, "Cancelled"));
        }

        public Task<AccountServerResult> RequestExportAsync(string requestId)
            => Task.FromResult(Offline ? AccountServerResult.Offline() : Answer(true, "Pending"));
    }

    /// <summary>Calls the Cloud Code module "Account". FAILS CLOSED: network off, not signed in, or any exception returns Offline; nothing is changed locally.</summary>
    public sealed class UnityAccountServerGateway : IAccountDeletionGateway
    {
        private const string ModuleName = "Account";

        /// <summary>AccountDeletionRequest on the Realm module (docs/REALM_CLIENT_ROUTES.md, BE-70): <c>{ requestId }</c> -> <c>state, receiptId, graceEndsUtcMs</c>. The same request id replays the original answer.</summary>
        public Task<AccountServerResult> RequestDeletionAsync(string requestId, long expectedStateVersion) => RealmDeletionAsync("AccountDeletionRequest", requestId);

        private static async Task<AccountServerResult> RealmDeletionAsync(string function, string requestId)
        {
            AccountServerResult r = await MyriadOfDragons.Realm.RealmCloudCode.CallRawAsync<AccountServerResult>(function, new Dictionary<string, object> { { "requestId", requestId } });
            if (r == null) return AccountServerResult.Offline();
            r.success = !string.IsNullOrEmpty(r.state);      // a reply with a state is an answer; the state says what it is
            if (string.IsNullOrEmpty(r.requestId)) r.requestId = requestId;
            return r;
        }

        /// <summary>AccountDeletionStatus on the Realm module (docs/REALM_CLIENT_ROUTES.md): <c>{ requestId }</c> -> <c>state, graceEndsUtcMs, receiptId</c>. The grace date shown to the player is the server's.</summary>
        public async Task<AccountServerResult> GetDeletionStatusAsync(string requestId)
        {
            AccountServerResult r = await MyriadOfDragons.Realm.RealmCloudCode.CallRawAsync<AccountServerResult>("AccountDeletionStatus", new Dictionary<string, object> { { "requestId", requestId } });
            if (r == null) return AccountServerResult.Offline();
            r.success = true;      // a reply is an answer; the state says what it is
            return r;
        }

        /// <summary>CancelAccountDeletion (BE Account module; Realm /v1/account/delete/cancel). Accepted only while the request is pending, inside the grace period.</summary>
        public Task<AccountServerResult> CancelDeletionAsync(string requestId) => RealmDeletionAsync("AccountDeletionCancel", requestId);

        /// <summary>RequestAccountDataExport (module Account): body <c>{ requestId }</c>. The reply is either the export job's state (Pending) or, when the service has it ready, the caller's data: { accountId, profile, walletLedger, mail, safetyReportsAuthored, guildMemberships }. <see cref="AccountExportMapper"/> maps both.</summary>
        public async Task<AccountServerResult> RequestExportAsync(string requestId)
        {
            try
            {
                if (!MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Account)) return AccountServerResult.Offline();
                object raw = await MyriadOfDragons.Realm.NetworkTimeout.Run(AccountCallAsync<object>(ExportFunction, new Dictionary<string, object> { { "requestId", requestId } }));      // MT-49: at most 8 s; null = offline
                return AccountExportMapper.Map(raw == null ? null : raw.ToString(), requestId);
            }
            catch (Exception) { return AccountServerResult.Offline(); }
        }

        /// <summary>The Cloud Code function for the data export. The name is the BE's (BE-68 item 3): it is not in docs/REALM_CLIENT_ROUTES.md yet, so this is the Account module's existing name until BE lists the route; conform it here when it lands.</summary>
        public const string ExportFunction = "RequestAccountDataExport";

        private static async Task<T> AccountCallAsync<T>(string function, Dictionary<string, object> request)
        {
            await new MyriadOfDragons.Social.UnityAuthenticationIdentityBootstrapGateway().BootstrapAsync(System.Threading.CancellationToken.None);
            return await CloudCodeService.Instance.CallModuleEndpointAsync<T>(ModuleName, function, new Dictionary<string, object> { { "request", request } });
        }

        private static async Task<AccountServerResult> CallAsync(string function, Dictionary<string, object> request)
        {
            try
            {
                if (!MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Account)) return AccountServerResult.Offline();
                AccountServerResult r = await MyriadOfDragons.Realm.NetworkTimeout.Run(AccountCallAsync<AccountServerResult>(function, request));      // MT-49: at most 8 s; null = offline
                return r ?? AccountServerResult.Offline();
            }
            catch (Exception) { return AccountServerResult.Offline(); }
        }
    }

    /// <summary>MT-47: maps the data-export reply. A reply with all six sections (accountId, profile, walletLedger, mail, safetyReportsAuthored, guildMemberships) is the finished export: state Ready, the JSON kept as it came. Anything else is read as the export job's answer (state Pending and so on).
    /// An empty reply is the offline answer.</summary>
    public static class AccountExportMapper
    {
        public static readonly string[] Sections = { "accountId", "profile", "walletLedger", "mail", "safetyReportsAuthored", "guildMemberships" };

        public static bool LooksLikeExport(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return false;
            foreach (string s in Sections) if (json.IndexOf("\"" + s + "\"", StringComparison.Ordinal) < 0) return false;
            return true;
        }

        public static AccountServerResult Map(string json, string requestId)
        {
            if (string.IsNullOrWhiteSpace(json)) return AccountServerResult.Offline();
            if (LooksLikeExport(json)) return new AccountServerResult { success = true, state = "Ready", requestId = requestId, exportRequestId = requestId, exportJson = json };
            AccountServerResult job = null;
            try { job = UnityEngine.JsonUtility.FromJson<AccountServerResult>(json); } catch (Exception) { }
            if (job == null || (!job.success && string.IsNullOrEmpty(job.state))) return AccountServerResult.Offline();
            if (string.IsNullOrEmpty(job.exportRequestId)) job.exportRequestId = requestId;
            if (string.IsNullOrEmpty(job.requestId)) job.requestId = requestId;
            return job;
        }
    }

    /// <summary>What the player sees for a server answer. One neutral line for every non-success; never the word unavailable or an error code.</summary>
    public static class AccountServerCopy
    {
        public const string Neutral = "We couldn't process this right now. Please try again later.";

        public static bool IsAccepted(AccountServerResult r) => r != null && r.success;

        public static bool IsPending(AccountServerResult r) => r != null && r.success && string.Equals(r.state, "Pending", StringComparison.OrdinalIgnoreCase);

        public static bool IsExportReady(AccountServerResult r) => r != null && r.success && string.Equals(r.state, "Ready", StringComparison.OrdinalIgnoreCase);
    }
}
