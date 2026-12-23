using System.Globalization;
using System.Text;
using CardGame.Core.Domain;

namespace CardGame.Core.Atlas;

/// <summary>Legendary filter of the Atlas; Base and Advanced cards are never hidden by it.</summary>
public enum LegendaryKindFilter { All, Specialized, Hybrid }

/// <summary>
/// Visual filters of the Fusion Atlas (Etapa 09B). An empty or null set means "all". Filters only
/// hide nodes on screen: they never change the catalog, the recipes or the rules.
/// </summary>
public sealed record AtlasFilter
{
    /// <summary>A card passes when it has any of these archetypes.</summary>
    public IReadOnlySet<Archetype>? Archetypes { get; init; }

    /// <summary>A card passes when it has any of these elements.</summary>
    public IReadOnlySet<Element>? Elements { get; init; }

    public IReadOnlySet<CardLevel>? Levels { get; init; }

    public IReadOnlySet<FusionRecipeKind>? RecipeKinds { get; init; }

    public LegendaryKindFilter LegendaryKind { get; init; } = LegendaryKindFilter.All;

    public static AtlasFilter None { get; } = new();

    public bool Accepts(CardNode card) =>
        (IsAll(Archetypes) || card.Archetypes.Any(Archetypes!.Contains)) &&
        (IsAll(Elements)   || card.Elements.Any(Elements!.Contains)) &&
        (IsAll(Levels)     || Levels!.Contains(card.Level)) &&
        LegendaryKind switch
        {
            LegendaryKindFilter.Specialized => !card.IsHybrid,
            LegendaryKindFilter.Hybrid      => !card.IsSpecialized,
            _                               => true,
        };

    public bool Accepts(FusionRecipeNode recipe) =>
        IsAll(RecipeKinds) || RecipeKinds!.Contains(recipe.Kind);

    private static bool IsAll<T>(IReadOnlySet<T>? set) => set is null || set.Count == 0;
}

/// <summary>
/// What is visible for one faction and filter. A recipe is visible only when it passes the recipe
/// filter and its two ingredients and its result are visible, so no edge ever points at a hidden
/// node. <see cref="Links"/> are the far-zoom card → card links of the visible recipes.
/// </summary>
public sealed class AtlasView
{
    public required Faction Faction { get; init; }
    public required IReadOnlyList<CardNode> Cards { get; init; }
    public required IReadOnlyList<FusionRecipeNode> Recipes { get; init; }
    public required IReadOnlyList<AtlasCardLink> Links { get; init; }
    public required IReadOnlySet<string> CardIds { get; init; }
    public required IReadOnlySet<string> RecipeIds { get; init; }

    public bool IsVisible(string id) => CardIds.Contains(id) || RecipeIds.Contains(id);
}

/// <summary>Nodes related to the current selection; everything else is dimmed.</summary>
public sealed record AtlasHighlight(string SelectedId, IReadOnlySet<string> CardIds, IReadOnlySet<string> RecipeIds)
{
    public bool Contains(string id) => CardIds.Contains(id) || RecipeIds.Contains(id);
}

/// <summary>Pure queries over the Atlas graph: view, search, highlight (Etapa 09B).</summary>
public static class AtlasQuery
{
    public static AtlasView View(FusionAtlasGraph graph, Faction faction, AtlasFilter filter)
    {
        var cards   = graph.CardsOf(faction).Where(filter.Accepts).ToList();
        var cardIds = cards.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);

        var recipes = graph.RecipesOf(faction)
            .Where(r => filter.Accepts(r) &&
                        cardIds.Contains(r.IngredientAId) &&
                        cardIds.Contains(r.IngredientBId) &&
                        cardIds.Contains(r.ResultId))
            .ToList();

        var counts = new Dictionary<(string, string), int>();
        foreach (var r in recipes)
            foreach (var ingredient in r.Recipe.IngredientIds.Distinct(StringComparer.Ordinal))
                counts[(ingredient, r.ResultId)] = counts.GetValueOrDefault((ingredient, r.ResultId)) + 1;

