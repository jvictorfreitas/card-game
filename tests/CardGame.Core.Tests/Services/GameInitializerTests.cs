using CardGame.Core.Domain;
using CardGame.Core.Infrastructure;
using CardGame.Core.Services;
using CardGame.Core.Tests.Helpers;
using Xunit;

namespace CardGame.Core.Tests.Services;

public class GameInitializerTests
{
    private readonly GameInitializer _sut = new();
    private readonly IReadOnlyList<CardDefinition> _deck1 = TestDeckFactory.CreateValidDeck(Faction.Order);
    private readonly IReadOnlyList<CardDefinition> _deck2 = TestDeckFactory.CreateValidDeck(Faction.Destruction);

    private (GameState State, IReadOnlyList<CardGame.Core.Events.GameEvent> Events) Init(int seed = 42) =>
        _sut.Initialize(_deck1, _deck2, new SeededRng(seed));

    [Fact]
    public void BothPlayers_StartWith20LifePoints()
    {
        var (state, _) = Init();
        Assert.Equal(20, state.Player1.LifePoints);
        Assert.Equal(20, state.Player2.LifePoints);
    }

    [Fact]
    public void BothHands_HaveFiveCards()
    {
        var (state, _) = Init();
        Assert.Equal(5, state.Player1.Hand.Count);
        Assert.Equal(5, state.Player2.Hand.Count);
    }

    [Fact]
    public void BothDecks_Have35CardsAfterDeal()
    {
        var (state, _) = Init();
        Assert.Equal(35, state.Player1.Deck.Count);
        Assert.Equal(35, state.Player2.Deck.Count);
    }

    [Fact]
    public void Board_IsEmptyAtStart()
    {
        var (state, _) = Init();
        Assert.Empty(state.Board.GetPlayerCards(PlayerId.Player1));
        Assert.Empty(state.Board.GetPlayerCards(PlayerId.Player2));
    }

    [Fact]
    public void AllOtherZones_AreEmptyAtStart()
    {
        var (state, _) = Init();
        Assert.Empty(state.Player1.Graveyard);
        Assert.Empty(state.Player1.FusionZone);
        Assert.Empty(state.Player1.RemovedFromGame);
        Assert.Empty(state.Player2.Graveyard);
        Assert.Empty(state.Player2.FusionZone);
        Assert.Empty(state.Player2.RemovedFromGame);
    }

    [Fact]
    public void InitialState_IsInActionPhase()
    {
        var (state, _) = Init();
        Assert.Equal(TurnPhase.Action, state.Phase);
    }

    [Fact]
    public void InitialState_TurnNumberIsOne()
    {
        var (state, _) = Init();
        Assert.Equal(1, state.TurnNumber);
    }

    [Fact]
    public void FirstPlayer_HasSummonOrFuseActionAvailable()
    {
        var (state, _) = Init();
        Assert.True(state.GetPlayer(state.CurrentPlayer).SummonOrFuseActionAvailable);
    }

    [Fact]
    public void SecondPlayer_DoesNotHaveSummonOrFuseActionAvailable()
    {
        var (state, _) = Init();
        var opponent = state.CurrentPlayer == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1;
        Assert.False(state.GetPlayer(opponent).SummonOrFuseActionAvailable);
    }

    [Fact]
    public void SameSeed_ProducesSameFirstPlayer()
    {
        var (state1, _) = Init(42);
        var (state2, _) = Init(42);
        Assert.Equal(state1.CurrentPlayer, state2.CurrentPlayer);
    }

    [Fact]
    public void AllCardInstances_HaveUniqueIds()
    {
        var (state, _) = Init();
        var allIds = state.Player1.Deck.Concat(state.Player1.Hand)
            .Concat(state.Player2.Deck).Concat(state.Player2.Hand)
            .Select(c => c.InstanceId)
            .ToList();
        Assert.Equal(80, allIds.Count);
        Assert.Equal(80, allIds.Distinct().Count());
    }

    [Fact]
    public void InvalidDeck_ThrowsArgumentException()
    {
        var shortDeck = _deck1.Take(39).ToList();
        Assert.Throws<ArgumentException>(() => _sut.Initialize(shortDeck, _deck2, new SeededRng(0)));
    }
}
