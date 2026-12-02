namespace CardGame.Simulator.Policies;

/// <summary>
/// Uniform random over all valid actions including EndPhase.
/// </summary>
public sealed class RandomPolicy : BasePolicy
{
    public override string Name => "Random";

    protected override GameCommand SelectAction(GameState state, PlayerId player, IRng rng)
    {
        var options = new List<GameCommand>();

        foreach (var (id, pos) in ActionHelper.GetValidSummons(state, player))
            options.Add(new SummonCommand(player, id, pos));

        foreach (var (from, to) in ActionHelper.GetValidMoves(state, player))
            options.Add(new MoveCommand(player, from, to));

        foreach (var (atk, tgt, _) in ActionHelper.GetValidAttacks(state, player))
            options.Add(new AttackCommand(player, atk, tgt));

        foreach (var fuse in ActionHelper.GetValidFusions(state, player))
            options.Add(fuse);

        options.Add(new EndPhaseCommand(player));

        return PickRandom(options, rng);
    }
}