        var links = graph.CardLinks
            .Where(l => counts.ContainsKey((l.IngredientId, l.ResultId)))
            .Select(l => l with { RecipeCount = counts[(l.IngredientId, l.ResultId)] })
            .ToList();

        return new AtlasView
        {
            Faction   = faction,
            Cards     = cards,
            Recipes   = recipes,
            Links     = links,
            CardIds   = cardIds,
            RecipeIds = recipes.Select(r => r.Id).ToHashSet(StringComparer.Ordinal),
        };
    }

    /// <summary>
    /// Cards of the faction whose search terms contain every word of <paramref name="text"/>,
    /// ignoring case and accents, in catalog order. Terms are the card's Id, name, archetypes,
    /// elements and level (enum names), plus whatever <paramref name="extraTerms"/> adds — the UI
    /// passes its Portuguese labels there. Empty text finds nothing.
    /// </summary>
    public static IReadOnlyList<CardNode> Search(
        FusionAtlasGraph graph,
        Faction faction,
        string? text,
        Func<CardNode, IEnumerable<string>>? extraTerms = null)
    {
        var words = Normalize(text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return [];

        return graph.CardsOf(faction)
            .Where(card =>
            {
                var terms = DefaultTerms(card).Concat(extraTerms?.Invoke(card) ?? []).Select(Normalize).ToList();
                return words.All(w => terms.Any(t => t.Contains(w, StringComparison.Ordinal)));
            })
            .ToList();
    }

    /// <summary>
    /// Highlight for a selected card: the card, the recipes that produce it and their ingredients,
    /// and the recipes that use it with their other ingredient and their result (so every
    /// highlighted recipe is shown with both ends). Null for an unknown id.
    /// </summary>
    public static AtlasHighlight? HighlightCard(FusionAtlasGraph graph, string cardId)
    {
        if (graph.GetCard(cardId) is null) return null;

        var cards   = new HashSet<string>(StringComparer.Ordinal) { cardId };
        var recipes = new HashSet<string>(StringComparer.Ordinal);

        foreach (var r in graph.RecipesProducing(cardId).Concat(graph.RecipesUsing(cardId)))
        {
            recipes.Add(r.Id);
            cards.Add(r.IngredientAId);
            cards.Add(r.IngredientBId);
            cards.Add(r.ResultId);
        }
        return new AtlasHighlight(cardId, cards, recipes);
    }

    /// <summary>Highlight for a selected recipe: the recipe, its two ingredients and its result.</summary>
    public static AtlasHighlight? HighlightRecipe(FusionAtlasGraph graph, string recipeId)
    {
        var r = graph.GetRecipe(recipeId);
        if (r is null) return null;

        var cards = new HashSet<string>(StringComparer.Ordinal) { r.IngredientAId, r.IngredientBId, r.ResultId };
        return new AtlasHighlight(recipeId, cards, new HashSet<string>(StringComparer.Ordinal) { recipeId });
    }

    /// <summary>
    /// True when the node (card or recipe) belongs to the faction — used to drop a selection that
    /// is not compatible with the faction just chosen.
    /// </summary>
    public static bool BelongsTo(FusionAtlasGraph graph, string id, Faction faction) =>
        graph.GetCard(id)?.Faction == faction || graph.GetRecipe(id)?.Faction == faction;

    private static IEnumerable<string> DefaultTerms(CardNode card)
    {
        yield return card.Id;
        yield return card.Name;
        foreach (var a in card.Archetypes) yield return a.ToString();
        foreach (var e in card.Elements) yield return e.ToString();
        yield return card.Level.ToString();
        if (card.IsHybrid) yield return "Hybrid";
        if (card.IsSpecialized) yield return "Specialized";
    }

    /// <summary>Lower case without accents ("Lendária" → "lendaria").</summary>
    internal static string Normalize(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(char.ToLowerInvariant(ch));
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
