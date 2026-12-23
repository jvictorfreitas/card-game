using CardGame.Core.Domain;

namespace CardGame.Core.Services;

/// <summary>
/// Outcome of <see cref="FusionResolver.ResolveCombination"/>: what two card definitions produce
/// when fused, independent of any match state.
/// </summary>
/// <param name="ResultOptions">
/// Every result the materials can produce, in canonical order: two Advanced definitions for a
/// Base+Base fusion of different archetypes (DEC-FUS-006), one otherwise; empty when invalid.
/// </param>
/// <param name="Error">Why the definitions cannot be fused; null when valid.</param>
public sealed record FusionCombination(IReadOnlyList<CardDefinition> ResultOptions, string? Error)
{
    public bool IsValid => ResultOptions.Count > 0;

    /// <summary>True when the materials allow more than one result and the player must choose.</summary>
    public bool RequiresResultChoice => ResultOptions.Count > 1;

    internal static FusionCombination Invalid(string error) => new([], error);
}
