using CardGame.Core.Domain;

namespace CardGame.Core.Tests.Helpers;

public static class TestDeckFactory
{
    /// <summary>
    /// Creates a valid 40-card deck: 14 Base definitions × 2 copies + 12 Advanced × 1 copy.
    /// </summary>
    public static IReadOnlyList<CardDefinition> CreateValidDeck(Faction faction = Faction.Order)
    {
        var cards = new List<CardDefinition>();

        for (var i = 0; i < 14; i++)
        {
            var def = CreateDefinition(CardLevel.Base, $"base-{i}", faction,
                (Archetype)(i % 6), (Element)(i % 4));
            cards.Add(def);
            cards.Add(def); // 2 copies of same definition
        }

        for (var i = 0; i < 12; i++)
            cards.Add(CreateDefinition(CardLevel.Advanced, $"adv-{i}", faction,
                (Archetype)(i % 6), (Element)(i % 4)));

        return cards;
    }

    public static CardDefinition CreateDefinition(
        CardLevel level,
        string id,
        Faction faction = Faction.Order,
        Archetype archetype = Archetype.Warrior,
        Element element = Element.Fire)
    {
        return new CardDefinition
        {
            Id = id,
            Name = id,
            Level = level,
            Archetypes = new[] { archetype },
            Elements = new[] { element },
            Faction = faction,
            BasePower = level == CardLevel.Base ? 2 : level == CardLevel.Advanced ? 4 : 6
        };
    }
}
