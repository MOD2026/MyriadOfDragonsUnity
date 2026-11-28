using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Realm;
using MyriadOfDragons.Save;
using UnityEngine;

namespace MyriadOfDragons.Social
{
    /// <summary>Report and block through the Realm service's Safety endpoints (/v1/safety/report, /block, /unblock). A report carries a request id (a retry replays); block and unblock are idempotent by nature.</summary>
    public interface ISafetyGateway
    {
        Task<RealmResult> ReportAsync(string reportedAccountId, string reason, string requestId);
        Task<RealmResult> BlockAsync(string blockedAccountId);
        Task<RealmResult> UnblockAsync(string blockedAccountId);
    }

    /// <summary>In-memory safety service for the review build and tests. A repeated report request id replays instead of counting twice.</summary>
    public sealed class FakeSafetyGateway : ISafetyGateway
    {
        public readonly List<string> Reports = new List<string>();
        public readonly HashSet<string> Blocked = new HashSet<string>();
        public RealmCode Fail = RealmCode.Success;      // set to Offline or Unavailable to simulate a failure
        private readonly Dictionary<string, string> _requests = new Dictionary<string, string>();

        public Task<RealmResult> ReportAsync(string reportedAccountId, string reason, string requestId)
        {
            if (Fail != RealmCode.Success) return Task.FromResult(RealmResult.Of(Fail));
            if (string.IsNullOrEmpty(reportedAccountId) || string.IsNullOrEmpty(requestId)) return Task.FromResult(RealmResult.Of(RealmCode.Unavailable));
            if (_requests.TryGetValue(requestId, out string receipt)) return Task.FromResult(RealmResult.Success(receipt, true));
            Reports.Add(reportedAccountId + "|" + reason);
            receipt = "report-" + Reports.Count;
            _requests[requestId] = receipt;
            return Task.FromResult(RealmResult.Success(receipt));
        }

        public Task<RealmResult> BlockAsync(string blockedAccountId)
        {
            if (Fail != RealmCode.Success) return Task.FromResult(RealmResult.Of(Fail));
            Blocked.Add(blockedAccountId ?? string.Empty);
            return Task.FromResult(RealmResult.Success());
        }

        public Task<RealmResult> UnblockAsync(string blockedAccountId)
        {
            if (Fail != RealmCode.Success) return Task.FromResult(RealmResult.Of(Fail));
            Blocked.Remove(blockedAccountId ?? string.Empty);
            return Task.FromResult(RealmResult.Success());
        }
    }

    /// <summary>The real service through Cloud Code (docs/REALM_CLIENT_ROUTES.md: module Realm, SafetyReport { reportedAccountId, reason, requestId }, SafetyBlock / SafetyUnblock { blockedAccountId }).</summary>
    public sealed class UnitySafetyGateway : ISafetyGateway
    {
        public Task<RealmResult> ReportAsync(string reportedAccountId, string reason, string requestId)
            => RealmCloudCode.CallAsync("SafetyReport", new Dictionary<string, object> { { "reportedAccountId", reportedAccountId }, { "reason", reason }, { "requestId", requestId } });

        public Task<RealmResult> BlockAsync(string blockedAccountId)
            => RealmCloudCode.CallAsync("SafetyBlock", new Dictionary<string, object> { { "blockedAccountId", blockedAccountId } });

        public Task<RealmResult> UnblockAsync(string blockedAccountId)
            => RealmCloudCode.CallAsync("SafetyUnblock", new Dictionary<string, object> { { "blockedAccountId", blockedAccountId } });
    }

    /// <summary>The players this device has blocked, kept locally so Chat and Friends hide them at once (a server block is the authority; this is the immediate local effect). One small file per save slot.</summary>
    public static class BlockedPlayers
    {
        [Serializable] private class FileData { public List<string> ids = new List<string>(); }

        private static HashSet<string> _ids;
        private static string _slot;
        private static string _pathOverride;

        public static event Action Changed;

        private static string PathFile
        {
            get
            {
                if (_pathOverride != null) return _pathOverride;
                string slot = MyriadOfDragons.Data.SaveManager.ActiveAccountSlotKey;
                return Path.Combine(SaveSystem.RootDirectory, "blocked_players_" + (string.IsNullOrEmpty(slot) ? "guest" : slot) + ".json");
            }
        }

        private static HashSet<string> Set()
        {
            string path = PathFile;
            if (_ids == null || _slot != path)
            {
                _slot = path; _ids = new HashSet<string>();
                try { if (File.Exists(path)) { FileData d = JsonUtility.FromJson<FileData>(File.ReadAllText(path)); if (d != null && d.ids != null) foreach (string i in d.ids) _ids.Add(i); } } catch (Exception) { }
            }
            return _ids;
        }

