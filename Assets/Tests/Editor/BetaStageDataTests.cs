using System.Linq;
using System.Text.RegularExpressions;
using MyriadOfDragons.Battle;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1988 (r6 step 5): the beta stage data (63 rows, tutorial encounters as config). Written, NOT run.</summary>
    public class BetaStageDataTests
    {
        [TearDown] public void TearDown() { BetaStageData.ResetForTests(); }

        private static bool CardExists(string id) => Regex.IsMatch(Resources.Load<TextAsset>("Data/card_data").text, "\"id\":\\s*\"" + Regex.Escape(id) + "\"");
        private static int RarityOf(string id) { Match m = Regex.Match(Resources.Load<TextAsset>("Data/card_data").text, "\"id\":\\s*\"" + Regex.Escape(id) + "\"[^}]*?\"rarity\":\\s*(\\d)"); return m.Success ? int.Parse(m.Groups[1].Value) : -1; }

        [Test] public void Parse_MissingOrMalformedJson_IsEmpty_NeverThrows() { Assert.AreEqual(0, BetaStageData.Parse(null).stages.Length); Assert.AreEqual(0, BetaStageData.Parse("{bad").stages.Length); }

        [Test] public void ShippedFile_IsValid_63Rows_ThreeTutorialEncounters() => Assert.IsEmpty(BetaStageData.Validate(BetaStageData.Current, CardExists), string.Join("\n", BetaStageData.Validate(BetaStageData.Current, CardExists)));

        [Test] public void ShippedFile_BossesAndMajors_AreExactlyTheSpecified() { var s = BetaStageData.Current.stages; CollectionAssert.AreEquivalent(new[] { "1-12", "2-21", "3-30" }, s.Where(r => r.isBoss).Select(r => r.stageId).ToArray()); CollectionAssert.AreEquivalent(new[] { "1-12", "2-21", "3-30" }, s.Where(r => r.wave2).Select(r => r.stageId).ToArray()); CollectionAssert.AreEquivalent(new[] { "1-10", "2-10", "2-20", "3-10", "3-20" }, s.Where(r => r.isMajor).Select(r => r.stageId).ToArray()); }

        [Test] public void ShippedFile_TargetClashes_AreTheFinalTableV10VersionA() { Assert.AreEqual(5, BetaStageData.TargetClashes("1-1")); Assert.AreEqual(6, BetaStageData.TargetClashes("1-2")); Assert.AreEqual(8, BetaStageData.TargetClashes("1-4")); Assert.AreEqual(21, BetaStageData.TargetClashes("3-27")); Assert.AreEqual(21, BetaStageData.TargetClashes("3-29")); Assert.AreEqual(24, BetaStageData.TargetClashes("3-30")); Assert.AreEqual(0, BetaStageData.TargetClashes("9-9")); }

        [Test] public void ShippedFile_EveryTemplate_IsOneOfTheThreeBands_PerChapter() { foreach (var r in BetaStageData.Current.stages) { string ch = r.stageId.Split('-')[0]; Assert.AreEqual(ch == "1" ? "ch1_c" : ch == "2" ? "ch2" : "ch3_c", r.bandTemplate, r.stageId); } }

        [Test] public void Tutorial_Encounters_AreConfig_ThreeDeployedAndAReserve_AllCardsExistAtRarityFourOrLess()
        {
            Assert.AreEqual(3, BetaStageData.Current.tutorial.Length);
            foreach (BetaTutorialEncounter e in BetaStageData.Current.tutorial)
            {
                Assert.Greater(e.enemyAvatarHp, 0, e.stageId); Assert.AreEqual(3, e.playerDeployed.Length); Assert.AreEqual(e.stageId == "1-3" ? "novice_knight" : "", e.reserve ?? "", e.stageId + ": the reserve only in 1-3");
                foreach (string id in e.playerDeployed.Concat(e.enemyDeck).Concat(string.IsNullOrEmpty(e.reserve) ? new string[0] : new[] { e.reserve })) { Assert.IsTrue(CardExists(id), id); Assert.LessOrEqual(RarityOf(id), 4, id + " rarity"); }
            }
        }

        [Test]
        public void Tutorial_AvatarHp_ComesFromTheFile_NotFromCode()
        {
            BetaStageData.SetForTests("{\"stages\":[],\"tutorial\":[{\"stageId\":\"1-1\",\"enemyAvatarHp\":77,\"seed\":1301,\"expectedClashesMin\":5,\"expectedClashesMax\":6,\"playerDeployed\":[\"a\",\"b\",\"c\"],\"reserve\":\"r\",\"enemyDeck\":[\"x\"]}]}");
            Assert.AreEqual(77, BetaStageData.Tutorial("1-1").enemyAvatarHp); Assert.IsNull(BetaStageData.Tutorial("1-2"));
        }

        [Test]
        public void Tutorial_VerifiedValues_AreTheVsP2011Ones()
        {
            Assert.AreEqual(40, BetaStageData.Tutorial("1-1").enemyAvatarHp); Assert.Greater(BetaStageData.Tutorial("1-1").enemyCardHealth, 0, "P2679: 1-1 enemy card Health is authored data (r11 raised it); the board test asserts every unit carries exactly the row value"); Assert.AreEqual(30, BetaStageData.Tutorial("1-1").enemyCardAttackPercent); Assert.AreEqual(100, BetaStageData.Tutorial("1-1").playerCardHealthPercent);      // P2461 (BS P2458): the frozen 1-1 board
            Assert.AreEqual(40, BetaStageData.Tutorial("1-2").enemyAvatarHp); Assert.AreEqual(25, BetaStageData.Tutorial("1-2").enemyCardHealth); Assert.AreEqual(30, BetaStageData.Tutorial("1-2").enemyCardAttackPercent); Assert.AreEqual(150, BetaStageData.Tutorial("1-2").playerCardHealthPercent);      // 1-2: the same enemy board, starter cards at 150% HP
            Assert.AreEqual(60, BetaStageData.Tutorial("1-3").enemyAvatarHp); Assert.AreEqual(25, BetaStageData.Tutorial("1-3").enemyCardHealth); Assert.AreEqual(30, BetaStageData.Tutorial("1-3").enemyCardAttackPercent); Assert.AreEqual(300, BetaStageData.Tutorial("1-3").playerCardHealthPercent);      // 1-3: starter cards at 300% HP, the reserve unscaled
            Assert.AreEqual(1301, BetaStageData.Tutorial("1-1").seed); Assert.AreEqual(1302, BetaStageData.Tutorial("1-2").seed); Assert.AreEqual(1303, BetaStageData.Tutorial("1-3").seed);
            foreach (string stageId in new[] { "1-1", "1-2", "1-3" }) { BetaTutorialEncounter row = BetaStageData.Tutorial(stageId); Assert.Greater(row.expectedClashesMin, 0, stageId + ": a usable clash window starts above 0"); Assert.LessOrEqual(row.expectedClashesMin, row.expectedClashesMax, stageId + ": the window is not empty"); Assert.LessOrEqual(row.expectedClashesMax, BattleRules.ClassicHardCap, stageId + ": the window sits inside the classic cap"); }      // P2679: the row is the source of truth; the runs below assert against it
        }

        private static MyriadOfDragons.Cards.Card Resolve(string id) => MyriadOfDragons.Cards.Card.FromData(new MyriadOfDragons.Cards.CardData { id = id, name = id, art_file = id + ".png", element = "Andras", type = "knight", rarity = 3, attack = 3, health = 3 });

        [Test]
        public void BuildTutorialPlan_BuildsDeckDeployedReserveHpAndSeedFromTheFile()
        {
            TutorialEncounterPlan p = BetaStageData.BuildTutorialPlan("1-3", Resolve);
            Assert.IsNotNull(p); Assert.AreEqual(60, p.EnemyAvatarHp); Assert.AreEqual(30, p.EnemyCardAttackPercent); Assert.AreEqual(100, p.EnemyCardHealthPercent); Assert.AreEqual(25, p.EnemyCardHealth); Assert.AreEqual(300, p.PlayerCardHealthPercent); Assert.IsTrue(p.HasPlayerAssist); Assert.AreEqual(1303, p.Seed); CollectionAssert.AreEqual(new[] { "ogre", "werewolf", "wood_wizard" }, p.EnemyDeck.Select(c => c.Id).ToArray());
            CollectionAssert.AreEqual(new[] { "warrior", "bunny", "forest" }, p.PlayerDeployed.Select(c => c.Id).ToArray()); Assert.AreEqual("novice_knight", p.Reserve.Id);
            CollectionAssert.AreEqual(new[] { "warrior", "bunny", "forest", "novice_knight" }, p.PlayerDeck().Select(c => c.Id).ToArray());
        }

        [TestCase("1-1")] [TestCase("1-2")]
        public void BuildTutorialPlan_NoReserve_InTheFirstTwoEncounters(string stage) { TutorialEncounterPlan p = BetaStageData.BuildTutorialPlan(stage, Resolve); Assert.IsNull(p.Reserve); Assert.AreEqual(3, p.PlayerDeck().Count); }

        [Test] public void BuildTutorialPlan_UnknownStageOrUnresolvedCard_IsNull() { Assert.IsNull(BetaStageData.BuildTutorialPlan("9-9", Resolve)); Assert.IsNull(BetaStageData.BuildTutorialPlan("1-1", id => null)); Assert.IsNull(BetaStageData.BuildTutorialPlan("1-1", null)); }

        [Test]
        public void Validate_Reserve_RequiredOnlyIn1_3()
        {
            var f = BetaStageData.Parse(Resources.Load<TextAsset>("Config/beta_stage_data").text);
            Assert.IsEmpty(BetaStageData.Validate(f, CardExists));
            f.tutorial[0].reserve = "novice_knight"; Assert.IsNotEmpty(BetaStageData.Validate(f, CardExists), "1-1 must not carry a reserve");
            f.tutorial[0].reserve = ""; f.tutorial[2].reserve = ""; Assert.IsNotEmpty(BetaStageData.Validate(f, CardExists), "1-3 needs its reserve");
        }

        [Test]
        public void Validate_ReportsTheBrokenRows()
        {
            var f = BetaStageData.Parse(Resources.Load<TextAsset>("Config/beta_stage_data").text);
            f.stages[0].bandTemplate = "nope"; f.stages[1].targetClashes = 0; f.stages[2].wave2 = true; f.stages[3].stageId = f.stages[4].stageId; f.tutorial[0].enemyAvatarHp = 0; f.tutorial[1].playerDeployed = new[] { "a" };
            Assert.GreaterOrEqual(BetaStageData.Validate(f, CardExists).Count, 6);
            Assert.IsNotEmpty(BetaStageData.Validate(new BetaStageDataFile { stages = new BetaStageRow[0], tutorial = new BetaTutorialEncounter[0] }, CardExists));
        }
    }
}
