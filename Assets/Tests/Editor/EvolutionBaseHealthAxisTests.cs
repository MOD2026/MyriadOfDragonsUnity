using MyriadOfDragons.Cards;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    public sealed class EvolutionBaseHealthAxisTests
    {
        [Test]
        public void EvolvedArrowAxisIsStableAcrossHealthMultipliers()
        {
            HealthMultiplier.SetForTests(1f);
            Card one = Card.FromData(new CardData { id = "axis_one", name = "axis_one", art_file = "axis_one.png", element = "Andras", type = "warrior", rarity = 4, attack = 4, health = 6 });
            (int oneAttack, int oneHealth) = EvolutionStatBonus.BonusFor(one.Attack, one.BaseHealth, 3);
            HealthMultiplier.SetForTests(2.5f);
            Card two = Card.FromData(new CardData { id = "axis_two", name = "axis_two", art_file = "axis_two.png", element = "Andras", type = "warrior", rarity = 4, attack = 4, health = 6 });
            (int twoAttack, int twoHealth) = EvolutionStatBonus.BonusFor(two.Attack, two.BaseHealth, 3);
            Assert.AreEqual(oneAttack > 0, twoAttack > 0);
            Assert.AreEqual(oneHealth > 0, twoHealth > 0);
            HealthMultiplier.SetForTests(1f);
        }
    }
}
