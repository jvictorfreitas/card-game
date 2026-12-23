using CardGame.Core.Domain;

namespace CardGame.Core.Services;

public sealed record FusionValidation
{
    public bool IsValid { get; init; }
    public string? Error { get; init; }

    // Populated only when IsValid is true
    public CardInstance? Material1 { get; init; }
    public CardInstance? Material2 { get; init; }
    public CardDefinition? ResultDefinition { get; init; }
    public BoardPosition? ResultPosition { get; init; }

    /// <summary>
    /// Every result the materials can produce (DEC-FUS-006): two Advanced definitions for a
    /// Base+Base fusion of different archetypes, one otherwise. Filled whenever the materials
    /// form a valid combination — also when the command is rejected only because the result
    /// choice is missing or invalid, so the preview can offer the options. Empty otherwise.
    /// </summary>
    public IReadOnlyList<CardDefinition> ResultOptions { get; init; } = [];

    /// <summary>True when the materials allow more than one result and the player must choose.</summary>
    public bool RequiresResultChoice => ResultOptions.Count > 1;

    /// <summary>True when at least one material originates from the board (DEC-FUS-003/004).</summary>
    public bool AnyMaterialFromBoard { get; init; }
}
