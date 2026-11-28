using System.Globalization;
using System.Text;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.UI
{
    /// <summary>MS-43: the pack ODDS section's text (store loot-box rule: odds shown before purchase). Every number is read from the pack code itself:
    /// per-rarity chances from <see cref="CollectionPackReceiptService.RarityChanceBasisPoints"/> (the cumulative thresholds the roll uses), draw counts and the
    /// bundle floor from <see cref="CollectionPackCatalog"/>, pity from <see cref="CollectionSchemaRules"/>. Nothing is rounded: a chance is basis points / 100,
    /// printed with as many decimals as it has (at most two). Presentation only.</summary>
    public static class PackOddsCopy
    {
        public const int RarityCount = 7;

        /// <summary>"55%", "0.8%", "0.2%": the exact chance of <paramref name="basisPoints"/> (1/100 of a percent).</summary>
        public static string FormatChance(int basisPoints) =>
            (basisPoints / 100.0).ToString("0.##", CultureInfo.InvariantCulture) + "%";

        public static string RarityLabel(int rarity) => StringTable.F("packoddscopy.star", "{0} star", rarity);

        /// <summary>Header of the standard column, e.g. "Standard x4" (draws of this kind in the pack).</summary>
        public static string StandardHeader(CollectionPackSku sku) => StringTable.T("packoddscopy.standard_x", "Standard x") + sku.NormalDrawCount;

        public static string PremiumHeader(CollectionPackSku sku) => StringTable.T("packoddscopy.premium_x", "Premium x") + sku.HighDrawCount;

        /// <summary>One line per rarity (1..7), each the chance of that rarity on one draw of <paramref name="kind"/>.</summary>
        public static string ChanceColumn(PackDrawKind kind)
        {
            var sb = new StringBuilder();
            for (int rarity = 1; rarity <= RarityCount; rarity++)
            {
                if (rarity > 1) sb.Append('\n');
                sb.Append(FormatChance(CollectionPackReceiptService.RarityChanceBasisPoints(kind, rarity)));
            }
            return sb.ToString();
        }

        /// <summary>CR-329: every rarity (1-7) of one draw kind in three short lines ("1 star 55% | 2 star 30% | 3 star 10%"), for small panels that cannot hold the full table.</summary>
        public static string[] CompactRows(PackDrawKind kind)
        {
            var rows = new string[3]; int[][] g = { new[] { 1, 2, 3 }, new[] { 4, 5 }, new[] { 6, 7 } };
            for (int r = 0; r < 3; r++)
            {
                var sb = new StringBuilder();
                foreach (int rarity in g[r]) { if (sb.Length > 0) sb.Append("   "); sb.Append(rarity).Append("★ ").Append(FormatChance(CollectionPackReceiptService.RarityChanceBasisPoints(kind, rarity))); }
                rows[r] = sb.ToString();
            }
            return rows;
        }

        /// <summary>The compact per-rarity odds of a pack: its standard draw, and its premium draw when it has one.</summary>
        public static string CompactOdds(CollectionPackSku sku)
        {
            string text = StringTable.T("packoddscopy.per_card_odds", "Chance per card:") + "\n" + string.Join("\n", CompactRows(PackDrawKind.Normal));
            if (sku.HighDrawCount > 0) text += "\n" + StringTable.T("packoddscopy.premium_card_odds", "Premium cards:") + "\n" + string.Join("\n", CompactRows(PackDrawKind.High));
            return text;
        }

        public static string RarityColumn()
        {
            var sb = new StringBuilder();
            for (int rarity = 1; rarity <= RarityCount; rarity++)
            {
                if (rarity > 1) sb.Append('\n');
                sb.Append(RarityLabel(rarity));
            }
            return sb.ToString();
        }

        /// <summary>The pity rule in plain words, from the real constants. Pity counts PREMIUM draws, so a pack without any has none.</summary>
        public static string PityLine(CollectionPackSku sku)
        {
            if (sku.HighDrawCount <= 0) return StringTable.T("packoddscopy.pity_none_this_pack_has_no_premium_d", "Pity: none. This pack has no premium draws.");
            return StringTable.F("packoddscopy.pity_a_5_star_or_better_is_guarantee", "Pity: a 5 star or better is guaranteed within {0} premium draws, and a 7 star within {1}. Standard draws do not advance pity. The count carries across packs.", CollectionSchemaRules.HighPityMissesFor5StarPlus, CollectionSchemaRules.HighPityMissesFor7Star);
        }

        /// <summary>The bundle guarantee, from the SKU, or empty when the pack has none.</summary>
        public static string FloorLine(CollectionPackSku sku) =>
            sku.FloorMinRarity > 0 ? StringTable.F("packoddscopy.guaranteed_at_least_one_card_of", "Guaranteed: at least one card of {0} star or better.", sku.FloorMinRarity) : string.Empty;

        /// <summary>The exact pre-purchase sentence shown before a random pack is bought.</summary>
        public static string PreSentence => StringTable.T("packoddscopy.this_cache_contains_randomized_virtu", "This cache contains randomized virtual items. Tap Odds & Contents to view the probability of every reward, eligible cards, duplicate conversion and guarantee rules. Results are granted after purchase confirmation.");

        /// <summary>What a duplicate does in the code: it raises the card's copy count (CollectionPackReceiptService); evolution keeps its own requirements. No conversion exists.</summary>
        public static string DuplicateLine => StringTable.T("packoddscopy.a_duplicate_raises_that_card_s_copy", "A duplicate raises that card's copy count. Evolution still needs its requirements.");

        public static string DrawsLine(CollectionPackSku sku) =>
            sku.HighDrawCount > 0 ? StringTable.F("packoddscopy.draws_premium", "Draws: {0} standard and {1} premium ({2} cards).", sku.NormalDrawCount, sku.HighDrawCount, sku.TotalDrawCount) : StringTable.F("packoddscopy.draws", "Draws: {0} standard ({1} cards).", sku.NormalDrawCount, sku.TotalDrawCount);

        /// <summary>The floor as a rule in plain words: the code replaces ONE standard card when no card reaches the floor rarity.</summary>
        public static string FloorRule(CollectionPackSku sku) =>
            sku.FloorMinRarity > 0 && sku.NormalDrawCount > 0
                ? StringTable.F("packoddscopy.floor_if_none_of_your_cards_reaches", "Floor: if none of your cards reaches {0} stars, one card is upgraded to {1} stars.", sku.FloorMinRarity, sku.FloorMinRarity)
                : StringTable.T("packoddscopy.floor_none", "Floor: none.");

        public static string EffectiveLine(CollectionPackOdds.EffectiveOdds e) =>
            StringTable.F("packoddscopy.per_purchase", "Per purchase: {0} to get at least one 5 star or better, {1} to get a 7 star.", Pct(e.AtLeast5Star), Pct(e.AtLeast7Star));

        /// <summary>Account pity progress (premium draws only; standard draws do not advance it), or the pack's lack of pity.</summary>
        public static string PityProgressLine(CollectionPackSku sku, PlayerProfile profile)
        {
            if (sku.HighDrawCount <= 0) return StringTable.T("packoddscopy.pity_this_pack_has_no_premium_draws", "Pity: this pack has no premium draws.");
            int m5 = profile != null ? System.Math.Min(profile.highPityMissesSince5Star, CollectionSchemaRules.HighPityMissesFor5StarPlus) : 0;
            int m7 = profile != null ? System.Math.Min(profile.highPityMissesSince7Star, CollectionSchemaRules.HighPityMissesFor7Star) : 0;
            return StringTable.F("packoddscopy.your_pity", "Your pity: {0}/{1} to 5 star or better, {2}/{3} to 7 star.", m5, CollectionSchemaRules.HighPityMissesFor5StarPlus, m7, CollectionSchemaRules.HighPityMissesFor7Star);
        }

        public static string Pct(double p) => (p * 100.0).ToString("0.##", CultureInfo.InvariantCulture) + "%";
    }
}
