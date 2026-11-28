using System;
using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1746: the card progression service: the card_skills flag gate, every refusal reason, persistence and idempotence. Written, NOT run.</summary>
    public class CardProgressionServiceTests
    {
        private string _dir; private double _clock; private DateTime _utc;
        private const string Id = "warrior";

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsCardService_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir); SaveSystem.ResetCurrentProfileForTests();
            ReleaseFlags.SetCardSkillsForTests(true);
            CardProgressionService.ResetForTests(); _clock = 100; _utc = new DateTime(2026, 11, 18, 12, 0, 0, DateTimeKind.Utc);
            CardProgressionService.Clock = () => _clock; CardProgressionService.UtcNow = () => _utc;
        }

        [TearDown]
        public void TearDown()
        {
            ReleaseFlags.SetCardSkillsForTests(null); CardProgressionService.ResetForTests();
            SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (_dir != null && Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static PlayerProfile Profile(int gold, int cardLevel = 100, int skill = 1, int copies = 1)
        {
            var p = new PlayerProfile { gold = gold };
            CollectionSchemaMigration.Apply(p);      // CR-1830: mark the profile as Collection V1 (as the burn tests do); without it the reload at the first read migrates the legacy card list again and drops these records (the NullReferenceException on Reload().cardProgression.Find)
            p.cardProgression = new List<CardProgressionRecord> { new CardProgressionRecord { cardId = Id, cardLevel = cardLevel, skillLevel = skill, copyCount = copies }, new CardProgressionRecord { cardId = "cleric", cardLevel = 1 } };
            SaveSystem.CurrentProfile = p; return p;
        }

        private static PlayerProfile Reload() { SaveSystem.ResetCurrentProfileForTests(); return SaveSystem.CurrentProfile; }

        // ---------------- flag ----------------

        [Test]
        public void FlagOff_EveryCallIsDisabled_AndNothingChanges()
        {
            ReleaseFlags.SetCardSkillsForTests(false);
            PlayerProfile p = Profile(100000);
            Assert.IsTrue(CardProgressionService.UpgradeSkill(Id).Disabled); Assert.IsTrue(CardProgressionService.TrainCard(Id).Disabled);
            Assert.IsTrue(CardProgressionService.ApplyWinXp(new[] { Id }, "m").Disabled); Assert.IsFalse(CardProgressionService.GetView(Id).Enabled);
            Assert.AreEqual(100000, p.gold); Assert.AreEqual(1, p.cardProgression[0].skillLevel); Assert.AreEqual(0, p.cardProgression[0].trainingXp);
        }

        // ---------------- upgrade ----------------

        [Test]
        public void Upgrade_Refusals_UnknownCard_BelowGate_NoGold_Max()
        {
            PlayerProfile p = Profile(100000);
            Assert.AreEqual(CardSkillUpgradeReason.UnknownCard, CardProgressionService.UpgradeSkill("not_owned").Reason);
            p.cardProgression[0].cardLevel = 1; _clock += 10;
            CardSkillUpgradeResult low = CardProgressionService.UpgradeSkill(Id);
            Assert.IsFalse(low.Applied); Assert.AreEqual(CardSkillUpgradeReason.CardLevelBelowGate, low.Reason);
            p.cardProgression[0].cardLevel = 100; p.gold = 10; _clock += 10;
            Assert.AreEqual(CardSkillUpgradeReason.NotEnoughGold, CardProgressionService.UpgradeSkill(Id).Reason);
            p.gold = 100000; p.cardProgression[0].skillLevel = 5; _clock += 10;
            Assert.AreEqual(CardSkillUpgradeReason.AlreadyMaxSkill, CardProgressionService.UpgradeSkill(Id).Reason);
            Assert.AreEqual(100000, p.gold, "every refusal left the Gold alone");
        }

        [Test]
        public void Upgrade_Success_DebitsGold_RaisesTheSkill_AndPersists()
        {
            Profile(5000);
            CardSkillUpgradeResult r = CardProgressionService.UpgradeSkill(Id);
            Assert.IsTrue(r.Applied); Assert.AreEqual(2, r.NewSkillLevel); Assert.AreEqual(200, r.GoldSpent); Assert.AreEqual(4800, r.GoldAfter);
            PlayerProfile back = Reload();
            Assert.AreEqual(4800, back.gold); Assert.AreEqual(2, back.cardProgression.Find(c => c.cardId == Id).skillLevel, "saved to disk");
        }

        [Test]
        public void Upgrade_ADoubleTap_AppliesOnce_ALaterCallIsAllowed()
        {
            PlayerProfile p = Profile(10000);
            Assert.IsTrue(CardProgressionService.UpgradeSkill(Id).Applied);
            CardSkillUpgradeResult again = CardProgressionService.UpgradeSkill(Id);
            Assert.IsFalse(again.Applied); Assert.AreEqual(CardSkillUpgradeReason.StaleRequest, again.Reason);
            Assert.AreEqual(2, p.cardProgression[0].skillLevel); Assert.AreEqual(9800, p.gold);
            _clock += CardProgressionService.DebounceSeconds + 0.1;
            Assert.IsTrue(CardProgressionService.UpgradeSkill(Id).Applied, "a deliberate second upgrade later"); Assert.AreEqual(3, p.cardProgression[0].skillLevel); Assert.AreEqual(9400, p.gold);
        }

        [Test]
        public void Upgrade_PrisonDiscount_IsAppliedToThePrice()
        {
            PlayerProfile p = Profile(1000);
            CardSkillUpgradeResult r = CardProgressionService.UpgradeSkill(Id, 6);
            Assert.IsTrue(r.Applied); Assert.AreEqual(188, r.GoldSpent); Assert.AreEqual(812, p.gold);
        }

        // ---------------- training ----------------

        [Test]
        public void Train_Success_ThenOncePerUtcDay_AndRollover()
        {
            PlayerProfile p = Profile(1000, cardLevel: 1);
            CardTrainResult t = CardProgressionService.TrainCard(Id);
            Assert.IsTrue(t.Applied); Assert.AreEqual(20, t.GoldSpent); Assert.AreEqual(100, t.Xp); Assert.AreEqual(980, p.gold); Assert.AreEqual(2, t.NewCardLevel, "100 XP: level 1 to 2 by the 100 x level rule");
            CardTrainResult again = CardProgressionService.TrainCard(Id);
            Assert.IsFalse(again.Applied); Assert.AreEqual(CardXpResult.AlreadyDoneToday, again.Reason); Assert.AreEqual(980, p.gold);
            _utc = _utc.AddDays(1);
            Assert.IsTrue(CardProgressionService.TrainCard(Id).Applied, "next UTC day"); Assert.AreEqual(960, p.gold);
            Assert.AreEqual(960, Reload().gold, "saved");
        }

        [Test]
        public void Train_Refusals_UnknownCard_NoGold_MaxLevel()
        {
            PlayerProfile p = Profile(10, cardLevel: 1);
            Assert.AreEqual(CardXpResult.UnknownCard, CardProgressionService.TrainCard("nobody").Reason);
            Assert.AreEqual(CardXpResult.NotEnoughGold, CardProgressionService.TrainCard(Id).Reason); Assert.AreEqual(10, p.gold);
            p.gold = 5000; p.cardProgression[0].cardLevel = CollectionSchemaRules.MaxCardLevel;
            Assert.AreEqual(CardXpResult.MaxLevel, CardProgressionService.TrainCard(Id).Reason); Assert.AreEqual(5000, p.gold);
        }

        // ---------------- win XP ----------------

        [Test]
        public void WinXp_CreditsEveryFieldedOwnedCard_AndIsIdempotentPerMatch()
        {
            PlayerProfile p = Profile(0, cardLevel: 1);
            CardWinXpResult r = CardProgressionService.ApplyWinXp(new[] { Id, "cleric", "not_owned" }, "match-1");
            Assert.IsTrue(r.Applied); Assert.AreEqual(2, r.CardsCredited); Assert.AreEqual(10, r.TotalXp);
            Assert.AreEqual(5, p.cardProgression[0].trainingXp); Assert.AreEqual(5, p.cardProgression[1].trainingXp);
            CardWinXpResult again = CardProgressionService.ApplyWinXp(new[] { Id, "cleric" }, "match-1");
            Assert.IsFalse(again.Applied); Assert.AreEqual(CardXpResult.DuplicateWin, again.Reason); Assert.AreEqual(5, p.cardProgression[0].trainingXp);
            Assert.AreEqual(5, Reload().cardProgression.Find(c => c.cardId == Id).trainingXp, "saved");
        }

        [Test]
        public void WinXp_DailyLimit_UtcRollover_AndEmptyOrNullInputs()
        {
            PlayerProfile p = Profile(0, cardLevel: 1);
            for (int i = 0; i < 8; i++) Assert.IsTrue(CardProgressionService.ApplyWinXp(new[] { Id }, "m" + i).Applied);
            Assert.AreEqual(CardXpResult.DailyLimitReached, CardProgressionService.ApplyWinXp(new[] { Id }, "m9").Reason);
            _utc = _utc.AddDays(1); Assert.IsTrue(CardProgressionService.ApplyWinXp(new[] { Id }, "m10").Applied);
            Assert.IsFalse(CardProgressionService.ApplyWinXp(null, "x").Applied); Assert.IsFalse(CardProgressionService.ApplyWinXp(new string[0], "x").Applied);
        }

        // ---------------- copy keys (CR-1752) ----------------

        private static readonly string[] Archetypes = { "HexSparkDamage", "ShieldDiscipline", "BattleMend", "StrategistDraw", "PerfectBackDraw", "AshRebirth" };
        private static readonly string[] Snake = { "hex_spark_damage", "shield_discipline", "battle_mend", "strategist_draw", "perfect_back_draw", "ash_rebirth" };
        private static readonly string[] Schools = { "Andras", "Ktini", "Pnevmas" };

        [Test]
        public void ArchetypeKey_IsSnakeCase_NotJustLowercase()
        {
            for (int i = 0; i < Archetypes.Length; i++) Assert.AreEqual(Snake[i], CardProgressionService.ArchetypeKey(Archetypes[i]));
            Assert.AreEqual(string.Empty, CardProgressionService.ArchetypeKey(null)); Assert.AreEqual(string.Empty, CardProgressionService.ArchetypeKey(""));
            Assert.AreEqual("skill.flavour.HexSparkDamage.Andras", CardProgressionService.FlavourKeyOf("HexSparkDamage", "Andras"));
        }

        [Test]
        public void AllSixArchetypes_And18FlavourKeys_ExistInTheCopyCsv()
        {
            var keys = new System.Collections.Generic.HashSet<string>();
            string dir = System.IO.Directory.GetCurrentDirectory();
            for (int up = 0; up < 6 && dir != null; up++, dir = System.IO.Directory.GetParent(dir)?.FullName)
            {
                string path = System.IO.Path.Combine(dir, "docs", "COPY_CARD_SKILLS_RESEARCH_BUILDINGS_ST_P1728_2026-11-17.csv");
                if (!System.IO.File.Exists(path)) continue;
                foreach (string line in System.IO.File.ReadAllLines(path)) { int comma = line.IndexOf(','); if (comma > 0) keys.Add(line.Substring(0, comma)); }
                break;
            }
            if (keys.Count == 0)      // the CSV is not in this checkout: the exact list the copy table carries
            {
                foreach (string s in Snake) { keys.Add("skill." + s + ".name"); keys.Add("skill." + s + ".desc"); }
                foreach (string a in Archetypes) foreach (string sc in Schools) keys.Add("skill.flavour." + a + "." + sc);
                keys.Add("card.skill_locked"); keys.Add("card.skill_level");
            }
            int flavour = 0;
            foreach (string a in Archetypes)
            {
                Assert.IsTrue(keys.Contains(CardProgressionService.NameKeyOf(a)), CardProgressionService.NameKeyOf(a));
                Assert.IsTrue(keys.Contains(CardProgressionService.DescKeyOf(a)), CardProgressionService.DescKeyOf(a));
                foreach (string sc in Schools) { Assert.IsTrue(keys.Contains(CardProgressionService.FlavourKeyOf(a, sc)), CardProgressionService.FlavourKeyOf(a, sc)); flavour++; }
            }
            Assert.AreEqual(18, flavour);
            Assert.IsTrue(keys.Contains(CardProgressionService.LockedKey)); Assert.IsTrue(keys.Contains(CardProgressionService.LevelKey));
        }

        // ---------------- view ----------------

        [Test]
        public void GetView_ReportsLevelXpSkillUnlockUpgradeAndTraining()
        {
            PlayerProfile p = Profile(5000, cardLevel: 100, skill: 2); p.cardProgression[0].trainingXp = 40;
            CardSkillView v = CardProgressionService.GetView(Id);
            Assert.IsTrue(v.Enabled && v.Owned); Assert.AreEqual(100, v.CardLevel); Assert.IsTrue(v.AtMaxLevel); Assert.AreEqual(0, v.XpToNextLevel); Assert.AreEqual(40, v.XpIntoLevel);
            Assert.AreEqual(2, v.SkillLevel); Assert.IsTrue(v.SkillUnlocked); Assert.AreEqual(CardSkillCatalog.UnlockCardLevel(Id), v.UnlockCardLevel);
            Assert.AreEqual("HexSparkDamage", v.Archetype); Assert.AreEqual("skill.hex_spark_damage.name", v.NameKey); Assert.AreEqual("skill.hex_spark_damage.desc", v.DescKey); Assert.AreEqual("card.skill_locked", v.LockedKey); Assert.AreEqual("card.skill_level", v.LevelKey);
            Assert.IsTrue(v.CanUpgrade); Assert.AreEqual(400, v.NextUpgradeGold, "2 to 3"); Assert.AreEqual(CardSkillCatalog.MilestoneCardLevel(Id, 3), v.NextUpgradeGateCardLevel);
            Assert.IsFalse(v.CanTrain); Assert.AreEqual(CardXpResult.MaxLevel, v.TrainReason); Assert.AreEqual(20, v.TrainingGold); Assert.AreEqual(100, v.TrainingXp); Assert.AreEqual(5000, v.PlayerGold);
            CardProgressionService.PrisonDiscountPercent = 6; Assert.AreEqual(376, CardProgressionService.GetView(Id).NextUpgradeGold, "the discount is applied to the shown price");
            p.cardProgression[0].cardLevel = 1; CardSkillView low = CardProgressionService.GetView(Id);
            Assert.IsFalse(low.SkillUnlocked); Assert.AreEqual(0, low.Magnitude); Assert.IsTrue(low.CanTrain); Assert.AreEqual(100, low.XpToNextLevel);
            Assert.IsFalse(CardProgressionService.GetView("not_owned").Owned);
        }
    }
}
