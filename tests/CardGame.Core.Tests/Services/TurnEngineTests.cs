using CardGame.Core.Commands;
using CardGame.Core.Domain;
using CardGame.Core.Events;
using CardGame.Core.Infrastructure;
using CardGame.Core.Services;
using CardGame.Core.Tests.Helpers;
using Xunit;

namespace CardGame.Core.Tests.Services;

public class TurnEngineTests
{
    private readonly TurnEngine _sut = new();

    private static (GameState State, CardInstance Card) SetupActionPhase(
        PlayerId activePlayer = PlayerId.Player1)
    {
        var def = TestDeckFactory.CreateDefinition(CardLevel.Base, "test-base");
        var state = new GameState();
        state.CurrentPlayer = activePlayer;
        state.Phase = TurnPhase.Action;
        state.GetPlayer(activePlayer).SummonOrFuseActionAvailable = true;

        var card = CardInstance.Create(def, activePlayer);
        state.GetPlayer(activePlayer).Hand.Add(card);

        return (state, card);
    }

    private static BoardPosition BackRow(PlayerId player, int col = 0) =>
        new(player, 0, col);

    private static void FillHand(PlayerState player, int count = 5)
    {
        for (var i = 0; i < count; i++)
            player.Hand.Add(CardInstance.Create(
                TestDeckFactory.CreateDefinition(CardLevel.Base, $"fill-{player.Id}-{i}"),
                player.Id));
    }

    // ─── Summon ───────────────────────────────────────────────────────────────

