using System;
using UnityEngine;

namespace MyriadOfDragons.Save
{
    public enum CardXpResult { Applied = 0, UnknownCard, MaxLevel, DailyLimitReached, AlreadyDoneToday, NotEnoughGold, DuplicateWin, DailyXpCapReached }

    /// <summary>The outcome of one XP source call: what happened, the XP and Gold moved, and the card levels gained.</summary>
    /// <summary>CR-1965: what one card got from one XP source call: the XP actually granted (after the multiplier and the caps), its level before and after.</summary>
    public readonly struct CardXpEntry
    {
        public readonly string CardId; public readonly int XpGained, LevelBefore, LevelAfter;
        public CardXpEntry(string cardId, int xpGained, int levelBefore, int levelAfter) { CardId = cardId; XpGained = xpGained; LevelBefore = levelBefore; LevelAfter = levelAfter; }
    }

    public readonly struct CardXpOutcome
    {
        public readonly CardXpResult Result; public readonly int Xp, Gold, LevelsGained, CardsCredited;
        /// <summary>CR-1965: one entry per card actually credited (empty for a refusal and for the training action).</summary>
        public readonly System.Collections.Generic.IReadOnlyList<CardXpEntry> Entries;
        public CardXpOutcome(CardXpResult result, int xp = 0, int gold = 0, int levels = 0, int cards = 0, System.Collections.Generic.IReadOnlyList<CardXpEntry> entries = null) { Result = result; Xp = xp; Gold = gold; LevelsGained = levels; CardsCredited = cards; Entries = entries ?? System.Array.Empty<CardXpEntry>(); }
        public bool Applied => Result == CardXpResult.Applied;
    }

    /// <summary>
    /// CR-1733 (CC14 decision, owner approves art only): the card XP sources as PURE rules next to <see cref="CollectionTrainingRules"/>; nothing is wired to a screen. Behind the card_skills flag at the call site (the rules are flag-free).
    /// (a) Win XP (CR-1741): EVERY card fielded in the battle gets <c>winXp</c> (5) per win, for the first <c>winsPerDay</c> (8) wins each UTC day; the day counter counts WINS, not cards. (b) Training action: spend <c>trainingGold</c> (250) Gold to gain <c>trainingXp</c> (1,000) XP on ONE chosen card, once per UTC day. All numbers PROVISIONAL (BS v3), in data.
    /// The numbers are data (Config/card_xp_sources.json, the code holds the same values only as a fallback). Both keep a per-UTC-day counter on <see cref="CollectionMaterialWallet"/> (additive fields: the frozen PlayerProfile is untouched). XP lands in the card's trainingXp and
    /// <see cref="CollectionTrainingRules.ApplyLevelUps"/> turns it into levels by the existing 100 x level rule (cap 100). Duplicate burn XP is unchanged. Idempotent: a win is applied once per match id; the daily training once per day.
    /// </summary>
    public static class CardXpSourceRules
    {
        public const string Resource = "Config/card_xp_sources";
        [Serializable] private sealed class Data { public int winXp = 5, winsPerDay = 8, trainingGold = 1000, trainingXp = 500, dailyAccountXpCap = 0, burnXpDailyCap = 0; }
        private static Data _data;
        private static Data Cfg
        {
            get
            {
                if (_data != null) return _data;
                try { TextAsset ta = Resources.Load<TextAsset>(Resource); _data = ta != null ? JsonUtility.FromJson<Data>(ta.text) : null; } catch (Exception) { _data = null; }
                return _data ??= new Data();
            }
        }
        public static int DailyAccountXpCap => _capOverride.HasValue ? _capOverride.Value.account : Cfg.dailyAccountXpCap;
        public static int BurnXpDailyCap => _capOverride.HasValue ? _capOverride.Value.burn : Cfg.burnXpDailyCap;
        private static (int account, int burn)? _capOverride;
        public static void SetCapsForTests(int? account, int burn = 0) { _capOverride = account.HasValue ? (account.Value, burn) : ((int, int)?)null; }
        public static int WinXp => Cfg.winXp; public static int WinsPerDay => Cfg.winsPerDay; public static int TrainingGold => Cfg.trainingGold; public static int TrainingXp => Cfg.trainingXp;
        public static void ResetForTests() { _data = null; _capOverride = null; }

        /// <summary>The UTC day key "yyyy-MM-dd" of an instant (any kind is converted to UTC).</summary>
        public static string DayKey(DateTime when) => when.ToUniversalTime().ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Wins already counted for today's UTC day (0 after a rollover).</summary>
        public static int WinsToday(CollectionMaterialWallet wallet, DateTime nowUtc) => wallet != null && wallet.xpWinDay == DayKey(nowUtc) ? wallet.xpWinsToday : 0;

