using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1988 (P1991 S5): Ash V2, a RECURRING HEAL (BS P1927): own HP below 50 percent at clash start, once per clash, up to 4 activations; it replaces survive-lethal. Written, NOT run.</summary>
    public class AshSkillV2Tests
    {
        [SetUp] public void SetUp() { ReleaseFlags.SetCardSkillsForTests(true); HealthMultiplier.SetForTests(1f); }
        [TearDown] public void TearDown() { ReleaseFlags.SetCardSkillsForTests(null); HealthMultiplier.ResetForTests(); }

        private static BattleCardInstance Phoenix(int level, int maxHealth = 100, int hurtTo = 40)
        {
            var c = Card.FromData(new CardData { id = "phoenix", name = "phoenix", art_file = "phoenix.png", element = "Andras", type = "warrior", rarity = 6, attack = 6, health = 6 });
            var u = new BattleCardInstance(c, true, 0, 0, cardLevel: 100, skillLevel: level); u.BuffMaxHealth(maxHealth - u.MaxHealth); u.ApplyDamage(u.CurrentHealth - hurtTo); return u;
        }

        [Test]
        public void Ash_OnlyBelowHalfHealthAtClashStart()
        {
            BattleCardInstance u = Phoenix(3, 100, 50);      // exactly half: not below
            Assert.AreEqual(CardTriggerAbility.AshRebirth, u.Ability); Assert.IsTrue(u.SkillsV2);
            Assert.IsFalse(u.TryAshHeal(), "50 of 100 is not below 50 percent");
            u.ApplyDamage(1);
            Assert.IsTrue(u.TryAshHeal(), "49 of 100 is");
        }

        [TestCase(1, 1)] [TestCase(2, 2)] [TestCase(3, 3)] [TestCase(4, 4)] [TestCase(5, 6)]
        public void Ash_PerActivation_ForEachLevel(int level, int perActivation)
        {
            BattleCardInstance u = Phoenix(level); int before = u.CurrentHealth;
            Assert.IsTrue(u.TryAshHeal()); Assert.AreEqual(before + perActivation, u.CurrentHealth);
        }

        [Test]
        public void Ash_OncePerClash()
        {
            BattleCardInstance u = Phoenix(3);
            Assert.IsTrue(u.TryAshHeal()); Assert.IsFalse(u.TryAshHeal(), "a second heal in the same clash"); u.EndClash(); Assert.IsTrue(u.TryAshHeal());
        }

        [Test]
        public void Ash_StopsAfterFourActivations()
        {
            BattleCardInstance u = Phoenix(1, 1000, 10); int n = 0;
            for (int clash = 0; clash < 10; clash++) { if (u.TryAshHeal()) n++; u.EndClash(); }
            Assert.AreEqual(4, n); Assert.AreEqual(4, u.SkillV2Budget.Used);
        }

        [Test]
        public void Ash_TotalPerBattle_EqualsTheTable([Values(1, 2, 3, 4, 5)] int level)
        {
            BattleCardInstance u = Phoenix(level, 1000, 10); int before = u.CurrentHealth;
            for (int clash = 0; clash < 10; clash++) { u.TryAshHeal(); u.EndClash(); }
            Assert.AreEqual(before + CardSkillsV2.TotalFor(CardSkillsV2.Ash, level), u.CurrentHealth);
        }

        [Test]
        public void Ash_NeverAboveMaxHealth_AndAHealDoesNotRaiseItAbove50PercentTwice()
        {
            BattleCardInstance u = Phoenix(5, 100, 49); Assert.IsTrue(u.TryAshHeal()); u.EndClash(); Assert.AreEqual(55, u.CurrentHealth); Assert.IsFalse(u.TryAshHeal(), "55 of 100 is no longer below half");
        }

        [Test]
        public void Ash_NoLongerSurvivesLethalDamage_TheOldRuleIsReplaced()
        {
            BattleCardInstance u = Phoenix(5, 100, 100); u.ApplyDamage(500); Assert.IsFalse(u.IsAlive);
        }

        [Test]
        public void Ash_Silenced_DoesNothing_AndSpendsNothing() { BattleCardInstance u = Phoenix(3); u.ApplySilence(1); Assert.IsFalse(u.TryAshHeal()); Assert.AreEqual(0, u.SkillV2Budget.Used); }

        [Test]
        public void Ash_InTheResolver_HealsAtClashStart_BeforeTheDamage()
        {
            var a = new LaneState(Lane.Middle); var b = new LaneState(Lane.Middle);
            BattleCardInstance u = Phoenix(3, 100, 40); a.Cards.Add(u);
            var dummy = new BattleCardInstance(Card.FromData(new CardData { id = "dummy_wall", name = "d", art_file = "d.png", element = "Andras", type = "knight", rarity = 3, attack = 3, health = 3 }), false, 0, 0); dummy.BuffMaxHealth(5000); b.Cards.Add(dummy);
            LaneBattleResolver.ResolveLaneClash(a, b);
            Assert.AreEqual(40 + CardSkillsV2.PerActivation(CardSkillsV2.Ash, 3) - dummy.Attack, u.CurrentHealth, "healed first, then hit");
        }

        [Test]
        public void Ash_NoRecursion_TheHealItselfTriggersNoOtherSkill() { BattleCardInstance u = Phoenix(3); u.TryAshHeal(); Assert.AreEqual(1, u.SkillV2Budget.Used, "only its own budget moved"); }

        [Test]
        public void Ash_FlagOff_KeepsTheOldSurviveLethalAtOneHealth()
        {
            ReleaseFlags.SetCardSkillsForTests(false);
            var c = Card.FromData(new CardData { id = "phoenix", name = "phoenix", art_file = "phoenix.png", element = "Andras", type = "warrior", rarity = 6, attack = 6, health = 6 });
            var u = new BattleCardInstance(c, true, 0, 0); u.ApplyDamage(999);
            Assert.IsTrue(u.IsAlive); Assert.AreEqual(1, u.CurrentHealth);
        }
    }
}
