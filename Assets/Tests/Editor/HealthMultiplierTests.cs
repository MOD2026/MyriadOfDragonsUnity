using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Battle;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1988 (ruleset r6, step 1): the Health choke point. Pure tests of HealthMultiplier plus the Card wiring. Written, NOT run.</summary>
    public class HealthMultiplierTests
    {
        [TearDown] public void TearDown() { HealthMultiplier.ResetForTests(); }

        [Test] public void Apply_MultiplierOne_IsTheIdentity_ForEveryBaseFrom1To12() { for (int b = 1; b <= 12; b++) Assert.AreEqual(b, HealthMultiplier.Apply(b, 1f)); }

        [Test]
        public void Apply_AtTwoPointFive_RoundsHalfUp()
        {
            int[] expected = { 3, 5, 8, 10, 13, 15, 18, 20, 23, 25, 28, 30 };
            for (int b = 1; b <= 12; b++) Assert.AreEqual(expected[b - 1], HealthMultiplier.Apply(b, 2.5f), "base " + b);
        }

        [Test]
        public void Apply_IsMonotoneInTheBase_AndInTheMultiplier()
        {
            foreach (float m in new[] { 1f, 1.5f, 2f, 2.5f, 3f }) for (int b = 1; b < 12; b++) Assert.LessOrEqual(HealthMultiplier.Apply(b, m), HealthMultiplier.Apply(b + 1, m));
            for (int b = 1; b <= 12; b++) Assert.LessOrEqual(HealthMultiplier.Apply(b, 2f), HealthMultiplier.Apply(b, 2.5f));
        }

        [Test] public void Apply_NeverBelowOne_ForAPositiveBase() { Assert.AreEqual(1, HealthMultiplier.Apply(1, 0.5f)); Assert.AreEqual(1, HealthMultiplier.Apply(1, 0.1f)); Assert.AreEqual(0, HealthMultiplier.Apply(0, 2.5f)); Assert.AreEqual(-3, HealthMultiplier.Apply(-3, 2.5f)); }

        [Test] public void Apply_DoesNotUseBankersRounding() { foreach (int odd in new[] { 1, 3, 5, 7, 9, 11 }) Assert.AreEqual((int)System.Math.Floor(odd * 2.5 + 0.5), HealthMultiplier.Apply(odd, 2.5f), "an odd base gives x.5 and rounds UP: " + odd); }

        [Test] public void ReadConfig_MissingOrMalformedText_IsOne() { Assert.AreEqual(1f, HealthMultiplier.ReadConfig(null)); Assert.AreEqual(1f, HealthMultiplier.ReadConfig("")); Assert.AreEqual(1f, HealthMultiplier.ReadConfig("{not json")); Assert.AreEqual(1f, HealthMultiplier.ReadConfig("{\"healthMultiplier\":0}")); }

        [Test] public void ReadConfig_ReadsTheValue() { Assert.AreEqual(2.5f, HealthMultiplier.ReadConfig("{\"healthMultiplier\":2.5}")); }

        [Test] public void Multiplier_IsClampedToTheSaneRange() { Assert.AreEqual(0.5f, HealthMultiplier.Clamp(0.01f)); Assert.AreEqual(10f, HealthMultiplier.Clamp(99f)); Assert.AreEqual(1f, HealthMultiplier.Clamp(float.NaN)); HealthMultiplier.SetForTests(99f); Assert.AreEqual(10f, HealthMultiplier.Multiplier); }

        [Test] public void ShippedConfig_IsTheLockedTwoPointFive() { var t = UnityEngine.Resources.Load<UnityEngine.TextAsset>("Config/battle_tuning"); Assert.IsNotNull(t); Assert.AreEqual(2.5f, HealthMultiplier.ReadConfig(t.text)); }

        // ----- Card wiring (CardHealthTests) -----

        private static Card Make(int attack, int health, int rarity = 3, string type = "knight") =>
            Card.FromData(new CardData { id = "hm", name = "hm", art_file = "hm.png", element = "Andras", type = type, rarity = rarity, attack = attack, health = health });

        [Test] public void Health_IsDerivedFromTheBase_ForEveryCard() { HealthMultiplier.SetForTests(2.5f); Card c = Make(3, 3); Assert.AreEqual(3, c.BaseHealth); Assert.AreEqual(8, c.Health); HealthMultiplier.SetForTests(1f); Assert.AreEqual(3, c.Health); }

        [Test] public void WithStatBonus_AddsToTheBase_ThenTheMultiplierApplies() { HealthMultiplier.SetForTests(2.5f); Card c = Make(3, 3).WithStatBonus(0, 1); Assert.AreEqual(4, c.BaseHealth); Assert.AreEqual(10, c.Health); }

        [Test]
        public void EvolutionStatBonus_WeakerAxisTest_UsesTheBase_NotTheDerivedHealth()
        {
            HealthMultiplier.SetForTests(2.5f);
            Card c = Make(4, 4, 4, "knight");      // base 4/4: a tie, the bonus goes to Health; the derived Health 10 must not make Attack look like the weaker axis
            Assert.AreEqual((4, 5), (c.Attack + EvolutionStatBonus.BonusFor(c.Attack, c.BaseHealth, 3).attack, c.BaseHealth + EvolutionStatBonus.BonusFor(c.Attack, c.BaseHealth, 3).health));
            Assert.AreEqual(HealthMultiplier.Apply(5), EvolutionStatBonus.Adjusted(c, 3).health);
            Assert.AreEqual(4, EvolutionStatBonus.Adjusted(c, 3).attack);
            Assert.AreEqual(HealthMultiplier.Apply(5), EvolutionStatBonus.Apply(c, 3).Health);
        }

        [Test] public void EvolutionStatBonus_StatMaxCap_AppliesToTheBase() { Assert.AreEqual((0, 0), EvolutionStatBonus.BonusFor(12, 12, 3)); Assert.AreEqual((0, 1), EvolutionStatBonus.BonusFor(12, 11, 3)); }

        [Test]
        public void BattleCardInstance_MaxHealth_IsTheDerivedHealthPlusTheFlatLaneBonus()
        {
            HealthMultiplier.SetForTests(2.5f);
            Card c = Make(3, 3);
            var unit = new BattleCardInstance(c, true, 0, 1, 1, 1);      // flat lane bonus +1 (Middle)
            Assert.AreEqual(8 + 1, unit.MaxHealth, "the lane bonus is added AFTER the multiplier and is not multiplied");
        }

        [Test] public void CardContentFingerprint_MovesWithTheMultiplier() { HealthMultiplier.SetForTests(1f); string a = BattleRulesetFingerprints.CardContent(new[] { Make(3, 3) }); HealthMultiplier.SetForTests(2.5f); string b = BattleRulesetFingerprints.CardContent(new[] { Make(3, 3) }); Assert.AreNotEqual(a, b); }
    }
}
