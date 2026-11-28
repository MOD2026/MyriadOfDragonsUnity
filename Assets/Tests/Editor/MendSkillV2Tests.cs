using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1988 (P1991 S3): Mend V2: up to 3 activations, heals the most wounded ally in the lane after a clash in which an ally was damaged. Written, NOT run.</summary>
    public class MendSkillV2Tests
    {
        [SetUp] public void SetUp() { ReleaseFlags.SetCardSkillsForTests(true); HealthMultiplier.SetForTests(1f); }
        [TearDown] public void TearDown() { ReleaseFlags.SetCardSkillsForTests(null); HealthMultiplier.ResetForTests(); }

        private static Card Make(string id) => Card.FromData(new CardData { id = id, name = id, art_file = id + ".png", element = "Andras", type = "knight", rarity = 3, attack = 3, health = 3 });

        /// <summary>Our lane: a plain ally (slot 0, takes the hits) and a Mend card (the real "forest"); their lane: a sturdy attacker with attack 3 (or nothing).</summary>
        private static (LaneState a, LaneState b, BattleCardInstance ally, BattleCardInstance mender) Board(int skillLevel, bool enemy = true)
        {
            var a = new LaneState(Lane.Middle); var b = new LaneState(Lane.Middle);
            var ally = new BattleCardInstance(Make("plain_ally"), true, 0, 0); ally.BuffMaxHealth(500); ally.ApplyDamage(400);
            var mender = new BattleCardInstance(Make("forest"), true, 0, 0, cardLevel: 100, skillLevel: skillLevel); mender.BuffMaxHealth(500);
            a.Cards.Add(ally); a.Cards.Add(mender);
            if (enemy) { var dummy = new BattleCardInstance(Make("dummy_wall"), false, 0, 0); dummy.BuffMaxHealth(5000); b.Cards.Add(dummy); }
            return (a, b, ally, mender);
        }

        [Test]
        public void Mend_HealsTheMostWoundedAllyInTheLane()
        {
            var (a, b, ally, mender) = Board(3);
            Assert.AreEqual(CardTriggerAbility.BattleMend, mender.Ability); Assert.IsTrue(mender.SkillsV2);
            int before = ally.CurrentHealth, hit = b.Cards[0].Attack;
            LaneBattleResolver.ResolveLaneClash(a, b);
            Assert.AreEqual(before - hit + CardSkillsV2.PerActivation(CardSkillsV2.Mend, 3), ally.CurrentHealth, "damaged by the clash, then healed by one activation");
        }

        [Test]
        public void Mend_NeverAboveMaxHealth()
        {
            var (a, b, ally, mender) = Board(5);
            ally.Heal(ally.MaxHealth - ally.CurrentHealth - 2);      // 2 missing: a heal of 8 must stop at the maximum
            LaneBattleResolver.ResolveLaneClash(a, b);
            Assert.AreEqual(ally.MaxHealth, ally.CurrentHealth);
        }

        [Test]
        public void Mend_NoDamagedAlly_NoActivationSpent()
        {
            var (a, b, ally, mender) = Board(3, enemy: false);
            for (int i = 0; i < 4; i++) LaneBattleResolver.ResolveLaneClash(a, b);
            Assert.AreEqual(0, mender.SkillV2Budget.Used); Assert.AreEqual(3, mender.SkillV2Budget.Remaining);
        }

        [Test]
        public void Mend_StopsAfterThreeActivations()
        {
            var (a, b, ally, mender) = Board(3);
            for (int i = 0; i < 8; i++) LaneBattleResolver.ResolveLaneClash(a, b);
            Assert.AreEqual(3, mender.SkillV2Budget.Used);
        }

        [Test]
        public void Mend_PerActivationAndTotal_MatchTheTable([Values(1, 2, 3, 4, 5)] int level)
        {
            var (a, b, ally, mender) = Board(level);
            int before = ally.CurrentHealth, hits = 0;
            for (int i = 0; i < 8; i++) { hits += b.Cards[0].Attack; LaneBattleResolver.ResolveLaneClash(a, b); }
            Assert.AreEqual(before - hits + CardSkillsV2.TotalFor(CardSkillsV2.Mend, level), ally.CurrentHealth, "three activations in total equal the BS total (6/9/12/18/24)");
        }

        [Test]
        public void Mend_OncePerClash_AndPerCard()
        {
            var (a, b, ally, mender) = Board(3);
            LaneBattleResolver.ResolveLaneClash(a, b);
            Assert.AreEqual(1, mender.SkillV2Budget.Used);
            var second = new BattleCardInstance(Make("forest"), true, 0, 0, cardLevel: 100, skillLevel: 3); second.BuffMaxHealth(500); a.Cards.Add(second);
            int before = ally.CurrentHealth, hit = b.Cards[0].Attack;
            LaneBattleResolver.ResolveLaneClash(a, b);
            Assert.AreEqual(before - hit + 2 * CardSkillsV2.PerActivation(CardSkillsV2.Mend, 3), ally.CurrentHealth, "each Mend card heals once in the clash");
        }

        [Test]
        public void Mend_FlagOff_KeepsTheOldFirstClashHealOfOne()
        {
            ReleaseFlags.SetCardSkillsForTests(false);
            var a = new LaneState(Lane.Middle); var b = new LaneState(Lane.Middle);
            var ally = new BattleCardInstance(Make("plain_ally"), true, 0, 0); ally.BuffMaxHealth(500); ally.ApplyDamage(400);
            var cleric = new BattleCardInstance(Make("cleric"), true, 0, 0); cleric.BuffMaxHealth(500);
            a.Cards.Add(ally); a.Cards.Add(cleric); var dummy = new BattleCardInstance(Make("dummy_wall"), false, 0, 0); dummy.BuffMaxHealth(5000); b.Cards.Add(dummy);
            int before = ally.CurrentHealth, hit = dummy.Attack;
            LaneBattleResolver.ResolveLaneClash(a, b);
            Assert.IsFalse(cleric.SkillsV2); Assert.AreEqual(before - hit + 1, ally.CurrentHealth);
        }
    }
}
