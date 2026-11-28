using System;
using System.Collections.Generic;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Data;

namespace MyriadOfDragons.Save
{
    public readonly struct CardSkillUpgradeResult
    {
        public readonly bool Disabled, Applied, SaveFailed; public readonly CardSkillUpgradeReason Reason; public readonly int NewSkillLevel, GoldSpent, GoldAfter;
        public CardSkillUpgradeResult(bool disabled, bool applied, bool saveFailed, CardSkillUpgradeReason reason, int newSkillLevel, int goldSpent, int goldAfter) { Disabled = disabled; Applied = applied; SaveFailed = saveFailed; Reason = reason; NewSkillLevel = newSkillLevel; GoldSpent = goldSpent; GoldAfter = goldAfter; }
    }

    public readonly struct CardTrainResult
    {
        public readonly bool Disabled, Applied, SaveFailed; public readonly CardXpResult Reason; public readonly int Xp, GoldSpent, LevelsGained, NewCardLevel, GoldAfter;
        public CardTrainResult(bool disabled, bool applied, bool saveFailed, CardXpResult reason, int xp, int goldSpent, int levels, int newLevel, int goldAfter) { Disabled = disabled; Applied = applied; SaveFailed = saveFailed; Reason = reason; Xp = xp; GoldSpent = goldSpent; LevelsGained = levels; NewCardLevel = newLevel; GoldAfter = goldAfter; }
    }

    /// <summary>
    /// CR-1965: one credited card of a win, for the result screen: the XP it actually got, its card level before and after, and its skill: the archetype (empty when the card has none), whether this win UNLOCKED the skill (the level crossed the unlock level), the skill level, and the highest skill level the card
    /// level allows before and after (0 = locked; the milestone table caps the skill level), so a screen can say "skill level 2 now available".
    /// </summary>
    public readonly struct CardWinXpCardEntry
    {
        public readonly string CardId, SkillArchetype; public readonly int XpGained, LevelBefore, LevelAfter, SkillUnlockLevel, SkillLevel, SkillCapBefore, SkillCapAfter; public readonly bool SkillUnlocked;
        public bool LeveledUp => LevelAfter > LevelBefore;
        public bool SkillCapIncreased => SkillCapAfter > SkillCapBefore;
        public CardWinXpCardEntry(string cardId, int xpGained, int levelBefore, int levelAfter, string archetype, int unlockLevel, int skillLevel, int capBefore, int capAfter, bool unlocked)
        { CardId = cardId; XpGained = xpGained; LevelBefore = levelBefore; LevelAfter = levelAfter; SkillArchetype = archetype ?? string.Empty; SkillUnlockLevel = unlockLevel; SkillLevel = skillLevel; SkillCapBefore = capBefore; SkillCapAfter = capAfter; SkillUnlocked = unlocked; }
    }

    public readonly struct CardWinXpResult
    {
        public readonly bool Disabled, Applied, SaveFailed; public readonly CardXpResult Reason; public readonly int TotalXp, CardsCredited, LevelsGained;
        /// <summary>CR-1965: one entry per credited card (empty when Disabled, refused or the save failed).</summary>
        public readonly IReadOnlyList<CardWinXpCardEntry> Cards;
        public CardWinXpResult(bool disabled, bool applied, bool saveFailed, CardXpResult reason, int totalXp, int cards, int levels, IReadOnlyList<CardWinXpCardEntry> entries = null) { Disabled = disabled; Applied = applied; SaveFailed = saveFailed; Reason = reason; TotalXp = totalXp; CardsCredited = cards; LevelsGained = levels; Cards = entries ?? System.Array.Empty<CardWinXpCardEntry>(); }
    }

    /// <summary>Everything a Collection screen shows about one card's level, XP and skill. Plain data; no strings (the screen resolves the keys through StringTable).</summary>
    public struct CardSkillView
    {
        public bool Enabled, Owned; public string CardId;
        public int CardLevel, XpIntoLevel, XpToNextLevel; public bool AtMaxLevel;
        public int SkillLevel, Magnitude; public bool SkillUnlocked; public int UnlockCardLevel; public string Archetype;
        public string NameKey, DescKey, SchoolFlavourKey, LockedKey, LevelKey;      // CR-1752: the copy keys of docs/COPY_CARD_SKILLS_RESEARCH_BUILDINGS_ST_P1728 (skill.<snake>.name / .desc, skill.flavour.<Archetype>.<School>, card.skill_locked, card.skill_level)
        public int NextUpgradeGold, NextUpgradeGateCardLevel; public bool CanUpgrade; public CardSkillUpgradeReason UpgradeReason;
        public bool CanTrain; public CardXpResult TrainReason; public int TrainingGold, TrainingXp, PlayerGold;
    }

