using System;
using System.IO;
using UnityEngine;

namespace MyriadOfDragons.Metagame
{
    /// <summary>Closed-test-only local backend state. It is deliberately separate from PlayerProfile and SaveSystem.</summary>
    [Serializable]
    public sealed class LocalSandboxState
    {
        public int schema = 1;
        public int seed = 31104;
        public long revision = 1;

        /// <summary>Guild membership of the sandbox player. <see cref="GuildSeeded"/> (0, the default of a file with no guild fields) keeps the seeded sandbox guild;
        /// the others come from the Create / Join / Leave flow of the Guild Hall. Fields added without a schema bump: an older file reads as the default.</summary>
        public const int GuildSeeded = 0, GuildNone = 1, GuildCreated = 2, GuildJoined = 3;
        public const int GuildNameMin = 3, GuildNameMax = 16;
        public int guildMode = GuildSeeded;
        public string guildName = string.Empty;
        public int guildCrest;
        public int guildJoinedIndex = -1;
        public MyriadOfDragons.Empire.GuildResearchSession guildResearch = new MyriadOfDragons.Empire.GuildResearchSession();
        /// <summary>P2676: the one-time starter Guild Contribution of the sandbox guild was granted (see GuildResearchSandbox.StarterContribution). Sidecar only; never in the PlayerProfile.</summary>
        public bool guildStarterGranted;
        public string dailyLoginClaimUtcDate = string.Empty;
        public System.Collections.Generic.List<string> claimedMailAttachmentIds = new System.Collections.Generic.List<string>();

        /// <summary>True when the player is in a guild of their own making or choosing (not the seeded one).</summary>
        [NonSerialized] private bool guildDirty;

        public bool HasChosenGuild => guildMode == GuildCreated || guildMode == GuildJoined;
        public bool HasNoGuild => guildMode == GuildNone;

        /// <summary>The rank the Guild Hall shows for this player: R5 for the creator, R1 for a joiner, 0 for the seeded guild (its own ranks apply).</summary>
        public int GuildRank => guildMode == GuildCreated ? 5 : guildMode == GuildJoined ? 1 : 0;

        /// <summary>A name is valid when, trimmed, it is 3 to 16 characters.</summary>
        public static bool IsValidGuildName(string name)
        {
            int n = (name ?? string.Empty).Trim().Length;
            return n >= GuildNameMin && n <= GuildNameMax;
        }

        public bool CreateGuild(string name, int crest)
        {
            if (!IsValidGuildName(name)) return false;
            guildMode = GuildCreated; guildName = name.Trim(); guildCrest = Mathf.Max(0, crest); guildJoinedIndex = -1;
            guildDirty = true;
            return true;
        }

        public void JoinGuild(int seededIndex, string name, int crest)
        {
            guildMode = GuildJoined; guildName = name ?? string.Empty; guildCrest = Mathf.Max(0, crest); guildJoinedIndex = seededIndex;
            guildDirty = true;
        }

        public void LeaveGuild()
        {
            guildMode = GuildNone; guildName = string.Empty; guildCrest = 0; guildJoinedIndex = -1;
            guildDirty = true;
        }

        // CR-572: the Guild Expedition sandbox state, device only (no PlayerProfile, no save shape). Fields added without a schema bump: an older file reads the defaults.
        // Attempts are keyed by UTC day (3 a day, banked up to 6); points, scored objectives and claimed milestones by ISO week.
        public string expAttemptDay = string.Empty;
        public int expAttempts;
        public string expWeek = string.Empty;
        public int expPoints;
        public System.Collections.Generic.List<string> expScored = new System.Collections.Generic.List<string>();
        public System.Collections.Generic.List<int> expClaimed = new System.Collections.Generic.List<int>();
        [NonSerialized] private bool expDirty;
        /// <summary>Marks the expedition fields as changed by THIS copy, so <see cref="Save"/> keeps them instead of the ones on disk.</summary>
        public void MarkExpeditionDirty() { expDirty = true; }

        private static string FilePath => Path.Combine(Application.persistentDataPath, "closed_test_sandbox.json");

        public static LocalSandboxState Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    LocalSandboxState loaded = JsonUtility.FromJson<LocalSandboxState>(File.ReadAllText(FilePath));
                    if (loaded != null && loaded.schema == 1) return loaded;
                }
            }
            catch (Exception) { }
            return new LocalSandboxState();
        }

        public void Save()
        {
            try
            {
                // Another holder of this state (the world-map sandbox) saves its own copy: unless THIS copy changed the guild, keep the guild fields already on disk.
                if (!guildDirty && File.Exists(FilePath))
                {
                    LocalSandboxState disk = JsonUtility.FromJson<LocalSandboxState>(File.ReadAllText(FilePath));
                    if (disk != null && !expDirty) { expAttemptDay = disk.expAttemptDay ?? string.Empty; expAttempts = disk.expAttempts; expWeek = disk.expWeek ?? string.Empty; expPoints = disk.expPoints; expScored = disk.expScored ?? new System.Collections.Generic.List<string>(); expClaimed = disk.expClaimed ?? new System.Collections.Generic.List<int>(); }      // CR-572: another holder saving its own copy must not wipe the expedition state
                    if (disk != null) { guildMode = disk.guildMode; guildName = disk.guildName ?? string.Empty; guildCrest = disk.guildCrest; guildJoinedIndex = disk.guildJoinedIndex; }
                }
                File.WriteAllText(FilePath, JsonUtility.ToJson(this));
            }
            catch (Exception) { }
        }

        public bool HasDailyLoginClaim(string utcDay) => !string.IsNullOrEmpty(utcDay) && string.Equals(dailyLoginClaimUtcDate, utcDay, System.StringComparison.Ordinal);
        public void RecordDailyLoginClaim(string utcDay) { dailyLoginClaimUtcDate = utcDay ?? string.Empty; Save(); }
        public bool HasMailAttachmentClaim(string attachmentId) => !string.IsNullOrEmpty(attachmentId) && claimedMailAttachmentIds != null && claimedMailAttachmentIds.Contains(attachmentId);
        public void RecordMailAttachmentClaim(string attachmentId) { if (string.IsNullOrEmpty(attachmentId)) return; if (claimedMailAttachmentIds == null) claimedMailAttachmentIds = new System.Collections.Generic.List<string>(); if (!claimedMailAttachmentIds.Contains(attachmentId)) claimedMailAttachmentIds.Add(attachmentId); Save(); }
    }
}
