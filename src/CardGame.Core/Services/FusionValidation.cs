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

    /// <summary>True when at least one material originates from the board (DEC-FUS-003/004).</summary>
    public bool AnyMaterialFromBoard { get; init; }
}
