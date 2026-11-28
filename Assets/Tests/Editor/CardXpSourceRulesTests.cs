using System;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1733: the card XP sources (win XP, training action): daily caps, UTC rollover, Gold debit, levels by the 100 x level rule, idempotence. Written, NOT run.</summary>
    public class CardXpSourceRulesTests
    {
        private static readonly DateTime Day1 = new DateTime(2026, 11, 18, 10, 0, 0, DateTimeKind.Utc);
        private static CardProgressionRecord Card(int level = 1, int xp = 0) => new CardProgressionRecord { cardId = "warrior", cardLevel = level, trainingXp = xp };

        [Test]
        public void Numbers_AreTheDecidedOnes_FromData()
        {
            Assert.AreEqual(5, CardXpSourceRules.WinXp); Assert.AreEqual(8, CardXpSourceRules.WinsPerDay);
            Assert.AreEqual(20, CardXpSourceRules.TrainingGold); Assert.AreEqual(100, CardXpSourceRules.TrainingXp);
            Assert.AreEqual(40, CardXpSourceRules.WinXp * CardXpSourceRules.WinsPerDay, "40 XP a day per card at most");
        }

        private static System.Collections.Generic.List<CardProgressionRecord> Collection(int n) { var l = new System.Collections.Generic.List<CardProgressionRecord>(); for (int i = 0; i < n; i++) l.Add(new CardProgressionRecord { cardId = "c" + i, cardLevel = 1 }); return l; }
        private static System.Collections.Generic.List<string> Ids(int n) { var l = new System.Collections.Generic.List<string>(); for (int i = 0; i < n; i++) l.Add("c" + i); return l; }

        [Test]
        public void WinXp_EveryFieldedCardGetsFive_NineCardsIsFortyFiveXpPerWin()
        {
            var w = new CollectionMaterialWallet(); var col = Collection(12);
            CardXpOutcome o = CardXpSourceRules.ApplyWinXp(w, col, Ids(9), Day1, "m1");
            Assert.IsTrue(o.Applied); Assert.AreEqual(45, o.Xp, "nine fielded cards x 5 XP"); Assert.AreEqual(9, o.CardsCredited);
            for (int i = 0; i < 9; i++) Assert.AreEqual(5, col[i].trainingXp, "c" + i);
            for (int i = 9; i < 12; i++) Assert.AreEqual(0, col[i].trainingXp, "a card that did not fight gets nothing");
            Assert.AreEqual(1, CardXpSourceRules.WinsToday(w, Day1), "the day counter counts the WIN, not the nine cards");
        }

        [Test]
        public void WinXp_FirstEightWinsPerUtcDay_ThenNothing_AndTheLimitDoesNotCount()
        {
            var w = new CollectionMaterialWallet(); var col = Collection(9);
            for (int i = 0; i < 8; i++) Assert.IsTrue(CardXpSourceRules.ApplyWinXp(w, col, Ids(9), Day1.AddMinutes(i), "m" + i).Applied, "win " + i);
            Assert.AreEqual(40, col[0].trainingXp, "8 wins x 5 XP on each card (below the 100 XP of level 1)");
            CardXpOutcome ninth = CardXpSourceRules.ApplyWinXp(w, col, Ids(9), Day1.AddHours(3), "m9");
            Assert.AreEqual(CardXpResult.DailyLimitReached, ninth.Result); Assert.AreEqual(8, CardXpSourceRules.WinsToday(w, Day1)); Assert.AreEqual(40, col[0].trainingXp);
        }

        [Test]
        public void WinXp_UtcRollover_StartsTheCountAgain_AndOnlyUtcCounts()
        {
            var w = new CollectionMaterialWallet(); var col = Collection(3);
            for (int i = 0; i < 8; i++) CardXpSourceRules.ApplyWinXp(w, col, Ids(3), Day1, "a" + i);
            var late = new DateTime(2026, 11, 18, 23, 59, 59, DateTimeKind.Utc);
            Assert.AreEqual(CardXpResult.DailyLimitReached, CardXpSourceRules.ApplyWinXp(w, col, Ids(3), late, "x").Result, "still the same UTC day");
            var next = new DateTime(2026, 11, 19, 0, 0, 1, DateTimeKind.Utc);
            Assert.IsTrue(CardXpSourceRules.ApplyWinXp(w, col, Ids(3), next, "y").Applied, "after UTC midnight the allowance is back"); Assert.AreEqual(1, CardXpSourceRules.WinsToday(w, next)); Assert.AreEqual(0, CardXpSourceRules.WinsToday(w, Day1));
            var localEvening = new DateTime(2026, 11, 18, 23, 30, 0, DateTimeKind.Local); Assert.AreEqual(localEvening.ToUniversalTime().ToString("yyyy-MM-dd"), CardXpSourceRules.DayKey(localEvening));
        }

        [Test]
        public void WinXp_ASameMatchIdAppliesOnce_ForEveryCard()
        {
            var w = new CollectionMaterialWallet(); var col = Collection(9);
            Assert.IsTrue(CardXpSourceRules.ApplyWinXp(w, col, Ids(9), Day1, "match-1").Applied);
            Assert.AreEqual(CardXpResult.DuplicateWin, CardXpSourceRules.ApplyWinXp(w, col, Ids(9), Day1, "match-1").Result);
            Assert.AreEqual(5, col[0].trainingXp); Assert.AreEqual(5, col[8].trainingXp); Assert.AreEqual(1, CardXpSourceRules.WinsToday(w, Day1));
        }

        [Test]
        public void WinXp_ADuplicatedIdCreditsOnce_AMaxLevelCardIsSkipped_AnUnknownIdIsIgnored()
        {
            var w = new CollectionMaterialWallet(); var col = Collection(3); col[2].cardLevel = CollectionSchemaRules.MaxCardLevel;
            CardXpOutcome o = CardXpSourceRules.ApplyWinXp(w, col, new[] { "c0", "c0", "c2", "ghost" }, Day1, "m");
            Assert.IsTrue(o.Applied); Assert.AreEqual(1, o.CardsCredited); Assert.AreEqual(5, col[0].trainingXp); Assert.AreEqual(0, col[2].trainingXp);
            Assert.AreEqual(1, CardXpSourceRules.WinsToday(w, Day1), "the win still counts");
        }

        [Test]
        public void Training_DebitsGold_Gives500Xp_OncePerUtcDay_AndRollsOver()
        {
            var w = new CollectionMaterialWallet(); CardProgressionRecord c = Card(); int gold = 600;
            CardXpOutcome first = CardXpSourceRules.ApplyTraining(w, c, ref gold, Day1);
            Assert.IsTrue(first.Applied); Assert.AreEqual(580, gold, "20 Gold"); Assert.AreEqual(100, first.Xp);
            CardXpOutcome second = CardXpSourceRules.ApplyTraining(w, c, ref gold, Day1.AddHours(5));
            Assert.AreEqual(CardXpResult.AlreadyDoneToday, second.Result); Assert.AreEqual(580, gold, "the refused call charged nothing");
            Assert.IsTrue(CardXpSourceRules.ApplyTraining(w, c, ref gold, Day1.AddDays(1)).Applied, "next UTC day"); Assert.AreEqual(560, gold);
        }

        [Test]
        public void Training_NotEnoughGold_ChangesNothing_AndDoesNotUseTheDay()
        {
            var w = new CollectionMaterialWallet(); CardProgressionRecord c = Card(); int gold = 19;
            Assert.AreEqual(CardXpResult.NotEnoughGold, CardXpSourceRules.ApplyTraining(w, c, ref gold, Day1).Result);
            Assert.AreEqual(19, gold); Assert.AreEqual(0, c.trainingXp); Assert.IsFalse(CardXpSourceRules.TrainedToday(w, Day1));
            gold = 20; Assert.IsTrue(CardXpSourceRules.ApplyTraining(w, c, ref gold, Day1).Applied);
        }

        [Test]
        public void Xp_BecomesCardLevels_ByTheHundredTimesLevelRule_AndStopsAtTheCap()
        {
            var w = new CollectionMaterialWallet(); CardProgressionRecord c = Card(level: 1, xp: 0); int gold = 100000;
            CardXpOutcome o = CardXpSourceRules.ApplyTraining(w, c, ref gold, Day1);      // 100 XP: level 1 costs 100 -> level 2 with 0 left
            Assert.AreEqual(1, o.LevelsGained); Assert.AreEqual(2, c.cardLevel); Assert.AreEqual(0, c.trainingXp);
            CardProgressionRecord top = Card(level: CollectionSchemaRules.MaxCardLevel);
            Assert.AreEqual(CardXpResult.MaxLevel, CardXpSourceRules.ApplyTraining(w, top, ref gold, Day1.AddDays(2)).Result);
            Assert.AreEqual(100000 - 20, gold, "the capped card was not charged");
        }

        [Test]
        public void Counters_SurviveAWalletCopy_AndAMissingFieldLoadsAsANewDay()
        {
            var w = new CollectionMaterialWallet(); CardProgressionRecord c = Card(); int gold = 5000;
            CardXpSourceRules.ApplyWinXp(w, new System.Collections.Generic.List<CardProgressionRecord> { c }, new[] { "warrior" }, Day1, "m1"); CardXpSourceRules.ApplyTraining(w, c, ref gold, Day1);
            var copy = new CollectionMaterialWallet(); copy.CopyDailyCountersFrom(w);
            Assert.AreEqual(1, CardXpSourceRules.WinsToday(copy, Day1)); Assert.IsTrue(CardXpSourceRules.TrainedToday(copy, Day1));
            var loaded = UnityEngine.JsonUtility.FromJson<CollectionMaterialWallet>("{\"forgeCredits\":3}");
            Assert.AreEqual(0, CardXpSourceRules.WinsToday(loaded, Day1)); Assert.IsFalse(CardXpSourceRules.TrainedToday(loaded, Day1));
        }
    }
}
