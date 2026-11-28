using System.Linq;
using NUnit.Framework;
using MyriadOfDragons.Cards;
using MyriadOfDragons.UI;

public sealed class DeckBuilderPoolTests
{
    private static DeckCardData Card(string id)
    {
        var card = new DeckCardData(id, id, "Warrior", 1, 1, 1, string.Empty);
        card.element = CardElement.Pnevmas;
        return card;
    }

    [Test]
    public void OwnedPoolShowsEveryOwnedCardByDefault_AndInDeckNarrowsToTheDeck()
    {
        DeckCardData[] owned = Enumerable.Range(0, 12).Select(i => Card("card_" + i)).ToArray();
        string[] deck = owned.Take(10).Select(c => c.id).ToArray();
        var all = DeckBuilderSpec.FilterAndSort(owned, deck, false, null, "cost");
        var inDeck = DeckBuilderSpec.FilterAndSort(owned, deck, true, null, "cost");
        Assert.That(all.Count, Is.EqualTo(owned.Length), "every owned card is listed by default");
        Assert.That(inDeck.Count, Is.EqualTo(deck.Length));
        Assert.That(inDeck.All(c => deck.Contains(c.id)), Is.True);
    }

    [Test]
    public void WhenEveryOwnedCardIsInTheDeck_ThePoolIsStillNotEmpty()
    {
        DeckCardData[] owned = Enumerable.Range(0, 10).Select(i => Card("card_" + i)).ToArray();
        string[] deck = owned.Select(c => c.id).ToArray();
        Assert.That(DeckBuilderSpec.FilterAndSort(owned, deck, false, null, "cost").Count, Is.EqualTo(10));
    }
}
