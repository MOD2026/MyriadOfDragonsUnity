using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using MyriadOfDragons.Save;
using UnityEngine;

namespace MyriadOfDragons.Account
{
    /// <summary>In-memory cloud for the review build and tests. Enforces the same optimistic counter and size rule the real gateway must.</summary>
    public sealed class FakeCloudSave : ICloudSaveGateway
    {
        public CloudSnapshot Stored;
        public CloudStatus NextStatus = CloudStatus.Ok;      // set to Offline or Unavailable to simulate a failure; Ok behaves normally
        public int GetCount, PutCount;

        public Task<CloudGetResult> GetAsync()
        {
            GetCount++;
            if (NextStatus == CloudStatus.Offline || NextStatus == CloudStatus.Unavailable) return Task.FromResult(new CloudGetResult { Status = NextStatus });
            return Task.FromResult(Stored == null ? new CloudGetResult { Status = CloudStatus.NotFound } : new CloudGetResult { Status = CloudStatus.Ok, Snapshot = Stored });
        }

        public Task<CloudPutResult> PutAsync(CloudSnapshot snapshot, long expectedCounter)
        {
            PutCount++;
            if (NextStatus == CloudStatus.Offline || NextStatus == CloudStatus.Unavailable) return Task.FromResult(new CloudPutResult { Status = NextStatus });
            long have = Stored == null ? 0 : Stored.counter;
            if (have != expectedCounter) return Task.FromResult(new CloudPutResult { Status = CloudStatus.Conflict, Counter = have });
            int bytes = 0; foreach (CloudFile f in snapshot.files) bytes += (f.content ?? string.Empty).Length;
            if (bytes > CloudSaveService.MaxSnapshotBytes) return Task.FromResult(new CloudPutResult { Status = CloudStatus.TooLarge, Counter = have });
            Stored = snapshot;
            return Task.FromResult(new CloudPutResult { Status = CloudStatus.Ok, Counter = snapshot.counter });
        }
    }

    /// <summary>Used when no Cloud Save package is built in: every call reports Unavailable, so nothing syncs and nothing breaks.</summary>
    public sealed class DisabledCloudSave : ICloudSaveGateway
    {
        public Task<CloudGetResult> GetAsync() => Task.FromResult(new CloudGetResult { Status = CloudStatus.Unavailable });
        public Task<CloudPutResult> PutAsync(CloudSnapshot snapshot, long expectedCounter) => Task.FromResult(new CloudPutResult { Status = CloudStatus.Unavailable });
    }

    public sealed class MemoryCloudSyncStore : ICloudSyncStore
    {
        private CloudSyncState _s = new CloudSyncState();
        public CloudSyncState Load() => JsonUtility.FromJson<CloudSyncState>(JsonUtility.ToJson(_s));
        public void Save(CloudSyncState state) { _s = JsonUtility.FromJson<CloudSyncState>(JsonUtility.ToJson(state)); }
    }

    /// <summary>The sync bookkeeping file, one per local save slot (the guest and each account have their own).</summary>
    public sealed class FileCloudSyncStore : ICloudSyncStore
    {
        private readonly string _path;
        public FileCloudSyncStore(string slotKey)
        {
            string k = string.IsNullOrEmpty(slotKey) ? "guest" : slotKey;
            _path = Path.Combine(SaveSystem.RootDirectory, "cloud_sync_" + k + ".json");
        }

        public CloudSyncState Load()
        {
            try { if (File.Exists(_path)) return JsonUtility.FromJson<CloudSyncState>(File.ReadAllText(_path)) ?? new CloudSyncState(); } catch (Exception) { }
            return new CloudSyncState();
        }

