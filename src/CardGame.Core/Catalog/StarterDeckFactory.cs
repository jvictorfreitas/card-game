using CardGame.Core.Domain;

namespace CardGame.Core.Catalog;

/// <summary>
/// Builds the two predefined starter decks (Order and Destruction) from the catalog.
/// Composition approved in DEC-CAT-001.
/// </summary>
public static class StarterDeckFactory
{
    // 14 Base arch+element pairs — 2 copies each = 28 Base cards per deck
    private static readonly (Archetype Arch, Element Elem)[] BaseEntries =
    {
        (Archetype.Warrior, Element.Fire),
        (Archetype.Warrior, Element.Water),
        (Archetype.Warrior, Element.Air),
        (Archetype.Mage,    Element.Water),
        (Archetype.Mage,    Element.Earth),
        (Archetype.Mage,    Element.Fire),
        (Archetype.Dragon,  Element.Fire),
        (Archetype.Dragon,  Element.Air),
        (Archetype.Zombie,  Element.Water),
        (Archetype.Zombie,  Element.Earth),
        (Archetype.Fairy,   Element.Fire),
        (Archetype.Fairy,   Element.Air),
        (Archetype.Demon,   Element.Water),
        (Archetype.Demon,   Element.Earth),
    };

    // 12 Advanced arch+element pairs — 1 copy each = 12 Advanced cards per deck (2 per archetype)
    private static readonly (Archetype Arch, Element Elem)[] AdvancedEntries =
    {
        (Archetype.Warrior, Element.Fire),
        (Archetype.Warrior, Element.Water),
        (Archetype.Mage,    Element.Water),
        (Archetype.Mage,    Element.Earth),
        (Archetype.Dragon,  Element.Fire),
        (Archetype.Dragon,  Element.Air),
        (Archetype.Zombie,  Element.Water),
        (Archetype.Zombie,  Element.Earth),
        (Archetype.Fairy,   Element.Fire),
        (Archetype.Fairy,   Element.Air),
        (Archetype.Demon,   Element.Water),
        (Archetype.Demon,   Element.Earth),
    };

    /// <summary>Builds a 40-card starter deck for the given faction.</summary>
    public static IReadOnlyList<CardDefinition> BuildDeck(CardCatalog catalog, Faction faction)
    {
        var result = new List<CardDefinition>(40);

        foreach (var (arch, elem) in BaseEntries)
        {
            var id  = $"base-{faction}-{arch}-{elem}";
            var def = catalog.GetById(id) ?? throw new InvalidOperationException(
                $"Starter deck requires '{id}' but it was not found in the catalog.");
            result.Add(def);
            result.Add(def); // 2 copies
        }

        foreach (var (arch, elem) in AdvancedEntries)
        {
            var id  = $"adv-{faction}-{arch}-{elem}";
            var def = catalog.GetById(id) ?? throw new InvalidOperationException(
                $"Starter deck requires '{id}' but it was not found in the catalog.");
            result.Add(def);
        }

        return result;
    }

    /// <summary>Returns the deck entries suitable for JSON serialization (definitionId + copies).</summary>
    public static IReadOnlyList<(string DefinitionId, int Copies)> GetEntries(Faction faction) =>
        BaseEntries
            .Select(e => ($"base-{faction}-{e.Arch}-{e.Elem}", 2))
            .Concat(AdvancedEntries.Select(e => ($"adv-{faction}-{e.Arch}-{e.Elem}", 1)))
            .ToList();
}
