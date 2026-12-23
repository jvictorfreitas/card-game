using CardGame.Core.Catalog;
using CardGame.Core.Domain;
using CardGame.Core.Services;

namespace CardGame.Core.Atlas;

/// <summary>
/// Lists every valid fusion recipe of a catalog (Etapa 09A). It is not a second rules engine and
/// keeps no recipe list: every pair of catalog definitions is handed to
/// <see cref="FusionResolver.ResolveCombination"/>, and each result is mapped back to the catalog
/// by Id, so the catalog's official definition (name, power, ability) is the identity used.
/// Pure: reads the catalog only, creates no card instance and touches no game state.
/// </summary>
public static class FusionRecipeEnumerator
{
    /// <summary>
    /// All recipes in a stable order: by first material, second material (catalog order), then
    /// result option order. A+B and B+A give a single recipe when the order does not change the
    /// result; if it ever did, the extra result is kept as its own recipe in B+A order.
    /// Two copies of the same definition are a pair too (instances are distinct, FUSION_RULES).
    /// </summary>
    /// <exception cref="InvalidOperationException">A fusion result is not in the catalog.</exception>
    public static IReadOnlyList<FusionRecipe> Enumerate(CardCatalog catalog)
    {
        var all     = catalog.All;
        var recipes = new List<FusionRecipe>();

        for (var i = 0; i < all.Count; i++)
        for (var j = i; j < all.Count; j++)
        {
            var a = all[i];
            var b = all[j];

            var forward = FusionResolver.ResolveCombination(a, b);
            var reverse = FusionResolver.ResolveCombination(b, a);

            var forwardIds = forward.ResultOptions.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);

            foreach (var result in forward.ResultOptions)
                recipes.Add(Create(catalog, a, b, result, forward.RequiresResultChoice));

            foreach (var result in reverse.ResultOptions.Where(r => !forwardIds.Contains(r.Id)))
                recipes.Add(Create(catalog, b, a, result, reverse.RequiresResultChoice));
        }

        return recipes;
    }

    private static FusionRecipe Create(
        CardCatalog catalog, CardDefinition a, CardDefinition b, CardDefinition resolved, bool isChoice)
    {
        var result = catalog.GetById(resolved.Id)
            ?? throw new InvalidOperationException(
                $"Fusion of '{a.Id}' and '{b.Id}' produces '{resolved.Id}', which is not in the catalog.");

        return new FusionRecipe(
            FusionRecipe.MakeId(a.Id, b.Id, result.Id),
            a.Id,
            b.Id,
            result.Id,
            KindOf(a.Level, b.Level),
            result.Faction,
            isChoice);
    }

    private static FusionRecipeKind KindOf(CardLevel l1, CardLevel l2) => (l1, l2) switch
    {
        (CardLevel.Base,     CardLevel.Base)     => FusionRecipeKind.BaseBase,
        (CardLevel.Advanced, CardLevel.Advanced) => FusionRecipeKind.AdvancedAdvanced,
        (CardLevel.Advanced, CardLevel.Base) or
        (CardLevel.Base,     CardLevel.Advanced) => FusionRecipeKind.AdvancedBase,
        _ => throw new InvalidOperationException($"No fusion recipe kind for {l1}+{l2}."),
    };
}
