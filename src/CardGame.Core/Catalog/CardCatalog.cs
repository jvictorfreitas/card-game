using CardGame.Core.Domain;

namespace CardGame.Core.Catalog;

/// <summary>
/// Immutable, in-memory view of all CardDefinitions loaded from cards.json.
/// Provides read-only queries; constructed exclusively by CardCatalogLoader.
/// </summary>
public sealed class CardCatalog
{
    private readonly IReadOnlyList<CardDefinition> _all;
    private readonly IReadOnlyDictionary<string, CardDefinition> _byId;

    public CardCatalog(IReadOnlyList<CardDefinition> definitions)
    {
        _all  = definitions;
        _byId = definitions.ToDictionary(d => d.Id, StringComparer.Ordinal);
    }

    public int Count => _all.Count;

    public IReadOnlyList<CardDefinition> All => _all;

    public CardDefinition? GetById(string id) =>
        _byId.TryGetValue(id, out var def) ? def : null;

    public IReadOnlyList<CardDefinition> GetByLevel(CardLevel level) =>
        _all.Where(d => d.Level == level).ToList();

    public IReadOnlyList<CardDefinition> GetByFaction(Faction faction) =>
        _all.Where(d => d.Faction == faction).ToList();

    public IReadOnlyList<CardDefinition> GetByArchetype(Archetype archetype) =>
        _all.Where(d => d.Archetypes.Contains(archetype)).ToList();

    public IReadOnlyList<CardDefinition> GetByElement(Element element) =>
        _all.Where(d => d.Elements.Contains(element)).ToList();
}
