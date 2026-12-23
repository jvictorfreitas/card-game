namespace CardGame.Simulator;

/// <summary>
/// Pure, stateless query helpers for simulator policies.
/// Uses static resolver instances — never called on mutation paths.
/// </summary>
public static class ActionHelper
{
    // Static instances for pure queries only (rng is never called in GetValidTargets / IsDirectAttackAvailable).
    private static readonly AbilityResolver _abilityResolver = new(new SeededRng(0));
    private static readonly CombatResolver  _combat  = new(_abilityResolver);
    private static readonly FusionResolver  _fusion  = new();

    // ── Summons ────────────────────────────────────────────────────────────────

    public static IReadOnlyList<(Guid InstanceId, BoardPosition Target)> GetValidSummons(
        GameState state, PlayerId player)
    {
        if (state.Phase != TurnPhase.Action || state.CurrentPlayer != player) return [];
        var ps = state.GetPlayer(player);
        if (!ps.SummonOrFuseActionAvailable) return [];

        var result = new List<(Guid, BoardPosition)>();
        foreach (var card in ps.Hand)
        {
            if (card.Definition.Level == CardLevel.Legendary) continue;
            for (var col = 0; col < 5; col++)
            {
                var pos = new BoardPosition(player, 0, col);
                if (state.Board.IsEmpty(pos))
                    result.Add((card.InstanceId, pos));
            }
        }
        return result;
    }

    // ── Moves ──────────────────────────────────────────────────────────────────

    public static IReadOnlyList<(BoardPosition From, BoardPosition To)> GetValidMoves(
        GameState state, PlayerId player)
    {
        if (state.Phase != TurnPhase.Action || state.CurrentPlayer != player) return [];

        var result = new List<(BoardPosition, BoardPosition)>();
        foreach (var (pos, card) in state.Board.GetPlayerCards(player))
        {
            if (!card.CanMove || card.IsStunned) continue;
            foreach (var (dr, dc) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var newRow = pos.Row + dr;
                var newCol = pos.Column + dc;
                if (!BoardPosition.IsValid(newRow, newCol)) continue;
                var to = new BoardPosition(player, newRow, newCol);
                if (state.Board.IsEmpty(to))
                    result.Add((pos, to));
            }
        }
        return result;
    }

    // ── Attacks ────────────────────────────────────────────────────────────────

    /// <summary>Returns (attacker, target, isDirect) tuples for all valid attacks.</summary>
    public static IReadOnlyList<(BoardPosition Attacker, BoardPosition Target, bool IsDirect)> GetValidAttacks(
        GameState state, PlayerId player)
    {
        if (state.Phase != TurnPhase.Action || state.CurrentPlayer != player) return [];

        var opponent = player == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1;
        var result = new List<(BoardPosition, BoardPosition, bool)>();

        foreach (var (pos, card) in state.Board.GetPlayerCards(player))
        {
            if (!card.CanAttack || card.IsStunned) continue;

            // Row rules (front row, or back row with Range — DEC-ABL-010) live in the Core queries.
            var unitTargets = _combat.GetValidTargets(state, pos);
            foreach (var target in unitTargets)
                result.Add((pos, target, false));

            if (_combat.IsDirectAttackAvailable(state, pos))
                result.Add((pos, new BoardPosition(opponent, 1, pos.Column), true));
        }
        return result;
    }

    // ── Fusions ────────────────────────────────────────────────────────────────

    public static IReadOnlyList<FuseCommand> GetValidFusions(GameState state, PlayerId player)
    {
        if (state.Phase != TurnPhase.Action || state.CurrentPlayer != player) return [];
        var ps = state.GetPlayer(player);
        if (!ps.SummonOrFuseActionAvailable) return [];

        var fusions = new List<FuseCommand>();
        var hand = ps.Hand;
        var boardCards = state.Board.GetPlayerCards(player).ToList();

        // Hand + Hand → empty back-row slot
        for (var i = 0; i < hand.Count; i++)
        for (var j = i + 1; j < hand.Count; j++)
        {
            var m1 = new FusionMaterial(hand[i].InstanceId, null);
            var m2 = new FusionMaterial(hand[j].InstanceId, null);
            for (var col = 0; col < 5; col++)
            {
                var target = new BoardPosition(player, 0, col);
                if (!state.Board.IsEmpty(target)) continue;
                var cmd = new FuseCommand(player, m1, m2, target);
                AddValidFusions(fusions, state, cmd);
            }
        }

        // Board + Hand (target = board card's position)
        foreach (var (bPos, bCard) in boardCards)
        foreach (var hCard in hand)
        {
            var cmd = new FuseCommand(player,
                new FusionMaterial(bCard.InstanceId, bPos),
                new FusionMaterial(hCard.InstanceId, null),
                bPos);
            AddValidFusions(fusions, state, cmd);

            // Also try reversed material order (hand is mat1, board is mat2)
            var cmd2 = new FuseCommand(player,
                new FusionMaterial(hCard.InstanceId, null),
                new FusionMaterial(bCard.InstanceId, bPos),
                bPos);
            AddValidFusions(fusions, state, cmd2);
        }

        // Board + Board → one of the two positions
        for (var i = 0; i < boardCards.Count; i++)
        for (var j = i + 1; j < boardCards.Count; j++)
        {
            var (pos1, card1) = boardCards[i];
            var (pos2, card2) = boardCards[j];
            var m1 = new FusionMaterial(card1.InstanceId, pos1);
            var m2 = new FusionMaterial(card2.InstanceId, pos2);
            foreach (var target in new[] { pos1, pos2 })
            {
                var cmd = new FuseCommand(player, m1, m2, target);
                AddValidFusions(fusions, state, cmd);
            }
        }

        return fusions;
    }

    /// <summary>
    /// Adds the command if valid. When the materials allow two results (DEC-FUS-006), adds one
    /// command per result archetype so policies can choose among them.
    /// </summary>
    private static void AddValidFusions(List<FuseCommand> fusions, GameState state, FuseCommand cmd)
    {
        var validation = _fusion.Validate(state, cmd);
        if (validation.IsValid)
        {
            fusions.Add(cmd);
            return;
        }
        if (!validation.RequiresResultChoice) return;

        foreach (var option in validation.ResultOptions)
        {
            var chosen = cmd with { ResultArchetype = option.Archetypes[0] };
            if (_fusion.Validate(state, chosen).IsValid)
                fusions.Add(chosen);
        }
    }

    // ── Pending choice ─────────────────────────────────────────────────────────

    public static SelectTargetCommand ResolveChoiceRandom(GameState state, PlayerId player, IRng rng)
    {
        var choice = state.PendingChoice!;
        var count  = Math.Min(choice.RequiredCount, choice.ValidTargets.Count);

        var indices = Enumerable.Range(0, choice.ValidTargets.Count).ToList();
        rng.Shuffle(indices);

        var guids = indices.Take(count)
            .Select(i => choice.ValidTargets[i])
            .Select(pos => state.Board.GetAt(pos)?.InstanceId ?? Guid.Empty)
            .Where(g => g != Guid.Empty)
            .ToList();

        return new SelectTargetCommand(player, guids);
    }

    // ── Board unit count ───────────────────────────────────────────────────────

    public static int BoardUnitCount(GameState state, PlayerId player) =>
        state.Board.GetPlayerCards(player).Count();
}