    /// <summary>
    /// CR-1746: the service the screens and the battle result call for card levels, XP and skills. ONE static class, all behind the card_skills release flag (flag off: nothing happens, every call returns a Disabled result). Each method reads the current profile through
    /// <c>SaveManager.SaveData</c>, applies the PURE rules (<see cref="CardSkillUpgradeRules"/>, <see cref="CardXpSourceRules"/>), persists with <c>SaveSystem.Save</c> (the frozen save files are only CALLED, never edited), puts the in-memory state back when the save fails, and is idempotent:
    /// a win by its match id; the daily training by its UTC day; an upgrade by a short debounce (a repeat for the same card within <see cref="DebounceSeconds"/> is refused as a stale request), since its signature carries no "level the screen saw".
    /// </summary>
    public static class CardProgressionService
    {
        public const double DebounceSeconds = 0.4;
        /// <summary>The Prison discount percent (0..6) the Collection screen shows in <see cref="GetView"/>; <see cref="UpgradeSkill"/> takes its own value. Default 0.</summary>
        public static int PrisonDiscountPercent { get; set; }
        /// <summary>Test seam: the clock of the double-tap debounce (seconds) and of the daily counters (UTC).</summary>
        public static Func<double> Clock = () => UnityEngine.Time.realtimeSinceStartupAsDouble;
        public static Func<DateTime> UtcNow = () => DateTime.UtcNow;

        private static string _lastUpgradeCard = ""; private static double _lastUpgradeAt = -1e9;
        public static void ResetForTests() { _lastUpgradeCard = ""; _lastUpgradeAt = -1e9; PrisonDiscountPercent = 0; Clock = () => UnityEngine.Time.realtimeSinceStartupAsDouble; UtcNow = () => DateTime.UtcNow; }

        private static bool Enabled => CardSkillCatalog.Enabled;

        public const string LockedKey = "card.skill_locked", LevelKey = "card.skill_level";

        /// <summary>CR-1752: the snake_case id of an archetype for the copy keys (HexSparkDamage -> hex_spark_damage; an underscore before each capital after the first). Not a plain lowercase.</summary>
        public static string ArchetypeKey(string archetype)
        {
            if (string.IsNullOrEmpty(archetype)) return string.Empty;
            var sb = new System.Text.StringBuilder(archetype.Length + 4);
            for (int i = 0; i < archetype.Length; i++) { char ch = archetype[i]; if (char.IsUpper(ch) && i > 0) sb.Append('_'); sb.Append(char.ToLowerInvariant(ch)); }
            return sb.ToString();
        }

        public static string NameKeyOf(string archetype) => "skill." + ArchetypeKey(archetype) + ".name";
        public static string DescKeyOf(string archetype) => "skill." + ArchetypeKey(archetype) + ".desc";
        /// <summary>"skill.flavour.&lt;PascalArchetype&gt;.&lt;School&gt;" with the school Andras, Ktini or Pnevmas.</summary>
        public static string FlavourKeyOf(string archetype, string school) => "skill.flavour." + archetype + "." + school;

        private static CardProgressionRecord Find(PlayerProfile p, string cardId)
        {
            if (p?.cardProgression == null || string.IsNullOrEmpty(cardId)) return null;
            foreach (CardProgressionRecord r in p.cardProgression) if (r != null && r.cardId == cardId) return r;
            return null;
        }

        // ---------------- upgrade ----------------

        public static CardSkillUpgradeResult UpgradeSkill(string cardId, int prisonDiscountPercent = 0)
        {
            if (!Enabled) return new CardSkillUpgradeResult(true, false, false, CardSkillUpgradeReason.None, 0, 0, 0);
            PlayerProfile profile = SaveManager.SaveData;
            CardProgressionRecord rec = Find(profile, cardId);
            if (profile == null || rec == null) return new CardSkillUpgradeResult(false, false, false, CardSkillUpgradeReason.UnknownCard, 0, 0, profile != null ? profile.gold : 0);
            double now = Clock();
            if (_lastUpgradeCard == cardId && now - _lastUpgradeAt < DebounceSeconds) return new CardSkillUpgradeResult(false, false, false, CardSkillUpgradeReason.StaleRequest, rec.SkillLevelClamped, 0, profile.gold);
            int goldBefore = profile.gold, levelBefore = rec.SkillLevelClamped, rawSkill = rec.skillLevel, gold = profile.gold;
            int prisonDiscount = System.Math.Max(prisonDiscountPercent, System.Math.Max(PrisonDiscountPercent, MyriadOfDragons.Empire.BuildingEffects.SkillUpDiscount(profile)));
            CardSkillUpgradeCheck c = CardSkillUpgradeRules.Apply(rec, ref gold, levelBefore, prisonDiscount, CardSkillUpgradeRules.MaxCombinedDiscountPercent);      // CR-1772: the Prison discount (flag building_ladders_v2)
            if (!c.CanUpgrade) return new CardSkillUpgradeResult(false, false, false, c.Reason, rec.SkillLevelClamped, 0, profile.gold);
            profile.gold = gold;
            if (!SaveSystem.Save(profile)) { profile.gold = goldBefore; rec.skillLevel = rawSkill; return new CardSkillUpgradeResult(false, false, true, CardSkillUpgradeReason.None, levelBefore, 0, goldBefore); }
            _lastUpgradeCard = cardId; _lastUpgradeAt = now;
            return new CardSkillUpgradeResult(false, true, false, CardSkillUpgradeReason.None, rec.skillLevel, c.Gold, profile.gold);
        }

