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

    /// <summary>RNG seed of the current match (recorded in the playtest log for reproduction).</summary>
    public int Seed { get; private set; }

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

        // Playtest match log: engine errors and unhandled exceptions go to the current match file
        if (UI.PlaytestLog.Enabled)
        {
            OS.AddLogger(new UI.PlaytestErrorLogger());
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                if (e.ExceptionObject is Exception ex) UI.PlaytestLog.Exception("AppDomain", ex);
            };
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
            UI.PlaytestLog.Close("janela do jogo fechada");
    }

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>
    /// Initializes a new game using the starter decks from the catalog.
    /// Fires GameStarted with the initial events (draws + TurnStartedEvent).
    /// Any previous subscriptions remain; call ResetSubscriptions() before restarting
    /// if the scene was rebuilt.
    /// </summary>
    public void StartNewGame() => StartNewGameWithSeed(System.Environment.TickCount);

    /// <summary>
    /// Same as <see cref="StartNewGame"/> with a fixed RNG seed, so a playtest match can be
    /// reproduced from the seed recorded in its log (e2e/MatchLogReplay).
    /// </summary>
    public void StartNewGameWithSeed(int seed)
    {
        Seed = seed;
        var rng = new SeededRng(Seed);
        _engine = new TurnEngine(rng);
        _fusionResolver = new FusionResolver();

        var (state, events) = new GameInitializer().Initialize(Catalog, rng);
        State = state;
        UI.PlaytestLog.StartMatch(state, Seed, events);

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
        UI.PlaytestLog.CommandSent(State, command);
        CommandResult result;
        try
        {
            result = _engine.Execute(State, command);
        }
        catch (Exception ex)
        {
            UI.PlaytestLog.Exception($"Send({command.GetType().Name})", ex);
            throw;
        }
        UI.PlaytestLog.CommandResult(State, command, result.IsSuccess, result.Error, result.Events);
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

    // ── Pure board queries (no mutation) ──────────────────────────────────────

    /// <summary>Returns empty back-row positions available for the active player to summon.</summary>
    public IReadOnlyList<BoardPosition> GetValidSummonPositions()
    {
        var player = State.CurrentPlayer;
        var result = new List<BoardPosition>();
        for (int col = 0; col < 5; col++)
        {
            var pos = new BoardPosition(player, 0, col);
            if (State.Board.IsEmpty(pos)) result.Add(pos);
        }
        return result;
    }

    /// <summary>Returns orthogonally adjacent empty positions within the active player's territory.</summary>
    public IReadOnlyList<BoardPosition> GetValidMoveDestinations(BoardPosition from)
    {
        var card = State.Board.GetAt(from);
        if (card is null || !card.CanMove || card.IsStunned)
            return Array.Empty<BoardPosition>();

        var result = new List<BoardPosition>();
        int[] dr = { -1, 0, 0,  1 };
        int[] dc = {  0, -1, 1, 0 };
        for (int d = 0; d < 4; d++)
        {
            int r = from.Row + dr[d], c = from.Column + dc[d];
            if (!BoardPosition.IsValid(r, c)) continue;
            var to = new BoardPosition(from.Player, r, c);
            if (State.Board.IsEmpty(to)) result.Add(to);
        }
        return result;
    }

    /// <summary>Returns valid attack targets for the given front-row unit.</summary>
    public IReadOnlyList<BoardPosition> GetValidAttackTargets(BoardPosition attackerPos) =>
        _queryResolver.GetValidTargets(State, attackerPos);

    /// <summary>Returns true if a direct attack is available from the given front-row position.</summary>
    public bool IsDirectAttackAvailable(BoardPosition attackerPos) =>
        _queryResolver.IsDirectAttackAvailable(State, attackerPos);

    // ── Lazy query resolver (pure, no game-RNG state) ─────────────────────────
    private CombatResolver? _queryResolverBacking;
    private CombatResolver _queryResolver =>
        _queryResolverBacking ??= new CombatResolver(new AbilityResolver(new SeededRng(0)));

    // ── Subscriptions ─────────────────────────────────────────────────────────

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
