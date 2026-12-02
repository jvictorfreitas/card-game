namespace CardGame.Simulator.Policies;

public interface IPolicy
{
    string Name { get; }

    /// <summary>
    /// Selects a command for <paramref name="player"/> given the current state.
    /// Must return <see cref="SelectTargetCommand"/> when
    /// <c>state.PendingChoice?.ActivePlayer == player</c>.
    /// Must never return null; falls back to <see cref="EndPhaseCommand"/> when no action is preferred.
    /// </summary>
    GameCommand SelectCommand(GameState state, PlayerId player, IRng rng);
}
