using System;
using System.IO;
using MyriadOfDragons.Save;
using UnityEngine;

namespace MyriadOfDragons.Social
{
    /// <summary>MT-45: before a player can post their first chat message (and, when player mail exists, send mail) they accept the community rules once. The answer is stored per account (the active save slot's folder, a side file, never the profile). Declining changes nothing: chat stays read-only
    /// (reading, blocking and reporting still work). A new rules version asks again. In EditMode (no Play session) the gate is not enforced unless a test turns it on, so existing chat tests keep posting.</summary>
    public static class CommunityRulesGate
    {
        public const int CurrentVersion = 1;
        public const string FileName = "community_rules.json";

        [Serializable] private sealed class Data { public int acceptedVersion; public string acceptedUtc; }

        private static string _pathOverride;
        private static bool? _enforceOverride;

        public static void OverridePathForTests(string path) { _pathOverride = path; }
        public static void EnforceForTests(bool? value) { _enforceOverride = value; }

        private static string PathOf() => _pathOverride ?? ActiveSlotPaths.FileIn(FileName);

        private static bool Enforced => _enforceOverride ?? Application.isPlaying;

        private static Data Load()
        {
            try { string p = PathOf(); if (File.Exists(p)) return JsonUtility.FromJson<Data>(File.ReadAllText(p)) ?? new Data(); } catch (Exception) { }
            return new Data();
        }

        /// <summary>True when this account has accepted the current rules.</summary>
        public static bool Accepted => Load().acceptedVersion >= CurrentVersion;

        /// <summary>True when the player may post chat now: accepted, or the gate is not enforced (EditMode).</summary>
        public static bool CanPost => !Enforced || Accepted;

        /// <summary>The same gate for sending mail to another player (no such feature yet: the answer is ready for it).</summary>
        public static bool CanSendMail => CanPost;

        /// <summary>Records the acceptance for this account.</summary>
        public static void Accept()
        {
            try
            {
                string p = PathOf();
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                File.WriteAllText(p, JsonUtility.ToJson(new Data { acceptedVersion = CurrentVersion, acceptedUtc = DateTime.UtcNow.ToString("o") }));
            }
            catch (Exception) { }
        }

        /// <summary>Declining stores nothing: the account stays read-only and is asked again next time it tries to post.</summary>
        public static void Decline() { }
    }
}
