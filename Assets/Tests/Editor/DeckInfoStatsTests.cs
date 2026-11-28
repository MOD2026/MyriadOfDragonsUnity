using System.Linq;
using NUnit.Framework;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class DeckInfoStatsTests
    {
        private static DeckInfoStats.CardEntry C(int cost, int atk, int hp, CardElement e, CardClass c, SkillTag f, Lane? lane = null)
            => new DeckInfoStats.CardEntry(cost, atk, hp, e, c, f, lane);

        [Test] public void EmptyDeck_IsInvalidAndHasZeroBuckets()
        {
            var r = DeckInfoStats.Build(null);
            Assert.AreEqual("0 / 10", r.Validity); Assert.IsFalse(r.IsValid); Assert.AreEqual(0, r.Costs.Sum());
        }

        [Test] public void HistogramsElementsAndClassesSumToDeckSize()
        {
            var cards = Enumerable.Range(0, 10).Select(i => C(i % 6 + 1, 3, 4, (CardElement)(i % 3), (CardClass)(i % 4), SkillTag.None));
            var r = DeckInfoStats.Build(cards);
            Assert.AreEqual(10, r.Costs.Sum()); Assert.AreEqual(10, r.Elements.Values.Sum()); Assert.AreEqual(10, r.Classes.Values.Sum());
        }

        [Test] public void LaneTotalsIncludeOnlyTheirOwnBonuses()
        {
            var r = DeckInfoStats.Build(new[] { C(1, 5, 6, CardElement.Andras, CardClass.Warrior, SkillTag.None, Lane.Front), C(2, 4, 7, CardElement.Ktini, CardClass.Knight, SkillTag.None, Lane.Middle), C(3, 8, 9, CardElement.Pnevmas, CardClass.Perfect, SkillTag.None, Lane.Back) }, 3);
            Assert.AreEqual(6, r.Lanes[Lane.Front].Attack); Assert.AreEqual(6, r.Lanes[Lane.Front].Health);
            Assert.AreEqual(4, r.Lanes[Lane.Middle].Attack); Assert.AreEqual(8, r.Lanes[Lane.Middle].Health);
            Assert.AreEqual((int)BattleRules.BackLaneResourcePerClash, r.Lanes[Lane.Back].Energy);
        }

        [Test] public void PairIsActiveAndSingleIsNearCompletion()
        {
            var r = DeckInfoStats.Build(new[] { C(1, 1, 1, CardElement.Andras, CardClass.Warrior, SkillTag.DivineHeal), C(2, 1, 1, CardElement.Andras, CardClass.Warrior, SkillTag.DivineHeal), C(3, 1, 1, CardElement.Ktini, CardClass.Warrior, SkillTag.VenomStrike) }, 3);
            Assert.IsTrue(r.Synergies.Any(s => s.Family == SkillTag.DivineHeal && s.Active)); Assert.IsTrue(r.NearCompletions.Any(s => s.Family == SkillTag.VenomStrike));
        }

        [Test] public void TotalsAreTheSumOfTheLanesPlusEverySynergyBonus_AndAnAddedCardNeverLowersThem()
        {
            var two = new[] { C(1, 5, 6, CardElement.Andras, CardClass.Warrior, SkillTag.DivineHeal, Lane.Front), C(2, 4, 7, CardElement.Ktini, CardClass.Knight, SkillTag.DivineHeal, Lane.Middle) };
            var r = DeckInfoStats.Build(two, 3);
            int laneAtk = r.Lanes.Values.Sum(l => l.Attack), laneHp = r.Lanes.Values.Sum(l => l.Health);
            Assert.AreEqual(laneAtk + r.Synergies.Sum(s => s.AttackBonus), r.TotalAttack, "ATK = lanes + synergy");
            Assert.AreEqual(laneHp + r.Synergies.Sum(s => s.HealthBonus), r.TotalHealth, "HP = lanes + synergy");
            Assert.Greater(r.Synergies.Count, 0, "a pair of one tag is an active synergy");
            var three = two.Concat(new[] { C(3, 8, 9, CardElement.Pnevmas, CardClass.Perfect, SkillTag.None, Lane.Back) });
            var r3 = DeckInfoStats.Build(three, 3);
            Assert.GreaterOrEqual(r3.TotalAttack, r.TotalAttack); Assert.GreaterOrEqual(r3.TotalHealth, r.TotalHealth);
            Assert.AreEqual(r3.Lanes[Lane.Back].Energy, r3.TotalEnergy);
        }
    }
}
