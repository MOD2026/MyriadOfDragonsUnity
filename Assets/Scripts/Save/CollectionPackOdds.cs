using System.Text;

namespace MyriadOfDragons.Save
{
    /// <summary>CR-272: the effective chances of a pack, computed with the SAME math as <see cref="CollectionPackReceiptService.TryOpenPack"/>: every draw rolls on its kind's cumulative thresholds (the basis points
    /// <see cref="CollectionPackReceiptService.RarityChanceBasisPoints"/> reads), the best rarity over all draws is taken, then the bundle floor acts: when that best rarity is below the SKU floor, ONE normal draw
    /// (the lowest) is replaced by a card of exactly the floor rarity, so the best rarity becomes the floor. Account pity is left out (a fresh account): within one purchase it only fires after 10 / 60 premium draws without
    /// a hit, more than any pack holds. A pure function; no profile, no randomness.</summary>
    public static class CollectionPackOdds
    {
        public readonly struct EffectiveOdds
        {
            /// <summary>Chance that a purchase contains at least one card of 5 stars or better.</summary>
            public double AtLeast5Star { get; }
            /// <summary>Chance that a purchase contains at least one 7-star card.</summary>
            public double AtLeast7Star { get; }
            public EffectiveOdds(double atLeast5, double atLeast7) { AtLeast5Star = atLeast5; AtLeast7Star = atLeast7; }
        }

        public static EffectiveOdds EffectiveChances(string skuId) =>
            CollectionPackCatalog.TryGetSku(skuId, out CollectionPackSku sku) ? EffectiveChances(sku) : default;

        public static EffectiveOdds EffectiveChances(CollectionPackSku sku)
        {
            // P(best rarity over all draws <= r) is the product of each draw's cumulative chance of <= r.
            double Cdf(int r)
            {
                double p = 1.0;
                for (int i = 0; i < sku.NormalDrawCount; i++) p *= CumulativeBps(PackDrawKind.Normal, r) / 10000.0;
                for (int i = 0; i < sku.HighDrawCount; i++) p *= CumulativeBps(PackDrawKind.High, r) / 10000.0;
                return p;
            }
            // distribution of the best rarity after the floor: below the floor it becomes the floor (only when the pack has a normal draw to replace).
            double[] best = new double[8];
            bool floorApplies = sku.FloorMinRarity > 0 && sku.NormalDrawCount > 0;
            for (int r = 1; r <= 7; r++)
            {
                double p = Cdf(r) - (r > 1 ? Cdf(r - 1) : 0.0);
                int final = floorApplies && r < sku.FloorMinRarity ? sku.FloorMinRarity : r;
                best[final] += p;
            }
            double ge5 = 0, ge7 = 0;
            for (int r = 5; r <= 7; r++) ge5 += best[r];
            ge7 = best[7];
            return new EffectiveOdds(ge5, ge7);
        }

        private static int CumulativeBps(PackDrawKind kind, int rarity)
        {
            int sum = 0;
            for (int r = 1; r <= rarity; r++) sum += CollectionPackReceiptService.RarityChanceBasisPoints(kind, r);
            return sum;
        }

        /// <summary>The effective chances of every pack as a printable table (Single, Scout, Warband, Legion).</summary>
        public static string Table()
        {
            var sb = new StringBuilder();
            sb.AppendLine("sku | normal+high draws | floor | P(at least one 5-star+) | P(at least one 7-star)");
            foreach (CollectionPackSku sku in CollectionPackCatalog.AllSkus)
            {
                EffectiveOdds e = EffectiveChances(sku);
                sb.AppendLine(sku.SkuId + " | " + sku.NormalDrawCount + "+" + sku.HighDrawCount + " | " + (sku.FloorMinRarity > 0 ? sku.FloorMinRarity + "-star" : "none") + " | "
                    + (e.AtLeast5Star * 100.0).ToString("0.00") + "% | " + (e.AtLeast7Star * 100.0).ToString("0.00") + "%");
            }
            return sb.ToString();
        }
    }
}
