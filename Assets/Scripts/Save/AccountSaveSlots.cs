using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace MyriadOfDragons.Save
{
    public enum AccountActivationStatus
    {
        /// <summary>The account's existing local slot is now active.</summary>
        Activated,
        /// <summary>A new, empty slot was created for this account and is now active.</summary>
        ActivatedFresh,
        /// <summary>Nothing changed; the player chose to stay on the guest save.</summary>
        StayedGuest,
        /// <summary>The account has no slot yet but this device holds unclaimed guest progress.
        /// Nothing changed; the caller must ask, then call ConfirmLinkGuest or DeclineLinkStartFresh.</summary>
        NeedsGuestLinkConfirmation,
        /// <summary>The account already has a slot AND this device holds unclaimed guest progress.
        /// Nothing changed and nothing is merged; the caller must call ResolveConflict.</summary>
        Conflict,
        InvalidAccount,
        Failed,
    }

    public enum AccountConflictChoice
    {
        /// <summary>Switch to the account's existing slot. The guest file is left untouched and is not
        /// offered for linking again.</summary>
        UseAccountSlot,
        /// <summary>Stay on the guest save for now. Nothing is recorded.</summary>
        KeepGuest,
    }

    public sealed class AccountActivationResult
    {
        public AccountActivationStatus Status;
        public string SlotKey = string.Empty;
        public string Message = string.Empty;
    }

    [Serializable]
    internal sealed class SlotRecord
    {
        public string slotKey;
        public string origin;
        public string createdUtc;
    }

    [Serializable]
    internal sealed class SlotIndex
    {
        public int formatVersion = 1;
        /// <summary>0 = Unclaimed, 1 = Claimed (migrated into an account slot), 2 = Declined.</summary>
        public int guestDisposition;
        public string guestClaimedBySlotKey = string.Empty;
        public List<SlotRecord> slots = new List<SlotRecord>();

        public SlotRecord Find(string key)
        {
            if (slots == null || string.IsNullOrEmpty(key)) return null;
            foreach (SlotRecord s in slots)
                if (s != null && string.Equals(s.slotKey, key, StringComparison.Ordinal)) return s;
            return null;
        }
    }

    [Serializable]
    internal sealed class SlotPointer
    {
        public int formatVersion = 1;
        public string activeSlotKey = string.Empty;
    }

    [Serializable]
    internal sealed class SlotJournal
    {
        public int formatVersion = 1;
        public string op = string.Empty;
        public string slotKey = string.Empty;
    }

    [Serializable]
    internal sealed class SlotMeta
    {
        public int formatVersion = 1;
        public string slotKey = string.Empty;
    }

    /// <summary>
    /// Per-account local save slots.
    ///
    /// Layout under <see cref="SaveSystem.RootDirectory"/>:
    ///   player_profile.json                 legacy guest save, never moved, renamed or rewritten here
    ///   active_slot.json                    which slot is active (absent or empty = guest)
    ///   account_links.json                  which slots exist and what became of the guest save
    ///   slot_journal.json                   in-flight link/create/delete, present only mid-operation
    ///   slots/&lt;key&gt;/player_profile.json    one account's save
    ///   slots/&lt;key&gt;/slot_meta.json         written LAST; a slot without it is not valid
    ///   slots/_quarantine/                  unknown or damaged slot directories, moved aside not deleted
    ///
    /// &lt;key&gt; is the SHA-256 of "mod-slot-v1\n{environment}\n{accountId}": collision-safe, never a raw
    /// path fragment, and a different project environment can never address the same slot. The account
    /// id must be the stable authenticated id (letters, digits, '.', '_', '-'), so an email address
    /// or a token is rejected rather than hashed.
    ///
    /// Every operation that spans several writes is journaled and each step is idempotent, so a crash
    /// at any write boundary is repaired the next time this class resolves the active slot. The
    /// guest-to-account association is written before the active pointer moves, so the player never
    /// ends up on an account slot that the index does not know about.
    /// </summary>
    public static class AccountSaveSlots
    {
        public const string PointerFileName = "active_slot.json";
        public const string IndexFileName = "account_links.json";
        public const string JournalFileName = "slot_journal.json";
        public const string MetaFileName = "slot_meta.json";
        public const string SlotsDirectoryName = "slots";
        public const string QuarantineDirectoryName = "_quarantine";

        private const string OpNew = "new";
        private const string OpDelete = "delete";
        private const string OriginGuest = "guest_migrated";
        private const string OriginFresh = "fresh";

        private const int GuestUnclaimed = 0;
        private const int GuestClaimed = 1;
        private const int GuestDeclined = 2;

        private static string _resolvedRoot;
        private static string _activeKey = string.Empty;
        private static Action<string> _faultHook;

        /// <summary>Raised after the active slot changed and the in-memory profile was cleared. Anything
        /// holding a profile reference must drop it and re-read SaveManager.SaveData.</summary>
        public static event Action ActiveProfileChanged;

        /// <summary>Empty string = the guest save.</summary>
        public static string ActiveSlotKey
        {
            get
            {
                EnsureResolved();
                return _activeKey;
            }
        }

        public static bool IsGuestActive => ActiveSlotKey.Length == 0;

        // ---------- Identity ----------

        public static bool IsValidAccountId(string accountId)
        {
            if (string.IsNullOrEmpty(accountId) || accountId.Length > 128) return false;
            foreach (char c in accountId)
            {
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')
                          || c == '-' || c == '_' || c == '.';
                if (!ok) return false;
            }

            return true;
        }

        public static bool IsValidEnvironment(string environment)
        {
            if (string.IsNullOrEmpty(environment) || environment.Length > 64) return false;
            foreach (char c in environment)
            {
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')
                          || c == '-' || c == '_' || c == '.';
                if (!ok) return false;
            }

            return true;
        }

        /// <summary>Null when the account id or environment is not acceptable.</summary>
        public static string SlotKeyFor(string accountId, string environment)
        {
            if (!IsValidAccountId(accountId) || !IsValidEnvironment(environment)) return null;
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes("mod-slot-v1\n" + environment + "\n" + accountId));
                var sb = new StringBuilder(64);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public static bool IsWellFormedKey(string key)
        {
            if (string.IsNullOrEmpty(key) || key.Length != 64) return false;
            foreach (char c in key)
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            return true;
        }

        // ---------- Paths ----------

        private static string Root => SaveSystem.RootDirectory;

        private static string SlotsRoot(string root) => Path.Combine(root, SlotsDirectoryName);

        private static string SlotDirectory(string root, string key) => Path.Combine(SlotsRoot(root), key);

        public static string SlotDirectoryFor(string key) => SlotDirectory(Root, key);

        internal static string ActiveDirectory()
        {
            EnsureResolved();
            return _activeKey.Length == 0 ? Root : SlotDirectory(Root, _activeKey);
        }

        private static string GuestProfilePath(string root) => Path.Combine(root, SaveSystem.SaveFileName);

        // ---------- Resolution and recovery ----------

        private static void EnsureResolved()
        {
            string root = Root;
            if (string.Equals(_resolvedRoot, root, StringComparison.Ordinal)) return;
            _resolvedRoot = root;
            _activeKey = string.Empty;
            try
            {
                RecoverPending(root);
                _activeKey = ReadValidatedPointer(root);
            }
            catch (IOException e)
            {
                Debug.LogWarning($"AccountSaveSlots: could not resolve the active slot ({e.Message}); using the guest save.");
                _activeKey = string.Empty;
            }
            catch (UnauthorizedAccessException e)
            {
                Debug.LogWarning($"AccountSaveSlots: could not resolve the active slot ({e.Message}); using the guest save.");
                _activeKey = string.Empty;
            }
        }

        /// <summary>Repairs any interrupted link/create/delete and quarantines slot directories that
        /// do not belong. Safe to call repeatedly.</summary>
        public static void RecoverPendingForTests() => RecoverPending(Root);

        private static void RecoverPending(string root)
        {
            SlotJournal journal = ReadJournal(root);
            if (journal != null)
            {
                if (journal.op == OpNew)
                {
                    SlotIndex index = ReadIndex(root);
                    if (IsWellFormedKey(journal.slotKey) && index.Find(journal.slotKey) != null
                        && IsValidSlot(root, journal.slotKey))
                    {
                        // The association was committed before the crash: finish the switch.
                        WritePointer(root, journal.slotKey);
                    }
                    // Otherwise nothing was committed: the guest save is untouched and any partial
                    // slot is swept up below as unknown.
                }
                else if (journal.op == OpDelete && IsWellFormedKey(journal.slotKey))
                {
                    CompleteDelete(root, journal.slotKey);
                }

                ClearJournal(root);
            }

            QuarantineUnknownSlots(root, journal);
        }

        private static string ReadValidatedPointer(string root)
        {
            SlotPointer pointer = ReadJson<SlotPointer>(PointerPath(root), "pointer", out bool exists);
            if (!exists || pointer == null || string.IsNullOrEmpty(pointer.activeSlotKey)) return string.Empty;

            string key = pointer.activeSlotKey;
            SlotIndex index = ReadIndex(root);
            if (IsWellFormedKey(key) && index.Find(key) != null && IsValidSlot(root, key)) return key;

            // A pointer to a slot that is missing, unindexed or damaged must never select anything:
            // fall back to the guest save and clear the pointer so the next boot does not repeat this.
            Debug.LogWarning("AccountSaveSlots: the active slot pointer named an unknown or damaged slot; using the guest save.");
            QuarantineFile(PointerPath(root));
            return string.Empty;
        }

        // ---------- Public operations ----------

        public static AccountActivationResult ActivateForAccount(string accountId, string environment)
        {
            string key = SlotKeyFor(accountId, environment);
            if (key == null) return Result(AccountActivationStatus.InvalidAccount, null, "Account id or environment is not valid.");

            try
            {
                EnsureResolved();
                string root = Root;
                SlotIndex index = ReadIndex(root);
                bool slotExists = index.Find(key) != null && IsValidSlot(root, key);
                bool guestUnclaimed = index.guestDisposition == GuestUnclaimed && HasGuestProgress(root);

                if (slotExists)
                {
                    if (guestUnclaimed)
                        return Result(AccountActivationStatus.Conflict, key,
                            "This account already has progress on this device and a guest save also exists. Nothing was merged.");
                    return SwitchActive(key, flush: true)
                        ? Result(AccountActivationStatus.Activated, key, string.Empty)
                        : Result(AccountActivationStatus.Failed, key, "Could not save the current profile before switching.");
                }

                if (guestUnclaimed)
                    return Result(AccountActivationStatus.NeedsGuestLinkConfirmation, key,
                        "A guest save exists on this device. Confirm to link it to this account, or start fresh.");

                return CommitNewSlot(key, OriginFresh, declineGuest: false);
            }
            catch (IOException e)
            {
                return Result(AccountActivationStatus.Failed, key, e.Message);
            }
            catch (UnauthorizedAccessException e)
            {
                return Result(AccountActivationStatus.Failed, key, e.Message);
            }
        }

        /// <summary>The one-time migration of the guest save into a new account slot. Requires explicit
        /// confirmation from the caller; refuses when the account already has a slot (that is a
        /// conflict, never a merge) or when there is no unclaimed guest save.</summary>
        public static AccountActivationResult ConfirmLinkGuest(string accountId, string environment)
        {
            string key = SlotKeyFor(accountId, environment);
            if (key == null) return Result(AccountActivationStatus.InvalidAccount, null, "Account id or environment is not valid.");

            try
            {
                EnsureResolved();
                string root = Root;
                SlotIndex index = ReadIndex(root);
                if (index.Find(key) != null && IsValidSlot(root, key))
                    return Result(AccountActivationStatus.Conflict, key,
                        "This account already has a slot; the guest save was not merged.");
                if (index.guestDisposition != GuestUnclaimed || !HasGuestProgress(root))
                    return Result(AccountActivationStatus.Failed, key, "There is no unclaimed guest save to link.");
                return CommitNewSlot(key, OriginGuest, declineGuest: false);
            }
            catch (IOException e)
            {
                return Result(AccountActivationStatus.Failed, key, e.Message);
            }
            catch (UnauthorizedAccessException e)
            {
                return Result(AccountActivationStatus.Failed, key, e.Message);
            }
        }

        /// <summary>Create a fresh account slot and leave the guest save alone (it is marked declined so it
        /// is not offered again).</summary>
        public static AccountActivationResult DeclineLinkStartFresh(string accountId, string environment)
        {
            string key = SlotKeyFor(accountId, environment);
            if (key == null) return Result(AccountActivationStatus.InvalidAccount, null, "Account id or environment is not valid.");

            try
            {
                EnsureResolved();
                string root = Root;
                SlotIndex index = ReadIndex(root);
                if (index.Find(key) != null && IsValidSlot(root, key))
                    return Result(AccountActivationStatus.Conflict, key, "This account already has a slot.");
                return CommitNewSlot(key, OriginFresh, declineGuest: true);
            }
            catch (IOException e)
            {
                return Result(AccountActivationStatus.Failed, key, e.Message);
            }
            catch (UnauthorizedAccessException e)
            {
                return Result(AccountActivationStatus.Failed, key, e.Message);
            }
        }

        public static AccountActivationResult ResolveConflict(string accountId, string environment, AccountConflictChoice choice)
        {
            string key = SlotKeyFor(accountId, environment);
            if (key == null) return Result(AccountActivationStatus.InvalidAccount, null, "Account id or environment is not valid.");
            if (choice == AccountConflictChoice.KeepGuest)
                return Result(AccountActivationStatus.StayedGuest, key, string.Empty);

            try
            {
                EnsureResolved();
                string root = Root;
                SlotIndex index = ReadIndex(root);
                if (index.Find(key) == null || !IsValidSlot(root, key))
                    return Result(AccountActivationStatus.Failed, key, "This account has no slot to switch to.");

                // Record the decision first, then move the pointer. A crash between the two leaves the
                // guest declined and the pointer unmoved, and the next activation simply switches.
                if (index.guestDisposition == GuestUnclaimed)
                {
                    index.guestDisposition = GuestDeclined;
                    WriteIndex(root, index);
                }

                return SwitchActive(key, flush: true)
                    ? Result(AccountActivationStatus.Activated, key, string.Empty)
                    : Result(AccountActivationStatus.Failed, key, "Could not save the current profile before switching.");
            }
            catch (IOException e)
            {
                return Result(AccountActivationStatus.Failed, key, e.Message);
            }
            catch (UnauthorizedAccessException e)
            {
                return Result(AccountActivationStatus.Failed, key, e.Message);
            }
        }

        /// <summary>Sign-out: save the account profile, make the guest save active, drop the in-memory profile.</summary>
        public static bool ReturnToGuest()
        {
            try
            {
                EnsureResolved();
                if (_activeKey.Length == 0) return true;
                return SwitchActive(string.Empty, flush: true);
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>Removes this account's local slot. The guest save is never touched. If the slot was
        /// active the guest save becomes active and the account's in-memory profile is discarded, not saved.</summary>
        public static bool DeleteAccountSlot(string accountId, string environment)
        {
            string key = SlotKeyFor(accountId, environment);
            if (key == null) return false;

            try
            {
                EnsureResolved();
                string root = Root;
                WriteJournal(root, OpDelete, key);
                bool wasActive = string.Equals(_activeKey, key, StringComparison.Ordinal);
                CompleteDelete(root, key);
                if (wasActive)
                {
                    _activeKey = string.Empty;
                    SaveSystem.ClearCurrentProfileForSwitch();
                    ActiveProfileChanged?.Invoke();
                }

                ClearJournal(root);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        // ---------- Operation internals ----------

        private static AccountActivationResult CommitNewSlot(string key, string origin, bool declineGuest)
        {
            string root = Root;

            // Flush first: when migrating the guest save the copy below must include anything the
            // running session has not written yet.
            if (!SaveSystem.FlushCurrentProfile())
                return Result(AccountActivationStatus.Failed, key, "Could not save the current profile before switching.");

            WriteJournal(root, OpNew, key);

            SlotIndex index = ReadIndex(root);
            string slotDir = SlotDirectory(root, key);
            // An unindexed directory already at this key is leftover from an interrupted attempt. Move it
            // aside rather than delete it: the retry then starts from a clean copy and nothing is lost.
            if (Directory.Exists(slotDir) && index.Find(key) == null)
                MoveToQuarantine(root, slotDir);
            Directory.CreateDirectory(slotDir);

            if (origin == OriginGuest)
            {
                byte[] guestBytes = File.ReadAllBytes(GuestProfilePath(root));
                WriteAtomic(Path.Combine(slotDir, SaveSystem.SaveFileName), guestBytes, "slot_profile");
            }

            // Meta last: a slot directory without it is not a valid slot.
            WriteJson(Path.Combine(slotDir, MetaFileName), new SlotMeta { slotKey = key }, "slot_meta");

            if (index.Find(key) == null)
                index.slots.Add(new SlotRecord { slotKey = key, origin = origin, createdUtc = DateTime.UtcNow.ToString("o") });
            if (origin == OriginGuest)
            {
                index.guestDisposition = GuestClaimed;
                index.guestClaimedBySlotKey = key;
            }
            else if (declineGuest && index.guestDisposition == GuestUnclaimed && HasGuestProgress(root))
            {
                index.guestDisposition = GuestDeclined;
            }

            WriteIndex(root, index);

            if (!SwitchActive(key, flush: false))
                return Result(AccountActivationStatus.Failed, key, "Could not switch to the new slot.");

            ClearJournal(root);
            return Result(origin == OriginGuest ? AccountActivationStatus.Activated : AccountActivationStatus.ActivatedFresh,
                key, string.Empty);
        }

        /// <summary>Moves the active pointer, then clears the in-memory profile so the next read reloads
        /// from the new slot. The pointer write is the commit of the switch.</summary>
        private static bool SwitchActive(string newKey, bool flush)
        {
            if (string.Equals(_activeKey, newKey, StringComparison.Ordinal)) return true;
            if (flush && !SaveSystem.FlushCurrentProfile()) return false;

            WritePointer(Root, newKey);
            _activeKey = newKey;
            SaveSystem.ClearCurrentProfileForSwitch();
            ActiveProfileChanged?.Invoke();
            return true;
        }

        private static void CompleteDelete(string root, string key)
        {
            SlotPointer pointer = ReadJson<SlotPointer>(PointerPath(root), "pointer", out bool pointerExists);
            if (pointerExists && pointer != null && string.Equals(pointer.activeSlotKey, key, StringComparison.Ordinal))
                WritePointer(root, string.Empty);

            SlotIndex index = ReadIndex(root);
            if (index.Find(key) != null)
            {
                index.slots.RemoveAll(s => s != null && string.Equals(s.slotKey, key, StringComparison.Ordinal));
                WriteIndex(root, index);
            }

            string dir = SlotDirectory(root, key);
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
            Fault("slot_deleted");
        }

        private static bool HasGuestProgress(string root)
        {
            string path = GuestProfilePath(root);
            if (!File.Exists(path)) return false;
            try
            {
                SaveSystem.Deserialize(File.ReadAllText(path, Encoding.UTF8), out SaveLoadStatus status);
                return status == SaveLoadStatus.Loaded;
            }
            catch (IOException)
            {
                return false;
            }
        }

        private static bool IsValidSlot(string root, string key)
        {
            if (!IsWellFormedKey(key)) return false;
            string metaPath = Path.Combine(SlotDirectory(root, key), MetaFileName);
            if (!File.Exists(metaPath)) return false;
            try
            {
                SlotMeta meta = JsonUtility.FromJson<SlotMeta>(File.ReadAllText(metaPath, Encoding.UTF8));
                return meta != null && string.Equals(meta.slotKey, key, StringComparison.Ordinal);
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        private static void QuarantineUnknownSlots(string root, SlotJournal journal)
        {
            string slots = SlotsRoot(root);
            if (!Directory.Exists(slots)) return;
            SlotIndex index = ReadIndex(root);

            foreach (string dir in Directory.GetDirectories(slots))
            {
                string name = Path.GetFileName(dir);
                if (string.Equals(name, QuarantineDirectoryName, StringComparison.Ordinal)) continue;

                bool known = IsWellFormedKey(name) && index.Find(name) != null && IsValidSlot(root, name);
                if (known) continue;

                MoveToQuarantine(root, dir);
            }
        }

        private static void MoveToQuarantine(string root, string dir)
        {
            string name = Path.GetFileName(dir);
            string quarantine = Path.Combine(SlotsRoot(root), QuarantineDirectoryName);
            Directory.CreateDirectory(quarantine);
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
            string target = Path.Combine(quarantine, name + "." + stamp);
            for (int i = 1; Directory.Exists(target); i++) target = Path.Combine(quarantine, name + "." + stamp + "-" + i);
            Directory.Move(dir, target);
            Debug.LogWarning($"AccountSaveSlots: slot directory '{name}' is not a known valid slot and was moved to {target}.");
        }

        // ---------- Index / pointer / journal files ----------

        private static string PointerPath(string root) => Path.Combine(root, PointerFileName);

        private static string IndexPath(string root) => Path.Combine(root, IndexFileName);

        private static string JournalPath(string root) => Path.Combine(root, JournalFileName);

        private static SlotIndex ReadIndex(string root)
        {
            SlotIndex index = ReadJson<SlotIndex>(IndexPath(root), "index", out bool exists);
            if (index != null && index.slots != null) return index;
            if (!exists) return new SlotIndex();

            // The index was unreadable and has been set aside. Rebuild from the slots that prove
            // themselves valid; the guest save becomes unclaimed again, which at worst asks the player
            // once more and never merges anything.
            var rebuilt = new SlotIndex();
            string slots = SlotsRoot(root);
            if (Directory.Exists(slots))
            {
                foreach (string dir in Directory.GetDirectories(slots))
                {
                    string name = Path.GetFileName(dir);
                    if (IsValidSlot(root, name))
                        rebuilt.slots.Add(new SlotRecord { slotKey = name, origin = "rebuilt", createdUtc = string.Empty });
                }
            }

            // Persist it now. Otherwise the next read sees no index file at all and would treat every
            // surviving slot as unknown.
            WriteIndex(root, rebuilt);
            return rebuilt;
        }

        private static void WriteIndex(string root, SlotIndex index) => WriteJson(IndexPath(root), index, "association");

        private static void WritePointer(string root, string key) =>
            WriteJson(PointerPath(root), new SlotPointer { activeSlotKey = key ?? string.Empty }, "pointer");

        private static SlotJournal ReadJournal(string root)
        {
            SlotJournal journal = ReadJson<SlotJournal>(JournalPath(root), "journal", out bool exists);
            if (!exists || journal == null || string.IsNullOrEmpty(journal.op)) return null;
            return journal;
        }

        private static void WriteJournal(string root, string op, string key) =>
            WriteJson(JournalPath(root), new SlotJournal { op = op, slotKey = key }, "journal");

        private static void ClearJournal(string root)
        {
            string path = JournalPath(root);
            if (File.Exists(path)) File.Delete(path);
            Fault("journal_cleared");
        }

        /// <summary>Reads a small JSON state file. A file that exists but cannot be parsed is moved
        /// aside (never overwritten) and reported as existing-but-unusable (null with exists=true).</summary>
        private static T ReadJson<T>(string path, string label, out bool exists) where T : class
        {
            exists = File.Exists(path);
            if (!exists) return null;
            try
            {
                T value = JsonUtility.FromJson<T>(File.ReadAllText(path, Encoding.UTF8));
                if (value != null) return value;
            }
            catch (ArgumentException)
            {
            }

            Debug.LogWarning($"AccountSaveSlots: the {label} file at {path} could not be read and was set aside.");
            QuarantineFile(path);
            return null;
        }

        private static void QuarantineFile(string path)
        {
            if (!File.Exists(path)) return;
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
            string target = path + ".corrupt-" + stamp;
            for (int i = 1; File.Exists(target); i++) target = path + ".corrupt-" + stamp + "-" + i;
            File.Move(path, target);
        }

        // ---------- Atomic writes and the crash hook ----------

        private static void WriteJson(string path, object value, string stage) =>
            WriteAtomic(path, new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(value, true)), stage);

        /// <summary>Write-then-swap. Fires "&lt;stage&gt;:temp" after the temp file exists and "&lt;stage&gt;" after the swap
        /// so tests can stop the process at either side of every commit point.</summary>
        private static void WriteAtomic(string path, byte[] bytes, string stage)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllBytes(temp, bytes);
            Fault(stage + ":temp");

            if (File.Exists(path))
            {
                try
                {
                    File.Replace(temp, path, destinationBackupFileName: null);
                }
                catch (IOException)
                {
                    File.Delete(path);
                    File.Move(temp, path);
                }
            }
            else
            {
                File.Move(temp, path);
            }

            Fault(stage);
        }

        private static void Fault(string stage) => _faultHook?.Invoke(stage);

        /// <summary>Every point at which a link/create can be interrupted, in order.</summary>
        public static readonly string[] CrashStagesForTests =
        {
            "journal:temp", "journal",
            "slot_profile:temp", "slot_profile",
            "slot_meta:temp", "slot_meta",
            "association:temp", "association",
            "pointer:temp", "pointer",
            "journal_cleared",
        };

        /// <summary>Every point at which an account-slot delete can be interrupted, in order.</summary>
        public static readonly string[] DeleteCrashStagesForTests =
        {
            "journal:temp", "journal",
            "pointer:temp", "pointer",
            "association:temp", "association",
            "slot_deleted",
            "journal_cleared",
        };

        public static void SetFaultHookForTests(Action<string> hook) => _faultHook = hook;

        /// <summary>Forgets cached resolution, as a freshly started process would.</summary>
        public static void SimulateProcessRestartForTests()
        {
            _resolvedRoot = null;
            _activeKey = string.Empty;
            SaveSystem.ResetCurrentProfileForTests();
        }

        private static AccountActivationResult Result(AccountActivationStatus status, string key, string message) =>
            new AccountActivationResult { Status = status, SlotKey = key ?? string.Empty, Message = message ?? string.Empty };
    }
}
