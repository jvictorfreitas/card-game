using CardGame.Core.Commands;
using CardGame.Core.Domain;
using CardGame.Core.Events;

namespace CardGame.Core.Services;

public sealed class TurnEngine
{
    private readonly FusionResolver  _fusionResolver  = new();
    private readonly CombatResolver  _combatResolver  = new();

    public CommandResult Execute(GameState state, GameCommand command)
    {
        if (state.Result != GameResult.Ongoing)
            return CommandResult.Fail("The game has ended and no further commands are accepted.");

        return command switch
        {
            SummonCommand summon     => ExecuteSummon(state, summon),
            EndPhaseCommand endPhase => ExecuteEndPhase(state, endPhase),
            FuseCommand fuse         => ExecuteFuse(state, fuse),
            MoveCommand move         => _combatResolver.ResolveMove(state, move),
            AttackCommand attack     => _combatResolver.ResolveAttack(state, attack),
            _                        => CommandResult.Fail($"Unknown command: {command.GetType().Name}.")
        };
    }

    private static CommandResult ExecuteSummon(GameState state, SummonCommand cmd)
    {
        if (cmd.Player != state.CurrentPlayer)
            return CommandResult.Fail("Only the active player can summon.");

        if (state.Phase != TurnPhase.Action)
            return CommandResult.Fail("Summoning is only allowed during the Action phase.");

        var player = state.GetPlayer(cmd.Player);

        if (!player.SummonOrFuseActionAvailable)
            return CommandResult.Fail("The summon/fuse action has already been used this turn.");

        var instance = player.Hand.Find(c => c.InstanceId == cmd.InstanceId);
        if (instance is null)
            return CommandResult.Fail("The specified card is not in the player's hand.");

        if (instance.Definition.Level == CardLevel.Legendary)
            return CommandResult.Fail("Legendary cards cannot be summoned directly.");

        if (cmd.Target.Player != cmd.Player)
            return CommandResult.Fail("The target position does not belong to the active player.");

        if (!cmd.Target.IsBackRow)
            return CommandResult.Fail("Units must be summoned to the back row (row 0).");

        if (!state.Board.IsEmpty(cmd.Target))
            return CommandResult.Fail("The target position is already occupied.");

        // All validations passed — execute atomically
        player.Hand.Remove(instance);
        state.Board.TryPlace(cmd.Target, instance);
        instance.CanMove = true;
        instance.CanAttack = false;
        player.SummonOrFuseActionAvailable = false;

        return CommandResult.Ok(new CardSummonedEvent(cmd.Player, instance.InstanceId, cmd.Target));
    }

    private CommandResult ExecuteFuse(GameState state, FuseCommand cmd)
    {
        var validation = _fusionResolver.Validate(state, cmd);
        if (!validation.IsValid)
            return CommandResult.Fail(validation.Error!);

        var player  = state.GetPlayer(cmd.Player);
        var mat1    = validation.Material1!;
        var mat2    = validation.Material2!;
        var resDef  = validation.ResultDefinition!;
        var resPos  = validation.ResultPosition!.Value;

        // Remove materials from their zones → FusionZone (DEC-FUS-004)
        if (cmd.Material1.BoardPosition.HasValue)
            state.Board.Remove(cmd.Material1.BoardPosition.Value);
        else
            player.Hand.Remove(mat1);

        if (cmd.Material2.BoardPosition.HasValue)
            state.Board.Remove(cmd.Material2.BoardPosition.Value);
        else
            player.Hand.Remove(mat2);

        player.FusionZone.Add(mat1);
        player.FusionZone.Add(mat2);

        // Create new instance — no inherited state (DEC-FUS-004, DEC-FUS-005)
        var result = CardInstance.Create(resDef, cmd.Player);
        result.CanMove   = !validation.AnyMaterialFromBoard;
        result.CanAttack = false;
        // HasUsedRegenerate defaults to false → Regenerate starts available (DEC-FUS-005)

        state.Board.TryPlace(resPos, result);
        player.SummonOrFuseActionAvailable = false;

        // OnEnter hook point for Etapa 05
        return CommandResult.Ok(new CardFusedEvent(
            cmd.Player,
            mat1.InstanceId,
            mat2.InstanceId,
            result.InstanceId,
            resPos));
    }

    private static CommandResult ExecuteEndPhase(GameState state, EndPhaseCommand cmd)
    {
        if (cmd.Player != state.CurrentPlayer)
            return CommandResult.Fail("Only the active player can end the turn.");

        if (state.Phase != TurnPhase.Action)
            return CommandResult.Fail("EndPhase is only allowed during the Action phase.");

        var events = new List<GameEvent> { new TurnEndedEvent(cmd.Player) };
        state.Phase = TurnPhase.Final;

        // Advance to next player
        var nextPlayer = cmd.Player == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1;
        state.CurrentPlayer = nextPlayer;
        state.TurnNumber++;

        // Initial phase for next player
        var nextState = state.GetPlayer(nextPlayer);
        nextState.SummonOrFuseActionAvailable = true;

        // Restore board units for next player (stunned units keep their state)
        foreach (var (_, card) in state.Board.GetPlayerCards(nextPlayer))
        {
            if (!card.IsStunned)
            {
                card.CanMove = true;
                card.CanAttack = true;
            }
        }

        // Draw to 5 — game ends immediately on attempt to draw from empty deck
        while (nextState.Hand.Count < 5)
        {
            if (nextState.Deck.Count == 0)
            {
                state.Result = nextPlayer == PlayerId.Player1
                    ? GameResult.Player2Wins
                    : GameResult.Player1Wins;
                events.Add(new GameEndedEvent(state.Result));
                return CommandResult.Ok(events.ToArray());
            }

            var card = nextState.Deck[^1];
            nextState.Deck.RemoveAt(nextState.Deck.Count - 1);
            nextState.Hand.Add(card);
            events.Add(new CardDrawnEvent(nextPlayer, card.InstanceId));
        }

        // Transition to action phase
        state.Phase = TurnPhase.Action;
        events.Add(new TurnStartedEvent(nextPlayer, state.TurnNumber));

        return CommandResult.Ok(events.ToArray());
    }
}
