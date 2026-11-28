using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace MyriadOfDragons.Account
{
    /// <summary>One named file inside a snapshot (the profile JSON or a side file).</summary>
    [Serializable]
    public class CloudFile
    {
        public string name;
        public string content;
    }

    /// <summary>What the conflict and restore screens show about one side. Cosmetic only: it is read from the same JSON, never trusted for anything.</summary>
    [Serializable]
    public class SaveSummary
    {
        public int level;
        public int gold;
        public string chapter;          // "Chapter 2", from the highest unlocked stage id
        public long lastPlayedUtcTicks;
    }

    /// <summary>A versioned, hashed copy of the synced files. <see cref="counter"/> only ever goes up across uploads for one account.</summary>
    [Serializable]
    public class CloudSnapshot
    {
        public int formatVersion = 1;
        public long counter;
        public string hash;
        public string deviceId;
        public long savedUtcTicks;
        public SaveSummary summary = new SaveSummary();
        public List<CloudFile> files = new List<CloudFile>();
    }

    public enum CloudStatus { Ok, NotFound, Conflict, Offline, TooLarge, Unavailable }

    public sealed class CloudGetResult
    {
        public CloudStatus Status;
        public CloudSnapshot Snapshot;
    }

    public sealed class CloudPutResult
    {
        public CloudStatus Status;
        public long Counter;      // the counter the cloud now holds (Ok), or holds already (Conflict)
    }

    /// <summary>The Cloud Save gateway. The put is optimistic: it only succeeds when the cloud counter still equals <c>expectedCounter</c> (0 = nothing stored yet), otherwise Conflict.</summary>
    public interface ICloudSaveGateway
    {
        Task<CloudGetResult> GetAsync();
        Task<CloudPutResult> PutAsync(CloudSnapshot snapshot, long expectedCounter);
    }

    /// <summary>Local file access for the sync set, behind an interface so the rules are testable without a disk.</summary>
    public interface ICloudSaveFiles
    {
        /// <summary>The synced files that exist now, name to content.</summary>
        Dictionary<string, string> Capture();
        /// <summary>True when there is no real progress here (no profile file, or the untouched default).</summary>
        bool IsPristine();
        /// <summary>Writes the cloud files over the local ones and reloads them.</summary>
        void Apply(IList<CloudFile> files);
        /// <summary>Keeps a copy of what is about to be replaced.</summary>
        void Backup(Dictionary<string, string> files);
    }

    /// <summary>Sync bookkeeping, kept in its own small file (PlayerProfile is frozen).</summary>
    [Serializable]
    public class CloudSyncState
    {
        public string deviceId;
        public long localCounter;             // bumps each time the local content is seen to have changed
        public string localHash;              // the content hash last seen locally
        public string ancestorHash;           // the hash both sides agreed on at the last sync ("" = never synced)
        public long ancestorCounter;          // the cloud counter at that point
        public long lastSyncedUtcTicks;
        public long lastAttemptUtcTicks;
        public long localChangedUtcTicks;      // when the local content was last seen to change (the 'last played' shown for this device)
        public bool dirty;                    // a local change not yet uploaded (the offline queue: the snapshot is rebuilt from the files)
    }

    public interface ICloudSyncStore
    {
        CloudSyncState Load();
        void Save(CloudSyncState state);
    }

    public enum SyncReason { Tick, Pause, Manual }

    public enum SyncOutcome { InSync, Uploaded, Downloaded, Conflict, Throttled, Offline, TooLarge, Unavailable, NothingToSync }

    public enum ConflictChoice { UseThisDevice, UseCloud }

    /// <summary>The two sides of an unresolved conflict, for the choice screen.</summary>
    public sealed class SyncConflict
    {
        public SaveSummary ThisDevice;
        public SaveSummary Cloud;
    }

    /// <summary>What a new device is offered after sign-in when the cloud already holds progress.</summary>
    public sealed class RestoreOffer
    {
        public SaveSummary Cloud;
        public SaveSummary ThisDevice;     // null when this device is pristine
        public bool ThisDeviceIsPristine;
        public bool SameAsDevice;          // the cloud copy is identical to what this device has: nothing to offer
    }
}
