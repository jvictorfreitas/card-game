using CardGame.Core.Commands;
using CardGame.Core.Domain;
using CardGame.Core.Events;

namespace CardGame.Core.Services;

public sealed class CombatResolver
{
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
    /// Returns all valid attack targets for an attacker at <paramref name="attackerPos"/>.
    /// An empty list means no unit targets are available; check <see cref="IsDirectAttackAvailable"/>
    /// separately for direct attacks.
    /// Does not mutate state.
    /// </summary>
    public IReadOnlyList<BoardPosition> GetValidTargets(GameState state, BoardPosition attackerPos)
    {
        var card = state.Board.GetAt(attackerPos);
        if (card is null || !attackerPos.IsFrontRow)
            return Array.Empty<BoardPosition>();

        var opponent = attackerPos.Player == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1;
        var targets = new List<BoardPosition>();

        for (var col = 0; col < 5; col++)
        {
            if (Math.Abs(attackerPos.Column - col) > 1)
                continue;

            var frontPos = new BoardPosition(opponent, 1, col);
            var backPos  = new BoardPosition(opponent, 0, col);

            if (!state.Board.IsEmpty(frontPos))
                targets.Add(frontPos);
            else if (!state.Board.IsEmpty(backPos))
                targets.Add(backPos); // back row exposed when front is empty
        }

        return targets;
    }

    /// <summary>
    /// Returns true when both positions in the attacker's column on the opponent's side are empty,
    /// allowing a direct attack against the opponent player.
    /// </summary>
    public bool IsDirectAttackAvailable(GameState state, BoardPosition attackerPos)
    {
        if (!attackerPos.IsFrontRow)
            return false;

        var opponent = attackerPos.Player == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1;
        var col = attackerPos.Column;

        return state.Board.IsEmpty(new BoardPosition(opponent, 1, col))
            && state.Board.IsEmpty(new BoardPosition(opponent, 0, col));
    }

    // -------------------------------------------------------------------------
    // Attack — resolution (mutates state)
    // -------------------------------------------------------------------------

    public CommandResult ResolveAttack(GameState state, AttackCommand cmd)
    {
        // --- Basic validations ---
        if (state.Phase != TurnPhase.Action)
            return CommandResult.Fail("Attacks are only allowed during the Action phase.");

        if (cmd.Player != state.CurrentPlayer)
            return CommandResult.Fail("Only the active player can attack.");

        var attacker = state.Board.GetAt(cmd.Attacker);
        if (attacker is null)
            return CommandResult.Fail("No unit at the attacker position.");

        if (attacker.Owner != cmd.Player)
            return CommandResult.Fail("The attacking unit does not belong to the active player.");

        if (!attacker.IsFrontRow(cmd.Attacker))
            return CommandResult.Fail("Only units in the front row can attack.");

        if (!attacker.CanAttack)
            return CommandResult.Fail("This unit has already attacked or cannot attack this turn.");

        if (attacker.IsStunned)
            return CommandResult.Fail("Stunned units cannot attack.");

        var opponent = cmd.Player == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1;

        // --- Direct attack ---
        if (cmd.Target.Player == cmd.Player)
            return CommandResult.Fail("Attack target must belong to the opponent.");

        // Check if target is the opponent player (direct attack sentinel: Row=-1 not applicable)
        // We distinguish direct attack by checking if target position has no unit.
        var defender = state.Board.GetAt(cmd.Target);

        if (defender is null)
        {
            // Direct attack: both column positions of attacker's column must be empty
            if (!IsDirectAttackAvailable(state, cmd.Attacker))
                return CommandResult.Fail("Direct attack is not available; the opponent's column is not empty.");

            // Target column must match attacker column (direct attack is in own column only)
            if (cmd.Target.Column != cmd.Attacker.Column || cmd.Target.Player != opponent)
                return CommandResult.Fail("Direct attack must target the opponent's column matching the attacker.");

            return ExecuteDirectAttack(state, cmd, attacker, opponent);
        }

        // --- Unit attack ---
        if (cmd.Target.Player != opponent)
            return CommandResult.Fail("Attack target must belong to the opponent.");

        if (Math.Abs(cmd.Attacker.Column - cmd.Target.Column) > 1)
            return CommandResult.Fail("Target is out of lateral range (max 1 column distance).");

        // Back row protection: if target is back row and opponent has a unit in front row of same column
        if (cmd.Target.IsBackRow)
        {
            var protectorPos = new BoardPosition(opponent, 1, cmd.Target.Column);
            if (!state.Board.IsEmpty(protectorPos))
                return CommandResult.Fail("The target is protected by the front row unit in the same column.");
        }

        return ExecuteUnitAttack(state, cmd, attacker, defender, opponent);
    }