        public static bool TrainedToday(CollectionMaterialWallet wallet, DateTime nowUtc) => wallet != null && wallet.xpTrainingDay == DayKey(nowUtc);

        /// <summary>Win XP for one WIN: every distinct card id in <paramref name="fieldedCardIds"/> that has a record in <paramref name="collection"/> gets <see cref="WinXp"/> (a card at the level cap is skipped), and the day counter goes up by ONE win, not by the number of cards.
        /// A win beyond the daily limit grants nothing and is not counted. <paramref name="matchId"/> (may be null) makes a repeated call for the same win a no-op.</summary>
        public static CardXpOutcome ApplyWinXp(CollectionMaterialWallet wallet, System.Collections.Generic.IList<CardProgressionRecord> collection, System.Collections.Generic.IEnumerable<string> fieldedCardIds, DateTime nowUtc, string matchId = null)
        {
            if (wallet == null || collection == null || fieldedCardIds == null) return new CardXpOutcome(CardXpResult.UnknownCard);
            if (!string.IsNullOrEmpty(matchId) && wallet.xpLastWinId == matchId) return new CardXpOutcome(CardXpResult.DuplicateWin);
            string day = DayKey(nowUtc);
            if (wallet.xpWinDay != day) { wallet.xpWinDay = day; wallet.xpWinsToday = 0; }      // a new UTC day starts the count over
            if (wallet.xpWinsToday >= WinsPerDay) return new CardXpOutcome(CardXpResult.DailyLimitReached);
            var seen = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            int cards = 0, xp = 0, levels = 0; var entries = new System.Collections.Generic.List<CardXpEntry>();
            foreach (string id in fieldedCardIds)
            {
                if (string.IsNullOrEmpty(id) || !seen.Add(id)) continue;
                CardProgressionRecord record = null;
                for (int k = 0; k < collection.Count; k++) if (collection[k] != null && collection[k].cardId == id) { record = collection[k]; break; }
                if (record == null || record.cardLevel >= CollectionSchemaRules.MaxCardLevel) continue;
                int got = CardXpCapRules.Grant(wallet, false, CardXpCapRules.Multiplied(WinXp), nowUtc);      // CR-1800: the beta multiplier, then the daily caps
                if (got <= 0) continue;
                int levelBefore = record.cardLevel;
                record.trainingXp += got; xp += got; cards++;
                levels += CollectionTrainingRules.ApplyLevelUps(record);
                entries.Add(new CardXpEntry(id, got, levelBefore, record.cardLevel));
            }
            wallet.xpWinsToday++; if (!string.IsNullOrEmpty(matchId)) wallet.xpLastWinId = matchId;      // one win, however many cards
            return new CardXpOutcome(CardXpResult.Applied, xp, 0, levels, cards, entries);
        }

        /// <summary>The training action on ONE chosen card: debits <see cref="TrainingGold"/>, adds <see cref="TrainingXp"/>, once per UTC day. Refused (nothing changes) when already trained today, short of Gold, or the card is at the level cap.</summary>
        public static CardXpOutcome ApplyTraining(CollectionMaterialWallet wallet, CardProgressionRecord record, ref int gold, DateTime nowUtc, int bonusXp = 0)
        {
            if (wallet == null || record == null || string.IsNullOrEmpty(record.cardId)) return new CardXpOutcome(CardXpResult.UnknownCard);
            if (record.cardLevel >= CollectionSchemaRules.MaxCardLevel) return new CardXpOutcome(CardXpResult.MaxLevel);
            if (TrainedToday(wallet, nowUtc)) return new CardXpOutcome(CardXpResult.AlreadyDoneToday);
            if (gold < TrainingGold) return new CardXpOutcome(CardXpResult.NotEnoughGold);
            if (CardXpCapRules.Remaining(wallet, false, nowUtc) <= 0) return new CardXpOutcome(CardXpResult.DailyXpCapReached);      // CR-1800: the daily XP cap is spent: nothing is charged
            gold -= TrainingGold; wallet.xpTrainingDay = DayKey(nowUtc);
            int xp = CardXpCapRules.Grant(wallet, false, CardXpCapRules.Multiplied(TrainingXp + Math.Max(0, bonusXp)), nowUtc);      // CR-1772: the Training Grounds bonus rides on the daily action; CR-1800: multiplied, then capped
            record.trainingXp += xp;
            int levels = CollectionTrainingRules.ApplyLevelUps(record);
            return new CardXpOutcome(CardXpResult.Applied, xp, TrainingGold, levels);
        }
    }
}
