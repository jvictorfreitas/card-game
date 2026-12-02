namespace CardGame.Simulator;

public sealed class SimulationConfig
{
    public int GamesPerCombination { get; init; } = 40;
    public int SeedStart           { get; init; } = 42;
    public int MaxTurns            { get; init; } = 200;
    public string OutputDir        { get; init; } = "results";
    public string GameVersion      { get; init; } = "v0.1.0-alpha";
    public string CatalogVersion   { get; init; } = "1.0.0";
    public string GitCommit        { get; init; } = "unknown";
}
