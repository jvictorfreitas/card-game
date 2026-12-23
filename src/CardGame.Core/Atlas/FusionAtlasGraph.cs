using CardGame.Core.Catalog;
using CardGame.Core.Domain;

namespace CardGame.Core.Atlas;

/// <summary>
/// A card of the Fusion Atlas: one catalog definition, shown once however many recipes it takes
/// part in. <see cref="Definition"/> is the reference the UI resolves the existing art from
/// (CardArt's naming rule), so the Core holds no asset paths.
/// </summary>
public sealed record CardNode(CardDefinition Definition)
{
    public string Id => Definition.Id;
    public string Name => Definition.Name;
    public IReadOnlyList<Archetype> Archetypes => Definition.Archetypes;
    public IReadOnlyList<Element> Elements => Definition.Elements;
    public Faction Faction => Definition.Faction;
    public CardLevel Level => Definition.Level;
    public int Power => Definition.BasePower;
    public string? AbilityId => Definition.AbilityId;
    public bool IsSpecialized => Definition.IsSpecialized;
    public bool IsHybrid => Definition.IsHybrid;
}

/// <summary>A recipe of the Fusion Atlas: Ingredient A + Ingredient B → recipe → result.</summary>
public sealed record FusionRecipeNode(FusionRecipe Recipe)
{
    public string Id => Recipe.Id;
    public string IngredientAId => Recipe.IngredientAId;
    public string IngredientBId => Recipe.IngredientBId;
    public string ResultId => Recipe.ResultId;
    public FusionRecipeKind Kind => Recipe.Kind;
    public Faction Faction => Recipe.Faction;
    public bool IsResultChoice => Recipe.IsResultChoice;
    public bool IsSameCard => Recipe.IsSameCard;
}

public enum AtlasEdgeKind
{
    /// <summary>Card → recipe: the card is a material.</summary>
    Ingredient,
    /// <summary>Recipe → card: the card is the result.</summary>
    Result,
}

/// <summary>
/// Directed edge of the graph. <see cref="Count"/> is 2 for the single ingredient edge of a recipe
/// that takes two copies of the same card (the copy is not drawn as a second edge).
/// </summary>
public sealed record AtlasEdge(string FromId, string ToId, AtlasEdgeKind Kind, int Count = 1);

/// <summary>
/// Card → card summary for the far zoom level (DEC-ATL-004): the ingredient takes part in
/// <see cref="RecipeCount"/> recipes that produce the result.
/// </summary>
public sealed record AtlasCardLink(string IngredientId, string ResultId, int RecipeCount);

/// <summary>
/// Read-only directed graph of the Fusion Atlas (Etapa 09B), built once from the catalog and the
/// recipe enumeration of 09A. Lists keep catalog / enumeration order, so every query is stable.
/// </summary>
public sealed class FusionAtlasGraph
{
    private readonly Dictionary<string, CardNode> _cards;
    private readonly Dictionary<string, FusionRecipeNode> _recipes;
    private readonly Dictionary<string, List<FusionRecipeNode>> _producing;
    private readonly Dictionary<string, List<FusionRecipeNode>> _using;

    public IReadOnlyList<CardNode> Cards { get; }
    public IReadOnlyList<FusionRecipeNode> Recipes { get; }
    public IReadOnlyList<AtlasEdge> Edges { get; }
    public IReadOnlyList<AtlasCardLink> CardLinks { get; }

    private FusionAtlasGraph(IReadOnlyList<CardNode> cards, IReadOnlyList<FusionRecipeNode> recipes)
    {
        Cards   = cards;
        Recipes = recipes;

        _cards   = cards.ToDictionary(c => c.Id, StringComparer.Ordinal);
        _recipes = recipes.ToDictionary(r => r.Id, StringComparer.Ordinal);

        _producing = cards.ToDictionary(c => c.Id, _ => new List<FusionRecipeNode>(), StringComparer.Ordinal);
        _using     = cards.ToDictionary(c => c.Id, _ => new List<FusionRecipeNode>(), StringComparer.Ordinal);

        var edges = new List<AtlasEdge>(recipes.Count * 3);
        var links = new Dictionary<(string, string), int>();
        var linkOrder = new List<(string, string)>();

        foreach (var r in recipes)
        {
            if (!_cards.ContainsKey(r.IngredientAId) || !_cards.ContainsKey(r.IngredientBId) || !_cards.ContainsKey(r.ResultId))
                throw new InvalidOperationException($"Recipe '{r.Id}' references a card that is not in the graph.");

            _producing[r.ResultId].Add(r);
            _using[r.IngredientAId].Add(r);
            if (!r.IsSameCard)
                _using[r.IngredientBId].Add(r);

            if (r.IsSameCard)
            {
                edges.Add(new AtlasEdge(r.IngredientAId, r.Id, AtlasEdgeKind.Ingredient, 2));
            }
            else
            {
                edges.Add(new AtlasEdge(r.IngredientAId, r.Id, AtlasEdgeKind.Ingredient));
                edges.Add(new AtlasEdge(r.IngredientBId, r.Id, AtlasEdgeKind.Ingredient));
            }
            edges.Add(new AtlasEdge(r.Id, r.ResultId, AtlasEdgeKind.Result));

            foreach (var ingredient in r.Recipe.IngredientIds.Distinct(StringComparer.Ordinal))
            {
                var key = (ingredient, r.ResultId);
                if (links.TryGetValue(key, out var n)) links[key] = n + 1;
                else { links[key] = 1; linkOrder.Add(key); }
            }
        }

        Edges     = edges;
        CardLinks = linkOrder.Select(k => new AtlasCardLink(k.Item1, k.Item2, links[k])).ToList();
    }

    /// <summary>Builds the graph from a catalog, enumerating its recipes (09A).</summary>
    public static FusionAtlasGraph Build(CardCatalog catalog) =>
        Build(catalog, FusionRecipeEnumerator.Enumerate(catalog));

    /// <summary>Builds the graph from a catalog and recipes already enumerated from it.</summary>
    /// <exception cref="InvalidOperationException">A recipe references a card outside the catalog.</exception>
    public static FusionAtlasGraph Build(CardCatalog catalog, IReadOnlyList<FusionRecipe> recipes) =>
        new(catalog.All.Select(d => new CardNode(d)).ToList(),
            recipes.Select(r => new FusionRecipeNode(r)).ToList());

    public CardNode? GetCard(string id) => _cards.GetValueOrDefault(id);

    public FusionRecipeNode? GetRecipe(string id) => _recipes.GetValueOrDefault(id);

    /// <summary>Recipes whose result is the card (empty for Base cards and unknown ids).</summary>
    public IReadOnlyList<FusionRecipeNode> RecipesProducing(string cardId) =>
        _producing.TryGetValue(cardId, out var list) ? list : [];

    /// <summary>Recipes that take the card as a material, once each (also for two copies).</summary>
    public IReadOnlyList<FusionRecipeNode> RecipesUsing(string cardId) =>
        _using.TryGetValue(cardId, out var list) ? list : [];

    public IEnumerable<CardNode> CardsOf(Faction faction) => Cards.Where(c => c.Faction == faction);

    public IEnumerable<FusionRecipeNode> RecipesOf(Faction faction) => Recipes.Where(r => r.Faction == faction);
}
