using CardGame.Core.Domain;
using CardGame.Core.Services;
using CardGame.Core.Tests.Helpers;
using Xunit;

namespace CardGame.Core.Tests.Services;

public class DeckValidatorTests
{
    private readonly DeckValidator _sut = new();

    [Fact]
    public void ValidDeck_ReturnsTrue()
    {
        var deck = TestDeckFactory.CreateValidDeck();
        Assert.True(_sut.Validate(deck, out _));
    }

    [Fact]
    public void DeckWith39Cards_ReturnsFalse()
    {
        var deck = TestDeckFactory.CreateValidDeck().Take(39).ToList();
        Assert.False(_sut.Validate(deck, out var error));
        Assert.NotNull(error);
    }

    [Fact]
    public void DeckWith41Cards_ReturnsFalse()
    {
        var deck = TestDeckFactory.CreateValidDeck().ToList();
        deck.Add(TestDeckFactory.CreateDefinition(CardLevel.Base, "extra"));
        Assert.False(_sut.Validate(deck, out var error));
        Assert.NotNull(error);
    }

    [Fact]
    public void DeckWithFourCopiesOfSameDefinition_ReturnsFalse()
    {
        // 4 copies of "b-quad" + 24 unique Base + 12 Advanced = 40, all 28 Base + 12 Advanced
        var quad = TestDeckFactory.CreateDefinition(CardLevel.Base, "b-quad");
        var cards = new List<CardDefinition> { quad, quad, quad, quad };
        for (var i = 0; i < 24; i++)
            cards.Add(TestDeckFactory.CreateDefinition(CardLevel.Base, $"b-{i}"));
        for (var i = 0; i < 12; i++)
            cards.Add(TestDeckFactory.CreateDefinition(CardLevel.Advanced, $"a-{i}"));

        Assert.False(_sut.Validate(cards, out var error));
        Assert.NotNull(error);
    }

    [Fact]
    public void DeckWithThreeCopiesOfSameDefinition_ReturnsTrue()
    {
        // 3 copies of "b-triple" + 25 unique Base + 12 Advanced = 40, 28 Base + 12 Advanced
        var triple = TestDeckFactory.CreateDefinition(CardLevel.Base, "b-triple");
        var cards = new List<CardDefinition> { triple, triple, triple };
        for (var i = 0; i < 25; i++)
            cards.Add(TestDeckFactory.CreateDefinition(CardLevel.Base, $"b-{i}"));
        for (var i = 0; i < 12; i++)
            cards.Add(TestDeckFactory.CreateDefinition(CardLevel.Advanced, $"a-{i}"));

        Assert.True(_sut.Validate(cards, out _));
    }

    [Fact]
    public void DeckWithLegendaryCard_ReturnsFalse()
    {
        var deck = TestDeckFactory.CreateValidDeck().ToList();
        deck[0] = TestDeckFactory.CreateDefinition(CardLevel.Legendary, "leg-1");
        Assert.False(_sut.Validate(deck, out var error));
        Assert.NotNull(error);
    }

    [Fact]
    public void DeckWithWrongBaseAdvancedRatio_ReturnsFalse()
    {
        // 27 Base + 13 Advanced = 40, all unique definitions (max 1 copy each)
        var cards = new List<CardDefinition>();
        for (var i = 0; i < 27; i++)
            cards.Add(TestDeckFactory.CreateDefinition(CardLevel.Base, $"b-{i}"));
        for (var i = 0; i < 13; i++)
            cards.Add(TestDeckFactory.CreateDefinition(CardLevel.Advanced, $"a-{i}"));

        Assert.False(_sut.Validate(cards, out _));
    }

    [Fact]
    public void EmptyDeck_ReturnsFalse()
    {
        Assert.False(_sut.Validate(Array.Empty<CardDefinition>(), out _));
    }
}