        public void Save(CloudSyncState state)
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(_path)); File.WriteAllText(_path, JsonUtility.ToJson(state)); } catch (Exception) { }
        }
    }

    /// <summary>What never leaves the device in a snapshot and is never taken from one: Gems (the paid bucket lives on the server and the free one is the player's own), every VIP field, Dragon Relics (the tradeable
    /// currency) and Guild Contribution (the guild server will own it). The uploaded copy has these reset to their defaults, and a downloaded snapshot keeps THIS device's values for them, so a forged snapshot cannot inflate them. The local file is never changed by the
    /// stripping. Gold and Event Medals are soft client-side currencies and stay in the snapshot (a restore must not reset a player's Gold).</summary>
    public static class CloudSaveSanitizer
    {
        public static void CopyGuarded(PlayerProfile from, PlayerProfile to)
        {
            to.gems = from.gems;
            to.vipPlanId = from.vipPlanId;
            to.vipStartedUtcTicks = from.vipStartedUtcTicks;
            to.vipExpiresUtcTicks = from.vipExpiresUtcTicks;
            to.vipClaimsConsumed = from.vipClaimsConsumed;
            to.dragonRelics = from.dragonRelics;
            to.guildContribution = from.guildContribution;      // the guild server will own it
        }

        /// <summary>The profile JSON with the guarded fields at their defaults. Unreadable JSON is returned unchanged (nothing to leak).</summary>
        public static string Strip(string profileJson)
        {
            PlayerProfile p;
            try { p = JsonUtility.FromJson<PlayerProfile>(profileJson); } catch (Exception) { return profileJson; }
            if (p == null) return profileJson;
            CopyGuarded(new PlayerProfile(), p);
            return SaveSystem.Serialize(p);
        }
    }

    /// <summary>The real local files: the active slot's profile through SaveSystem (never edited here) and the side files next to it. Only names in <see cref="CloudSaveService.SyncedFiles"/> are ever read or written.</summary>
    public sealed class LocalCloudSaveFiles : ICloudSaveFiles
    {
        private static bool Allowed(string name) => Array.IndexOf(CloudSaveService.SyncedFiles, name) >= 0;

        private static string PathOf(string name) => name == CloudSaveService.ProfileFile ? SaveSystem.SavePath : ActiveSlotPaths.FileIn(name);      // CR-278: side files live in the active slot

        public Dictionary<string, string> Capture()
        {
            var d = new Dictionary<string, string>();
            if (SaveSystem.Exists) SaveSystem.Save(SaveSystem.CurrentProfile);      // the live profile may be ahead of its file
            foreach (string n in CloudSaveService.SyncedFiles)
            {
                try { string p = PathOf(n); if (File.Exists(p)) d[n] = n == CloudSaveService.ProfileFile ? CloudSaveSanitizer.Strip(File.ReadAllText(p)) : File.ReadAllText(p); } catch (Exception) { }
            }
            return d;
        }

        public bool IsPristine()
        {
            try
            {
                if (!SaveSystem.Exists) return true;
                return string.Equals(File.ReadAllText(SaveSystem.SavePath).Trim(), SaveSystem.Serialize(new PlayerProfile()).Trim(), StringComparison.Ordinal);
            }
            catch (Exception) { return false; }
        }

        public void Apply(IList<CloudFile> files)
        {
            foreach (CloudFile f in files)
            {
                if (f == null || !Allowed(f.name) || string.IsNullOrEmpty(f.content)) continue;
                if (f.name == CloudSaveService.ProfileFile)
                {
                    PlayerProfile p = SaveSystem.Deserialize(f.content, out SaveLoadStatus status);
                    if (status == SaveLoadStatus.Failed || status == SaveLoadStatus.RecoveredFromCorruption) continue;      // never replace a good save with an unreadable one
                    PlayerProfile live = SaveSystem.CurrentProfile;
                    CloudSaveSanitizer.CopyGuarded(live, p);      // Gems, VIP and Relics stay as this device has them
                    JsonUtility.FromJsonOverwrite(SaveSystem.Serialize(p), live);      // into the SAME object, so every screen holding the profile sees the downloaded progress
                    SaveSystem.Save(live);
                }
                else
                {
                    try { Directory.CreateDirectory(SaveSystem.RootDirectory); File.WriteAllText(PathOf(f.name), f.content); } catch (Exception) { }
                }
            }
        }

        public void Backup(Dictionary<string, string> files)
        {
            try
            {
                string dir = Path.Combine(SaveSystem.RootDirectory, "cloud_backup", DateTime.UtcNow.Ticks.ToString());
                Directory.CreateDirectory(dir);
                foreach (var kv in files) if (Allowed(kv.Key)) File.WriteAllText(Path.Combine(dir, kv.Key), kv.Value);
            }
            catch (Exception) { }
        }
    }

    /// <summary>Test double for the file side.</summary>
    public sealed class MemoryCloudSaveFiles : ICloudSaveFiles
    {
        public Dictionary<string, string> Files = new Dictionary<string, string>();
        public List<Dictionary<string, string>> Backups = new List<Dictionary<string, string>>();
        public Dictionary<string, string> Capture() => new Dictionary<string, string>(Files);
        public bool IsPristine() => !Files.ContainsKey(CloudSaveService.ProfileFile);
        public void Apply(IList<CloudFile> files) { foreach (CloudFile f in files) Files[f.name] = f.content; }
        public void Backup(Dictionary<string, string> files) { Backups.Add(new Dictionary<string, string>(files)); }
    }

