using System;
using System.Collections.Generic;

namespace MyriadOfDragons.Save
{
    /// <summary>Per-card ownership and progression (Collection schema V1).</summary>
    [Serializable]
    public class CardProgressionRecord
    {
        public string cardId = string.Empty;
        public int copyCount = 1;
        public int cardLevel = 1;
        public int evolutionStep = 0;
        public int trainingXp = 0;
        /// <summary>CR-1700: the card's skill level, 1-5. A save without the field loads as 1 (the initializer runs before the JSON is read).</summary>
        public int skillLevel = 1;

        /// <summary>The skill level clamped to 1-5 (a hand-edited or corrupt value never reaches battle).</summary>
        public int SkillLevelClamped => skillLevel < 1 ? 1 : skillLevel > 5 ? 5 : skillLevel;
    }

    /// <summary>Non-currency burn materials from duplicate overflow.</summary>
    [Serializable]
    public class CollectionMaterialWallet
    {
        public int genericSacrificeCredits = 0;
        public int forgeCredits = 0;
        /// <summary>CR-1733: the daily counters of the card XP sources (CardXpSourceRules), in UTC day keys "yyyy-MM-dd". Additive on this non-frozen collection record (the frozen PlayerProfile is not touched): a save without them loads as empty / 0 (a new day). The burn and evolution services copy the wallet field by field, so they copy these too (CopyDailyCountersFrom).</summary>
        public string xpWinDay = string.Empty;
        public int xpWinsToday = 0;
        public string xpLastWinId = string.Empty;
        public string xpTrainingDay = string.Empty;
        /// <summary>CR-1772: the UTC day of the last daily Quarry claim ("yyyy-MM-dd"); empty = never. Copied with the other daily counters.</summary>
        public string quarryClaimDay = string.Empty;
        /// <summary>CR-1800: the XP daily-cap counters (CardXpCapRules): the UTC day, all XP granted that day, and the duplicate-burn part of it. Additive; a save without them loads as a new day.</summary>
        public string xpCapDay = string.Empty;
        public int xpCapAccountToday = 0;
        public int xpCapBurnToday = 0;
        /// <summary>CR-1800: a QA marker set by the debug test-profile helper (CardTestProfile); empty on a normal account.</summary>
        public string testAccountMarker = string.Empty;

        public void CopyDailyCountersFrom(CollectionMaterialWallet source)
        {
            if (source == null) return;
            xpWinDay = source.xpWinDay ?? string.Empty; xpWinsToday = source.xpWinsToday; xpLastWinId = source.xpLastWinId ?? string.Empty; xpTrainingDay = source.xpTrainingDay ?? string.Empty; quarryClaimDay = source.quarryClaimDay ?? string.Empty;
            xpCapDay = source.xpCapDay ?? string.Empty; xpCapAccountToday = source.xpCapAccountToday; xpCapBurnToday = source.xpCapBurnToday; testAccountMarker = source.testAccountMarker ?? string.Empty;
        }
        public List<RarityMaterialBalance> dustByRarity = new List<RarityMaterialBalance>();
    }

    [Serializable]
    public class RarityMaterialBalance
    {
        public int rarity = 1;
        public int dust = 0;
    }
}
