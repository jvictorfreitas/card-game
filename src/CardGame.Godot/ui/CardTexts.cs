using CardGame.Core.Atlas;
using CardGame.Core.Domain;

namespace CardGame.Godot.UI;

/// <summary>
/// PT-BR display names of card attributes, shared by the card details (UI_INTERACTIONS §2) and the
/// Fusion Atlas (Etapa 09C). Display only: no rule depends on these strings.
/// </summary>
public static class CardTexts
{
    public static string LevelName(CardLevel level) => level switch
    {
        CardLevel.Base      => "Base",
        CardLevel.Advanced  => "Avançada",
        CardLevel.Legendary => "Lendária",
        _                   => level.ToString(),
    };

    public static string FactionName(Faction faction) => faction switch
    {
        Faction.Order       => "Ordem",
        Faction.Destruction => "Destruição",
        _                   => faction.ToString(),
    };

    public static string ArchetypeName(Archetype a) => a switch
    {
        Archetype.Warrior => "Guerreiro",
        Archetype.Mage    => "Mago",
        Archetype.Dragon  => "Dragão",
        Archetype.Zombie  => "Zumbi",
        Archetype.Fairy   => "Fada",
        Archetype.Demon   => "Demônio",
        _                 => a.ToString(),
    };

    public static string ElementName(Element e) => e switch
    {
        Element.Water => "Água",
        Element.Earth => "Terra",
        Element.Fire  => "Fogo",
        Element.Air   => "Ar",
        _             => e.ToString(),
    };

    public static string RecipeKindName(FusionRecipeKind kind) => kind switch
    {
        FusionRecipeKind.BaseBase         => "Base + Base",
        FusionRecipeKind.AdvancedBase     => "Avançada + Base",
        FusionRecipeKind.AdvancedAdvanced => "Avançada + Avançada",
        _                                 => kind.ToString(),
    };

    /// <summary>"Especializada" / "Híbrida" for Legendaries, empty otherwise.</summary>
    public static string LegendaryKindName(CardDefinition def) =>
        def.IsHybrid ? "Híbrida" : def.IsSpecialized ? "Especializada" : "";

    /// <summary>
    /// Catalog name plus level, e.g. "Warrior Fire (Avançada)": the catalog repeats a name across
    /// levels, so lists that mix levels need the level to tell the cards apart.
    /// </summary>
    public static string NameWithLevel(CardDefinition def) => $"{def.Name} ({LevelName(def.Level)})";
}
