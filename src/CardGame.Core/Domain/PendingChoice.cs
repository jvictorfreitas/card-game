using CardGame.Core.Events;

namespace CardGame.Core.Domain;

/// <summary>
/// Represents a pending player selection required by an ability.
/// Stored on GameState; blocks incompatible gameplay commands (DEC-ABL-003).
/// </summary>
public sealed class PendingChoice
{
    public required PlayerId ActivePlayer { get; init; }
    public required string AbilityId { get; init; }

    /// <summary>InstanceId of the unit whose ability created the choice (reported in TargetSelectedEvent).</summary>
    public required Guid SourceInstanceId { get; init; }

    public required IReadOnlyList<BoardPosition> ValidTargets { get; init; }
    public required int RequiredCount { get; init; }

    /// <summary>
    /// Continuation: given the selected target InstanceIds, returns new events and
    /// an optional next PendingChoice (for multi-step abilities like Drenagem Vital).
    /// </summary>
    public required Func<GameState, IReadOnlyList<Guid>, (IReadOnlyList<GameEvent> Events, PendingChoice? Next)> Continue { get; init; }

    /// <summary>
    /// Optional condition a unit must still meet when a queued choice is revalidated
    /// (e.g. heal targets must be damaged — DEC-ABL-016). Null = any unit still on its position.
    /// </summary>
    public Func<CardInstance, bool>? TargetFilter { get; init; }

    /// <summary>Copy with a new target set and count (used when a queued choice is revalidated).</summary>
    public PendingChoice WithTargets(IReadOnlyList<BoardPosition> validTargets, int requiredCount) => new()
    {
        ActivePlayer     = ActivePlayer,
        AbilityId        = AbilityId,
        SourceInstanceId = SourceInstanceId,
        ValidTargets     = validTargets,
        RequiredCount    = requiredCount,
        Continue         = Continue,
        TargetFilter     = TargetFilter,
    };
}
