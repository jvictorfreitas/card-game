using CardGame.Core.Domain;
using CardGame.Core.Services;

namespace CardGame.Godot.UI;

/// <summary>
/// Player-facing PT-BR texts for abilities (UX-PT-004, issue #39): the name and a short
/// description of what the ability does. Names and wording follow ABILITIES.md; the numbers come
/// from the Game Core (<see cref="AbilityRegistry"/>: effect parameters and per-level values), so no
/// rule value is duplicated here. Display only — no rule is evaluated.
/// </summary>
public static class AbilityTexts
{
    private sealed record Text(string Name, string Effect);

    // Effect templates: {0}, {1}… are the Core effect parameters in order (AbilitySpec.Effects);
    // {n} is the per-level value of a conventional ability; {s} pluralizes the word before it.
    private static readonly Dictionary<string, Text> Texts = new()
    {
        // ── Conventional (value by level: Base / Avançada / Lendária) ─────────────
        ["ability-warrior"] = new("Provocar",
            "Contínua: inimigos que alcançam esta unidade só podem atacar unidades com Provocar e não podem atacar diretamente."),
        ["ability-mage"] = new("Atordoar",
            "Ao entrar: atordoa {n} inimigo{s} à sua escolha até o fim do próximo turno do dono. Atordoada, a unidade não move, não ataca e não retalia."),
        ["ability-dragon"] = new("Alcance",
            "Contínua: ataca unidades da retaguarda inimiga e pode atacar a partir da própria retaguarda. A linha de frente inimiga ainda protege a unidade atrás dela."),
        ["ability-zombie"] = new("Regenerar",
            "Uma vez: ao ser destruída, sobrevive com Poder {n}."),
        ["ability-fairy"] = new("Curar",
            "Ao entrar: cura {n} de dano de outro aliado ferido."),
        ["ability-demon"] = new("Descartar",
            "Ao entrar: o oponente descarta {n} carta{s} aleatória{s} da mão."),

        // ── Hybrid (Legendary) ────────────────────────────────────────────────────
        ["ability-warrior-mage"] = new("Guardião Arcano",
            "Ao sobreviver defendendo: atordoa o atacante sobrevivente."),
        ["ability-warrior-dragon"] = new("Fúria Dracônica",
            "Ao atacar uma unidade: causa +{0} de dano."),
        ["ability-warrior-zombie"] = new("Última Resistência",
            "Uma vez: ao ser destruída, sobrevive com Poder {0}."),
        ["ability-warrior-fairy"] = new("Guardião Sagrado",
            "Ao sobreviver defendendo: cura {0} de dano de si mesma."),
        ["ability-warrior-demon"] = new("Terror Marcial",
            "Ao destruir um inimigo em combate: o oponente descarta {0} carta aleatória da mão."),
        ["ability-mage-dragon"] = new("Sopro Arcano",
            "Ao entrar: atordoa todos os inimigos da mesma coluna."),
        ["ability-mage-zombie"] = new("Maldição Eterna",
            "Ao ser destruída: atordoa um inimigo à sua escolha."),
        ["ability-mage-fairy"] = new("Purificação Arcana",
            "Ao entrar: remove o atordoamento e cura {1} de dano dos aliados vizinhos (lados, frente e trás)."),
        ["ability-mage-demon"] = new("Ruptura Mental",
            "Ao entrar: atordoa um inimigo à sua escolha e o oponente descarta {1} carta aleatória da mão."),
        ["ability-dragon-zombie"] = new("Sopro da Morte",
            "Ao entrar: causa {0} de dano a todos os inimigos da mesma coluna."),
        ["ability-dragon-fairy"] = new("Sopro Vital",
            "Ao destruir um inimigo em combate: cura {0} de dano de um aliado ferido à sua escolha."),
        ["ability-dragon-demon"] = new("Chamas Abissais",
            "Ao entrar: causa {0} de dano a um inimigo à sua escolha e o oponente descarta {1} carta aleatória da mão."),
        ["ability-zombie-fairy"] = new("Ciclo da Vida",
            "Uma vez: ao ser destruída, sobrevive com Poder {0} e cura {1} de dano dos aliados vizinhos (lados, frente e trás)."),
        ["ability-zombie-demon"] = new("Pacto Profano",
            "Uma vez: ao ser destruída, sobrevive com Poder {0} e o oponente descarta {1} carta aleatória da mão."),
        ["ability-fairy-demon"] = new("Drenagem Vital",
            "Ao entrar: causa até {0} de dano a um inimigo à sua escolha e cura um aliado ferido pelo dano causado."),
    };

    /// <summary>True when the ability ID has a PT-BR name and description.</summary>
    public static bool Has(string? abilityId) => abilityId is not null && Texts.ContainsKey(abilityId);

    /// <summary>Returns the Portuguese display name for an ability ID, or the raw ID if unmapped.</summary>
    public static string Name(string? abilityId) =>
        abilityId is not null && Texts.TryGetValue(abilityId, out var text) ? text.Name : abilityId ?? "";

    /// <summary>
    /// What the card's ability does, with the card's own values (e.g. a Legendary Mage stuns 2).
    /// Empty when the card has no mapped ability.
    /// </summary>
    public static string Effect(CardInstance card)
    {
        var id = card.Definition.AbilityId;
        if (id is null || !Texts.TryGetValue(id, out var text)) return "";

        var value  = LevelValue(card);
        var effect = text.Effect
            .Replace("{n}", value.ToString())
            .Replace("{s}", value == 1 ? "" : "s");
        var spec = AbilityRegistry.Get(id);
        if (spec is not null)
            for (var i = 0; i < spec.Effects.Length; i++)
                effect = effect.Replace($"{{{i}}}", spec.Effects[i].Param.ToString());

        if (spec?.DestroyPreventionEffect is not null && card.HasUsedDestroyPrevention)
            effect += " (já usada)";
        return effect;
    }

    /// <summary>Per-level value of a conventional ability, from the Core.</summary>
    private static int LevelValue(CardInstance card) =>
        card.Definition.AbilityId == "ability-mage"
            ? AbilityRegistry.GetStunCount(card)
            : AbilityRegistry.GetConventionalParam(card);
}
