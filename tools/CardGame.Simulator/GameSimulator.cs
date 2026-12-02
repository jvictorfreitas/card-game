namespace CardGame.Simulator;

/// <summary>
/// Runs a single game between two policies with a fixed seed.
/// </summary>
public sealed class GameSimulator
{
    private readonly CardCatalog _catalog;
    private readonly SimulationConfig _config;

    public GameSimulator(CardCatalog catalog, SimulationConfig config)
    {
        _catalog = catalog;
        _config  = config;
    }

    public GameRecord Run(
        string runId,
        int combinationIndex,
        int gameIndex,
        int seed,
        string policyP1Name,
        string policyP2Name,
        PlayerId desiredFirstPlayer)
    {
        try
        {
            return RunInternal(runId, combinationIndex, gameIndex, seed,
                policyP1Name, policyP2Name, desiredFirstPlayer);
        }
        catch (Exception ex)
        {
            return new GameRecord
            {
                RunId            = runId,
                GameVersion      = _config.GameVersion,
                CatalogVersion   = _config.CatalogVersion,
                GitCommit        = _config.GitCommit,
                Seed             = seed,
                CombinationIndex = combinationIndex,
                GameIndex        = gameIndex,
                PolicyP1         = policyP1Name,
                PolicyP2         = policyP2Name,
                FirstPlayer      = "unknown",
                Result           = "error",
                EndCondition     = "error",
                Error            = ex.Message
            };
        }
    }

    private GameRecord RunInternal(
        string runId,
        int combinationIndex,
        int gameIndex,
        int seed,
        string policyP1Name,
        string policyP2Name,
        PlayerId desiredFirstPlayer)
    {
        var rng    = new SeededRng(seed);
        var engine = new TurnEngine(rng);
        var init   = new GameInitializer();
        var (state, _) = init.Initialize(_catalog, rng);

        // Bias control: override first player if necessary (DEC-PT-001)
        if (state.CurrentPlayer != desiredFirstPlayer)
        {
            state.GetPlayer(state.CurrentPlayer).SummonOrFuseActionAvailable = false;
            state.CurrentPlayer = desiredFirstPlayer;
            state.GetPlayer(desiredFirstPlayer).SummonOrFuseActionAvailable = true;
        }

        var actualFirstPlayer = state.CurrentPlayer;
        var p1Policy = PolicyFactory.Create(policyP1Name);
        var p2Policy = PolicyFactory.Create(policyP2Name);

        int turnCount          = 0;
        int fusionsP1          = 0;
        int fusionsP2          = 0;
        int abilitiesTriggered = 0;
        int consecutiveFails   = 0;

        while (state.Result == GameResult.Ongoing && turnCount < _config.MaxTurns)
        {
            CommandResult result;

            if (state.PendingChoice is not null)
            {
                var choicePlayer = state.PendingChoice.ActivePlayer;
                var policy = choicePlayer == PlayerId.Player1 ? p1Policy : p2Policy;
                var cmd = policy.SelectCommand(state, choicePlayer, rng);
                result = engine.Execute(state, cmd);

                // Fallback: force first available targets
                if (!result.IsSuccess)
                    result = engine.Execute(state, ActionHelper.ResolveChoiceRandom(state, choicePlayer, rng));
            }
            else
            {
                var player = state.CurrentPlayer;
                var policy = player == PlayerId.Player1 ? p1Policy : p2Policy;
                var cmd    = policy.SelectCommand(state, player, rng);
                result     = engine.Execute(state, cmd);

                if (!result.IsSuccess)
                {
                    consecutiveFails++;
                    if (consecutiveFails >= 10)
                        break; // avoid infinite loop
                    result = engine.Execute(state, new EndPhaseCommand(player));
                }
                else
                {
                    consecutiveFails = 0;
                }
            }

            if (result.IsSuccess)
                CountEvents(result.Events, ref turnCount, ref fusionsP1, ref fusionsP2, ref abilitiesTriggered);
        }

        string gameResult, endCondition;

        if (state.Result == GameResult.Ongoing)
        {
            gameResult   = "interrupted";
            endCondition = "max_turns";
        }
        else if (state.Result == GameResult.Draw)
        {
            gameResult   = "draw";
            endCondition = "empate_simultâneo";
        }
        else
        {
            gameResult = state.Result == GameResult.Player1Wins ? "p1_wins" : "p2_wins";

            bool anyZeroHp = state.Player1.LifePoints <= 0 || state.Player2.LifePoints <= 0;
            endCondition = anyZeroHp ? "vida_zero" : "deck_vazio";
        }

        return new GameRecord
        {
            RunId              = runId,
            GameVersion        = _config.GameVersion,
            CatalogVersion     = _config.CatalogVersion,
            GitCommit          = _config.GitCommit,
            Seed               = seed,
            CombinationIndex   = combinationIndex,
            GameIndex          = gameIndex,
            PolicyP1           = policyP1Name,
            PolicyP2           = policyP2Name,
            FirstPlayer        = actualFirstPlayer == PlayerId.Player1 ? "p1" : "p2",
            FactionP1          = "Order",
            FactionP2          = "Destruction",
            Result             = gameResult,
            EndCondition       = endCondition,
            Turns              = turnCount,
            FusionsP1          = fusionsP1,
            FusionsP2          = fusionsP2,
            AbilitiesTriggered = abilitiesTriggered,
        };
    }

    private static void CountEvents(
        IReadOnlyList<GameEvent> events,
        ref int turnCount,
        ref int fusionsP1,
        ref int fusionsP2,
        ref int abilitiesTriggered)
    {
        foreach (var e in events)
        {
            switch (e)
            {
                case TurnStartedEvent:
                    turnCount++;
                    break;
                case CardFusedEvent fused:
                    if (fused.Player == PlayerId.Player1) fusionsP1++;
                    else fusionsP2++;
                    break;
                case AbilityTriggeredEvent:
                    abilitiesTriggered++;
                    break;
            }
        }
    }
}
