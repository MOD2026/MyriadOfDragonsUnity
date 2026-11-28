using System;
using MyriadOfDragons.Metagame;
using UnityEngine;

namespace MyriadOfDragons.Save
{
    /// <summary>
    /// MT-201 (owner decision 2026-11-03): in the closed beta the Gems-for-Stamina potion works offline and testers get free Gems to try it. This is the one-time starting gift.
    /// The amount lives in Resources/Config/closed_test_gift.json. The gift is marked as taken in the profile's existing seenChapters list (the precedent is GameBootstrap.TutorialCompletedChapterId:
    /// no new Save field), so it survives a reload and a restored save, and never repeats on launch. A fresh install without a restored save is a new player and is gifted once more; nothing offline can tell it apart.
    /// </summary>
    public static class ClosedTestGemGift
    {
        public const string ConfigResource = "Config/closed_test_gift";
        public const string MarkerId = "gift.closed_test_gems.v1";

        [Serializable] private sealed class Config { public int gems; }

        /// <summary>The closed-test build: not the review build (it has its own demo profile) and no network surface (an online build pays real Gems through the wallet).</summary>
        public static bool Applies => !ReviewBuild.IsOn && !ReleaseFlags.SocialAndNetworkEnabled;

        public static int Amount()
        {
            try
            {
                TextAsset ta = Resources.Load<TextAsset>(ConfigResource);
                return ta == null ? 0 : AmountFrom(ta.text);
            }
            catch (Exception) { return 0; }
        }

        public static int AmountFrom(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return 0;
            try { return Math.Max(0, JsonUtility.FromJson<Config>(json).gems); }
            catch (Exception) { return 0; }
        }

        public static bool AlreadyGranted(PlayerProfile profile) =>
            profile != null && profile.seenChapters != null && profile.seenChapters.Contains(MarkerId);

        /// <summary>Grants the gift once (adds the Gems, writes the marker, saves) and returns the amount; 0 when it does not apply, was taken, or the amount is not positive. The caller shows the line.</summary>
        public static int TryGrant(PlayerProfile profile) => TryGrant(profile, Amount());

        public static int TryGrant(PlayerProfile profile, int amount)
        {
            if (profile == null || !Applies || amount <= 0 || AlreadyGranted(profile)) return 0;
            if (profile.seenChapters == null) profile.seenChapters = new System.Collections.Generic.List<string>();
            profile.seenChapters.Add(MarkerId);
            profile.gems += amount;
            SaveSystem.Save(profile);
            return amount;
        }
    }
}
