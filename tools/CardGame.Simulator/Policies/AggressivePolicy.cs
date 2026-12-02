namespace CardGame.Simulator.Policies;

/// <summary>
/// Prioritises attacking, then summons and fusions, then ends turn.
/// </summary>
public sealed class AggressivePolicy : BasePolicy
{
    public override string Name => "Aggressive";

    protected override GameCommand SelectAction(GameState state, PlayerId player, IRng rng)
    {
        // 1. Attack any valid target (prefer direct attacks for direct player damage)
        var attacks = ActionHelper.GetValidAttacks(state, player);
        if (attacks.Count > 0)
        {
            var direct = attacks.Where(a => a.IsDirect).ToList();
            if (direct.Count > 0) return Attack(PickRandom(direct, rng), player);
            return Attack(PickRandom(attacks, rng), player);
        }

        // 2. Fuse
        var fusions = ActionHelper.GetValidFusions(state, player);
        if (fusions.Count > 0) return PickRandom(fusions, rng);

        // 3. Summon
        var summons = ActionHelper.GetValidSummons(state, player);
        if (summons.Count > 0) return Summon(PickRandom(summons, rng), player);

        // 4. Move (advance to front row)
        var moves = ActionHelper.GetValidMoves(state, player);
        var advances = moves.Where(m => m.To.IsFrontRow).ToList();
        if (advances.Count > 0) return Move(PickRandom(advances, rng), player);
        if (moves.Count > 0) return Move(PickRandom(moves, rng), player);

        return new EndPhaseCommand(player);
    }

    private static AttackCommand Attack((BoardPosition Attacker, BoardPosition Target, bool _) a, PlayerId p) =>
        new(p, a.Attacker, a.Target);

    private static SummonCommand Summon((Guid Id, BoardPosition Pos) s, PlayerId p) =>
        new(p, s.Id, s.Pos);

    private static MoveCommand Move((BoardPosition From, BoardPosition To) m, PlayerId p) =>
        new(p, m.From, m.To);
}
