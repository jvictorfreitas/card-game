using CardGame.Core.Domain;

namespace CardGame.Core.Events;

public abstract record GameEvent;

public sealed record CardSummonedEvent(
    PlayerId Player,
    Guid InstanceId,
    BoardPosition Position)
    : GameEvent;

public sealed record CardMovedEvent(
    PlayerId Player,
    Guid InstanceId,
    BoardPosition From,
    BoardPosition To)
    : GameEvent;

public sealed record CardAttackedEvent(
    PlayerId Attacker,
    BoardPosition AttackerPosition,
    BoardPosition TargetPosition)
    : GameEvent;

public sealed record CardDestroyedEvent(
    Guid InstanceId,
    BoardPosition Position)
    : GameEvent;

public sealed record DamageDealtToPlayerEvent(
    PlayerId Target,
    int Amount,
    int RemainingHp)
    : GameEvent;

public sealed record CardDrawnEvent(PlayerId Player, Guid InstanceId) : GameEvent;

public sealed record CardDiscardedEvent(PlayerId Player, Guid InstanceId) : GameEvent;

public sealed record TurnChangedEvent(PlayerId NewCurrentPlayer, int TurnNumber) : GameEvent;

public sealed record GameEndedEvent(GameResult Result) : GameEvent;

public sealed record GameStartedEvent(PlayerId FirstPlayer) : GameEvent;

public sealed record TurnStartedEvent(PlayerId ActivePlayer, int TurnNumber) : GameEvent;

public sealed record PhaseChangedEvent(TurnPhase Phase) : GameEvent;

public sealed record TurnEndedEvent(PlayerId Player) : GameEvent;

public sealed record CardFusedEvent(
    PlayerId Player,
    Guid Material1InstanceId,
    Guid Material2InstanceId,
    Guid ResultInstanceId,
    BoardPosition ResultPosition) : GameEvent;
