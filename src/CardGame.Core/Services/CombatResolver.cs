using CardGame.Core.Commands;
using CardGame.Core.Domain;
using CardGame.Core.Events;

namespace CardGame.Core.Services;

public sealed class CombatResolver
{
    private readonly AbilityResolver _abilities;

    public CombatResolver(AbilityResolver abilities) => _abilities = abilities;

    // -------------------------------------------------------------------------
    // Movement
    // -------------------------------------------------------------------------

    public CommandResult ResolveMove(GameState state, MoveCommand cmd)
    {
        var error = ValidateMove(state, cmd);
        if (error is not null)
            return CommandResult.Fail(error);

        var card = state.Board.Remove(cmd.From)!;
        state.Board.TryPlace(cmd.To, card);
        card.CanMove = false;

        return CommandResult.Ok(new CardMovedEvent(cmd.Player, card.InstanceId, cmd.From, cmd.To));
    }

    public string? ValidateMove(GameState state, MoveCommand cmd)
    {
        if (state.Phase != TurnPhase.Action)
            return "Movement is only allowed during the Action phase.";

        if (cmd.Player != state.CurrentPlayer)
            return "Only the active player can move.";

        var card = state.Board.GetAt(cmd.From);
        if (card is null)
            return "No unit at the source position.";

        if (card.Owner != cmd.Player)
            return "The unit does not belong to the active player.";

        if (!card.CanMove)
            return "This unit has already moved or cannot move this turn.";

        if (card.IsStunned)
            return "Stunned units cannot move.";

        if (cmd.To.Player != cmd.Player)
            return "Units can only move within their own territory.";

        var dr = Math.Abs(cmd.To.Row - cmd.From.Row);
        var dc = Math.Abs(cmd.To.Column - cmd.From.Column);
        if (!((dr == 1 && dc == 0) || (dr == 0 && dc == 1)))
            return "Movement must be exactly one orthogonal step.";

        if (!state.Board.IsEmpty(cmd.To))
            return "The destination position is already occupied.";

        return null;
    }

    // -------------------------------------------------------------------------
    // Attack — target query (pure, no mutation)
    // -------------------------------------------------------------------------

    /// <summary>
    /// A unit attacks from the front row; with Alcance (Range) it may also attack from its own back row
    /// (DEC-ABL-010). Stun and the per-turn attack limit are checked separately.
    /// </summary>
    private bool CanAttackFromPosition(CardInstance card, BoardPosition pos) =>
        pos.IsFrontRow || _abilities.HasRange(card);

    /// <summary>
    /// Whether <paramref name="targetPos"/> is within reach of a unit at <paramref name="fromPos"/>:
    /// same or adjacent column, and not protected by a unit in the front row of the target's column.
    /// Range does not extend lateral reach nor ignore protection (DEC-ABL-010).
    /// </summary>
    private static bool IsReachable(GameState state, BoardPosition fromPos, BoardPosition targetPos)
    {
        if (Math.Abs(fromPos.Column - targetPos.Column) > 1)
            return false;

        return targetPos.IsFrontRow
            || state.Board.IsEmpty(new BoardPosition(targetPos.Player, 1, targetPos.Column));
    }

    /// <summary>
    /// Returns valid attack targets. Integrates Provocar (Taunt) and Alcance (Range) continuous abilities.
    /// Does not mutate state.
    /// </summary>
    public IReadOnlyList<BoardPosition> GetValidTargets(GameState state, BoardPosition attackerPos)
    {
        var card = state.Board.GetAt(attackerPos);
        if (card is null || !CanAttackFromPosition(card, attackerPos))
            return Array.Empty<BoardPosition>();

        var opponent  = attackerPos.Player == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1;
        var targets   = new List<BoardPosition>();

        for (var col = 0; col < 5; col++)
        {
            for (var row = 1; row >= 0; row--)
            {
                var pos = new BoardPosition(opponent, row, col);
                if (!state.Board.IsEmpty(pos) && IsReachable(state, attackerPos, pos))
                    targets.Add(pos);
            }
        }

        // Provocar (Taunt): if any valid target has Taunt, restrict to those targets
        var tauntTargets = targets
            .Where(p => { var c = state.Board.GetAt(p); return c is not null && _abilities.HasTaunt(c); })
            .ToList();
        if (tauntTargets.Count > 0)
            return tauntTargets;

        return targets;
    }

