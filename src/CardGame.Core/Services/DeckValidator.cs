using CardGame.Core.Catalog;
using CardGame.Core.Domain;

namespace CardGame.Core.Services;

/// <summary>
/// Validates deck construction rules.
/// Universal rules: exactly 40 cards, no Legendaries, max 3 copies per definition.
/// The 28 Base / 12 Advanced distribution is specific to the starter decks (DEC-CAT-001),
/// not a universal constraint.
/// </summary>
public sealed class DeckValidator
{
    private const int RequiredTotal = 40;
    private const int MaxCopies     = 3;

    /// <summary>Validates universal deck rules (no catalog reference check).</summary>
    public bool Validate(IReadOnlyList<CardDefinition> definitions, out string? error)
    {
        if (definitions.Count != RequiredTotal)
        {
            error = $"Deck must have exactly {RequiredTotal} cards; found {definitions.Count}.";
            return false;
        }

        var copies = new Dictionary<string, int>(definitions.Count);

        foreach (var def in definitions)
        {
            if (def.Level == CardLevel.Legendary)
            {
                error = $"Legendary cards cannot be included in decks (found '{def.Name}').";
                return false;
            }

            copies[def.Id] = copies.GetValueOrDefault(def.Id) + 1;
            if (copies[def.Id] > MaxCopies)
            {
                error = $"Card '{def.Name}' exceeds the {MaxCopies}-copy limit.";
                return false;
            }
        }

        error = null;
        return true;
    }

    /// <summary>Validates universal rules AND checks that every definition exists in the catalog.</summary>
    public bool Validate(IReadOnlyList<CardDefinition> definitions, CardCatalog catalog, out string? error)
    {
        if (!Validate(definitions, out error))
            return false;

        foreach (var def in definitions)
        {
            if (catalog.GetById(def.Id) is null)
            {
                error = $"Card '{def.Id}' is not present in the catalog.";
                return false;
            }
        }

        error = null;
        return true;
    }
}