    private CommandResult ExecuteDirectAttack(
        GameState state, AttackCommand cmd, CardInstance attacker, PlayerId opponent)
    {
        var attackerPower = attacker.CurrentPower;
        var targetPlayer  = state.GetPlayer(opponent);

        // No retaliation for direct attacks
        // Hook point: OnAttack (Etapa 05)

        targetPlayer.LifePoints -= attackerPower;

        attacker.CanAttack = false;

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
        // Hook point: OnAttack (Etapa 05)

        // Step 1 — Determine retaliation eligibility
        var canRetaliate = !defender.IsStunned
            && Math.Abs(cmd.Attacker.Column - cmd.Target.Column) <= 1;

        // Step 2 — Capture powers before damage
        var attackerPower  = attacker.CurrentPower;
        var defenderPower  = defender.CurrentPower;

        // Step 3 — Apply damage simultaneously
        defender.AccumulatedDamage += attackerPower;
        if (canRetaliate)
            attacker.AccumulatedDamage += defenderPower;

        // Step 4 — Calculate excess damage (using captured powers)
        var defenderExcess = Math.Max(0, attackerPower  - defenderPower);
        var attackerExcess = canRetaliate ? Math.Max(0, defenderPower - attackerPower) : 0;

        // Step 5 — Resolve destruction (hook: BeforeDestroy for Regenerate in Etapa 05)
        var events = new List<GameEvent>
        {
            new CardAttackedEvent(cmd.Player, cmd.Attacker, cmd.Target)
        };

        var attackerPos   = cmd.Attacker;
        var defenderPos   = cmd.Target;
        var attackerOwner = cmd.Player;

        bool attackerDestroyed = attacker.CurrentPower <= 0;
        bool defenderDestroyed = defender.CurrentPower <= 0;

        // Step 6 — Send destroyed units to graveyard simultaneously
        if (defenderDestroyed)
        {
            state.Board.Remove(defenderPos);
            state.GetPlayer(opponent).Graveyard.Add(defender);
            events.Add(new CardDestroyedEvent(defender.InstanceId, defenderPos));
        }

        if (attackerDestroyed)
        {
            state.Board.Remove(attackerPos);
            state.GetPlayer(attackerOwner).Graveyard.Add(attacker);
            events.Add(new CardDestroyedEvent(attacker.InstanceId, attackerPos));
        }

        // Step 7 — Apply excess damage to players
        if (defenderExcess > 0)
        {
            var targetPlayer = state.GetPlayer(opponent);
            targetPlayer.LifePoints -= defenderExcess;
            events.Add(new DamageDealtToPlayerEvent(opponent, defenderExcess, targetPlayer.LifePoints));
        }

        if (attackerExcess > 0)
        {
            var attackerPlayer = state.GetPlayer(attackerOwner);
            attackerPlayer.LifePoints -= attackerExcess;
            events.Add(new DamageDealtToPlayerEvent(attackerOwner, attackerExcess, attackerPlayer.LifePoints));
        }

        // Step 8 — Hook point: OnKill / AfterCombat (Etapa 05)

        // Step 9 — Consume attack action
        if (!attackerDestroyed)
            attacker.CanAttack = false;

        // Step 10 — Evaluate game result
        EvaluateGameResult(state, events);

        return CommandResult.Ok(events.ToArray());
    }

    // -------------------------------------------------------------------------
    // Game result evaluation (reused by both attack paths)
    // -------------------------------------------------------------------------

    private static void EvaluateGameResult(GameState state, List<GameEvent> events)
    {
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

// Small extension to avoid passing BoardPosition separately everywhere
file static class CardInstanceExtensions
{
    public static bool IsFrontRow(this CardInstance _, BoardPosition pos) => pos.IsFrontRow;
}
