using System.Linq;
using NUnit.Framework;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.UI;

public sealed class DeckInsightsTests
{
    private static DeckCardData Card(string id, int cost, string archetype = "Warrior", CardElement element = CardElement.Pnevmas)
    {
        var card = new DeckCardData(id, id, archetype, cost, 2, 3, string.Empty);
        card.element = element;
        return card;
    }

    [Test]
    public void Histogram_CountsAndAverageMatchTheDeck()
    {
        var owned = new[] { Card("a", 1), Card("b", 3), Card("c", 3) };
        DeckInsights.Result result = DeckInsights.Analyze(new[] { "a", "b", "c" }, owned, 5);
        Assert.That(result.Histogram.Counts.Sum(), Is.EqualTo(3));
        Assert.That(result.Histogram.AverageCost, Is.EqualTo((1d + 3d + 3d) / 3d));
        Assert.That(result.Histogram.HighestCost, Is.EqualTo(3));
        Assert.That(result.Histogram.CountAtHighestCost, Is.EqualTo(2));
        Assert.That(result.Histogram.EnergyCap, Is.EqualTo(5));
    }

    [Test]
    public void FormationTiersMatchTheRealRule()
    {
        var pair = new[] { Card("a", 1, "Knight"), Card("b", 2, "Knight") };
        DeckInsights.BonusStatus pairBonus = DeckInsights.Analyze(new[] { "a", "b" }, pair, 5).ActiveBonuses.Single(b => b.Bonus == SkillTag.AegisGuard);
        Assert.That(pairBonus.Tier, Is.EqualTo(1));
        Assert.That(pairBonus.Active, Is.True);

        var trio = new[] { Card("a", 1, "Knight"), Card("b", 2, "Knight"), Card("c", 3, "Knight") };
        DeckInsights.BonusStatus trioBonus = DeckInsights.Analyze(new[] { "a", "b", "c" }, trio, 5).ActiveBonuses.Single(b => b.Bonus == SkillTag.AegisGuard);
        Assert.That(trioBonus.Tier, Is.EqualTo(2));
        Assert.That(trioBonus.Active, Is.True);

        var element = new[] { Card("a", 1, "Warrior", CardElement.Pnevmas) };
        DeckInsights.BonusStatus elemental = DeckInsights.Analyze(new[] { "a" }, element, 5).ActiveBonuses.Single(b => b.Bonus == SkillTag.ElementalSurge);
        Assert.That(elemental.CurrentCount, Is.EqualTo(1));
        Assert.That(elemental.NearComplete, Is.True);
    }

    [Test]
    public void OneCardShortOfBonus_IsNearCompleteButInactive()
    {
        var owned = new[] { Card("a", 1, "Knight"), Card("b", 2, "Knight") };
        DeckInsights.Result result = DeckInsights.Analyze(new[] { "a" }, owned, 5);
        DeckInsights.BonusStatus bonus = result.ActiveBonuses.Single(b => b.Bonus == SkillTag.AegisGuard);
        Assert.That(bonus.Active, Is.False);
        Assert.That(bonus.Tier, Is.EqualTo(0));
        Assert.That(bonus.NearComplete, Is.True);
    }

    [Test]
    public void AutoReasons_AreBoundedAndDoNotNameCardsOutsideTheDeck()
    {
        var owned = new[] { Card("chosen", 1), Card("other", 4), Card("third", 6) };
        DeckInsights.Result result = DeckInsights.Analyze(new[] { "chosen" }, owned, 5);
        Assert.That(result.AutoReasons.Count, Is.LessThanOrEqualTo(3));
        foreach (DeckInsights.AutoReason reason in result.AutoReasons)
            Assert.That(reason.Args.Any(a => a == "other" || a == "third"), Is.False);
    }
}
