using CardGame.Core.Catalog;
using CardGame.Core.Domain;
using CardGame.Core.Events;
using CardGame.Core.Infrastructure;

namespace CardGame.Core.Services;

public sealed class GameInitializer
{
    private readonly DeckValidator _validator = new();

    public (GameState State, IReadOnlyList<GameEvent> Events) Initialize(
        IReadOnlyList<CardDefinition> deck1Definitions,
        IReadOnlyList<CardDefinition> deck2Definitions,
        IRng rng)
    {
        if (!_validator.Validate(deck1Definitions, out var e1))
            throw new ArgumentException($"Player 1 deck is invalid: {e1}", nameof(deck1Definitions));
        if (!_validator.Validate(deck2Definitions, out var e2))
            throw new ArgumentException($"Player 2 deck is invalid: {e2}", nameof(deck2Definitions));

        var state = new GameState();

        foreach (var def in deck1Definitions)
            state.Player1.Deck.Add(CardInstance.Create(def, PlayerId.Player1));
        foreach (var def in deck2Definitions)
            state.Player2.Deck.Add(CardInstance.Create(def, PlayerId.Player2));

        rng.Shuffle(state.Player1.Deck);
        rng.Shuffle(state.Player2.Deck);

        var firstPlayer = rng.Next(0, 2) == 0 ? PlayerId.Player1 : PlayerId.Player2;
        state.CurrentPlayer = firstPlayer;

        var events = new List<GameEvent> { new GameStartedEvent(firstPlayer) };

        DrawInitialHand(state.Player1, events);
        DrawInitialHand(state.Player2, events);

        state.GetPlayer(firstPlayer).SummonOrFuseActionAvailable = true;
        state.Phase = TurnPhase.Action;
        events.Add(new TurnStartedEvent(firstPlayer, state.TurnNumber));

        return (state, events);
    }

    // ── Convenience overload: start a game with the catalog starter decks ────────

    public (GameState State, IReadOnlyList<GameEvent> Events) Initialize(CardCatalog catalog, IRng rng)
    {
        var deck1 = StarterDeckFactory.BuildDeck(catalog, Faction.Order);
        var deck2 = StarterDeckFactory.BuildDeck(catalog, Faction.Destruction);
        return Initialize(deck1, deck2, rng);
    }

    private static void DrawInitialHand(PlayerState player, List<GameEvent> events)
    {
        while (player.Hand.Count < 5 && player.Deck.Count > 0)
        {
            var card = player.Deck[^1];
            player.Deck.RemoveAt(player.Deck.Count - 1);
            player.Hand.Add(card);
            events.Add(new CardDrawnEvent(player.Id, card.InstanceId));
        }
    }
}
