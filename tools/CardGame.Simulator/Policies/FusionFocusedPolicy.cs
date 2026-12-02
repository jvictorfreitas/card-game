namespace CardGame.Simulator.Policies;

/// <summary>
/// Prioritises fusion, then summons, then attacks, then moves.
/// </summary>
public sealed class FusionFocusedPolicy : BasePolicy
{
    public override string Name => "FusionFocused";

    protected override GameCommand SelectAction(GameState state, PlayerId player, IRng rng)
    {
        // 1. Fuse
        var fusions = ActionHelper.GetValidFusions(state, player);
        if (fusions.Count > 0) return PickRandom(fusions, rng);

        // 2. Summon (get material on board for future fusions)
        var summons = ActionHelper.GetValidSummons(state, player);
        if (summons.Count > 0)
        {
            var pick = summons[rng.Next(0, summons.Count)];
            return new SummonCommand(player, pick.InstanceId, pick.Target);
        }

        // 3. Attack
        var attacks = ActionHelper.GetValidAttacks(state, player);
        if (attacks.Count > 0)
        {
            var pick = attacks[rng.Next(0, attacks.Count)];
            return new AttackCommand(player, pick.Attacker, pick.Target);
        }

        // 4. Move to front row to enable attacks
        var moves = ActionHelper.GetValidMoves(state, player);
        if (moves.Count > 0)
        {
            var pick = moves[rng.Next(0, moves.Count)];
            return new MoveCommand(player, pick.From, pick.To);
        }

        return new EndPhaseCommand(player);
    }
}
