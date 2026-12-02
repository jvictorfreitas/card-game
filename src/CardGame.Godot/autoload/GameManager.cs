using System;
using System.Collections.Generic;
using Godot;
using CardGame.Core.Catalog;
using CardGame.Core.Commands;
using CardGame.Core.Domain;
using CardGame.Core.Events;
using CardGame.Core.Infrastructure;
using CardGame.Core.Services;

namespace CardGame.Godot;

/// <summary>
/// Autoload singleton. Holds the active game state and provides the single entry point
/// for sending GameCommands to the TurnEngine.
///
/// UI scenes communicate via:
///   GameManager.Instance.Send(cmd)       — executes a command
///   GameManager.Instance.EventsDispatched — C# event fired after each successful command
///   GameManager.Instance.GameStarted      — C# event fired when a new game begins
///
/// C# events (not Godot signals) are used to avoid marshaling Core record types through Variant.
/// </summary>
public partial class GameManager : Node
{
    // ── Singleton access ─────────────────────────────────────────────────────

    public static GameManager Instance { get; private set; } = null!;

    // ── Core objects ─────────────────────────────────────────────────────────

    public CardCatalog Catalog { get; private set; } = null!;
    public GameState State { get; private set; } = null!;

    private TurnEngine _engine = null!;
    private FusionResolver _fusionResolver = null!;

    // ── C# events (scene-level subscriptions) ────────────────────────────────

    /// <summary>Fired after each successful command. Scenes process events in order.</summary>
    public event Action<IReadOnlyList<GameEvent>>? EventsDispatched;

    /// <summary>Fired once when a new game is initialized (initial draw + TurnStartedEvent).</summary>
    public event Action<IReadOnlyList<GameEvent>>? GameStarted;

    // ── Godot lifecycle ───────────────────────────────────────────────────────

    public override void _Ready()
    {
        Instance = this;

        Catalog = CardCatalogLoader.LoadEmbedded();
        GD.Print($"[GameManager] Catalog loaded: {Catalog.Count} cards.");
    }

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>
    /// Initializes a new game using the starter decks from the catalog.
    /// Fires GameStarted with the initial events (draws + TurnStartedEvent).
    /// Any previous subscriptions remain; call ResetSubscriptions() before restarting
    /// if the scene was rebuilt.
    /// </summary>
    public void StartNewGame()
    {
        var rng = new SeededRng(System.Environment.TickCount);
        _engine = new TurnEngine(rng);
        _fusionResolver = new FusionResolver();

        var (state, events) = new GameInitializer().Initialize(Catalog, rng);
        State = state;

        GD.Print($"[GameManager] Game started. Turn={state.TurnNumber} FirstPlayer={state.CurrentPlayer}");
        GD.Print($"[GameManager] P1 hand={state.Player1.Hand.Count}  P2 hand={state.Player2.Hand.Count}");

        GameStarted?.Invoke(events);
    }

    /// <summary>
    /// Sends a command to the TurnEngine. If successful, fires EventsDispatched.
    /// Returns the CommandResult so the caller can check Fail and display error messages.
    /// </summary>
    public CommandResult Send(GameCommand command)
    {
        var result = _engine.Execute(State, command);
        if (result.IsSuccess)
            EventsDispatched?.Invoke(result.Events);
        return result;
    }

    /// <summary>
    /// Queries the FusionResolver without mutating state (DEC-UI-006).
    /// Used by FusionPreview to show compatibility and the resulting card.
    /// </summary>
    public FusionValidation PreviewFusion(FuseCommand cmd) =>
        _fusionResolver.Validate(State, cmd);

    /// <summary>
    /// Removes all external event subscriptions. Must be called before switching
    /// scenes to prevent duplicate handlers when a new game starts (UI_INTERACTIONS §10).
    /// </summary>
    public void ClearSubscriptions()
    {
        EventsDispatched = null;
        GameStarted = null;
    }
}