        private static void Persist()
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(PathFile)); File.WriteAllText(PathFile, JsonUtility.ToJson(new FileData { ids = new List<string>(Set()) })); } catch (Exception) { }
            Changed?.Invoke();
        }

        /// <summary>MT-86: every blocked account id, in a stable order (the block list in Settings).</summary>
        public static List<string> All() { var list = new List<string>(Set()); list.Sort(StringComparer.Ordinal); return list; }

        public static bool IsBlocked(string accountId) => !string.IsNullOrEmpty(accountId) && Set().Contains(accountId);
        public static void Add(string accountId) { if (!string.IsNullOrEmpty(accountId) && Set().Add(accountId)) Persist(); }
        public static void Remove(string accountId) { if (!string.IsNullOrEmpty(accountId) && Set().Remove(accountId)) Persist(); }

        /// <summary>The items whose id is not blocked.</summary>
        public static List<T> Visible<T>(IEnumerable<T> items, Func<T, string> idOf)
        {
            var result = new List<T>();
            if (items == null) return result;
            foreach (T item in items) if (!IsBlocked(idOf(item))) result.Add(item);
            return result;
        }

        public static void UsePathForTests(string path) { _pathOverride = path; _ids = null; _slot = null; }
        public static void ResetForTests() { _pathOverride = null; _ids = null; _slot = null; }
    }

    /// <summary>The existing report/block UI speaks ISocialSafetyGateway; this puts it on the Realm Safety endpoints. A failed call throws the neutral failure the modal already turns into its "try again later" line, and a
    /// block is recorded locally only after the server accepted it. Mute is not part of the Realm Safety contract and reports Unavailable.</summary>
    public sealed class SafetyGatewayAdapter : ISocialSafetyGateway
    {
        private readonly ISafetyGateway _safety;
        public SafetyGatewayAdapter(ISafetyGateway safety) { _safety = safety; }

        private static Task<SocialSafetyGatewayResult> Done(string id, string status, bool changed)
            => Task.FromResult(new SocialSafetyGatewayResult { changed = changed, record = new SocialSafetyGatewayRecord { targetAccountId = id, status = status } });

        private static void Require(RealmResult r)
        {
            if (!r.Ok) throw new SocialSafetyGatewayException(r.Code == RealmCode.Offline ? SocialFailureCategory.Unavailable : SocialFailureCategory.Unknown, r.Code.ToString());
        }

        public async Task<SocialSafetyGatewayResult> BlockAccountAsync(string id, CancellationToken ct)
        {
            Require(await _safety.BlockAsync(id));
            bool was = BlockedPlayers.IsBlocked(id);
            BlockedPlayers.Add(id);
            return await Done(id, "blocked", !was);
        }

        public async Task<SocialSafetyGatewayResult> UnblockAccountAsync(string id, CancellationToken ct)
        {
            Require(await _safety.UnblockAsync(id));
            bool was = BlockedPlayers.IsBlocked(id);
            BlockedPlayers.Remove(id);
            return await Done(id, "unblocked", was);
        }

        public Task<SocialSafetyGatewayResult> MuteAccountAsync(string id, CancellationToken ct) => throw new SocialSafetyGatewayException(SocialFailureCategory.Unavailable, "mute");
        public Task<SocialSafetyGatewayResult> UnmuteAccountAsync(string id, CancellationToken ct) => throw new SocialSafetyGatewayException(SocialFailureCategory.Unavailable, "mute");

        /// <summary>A retry of the same report (same account and reason) carries the same request id until one succeeds, so the server never counts it twice.</summary>
        public async Task SubmitReportAsync(string reportedId, string reason, string note, CancellationToken ct)
        {
            string key = "report:" + reportedId + ":" + reason;
            RealmResult r = await _safety.ReportAsync(reportedId, reason, RealmRequestIds.Intent(key));
            Require(r);
            RealmRequestIds.Done(key);
        }
    }

    /// <summary>Which safety service this build uses: the in-memory fake in the review build, the Realm service otherwise.</summary>
    public static class SafetyServices
    {
        private static FakeSafetyGateway _review;

        public static ISafetyGateway Safety()
        {
            if (MyriadOfDragons.Metagame.ReviewBuild.IsOn || MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled) return _review ?? (_review = new FakeSafetyGateway());
            return new UnitySafetyGateway();
        }

        public static ISocialSafetyGateway Social() => new SafetyGatewayAdapter(Safety());
    }
}
