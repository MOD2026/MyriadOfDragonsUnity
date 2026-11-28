using System.Collections.Generic;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-102: written, NOT run (no test runs without a named decision). Relationships of the evolution step-3 stat bonus.</summary>
    public class EvolutionStatBonusTests
    {
        private static int H(int baseHealth) => MyriadOfDragons.Cards.HealthMultiplier.Apply(baseHealth);

        private static Card Make(string id, int attack, int health) =>
            Card.FromData(new CardData { id = id, name = id, art_file = id + ".png", element = "Andras", type = "knight", rarity = 4, attack = attack, health = health });

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void Steps0To2_ChangeNothing(int step)
        {
            Card c = Make("a", 5, 6);
            Assert.AreSame(c, EvolutionStatBonus.Apply(c, step));
            Assert.AreEqual((c.Attack, c.Health), EvolutionStatBonus.Adjusted(c, step));
        }

        [Test]
        public void Step3_AddsOneToTheWeakerAxis()
        {
            Card lowAttack = Make("a", 4, 6), lowHealth = Make("b", 6, 4);
            Assert.AreEqual((5, H(6)), EvolutionStatBonus.Adjusted(lowAttack, 3));      // CR-1988: the +1 is on the BASE, then the multiplier
            Assert.AreEqual((6, H(5)), EvolutionStatBonus.Adjusted(lowHealth, 3));
        }

        [Test]
        public void Step3_TieGoesToHealth()
        {
            Card tie = Make("t", 5, 5);
            Assert.AreEqual((5, H(6)), EvolutionStatBonus.Adjusted(tie, 3));
        }

        [Test]
        public void Apply_NeverEditsTheBaseCard()
        {
            Card c = Make("a", 4, 6);
            Card adjusted = EvolutionStatBonus.Apply(c, 3);
            Assert.AreNotSame(c, adjusted);
            Assert.AreEqual(4, c.Attack); Assert.AreEqual(H(6), c.Health);
            Assert.AreEqual(5, adjusted.Attack); Assert.AreEqual(c.Id, adjusted.Id); Assert.AreEqual(c.Rarity, adjusted.Rarity); Assert.AreEqual(c.ResourceCost, adjusted.ResourceCost);
        }

        [Test]
        public void Bonus_NeverPassesTheStatScale()
        {
            (int a, int h) = EvolutionStatBonus.BonusFor(12, 12, 3);
            Assert.AreEqual(0, a); Assert.AreEqual(0, h);
        }

        [Test]
        public void ApplyToDeck_OnlyTheGivenDeck_EnemyDeckUntouched()
        {
            Card p = Make("p", 4, 6), e = Make("e", 4, 6);
            var playerDeck = new List<Card> { p };
            var enemyDeck = new List<Card> { e };
            List<Card> fielded = EvolutionStatBonus.ApplyToDeck(playerDeck, id => 3);       // the caller passes only the player's deck
            Assert.AreEqual(5, fielded[0].Attack);
            Assert.AreSame(e, enemyDeck[0]); Assert.AreEqual(4, enemyDeck[0].Attack);
            Assert.AreSame(p, playerDeck[0]);                                                 // the input deck is not rewritten
        }

        [Test]
        public void ApplyToDeck_ReadsTheProfileStep_AndIsDeterministic()
        {
            var profile = new PlayerProfile();
            profile.cardProgression = new List<CardProgressionRecord> { new CardProgressionRecord { cardId = "a", evolutionStep = 3 } };
            var deck = new List<Card> { Make("a", 4, 6), Make("b", 4, 6) };
            List<Card> one = EvolutionStatBonus.ApplyToDeck(deck, profile), two = EvolutionStatBonus.ApplyToDeck(deck, profile);
            Assert.AreEqual(5, one[0].Attack); Assert.AreEqual(4, one[1].Attack);             // "b" has no record: step 0
            for (int i = 0; i < one.Count; i++) { Assert.AreEqual(one[i].Attack, two[i].Attack); Assert.AreEqual(one[i].Health, two[i].Health); }
        }
    }
}