#if MOD_CLOUD_SAVE
    /// <summary>Unity Cloud Save (com.unity.services.cloudsave) behind the gateway. The snapshot is
    /// one JSON string under the key "save_snapshot"; the write lock returned by the load is the optimistic-concurrency check, so a stale put is refused by the service itself.</summary>
    public sealed class UnityCloudSaveGateway : ICloudSaveGateway
    {
        private const string Key = "save_snapshot";
        private string _writeLock;
        private long _lockedCounter;

        public async Task<CloudGetResult> GetAsync()
        {
            try
            {
                var r = await MyriadOfDragons.Realm.NetworkTimeout.Run(Unity.Services.CloudSave.CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string> { Key }));      // MT-49: at most 8 s
                if (r == null) throw new TimeoutException("cloud save did not answer");
                if (!r.TryGetValue(Key, out var item)) { _writeLock = null; _lockedCounter = 0; return new CloudGetResult { Status = CloudStatus.NotFound }; }
                CloudSnapshot snap = JsonUtility.FromJson<CloudSnapshot>(item.Value.GetAs<string>());
                _writeLock = item.WriteLock; _lockedCounter = snap != null ? snap.counter : 0;
                return snap == null ? new CloudGetResult { Status = CloudStatus.NotFound } : new CloudGetResult { Status = CloudStatus.Ok, Snapshot = snap };
            }
            catch (Exception) { return new CloudGetResult { Status = CloudStatus.Offline }; }
        }

        public async Task<CloudPutResult> PutAsync(CloudSnapshot snapshot, long expectedCounter)
        {
            if (expectedCounter != _lockedCounter) return new CloudPutResult { Status = CloudStatus.Conflict, Counter = _lockedCounter };
            try
            {
                var item = new Unity.Services.CloudSave.Models.SaveItem(JsonUtility.ToJson(snapshot), _writeLock);
                if (await MyriadOfDragons.Realm.NetworkTimeout.Run(Unity.Services.CloudSave.CloudSaveService.Instance.Data.Player.SaveAsync(new Dictionary<string, Unity.Services.CloudSave.Models.SaveItem> { { Key, item } })) == null) throw new TimeoutException("cloud save did not answer");      // MT-49: at most 8 s
                _lockedCounter = snapshot.counter;
                return new CloudPutResult { Status = CloudStatus.Ok, Counter = snapshot.counter };
            }
            catch (Exception) { return new CloudPutResult { Status = CloudStatus.Offline }; }      // includes a stale write lock; the next sync re-reads
        }
    }
#endif
}
