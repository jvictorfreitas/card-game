using System.Text.Json.Serialization;

namespace CardGame.Core.Catalog;

// ── cards.json ────────────────────────────────────────────────────────────────

internal sealed class CatalogFileDto
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; }

    [JsonPropertyName("catalogVersion")]
    public string CatalogVersion { get; set; } = "";

    [JsonPropertyName("cards")]
    public List<CardDto> Cards { get; set; } = new();
}

internal sealed class CardDto
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("level")]
    public string Level { get; set; } = "";

    [JsonPropertyName("archetypes")]
    public List<string> Archetypes { get; set; } = new();

    [JsonPropertyName("elements")]
    public List<string> Elements { get; set; } = new();

    [JsonPropertyName("faction")]
    public string Faction { get; set; } = "";

    [JsonPropertyName("basePower")]
    public int BasePower { get; set; }

    [JsonPropertyName("abilityId")]
    public string? AbilityId { get; set; }
}

// ── decks.json ────────────────────────────────────────────────────────────────

internal sealed class DeckCollectionDto
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; }

    [JsonPropertyName("decks")]
    public List<DeckDto> Decks { get; set; } = new();
}

internal sealed class DeckDto
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("faction")]
    public string Faction { get; set; } = "";

    [JsonPropertyName("entries")]
    public List<DeckEntryDto> Entries { get; set; } = new();
}

internal sealed class DeckEntryDto
{
    [JsonPropertyName("definitionId")]
    public string DefinitionId { get; set; } = "";

    [JsonPropertyName("copies")]
    public int Copies { get; set; }
}
