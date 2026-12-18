using Godot;
using CardGame.Core.Domain;

namespace CardGame.Godot.UI;

/// <summary>
/// Maps cards to their art in res://assets/art/ (DEC-UI-001 revised, issue #30).
/// The mapping is a naming rule, not a list, so the final art can replace the files without code changes:
///   Base, Advanced and specialized Legendary → cards/card_{archetype}.jpg
///   hybrid Legendary                         → cards/legend_{a}_{b}.jpg (archetypes in enum order)
/// A missing file is not an error: the hybrid falls back to its first archetype, anything else to null.
/// Images are imported with tools/import-art.ps1.
/// </summary>
public static class CardArt
{
    private const string Root = "res://assets/art/";

    private static readonly Dictionary<string, Texture2D?> Cache = new();

    /// <summary>Art file name without extension, e.g. "card_mage" or "legend_mage_zombie".</summary>
    public static string ArtName(CardDefinition def)
    {
        var archetypes = def.Archetypes.Distinct().OrderBy(a => (int)a).ToArray();
        return archetypes.Length >= 2
            ? $"legend_{Key(archetypes[0])}_{Key(archetypes[1])}"
            : $"card_{Key(archetypes[0])}";
    }

    public static Texture2D? ForCard(CardDefinition def) =>
        Load($"{Root}cards/{ArtName(def)}.jpg")
        ?? Load($"{Root}cards/card_{Key(def.Archetypes.OrderBy(a => (int)a).First())}.jpg");

    public static Texture2D? CardBack(Faction faction) =>
        Load($"{Root}backs/cardback_{(faction == Faction.Order ? "order" : "destruction")}.jpg");

    /// <summary>Full-screen background by name ("board", "menu"); null until the image exists.</summary>
    public static Texture2D? Background(string name) => Load($"{Root}bg/bg_{name}.jpg");

    /// <summary>Effect texture by name ("slash", "stun", ...), transparent PNG.</summary>
    public static Texture2D? Effect(string name) => Load($"{Root}fx/fx_{name}.png");

    /// <summary>
    /// The player's faction, read from the cards they own (decks are single-faction).
    /// Falls back to the starter-deck assignment (Player 1 = Order) when no card is found.
    /// </summary>
    public static Faction FactionOf(PlayerState player)
    {
        var card = player.Deck.Concat(player.Hand).Concat(player.Graveyard)
                         .Concat(player.FusionZone).Concat(player.RemovedFromGame)
                         .FirstOrDefault();
        return card?.Definition.Faction
               ?? (player.Id == PlayerId.Player1 ? Faction.Order : Faction.Destruction);
    }

    private static string Key(Archetype a) => a.ToString().ToLowerInvariant();

    private static Texture2D? Load(string path)
    {
        if (Cache.TryGetValue(path, out var cached)) return cached;
        var texture = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
        Cache[path] = texture;
        return texture;
    }
}
