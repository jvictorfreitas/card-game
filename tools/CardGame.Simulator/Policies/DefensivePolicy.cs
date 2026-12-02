namespace CardGame.Simulator.Policies;

/// <summary>
/// Summons first; attacks only when attacker has power advantage or direct attack is available.
/// Avoids risky trades.
/// </summary>
public sealed class DefensivePolicy : BasePolicy
{
    public override string Name => "Defensive";

    protected override GameCommand SelectAction(GameState state, PlayerId player, IRng rng)
    {
        // 1. Summon
        var summons = ActionHelper.GetValidSummons(state, player);
        if (summons.Count > 0)
        {
            var pick = summons[rng.Next(0, summons.Count)];
            return new SummonCommand(player, pick.InstanceId, pick.Target);
        }

        // 2. Fuse (defensive — upgrade units to be harder to kill)
        var fusions = ActionHelper.GetValidFusions(state, player);
        if (fusions.Count > 0) return PickRandom(fusions, rng);

        // 3. Attack only when favorable (attacker power > defender power) or direct
        var attacks = ActionHelper.GetValidAttacks(state, player);
        var favorable = attacks
            .Where(a =>
            {
                if (a.IsDirect) return true;
                var attacker = state.Board.GetAt(a.Attacker);
                var defender = state.Board.GetAt(a.Target);
                return attacker is not null && defender is not null
                    && attacker.CurrentPower > defender.CurrentPower;
            })
            .ToList();
        if (favorable.Count > 0)
        {
            var pick = PickRandom(favorable, rng);
            return new AttackCommand(player, pick.Attacker, pick.Target);
        }

        return new EndPhaseCommand(player);
    }
}
