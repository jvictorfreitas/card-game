using CardGame.Core.Commands;
using CardGame.Core.Domain;
using CardGame.Core.Events;
using CardGame.Core.Infrastructure;

namespace CardGame.Core.Services;

public sealed class TurnEngine
{
    private readonly FusionResolver  _fusionResolver;
    private readonly CombatResolver  _combatResolver;
    private readonly AbilityResolver _abilityResolver;

    public TurnEngine(IRng? rng = null)
    {
        var effectiveRng = rng ?? new Infrastructure.SeededRng(0);
        _fusionResolver  = new FusionResolver();
        _combatResolver  = new CombatResolver(_abilityResolver = new AbilityResolver(effectiveRng));
    }

    public CommandResult Execute(GameState state, GameCommand command)
    {
        if (state.Result != GameResult.Ongoing)
            return CommandResult.Fail("The game has ended and no further commands are accepted.");

        return command switch
        {
            SummonCommand summon           => ExecuteSummon(state, summon),
            EndPhaseCommand endPhase       => ExecuteEndPhase(state, endPhase),
            FuseCommand fuse               => ExecuteFuse(state, fuse),
            MoveCommand move               => ExecuteMove(state, move),
            AttackCommand attack           => ExecuteAttack(state, attack),
            SelectTargetCommand selectTarget => ExecuteSelectTarget(state, selectTarget),
            SurrenderCommand surrender     => ExecuteSurrender(state, surrender),
            _                              => CommandResult.Fail($"Unknown command: {command.GetType().Name}.")
        };
    }

    // ── Gameplay commands block while PendingChoice is active ─────────────────

    private static bool HasPendingChoiceBlocking(GameState state, GameCommand cmd)
    {
        if (state.PendingChoice is null) return false;
        // SelectTargetCommand is the only allowed command during a pending choice
        return cmd is not SelectTargetCommand;
    }

    private CommandResult ExecuteMove(GameState state, MoveCommand cmd)
    {
        if (HasPendingChoiceBlocking(state, cmd))
            return CommandResult.Fail("A pending target selection must be resolved first.");
        return _combatResolver.ResolveMove(state, cmd);
    }

    private CommandResult ExecuteAttack(GameState state, AttackCommand cmd)
    {
        if (HasPendingChoiceBlocking(state, cmd))
            return CommandResult.Fail("A pending target selection must be resolved first.");
        return _combatResolver.ResolveAttack(state, cmd);
    }

    private CommandResult ExecuteSelectTarget(GameState state, SelectTargetCommand cmd)
    {
        if (state.PendingChoice is null)
            return CommandResult.Fail("There is no pending target selection.");
        var (events, valid) = _abilityResolver.ResolveSelection(state, cmd);
        if (!valid)
            return CommandResult.Fail("Invalid target selection.");
        return CommandResult.Ok(events.ToArray());
    }

    // ── Surrender (DEC-GAM-001) ───────────────────────────────────────────────

    /// <summary>
    /// The active player gives up and the opponent wins. Not a gameplay action: allowed while a
    /// target choice is pending, which is discarded together with the queued ones.
    /// </summary>
    private static CommandResult ExecuteSurrender(GameState state, SurrenderCommand cmd)
    {
        if (cmd.Player != state.CurrentPlayer)
            return CommandResult.Fail("Only the active player can surrender.");

        state.PendingChoice = null;
        state.TakeQueuedChoices();

        state.Result = cmd.Player == PlayerId.Player1 ? GameResult.Player2Wins : GameResult.Player1Wins;
        return CommandResult.Ok(new PlayerSurrenderedEvent(cmd.Player), new GameEndedEvent(state.Result));
    }

    // ── Summon ────────────────────────────────────────────────────────────────

