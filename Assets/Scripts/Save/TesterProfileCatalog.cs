using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.Save
{
    [Serializable]
    public sealed class TesterProfileCard { public string id; public int level; }

    [Serializable]
    public sealed class TesterProfileDefinition
    {
        public string id;
        public string label;
        public int skillLevel;
        public TesterProfileCard[] cards;
    }

    [Serializable]
    internal sealed class TesterProfileFile { public TesterProfileDefinition[] profiles; }

    public static class TesterProfileCatalog
    {
        public const string ResourceName = "Config/tester_profiles";

        public static bool IsVisible => MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled;

        public static TesterProfileDefinition[] Profiles()
        {
            TextAsset asset = Resources.Load<TextAsset>(ResourceName);
            TesterProfileFile file = asset == null ? null : JsonUtility.FromJson<TesterProfileFile>(asset.text);
            return file != null && file.profiles != null ? file.profiles : Array.Empty<TesterProfileDefinition>();
        }

        public static bool Apply(PlayerProfile profile, string profileId)
        {
            if (!IsVisible || profile == null || string.IsNullOrEmpty(profileId)) return false;
            TesterProfileDefinition selected = null;
            foreach (TesterProfileDefinition candidate in Profiles()) if (candidate != null && candidate.id == profileId) { selected = candidate; break; }
            if (selected == null || selected.cards == null) return false;
            if (profile.cardProgression == null) profile.cardProgression = new List<CardProgressionRecord>();
            foreach (TesterProfileCard card in selected.cards)
            {
                if (card == null || string.IsNullOrEmpty(card.id)) continue;
                bool owned = false;
                foreach (CardProgressionRecord record in profile.cardProgression) if (record != null && record.cardId == card.id) { owned = true; break; }
                if (!owned) profile.cardProgression.Add(new CardProgressionRecord { cardId = card.id, cardLevel = 1, skillLevel = 1 });
                CardTestProfile.SetLevels(profile, card.id, card.level, selected.skillLevel, true);
                // CardTestProfile intentionally clamps playable skills to 1..5. The tutorial
                // profile is different: level-1 cards are owned but their skill is locked, so
                // preserve the authored zero after the QA helper has set the card level.
                if (selected.skillLevel == 0)
                {
                    foreach (CardProgressionRecord record in profile.cardProgression)
                        if (record != null && record.cardId == card.id) { record.skillLevel = 0; record.trainingXp = 0; break; }
                }
            }
            return true;
        }
    }
}
