using CardGame.Core.Commands;
using CardGame.Core.Domain;
using CardGame.Core.Events;
using CardGame.Core.Infrastructure;
using CardGame.Core.Services;
using Xunit;

namespace CardGame.Core.Tests.Services;

/// <summary>DEC-GAM-001 — the active player may give up; the opponent wins.</summary>
public class SurrenderTests
{
    private readonly TurnEngine _sut = new();

    private static GameState ActionState(PlayerId active = PlayerId.Player1)
    {
        var s = new GameState { CurrentPlayer = active, Phase = TurnPhase.Action, TurnNumber = 1 };
        s.GetPlayer(active).SummonOrFuseActionAvailable = true;
        return s;
    }

    private static CardInstance PlaceCard(GameState state, PlayerId owner, int row, int col, string? abilityId = null)
    {
        var def = new CardDefinition
        {
            Id = $"surrender-{owner}-{row}-{col}", Name = "test",
            Level = CardLevel.Base, Archetypes = new[] { Archetype.Warrior }, Elements = new[] { Element.Fire },
            Faction = Faction.Order, BasePower = 2, AbilityId = abilityId
        };
        var card = CardInstance.Create(def, owner);
        state.Board.TryPlace(new BoardPosition(owner, row, col), card);
        return card;
    }

    private static PendingChoice TestChoice(PlayerId player, BoardPosition target) => new()
    {
        ActivePlayer     = player,
        AbilityId        = "test",
        SourceInstanceId = Guid.NewGuid(),
        ValidTargets     = new[] { target },
        RequiredCount    = 1,
        Continue         = (_, _) => (Array.Empty<GameEvent>(), null),
    };

    [Theory]
    [InlineData(PlayerId.Player1, GameResult.Player2Wins)]
    [InlineData(PlayerId.Player2, GameResult.Player1Wins)]
    public void Surrender_ActivePlayer_OpponentWins(PlayerId active, GameResult expected)
    {
        var state = ActionState(active);

        var result = _sut.Execute(state, new SurrenderCommand(active));

        Assert.True(result.IsSuccess);
        Assert.Equal(expected, state.Result);
    }

    [Fact]
    public void Surrender_EmitsSurrenderedThenGameEnded()
    {
        var state = ActionState();

        var result = _sut.Execute(state, new SurrenderCommand(PlayerId.Player1));

        Assert.Collection(result.Events,
            e => Assert.Equal(new PlayerSurrenderedEvent(PlayerId.Player1), e),
            e => Assert.Equal(new GameEndedEvent(GameResult.Player2Wins), e));
    }

    [Fact]
    public void Surrender_NonActivePlayer_IsRejected()
    {
        var state = ActionState(PlayerId.Player1);

        var result = _sut.Execute(state, new SurrenderCommand(PlayerId.Player2));

        Assert.False(result.IsSuccess);
        Assert.Equal("Only the active player can surrender.", result.Error);
        Assert.Equal(GameResult.Ongoing, state.Result);
    }

    [Fact]
    public void Surrender_DoesNotChangeLifePoints()
    {
        var state = ActionState();
        var hp1 = state.Player1.LifePoints;
        var hp2 = state.Player2.LifePoints;

        _sut.Execute(state, new SurrenderCommand(PlayerId.Player1));

        Assert.Equal(hp1, state.Player1.LifePoints);
        Assert.Equal(hp2, state.Player2.LifePoints);
    }

    [Fact]
    public void Surrender_DuringPendingChoice_DiscardsTheChoiceAndTheQueue()
    {
        var state = ActionState();
        var ally = PlaceCard(state, PlayerId.Player1, 0, 1);
        ally.AccumulatedDamage = 1;
        var fairy = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-fairy");
        PlaceCard(state, PlayerId.Player2, 1, 0);
        state.PendingChoice = TestChoice(PlayerId.Player1, new BoardPosition(PlayerId.Player2, 1, 0));
        new AbilityResolver(new SeededRng(0)).OnEnter(state, fairy, new BoardPosition(PlayerId.Player1, 0, 0));
        Assert.Single(state.QueuedChoices);                       // precondition: heal choice queued

        var result = _sut.Execute(state, new SurrenderCommand(PlayerId.Player1));

        Assert.True(result.IsSuccess);
        Assert.Null(state.PendingChoice);
        Assert.Empty(state.QueuedChoices);
        Assert.Equal(GameResult.Player2Wins, state.Result);
        Assert.Equal(1, ally.AccumulatedDamage);                  // the discarded heal never resolved
    }

    [Fact]
    public void Surrender_AfterGameEnded_IsRejected()
    {
        var state = ActionState();
        _sut.Execute(state, new SurrenderCommand(PlayerId.Player1));

        var again = _sut.Execute(state, new SurrenderCommand(PlayerId.Player1));
        var endTurn = _sut.Execute(state, new EndPhaseCommand(PlayerId.Player1));

        Assert.False(again.IsSuccess);
        Assert.False(endTurn.IsSuccess);
        Assert.Equal(GameResult.Player2Wins, state.Result);
    }
}
