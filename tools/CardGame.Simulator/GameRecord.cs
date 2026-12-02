namespace CardGame.Simulator;

public sealed class GameRecord
{
    public string RunId            { get; init; } = "";
    public string GameVersion      { get; init; } = "";
    public string CatalogVersion   { get; init; } = "";
    public string GitCommit        { get; init; } = "";
    public int    Seed             { get; init; }
    public int    CombinationIndex { get; init; }
    public int    GameIndex        { get; init; }
    public string PolicyP1         { get; init; } = "";
    public string PolicyP2         { get; init; } = "";
    public string FirstPlayer      { get; init; } = "";
    public string FactionP1        { get; init; } = "Order";
    public string FactionP2        { get; init; } = "Destruction";
    public string Result           { get; init; } = "";
    public string EndCondition     { get; init; } = "";
    public int    Turns            { get; init; }
    public int    FusionsP1        { get; init; }
    public int    FusionsP2        { get; init; }
    public int    AbilitiesTriggered { get; init; }
    public string? Error           { get; init; }
}
