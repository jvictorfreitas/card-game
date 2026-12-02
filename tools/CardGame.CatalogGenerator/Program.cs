using System.Text.Json;
using CardGame.Core.Catalog;
using CardGame.Core.Domain;

// ── Output path ───────────────────────────────────────────────────────────────
// Default: src/CardGame.Core/data/ relative to the working directory (repo root).
// Override with: dotnet run --project tools/CardGame.CatalogGenerator -- <outputDir>

var outputDir = args.Length > 0
    ? args[0]
    : Path.Combine(Directory.GetCurrentDirectory(), "src", "CardGame.Core", "data");

Directory.CreateDirectory(outputDir);

var options = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

// ── 1. Generate catalog ────────────────────────────────────────────────────────
Console.WriteLine("Generating catalog...");
var defs    = CardCatalogGenerator.Generate();
var catalog = new CardCatalog(defs);
Console.WriteLine($"  {defs.Count} definitions generated.");

// ── 2. Validate catalog ────────────────────────────────────────────────────────
ValidateCatalog(catalog);

// ── 3. Serialize cards.json ────────────────────────────────────────────────────
var cardsDto = new CatalogFileDto
{
    SchemaVersion  = CardCatalogGenerator.SchemaVersion,
    CatalogVersion = CardCatalogGenerator.CatalogVersion,
    Cards          = defs.Select(ToDto).ToList(),
};

var cardsPath = Path.Combine(outputDir, "cards.json");
await File.WriteAllTextAsync(cardsPath, JsonSerializer.Serialize(cardsDto, options));
Console.WriteLine($"  Written: {cardsPath}");

// ── 4. Serialize decks.json ────────────────────────────────────────────────────
var decksDto = new DeckCollectionDto
{
    SchemaVersion = CardCatalogGenerator.SchemaVersion,
    Decks = new List<DeckDto>
    {
        BuildDeckDto(catalog, Faction.Order,       "starter-order",       "Order Starter Deck"),
        BuildDeckDto(catalog, Faction.Destruction, "starter-destruction", "Destruction Starter Deck"),
    },
};

var decksPath = Path.Combine(outputDir, "decks.json");
await File.WriteAllTextAsync(decksPath, JsonSerializer.Serialize(decksDto, options));
Console.WriteLine($"  Written: {decksPath}");

Console.WriteLine("Done.");
return 0;

// ── Helpers ───────────────────────────────────────────────────────────────────

static void ValidateCatalog(CardCatalog catalog)
{
    // Unique IDs
    var ids  = catalog.All.Select(d => d.Id).ToList();
    var dupes = ids.GroupBy(x => x).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
    if (dupes.Count > 0)
        throw new InvalidOperationException($"Duplicate IDs: {string.Join(", ", dupes)}");

    // Counts
    if (catalog.Count != 432)
        throw new InvalidOperationException($"Expected 432 definitions, got {catalog.Count}.");

    var base_      = catalog.GetByLevel(CardLevel.Base);
    var advanced   = catalog.GetByLevel(CardLevel.Advanced);
    var legendary  = catalog.GetByLevel(CardLevel.Legendary);

    if (base_.Count      != 48)  throw new InvalidOperationException($"Expected 48 Base, got {base_.Count}.");
    if (advanced.Count   != 48)  throw new InvalidOperationException($"Expected 48 Advanced, got {advanced.Count}.");
    if (legendary.Count  != 336) throw new InvalidOperationException($"Expected 336 Legendary, got {legendary.Count}.");

    Console.WriteLine($"  Validation passed: {base_.Count} Base, {advanced.Count} Advanced, {legendary.Count} Legendary.");
}

static CardDto ToDto(CardDefinition d) => new()
{
    Id         = d.Id,
    Name       = d.Name,
    Level      = d.Level.ToString(),
    Archetypes = d.Archetypes.Select(a => a.ToString()).ToList(),
    Elements   = d.Elements.Select(e => e.ToString()).ToList(),
    Faction    = d.Faction.ToString(),
    BasePower  = d.BasePower,
    AbilityId  = d.AbilityId,
};

static DeckDto BuildDeckDto(CardCatalog catalog, Faction faction, string id, string name)
{
    var entries = StarterDeckFactory.GetEntries(faction);
    // validate every referenced ID exists
    foreach (var (defId, _) in entries)
        if (catalog.GetById(defId) is null)
            throw new InvalidOperationException($"Deck '{id}' references unknown card '{defId}'.");

    return new DeckDto
    {
        Id      = id,
        Name    = name,
        Faction = faction.ToString(),
        Entries = entries.Select(e => new DeckEntryDto
        {
            DefinitionId = e.DefinitionId,
            Copies       = e.Copies,
        }).ToList(),
    };
}

// ── DTOs (mirror of Core internals for the tool) ──────────────────────────────

internal sealed class CatalogFileDto
{
    public int             SchemaVersion  { get; set; }
    public string          CatalogVersion { get; set; } = "";
    public List<CardDto>   Cards          { get; set; } = new();
}

internal sealed class CardDto
{
    public string        Id        { get; set; } = "";
    public string        Name      { get; set; } = "";
    public string        Level     { get; set; } = "";
    public List<string>  Archetypes { get; set; } = new();
    public List<string>  Elements  { get; set; } = new();
    public string        Faction   { get; set; } = "";
    public int           BasePower { get; set; }
    public string?       AbilityId { get; set; }
}

internal sealed class DeckCollectionDto
{
    public int           SchemaVersion { get; set; }
    public List<DeckDto> Decks         { get; set; } = new();
}

internal sealed class DeckDto
{
    public string              Id      { get; set; } = "";
    public string              Name    { get; set; } = "";
    public string              Faction { get; set; } = "";
    public List<DeckEntryDto>  Entries { get; set; } = new();
}

internal sealed class DeckEntryDto
{
    public string DefinitionId { get; set; } = "";
    public int    Copies       { get; set; }
}
