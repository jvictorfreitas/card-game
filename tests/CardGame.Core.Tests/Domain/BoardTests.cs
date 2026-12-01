using CardGame.Core.Domain;
using Xunit;

namespace CardGame.Core.Tests.Domain;

public class BoardTests
{
    private static CardDefinition MakeDef() => new()
    {
        Id = "def-1",
        Name = "Test",
        Level = CardLevel.Base,
        Archetypes = new[] { Archetype.Warrior },
        Elements = new[] { Element.Fire },
        Faction = Faction.Order,
        BasePower = 2
    };

    private static BoardPosition P1Back(int col = 0) => new(PlayerId.Player1, 0, col);
    private static BoardPosition P1Front(int col = 0) => new(PlayerId.Player1, 1, col);
    private static BoardPosition P2Back(int col = 0) => new(PlayerId.Player2, 0, col);
    private static BoardPosition P2Front(int col = 0) => new(PlayerId.Player2, 1, col);

    [Fact]
    public void InitialBoard_AllPositionsAreEmpty()
    {
        var board = new Board();
        for (var row = 0; row < 2; row++)
        for (var col = 0; col < 5; col++)
        {
            Assert.True(board.IsEmpty(new BoardPosition(PlayerId.Player1, row, col)));
            Assert.True(board.IsEmpty(new BoardPosition(PlayerId.Player2, row, col)));
        }
    }

    [Fact]
    public void TryPlace_EmptyPosition_ReturnsTrue()
    {
        var board = new Board();
        var card = CardInstance.Create(MakeDef(), PlayerId.Player1);
        Assert.True(board.TryPlace(P1Back(), card));
    }

    [Fact]
    public void GetAt_AfterPlace_ReturnsSameCard()
    {
        var board = new Board();
        var card = CardInstance.Create(MakeDef(), PlayerId.Player1);
        var pos = P1Back();
        board.TryPlace(pos, card);
        Assert.Same(card, board.GetAt(pos));
    }

    [Fact]
    public void TryPlace_OccupiedPosition_ReturnsFalse()
    {
        var board = new Board();
        var def = MakeDef();
        var card1 = CardInstance.Create(def, PlayerId.Player1);
        var card2 = CardInstance.Create(def, PlayerId.Player1);
        var pos = P1Back();

        board.TryPlace(pos, card1);
        Assert.False(board.TryPlace(pos, card2));
    }

    [Fact]
    public void TryPlace_OccupiedPosition_DoesNotReplaceExistingCard()
    {
        var board = new Board();
        var def = MakeDef();
        var card1 = CardInstance.Create(def, PlayerId.Player1);
        var card2 = CardInstance.Create(def, PlayerId.Player1);
        var pos = P1Back();

        board.TryPlace(pos, card1);
        board.TryPlace(pos, card2);

        Assert.Same(card1, board.GetAt(pos));
    }

    [Fact]
    public void Remove_PlacedCard_ClearsPosition()
    {
        var board = new Board();
        var card = CardInstance.Create(MakeDef(), PlayerId.Player1);
        var pos = P1Back();
        board.TryPlace(pos, card);
        board.Remove(pos);
        Assert.True(board.IsEmpty(pos));
    }

    [Fact]
    public void Remove_PlacedCard_ReturnsRemovedCard()
    {
        var board = new Board();
        var card = CardInstance.Create(MakeDef(), PlayerId.Player1);
        var pos = P1Back();
        board.TryPlace(pos, card);
        Assert.Same(card, board.Remove(pos));
    }

    [Fact]
    public void Remove_EmptyPosition_ReturnsNull()
    {
        var board = new Board();
        Assert.Null(board.Remove(P1Back()));
    }

    [Fact]
    public void Player1AndPlayer2_SameRowAndColumn_AreIndependent()
    {
        var board = new Board();
        var def = MakeDef();
        var card1 = CardInstance.Create(def, PlayerId.Player1);
        var card2 = CardInstance.Create(def, PlayerId.Player2);

        var p1Pos = new BoardPosition(PlayerId.Player1, 1, 2);
        var p2Pos = new BoardPosition(PlayerId.Player2, 1, 2);

        board.TryPlace(p1Pos, card1);
        board.TryPlace(p2Pos, card2);

        Assert.Same(card1, board.GetAt(p1Pos));
        Assert.Same(card2, board.GetAt(p2Pos));
    }

    [Fact]
    public void GetPlayerCards_ReturnsOnlyCardsForThatPlayer()
    {
        var board = new Board();
        var def = MakeDef();
        var card1 = CardInstance.Create(def, PlayerId.Player1);
        var card2 = CardInstance.Create(def, PlayerId.Player2);

        board.TryPlace(P1Back(), card1);
        board.TryPlace(P2Front(), card2);

        var p1Cards = board.GetPlayerCards(PlayerId.Player1).ToList();
        Assert.Single(p1Cards);
        Assert.Same(card1, p1Cards[0].Card);
    }

    [Fact]
    public void GetPlayerCards_MultipleCards_ReturnsAll()
    {
        var board = new Board();
        var def = MakeDef();

        for (var col = 0; col < 3; col++)
            board.TryPlace(P1Back(col), CardInstance.Create(def, PlayerId.Player1));

        var cards = board.GetPlayerCards(PlayerId.Player1).ToList();
        Assert.Equal(3, cards.Count);
    }
}
