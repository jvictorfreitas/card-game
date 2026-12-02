namespace CardGame.Simulator.Policies;

/// <summary>
/// Fuses when 2+ units are on the board; attacks when advantageous or direct; summons; moves to advance units.
/// </summary>
public sealed class BalancedPolicy : BasePolicy
{
    public override string Name => "Balanced";

    protected override GameCommand SelectAction(GameState state, PlayerId player, IRng rng)
    {
        // 1. Fuse if 2+ own units on board
        if (ActionHelper.BoardUnitCount(state, player) >= 2)
        {
            var fusions = ActionHelper.GetValidFusions(state, player);
            if (fusions.Count > 0) return PickRandom(fusions, rng);
        }

        // 2. Attack if advantageous (>=) or direct
        var attacks = ActionHelper.GetValidAttacks(state, player);
        var favorable = attacks
            .Where(a =>
            {
                if (a.IsDirect) return true;
                var attacker = state.Board.GetAt(a.Attacker);
                var defender = state.Board.GetAt(a.Target);
                return attacker is not null && defender is not null
                    && attacker.CurrentPower >= defender.CurrentPower;
            })
            .ToList();
        if (favorable.Count > 0)
        {
            var pick = PickRandom(favorable, rng);
            return new AttackCommand(player, pick.Attacker, pick.Target);
        }

        // 3. Summon
        var summons = ActionHelper.GetValidSummons(state, player);
        if (summons.Count > 0)
        {
            var pick = summons[rng.Next(0, summons.Count)];
            return new SummonCommand(player, pick.InstanceId, pick.Target);
        }

        // 4. Move (advance back-row units to front row)
        var moves = ActionHelper.GetValidMoves(state, player);
        var advances = moves.Where(m => m.To.IsFrontRow).ToList();
        if (advances.Count > 0)
        {
            var pick = PickRandom(advances, rng);
            return new MoveCommand(player, pick.From, pick.To);
        }
        if (moves.Count > 0)
        {
            var pick = PickRandom(moves, rng);
            return new MoveCommand(player, pick.From, pick.To);
        }

        return new EndPhaseCommand(player);
    }
}
