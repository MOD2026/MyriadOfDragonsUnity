using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.AI;
using MyriadOfDragons.Data;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2389 (BS P2390): the Avatar levels by a training timer. Relationships only: a win adds no level, a completed timer adds one, the one-level-per-UTC-day rule holds through level 30,
    /// the Training XP respects 30 per win, 120 per UTC day and the 25% floor, the hard cap is 100 (no Paragon) and level 60 is a lock state.
    /// </summary>
    public class AvatarTrainingTests
    {
        private const long Hour = 3600L * 1000L, Day = 24L * Hour;
        private static readonly long Day0 = 20_000L * Day;      // a UTC midnight

        private static PlayerProfile ProfileAt(int level)
        {
            var profile = new PlayerProfile { avatarLevel = level };
            profile.Empire.SetLevels(level, 1, 1);
            profile.Empire.InitializeTCGModifiers();
            return profile;
        }

        [Test]
        public void AWin_AddsNoLevel_EitherOnTheEmpireOrThroughTheProfile()
        {
            PlayerProfile profile = ProfileAt(10);
            profile.Empire.ApplyMatchResult(true);
            Assert.AreEqual(10, profile.Empire.AvatarLevel);
            profile.RecordMatchResult(true);
            Assert.AreEqual(10, profile.avatarLevel);
            Assert.AreEqual(10, profile.Empire.AvatarLevel);
            Assert.AreEqual(1, profile.totalWins, "the record of the match is still kept");
        }

        [Test]
        public void TheDurations_FollowTheFormula_NeverShrinkAsTheLevelRises_AndRefuseLevelsThatCannotBeTrained()
        {
            Assert.AreEqual(0, AvatarTraining.DurationSeconds(1));
            Assert.AreEqual(0, AvatarTraining.DurationSeconds(AvatarTraining.HardCap + 1));
            Assert.AreEqual(100, AvatarTraining.HardCap);
            int previous = 0;
            for (int target = 2; target <= AvatarTraining.HardCap; target++)
            {
                int hours = AvatarTraining.DurationHours(target);
                Assert.Greater(hours, 0, "target " + target);
                Assert.GreaterOrEqual(hours, previous, "target " + target + " is never shorter than the one before it");
                Assert.AreEqual(hours * 3600L, AvatarTraining.DurationSeconds(target));
                previous = hours;
            }
            foreach ((int level, int hours) in new[] { (2, 6), (10, 11), (20, 24), (30, 51), (40, 109), (50, 235), (60, 504), (70, 614), (80, 749), (90, 913), (100, 1113) })
                Assert.AreEqual(hours, AvatarTraining.DurationHours(level), "level " + level);
            Assert.AreEqual(504, AvatarTraining.DurationHours(60), "level 60 is capped at 504 h");
            Assert.Greater(AvatarTraining.DurationHours(61), 504, "above 60 the 2% steps begin");
            Assert.AreEqual(System.Math.Round(504 * System.Math.Pow(1.02, 1)), AvatarTraining.DurationHours(61));
            Assert.AreEqual(System.Math.Round(6 * System.Math.Pow(1.0794, 8)), AvatarTraining.DurationHours(10), "the formula, not a table");
        }

        [Test]
        public void ACompletedTimer_AddsExactlyOneLevel_OnlyWhenItsTimeHasPassed_AndTheTimerIsStoredAsAResearchStyleItem()
        {
            PlayerProfile profile = ProfileAt(5);      // target 6: the formula's hours
            long length = AvatarTraining.DurationHours(6) * Hour;
            Assert.IsTrue(AvatarTraining.Start(profile, Day0));
            Assert.IsTrue(profile.research.items.Any(i => i.itemId == AvatarTraining.ItemId && i.completedRank > 0), "stored in research.items");
            Assert.IsFalse(AvatarTraining.Start(profile, Day0), "only one active timer");
            Assert.IsFalse(AvatarTraining.IsReady(profile, Day0 + length - Hour));
            Assert.IsFalse(AvatarTraining.Collect(profile, Day0 + length - Hour).Done);
            Assert.AreEqual(5, profile.avatarLevel, "nothing before the time");

            AvatarTraining.CollectResult done = AvatarTraining.Collect(profile, Day0 + length + Hour);      // collected offline, long after the timer ended
            Assert.IsTrue(done.Done);
            Assert.AreEqual(6, done.NewLevel);
            Assert.AreEqual(6, profile.avatarLevel); Assert.AreEqual(6, profile.Empire.AvatarLevel);
            Assert.IsFalse(AvatarTraining.IsTraining(profile), "the timer is cleared");
            Assert.IsFalse(AvatarTraining.Collect(profile, Day0 + length + 2 * Hour).Done, "no second level from the same timer");
        }

        [Test]
        public void TheTimer_UsesOnlyNonNegativeIntegerResearchItems_SoTheExistingResearchNormalisationKeepsIt()
        {
            PlayerProfile profile = ProfileAt(5);
            AvatarTraining.Start(profile, Day0 + 3 * Hour);
            AvatarTraining.ApplyWin(profile, Day0 + 4 * Hour);
            foreach (ResearchItemProgress item in profile.research.items.Where(i => i.itemId.StartsWith("AVATAR_TRAIN")))
                Assert.GreaterOrEqual(item.completedRank, 0, item.itemId);
            Assert.AreEqual(profile.research.items.Count, profile.research.items.Select(i => i.itemId).Distinct().Count(), "one entry per item id (the migration keeps the highest of duplicates)");
        }

        [Test]
        public void TheGoldAtLevelsTwoToFour_IsGrantedOnCompletion_AndNotAtOtherLevels()
        {
            foreach (int from in new[] { 1, 2, 3, 4 })
            {
                PlayerProfile profile = ProfileAt(from);
                int goldBefore = profile.gold;
                AvatarTraining.Start(profile, Day0);
                AvatarTraining.CollectResult done = AvatarTraining.Collect(profile, Day0 + 5 * Day);
                Assert.IsTrue(done.Done);
                Assert.AreEqual(LevelProgress.GoldFor(from + 1), profile.gold - goldBefore, "level " + (from + 1));
            }
            Assert.AreEqual(0, LevelProgress.GoldFor(5));
        }

        [Test]
        public void OneLevelPerUtcDay_HoldsThroughLevelThirty_AndNotAbove()
        {
            PlayerProfile profile = ProfileAt(2);      // target 3: 12 h
            Assert.IsTrue(AvatarTraining.Start(profile, Day0));
            Assert.IsTrue(AvatarTraining.Collect(profile, Day0 + 13 * Hour).Done);
            Assert.AreEqual(AvatarTraining.StartStatus.DailyLimit, AvatarTraining.CanStart(profile, Day0 + 14 * Hour), "a second level the same UTC day waits");
            Assert.AreEqual(AvatarTraining.StartStatus.Ok, AvatarTraining.CanStart(profile, Day0 + Day), "the next UTC day it is open");

            PlayerProfile atTwentyNine = ProfileAt(29);      // target 30: still limited
            AvatarTraining.Start(atTwentyNine, Day0); AvatarTraining.Collect(atTwentyNine, Day0 + 4 * Day);
            Assert.AreEqual(30, atTwentyNine.avatarLevel);
            Assert.AreEqual(AvatarTraining.StartStatus.Ok, AvatarTraining.CanStart(atTwentyNine, Day0 + 4 * Day), "target 31 is above the daily rule");

            PlayerProfile atFortyNine = ProfileAt(49);
            AvatarTraining.Start(atFortyNine, Day0); AvatarTraining.Collect(atFortyNine, Day0 + 30 * Day);
            Assert.AreEqual(AvatarTraining.StartStatus.Ok, AvatarTraining.CanStart(atFortyNine, Day0 + 30 * Day), "no daily limit above level 30");
        }

        [Test]
        public void ACompletionNeverLandsTwoLevelsOnOneUtcDay_ThroughLevelThirty_EvenWithEveryWinCut()
        {
            PlayerProfile profile = ProfileAt(1);
            long now = Day0; var completedOnDay = new Dictionary<long, int>();
            for (int step = 0; step < 400 && profile.avatarLevel < 30; step++)
            {
                if (!AvatarTraining.IsTraining(profile)) AvatarTraining.Start(profile, now);
                for (int wins = 0; wins < 6; wins++) AvatarTraining.ApplyWin(profile, now);
                if (AvatarTraining.Collect(profile, now).Done) { long day = now / Day; completedOnDay[day] = completedOnDay.TryGetValue(day, out int n) ? n + 1 : 1; }
                now += 3 * Hour;
            }
            Assert.IsTrue(completedOnDay.Count > 0);
            Assert.IsTrue(completedOnDay.Values.All(n => n == 1), "at most one completed level per UTC day");
        }

        [Test]
        public void AWin_GrantsThirtyTrainingXp_OneXpIsOneMinuteOffTheActiveTimer_ALossAndNoTimerGrantNothing()
        {
            PlayerProfile profile = ProfileAt(5);
            Assert.AreEqual(0, AvatarTraining.ApplyWin(profile, Day0), "no timer, no XP, nothing counted");
            AvatarTraining.Start(profile, Day0);
            long before = AvatarTraining.RemainingSeconds(profile, Day0);
            Assert.AreEqual(AvatarTraining.WinXp, AvatarTraining.ApplyWin(profile, Day0));
            Assert.AreEqual(before - AvatarTraining.WinXp * AvatarTraining.SecondsPerXp, AvatarTraining.RemainingSeconds(profile, Day0), "1 XP = 1 minute");
            // a loss never calls ApplyWin: the remaining time is the clock's alone
            Assert.AreEqual(before - AvatarTraining.WinXp * 60 - 3600, AvatarTraining.RemainingSeconds(profile, Day0 + Hour));
        }

        [Test]
        public void TheTrainingXp_IsAtMostOneHundredTwentyPerUtcDay_AndTheCounterResetsTheNextDay()
        {
            PlayerProfile profile = ProfileAt(20);
            AvatarTraining.Start(profile, Day0);
            int xpToday = 0;
            for (int wins = 0; wins < 20; wins++) xpToday += AvatarTraining.ApplyWin(profile, Day0 + Hour);
            Assert.AreEqual(AvatarTraining.XpPerDay, xpToday, "120 XP a day, however many wins");
            Assert.AreEqual(AvatarTraining.WinXp, AvatarTraining.ApplyWin(profile, Day0 + Day + Hour), "the next UTC day grants again");
            Assert.IsTrue(profile.research.items.All(i => i.completedRank >= 0), "the counters are non-negative research items");
        }

        [Test]
        public void TheTrainingXp_NeverTakesTheTimerBelowTwentyFivePercentOfItsOriginalLength()
        {
            PlayerProfile profile = ProfileAt(1);      // target 2: 6 h, the shortest timer where the floor bites first
            AvatarTraining.Start(profile, Day0);
            long original = AvatarTraining.OriginalSeconds(profile);
            for (int day = 0; day < 20; day++)
                for (int wins = 0; wins < 10; wins++) AvatarTraining.ApplyWin(profile, Day0 + day * Day + Hour);
            Assert.GreaterOrEqual(AvatarTraining.TotalSeconds(profile) * 100, original * AvatarTraining.FloorPercentOfOriginal, "the timer keeps at least 25% of its original length");
            Assert.AreEqual(0, AvatarTraining.ApplyWin(profile, Day0 + 30 * Day), "at the floor nothing more is cut and no XP is used");
        }

        [Test]
        public void TheHardCapIsOneHundred_NoParagon_AndLevelSixtyIsALockStateUntilTheLimitBreakExists()
        {
            PlayerProfile atCap = ProfileAt(99);
            Assert.AreEqual(AvatarTraining.StartStatus.LimitBreakRequired, AvatarTraining.CanStart(atCap, Day0), "level 60 and above: the Limit Break is not built");
            Assert.IsFalse(AvatarTraining.Start(atCap, Day0));
            PlayerProfile at100 = ProfileAt(100);
            Assert.AreEqual(AvatarTraining.StartStatus.AtCap, AvatarTraining.CanStart(at100, Day0));
            Assert.AreEqual(AvatarTraining.StartStatus.LimitBreakRequired, AvatarTraining.CanStart(ProfileAt(60), Day0));
            Assert.AreEqual(AvatarTraining.StartStatus.Ok, AvatarTraining.CanStart(ProfileAt(59), Day0 + 5 * Day), "below 60 training is open");
            PlayerProfile atFiftyNine = ProfileAt(59);
            Assert.IsTrue(AvatarTraining.Start(atFiftyNine, Day0)); Assert.AreEqual(60, AvatarTraining.Collect(atFiftyNine, Day0 + 30 * Day).NewLevel);
            Assert.AreEqual(AvatarTraining.StartStatus.LimitBreakRequired, AvatarTraining.CanStart(atFiftyNine, Day0 + 40 * Day));
            Assert.AreEqual(100, AvatarTraining.EffectiveLevel(150)); Assert.AreEqual(61, AvatarTraining.EffectiveLevel(61), "the AI and the gates read the completed level, not 60");
            Assert.AreEqual(ProfileAt(80).Empire.EffectiveAvatarLevel, 80);
            var scaling = new SoloAIScalingSystem();
            Assert.AreEqual(AIDifficultyTier.Titan, scaling.GenerateAIOpponent(ProfileAt(100).Empire).DifficultyTier, "the AI tier reads the completed level (cap 100)");
            Assert.AreEqual(AIDifficultyTier.Master, scaling.GenerateAIOpponent(ProfileAt(60).Empire).DifficultyTier);
        }

        [Test]
        public void TheAvatarScreen_ShowsTheTrainingLine_TheTimer_AndTheButton_AndALockAtLevelSixty()
        {
            string dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsAvatarTraining_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var spawned = new List<GameObject>();
            try
            {
                SaveSystem.OverrideRootDirectoryForTests(dir); SaveSystem.ResetCurrentProfileForTests();
                foreach (int level in new[] { 4, 60, 85 })
                {
                    PlayerProfile profile = ProfileAt(level);
                    Assert.IsTrue(SaveSystem.Save(profile)); SaveSystem.ResetCurrentProfileForTests();
                    var harness = new GameObject("Training_" + level); spawned.Add(harness);
                    var presenter = harness.AddComponent<AvatarPresenter>(); presenter.Initialize(onBackToHome: null);
                    Transform panel = presenter.CanvasObjectForTests.GetComponentsInChildren<Transform>(true).First(t => t.name == AvatarPresenter.TrainingPanelName);
                    Assert.IsNull(panel.Find("ParagonLabel"), "no Paragon");
                    Assert.IsNotNull(panel.Find(AvatarPresenter.TrainingButtonName), "a Start / Collect button");
                    string timer = panel.Find("TrainingTimer").GetComponent<Text>().text;
                    Assert.IsFalse(string.IsNullOrEmpty(timer), "the timer line");
                    if (level == 60) { Assert.AreEqual("Limit Break required", timer, "the placeholder lock at level 60"); Assert.IsFalse(panel.Find(AvatarPresenter.TrainingButtonName).GetComponent<Button>().interactable); }
                    else Assert.AreEqual("Training: level " + level + " to " + (level + 1), panel.Find("TrainingTitle").GetComponent<Text>().text);
                }
            }
            finally
            {
                foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
                SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}
