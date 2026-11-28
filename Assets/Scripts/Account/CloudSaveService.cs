using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace MyriadOfDragons.Account
{
    /// <summary>Cloud Save sync rules in plain testable code. Snapshot = the synced files plus a content hash and a monotonic counter. Three-way rule against the last agreed hash: only this device changed, upload; only the
    /// cloud changed, download; both changed, a CONFLICT that the player resolves (never auto-merged). Throttled to one upload per 2 minutes (Pause and Manual skip the throttle), offline = a dirty flag and a retry on the next
    /// tick. The server stays authoritative for Gems and purchases: see docs/CLOUD_SAVE_PLAN_2026-10-19.md.</summary>
    public sealed class CloudSaveService
    {
        public const string ProfileFile = "player_profile.json";
        /// <summary>The synced set. consent.json and purchase_ledger.json are deliberately NOT in it (plan section 5).</summary>
        public static readonly string[] SyncedFiles = { ProfileFile, "stage_stars.json", "achievements.json" };
        public const int MinUploadSeconds = 120;
        public const int MaxSnapshotBytes = 1000000;

        private readonly ICloudSaveFiles _files;
        private readonly ICloudSaveGateway _gateway;
        private readonly ICloudSyncStore _store;
        private readonly Func<DateTime> _now;
        private CloudSnapshot _pendingCloud;
        private bool _busy;

        public event Action Applied;        // a download replaced local files: screens must re-read SaveManager.SaveData

        public CloudSaveService(ICloudSaveFiles files, ICloudSaveGateway gateway, ICloudSyncStore store, Func<DateTime> now = null)
        {
            _files = files; _gateway = gateway; _store = store; _now = now ?? (() => DateTime.UtcNow);
        }

        public bool HasConflict => _pendingCloud != null;

        /// <summary>Null when never synced.</summary>
        public DateTime? LastSyncedUtc
        {
            get { long t = _store.Load().lastSyncedUtcTicks; return t > 0 ? new DateTime(t, DateTimeKind.Utc) : (DateTime?)null; }
        }

        public bool Dirty => _store.Load().dirty;

        // ---------- pure helpers ----------

        public static string ComputeHash(Dictionary<string, string> files)
        {
            var names = new List<string>(files.Keys); names.Sort(StringComparer.Ordinal);
            var sb = new StringBuilder();
            foreach (string n in names) sb.Append(n).Append('\0').Append(files[n]).Append('\0');
            using (SHA256 sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
                var hex = new StringBuilder(h.Length * 2);
                foreach (byte b in h) hex.Append(b.ToString("x2"));
                return hex.ToString();
            }
        }

        public static int TotalBytes(Dictionary<string, string> files)
        {
            int n = 0; foreach (var kv in files) n += Encoding.UTF8.GetByteCount(kv.Value ?? string.Empty); return n;
        }

        [Serializable] private class ProfileProbe { public int level; public int gold; public List<string> unlockedStageIds; }

        /// <summary>Level, gold and chapter read from the profile JSON. Cosmetic.</summary>
        public static SaveSummary Summarize(Dictionary<string, string> files, long lastPlayedTicks)
        {
            var s = new SaveSummary { lastPlayedUtcTicks = lastPlayedTicks, chapter = "Chapter 1" };
            if (files == null || !files.TryGetValue(ProfileFile, out string json) || string.IsNullOrEmpty(json)) return s;
            try
            {
                ProfileProbe p = JsonUtility.FromJson<ProfileProbe>(json);
                if (p == null) return s;
                s.level = p.level; s.gold = p.gold;
                int best = 1;
                if (p.unlockedStageIds != null)
                    foreach (string id in p.unlockedStageIds)
                    {
                        int dash = id == null ? -1 : id.IndexOf('-');
                        if (dash > 0 && int.TryParse(id.Substring(0, dash), out int ch) && ch > best) best = ch;
                    }
                s.chapter = "Chapter " + best;
            }
            catch (Exception) { }
            return s;
        }

        private static SaveSummary Summarize(CloudSnapshot c)
        {
            var d = new Dictionary<string, string>();
            if (c.files != null) foreach (CloudFile f in c.files) d[f.name] = f.content;
            return Summarize(d, c.savedUtcTicks);
        }

        private CloudSnapshot Build(Dictionary<string, string> files, string hash, long counter, CloudSyncState st)
        {
            var snap = new CloudSnapshot { counter = counter, hash = hash, deviceId = st.deviceId, savedUtcTicks = _now().Ticks, summary = Summarize(files, _now().Ticks) };
            foreach (var kv in files) snap.files.Add(new CloudFile { name = kv.Key, content = kv.Value });
            return snap;
        }

        // ---------- sync ----------

        private CloudSyncState Observe(Dictionary<string, string> local, out string localHash)
        {
            CloudSyncState st = _store.Load();
            if (string.IsNullOrEmpty(st.deviceId)) st.deviceId = Guid.NewGuid().ToString("N");
            localHash = ComputeHash(local);
            if (localHash != st.localHash)
            {
                st.localHash = localHash; st.localCounter++; st.localChangedUtcTicks = _now().Ticks;
            }
            return st;
        }

        public async Task<SyncOutcome> SyncAsync(SyncReason reason)
        {
            if (_busy) return SyncOutcome.Throttled;
            _busy = true;
            try { return await SyncCore(reason); }
            finally { _busy = false; }
        }

        private async Task<SyncOutcome> SyncCore(SyncReason reason)
        {
            if (_pendingCloud != null) return SyncOutcome.Conflict;      // waiting on the player
            Dictionary<string, string> local = _files.Capture();
            CloudSyncState st = Observe(local, out string localHash);
            if (TotalBytes(local) > MaxSnapshotBytes) { _store.Save(st); return SyncOutcome.TooLarge; }
            DateTime now = _now();
            if (reason == SyncReason.Tick && st.lastAttemptUtcTicks > 0 && (now - new DateTime(st.lastAttemptUtcTicks, DateTimeKind.Utc)).TotalSeconds < MinUploadSeconds)
            { _store.Save(st); return SyncOutcome.Throttled; }
            st.lastAttemptUtcTicks = now.Ticks;

            CloudGetResult get = await _gateway.GetAsync();
            if (get.Status == CloudStatus.Offline || get.Status == CloudStatus.Unavailable)
            {
                st.dirty = localHash != (st.ancestorHash ?? string.Empty); _store.Save(st);
                return get.Status == CloudStatus.Offline ? SyncOutcome.Offline : SyncOutcome.Unavailable;
            }

            bool localAdvanced = localHash != (st.ancestorHash ?? string.Empty);
            if (get.Status == CloudStatus.NotFound || get.Snapshot == null)
            {
                if (_files.IsPristine()) { _store.Save(st); return SyncOutcome.NothingToSync; }
                return await Upload(st, local, localHash, 0, now);
            }

            CloudSnapshot cloud = get.Snapshot;
            if (cloud.hash == localHash) return MarkInSync(st, cloud, localHash, now);

            bool neverSynced = string.IsNullOrEmpty(st.ancestorHash);
            bool cloudAdvanced = cloud.hash != (st.ancestorHash ?? string.Empty);
            if (neverSynced && _files.IsPristine()) return Download(st, local, cloud, now);     // a new device with nothing to lose
            if (!cloudAdvanced && localAdvanced) return await Upload(st, local, localHash, cloud.counter, now);
            if (cloudAdvanced && !localAdvanced) return Download(st, local, cloud, now);
            _pendingCloud = cloud; st.dirty = true; _store.Save(st);      // both moved (or two histories): the player chooses
            return SyncOutcome.Conflict;
        }

        private async Task<SyncOutcome> Upload(CloudSyncState st, Dictionary<string, string> local, string localHash, long expected, DateTime now)
        {
            long counter = Math.Max(st.ancestorCounter, expected) + 1;      // strictly increasing
            CloudPutResult put = await _gateway.PutAsync(Build(local, localHash, counter, st), expected);
            switch (put.Status)
            {
                case CloudStatus.Ok:
                    st.ancestorHash = localHash; st.ancestorCounter = put.Counter; st.lastSyncedUtcTicks = now.Ticks; st.dirty = false; _store.Save(st);
                    return SyncOutcome.Uploaded;
                case CloudStatus.TooLarge: _store.Save(st); return SyncOutcome.TooLarge;
                case CloudStatus.Conflict: st.dirty = true; _store.Save(st); return SyncOutcome.Throttled;      // someone wrote in between; the next sync re-reads and decides
                case CloudStatus.Offline: st.dirty = true; _store.Save(st); return SyncOutcome.Offline;
                default: st.dirty = true; _store.Save(st); return SyncOutcome.Unavailable;
            }
        }

        private SyncOutcome Download(CloudSyncState st, Dictionary<string, string> local, CloudSnapshot cloud, DateTime now)
        {
            if (local.Count > 0) _files.Backup(local);
            _files.Apply(cloud.files);
            Dictionary<string, string> after = _files.Capture();
            st.localHash = ComputeHash(after); st.localChangedUtcTicks = now.Ticks;
            st.ancestorHash = cloud.hash; st.ancestorCounter = cloud.counter; st.lastSyncedUtcTicks = now.Ticks; st.dirty = false; _store.Save(st);
            Applied?.Invoke();
            return SyncOutcome.Downloaded;
        }

        private SyncOutcome MarkInSync(CloudSyncState st, CloudSnapshot cloud, string localHash, DateTime now)
        {
            st.ancestorHash = localHash; st.ancestorCounter = cloud.counter; st.lastSyncedUtcTicks = now.Ticks; st.dirty = false; _store.Save(st);
            return SyncOutcome.InSync;
        }

        // ---------- conflict and restore ----------

        public SyncConflict GetConflict()
        {
            if (_pendingCloud == null) return null;
            Dictionary<string, string> local = _files.Capture();
            CloudSyncState st = _store.Load();
            return new SyncConflict { ThisDevice = Summarize(local, st.localChangedUtcTicks), Cloud = Summarize(_pendingCloud) };
        }

        public async Task<SyncOutcome> ResolveAsync(ConflictChoice choice)
        {
            if (_pendingCloud == null) return SyncOutcome.InSync;
            CloudSnapshot cloud = _pendingCloud;
            Dictionary<string, string> local = _files.Capture();
            CloudSyncState st = Observe(local, out string localHash);
            DateTime now = _now();
            _pendingCloud = null;
            if (choice == ConflictChoice.UseCloud) return Download(st, local, cloud, now);
            return await Upload(st, local, localHash, cloud.counter, now);      // this device wins; the cloud counter moves up, never down
        }

        /// <summary>For a new device after sign-in: does the cloud hold progress, and what would loading it replace?</summary>
        public async Task<RestoreOffer> CheckRestoreAsync()
        {
            CloudGetResult get = await _gateway.GetAsync();
            if (get.Status != CloudStatus.Ok || get.Snapshot == null) return null;
            Dictionary<string, string> local = _files.Capture();
            bool pristine = _files.IsPristine();
            return new RestoreOffer { Cloud = Summarize(get.Snapshot), SameAsDevice = !pristine && get.Snapshot.hash == ComputeHash(local), ThisDeviceIsPristine = pristine, ThisDevice = pristine ? null : Summarize(local, _store.Load().localChangedUtcTicks) };
        }

        /// <summary>Loads the cloud snapshot over this device (a copy of what was here is kept first).</summary>
        public async Task<SyncOutcome> LoadCloudAsync()
        {
            CloudGetResult get = await _gateway.GetAsync();
            if (get.Status == CloudStatus.Offline) return SyncOutcome.Offline;
            if (get.Status != CloudStatus.Ok || get.Snapshot == null) return SyncOutcome.NothingToSync;
            Dictionary<string, string> local = _files.Capture();
            CloudSyncState st = Observe(local, out _);
            return Download(st, local, get.Snapshot, _now());
        }
    }
}
