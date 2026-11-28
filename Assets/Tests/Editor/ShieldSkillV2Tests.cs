using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1988 (P1991 S4): Shield V2: up to 2 activations, one per clash, each reducing the hit by the per-activation amount (floored at 0). Written, NOT run.</summary>
    public class ShieldSkillV2Tests
    {
        [SetUp] public void SetUp() { ReleaseFlags.SetCardSkillsForTests(true); HealthMultiplier.SetForTests(1f); }
        [TearDown] public void TearDown() { ReleaseFlags.SetCardSkillsForTests(null); HealthMultiplier.ResetForTests(); }

        private static BattleCardInstance Knight(int level)
        {
            var c = Card.FromData(new CardData { id = "cyclops", name = "cyclops", art_file = "cyclops.png", element = "Andras", type = "knight", rarity = 4, attack = 4, health = 4 });
            var u = new BattleCardInstance(c, true, 0, 0, cardLevel: 100, skillLevel: level); u.BuffMaxHealth(1000); return u;
        }

        private static int Taken(BattleCardInstance u, int hit) { int before = u.CurrentHealth; u.ApplyDamage(hit); return before - u.CurrentHealth; }

        [Test]
        public void Shield_ReducesTheFirstTwoHitsOnly()
        {
            BattleCardInstance u = Knight(3); Assert.AreEqual(CardTriggerAbility.ShieldDiscipline, u.Ability); Assert.IsTrue(u.SkillsV2);
            int per = CardSkillsV2.PerActivation(CardSkillsV2.Shield, 3);
            Assert.AreEqual(10 - per, Taken(u, 10)); u.EndClash();
            Assert.AreEqual(10 - per, Taken(u, 10)); u.EndClash();
            Assert.AreEqual(10, Taken(u, 10), "the third hit is not reduced: two activations per battle"); Assert.AreEqual(2, u.SkillV2Budget.Used);
        }

        [Test] public void Shield_FlooredAtZero() { BattleCardInstance u = Knight(5); Assert.AreEqual(0, Taken(u, 3), "a reduction of 5 on a hit of 3 leaves 0, never a heal"); }

        [TestCase(1, 1)] [TestCase(2, 2)] [TestCase(3, 3)] [TestCase(4, 4)] [TestCase(5, 5)]
        public void Shield_PerActivation_ForEachLevel(int level, int perActivation) => Assert.AreEqual(20 - perActivation, Taken(Knight(level), 20));

        [Test]
        public void Shield_OnePerClash_EvenWithTwoHitsInOneClash()
        {
            BattleCardInstance u = Knight(3); int per = CardSkillsV2.PerActivation(CardSkillsV2.Shield, 3);
            Assert.AreEqual(10 - per, Taken(u, 10)); Assert.AreEqual(10, Taken(u, 10), "a second hit in the same clash (e.g. a spell and the lane) is not reduced");
            Assert.AreEqual(1, u.SkillV2Budget.Used);
        }

        [Test]
        public void Shield_DoesNotStackWithTheSpellShield_TheReductionComesFirst()
        {
            BattleCardInstance u = Knight(3); u.ApplyShield(3); int per = CardSkillsV2.PerActivation(CardSkillsV2.Shield, 3);
            Assert.AreEqual(10 - per - 3, Taken(u, 10), "the skill reduces the raw hit, then the spell shield absorbs");
        }

        [Test] public void Shield_Silenced_DoesNothing_AndSpendsNothing() { BattleCardInstance u = Knight(3); u.ApplySilence(1); Assert.AreEqual(10, Taken(u, 10)); Assert.AreEqual(0, u.SkillV2Budget.Used); }

        [Test]
        public void Shield_TotalPerBattle_EqualsTheTable([Values(1, 2, 3, 4, 5)] int level)
        {
            BattleCardInstance u = Knight(level); int taken = 0;
            for (int clash = 0; clash < 5; clash++) { taken += Taken(u, 100); u.EndClash(); }
            Assert.AreEqual(500 - CardSkillsV2.TotalFor(CardSkillsV2.Shield, level), taken);
        }

        [Test]
        public void Shield_FlagOff_KeepsTheOldFirstHitReductionOfOne()
        {
            ReleaseFlags.SetCardSkillsForTests(false);
            var c = Card.FromData(new CardData { id = "novice_knight", name = "k", art_file = "k.png", element = "Andras", type = "knight", rarity = 2, attack = 2, health = 2 });
            var u = new BattleCardInstance(c, true, 0, 0); u.BuffMaxHealth(1000);
            Assert.IsFalse(u.SkillsV2); Assert.AreEqual(9, Taken(u, 10)); Assert.AreEqual(10, Taken(u, 10));
        }
    }
}
