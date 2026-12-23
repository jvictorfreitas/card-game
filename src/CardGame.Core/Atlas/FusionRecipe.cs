using CardGame.Core.Domain;

namespace CardGame.Core.Atlas;

/// <summary>Material levels of a fusion recipe (FUSION_RULES).</summary>
public enum FusionRecipeKind { BaseBase, AdvancedBase, AdvancedAdvanced }

/// <summary>
/// One valid fusion recipe of the Fusion Atlas (Etapa 09A): two catalog definitions that, fused,
/// produce one catalog definition. Read-only data; it neither represents nor creates card instances.
/// </summary>
/// <param name="Id">Stable identifier: <c>{IngredientAId}|{IngredientBId}->{ResultId}</c>.</param>
/// <param name="IngredientAId">First material, the one that comes first in catalog order.</param>
/// <param name="IngredientBId">Second material; equal to A when the recipe takes two copies.</param>
/// <param name="ResultId">The catalog definition produced.</param>
/// <param name="IsResultChoice">
/// True when the same materials can produce another result too, and the player picks this one
/// (Base+Base of different archetypes, DEC-FUS-006). Each option is its own recipe (decision D1).
/// </param>
public sealed record FusionRecipe(
    string Id,
    string IngredientAId,
    string IngredientBId,
    string ResultId,
    FusionRecipeKind Kind,
    Faction Faction,
    bool IsResultChoice)
{
    /// <summary>True when the recipe takes two copies of the same card.</summary>
    public bool IsSameCard => IngredientAId == IngredientBId;

    /// <summary>The ingredient ids, A then B (the same id twice for two copies).</summary>
    public IEnumerable<string> IngredientIds => [IngredientAId, IngredientBId];

    public static string MakeId(string ingredientAId, string ingredientBId, string resultId) =>
        $"{ingredientAId}|{ingredientBId}->{resultId}";
}
