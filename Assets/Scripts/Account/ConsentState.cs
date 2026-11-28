using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace MyriadOfDragons.Account
{
    /// <summary>The player's analytics and crash-report choices (docs/ACCOUNT_COMPLIANCE_PLAN_2026-10-18.md section 2). Stored in its own small file because PlayerProfile is frozen.</summary>
    [Serializable]
    public sealed class ConsentChoices
    {
        public int version;
        public bool analytics;
        public bool crash;
        public string answeredUtc;
    }

    /// <summary>Region policy. Pure. Opt-in regions: EU 27, Iceland, Liechtenstein, Norway (EEA), United Kingdom, Brazil, South Korea; an unknown region is treated as opt-in (privacy-first). The list is a working default; legal signs it off.</summary>
    public static class ConsentRegions
    {
        private static readonly HashSet<string> OptIn = new HashSet<string>
        {
            "AT","BE","BG","HR","CY","CZ","DK","EE","FI","FR","DE","GR","HU","IE","IT","LV","LT","LU","MT","NL","PL","PT","RO","SK","SI","ES","SE",
            "IS","LI","NO","GB","BR","KR"
        };

        public static bool RequiresOptIn(string regionCode)
            => string.IsNullOrWhiteSpace(regionCode) || OptIn.Contains(regionCode.Trim().ToUpperInvariant());

        /// <summary>The device region (two letters) or an empty string when it cannot be read.</summary>
        public static string DeviceRegion()
        {
            try { return RegionInfo.CurrentRegion.TwoLetterISORegionName ?? string.Empty; }
            catch (Exception) { return string.Empty; }
        }
    }

    /// <summary>Reads and writes consent.json. The path is injectable for tests.</summary>
    public static class ConsentStore
    {
        public const int CurrentVersion = 1;
        public const string FileName = "consent.json";

        private static string _pathOverride;
        public static string Path => _pathOverride ?? System.IO.Path.Combine(Application.persistentDataPath, FileName);
        public static void OverridePathForTests(string path) => _pathOverride = path;

        /// <summary>The saved choices, or null when none were saved, the file is unreadable, or the saved version is older than CurrentVersion (wording changed: ask again).</summary>
        public static ConsentChoices Load()
        {
            try
            {
                if (!File.Exists(Path)) return null;
                ConsentChoices c = JsonUtility.FromJson<ConsentChoices>(File.ReadAllText(Path));
                return c != null && c.version >= CurrentVersion ? c : null;
            }
            catch (Exception) { return null; }
        }

        public static bool Save(bool analytics, bool crash)
        {
            try
            {
                var c = new ConsentChoices { version = CurrentVersion, analytics = analytics, crash = crash, answeredUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) };
                string dir = System.IO.Path.GetDirectoryName(Path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string tmp = Path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(c));
                if (File.Exists(Path)) File.Delete(Path);
                File.Move(tmp, Path);
                return true;
            }
            catch (Exception) { return false; }
        }
    }

    /// <summary>The one answer to "may we collect this?". MT-118 (owner decision): nothing is collected in ANY region until the player opts in on the consent screen; the region no longer changes the default, so a declined or unanswered choice is always "no".</summary>
    public static class ConsentGate
    {
        public static bool AnalyticsAllowed(string regionCode, ConsentChoices saved)
            => saved != null && saved.analytics;

        public static bool CrashReportingAllowed(string regionCode, ConsentChoices saved)
            => saved != null && saved.crash;

        /// <summary>The consent screen is shown until a current-version answer exists.</summary>
        public static bool NeedsPrompt(ConsentChoices saved) => saved == null;

        public static bool AnalyticsAllowedNow => AnalyticsAllowed(ConsentRegions.DeviceRegion(), ConsentStore.Load());
        public static bool CrashReportingAllowedNow => CrashReportingAllowed(ConsentRegions.DeviceRegion(), ConsentStore.Load());
        public static bool NeedsPromptNow => NeedsPrompt(ConsentStore.Load());

        /// <summary>Default switch positions on the Manage view: always off, in every region (never pre-ticked).</summary>
        public static bool DefaultOn(string regionCode) => false;
    }

    /// <summary>Who may buy. Under the minimum age, or a date of birth never given, may not (a guest is sent to the date-of-birth step first). Pure; AgeGate.CanPurchase() forwards here.</summary>
    public enum PurchaseDecision { Allowed, AgeRequired, UnderAge }

    public static class PurchaseGate
    {
        public static PurchaseDecision Evaluate(bool ageAnswered, bool isUnderMinimum)
            => !ageAnswered ? PurchaseDecision.AgeRequired : isUnderMinimum ? PurchaseDecision.UnderAge : PurchaseDecision.Allowed;
    }

    /// <summary>The deletion grace period. DECISION 2026-10-18 (CC13): 30 days approved; the BE Account module will get CancelAccountDeletion. The grace/cancel UI stays OFF behind CancelSupported until BE
    /// confirms the call is deployed: only then flip it to true (GraceActive then turns on the grace text and the Cancel deletion button).</summary>
    public static class AccountCompliancePolicy
    {
        public const int GraceDays = 30;
        public const bool CancelSupported = true;      // MT-24: the BE has CancelAccountDeletion (Realm /v1/account/delete/cancel)
        public static bool GraceActive => GraceDays > 0 && CancelSupported;
    }
}
