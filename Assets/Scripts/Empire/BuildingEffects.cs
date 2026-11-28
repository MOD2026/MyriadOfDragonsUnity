using System;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using UnityEngine;

namespace MyriadOfDragons.Empire
{
    public enum QuarryClaimResult { Applied = 0, Disabled, NoQuarry, AlreadyClaimedToday }

    /// <summary>
    /// CR-1772 (BS v1.1): the effects of the seven buildings that become upgradable behind the building_ladders_v2 flag. PURE functions over the building levels, every number in Config/building_effects.json with a hard-coded fallback so a missing file never crashes. Level bands 1-5 / 6-10 / 11-15 / 16-20 / 21-25 / 26-30.
    /// Flag OFF returns the old behaviour everywhere (no Materials cap, no discount, no bonus XP, no extra research slots, no Quarry income).
    /// Storage: no Gold cap; the Materials cap is a base plus a per-level step by band, ADDED FOR EVERY LEVEL reached (level 1 included); new grants clip at the cap and a balance already above it is kept, never deleted. Quarry: Materials per UTC day, claimed once a day.
    /// Tree of Knowledge: Evolution Gold discount percent; Prison: skill-up Gold discount percent; Academy: research slots by level thresholds; Training Grounds: bonus XP on each daily training action. Embassy and Guild Hall: unchanged here.
    /// </summary>
    public static class BuildingEffects
    {
    public static int EmbassyHelpCharges(int embassyLevel, GuildResearchSession guildResearch)
    {
        return EmpireEmbassyHelp.ChargesPerDayForBand(embassyLevel) + GuildResearchSandbox.HelpCapacityBonus(guildResearch);
    }
        public const string Resource = "Config/building_effects";
        public const int MaxLevel = 30, BandSize = 5, Bands = 6;

        [Serializable] private sealed class Data
        {
            public int storageMaterialsBaseCap = 101640;
            public int[] storageStepPerLevelByBand = { 1000, 2000, 3000, 4000, 5000, 6000 };
            public int[] quarryMaterialsPerDayByBand = { 10, 20, 30, 40, 50, 60 };
            public int[] evolutionGoldDiscountPercentByBand = { 1, 2, 3, 4, 5, 6 };
            public int[] skillUpGoldDiscountPercentByBand = { 1, 2, 3, 4, 5, 6 };
            public int[] trainingBonusXpByBand = { 100, 200, 300, 400, 500, 600 };
            public int[] academySlotMinLevels = { 1, 15, 25 };      // slot 1 from Lv1, slot 2 from Lv15, slot 3 from Lv25
        }
        private static Data _d;
        private static Data D
        {
            get
            {
                if (_d != null) return _d;
                try { TextAsset ta = Resources.Load<TextAsset>(Resource); _d = ta != null ? JsonUtility.FromJson<Data>(ta.text) : null; } catch (Exception) { _d = null; }
                _d ??= new Data();
                var fb = new Data();      // a malformed table falls back to the built-in numbers
                if (_d.storageStepPerLevelByBand == null || _d.storageStepPerLevelByBand.Length != Bands) _d.storageStepPerLevelByBand = fb.storageStepPerLevelByBand;
                if (_d.quarryMaterialsPerDayByBand == null || _d.quarryMaterialsPerDayByBand.Length != Bands) _d.quarryMaterialsPerDayByBand = fb.quarryMaterialsPerDayByBand;
                if (_d.evolutionGoldDiscountPercentByBand == null || _d.evolutionGoldDiscountPercentByBand.Length != Bands) _d.evolutionGoldDiscountPercentByBand = fb.evolutionGoldDiscountPercentByBand;
                if (_d.skillUpGoldDiscountPercentByBand == null || _d.skillUpGoldDiscountPercentByBand.Length != Bands) _d.skillUpGoldDiscountPercentByBand = fb.skillUpGoldDiscountPercentByBand;
                if (_d.trainingBonusXpByBand == null || _d.trainingBonusXpByBand.Length != Bands) _d.trainingBonusXpByBand = fb.trainingBonusXpByBand;
                if (_d.academySlotMinLevels == null || _d.academySlotMinLevels.Length != 3) _d.academySlotMinLevels = fb.academySlotMinLevels;
                return _d;
            }
        }
        public static void ResetForTests() => _d = null;

        public static bool Enabled => ReleaseFlags.BuildingLaddersV2Enabled;

        /// <summary>The band 0..5 of a level (1-5 = 0 ... 26-30 = 5); levels below 1 read as band 0, above 30 as band 5.</summary>
        public static int Band(int level) => Math.Max(0, Math.Min(Bands - 1, (Math.Max(1, level) - 1) / BandSize));

        // ---------------- pure, level in -> number out ----------------

        /// <summary>The Materials cap of a Storage level: the base plus, for every level 1..level, the step of that level's band. Level 0 or less: the base alone.</summary>
        public static int StorageMaterialsCap(int level)
        {
            long cap = D.storageMaterialsBaseCap;
            for (int l = 1; l <= Math.Min(level, MaxLevel); l++) cap += D.storageStepPerLevelByBand[Band(l)];
            return (int)Math.Min(int.MaxValue, cap);
        }