    [Fact]
    public void Summon_Valid_Succeeds()
    {
        var (state, card) = SetupActionPhase();
        var result = _sut.Execute(state, new SummonCommand(PlayerId.Player1, card.InstanceId, BackRow(PlayerId.Player1)));
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Summon_Valid_RemovesCardFromHand()
    {
        var (state, card) = SetupActionPhase();
        _sut.Execute(state, new SummonCommand(PlayerId.Player1, card.InstanceId, BackRow(PlayerId.Player1)));
        Assert.Empty(state.Player1.Hand);
    }

    [Fact]
    public void Summon_Valid_PlacesCardOnBoard()
    {
        var (state, card) = SetupActionPhase();
        var target = BackRow(PlayerId.Player1);
        _sut.Execute(state, new SummonCommand(PlayerId.Player1, card.InstanceId, target));
        Assert.Equal(card, state.Board.GetAt(target));
    }

    [Fact]
    public void Summon_Valid_SetsCanMoveTrue_CanAttackFalse()
    {
        var (state, card) = SetupActionPhase();
        _sut.Execute(state, new SummonCommand(PlayerId.Player1, card.InstanceId, BackRow(PlayerId.Player1)));
        Assert.True(card.CanMove);
        Assert.False(card.CanAttack);
    }

    [Fact]
    public void Summon_Valid_ConsumesAction()
    {
        var (state, card) = SetupActionPhase();
        _sut.Execute(state, new SummonCommand(PlayerId.Player1, card.InstanceId, BackRow(PlayerId.Player1)));
        Assert.False(state.Player1.SummonOrFuseActionAvailable);
    }

    [Fact]
    public void Summon_Valid_EmitsCardSummonedEvent()
    {
        var (state, card) = SetupActionPhase();
        var result = _sut.Execute(state, new SummonCommand(PlayerId.Player1, card.InstanceId, BackRow(PlayerId.Player1)));
        Assert.Single(result.Events);
        Assert.IsType<CardSummonedEvent>(result.Events[0]);
    }

    [Fact]
    public void Summon_WhenGameEnded_Fails()
    {
        var (state, card) = SetupActionPhase();
        state.Result = GameResult.Player2Wins;
        var result = _sut.Execute(state, new SummonCommand(PlayerId.Player1, card.InstanceId, BackRow(PlayerId.Player1)));
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void Summon_ByInactivePlayer_Fails()
    {
        var (state, _) = SetupActionPhase(PlayerId.Player1);
        var card2 = CardInstance.Create(TestDeckFactory.CreateDefinition(CardLevel.Base, "p2-card"), PlayerId.Player2);
        state.Player2.Hand.Add(card2);
        state.Player2.SummonOrFuseActionAvailable = true;

        var result = _sut.Execute(state, new SummonCommand(PlayerId.Player2, card2.InstanceId, BackRow(PlayerId.Player2)));
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void Summon_WhenNotInActionPhase_Fails()
    {
        var (state, card) = SetupActionPhase();
        state.Phase = TurnPhase.Initial;
        var result = _sut.Execute(state, new SummonCommand(PlayerId.Player1, card.InstanceId, BackRow(PlayerId.Player1)));
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void Summon_WhenActionAlreadyUsed_Fails()
    {
        var (state, card) = SetupActionPhase();
        state.Player1.SummonOrFuseActionAvailable = false;
        var result = _sut.Execute(state, new SummonCommand(PlayerId.Player1, card.InstanceId, BackRow(PlayerId.Player1)));
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void Summon_WithCardNotInHand_Fails()
    {
        var (state, _) = SetupActionPhase();
        var result = _sut.Execute(state, new SummonCommand(PlayerId.Player1, Guid.NewGuid(), BackRow(PlayerId.Player1)));
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void Summon_LegendaryCard_Fails()
    {
        var (state, _) = SetupActionPhase();
        var legDef = new CardDefinition
        {
            Id = "leg", Name = "Legendary", Level = CardLevel.Legendary,
            Archetypes = new[] { Archetype.Warrior }, Elements = new[] { Element.Fire },
            Faction = Faction.Order, BasePower = 6
        };
        var leg = CardInstance.Create(legDef, PlayerId.Player1);
        state.Player1.Hand.Add(leg);
        var result = _sut.Execute(state, new SummonCommand(PlayerId.Player1, leg.InstanceId, BackRow(PlayerId.Player1)));
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void Summon_ToFrontRow_Fails()
    {
        var (state, card) = SetupActionPhase();
        var result = _sut.Execute(state, new SummonCommand(PlayerId.Player1, card.InstanceId, new BoardPosition(PlayerId.Player1, 1, 0)));
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void Summon_ToOccupiedPosition_Fails()
    {
        var (state, card) = SetupActionPhase();
        var target = BackRow(PlayerId.Player1);
        state.Board.TryPlace(target, CardInstance.Create(TestDeckFactory.CreateDefinition(CardLevel.Base, "occupant"), PlayerId.Player1));
        var result = _sut.Execute(state, new SummonCommand(PlayerId.Player1, card.InstanceId, target));
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void Summon_ToOpponentSide_Fails()
    {
        var (state, card) = SetupActionPhase();
        var result = _sut.Execute(state, new SummonCommand(PlayerId.Player1, card.InstanceId, BackRow(PlayerId.Player2)));
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void Summon_SecondSummonSameTurn_Fails()
    {
        var (state, card) = SetupActionPhase();
        _sut.Execute(state, new SummonCommand(PlayerId.Player1, card.InstanceId, BackRow(PlayerId.Player1)));

        var card2 = CardInstance.Create(TestDeckFactory.CreateDefinition(CardLevel.Base, "test-base-2"), PlayerId.Player1);
        state.Player1.Hand.Add(card2);
        var result = _sut.Execute(state, new SummonCommand(PlayerId.Player1, card2.InstanceId, BackRow(PlayerId.Player1, 1)));
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void FailedSummon_DoesNotModifyState()
    {
        var (state, card) = SetupActionPhase();
        var handBefore = state.Player1.Hand.Count;

        // Invalid: front row
        _sut.Execute(state, new SummonCommand(PlayerId.Player1, card.InstanceId, new BoardPosition(PlayerId.Player1, 1, 0)));

        Assert.Equal(handBefore, state.Player1.Hand.Count);
        Assert.True(state.Player1.SummonOrFuseActionAvailable);
        Assert.True(state.Board.IsEmpty(BackRow(PlayerId.Player1)));
    }

    // ─── EndPhase ─────────────────────────────────────────────────────────────

    [Fact]
    public void EndPhase_ByInactivePlayer_Fails()
    {
        var (state, _) = SetupActionPhase(PlayerId.Player1);
        var result = _sut.Execute(state, new EndPhaseCommand(PlayerId.Player2));
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void EndPhase_SwitchesActivePlayer()
    {
        var (state, _) = SetupActionPhase(PlayerId.Player1);
        FillHand(state.Player2);

        _sut.Execute(state, new EndPhaseCommand(PlayerId.Player1));

        Assert.Equal(PlayerId.Player2, state.CurrentPlayer);
    }

    [Fact]
    public void EndPhase_IncrementsTurnNumber()
    {
        var (state, _) = SetupActionPhase();
        FillHand(state.Player2);

        _sut.Execute(state, new EndPhaseCommand(PlayerId.Player1));

        Assert.Equal(2, state.TurnNumber);
    }

    [Fact]
    public void EndPhase_SetsPhaseToAction()
    {
        var (state, _) = SetupActionPhase();
        FillHand(state.Player2);

        _sut.Execute(state, new EndPhaseCommand(PlayerId.Player1));

        Assert.Equal(TurnPhase.Action, state.Phase);
    }

    [Fact]
    public void EndPhase_RestoresSummonOrFuseAction_ForNextPlayer()
    {
        var (state, _) = SetupActionPhase();
        FillHand(state.Player2);

        _sut.Execute(state, new EndPhaseCommand(PlayerId.Player1));

        Assert.True(state.Player2.SummonOrFuseActionAvailable);
    }

    [Fact]
    public void EndPhase_DoesNotRestoreAction_ForCurrentPlayer()
    {
        var (state, _) = SetupActionPhase();
        state.Player1.SummonOrFuseActionAvailable = false;
        FillHand(state.Player2);

        _sut.Execute(state, new EndPhaseCommand(PlayerId.Player1));

        Assert.False(state.Player1.SummonOrFuseActionAvailable);
    }

    [Fact]
    public void EndPhase_RestoresUnitActions_ForNextPlayer()
    {
        var (state, _) = SetupActionPhase();
        var p2Card = CardInstance.Create(TestDeckFactory.CreateDefinition(CardLevel.Base, "p2unit"), PlayerId.Player2);
        p2Card.CanMove = false;
        p2Card.CanAttack = false;
        state.Board.TryPlace(new BoardPosition(PlayerId.Player2, 1, 0), p2Card);
        FillHand(state.Player2);

        _sut.Execute(state, new EndPhaseCommand(PlayerId.Player1));

        Assert.True(p2Card.CanMove);
        Assert.True(p2Card.CanAttack);
    }

    [Fact]
    public void EndPhase_DoesNotRestoreStunnedUnits()
    {
        var (state, _) = SetupActionPhase();
        var p2Card = CardInstance.Create(TestDeckFactory.CreateDefinition(CardLevel.Base, "p2unit"), PlayerId.Player2);
        p2Card.CanMove = false;
        p2Card.CanAttack = false;
        p2Card.IsStunned = true;
        state.Board.TryPlace(new BoardPosition(PlayerId.Player2, 1, 0), p2Card);
        FillHand(state.Player2);

        _sut.Execute(state, new EndPhaseCommand(PlayerId.Player1));

        Assert.False(p2Card.CanMove);
        Assert.False(p2Card.CanAttack);
    }

    [Fact]
    public void EndPhase_DoesNotRestoreUnits_OfOutgoingPlayer()
    {
        var (state, _) = SetupActionPhase();
        var p1Card = CardInstance.Create(TestDeckFactory.CreateDefinition(CardLevel.Base, "p1unit"), PlayerId.Player1);
        p1Card.CanMove = false;
        p1Card.CanAttack = false;
        state.Board.TryPlace(new BoardPosition(PlayerId.Player1, 1, 0), p1Card);
        FillHand(state.Player2);

        _sut.Execute(state, new EndPhaseCommand(PlayerId.Player1));

        Assert.False(p1Card.CanMove);
        Assert.False(p1Card.CanAttack);
    }

    [Fact]
    public void EndPhase_DrawsCardsForNextPlayer()
    {
        var (state, _) = SetupActionPhase();
        // P2 has 3 cards in hand, 5 in deck
        FillHand(state.Player2, 3);
        for (var i = 0; i < 5; i++)
            state.Player2.Deck.Add(CardInstance.Create(
                TestDeckFactory.CreateDefinition(CardLevel.Base, $"d{i}"), PlayerId.Player2));

        _sut.Execute(state, new EndPhaseCommand(PlayerId.Player1));

        Assert.Equal(5, state.Player2.Hand.Count);
    }

    [Fact]
    public void EndPhase_HandFull_NoDraw()
    {
        var (state, _) = SetupActionPhase();
        FillHand(state.Player2, 5);
        var deckBefore = state.Player2.Deck.Count;

        _sut.Execute(state, new EndPhaseCommand(PlayerId.Player1));

        Assert.Equal(deckBefore, state.Player2.Deck.Count);
    }

    [Fact]
    public void EndPhase_EmptyDeckWhenDrawNeeded_EndsGame()
    {
        var (state, _) = SetupActionPhase();
        // P2 has 3 cards in hand, 0 in deck → game over on first draw attempt
        FillHand(state.Player2, 3);

        var result = _sut.Execute(state, new EndPhaseCommand(PlayerId.Player1));

        Assert.True(result.IsSuccess);
        Assert.Equal(GameResult.Player1Wins, state.Result);
        Assert.Contains(result.Events, e => e is GameEndedEvent);
    }

    [Fact]
    public void EndPhase_EmptyDeckHandFull_GameContinues()
    {
        var (state, _) = SetupActionPhase();
        // P2 has full hand, empty deck → no draw needed → game continues
        FillHand(state.Player2, 5);

        _sut.Execute(state, new EndPhaseCommand(PlayerId.Player1));

        Assert.Equal(GameResult.Ongoing, state.Result);
    }

    [Fact]
    public void GameEnded_AllCommandsRejected()
    {
        var (state, card) = SetupActionPhase();
        state.Result = GameResult.Player2Wins;

        var summonResult = _sut.Execute(state, new SummonCommand(PlayerId.Player1, card.InstanceId, BackRow(PlayerId.Player1)));
        var endResult = _sut.Execute(state, new EndPhaseCommand(PlayerId.Player1));

        Assert.False(summonResult.IsSuccess);
        Assert.False(endResult.IsSuccess);
    }

    // ─── Integration ──────────────────────────────────────────────────────────

    [Fact]
    public void FullTurn_EndPhase_SecondPlayerReceivesAction()
    {
        var deck = TestDeckFactory.CreateValidDeck();
        var (state, _) = new GameInitializer().Initialize(deck, deck, new SeededRng(42));

        var firstPlayer = state.CurrentPlayer;
        var secondPlayer = firstPlayer == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1;

        _sut.Execute(state, new EndPhaseCommand(firstPlayer));

        Assert.True(state.GetPlayer(secondPlayer).SummonOrFuseActionAvailable);
        Assert.Equal(TurnPhase.Action, state.Phase);
        Assert.Equal(secondPlayer, state.CurrentPlayer);
    }

    [Fact]
    public void TwoEndPhases_ReturnsToFirstPlayer_TurnNumberThree()
    {
        var deck = TestDeckFactory.CreateValidDeck();
        var (state, _) = new GameInitializer().Initialize(deck, deck, new SeededRng(42));

        var firstPlayer = state.CurrentPlayer;
        var secondPlayer = firstPlayer == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1;

        _sut.Execute(state, new EndPhaseCommand(firstPlayer));
        _sut.Execute(state, new EndPhaseCommand(secondPlayer));

        Assert.Equal(firstPlayer, state.CurrentPlayer);
        Assert.Equal(3, state.TurnNumber);
    }

    [Fact]
    public void DrawDuringTurnSwitch_PartialDeck_DrawsAvailable_ThenEndsGame()
    {
        var (state, _) = SetupActionPhase();
        // P2 has 3 in hand, 1 in deck → draws 1 → tries again → game over
        FillHand(state.Player2, 3);
        state.Player2.Deck.Add(CardInstance.Create(
            TestDeckFactory.CreateDefinition(CardLevel.Base, "d0"), PlayerId.Player2));

        _sut.Execute(state, new EndPhaseCommand(PlayerId.Player1));

        Assert.Equal(4, state.Player2.Hand.Count); // drew 1, couldn't draw 2nd
        Assert.Equal(GameResult.Player1Wins, state.Result);
    }

    [Fact]
    public void SummonedUnit_RecoversAttackOnNextTurn()
    {
        var deck = TestDeckFactory.CreateValidDeck();
        var (state, _) = new GameInitializer().Initialize(deck, deck, new SeededRng(42));

        var firstPlayer = state.CurrentPlayer;
        var secondPlayer = firstPlayer == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1;

        // First player summons a unit
        var handCard = state.GetPlayer(firstPlayer).Hand[0];
        var target = new BoardPosition(firstPlayer, 0, 0);
        _sut.Execute(state, new SummonCommand(firstPlayer, handCard.InstanceId, target));

        Assert.False(handCard.CanAttack); // can't attack when just summoned

        // Both players end their turns → first player's turn again
        _sut.Execute(state, new EndPhaseCommand(firstPlayer));
        _sut.Execute(state, new EndPhaseCommand(secondPlayer));

        // Unit should have recovered attack on first player's next turn
        Assert.True(handCard.CanAttack);
    }

    // ─── Movement (integration) ───────────────────────────────────────────────

    private static CardInstance PlaceFront(GameState state, PlayerId owner, int col = 0, int basePower = 2)
    {
        var def = new CardDefinition
        {
            Id = $"int-unit-{owner}-{col}", Name = $"int-unit", Level = CardLevel.Base,
            Archetypes = new[] { Archetype.Warrior }, Elements = new[] { Element.Fire },
            Faction = Faction.Order, BasePower = basePower
        };
        var card = CardInstance.Create(def, owner);
        card.CanMove = true; card.CanAttack = true;
        state.Board.TryPlace(new BoardPosition(owner, 1, col), card);
        return card;
    }

    private static CardInstance PlaceBack(GameState state, PlayerId owner, int col = 0, int basePower = 2)
    {
        var def = new CardDefinition
        {
            Id = $"int-back-{owner}-{col}", Name = $"int-back", Level = CardLevel.Base,
            Archetypes = new[] { Archetype.Warrior }, Elements = new[] { Element.Fire },
            Faction = Faction.Order, BasePower = basePower
        };
        var card = CardInstance.Create(def, owner);
        card.CanMove = true; card.CanAttack = true;
        state.Board.TryPlace(new BoardPosition(owner, 0, col), card);
        return card;
    }

    [Fact]
    public void Move_ViaEngine_Succeeds()
    {
        var state = new GameState { CurrentPlayer = PlayerId.Player1, Phase = TurnPhase.Action };
        PlaceBack(state, PlayerId.Player1, col: 0);

        var result = _sut.Execute(state,
            new MoveCommand(PlayerId.Player1,
                new BoardPosition(PlayerId.Player1, 0, 0),
                new BoardPosition(PlayerId.Player1, 0, 1)));

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Move_AndAttack_BothAvailableIndependently()
    {
        var state = new GameState { CurrentPlayer = PlayerId.Player1, Phase = TurnPhase.Action };
        var attacker = PlaceFront(state, PlayerId.Player1, col: 2, basePower: 4);
        PlaceFront(state, PlayerId.Player2, col: 2, basePower: 2);

        // Move first
        _sut.Execute(state,
            new MoveCommand(PlayerId.Player1,
                new BoardPosition(PlayerId.Player1, 1, 2),
                new BoardPosition(PlayerId.Player1, 1, 3)));

        // attacker moved; CanMove=false, CanAttack still true
        Assert.False(attacker.CanMove);
        Assert.True(attacker.CanAttack);

        // Then attack from new position
        var result = _sut.Execute(state,
            new AttackCommand(PlayerId.Player1,
                new BoardPosition(PlayerId.Player1, 1, 3),
                new BoardPosition(PlayerId.Player2, 1, 2)));

        Assert.True(result.IsSuccess);
        Assert.False(attacker.CanAttack);
    }

    [Fact]
    public void Attack_ThenMove_BothAvailableIndependently()
    {
        var state = new GameState { CurrentPlayer = PlayerId.Player1, Phase = TurnPhase.Action };
        var attacker = PlaceFront(state, PlayerId.Player1, col: 2, basePower: 4);
        PlaceFront(state, PlayerId.Player2, col: 2, basePower: 2);

        // Attack first
        _sut.Execute(state,
            new AttackCommand(PlayerId.Player1,
                new BoardPosition(PlayerId.Player1, 1, 2),
                new BoardPosition(PlayerId.Player2, 1, 2)));

        Assert.False(attacker.CanAttack);
        Assert.True(attacker.CanMove);

        // Move after attack
        var result = _sut.Execute(state,
            new MoveCommand(PlayerId.Player1,
                new BoardPosition(PlayerId.Player1, 1, 2),
                new BoardPosition(PlayerId.Player1, 1, 3)));

        Assert.True(result.IsSuccess);
        Assert.False(attacker.CanMove);
    }

    [Fact]
    public void Attack_Twice_SameTurn_SecondFails()
    {
        var state = new GameState { CurrentPlayer = PlayerId.Player1, Phase = TurnPhase.Action };
        PlaceFront(state, PlayerId.Player1, col: 2, basePower: 4);
        PlaceFront(state, PlayerId.Player2, col: 2, basePower: 2);
        PlaceFront(state, PlayerId.Player2, col: 3, basePower: 1);

        _sut.Execute(state,
            new AttackCommand(PlayerId.Player1,
                new BoardPosition(PlayerId.Player1, 1, 2),
                new BoardPosition(PlayerId.Player2, 1, 2)));

        var second = _sut.Execute(state,
            new AttackCommand(PlayerId.Player1,
                new BoardPosition(PlayerId.Player1, 1, 2),
                new BoardPosition(PlayerId.Player2, 1, 3)));

        Assert.False(second.IsSuccess);
    }

    [Fact]
    public void EndPhase_RestoresCanAttackAndCanMove()
    {
        var state = new GameState { CurrentPlayer = PlayerId.Player1, Phase = TurnPhase.Action };
        var unit = PlaceFront(state, PlayerId.Player2, col: 2, basePower: 2);
        unit.CanMove   = false;
        unit.CanAttack = false;
        FillHand(state.Player2);

        _sut.Execute(state, new EndPhaseCommand(PlayerId.Player1));

        Assert.True(unit.CanMove);
        Assert.True(unit.CanAttack);
    }

    [Fact]
    public void DirectAttack_ViaEngine_ReducesOpponentHP()
    {
        var state = new GameState { CurrentPlayer = PlayerId.Player1, Phase = TurnPhase.Action };
        PlaceFront(state, PlayerId.Player1, col: 2, basePower: 3);

        var result = _sut.Execute(state,
            new AttackCommand(PlayerId.Player1,
                new BoardPosition(PlayerId.Player1, 1, 2),
                new BoardPosition(PlayerId.Player2, 1, 2)));

        Assert.True(result.IsSuccess);
        Assert.Equal(PlayerState.StartingLifePoints - 3, state.Player2.LifePoints);
    }

    [Fact]
    public void GameEnded_RejectsSubsequentCommands()
    {
        var state = new GameState { CurrentPlayer = PlayerId.Player1, Phase = TurnPhase.Action };
        state.Player2.LifePoints = 1;
        PlaceFront(state, PlayerId.Player1, col: 2, basePower: 5);

        _sut.Execute(state,
            new AttackCommand(PlayerId.Player1,
                new BoardPosition(PlayerId.Player1, 1, 2),
                new BoardPosition(PlayerId.Player2, 1, 2)));

        Assert.NotEqual(GameResult.Ongoing, state.Result);

        var after = _sut.Execute(state,
            new AttackCommand(PlayerId.Player1,
                new BoardPosition(PlayerId.Player1, 1, 2),
                new BoardPosition(PlayerId.Player2, 1, 2)));

        Assert.False(after.IsSuccess);
    }
}
