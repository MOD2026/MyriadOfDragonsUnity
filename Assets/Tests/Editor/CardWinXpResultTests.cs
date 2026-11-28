using System;
using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1965: the per-card entries of a win XP result (for the result screen): XP actually granted, level before and after, the skill unlock and the skill cap. Written, NOT run.</summary>
    public class CardWinXpResultTests
    {
        private string _dir; private DateTime _utc;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsWinXpResult_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir); SaveSystem.ResetCurrentProfileForTests();
            ReleaseFlags.SetCardSkillsForTests(true); ReleaseFlags.SetBetaXpMultiplierForTests(null); CardXpSourceRules.ResetForTests();
            CardProgressionService.ResetForTests(); _utc = new DateTime(2026, 11, 18, 12, 0, 0, DateTimeKind.Utc); CardProgressionService.UtcNow = () => _utc;
        }

        [TearDown]
        public void TearDown()
        {
            ReleaseFlags.SetCardSkillsForTests(null); ReleaseFlags.SetBetaXpMultiplierForTests(null); CardXpSourceRules.ResetForTests(); CardProgressionService.ResetForTests();
            SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (_dir != null && Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static PlayerProfile Profile(params CardProgressionRecord[] cards)
        {
            var p = new PlayerProfile(); CollectionSchemaMigration.Apply(p);
            p.cardProgression = new List<CardProgressionRecord>(cards); SaveSystem.CurrentProfile = p; return p;
        }

        private static CardProgressionRecord Rec(string id, int level, int xp = 0) => new CardProgressionRecord { cardId = id, cardLevel = level, trainingXp = xp };

        [Test]
        public void OneCardUnlocksItsSkillOnLevelUp_TheEntryShowsIt()
        {
            int unlock = CardSkillCatalog.UnlockCardLevel("warrior");
            if (unlock < 2) Assert.Inconclusive("the warrior skill unlocks at level 1: no level-up to unlock it");
            int before = unlock - 1;
            Profile(Rec("warrior", before, CollectionTrainingRules.XpCostForNextLevel(before) - CardXpSourceRules.WinXp));      // exactly one win from the next level
            CardWinXpResult r = CardProgressionService.ApplyWinXp(new[] { "warrior" }, "m1");
            Assert.IsTrue(r.Applied); Assert.AreEqual(1, r.Cards.Count);
            CardWinXpCardEntry e = r.Cards[0];
            Assert.AreEqual("warrior", e.CardId); Assert.AreEqual(CardXpSourceRules.WinXp, e.XpGained); Assert.AreEqual(before, e.LevelBefore); Assert.AreEqual(unlock, e.LevelAfter); Assert.IsTrue(e.LeveledUp);
            Assert.IsTrue(e.SkillUnlocked, "the level crossed the unlock level"); Assert.AreEqual("HexSparkDamage", e.SkillArchetype); Assert.AreEqual(unlock, e.SkillUnlockLevel);
            Assert.AreEqual(0, e.SkillCapBefore, "locked before"); Assert.GreaterOrEqual(e.SkillCapAfter, 1, "open after"); Assert.IsTrue(e.SkillCapIncreased); Assert.AreEqual(1, e.SkillLevel);
            Assert.AreEqual(r.LevelsGained, 1); Assert.AreEqual(1, r.CardsCredited); Assert.AreEqual(CardXpSourceRules.WinXp, r.TotalXp, "the existing fields are kept");
        }

        [Test]
        public void ACardAlreadyPastTheUnlock_DoesNotReportAnUnlock_AndALevelWithoutAMilestoneKeepsItsCap()
        {
            int unlock = CardSkillCatalog.UnlockCardLevel("warrior"); int level = unlock + 1;
            Profile(Rec("warrior", level, 0));
            CardWinXpCardEntry e = CardProgressionService.ApplyWinXp(new[] { "warrior" }, "m1").Cards[0];
            Assert.IsFalse(e.SkillUnlocked); Assert.AreEqual(level, e.LevelBefore); Assert.AreEqual(level, e.LevelAfter); Assert.IsFalse(e.LeveledUp);
            Assert.AreEqual(e.SkillCapBefore, e.SkillCapAfter); Assert.IsFalse(e.SkillCapIncreased); Assert.GreaterOrEqual(e.SkillCapBefore, 1);
        }

        [Test]
        public void TwoCardsCredited_TwoEntries_InFieldedOrder_NotTheUnfieldedOne()
        {
            Profile(Rec("warrior", 1), Rec("cleric", 1), Rec("phoenix", 1));
            CardWinXpResult r = CardProgressionService.ApplyWinXp(new[] { "cleric", "warrior" }, "m1");
            Assert.AreEqual(2, r.Cards.Count); Assert.AreEqual(2, r.CardsCredited);
            Assert.AreEqual("cleric", r.Cards[0].CardId); Assert.AreEqual("warrior", r.Cards[1].CardId);
            Assert.AreEqual(CardXpSourceRules.WinXp, r.Cards[0].XpGained); Assert.AreEqual(CardXpSourceRules.WinXp, r.Cards[1].XpGained);
            Assert.AreEqual(2 * CardXpSourceRules.WinXp, r.TotalXp);
        }

        [Test]
        public void CappedXp_IsShownAsGranted_NotAsWanted()
        {
            CardXpSourceRules.SetCapsForTests(CardXpSourceRules.WinXp + 2, 0);      // room for the first card in full and 2 XP for the second
            Profile(Rec("warrior", 1), Rec("cleric", 1), Rec("phoenix", 1));
            CardWinXpResult r = CardProgressionService.ApplyWinXp(new[] { "warrior", "cleric", "phoenix" }, "m1");
            Assert.IsTrue(r.Applied); Assert.AreEqual(2, r.Cards.Count, "a card the cap left nothing for has no entry");
            Assert.AreEqual(CardXpSourceRules.WinXp, r.Cards[0].XpGained); Assert.AreEqual(2, r.Cards[1].XpGained, "the 2 XP the cap left");
            Assert.AreEqual(CardXpSourceRules.WinXp + 2, r.TotalXp);
        }

        [Test]
        public void FlagOff_IsDisabled_WithAnEmptyList()
        {
            ReleaseFlags.SetCardSkillsForTests(false);
            Profile(Rec("warrior", 1));
            CardWinXpResult r = CardProgressionService.ApplyWinXp(new[] { "warrior" }, "m1");
            Assert.IsTrue(r.Disabled); Assert.IsFalse(r.Applied); Assert.IsNotNull(r.Cards); Assert.AreEqual(0, r.Cards.Count);
        }

        [Test]
        public void ARepeatedMatch_AndARefusal_HaveAnEmptyList()
        {
            Profile(Rec("warrior", 1));
            Assert.AreEqual(1, CardProgressionService.ApplyWinXp(new[] { "warrior" }, "same").Cards.Count);
            CardWinXpResult again = CardProgressionService.ApplyWinXp(new[] { "warrior" }, "same");
            Assert.IsFalse(again.Applied); Assert.AreEqual(CardXpResult.DuplicateWin, again.Reason); Assert.AreEqual(0, again.Cards.Count);
            Assert.AreEqual(0, CardProgressionService.ApplyWinXp(null, "x").Cards.Count);
            Assert.AreEqual(0, CardProgressionService.ApplyWinXp(new string[0], "x").Cards.Count);
        }

        [Test]
        public void BuildEntries_IsPure_AndANullOrEmptyInputGivesAnEmptyList()
        {
            Assert.AreEqual(0, CardProgressionService.BuildEntries(null, null).Count);
            Assert.AreEqual(0, CardProgressionService.BuildEntries(new PlayerProfile(), new List<CardXpEntry>()).Count);
            var one = new List<CardXpEntry> { new CardXpEntry("warrior", 5, 1, 1) };
            Assert.AreEqual(1, CardProgressionService.BuildEntries(null, one).Count, "a missing profile only falls back to skill level 1");
            Assert.AreEqual(1, CardProgressionService.BuildEntries(null, one)[0].SkillLevel);
        }
    }
}
