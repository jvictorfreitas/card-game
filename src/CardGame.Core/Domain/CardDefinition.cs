namespace CardGame.Core.Domain;

/// <summary>
/// Dados imutáveis de uma carta. Duas instâncias com o mesmo Id representam a mesma definição.
/// </summary>
public sealed record CardDefinition
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required CardLevel Level { get; init; }

    /// <summary>Arquétipos ordenados, sem duplicatas; 1 elemento para Base/Avançada, 1–2 para Lendária.</summary>
    public required IReadOnlyList<Archetype> Archetypes { get; init; }

    /// <summary>Elementos ordenados, sem duplicatas; 1 elemento para Base/Avançada, 1–2 para Lendária.</summary>
    public required IReadOnlyList<Element> Elements { get; init; }

    public required Faction Faction { get; init; }
    public required int BasePower { get; init; }

    /// <summary>Referência à definição de habilidade. Nulo = sem habilidade.</summary>
    public string? AbilityId { get; init; }

    /// <summary>Lendária com dois arquétipos distintos.</summary>
    public bool IsHybrid => Level == CardLevel.Legendary && Archetypes.Count == 2;

    /// <summary>Lendária com um único arquétipo (mesmo arquétipo dos dois materiais).</summary>
    public bool IsSpecialized => Level == CardLevel.Legendary && Archetypes.Count == 1;

    // Igualdade baseada no Id — o catálogo garante unicidade do Id.
    public bool Equals(CardDefinition? other) => other is not null && Id == other.Id;
    public override int GetHashCode() => Id.GetHashCode(StringComparison.Ordinal);
}
