namespace CardGame.Godot.UI;

/// <summary>
/// Maps ability IDs to localized Portuguese display names (UX-PT-004).
/// </summary>
public static class AbilityNames
{
    private static readonly Dictionary<string, string> _names = new()
    {
        // ── Conventional ──────────────────────────────────────────────────────
        ["ability-warrior"]        = "Provocar",
        ["ability-mage"]           = "Atordoar",
        ["ability-dragon"]         = "Alcance",
        ["ability-zombie"]         = "Regenerar",
        ["ability-fairy"]          = "Curar",
        ["ability-demon"]          = "Descartar",

        // ── Hybrid ────────────────────────────────────────────────────────────
        ["ability-warrior-mage"]   = "Guardião Arcano",
        ["ability-warrior-dragon"] = "Fúria Dracônica",
        ["ability-warrior-zombie"] = "Última Resistência",
        ["ability-warrior-fairy"]  = "Guardião Sagrado",
        ["ability-warrior-demon"]  = "Golpe Fatal",
        ["ability-mage-dragon"]    = "Chama Arcana",
        ["ability-mage-zombie"]    = "Maldição Sombria",
        ["ability-mage-fairy"]     = "Nexo Vital",
        ["ability-mage-demon"]     = "Drenagem Vital",
        ["ability-dragon-zombie"]  = "Escamas Imortais",
        ["ability-dragon-fairy"]   = "Fogo Sagrado",
        ["ability-dragon-demon"]   = "Devastação",
        ["ability-zombie-fairy"]   = "Ciclo da Vida",
        ["ability-zombie-demon"]   = "Pacto das Sombras",
        ["ability-fairy-demon"]    = "Espírito Vingativo",
    };

    /// <summary>Returns the Portuguese display name for an ability ID, or the raw ID if unmapped.</summary>
    public static string Get(string? abilityId) =>
        abilityId is not null && _names.TryGetValue(abilityId, out var name) ? name : abilityId ?? "";
}
