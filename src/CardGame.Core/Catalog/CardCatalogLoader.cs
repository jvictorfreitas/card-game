using System.Text.Json;
using CardGame.Core.Domain;

namespace CardGame.Core.Catalog;

/// <summary>
/// Deserializes cards.json into a <see cref="CardCatalog"/>.
/// Throws <see cref="InvalidOperationException"/> on any error — no silent fallback.
/// </summary>
public static class CardCatalogLoader
{
    private const string EmbeddedResourceName = "CardGame.Core.data.cards.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>Loads the catalog from the embedded resource bundled with the assembly.</summary>
    public static CardCatalog LoadEmbedded()
    {
        var assembly = typeof(CardCatalogLoader).Assembly;
        using var stream = assembly.GetManifestResourceStream(EmbeddedResourceName)
            ?? throw new InvalidOperationException(
                $"Catalog resource '{EmbeddedResourceName}' not found in the assembly. " +
                "Run the CardGame.CatalogGenerator tool to regenerate cards.json and rebuild.");
        return Load(stream);
    }

    /// <summary>Loads the catalog from an arbitrary stream (e.g., from a file path or test fixture).</summary>
    public static CardCatalog Load(Stream stream)
    {
        CatalogFileDto dto;
        try
        {
            dto = JsonSerializer.Deserialize<CatalogFileDto>(stream, JsonOptions)
                  ?? throw new InvalidOperationException("Catalog JSON deserialized to null.");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"Catalog JSON is malformed: {ex.Message}", ex);
        }

        if (dto.SchemaVersion != CardCatalogGenerator.SchemaVersion)
            throw new InvalidOperationException(
                $"Unsupported catalog schemaVersion {dto.SchemaVersion}; expected {CardCatalogGenerator.SchemaVersion}.");

        if (dto.Cards.Count == 0)
            throw new InvalidOperationException("Catalog contains zero card definitions.");

        var defs = new List<CardDefinition>(dto.Cards.Count);
        foreach (var c in dto.Cards)
            defs.Add(ToDomain(c));

        return new CardCatalog(defs);
    }

    // ── DTO → Domain ───────────────────────────────────────────────────────────

    private static CardDefinition ToDomain(CardDto c) => new()
    {
        Id         = c.Id,
        Name       = c.Name,
        Level      = ParseEnum<CardLevel>(c.Level,   "level",    c.Id),
        Archetypes = c.Archetypes.Select(a => ParseEnum<Archetype>(a, "archetype", c.Id)).ToArray(),
        Elements   = c.Elements.Select(e => ParseEnum<Element>(e,   "element",   c.Id)).ToArray(),
        Faction    = ParseEnum<Faction>(c.Faction, "faction",   c.Id),
        BasePower  = c.BasePower,
        AbilityId  = c.AbilityId,
    };

    private static T ParseEnum<T>(string value, string field, string cardId) where T : struct, Enum
    {
        if (!Enum.TryParse<T>(value, ignoreCase: true, out var result))
            throw new InvalidOperationException(
                $"Invalid {field} value '{value}' on card '{cardId}'.");
        return result;
    }
}
