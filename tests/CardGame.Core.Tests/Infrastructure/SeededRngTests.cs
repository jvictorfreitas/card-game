using CardGame.Core.Infrastructure;
using Xunit;

namespace CardGame.Core.Tests.Infrastructure;

public class SeededRngTests
{
    [Fact]
    public void SameSeed_ProducesSameSequence()
    {
        var rng1 = new SeededRng(42);
        var rng2 = new SeededRng(42);

        for (var i = 0; i < 20; i++)
            Assert.Equal(rng1.Next(0, 1000), rng2.Next(0, 1000));
    }

    [Fact]
    public void DifferentSeeds_ProduceDifferentSequences()
    {
        var rng1 = new SeededRng(1);
        var rng2 = new SeededRng(2);

        var seq1 = Enumerable.Range(0, 20).Select(_ => rng1.Next(0, 10000)).ToList();
        var seq2 = Enumerable.Range(0, 20).Select(_ => rng2.Next(0, 10000)).ToList();

        Assert.False(seq1.SequenceEqual(seq2));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(0, 10)]
    [InlineData(5, 100)]
    [InlineData(0, 40)]
    public void Next_AlwaysReturnsValueInRange(int min, int max)
    {
        var rng = new SeededRng(0);
        for (var i = 0; i < 100; i++)
        {
            var value = rng.Next(min, max);
            Assert.InRange(value, min, max - 1);
        }
    }

    [Fact]
    public void Shuffle_SameSeed_ProducesSameOrder()
    {
        var list1 = Enumerable.Range(0, 40).ToList();
        var list2 = Enumerable.Range(0, 40).ToList();

        new SeededRng(99).Shuffle(list1);
        new SeededRng(99).Shuffle(list2);

        Assert.Equal(list1, list2);
    }

    [Fact]
    public void Shuffle_DifferentSeeds_ProduceDifferentOrders()
    {
        var list1 = Enumerable.Range(0, 40).ToList();
        var list2 = Enumerable.Range(0, 40).ToList();

        new SeededRng(1).Shuffle(list1);
        new SeededRng(2).Shuffle(list2);

        Assert.False(list1.SequenceEqual(list2));
    }

    [Fact]
    public void Shuffle_PreservesAllElements()
    {
        var list = Enumerable.Range(0, 40).ToList();
        var original = list.ToList();
        new SeededRng(7).Shuffle(list);

        Assert.Equal(original.Count, list.Count);
        Assert.Equal(original.OrderBy(x => x), list.OrderBy(x => x));
    }
}
