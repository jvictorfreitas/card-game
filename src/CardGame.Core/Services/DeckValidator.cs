using CardGame.Core.Domain;

namespace CardGame.Core.Services;

public sealed class DeckValidator
{
    private const int RequiredTotal = 40;
    private const int RequiredBase = 28;
    private const int RequiredAdvanced = 12;
    private const int MaxCopies = 3;

    public bool Validate(IReadOnlyList<CardDefinition> definitions, out string? error)
    {
        if (definitions.Count != RequiredTotal)
        {
            error = $"Deck must have exactly {RequiredTotal} cards; found {definitions.Count}.";
            return false;
        }

        int baseCount = 0, advancedCount = 0;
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

            if (def.Level == CardLevel.Base) baseCount++;
            else advancedCount++;
        }

        if (baseCount != RequiredBase || advancedCount != RequiredAdvanced)
        {
            error = $"Deck must have exactly {RequiredBase} Base and {RequiredAdvanced} Advanced cards; found {baseCount} and {advancedCount}.";
            return false;
        }

        error = null;
        return true;
    }
}
