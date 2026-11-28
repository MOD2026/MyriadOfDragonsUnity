using MyriadOfDragons.Cards;

namespace MyriadOfDragons.Save
{
    public enum CardSkillUpgradeReason { None = 0, UnknownCard, AlreadyMaxSkill, CardLevelBelowGate, NotEnoughGold, NoCostDefined, StaleRequest }

    /// <summary>The check's outcome: whether the upgrade can be done, why not, and what it costs and reaches.</summary>
    public readonly struct CardSkillUpgradeCheck
    {
        public readonly bool CanUpgrade; public readonly CardSkillUpgradeReason Reason; public readonly int FromLevel, ToLevel, Gold, GateCardLevel;
        public CardSkillUpgradeCheck(bool can, CardSkillUpgradeReason reason, int from, int to, int gold, int gate) { CanUpgrade = can; Reason = reason; FromLevel = from; ToLevel = to; Gold = gold; GateCardLevel = gate; }
    }

    /// <summary>
    /// CR-1718 / CR-1733: the card skill upgrade as PURE rules next to <see cref="CollectionTrainingRules"/> (no presenter, no save access): given a card's <see cref="CardProgressionRecord"/> and the player's Gold, <see cref="Check"/> says whether the next skill level can be bought
    /// and why not (unknown card, already skill 5, card level below that skill level's gate, not enough Gold, no cost in the data); <see cref="Apply"/> debits the Gold and raises skillLevel by one. GOLD ONLY (BS v2 / CC14): no duplicates, no Skill Tomes, no Gems. Gates and prices come
    /// from Config/card_skills.json (1 to 2: 20,000; 2 to 3: 40,000; 3 to 4: 70,000; 4 to 5: 100,000). The discount hook: the price is multiplied by (100 - p) / 100, p = the combined discount percent 0..10 the caller passes (clamped), rounded down; default 0.
    /// Idempotent: Apply names the skill level the caller saw, so a repeated call finds it already raised and does nothing. The caller owns saving. Behind the card_skills release flag at the call site; the rules themselves are flag-free.
    /// </summary>
    public static class CardSkillUpgradeRules
    {
        public const int MaxPrisonDiscountPercent = 6;
        public const int MaxCombinedDiscountPercent = 10;

        /// <summary>The Gold price after the Prison discount (percent clamped 0..6), rounded down.</summary>
        public static int DiscountedPrice(int baseGold, int prisonDiscountPercent, int maxDiscountPercent = MaxPrisonDiscountPercent)
        {
            int cap = maxDiscountPercent < 0 ? 0 : maxDiscountPercent > MaxCombinedDiscountPercent ? MaxCombinedDiscountPercent : maxDiscountPercent;
            int p = prisonDiscountPercent < 0 ? 0 : prisonDiscountPercent > cap ? cap : prisonDiscountPercent;
            return (int)((long)System.Math.Max(0, baseGold) * (100 - p) / 100);
        }

        public static CardSkillUpgradeCheck Check(CardProgressionRecord record, int gold, int prisonDiscountPercent = 0, int maxDiscountPercent = MaxPrisonDiscountPercent)
        {
            if (record == null || string.IsNullOrEmpty(record.cardId) || string.IsNullOrEmpty(CardSkillCatalog.ArchetypeOf(record.cardId))) return new CardSkillUpgradeCheck(false, CardSkillUpgradeReason.UnknownCard, 0, 0, 0, 0);
            int from = record.SkillLevelClamped;
            if (from >= CardSkillCatalog.MaxSkillLevel) return new CardSkillUpgradeCheck(false, CardSkillUpgradeReason.AlreadyMaxSkill, from, from, 0, 0);
            int to = from + 1;
            int? baseCost = CardSkillCatalog.UpgradeCost(to);
            int gate = CardSkillCatalog.MilestoneCardLevel(record.cardId, to);
            if (baseCost == null) return new CardSkillUpgradeCheck(false, CardSkillUpgradeReason.NoCostDefined, from, to, 0, gate);
            int price = DiscountedPrice(baseCost.Value, prisonDiscountPercent, maxDiscountPercent);
            if (gate <= 0 || record.cardLevel < gate) return new CardSkillUpgradeCheck(false, CardSkillUpgradeReason.CardLevelBelowGate, from, to, price, gate);
            if (gold < price) return new CardSkillUpgradeCheck(false, CardSkillUpgradeReason.NotEnoughGold, from, to, price, gate);
            return new CardSkillUpgradeCheck(true, CardSkillUpgradeReason.None, from, to, price, gate);
        }

        /// <summary>Applies the upgrade from <paramref name="expectedFromLevel"/>: when the record is still at that level and the check passes, debits <paramref name="gold"/> and raises skillLevel by one. A repeated call (the level already moved on) is refused as StaleRequest and changes nothing.</summary>
        public static CardSkillUpgradeCheck Apply(CardProgressionRecord record, ref int gold, int expectedFromLevel, int prisonDiscountPercent = 0, int maxDiscountPercent = MaxPrisonDiscountPercent)
        {
            if (record != null && record.SkillLevelClamped != expectedFromLevel) return new CardSkillUpgradeCheck(false, CardSkillUpgradeReason.StaleRequest, record.SkillLevelClamped, record.SkillLevelClamped, 0, 0);
            CardSkillUpgradeCheck c = Check(record, gold, prisonDiscountPercent, maxDiscountPercent);
            if (!c.CanUpgrade) return c;
            gold -= c.Gold; record.skillLevel = c.ToLevel;
            return c;
        }
    }
}
