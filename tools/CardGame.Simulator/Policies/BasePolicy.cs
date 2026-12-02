namespace CardGame.Simulator.Policies;

/// <summary>
/// Handles PendingChoice resolution uniformly; subclasses implement <see cref="SelectAction"/>.
/// </summary>
public abstract class BasePolicy : IPolicy
{
    public abstract string Name { get; }

    public GameCommand SelectCommand(GameState state, PlayerId player, IRng rng)
    {
        if (state.PendingChoice is not null && state.PendingChoice.ActivePlayer == player)
            return ActionHelper.ResolveChoiceRandom(state, player, rng);

        return SelectAction(state, player, rng);
    }

    protected abstract GameCommand SelectAction(GameState state, PlayerId player, IRng rng);

    protected static T PickRandom<T>(IReadOnlyList<T> list, IRng rng) =>
        list[rng.Next(0, list.Count)];
}