    private CommandResult ExecuteSummon(GameState state, SummonCommand cmd)
    {
        if (HasPendingChoiceBlocking(state, cmd))
            return CommandResult.Fail("A pending target selection must be resolved first.");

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

        // Execute atomically
        player.Hand.Remove(instance);
        state.Board.TryPlace(cmd.Target, instance);
        instance.CanMove = true;
        instance.CanAttack = false;
        player.SummonOrFuseActionAvailable = false;

        var events = new List<GameEvent> { new CardSummonedEvent(cmd.Player, instance.InstanceId, cmd.Target) };

        // OnEnter trigger
        var enterEvents = _abilityResolver.OnEnter(state, instance, cmd.Target);
        events.AddRange(enterEvents);

        return CommandResult.Ok(events.ToArray());
    }

    // ── Fuse ──────────────────────────────────────────────────────────────────

    private CommandResult ExecuteFuse(GameState state, FuseCommand cmd)
    {
        if (HasPendingChoiceBlocking(state, cmd))
            return CommandResult.Fail("A pending target selection must be resolved first.");

        var validation = _fusionResolver.Validate(state, cmd);
        if (!validation.IsValid)
            return CommandResult.Fail(validation.Error!);

        var player  = state.GetPlayer(cmd.Player);
        var mat1    = validation.Material1!;
        var mat2    = validation.Material2!;
        var resDef  = validation.ResultDefinition!;
        var resPos  = validation.ResultPosition!.Value;

        // Remove materials → FusionZone (DEC-ABL-005: not destruction)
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

        state.Board.TryPlace(resPos, result);
        player.SummonOrFuseActionAvailable = false;

        var events = new List<GameEvent>
        {
            new CardFusedEvent(cmd.Player, mat1.InstanceId, mat2.InstanceId, result.InstanceId, resPos)
        };

        // OnEnter trigger for resulting unit (DEC-ABL-005: materials not destroyed, no trigger for them)
        var enterEvents = _abilityResolver.OnEnter(state, result, resPos);
        events.AddRange(enterEvents);

        return CommandResult.Ok(events.ToArray());
    }

    // ── EndPhase ──────────────────────────────────────────────────────────────

    private static CommandResult ExecuteEndPhase(GameState state, EndPhaseCommand cmd)
    {
        if (state.PendingChoice is not null)
            return CommandResult.Fail("A pending target selection must be resolved first.");

        if (cmd.Player != state.CurrentPlayer)
            return CommandResult.Fail("Only the active player can end the turn.");

        if (state.Phase != TurnPhase.Action)
            return CommandResult.Fail("EndPhase is only allowed during the Action phase.");

        var events = new List<GameEvent> { new TurnEndedEvent(cmd.Player) };
        state.Phase = TurnPhase.Final;

        var nextPlayer = cmd.Player == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1;
        state.CurrentPlayer = nextPlayer;
        state.TurnNumber++;

        // Clear expired stuns for all board units (DEC-ABL-009: stun expiry)
        foreach (var player in new[] { PlayerId.Player1, PlayerId.Player2 })
        foreach (var (_, card) in state.Board.GetPlayerCards(player))
        {
            if (card.IsStunned && card.StunExpiresTurnNumber > 0 && card.StunExpiresTurnNumber <= state.TurnNumber)
            {
                card.IsStunned = false;
                card.StunExpiresTurnNumber = 0;
                events.Add(new StunExpiredEvent(card.InstanceId));
            }
        }

        // Restore next player's units
        var nextState = state.GetPlayer(nextPlayer);
        nextState.SummonOrFuseActionAvailable = true;

        foreach (var (_, card) in state.Board.GetPlayerCards(nextPlayer))
        {
            if (!card.IsStunned)
            {
                card.CanMove = true;
                card.CanAttack = true;
            }
        }

        // Draw to 5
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

        state.Phase = TurnPhase.Action;
        events.Add(new TurnStartedEvent(nextPlayer, state.TurnNumber));

        return CommandResult.Ok(events.ToArray());
    }
}
