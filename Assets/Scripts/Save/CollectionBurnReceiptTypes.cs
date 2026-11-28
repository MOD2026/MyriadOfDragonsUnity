namespace MyriadOfDragons.Save
{
    public enum CollectionBurnPath
    {
        TrainingXp,
        GenericSacrifice,
        ForgeCredit,
        Dust,
    }

    public enum CollectionBurnError
    {
        None,
        RequiresMigration,
        InvalidCard,
        InsufficientCopies,
        SaveFailed,
        /// <summary>CR-1810: the daily XP cap (burnXpDailyCap or dailyAccountXpCap) is spent: a TrainingXp burn is REFUSED, the duplicate is not consumed, nothing is granted and no receipt is written. Appended last.</summary>
        BurnRefusedDailyXpCap,
    }

    public sealed class CollectionBurnReceiptResult
    {
        public bool Success;
        public CollectionBurnError Error;
        public string ReceiptId;
        public string CardId;
        public CollectionBurnPath Path;
        public int Rarity;
        public int CopiesBefore;
        public int CopiesAfter;
        /// <summary>What the burn actually granted: for the TrainingXp path the XP after the beta multiplier and the daily caps (CR-1810), for the other paths the yield.</summary>
        public int YieldAmount;
        /// <summary>CR-1810: the table yield before the beta multiplier and the caps.</summary>
        public int BaseYield;
        public int GoldBefore;
        public int GoldAfter;
    }

    public enum CollectionEvolutionError
    {
        None,
        RequiresMigration,
        InvalidCard,
        InsufficientCopies,
        InsufficientGold,
        InsufficientSacrificeCredits,
        PermitRequired,
        MaxStepReached,
        SaveFailed,
    }

    public sealed class CollectionEvolutionReceiptResult
    {
        public bool Success;
        public CollectionEvolutionError Error;
        public string ReceiptId;
        public string CardId;
        public int Rarity;
        public int GoldSpent;
        public int ForgeCreditsSpent;
        public int DustSpent;
        public int SacrificeCreditsSpent;
        public bool PermitSpent;
        public int EvolutionStepBefore;
        public int EvolutionStepAfter;
        public int CopiesBefore;
        public int CopiesAfter;
    }

}
