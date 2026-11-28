using System;
using MyriadOfDragons.Empire;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-492: which baked model the 3D Home stands for a building kind and level, as plain logic (the pick in <c>EmpireWorldHome</c> and the EditMode test both call it). The Castle follows its stage (S1 to S4 are baked), Barracks and Gate their tier, and the four newer buildings
    /// (Academy, Storage, TrainingGrounds, Quarry) have a tier-1 model. A name that is not baked falls to the nearest lower one, then the nearest higher one; a kind with no baked model at all returns null and the Home keeps its painted billboard for it (the existing behaviour).
    /// The props (banner pole, training dummy, pine, rocks) are not picked here: the diorama's prop list already looks them up by name.
    /// </summary>
    public static class HomeModelCatalog
    {
        /// <summary>Buildings whose baked model is named <c>&lt;kind&gt;_T&lt;tier&gt;</c>.</summary>
        public static readonly string[] TieredKinds = { "Barracks", "Gate", "Academy", "Storage", "TrainingGrounds", "Quarry", "GuildHall", "Embassy", "Prison", "TreeOfKnowledge" };
        /// <summary>The newer buildings that stand as baked models beside the Castle, Barracks and Gate (the pilot's three indexed ones).</summary>
        public static readonly string[] ExtraKinds = { "Academy", "Storage", "TrainingGrounds", "Quarry", "GuildHall", "Embassy", "Prison", "TreeOfKnowledge" };
        public static readonly string[] PropNames = { "BannerPole", "TrainingDummy", "pine_1", "rock_1", "rock_2", "rock_3" };
        public const int MaxTier = 3;

        public static bool IsTiered(string kind) => !string.IsNullOrEmpty(kind) && Array.IndexOf(TieredKinds, kind) >= 0;

        /// <summary>True for a baked name <c>&lt;tiered kind&gt;_T&lt;n&gt;</c> (the Home treats these as clean UV-mapped models).</summary>
        public static bool IsTieredName(string baked)
        {
            if (string.IsNullOrEmpty(baked)) return false;
            foreach (string k in TieredKinds) if (baked.StartsWith(k + "_T", StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>The baked name for a kind at a level, or null when the kind has no baked model. <paramref name="has"/> answers whether a baked name exists.</summary>
        public static string BakedNameFor(string kind, int level, Func<string, bool> has)
        {
            if (string.IsNullOrEmpty(kind) || has == null) return null;
            if (kind == "Castle")
            {
                int stage = CastleStages.StageOf(level);
                if (stage == 5) stage = 4; // Temporary UX fallback: Castle_S5 is damaged; use the repaired S4 until replacement art arrives.
                for (int s = stage; s >= 1; s--) if (has("Castle_S" + s)) return "Castle_S" + s;
                for (int s = stage + 1; s <= CastleStages.StageCount; s++) if (has("Castle_S" + s)) return "Castle_S" + s;
                return null;
            }
            if (!IsTiered(kind)) return null;
            int tier = Math.Min(MaxTier, EmpireBaseMap.TierOf(level));
            for (int t = tier; t >= 1; t--) if (has(kind + "_T" + t)) return kind + "_T" + t;
            for (int t = tier + 1; t <= MaxTier; t++) if (has(kind + "_T" + t)) return kind + "_T" + t;
            return null;
        }
    }
}
