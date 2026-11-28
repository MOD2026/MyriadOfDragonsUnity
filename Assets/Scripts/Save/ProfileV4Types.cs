using System;
using System.Collections.Generic;

namespace MyriadOfDragons.Save
{
    /// <summary>Frozen-save v4 constants (D381). <c>PlayerProfile.profileSchemaVersion</c> is the whole-profile marker:
    /// 0 means a save written before it existed ("v3"), and SaveMigration moves it to <see cref="Current"/>.
    /// It is deliberately separate from <c>collectionSchemaVersion</c>.</summary>
    public static class ProfileSchema
    {
        public const int Current = 4;
        public const int MaxResearchSlots = 3;

        /// <summary>The Avatar appearance that is always valid for <c>selectedAvatarAppearanceId</c> (D391). Any other
        /// value must be an owned card id.</summary>
        public const string LadyAvatarId = "lady_avatar";
    }

    /// <summary>Rank progress of one research item. An item with no entry has completed nothing.</summary>
    [Serializable]
    public class ResearchItemProgress
    {
        public string itemId = string.Empty;
        public int completedRank;
    }

    /// <summary>One running research. A slot with no entry here is Idle. An entry that is missing its item, target rank,
    /// start time or a positive duration, or that names a slot the player does not own, is not a running research and is
    /// removed by migration - it never completes and never grants.</summary>
    [Serializable]
    public class ResearchSlotState
    {
        public int slotIndex;
        public string itemId = string.Empty;
        public int targetRank;
        public long startedUtcMs;
        public int durationSeconds;
    }

    [Serializable]
    public class ResearchTreeTierState
    {
        public string treeId = string.Empty;
        public int completedTier;
        public int publishedTierRevision;
    }

    [Serializable]
    public class ResearchProfileState
    {
        public int definitionVersion;
        /// <summary>1..3. The beta keeps 1.</summary>
        public int ownedSlotCount = 1;
        public List<ResearchItemProgress> items = new List<ResearchItemProgress>();
        public List<ResearchSlotState> activeSlots = new List<ResearchSlotState>();
        public List<ResearchTreeTierState> trees = new List<ResearchTreeTierState>();
    }

    /// <summary>Cosmetics the player has earned and what is equipped. An equipped id that is not owned is cleared.</summary>
    [Serializable]
    public class CosmeticEntitlementsState
    {
        public List<string> ownedCardFrameIds = new List<string>();
        public List<string> ownedTitleIds = new List<string>();
        public string equippedCardFrameId = string.Empty;
        public string equippedTitleId = string.Empty;
    }
}
