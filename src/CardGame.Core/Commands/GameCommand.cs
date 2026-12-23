using CardGame.Core.Domain;

namespace CardGame.Core.Commands;

public abstract record GameCommand(PlayerId Player);

public sealed record SummonCommand(
    PlayerId Player,
    Guid InstanceId,
    BoardPosition Target)
    : GameCommand(Player);

public sealed record MoveCommand(
    PlayerId Player,
    BoardPosition From,
    BoardPosition To)
    : GameCommand(Player);

public sealed record AttackCommand(
    PlayerId Player,
    BoardPosition Attacker,
    BoardPosition Target)
    : GameCommand(Player);

/// <summary>Origem de um material de fusão: mão (BoardPosition nulo) ou tabuleiro.</summary>
public readonly record struct FusionMaterial(Guid InstanceId, BoardPosition? BoardPosition);

/// <param name="ResultArchetype">
/// Archetype of the resulting Advanced card. Required only for Base+Base fusions whose materials
/// have different archetypes, and then must be one of the two (DEC-FUS-006). Leave null otherwise.
/// </param>
public sealed record FuseCommand(
    PlayerId Player,
    FusionMaterial Material1,
    FusionMaterial Material2,
    BoardPosition Target,
    Archetype? ResultArchetype = null)
    : GameCommand(Player);

public sealed record EndPhaseCommand(PlayerId Player) : GameCommand(Player);

/// <summary>The active player gives up the match and loses it (DEC-GAM-001).</summary>
public sealed record SurrenderCommand(PlayerId Player) : GameCommand(Player);

/// <summary>Resolves a pending ability target selection.</summary>
public sealed record SelectTargetCommand(
    PlayerId Player,
    IReadOnlyList<Guid> SelectedTargets)
    : GameCommand(Player);