        // ---------------- daily training ----------------

        public static CardTrainResult TrainCard(string cardId)
        {
            if (!Enabled) return new CardTrainResult(true, false, false, CardXpResult.Applied, 0, 0, 0, 0, 0);
            PlayerProfile profile = SaveManager.SaveData;
            CardProgressionRecord rec = Find(profile, cardId);
            if (profile == null || rec == null) return new CardTrainResult(false, false, false, CardXpResult.UnknownCard, 0, 0, 0, 0, profile != null ? profile.gold : 0);
            profile.collectionWallet ??= new CollectionMaterialWallet();
            CollectionMaterialWallet wallet = profile.collectionWallet;
            int goldBefore = profile.gold, levelBefore = rec.cardLevel, xpBefore = rec.trainingXp, gold = profile.gold;
            var wsnap = new CollectionMaterialWallet(); wsnap.CopyDailyCountersFrom(wallet);      // CR-1800: every daily counter, the cap counters too
            CardXpOutcome o = CardXpSourceRules.ApplyTraining(wallet, rec, ref gold, UtcNow(), MyriadOfDragons.Empire.BuildingEffects.TrainingBonus(profile));      // CR-1772: + Training Grounds XP
            if (!o.Applied) return new CardTrainResult(false, false, false, o.Result, 0, 0, 0, rec.cardLevel, profile.gold);
            profile.gold = gold;
            if (!SaveSystem.Save(profile)) { profile.gold = goldBefore; rec.cardLevel = levelBefore; rec.trainingXp = xpBefore; wallet.CopyDailyCountersFrom(wsnap); return new CardTrainResult(false, false, true, CardXpResult.Applied, 0, 0, 0, levelBefore, goldBefore); }
            return new CardTrainResult(false, true, false, CardXpResult.Applied, o.Xp, o.Gold, o.LevelsGained, rec.cardLevel, profile.gold);
        }

        // ---------------- win XP ----------------

        /// <summary>Win XP for one WIN: every distinct fielded card id gets its XP; the day counter counts the win. Idempotent per <paramref name="matchId"/> (a repeated call for the same match changes nothing).</summary>
        public static CardWinXpResult ApplyWinXp(IReadOnlyList<string> fieldedCardIds, string matchId)
        {
            if (!Enabled) return new CardWinXpResult(true, false, false, CardXpResult.Applied, 0, 0, 0);
            PlayerProfile profile = SaveManager.SaveData;
            if (profile == null || fieldedCardIds == null || fieldedCardIds.Count == 0) return new CardWinXpResult(false, false, false, CardXpResult.UnknownCard, 0, 0, 0);
            profile.collectionWallet ??= new CollectionMaterialWallet();
            CollectionMaterialWallet wallet = profile.collectionWallet;
            var snap = new List<(CardProgressionRecord rec, int level, int xp)>();
            foreach (string id in fieldedCardIds) { CardProgressionRecord r = Find(profile, id); if (r != null && !snap.Exists(s => s.rec == r)) snap.Add((r, r.cardLevel, r.trainingXp)); }
            var wsnap = new CollectionMaterialWallet(); wsnap.CopyDailyCountersFrom(wallet);      // CR-1800
            CardXpOutcome o = CardXpSourceRules.ApplyWinXp(wallet, profile.cardProgression, fieldedCardIds, UtcNow(), matchId);
            if (!o.Applied) return new CardWinXpResult(false, false, false, o.Result, 0, 0, 0);
            if (!SaveSystem.Save(profile))
            {
                foreach (var s in snap) { s.rec.cardLevel = s.level; s.rec.trainingXp = s.xp; }
                wallet.CopyDailyCountersFrom(wsnap);
                return new CardWinXpResult(false, false, true, CardXpResult.Applied, 0, 0, 0);
            }
            return new CardWinXpResult(false, true, false, CardXpResult.Applied, o.Xp, o.CardsCredited, o.LevelsGained, BuildEntries(profile, o.Entries));
        }

