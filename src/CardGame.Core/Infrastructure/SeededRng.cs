namespace CardGame.Core.Infrastructure;

/// <summary>
/// RNG determinístico com seed injetável. Nenhum relógio global.
/// </summary>
public sealed class SeededRng : IRng
{
    private readonly Random _random;

    public SeededRng(int seed) => _random = new Random(seed);

    public int Next(int minInclusive, int maxExclusive) =>
        _random.Next(minInclusive, maxExclusive);

    /// <summary>Fisher-Yates shuffle.</summary>
    public void Shuffle<T>(IList<T> list)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = _random.Next(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
