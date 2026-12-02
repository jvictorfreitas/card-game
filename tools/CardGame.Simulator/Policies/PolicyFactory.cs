namespace CardGame.Simulator.Policies;

public static class PolicyFactory
{
    public static readonly string[] AllNames =
        ["Random", "Aggressive", "FusionFocused", "Defensive", "Balanced"];

    public static IPolicy Create(string name) => name switch
    {
        "Random"       => new RandomPolicy(),
        "Aggressive"   => new AggressivePolicy(),
        "FusionFocused"=> new FusionFocusedPolicy(),
        "Defensive"    => new DefensivePolicy(),
        "Balanced"     => new BalancedPolicy(),
        _              => throw new ArgumentException($"Unknown policy: {name}")
    };

    /// <summary>All 25 ordered (p1, p2) combinations.</summary>
    public static IReadOnlyList<(string P1, string P2)> AllCombinations()
    {
        var combos = new List<(string, string)>(25);
        foreach (var p1 in AllNames)
        foreach (var p2 in AllNames)
            combos.Add((p1, p2));
        return combos;
    }
}
