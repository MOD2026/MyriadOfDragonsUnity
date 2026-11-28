using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1988 (P2136): the enemy skill level BY STAGE (Config/beta_stage_data.json, field enemySkillLevel, read by BetaStageData.EnemySkillLevelFor). 0 = the enemy has no skills on that stage; absent = the old behaviour (the chapter, 1 to 3). Written, NOT run.</summary>
    public class EnemySkillLevelByStageTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        [SetUp] public void SetUp() { ReleaseFlags.SetCardSkillsForTests(true); HealthMultiplier.SetForTests(1f); }
        [TearDown] public void TearDown() { ReleaseFlags.SetCardSkillsForTests(null); HealthMultiplier.ResetForTests(); BetaStageData.ResetForTests(); foreach (GameObject g in _spawned) if (g != null) Object.DestroyImmediate(g); _spawned.Clear(); }

        private static Card Warrior() => Card.FromData(new CardData { id = "warrior", name = "w", art_file = "w.png", element = "Andras", type = "warrior", rarity = 3, attack = 3, health = 3 });

        private BattleController Controller()
        {
            var go = new GameObject("EnemySkillLevelCtl") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go);
            BattleController c = go.AddComponent<BattleController>(); var eco = new BattleController.MatchEconomy(60, 60, 5000);
            c.StartMatch(Enumerable.Range(0, 10).Select(_ => Warrior()).ToList(), Enumerable.Range(0, 10).Select(_ => Warrior()).ToList(), eco, eco, 1, null, null, null, 5, 5);
            c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState); return c;
        }

        // ----- the data -----

        [Test] public void Data_EveryOneOfThe63Stages_HasAnEnemySkillLevel() { var rows = BetaStageData.Current.stages; Assert.AreEqual(63, rows.Length); foreach (var r in rows) Assert.GreaterOrEqual(r.enemySkillLevel, 0, r.stageId + ": the field is listed"); }

        [Test]
        public void Stage1_4_IsZero_AndStage1_7_IsTheChapterValue()
        {
            Assert.AreEqual(0, BetaStageData.EnemySkillLevelFor("1-4")); Assert.AreEqual(1, BetaStageData.EnemySkillLevelFor("1-7"));
            Assert.AreEqual(2, BetaStageData.EnemySkillLevelFor("2-5")); Assert.AreEqual(3, BetaStageData.EnemySkillLevelFor("3-12"));
        }

        [Test]
        public void TheFirstTesterBuild_Stages1_1To1_6_And1_12_AreZero_EveryOtherStageKeepsTheChapterValue()
        {
            foreach (var r in BetaStageData.Current.stages)
            {
                bool zero = r.stageId == "1-12" || (r.stageId.StartsWith("1-") && int.Parse(r.stageId.Substring(2)) <= 6);
                int chapter = Mathf.Clamp(int.Parse(r.stageId.Substring(0, r.stageId.IndexOf('-'))), 1, 3);
                Assert.AreEqual(zero ? 0 : chapter, r.enemySkillLevel, r.stageId);
            }
        }

        [Test]
        public void AnAbsentField_UsesTheCurrentBehaviour_TheChapterClampedToOneToThree()
        {
            BetaStageData.SetForTests("{\"stages\":[{\"stageId\":\"1-4\",\"bandTemplate\":\"ch1_c\",\"targetClashes\":8},{\"stageId\":\"2-9\",\"bandTemplate\":\"ch2\",\"targetClashes\":14}],\"tutorial\":[]}");
            Assert.AreEqual(1, BetaStageData.EnemySkillLevelFor("1-4"), "the row has no field: the chapter"); Assert.AreEqual(2, BetaStageData.EnemySkillLevelFor("2-9"));
            Assert.AreEqual(3, BetaStageData.EnemySkillLevelFor("5-5"), "an unlisted stage of a later chapter: clamped to 3"); Assert.AreEqual(1, BetaStageData.EnemySkillLevelFor(null), "no stage: 1");
        }

        [Test] public void AnExplicitZeroInTheFile_IsZero_NotAbsent() { BetaStageData.SetForTests("{\"stages\":[{\"stageId\":\"1-4\",\"enemySkillLevel\":0}],\"tutorial\":[]}"); Assert.AreEqual(0, BetaStageData.EnemySkillLevelFor("1-4")); }

        // ----- the effect on the enemy units -----

        [Test]
        public void Level0_TheEnemyUnitsPlayedOnTheBoard_HaveNoSkill_Level1_HasOne()
        {
            BattleController c = Controller(); c.EnemySkillLevel = 0;
            Assert.IsTrue(c.TryPlayCard(c.EnemyState, c.EnemyState.Hand[0], Lane.Front)); Assert.IsFalse(c.EnemyState.Lanes[Lane.Front].Cards[0].SkillsV2, "level 0: no skill");
            BattleController d = Controller(); d.EnemySkillLevel = 1;
            Assert.IsTrue(d.TryPlayCard(d.EnemyState, d.EnemyState.Hand[0], Lane.Front)); Assert.IsTrue(d.EnemyState.Lanes[Lane.Front].Cards[0].SkillsV2, "level 1: the skill is on");
        }

        [Test]
        public void Level0_TrickleArrivals_AlsoCarryNoSkill_AndLevel1ArrivalsDo()
        {
            BattleController c = Controller(); foreach (Lane l in new[] { Lane.Front, Lane.Middle, Lane.Back }) c.EnemyState.Lanes[l].Cards.Clear();
            c.EnemySkillLevel = 0; Assert.IsFalse(c.ArriveEnemyUnit(Warrior(), Lane.Front).SkillsV2, "an arrival on a level-0 stage has no skill");
            c.EnemySkillLevel = 1; Assert.IsTrue(c.ArriveEnemyUnit(Warrior(), Lane.Middle).SkillsV2);
        }

        [Test]
        public void ASkillWithLevel0_DoesNothing_TheBudgetIsNeverCreated()
        {
            BattleController c = Controller(); c.EnemySkillLevel = 0; c.TryPlayCard(c.EnemyState, c.EnemyState.Hand[0], Lane.Front);
            BattleCardInstance u = c.EnemyState.Lanes[Lane.Front].Cards[0]; Assert.IsNull(u.SkillV2Budget); Assert.AreEqual(CardTriggerAbility.None, u.Ability); Assert.AreEqual(string.Empty, u.SkillV2Archetype);
        }

        [Test]
        public void TheFlagOff_IsUnchanged_LevelZeroIsTheOldNotSupplied()
        {
            ReleaseFlags.SetCardSkillsForTests(false);
            BattleController c = Controller(); c.EnemySkillLevel = 0; c.TryPlayCard(c.EnemyState, c.EnemyState.Hand[0], Lane.Front);
            Assert.IsFalse(c.EnemyState.Lanes[Lane.Front].Cards[0].SkillsV2); Assert.AreEqual(1, c.EnemyState.Lanes[Lane.Front].Cards[0].AbilityMagnitude);
        }

        // ----- the dry run -----

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void TheDryRunSnapshot_CarriesTheSameLevelAsTheLiveMatch(int level)
        {
            BattleController live = Controller(); live.EnemySkillLevel = level;
            var eco = new BattleController.MatchEconomy(60, 60, 300);
            AdaptiveEnemyHp.Snapshot s = AdaptiveEnemyHp.Capture(live, "1-5", false, live.PlayerState.Hand.ToList(), live.EnemyState.Hand.ToList(), eco, eco, 1, null, null, AIDifficultyTier.Novice, AIArchetype.Balanced);
            Assert.AreEqual(level, s.EnemySkillLevel, "the snapshot is frozen with the live level; the dry run installs it on its own controller (AdaptiveEnemyHp.cs: c.EnemySkillLevel = s.EnemySkillLevel)");
            Assert.AreEqual(level, s.WithTarget(9).EnemySkillLevel, "and a retargeted snapshot keeps it");
        }

        [Test]
        public void TheLiveMatchSetup_UsesTheDataFieldForACampaignStage()
        {
            // the one place the level is set for a campaign stage reads BetaStageData.EnemySkillLevelFor: stage 1-4 gives 0, stage 1-7 gives 1
            string src = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "Scripts/UI/GameBootstrap.cs"));
            StringAssert.Contains("EnemySkillLevel = _pendingCampaignStage != null ? BetaStageData.EnemySkillLevelFor(_pendingCampaignStage.stageId) : 1;", src);
        }

        // ----- CR-1988 (P2137): level 0 is REAL: no enemy skill activation in the live match and in the dry run -----

        private static AdaptiveEnemyHp.Snapshot SnapshotAtLevel(BattleController live, int level)
        {
            live.EnemySkillLevel = level;
            live.TryPlayCard(live.PlayerState, live.PlayerState.Hand[0], Lane.Front);      // one player unit so the dry run can start
            var eco = new BattleController.MatchEconomy(60, 60, 300);
            return AdaptiveEnemyHp.Capture(live, "1-4", false, live.PlayerState.Hand.ToList(), live.EnemyState.Hand.ToList(), eco, eco, 1, null, null, AIDifficultyTier.Novice, AIArchetype.Balanced);
        }

        private static (int skilled, int total) EnemyUnitsInTheDryRun(AdaptiveEnemyHp.Snapshot s)
        {
            int skilled = 0, total = 0;
            AdaptiveEnemyHp.DryRunFinishedForTests = c => { foreach (BattleCardInstance u in c.EnemyState.Lanes.Values.SelectMany(l => l.Cards)) { total++; if (u.SkillsV2) skilled++; } };
            try { AdaptiveEnemyHp.Compute(s); } finally { AdaptiveEnemyHp.DryRunFinishedForTests = null; }
            return (skilled, total);
        }

        [Test]
        public void Stage1_4_LiveMatch_EnemyUnitsHaveNoSkill_Stage1_7_Has()
        {
            BattleController c = Controller(); c.EnemySkillLevel = BetaStageData.EnemySkillLevelFor("1-4"); Assert.AreEqual(0, c.EnemySkillLevel);
            Assert.IsTrue(c.TryPlayCard(c.EnemyState, c.EnemyState.Hand[0], Lane.Front)); Assert.IsFalse(c.EnemyState.Lanes[Lane.Front].Cards[0].SkillsV2, "1-4: the units on the board have their skills locked");
            foreach (Lane l in new[] { Lane.Front, Lane.Middle, Lane.Back }) c.EnemyState.Lanes[l].Cards.Clear();
            Assert.IsFalse(c.ArriveEnemyUnit(Warrior(), Lane.Middle).SkillsV2, "1-4: a trickle arrival (a boss second wave unit uses the same call) has its skill locked too");
            BattleController d = Controller(); d.EnemySkillLevel = BetaStageData.EnemySkillLevelFor("1-7");
            Assert.IsTrue(d.TryPlayCard(d.EnemyState, d.EnemyState.Hand[0], Lane.Front)); Assert.IsTrue(d.EnemyState.Lanes[Lane.Front].Cards[0].SkillsV2, "1-7: the chapter level: skills on");
        }

        [Test]
        public void Stage1_4_DryRun_FieldsNoSkilledEnemyUnit_AndTheLiveLevelAgrees()
        {
            BattleController live = Controller(); AdaptiveEnemyHp.Snapshot s = SnapshotAtLevel(live, BetaStageData.EnemySkillLevelFor("1-4"));
            Assert.AreEqual(0, s.EnemySkillLevel, "the snapshot carries the live level");
            (int skilled, int total) = EnemyUnitsInTheDryRun(s);
            Assert.Greater(total, 0, "the dry run fielded enemy units (a dry run that never started proves nothing)"); Assert.AreEqual(0, skilled, "level 0: no enemy unit of the dry run has a skill, so none can activate");
        }

        [Test]
        public void ALevelOneStage_DryRun_FieldsSkilledEnemyUnits_SoTheZeroResultIsTheLevel_NotTheFixture()
        {
            BattleController live = Controller(); AdaptiveEnemyHp.Snapshot s = SnapshotAtLevel(live, 1);
            (int skilled, int total) = EnemyUnitsInTheDryRun(s);
            Assert.Greater(total, 0); Assert.Greater(skilled, 0, "level 1: the Hex-archetype enemy cards carry their skill in the dry run");
        }
    }
}