    public bool IsDirectAttackAvailable(GameState state, BoardPosition attackerPos)
    {
        if (!attackerPos.IsFrontRow) return false;

        var opponent = attackerPos.Player == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1;
        var col      = attackerPos.Column;

        bool columnEmpty = state.Board.IsEmpty(new BoardPosition(opponent, 1, col))
                        && state.Board.IsEmpty(new BoardPosition(opponent, 0, col));
        if (!columnEmpty) return false;

        // Provocar blocks direct attack if any opponent unit with Taunt is in range
        for (var c = 0; c < 5; c++)
        {
            if (Math.Abs(attackerPos.Column - c) > 1) continue;
            for (var row = 0; row < 2; row++)
            {
                var candidate = state.Board.GetAt(new BoardPosition(opponent, row, c));
                if (candidate is not null && _abilities.HasTaunt(candidate))
                    return false;
            }
        }

        return true;
    }

    // -------------------------------------------------------------------------
    // Attack — resolution (mutates state)
    // -------------------------------------------------------------------------

    public CommandResult ResolveAttack(GameState state, AttackCommand cmd)
    {
        if (state.Phase != TurnPhase.Action)
            return CommandResult.Fail("Attacks are only allowed during the Action phase.");

        if (cmd.Player != state.CurrentPlayer)
            return CommandResult.Fail("Only the active player can attack.");

        var attacker = state.Board.GetAt(cmd.Attacker);
        if (attacker is null)
            return CommandResult.Fail("No unit at the attacker position.");

        if (attacker.Owner != cmd.Player)
            return CommandResult.Fail("The attacking unit does not belong to the active player.");

        if (!CanAttackFromPosition(attacker, cmd.Attacker))
            return CommandResult.Fail("Only units in the front row (or with Range) can attack.");

        if (!attacker.CanAttack)
            return CommandResult.Fail("This unit has already attacked or cannot attack this turn.");

        if (attacker.IsStunned)
            return CommandResult.Fail("Stunned units cannot attack.");

        var opponent = cmd.Player == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1;

        if (cmd.Target.Player == cmd.Player)
            return CommandResult.Fail("Attack target must belong to the opponent.");

        var defender = state.Board.GetAt(cmd.Target);

        if (defender is null)
        {
            if (!IsDirectAttackAvailable(state, cmd.Attacker))
                return CommandResult.Fail("Direct attack is not available; the opponent's column is not empty.");

            if (cmd.Target.Column != cmd.Attacker.Column || cmd.Target.Player != opponent)
                return CommandResult.Fail("Direct attack must target the opponent's column matching the attacker.");

            return ExecuteDirectAttack(state, cmd, attacker, opponent);
        }

        if (cmd.Target.Player != opponent)
            return CommandResult.Fail("Attack target must belong to the opponent.");

        if (Math.Abs(cmd.Attacker.Column - cmd.Target.Column) > 1)
            return CommandResult.Fail("Target is out of lateral range (max 1 column distance).");

        // Protection applies to every attacker, Range included (DEC-ABL-010)
        if (!IsReachable(state, cmd.Attacker, cmd.Target))
            return CommandResult.Fail("The target is protected by the front row unit in the same column.");

        // Provocar: if a Taunt unit is reachable, must target it
        var validTargets = GetValidTargets(state, cmd.Attacker);
        bool hasTauntTarget = validTargets.Any(p =>
        {
            var c = state.Board.GetAt(p);
            return c is not null && _abilities.HasTaunt(c);
        });
        if (hasTauntTarget && !_abilities.HasTaunt(defender))
            return CommandResult.Fail("A Taunt unit must be attacked first.");

        return ExecuteUnitAttack(state, cmd, attacker, defender, opponent);
    }

