using System;
using System.Collections.Generic;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1800: the beta XP multiplier (flag beta_xp_multiplier), the XP daily caps, and the QA test-profile helper. Written, NOT run.</summary>
    public class CardXpMultiplierCapTests
    {
        private static readonly DateTime Day1 = new DateTime(2026, 11, 18, 10, 0, 0, DateTimeKind.Utc);

        [SetUp] public void SetUp() { ReleaseFlags.SetBetaXpMultiplierForTests(null); CardXpSourceRules.ResetForTests(); }
        [TearDown] public void TearDown() { ReleaseFlags.SetBetaXpMultiplierForTests(null); CardXpSourceRules.ResetForTests(); }

        private static List<CardProgressionRecord> Col(int n) { var l = new List<CardProgressionRecord>(); for (int i = 0; i < n; i++) l.Add(new CardProgressionRecord { cardId = "c" + i, cardLevel = 1 }); return l; }
        private static List<string> Ids(int n) { var l = new List<string>(); for (int i = 0; i < n; i++) l.Add("c" + i); return l; }

        // ---------------- the flag ----------------

        [Test]
        public void Flag_DefaultsToOne_AndClampsToOneToOneHundred()
        {
            Assert.AreEqual(1, ReleaseFlags.BetaXpMultiplier);
            ReleaseFlags.SetBetaXpMultiplierForTests(0); Assert.AreEqual(1, ReleaseFlags.BetaXpMultiplier);
            ReleaseFlags.SetBetaXpMultiplierForTests(-4); Assert.AreEqual(1, ReleaseFlags.BetaXpMultiplier);
            ReleaseFlags.SetBetaXpMultiplierForTests(8); Assert.AreEqual(8, ReleaseFlags.BetaXpMultiplier);
            ReleaseFlags.SetBetaXpMultiplierForTests(5000); Assert.AreEqual(ReleaseFlags.MaxBetaXpMultiplier, ReleaseFlags.BetaXpMultiplier);
            UnityEngine.TextAsset ta = UnityEngine.Resources.Load<UnityEngine.TextAsset>("Config/release_flags"); Assert.IsNotNull(ta); Assert.IsTrue(ta.text.Contains("\"beta_xp_multiplier\": 1"));
        }

        // ---------------- multiplier 1 = the old behaviour ----------------

        [Test]
        public void MultiplierOne_IsTheOldBehaviour_ForEverySource()
        {
            Assert.AreEqual(5, CardXpCapRules.Multiplied(5)); Assert.AreEqual(0, CardXpCapRules.Multiplied(0)); Assert.AreEqual(0, CardXpCapRules.Multiplied(-3));
            var w = new CollectionMaterialWallet(); var col = Col(3);
            CardXpOutcome win = CardXpSourceRules.ApplyWinXp(w, col, Ids(3), Day1, "m1");
            Assert.AreEqual(3 * CardXpSourceRules.WinXp, win.Xp); Assert.AreEqual(CardXpSourceRules.WinXp, col[0].trainingXp);
            int gold = 1000; var rec = new CardProgressionRecord { cardId = "t", cardLevel = 1 };
            CardXpOutcome tr = CardXpSourceRules.ApplyTraining(w, rec, ref gold, Day1, 0);
            Assert.AreEqual(CardXpSourceRules.TrainingXp, tr.Xp); Assert.AreEqual(1000 - CardXpSourceRules.TrainingGold, gold);
            Assert.AreEqual(77, CardXpCapRules.Grant(new CollectionMaterialWallet(), true, CardXpCapRules.Multiplied(77), Day1), "a burn yield with no multiplier and no cap is exactly the yield");
        }

        // ---------------- multiplier 8 ----------------

        [Test]
        public void MultiplierEight_MultipliesEachSource()
        {
            ReleaseFlags.SetBetaXpMultiplierForTests(8);
            Assert.AreEqual(40, CardXpCapRules.Multiplied(5));
            var w = new CollectionMaterialWallet(); var col = Col(2);
            CardXpOutcome win = CardXpSourceRules.ApplyWinXp(w, col, Ids(2), Day1, "m1");
            Assert.AreEqual(2 * CardXpSourceRules.WinXp * 8, win.Xp); Assert.AreEqual(CardXpSourceRules.WinXp * 8, col[0].trainingXp, "each fielded card gets the multiplied XP");
            int gold = 1000; var rec = new CardProgressionRecord { cardId = "t", cardLevel = 1 };
            CardXpOutcome tr = CardXpSourceRules.ApplyTraining(w, rec, ref gold, Day1, 300);
            Assert.AreEqual((CardXpSourceRules.TrainingXp + 300) * 8, tr.Xp, "the training action with its Training Grounds bonus, multiplied"); Assert.AreEqual(1000 - CardXpSourceRules.TrainingGold, gold, "the Gold price is NOT multiplied");
            Assert.AreEqual(8 * 120, CardXpCapRules.Grant(new CollectionMaterialWallet(), true, CardXpCapRules.Multiplied(120), Day1), "a burn yield");
        }

        [Test]
        public void MultiplierEight_TheDailyCountersStillCountNormally_AndIdempotenceHolds()
        {
            ReleaseFlags.SetBetaXpMultiplierForTests(8);
            var w = new CollectionMaterialWallet(); var col = Col(1);
            for (int i = 0; i < CardXpSourceRules.WinsPerDay; i++) Assert.IsTrue(CardXpSourceRules.ApplyWinXp(w, col, Ids(1), Day1, "m" + i).Applied);
            Assert.AreEqual(CardXpSourceRules.WinsPerDay, CardXpSourceRules.WinsToday(w, Day1), "eight wins count as eight wins");
            Assert.AreEqual(CardXpResult.DailyLimitReached, CardXpSourceRules.ApplyWinXp(w, col, Ids(1), Day1, "extra").Result);
            Assert.AreEqual(CardXpSourceRules.WinsPerDay * CardXpSourceRules.WinXp * 8, TotalXp(col[0]), "the total XP after eight multiplied wins");
            var w2 = new CollectionMaterialWallet(); var col2 = Col(2);
            Assert.IsTrue(CardXpSourceRules.ApplyWinXp(w2, col2, Ids(2), Day1, "same").Applied);
            Assert.AreEqual(CardXpResult.DuplicateWin, CardXpSourceRules.ApplyWinXp(w2, col2, Ids(2), Day1, "same").Result);
            Assert.AreEqual(CardXpSourceRules.WinXp * 8, TotalXp(col2[0]), "the same match id applies once, multiplied once");
            int gold = 1000; var rec = new CardProgressionRecord { cardId = "t", cardLevel = 1 };
            Assert.IsTrue(CardXpSourceRules.ApplyTraining(w, rec, ref gold, Day1.AddDays(1), 0).Applied);
            Assert.AreEqual(CardXpResult.AlreadyDoneToday, CardXpSourceRules.ApplyTraining(w, rec, ref gold, Day1.AddDays(1).AddHours(2), 0).Result, "training is still once a day");
        }

        // XP a card has earned in total: its level costs plus the XP into the level (100 x level rule)
        private static int TotalXp(CardProgressionRecord r) => LevelXp(r) + r.trainingXp;
        private static int LevelXp(CardProgressionRecord r) { int sum = 0; for (int l = 1; l < r.cardLevel; l++) sum += CollectionTrainingRules.XpCostForNextLevel(l); return sum; }

        // ---------------- daily caps ----------------

        [Test]
        public void AccountCap_StopsAllXpTogether_AndRollsOverAtUtcMidnight()
        {
            ReleaseFlags.SetBetaXpMultiplierForTests(8); CardXpSourceRules.SetCapsForTests(100, 0);
            var w = new CollectionMaterialWallet(); var col = Col(3);
            CardXpOutcome win = CardXpSourceRules.ApplyWinXp(w, col, Ids(3), Day1, "m1");      // 40 + 40 + 20 = 100 across the three cards
            Assert.AreEqual(100, win.Xp); Assert.AreEqual(40, col[0].trainingXp); Assert.AreEqual(40, col[1].trainingXp); Assert.AreEqual(20, col[2].trainingXp);
            Assert.AreEqual(0, CardXpCapRules.Remaining(w, false, Day1));
            CardXpOutcome more = CardXpSourceRules.ApplyWinXp(w, col, Ids(3), Day1.AddHours(1), "m2");
            Assert.IsTrue(more.Applied); Assert.AreEqual(0, more.Xp, "the cap is spent: the win counts but gives nothing"); Assert.AreEqual(2, CardXpSourceRules.WinsToday(w, Day1), "the win counter still counts normally");
            int burn = CardXpCapRules.Grant(w, true, 500, Day1.AddHours(2)); Assert.AreEqual(0, burn, "burn XP is under the same account cap");
            Assert.AreEqual(100, CardXpCapRules.Remaining(w, false, Day1.AddDays(1)), "UTC midnight: the full cap is back");
            Assert.AreEqual(40, CardXpSourceRules.ApplyWinXp(w, Col(1), Ids(1), Day1.AddDays(1), "m3").Xp);
        }

        [Test]
        public void BurnCap_LimitsBurnXpAlone_AndTheAccountCapStillBindsTheTotal()
        {
            CardXpSourceRules.SetCapsForTests(0, 30);
            var w = new CollectionMaterialWallet();
            Assert.AreEqual(20, CardXpCapRules.Grant(w, true, 20, Day1)); Assert.AreEqual(10, CardXpCapRules.Grant(w, true, 50, Day1), "clipped to the burn cap"); Assert.AreEqual(0, CardXpCapRules.Grant(w, true, 5, Day1));
            Assert.AreEqual(400, CardXpCapRules.Grant(w, false, 400, Day1), "other sources are not held by the burn cap (no account cap)");
            Assert.AreEqual(30, CardXpCapRules.Grant(w, true, 30, Day1.AddDays(1)), "rolls over at UTC midnight");
            CardXpSourceRules.SetCapsForTests(50, 30); var w2 = new CollectionMaterialWallet();
            Assert.AreEqual(40, CardXpCapRules.Grant(w2, false, 40, Day1)); Assert.AreEqual(10, CardXpCapRules.Grant(w2, true, 30, Day1), "the burn is within its cap of 30 but only 10 is left of the account cap of 50");
        }

        [Test]
        public void TrainingWhenTheCapIsSpent_IsRefused_ChargesNothing_AndDoesNotUseTheDay()
        {
            CardXpSourceRules.SetCapsForTests(100, 0);
            var w = new CollectionMaterialWallet(); CardXpCapRules.Grant(w, false, 100, Day1);
            int gold = 500; var rec = new CardProgressionRecord { cardId = "t", cardLevel = 1 };
            CardXpOutcome o = CardXpSourceRules.ApplyTraining(w, rec, ref gold, Day1, 0);
            Assert.AreEqual(CardXpResult.DailyXpCapReached, o.Result); Assert.AreEqual(500, gold); Assert.AreEqual(0, rec.trainingXp); Assert.IsFalse(CardXpSourceRules.TrainedToday(w, Day1));
            Assert.IsTrue(CardXpSourceRules.ApplyTraining(w, rec, ref gold, Day1.AddDays(1), 0).Applied, "next UTC day");
        }

        [Test]
        public void ProductionCaps_AreZero_NoCapUntilBsAndVsSetThem()
        {
            Assert.AreEqual(0, CardXpSourceRules.DailyAccountXpCap); Assert.AreEqual(0, CardXpSourceRules.BurnXpDailyCap);
            var w = new CollectionMaterialWallet(); Assert.AreEqual(int.MaxValue, CardXpCapRules.Remaining(w, true, Day1)); Assert.AreEqual(1000000, CardXpCapRules.Grant(w, true, 1000000, Day1));
        }

        [Test]
        public void CapCounters_SurviveAWalletCopy_AndAMissingFieldLoadsAsANewDay()
        {
            CardXpSourceRules.SetCapsForTests(100, 0); var w = new CollectionMaterialWallet(); CardXpCapRules.Grant(w, false, 60, Day1);
            var copy = new CollectionMaterialWallet(); copy.CopyDailyCountersFrom(w); Assert.AreEqual(40, CardXpCapRules.Remaining(copy, false, Day1));
            var loaded = UnityEngine.JsonUtility.FromJson<CollectionMaterialWallet>("{\"forgeCredits\":3}"); Assert.AreEqual(100, CardXpCapRules.Remaining(loaded, false, Day1));
        }

        // ---------------- the QA test-profile helper ----------------

        [Test]
        public void TestProfile_DoesNothingUnlessAvailable_AndMarksTheAccountWhenUsed()
        {
            var p = new PlayerProfile { cardProgression = new List<CardProgressionRecord> { new CardProgressionRecord { cardId = "warrior", cardLevel = 3, skillLevel = 1 } } };
            Assert.IsFalse(CardTestProfile.Available, "flag 1 and no -test-level argument");
            Assert.IsFalse(CardTestProfile.SetLevels(p, "warrior", 50, 4)); Assert.AreEqual(3, p.cardProgression[0].cardLevel); Assert.IsFalse(CardTestProfile.IsTestAccount(p));
            ReleaseFlags.SetBetaXpMultiplierForTests(8); Assert.IsTrue(CardTestProfile.Available, "the multiplier above 1 makes it available");
            Assert.IsTrue(CardTestProfile.SetLevels(p, "warrior", 50, 4)); Assert.AreEqual(50, p.cardProgression[0].cardLevel); Assert.AreEqual(4, p.cardProgression[0].skillLevel); Assert.IsTrue(CardTestProfile.IsTestAccount(p));
            Assert.IsTrue(CardTestProfile.SetLevels(p, "warrior", 999, 99)); Assert.AreEqual(CollectionSchemaRules.MaxCardLevel, p.cardProgression[0].cardLevel, "clamped to 100"); Assert.AreEqual(5, p.cardProgression[0].skillLevel, "clamped to 5");
            Assert.IsTrue(CardTestProfile.SetLevels(p, "warrior", -3, -3)); Assert.AreEqual(1, p.cardProgression[0].cardLevel); Assert.AreEqual(1, p.cardProgression[0].skillLevel);
            Assert.IsFalse(CardTestProfile.SetLevels(p, "not_owned", 10, 2), "an unowned card is not created");
            var copy = new CollectionMaterialWallet(); copy.CopyDailyCountersFrom(p.collectionWallet); Assert.AreEqual(CardTestProfile.MarkerValue, copy.testAccountMarker, "the marker survives a wallet copy");
        }

        [Test]
        public void TestProfile_TheCommandLineArgumentMakesItAvailable()
        {
            Assert.IsTrue(CardTestProfile.ArgPresent(new[] { "game.exe", "-test-level" })); Assert.IsTrue(CardTestProfile.ArgPresent(new[] { "-TEST-LEVEL" }));
            Assert.IsFalse(CardTestProfile.ArgPresent(new[] { "-test" })); Assert.IsFalse(CardTestProfile.ArgPresent(null));
            var p = new PlayerProfile { cardProgression = new List<CardProgressionRecord> { new CardProgressionRecord { cardId = "warrior", cardLevel = 1 } } };
            Assert.IsTrue(CardTestProfile.SetLevels(p, "warrior", 20, 3, true)); Assert.IsFalse(CardTestProfile.SetLevels(p, "warrior", 30, 3, false));
        }
    }
}
