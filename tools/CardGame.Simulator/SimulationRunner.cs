namespace CardGame.Simulator;

/// <summary>
/// Orchestrates the full 25-combination × 40-game run (1 000 games total).
/// Implements initiative bias control: games 0–19 → P1 goes first; 20–39 → P2 goes first.
/// </summary>
public sealed class SimulationRunner
{
    private readonly SimulationConfig _config;
    private readonly CardCatalog _catalog;
    private readonly string _runId;

    public SimulationRunner(SimulationConfig config, CardCatalog catalog, string runId)
    {
        _config  = config;
        _catalog = catalog;
        _runId   = runId;
    }

    public IReadOnlyList<GameRecord> Run(IProgress<(int done, int total)>? progress = null)
    {
        var combos     = PolicyFactory.AllCombinations();
        var simulator  = new GameSimulator(_catalog, _config);
        var records    = new List<GameRecord>();
        int total      = combos.Count * _config.GamesPerCombination;
        int done       = 0;

        for (var ci = 0; ci < combos.Count; ci++)
        {
            var (p1Name, p2Name) = combos[ci];

            for (var gi = 0; gi < _config.GamesPerCombination; gi++)
            {
                int seed = _config.SeedStart + ci * 1000 + gi;

                // Bias control: first half → P1 starts; second half → P2 starts (DEC-PT-001)
                var desiredFirst = gi < _config.GamesPerCombination / 2
                    ? PlayerId.Player1
                    : PlayerId.Player2;

                var record = simulator.Run(_runId, ci, gi, seed, p1Name, p2Name, desiredFirst);
                records.Add(record);

                done++;
                progress?.Report((done, total));
            }
        }

        return records;
    }
}
