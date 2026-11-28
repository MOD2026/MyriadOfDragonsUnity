using System;
using UnityEngine;

namespace MyriadOfDragons.Save
{
    /// <summary>
    /// CR-1800: a DEBUG helper for QA: sets a card's level and skill level directly. It works only when the beta XP multiplier flag is above 1 OR the command line has <c>-test-level</c>; otherwise it does nothing. Using it marks the account as a test account: the collection wallet's
    /// <c>testAccountMarker</c> (an additive field on the collection record, NOT a new PlayerProfile field) and the PlayerPrefs key <c>mod.test_account</c>. The caller saves. Never reachable from a release screen.
    /// </summary>
    public static class CardTestProfile
    {
        public const string Arg = "-test-level", MarkerValue = "qa-test-levels", PrefKey = "mod.test_account";

        public static bool ArgPresent(string[] args)
        {
            if (args == null) return false;
            foreach (string a in args) if (string.Equals(a, Arg, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static bool Available => MyriadOfDragons.Metagame.ReleaseFlags.BetaXpMultiplier > 1 || ArgPresent(Environment.GetCommandLineArgs());

        public static bool IsTestAccount(PlayerProfile profile) => profile?.collectionWallet != null && profile.collectionWallet.testAccountMarker == MarkerValue;

        /// <summary>Sets cardLevel (1 to 100) and skillLevel (1 to 5) of an owned card and marks the account. False when the helper is not available or the card is not owned.</summary>
        public static bool SetLevels(PlayerProfile profile, string cardId, int cardLevel, int skillLevel) => SetLevels(profile, cardId, cardLevel, skillLevel, Available);

        public static bool SetLevels(PlayerProfile profile, string cardId, int cardLevel, int skillLevel, bool available)
        {
            if (!available || profile == null || string.IsNullOrEmpty(cardId)) return false;
            CardProgressionRecord rec = null;
            if (profile.cardProgression != null) foreach (CardProgressionRecord r in profile.cardProgression) if (r != null && r.cardId == cardId) { rec = r; break; }
            if (rec == null) return false;
            rec.cardLevel = Math.Max(1, Math.Min(CollectionSchemaRules.MaxCardLevel, cardLevel));
            rec.skillLevel = Math.Max(1, Math.Min(5, skillLevel)); rec.trainingXp = 0;
            profile.collectionWallet ??= new CollectionMaterialWallet();
            profile.collectionWallet.testAccountMarker = MarkerValue;
            try { PlayerPrefs.SetInt(PrefKey, 1); } catch (Exception) { }
            return true;
        }
    }
}