    private CommandResult ExecuteDirectAttack(
        GameState state, AttackCommand cmd, CardInstance attacker, PlayerId opponent)
    {
        // OnAttack hook (Fúria Dracônica doesn't apply to direct — no unit target)
        int attackerPower    = attacker.CurrentPower;
        var targetPlayer     = state.GetPlayer(opponent);
        targetPlayer.LifePoints -= attackerPower;
        attacker.CanAttack   = false;

        var events = new List<GameEvent>
        {
            new CardAttackedEvent(cmd.Player, cmd.Attacker, cmd.Target),
            new DamageDealtToPlayerEvent(opponent, attackerPower, targetPlayer.LifePoints)
        };

        EvaluateGameResult(state, events);
        return CommandResult.Ok(events.ToArray());
    }

    private CommandResult ExecuteUnitAttack(
        GameState state, AttackCommand cmd,
        CardInstance attacker, CardInstance defender, PlayerId opponent)
    {
        // OnAttack modifier (Fúria Dracônica)
        int attackBonus   = _abilities.GetAttackModifier(attacker);

        // Retaliation (DEC-ABL-014): the defender must be able to reach the attacker as if attacking it —
        // from the front row, or the back row with Range; same/adjacent column; attacker not protected.
        // Taunt and the per-turn attack limit are ignored; stun prevents retaliation.
        bool canRetaliate = !defender.IsStunned
            && CanAttackFromPosition(defender, cmd.Target)
            && IsReachable(state, cmd.Target, cmd.Attacker);

        // Capture powers before damage
        int attackerPower = attacker.CurrentPower + attackBonus;
        int defenderPower = defender.CurrentPower;

        // Apply damage simultaneously
        defender.AccumulatedDamage += attackerPower;
        if (canRetaliate)
            attacker.AccumulatedDamage += defenderPower;

        // Calculate excess (using captured powers, before BeforeDestroy)
        int defenderExcess = Math.Max(0, attackerPower - defenderPower);
        int attackerExcess = canRetaliate ? Math.Max(0, defenderPower - attackerPower) : 0;

        var events     = new List<GameEvent> { new CardAttackedEvent(cmd.Player, cmd.Attacker, cmd.Target) };
        var attackerPos = cmd.Attacker;
        var defenderPos = cmd.Target;

        // BeforeDestroy — Regenerar / prevention abilities
        bool attackerDestroyed = attacker.CurrentPower <= 0;
        bool defenderDestroyed = defender.CurrentPower <= 0;

        if (defenderDestroyed)
        {
            var (prevented, bdEvents) = _abilities.BeforeDestroy(state, defender, defenderPos);
            events.AddRange(bdEvents);
            if (prevented) defenderDestroyed = false;
        }

        if (attackerDestroyed)
        {
            var (prevented, bdEvents) = _abilities.BeforeDestroy(state, attacker, attackerPos);
            events.AddRange(bdEvents);
            if (prevented) attackerDestroyed = false;
        }

        // Resolve destruction simultaneously
        bool attackerActuallyKilled = defenderDestroyed;  // attacker killed defender
        bool defenderActuallyKilled = attackerDestroyed;  // defender killed attacker (via retaliation)

        if (defenderDestroyed)
        {
            state.Board.Remove(defenderPos);
            state.GetPlayer(opponent).Graveyard.Add(defender);
            events.Add(new CardDestroyedEvent(defender.InstanceId, defenderPos));
        }

        if (attackerDestroyed)
        {
            state.Board.Remove(attackerPos);
            state.GetPlayer(cmd.Player).Graveyard.Add(attacker);
            events.Add(new CardDestroyedEvent(attacker.InstanceId, attackerPos));
        }

        // Excess damage to players
        if (defenderExcess > 0)
        {
            state.GetPlayer(opponent).LifePoints -= defenderExcess;
            events.Add(new DamageDealtToPlayerEvent(opponent, defenderExcess, state.GetPlayer(opponent).LifePoints));
        }

        if (attackerExcess > 0)
        {
            state.GetPlayer(cmd.Player).LifePoints -= attackerExcess;
            events.Add(new DamageDealtToPlayerEvent(cmd.Player, attackerExcess, state.GetPlayer(cmd.Player).LifePoints));
        }

        // Consume attack action
        if (!attackerDestroyed)
            attacker.CanAttack = false;

        // Post-combat trigger queue — ordered by DEC-ABL-006/007
        // Priority: OnDestroyed → OnKill → AfterCombat; attacker before defender within category
        var triggers = BuildTriggerQueue(
            state, cmd,
            attacker, attackerPos, attackerDestroyed,
            defender, defenderPos, defenderDestroyed,
            attackerActuallyKilled, defenderActuallyKilled,
            canRetaliate);

        foreach (var (triggerEvents, _) in triggers)
            events.AddRange(triggerEvents);

        EvaluateGameResult(state, events);

        return CommandResult.Ok(events.ToArray());
    }