        /// <summary>CR-1965 (pure over the entries and the catalog): the per-card entries of a win with their skill facts.</summary>
        public static IReadOnlyList<CardWinXpCardEntry> BuildEntries(PlayerProfile profile, IReadOnlyList<CardXpEntry> credited)
        {
            var list = new List<CardWinXpCardEntry>();
            if (credited == null) return list;
            foreach (CardXpEntry e in credited)
            {
                string archetype = CardSkillCatalog.ArchetypeOf(e.CardId); bool has = !string.IsNullOrEmpty(archetype);
                int unlock = has ? CardSkillCatalog.UnlockCardLevel(e.CardId) : 0;
                int capBefore = has && e.LevelBefore >= unlock ? CardSkillCatalog.SkillCapAt(e.CardId, e.LevelBefore) : 0;
                int capAfter = has && e.LevelAfter >= unlock ? CardSkillCatalog.SkillCapAt(e.CardId, e.LevelAfter) : 0;
                CardProgressionRecord rec = Find(profile, e.CardId);
                list.Add(new CardWinXpCardEntry(e.CardId, e.XpGained, e.LevelBefore, e.LevelAfter, archetype, unlock, rec != null ? rec.SkillLevelClamped : 1, capBefore, capAfter, has && e.LevelBefore < unlock && e.LevelAfter >= unlock));
            }
            return list;
        }

        // ---------------- the screen's view ----------------

        public static CardSkillView GetView(string cardId)
        {
            var v = new CardSkillView { CardId = cardId ?? string.Empty, Enabled = Enabled, TrainingGold = CardXpSourceRules.TrainingGold, TrainingXp = CardXpSourceRules.TrainingXp + MyriadOfDragons.Empire.BuildingEffects.TrainingBonus(SaveManager.SaveData) };      // CR-1772: the shown XP includes the Training Grounds bonus
            if (!v.Enabled) return v;
            PlayerProfile profile = SaveManager.SaveData;
            CardProgressionRecord rec = Find(profile, cardId);
            v.PlayerGold = profile != null ? profile.gold : 0;
            v.Archetype = CardSkillCatalog.ArchetypeOf(cardId);
            v.UnlockCardLevel = CardSkillCatalog.UnlockCardLevel(cardId);
            if (!string.IsNullOrEmpty(v.Archetype))
            {
                v.NameKey = NameKeyOf(v.Archetype); v.DescKey = DescKeyOf(v.Archetype); v.LockedKey = LockedKey; v.LevelKey = LevelKey;
                try { Card card = CardDatabase.Instance != null ? CardDatabase.Instance.GetCard(cardId) : null; if (card != null) v.SchoolFlavourKey = FlavourKeyOf(v.Archetype, card.Element.ToString()); } catch (Exception) { }
            }
            if (rec == null) { v.UpgradeReason = CardSkillUpgradeReason.UnknownCard; v.TrainReason = CardXpResult.UnknownCard; return v; }
            v.Owned = true; v.CardLevel = rec.cardLevel; v.AtMaxLevel = rec.cardLevel >= CollectionSchemaRules.MaxCardLevel;
            v.XpIntoLevel = rec.trainingXp; v.XpToNextLevel = v.AtMaxLevel ? 0 : CollectionTrainingRules.XpCostForNextLevel(rec.cardLevel);
            v.SkillLevel = rec.SkillLevelClamped; v.SkillUnlocked = !string.IsNullOrEmpty(v.Archetype) && rec.cardLevel >= v.UnlockCardLevel;
            v.Magnitude = v.SkillUnlocked ? CardSkillCatalog.Lookup(cardId, rec.cardLevel, rec.SkillLevelClamped, true).magnitude : 0;
            int previewPrisonDiscount = System.Math.Max(PrisonDiscountPercent, MyriadOfDragons.Empire.BuildingEffects.SkillUpDiscount(profile));
            CardSkillUpgradeCheck up = CardSkillUpgradeRules.Check(rec, profile.gold, previewPrisonDiscount);
            v.CanUpgrade = up.CanUpgrade; v.UpgradeReason = up.Reason; v.NextUpgradeGold = up.Gold; v.NextUpgradeGateCardLevel = up.GateCardLevel;
            DateTime now = UtcNow();
            v.TrainReason = v.AtMaxLevel ? CardXpResult.MaxLevel : CardXpSourceRules.TrainedToday(profile.collectionWallet, now) ? CardXpResult.AlreadyDoneToday : profile.gold < CardXpSourceRules.TrainingGold ? CardXpResult.NotEnoughGold : CardXpResult.Applied;
            v.CanTrain = v.TrainReason == CardXpResult.Applied;
            return v;
        }
    }
}
