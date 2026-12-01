using CardGame.Core.Domain;
using Xunit;

namespace CardGame.Core.Tests.Domain;

public class BoardPositionTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 4)]
    [InlineData(1, 0)]
    [InlineData(1, 4)]
    [InlineData(1, 2)]
    public void ValidCoordinates_CreateSuccessfully(int row, int col)
    {
        var pos = new BoardPosition(PlayerId.Player1, row, col);
        Assert.Equal(row, pos.Row);
        Assert.Equal(col, pos.Column);
        Assert.Equal(PlayerId.Player1, pos.Player);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(99)]
    public void InvalidRow_ThrowsArgumentOutOfRange(int row)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new BoardPosition(PlayerId.Player1, row, 0));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    [InlineData(99)]
    public void InvalidColumn_ThrowsArgumentOutOfRange(int col)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new BoardPosition(PlayerId.Player1, 0, col));
    }

    [Fact]
    public void SameCoordinates_AreEqual()
    {
        var a = new BoardPosition(PlayerId.Player1, 1, 2);
        var b = new BoardPosition(PlayerId.Player1, 1, 2);
        Assert.Equal(a, b);
    }

    [Fact]
    public void DifferentPlayer_SameRowAndColumn_AreNotEqual()
    {
        var a = new BoardPosition(PlayerId.Player1, 1, 2);
        var b = new BoardPosition(PlayerId.Player2, 1, 2);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Row1_IsFrontRow()
    {
        var pos = new BoardPosition(PlayerId.Player1, 1, 0);
        Assert.True(pos.IsFrontRow);
        Assert.False(pos.IsBackRow);
    }

    [Fact]
    public void Row0_IsBackRow()
    {
        var pos = new BoardPosition(PlayerId.Player1, 0, 0);
        Assert.True(pos.IsBackRow);
        Assert.False(pos.IsFrontRow);
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(1, 4, true)]
    [InlineData(-1, 0, false)]
    [InlineData(2, 0, false)]
    [InlineData(0, -1, false)]
    [InlineData(0, 5, false)]
    public void IsValid_ReturnsExpectedResult(int row, int col, bool expected)
    {
        Assert.Equal(expected, BoardPosition.IsValid(row, col));
    }
}