        /// <summary>The balance after a grant under a cap: a grant clips at the cap; a balance already at or above it is KEPT (never lowered, never deleted); a non-positive grant changes nothing.</summary>
        public static int ClipGrant(int current, int grant, int cap)
        {
            int cur = Math.Max(0, current);
            if (grant <= 0 || cur >= cap) return cur;
            return (int)Math.Min((long)cap, (long)cur + grant);
        }

        public static int QuarryMaterialsPerDay(int level) => level < 1 ? 0 : D.quarryMaterialsPerDayByBand[Band(level)];
        public static int EvolutionGoldDiscountPercent(int treeLevel) => treeLevel < 1 ? 0 : D.evolutionGoldDiscountPercentByBand[Band(treeLevel)];
        public static int SkillUpGoldDiscountPercent(int prisonLevel) => prisonLevel < 1 ? 0 : D.skillUpGoldDiscountPercentByBand[Band(prisonLevel)];
        public static int TrainingBonusXp(int trainingGroundsLevel) => trainingGroundsLevel < 1 ? 0 : D.trainingBonusXpByBand[Band(trainingGroundsLevel)];

        /// <summary>Research slots of an Academy level: 1 (Lv1-14), 2 (Lv15-24), 3 (Lv25-30) by the data thresholds; level 0 or less: 1.</summary>
        public static int AcademyResearchSlots(int academyLevel)
        {
            int slots = 1;
            for (int i = 1; i < D.academySlotMinLevels.Length; i++) if (academyLevel >= D.academySlotMinLevels[i]) slots = i + 1;
            return Math.Min(slots, ProfileSchema.MaxResearchSlots);
        }

        /// <summary>A price after a percent discount (0..100), rounded down.</summary>
        public static int ApplyDiscount(int gold, int percent) => (int)((long)Math.Max(0, gold) * (100 - Math.Max(0, Math.Min(100, percent))) / 100);

        // ---------------- over a profile, flag-gated (flag off = the old behaviour) ----------------

        private static int Level(PlayerProfile p, EmpireBuildingKind k) => p == null ? 0 : EmpireBuildingLevels.LevelOf(p, k);

        /// <summary>The Materials cap of this player, or int.MaxValue (no cap) with the flag off.</summary>
        public static int MaterialsCap(PlayerProfile p) => Enabled && p != null ? StorageMaterialsCap(Level(p, EmpireBuildingKind.Storage)) : int.MaxValue;

        /// <summary>The new Materials balance after granting <paramref name="grant"/>: flag off exactly the old line (max(0, balance) + grant); flag on clipped at the Storage cap, an existing balance above the cap kept.</summary>
        public static int Granted(PlayerProfile p, int grant)
        {
            if (!Enabled) return Math.Max(0, p.constructionMaterials) + grant;
            return ClipGrant(p.constructionMaterials, grant, MaterialsCap(p));
        }

        public static int EvolutionDiscount(PlayerProfile p) => Enabled ? EvolutionGoldDiscountPercent(Level(p, EmpireBuildingKind.TreeOfKnowledge)) : 0;
        public static int SkillUpDiscount(PlayerProfile p) => Enabled ? SkillUpGoldDiscountPercent(Level(p, EmpireBuildingKind.Prison)) : 0;
        public static int TrainingBonus(PlayerProfile p) => Enabled ? TrainingBonusXp(Level(p, EmpireBuildingKind.TrainingGrounds)) : 0;

        /// <summary>Raises the research slot count to what the Academy level gives (never lowers it, so running projects keep their slots). Flag off: nothing.</summary>
        public static void SyncAcademySlots(PlayerProfile p)
        {
            if (!Enabled || p?.research == null) return;
            int slots = AcademyResearchSlots(Level(p, EmpireBuildingKind.Academy));
            if (slots > p.research.ownedSlotCount) p.research.ownedSlotCount = Math.Min(slots, ProfileSchema.MaxResearchSlots);
        }

        // ---------------- Quarry: Materials per UTC day, claimed once ----------------

        public static bool QuarryClaimedToday(PlayerProfile p, DateTime nowUtc) => p?.collectionWallet != null && p.collectionWallet.quarryClaimDay == CardXpSourceRules.DayKey(nowUtc);

        /// <summary>The daily Quarry claim: grants <see cref="QuarryMaterialsPerDay"/> through the Storage cap, once per UTC day (a second call the same day changes nothing). Returns the amount actually added (it may be clipped by the cap). The caller saves.</summary>
        public static QuarryClaimResult ClaimQuarryDaily(PlayerProfile p, DateTime nowUtc, out int added)
        {
            added = 0;
            if (!Enabled) return QuarryClaimResult.Disabled;
            int level = Level(p, EmpireBuildingKind.Quarry);
            if (p == null || level < 1) return QuarryClaimResult.NoQuarry;
            p.collectionWallet ??= new CollectionMaterialWallet();
            if (QuarryClaimedToday(p, nowUtc)) return QuarryClaimResult.AlreadyClaimedToday;
            int before = Math.Max(0, p.constructionMaterials);
            p.constructionMaterials = Granted(p, QuarryMaterialsPerDay(level));
            added = p.constructionMaterials - before;
            p.collectionWallet.quarryClaimDay = CardXpSourceRules.DayKey(nowUtc);
            return QuarryClaimResult.Applied;
        }
    }
}