    private List<(IReadOnlyList<GameEvent> Events, bool CreatedChoice)> BuildTriggerQueue(
        GameState state, AttackCommand cmd,
        CardInstance attacker, BoardPosition attackerPos, bool attackerDestroyed,
        CardInstance defender, BoardPosition defenderPos, bool defenderDestroyed,
        bool attackerKilledDefender, bool defenderKilledAttacker,
        bool canRetaliate)
    {
        var queue = new List<(IReadOnlyList<GameEvent>, bool)>();

        // 1. OnDestroyed — attacker first if both destroyed
        if (attackerDestroyed)
        {
            var evts = _abilities.OnDestroyed(state, attacker, attackerPos);
            if (evts.Count > 0) queue.Add((evts, state.PendingChoice is not null));
        }
        if (defenderDestroyed)
        {
            var evts = _abilities.OnDestroyed(state, defender, defenderPos);
            if (evts.Count > 0) queue.Add((evts, state.PendingChoice is not null));
        }

        // 2. OnKill — attacker killed defender? defender killed attacker (via retaliation)?
        if (attackerKilledDefender)  // attacker caused defender destruction
        {
            var evts = _abilities.OnKill(state, attacker, attackerPos, defender, defenderPos);
            if (evts.Count > 0) queue.Add((evts, state.PendingChoice is not null));
        }
        if (defenderKilledAttacker && canRetaliate)  // defender caused attacker destruction
        {
            var evts = _abilities.OnKill(state, defender, defenderPos, attacker, attackerPos);
            if (evts.Count > 0) queue.Add((evts, state.PendingChoice is not null));
        }

        // 3. AfterCombat — attacker first
        if (!attackerDestroyed)
        {
            var evts = _abilities.AfterCombat(state, attacker, attackerPos,
                survived: true, wasAttacker: true,
                defender, defenderPos);
            if (evts.Count > 0) queue.Add((evts, false));
        }
        if (!defenderDestroyed)
        {
            var evts = _abilities.AfterCombat(state, defender, defenderPos,
                survived: true, wasAttacker: false,
                attacker, attackerPos);
            if (evts.Count > 0) queue.Add((evts, false));
        }

        return queue;
    }

    // -------------------------------------------------------------------------
    // Game result
    // -------------------------------------------------------------------------

    private static void EvaluateGameResult(GameState state, List<GameEvent> events)
    {
        if (state.Result != GameResult.Ongoing) return;

        var p1Hp = state.GetPlayer(PlayerId.Player1).LifePoints;
        var p2Hp = state.GetPlayer(PlayerId.Player2).LifePoints;

        if (p1Hp <= 0 && p2Hp <= 0)
        {
            state.Result = GameResult.Draw;
            events.Add(new GameEndedEvent(GameResult.Draw));
        }
        else if (p1Hp <= 0)
        {
            state.Result = GameResult.Player2Wins;
            events.Add(new GameEndedEvent(GameResult.Player2Wins));
        }
        else if (p2Hp <= 0)
        {
            state.Result = GameResult.Player1Wins;
            events.Add(new GameEndedEvent(GameResult.Player1Wins));
        }
    }
}
