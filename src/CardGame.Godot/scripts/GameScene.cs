using Godot;
using CardGame.Core.Domain;
using CardGame.Core.Events;
using CardGame.Godot.Components;
using CardGame.Godot.UI;

namespace CardGame.Godot;

/// <summary>
/// Main game scene controller (UI_DESIGN.md §4.2).
/// Builds the visual board from GameState, subscribes to GameManager events,
/// and updates the UI in response to each GameEvent.
///
/// Does NOT implement game rules — all logic lives in CardGame.Core.
/// </summary>
public partial class GameScene : Control
{
    // ── Layout slot references (from .tscn) ──────────────────────────────────
    private Control       _opponentHudSlot = null!;
    private Control       _battleLogSlot   = null!;
    private GridContainer _boardContainer  = null!;
    private Control       _activeHudSlot   = null!;
    private HBoxContainer _handAreaSlot    = null!;
    private Control       _actionPanelSlot = null!;

    // ── Loaded PackedScenes ──────────────────────────────────────────────────
    private PackedScene _cardViewScene    = null!;
    private PackedScene _boardCellScene   = null!;
    private PackedScene _playerHudScene   = null!;
    private PackedScene _battleLogScene   = null!;
    private PackedScene _actionPanelScene = null!;

    // ── Component instances ──────────────────────────────────────────────────
    private readonly BoardCell[] _cells = new BoardCell[BoardCoordinates.TotalCells];
    private PlayerHUD _opponentHud  = null!;
    private PlayerHUD _activeHud    = null!;
    private BattleLog _battleLog    = null!;
    private ActionPanel _actionPanel = null!;

    // ── Controllers ───────────────────────────────────────────────────────────
    private SelectionController _selection = null!;

    // ── Perspective tracking (DEC-UI-004) ────────────────────────────────────
    private PlayerId _bottomPlayer; // updated on TurnStartedEvent (HotSeat)

    // ─────────────────────────────────────────────────────────────────────────

    public override void _Ready()
    {
        // Resolve layout nodes from .tscn
        _opponentHudSlot = GetNode<Control>("MainVBox/OpponentHUDSlot");
        _battleLogSlot   = GetNode<Control>("MainVBox/BattleLogSlot");
        _boardContainer  = GetNode<GridContainer>("MainVBox/BoardHBox/BoardContainer");
        _activeHudSlot   = GetNode<Control>("MainVBox/ActiveHUDSlot");
        _handAreaSlot    = GetNode<HBoxContainer>("MainVBox/HandAreaSlot");
        _actionPanelSlot = GetNode<Control>("MainVBox/ActionPanelSlot");

        // Grid spacing
        _boardContainer.AddThemeConstantOverride("h_separation", UITheme.Gutter / 2);
        _boardContainer.AddThemeConstantOverride("v_separation", UITheme.Gutter / 2);

        // Load component scenes
        _cardViewScene    = GD.Load<PackedScene>("res://scenes/components/CardView.tscn");
        _boardCellScene   = GD.Load<PackedScene>("res://scenes/components/BoardCell.tscn");
        _playerHudScene   = GD.Load<PackedScene>("res://scenes/components/PlayerHUD.tscn");
        _battleLogScene   = GD.Load<PackedScene>("res://scenes/components/BattleLog.tscn");
        _actionPanelScene = GD.Load<PackedScene>("res://scenes/components/ActionPanel.tscn");

        // ── Instantiate components ────────────────────────────────────────────
        _opponentHud = _playerHudScene.Instantiate<PlayerHUD>();
        _opponentHudSlot.AddChild(_opponentHud);
        _opponentHud.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _activeHud = _playerHudScene.Instantiate<PlayerHUD>();
        _activeHudSlot.AddChild(_activeHud);
        _activeHud.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _battleLog = _battleLogScene.Instantiate<BattleLog>();
        _battleLogSlot.AddChild(_battleLog);
        _battleLog.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _actionPanel = _actionPanelScene.Instantiate<ActionPanel>();
        _actionPanelSlot.AddChild(_actionPanel);
        _actionPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // ── Set perspective ────────────────────────────────────────────────────
        _bottomPlayer = GameManager.Instance.State.CurrentPlayer;

        // ── Build board cells ──────────────────────────────────────────────────
        for (int i = 0; i < BoardCoordinates.TotalCells; i++)
        {
            var cell = _boardCellScene.Instantiate<BoardCell>();
            cell.SetDomainPos(BoardCoordinates.DomainPosition(i, _bottomPlayer));
            cell.Name = $"Cell_{i}";
            _cells[i] = cell;
            _boardContainer.AddChild(cell);
        }

        // ── Wire SelectionController ───────────────────────────────────────────
        _selection = new SelectionController(_cells);
        foreach (var cell in _cells)
            cell.CellClicked += _selection.OnCellClicked;

        _actionPanel.CancelRequested += _selection.Cancel;

        // ── Subscribe and render ───────────────────────────────────────────────
        GameManager.Instance.EventsDispatched += OnEventsDispatched;

        RefreshHuds();
        RefreshBoard();
        RefreshHand();

        var state = GameManager.Instance.State;
        _battleLog.AddEntry(
            $"Turno {state.TurnNumber} — {PlayerLabel(state.CurrentPlayer)} começa.",
            UITheme.LogEvent);
    }

    public override void _ExitTree()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.EventsDispatched -= OnEventsDispatched;
    }

    // ── Event processing ──────────────────────────────────────────────────────

    private void OnEventsDispatched(IReadOnlyList<GameEvent> events)
    {
        foreach (var ev in events)
            ProcessEvent(ev);
    }

    private void ProcessEvent(GameEvent ev)
    {
        var state = GameManager.Instance.State;

        switch (ev)
        {
            case CardSummonedEvent e:
            {
                _selection.Cancel();
                var card = state.Board.GetAt(e.Position);
                if (card != null) PlaceCardOnBoard(card, e.Position);
                RefreshHand();
                RefreshHuds();
                _battleLog.AddEntry($"Carta invocada em {e.Position}.", UITheme.LogEvent);
                break;
            }

            case CardMovedEvent e:
            {
                _selection.Cancel();
                var fromIdx = BoardCoordinates.CellIndex(e.From, _bottomPlayer);
                var toIdx   = BoardCoordinates.CellIndex(e.To,   _bottomPlayer);
                _cells[fromIdx].ClearCard();
                var card = state.Board.GetAt(e.To);
                if (card != null) PlaceCardOnBoardAt(card, toIdx);
                _battleLog.AddEntry($"Carta moveu para {e.To}.", UITheme.LogEvent);
                break;
            }

            case CardDestroyedEvent e:
            {
                _selection.Cancel();
                var idx = BoardCoordinates.CellIndex(e.Position, _bottomPlayer);
                _cells[idx].ClearCard();
                _battleLog.AddEntry($"Carta destruída em {e.Position}.", UITheme.LogDamage);
                break;
            }

            case CardFusedEvent e:
            {
                _selection.Cancel();
                // Clear material positions from board (if they were on the board)
                for (int i = 0; i < BoardCoordinates.TotalCells; i++)
                {
                    var cv = _cells[i].GetCardView();
                    if (cv?.Instance?.InstanceId == e.Material1InstanceId ||
                        cv?.Instance?.InstanceId == e.Material2InstanceId)
                        _cells[i].ClearCard();
                }
                var result = state.Board.GetAt(e.ResultPosition);
                if (result != null) PlaceCardOnBoard(result, e.ResultPosition);
                RefreshHand();
                RefreshHuds();
                _battleLog.AddEntry($"Fusão em {e.ResultPosition}.", UITheme.LogAbility);
                break;
            }

            case DamageDealtToPlayerEvent e:
                RefreshHuds();
                _battleLog.AddEntry(
                    $"{PlayerLabel(e.Target)} recebeu {e.Amount} de dano. HP: {e.RemainingHp}.",
                    UITheme.LogDamage);
                break;

            case CardDrawnEvent:
                RefreshHand();
                break;

            case TurnStartedEvent e:
                // Update perspective for new active player (DEC-UI-004 / Hot Seat)
                _bottomPlayer = e.ActivePlayer;
                _selection.Cancel();
                _actionPanel.ClearFeedback();
                RebuildBoardPerspective();
                RefreshHand();
                RefreshHuds();
                _battleLog.AddEntry(
                    $"--- Turno {e.TurnNumber}: {PlayerLabel(e.ActivePlayer)} ---",
                    UITheme.LogEvent);
                break;

            case TurnEndedEvent:
                _battleLog.AddEntry("Turno encerrado.", UITheme.LogEvent);
                break;

            case UnitStunnedEvent e:
                UpdateBoardCard(e.InstanceId);
                _battleLog.AddEntry("Unidade atordoada.", UITheme.LogAbility);
                break;

            case StunExpiredEvent e:
                UpdateBoardCard(e.InstanceId);
                _battleLog.AddEntry("Atordoamento expirou.", UITheme.LogEvent);
                break;

            case UnitHealedEvent e:
                UpdateBoardCard(e.InstanceId);
                _battleLog.AddEntry($"Cura aplicada. Dano acumulado: {e.NewAccumulatedDamage}.", UITheme.LogHeal);
                break;

            case AbilityDamageDealtEvent e:
                UpdateBoardCard(e.TargetInstanceId);
                _battleLog.AddEntry($"Dano de habilidade: {e.Amount}.", UITheme.LogDamage);
                break;

            case AbilityTriggeredEvent e:
                _battleLog.AddEntry($"Habilidade ativada: {e.AbilityId}.", UITheme.LogAbility);
                break;

            case CardDiscardedEvent or CardDiscardedByAbilityEvent:
                RefreshHand();
                _battleLog.AddEntry("Carta descartada.", UITheme.LogEvent);
                break;

            case GameEndedEvent e:
                _battleLog.AddEntry($"Fim de jogo! {e.Result}", UITheme.LogAbility);
                // GameEndPanel handled in 07F
                break;
        }
    }

    // ── Board helpers ────────────────────────────────────────────────────────

    private void PlaceCardOnBoard(CardInstance card, BoardPosition pos)
    {
        var idx = BoardCoordinates.CellIndex(pos, _bottomPlayer);
        PlaceCardOnBoardAt(card, idx);
    }

    private void PlaceCardOnBoardAt(CardInstance card, int cellIndex)
    {
        var view = _cardViewScene.Instantiate<CardView>();
        view.IsHandCard = false;
        _cells[cellIndex].PlaceCard(view);
        view.Bind(card);
    }

    private void RefreshBoard()
    {
        for (int i = 0; i < BoardCoordinates.TotalCells; i++)
        {
            _cells[i].ClearCard();
            var pos  = BoardCoordinates.DomainPosition(i, _bottomPlayer);
            var card = GameManager.Instance.State.Board.GetAt(pos);
            if (card != null) PlaceCardOnBoardAt(card, i);
        }
    }

    private void RebuildBoardPerspective()
    {
        // Re-assign domain positions to cells after a perspective flip
        for (int i = 0; i < BoardCoordinates.TotalCells; i++)
            _cells[i].SetDomainPos(BoardCoordinates.DomainPosition(i, _bottomPlayer));

        RefreshBoard();
    }

    private void UpdateBoardCard(Guid instanceId)
    {
        var state = GameManager.Instance.State;
        for (int i = 0; i < BoardCoordinates.TotalCells; i++)
        {
            var cv = _cells[i].GetCardView();
            if (cv?.Instance?.InstanceId == instanceId)
            {
                var pos  = BoardCoordinates.DomainPosition(i, _bottomPlayer);
                var card = state.Board.GetAt(pos);
                if (card != null) cv.Bind(card);
                break;
            }
        }
    }

    // ── Hand helpers ──────────────────────────────────────────────────────────

    private void RefreshHand()
    {
        // Clear existing
        foreach (var child in _handAreaSlot.GetChildren())
            child.QueueFree();

        var state        = GameManager.Instance.State;
        var activePlayer = state.GetPlayer(state.CurrentPlayer);

        // Active player's hand (revealed) — DEC-UI-005: opponent hand shows only count in HUD
        foreach (var card in activePlayer.Hand)
        {
            var view = _cardViewScene.Instantiate<CardView>();
            view.IsHandCard = true;
            view.CustomMinimumSize = new Vector2(UITheme.CardWidthHand, UITheme.CardHeightHand);
            _handAreaSlot.AddChild(view);
            view.Bind(card);

            // Wire hand card click to selection controller
            var captured = card;
            view.CardClicked += _ => _selection.OnHandCardClicked(captured);
        }
    }

    // ── HUD helpers ───────────────────────────────────────────────────────────

    private void RefreshHuds()
    {
        var state    = GameManager.Instance.State;
        var active   = state.GetPlayer(state.CurrentPlayer);
        var opponent = state.GetOpponent(state.CurrentPlayer);

        _opponentHud.Refresh(opponent, isOpponent: true);
        _activeHud.Refresh(active,    isOpponent: false);
    }

    // ── Utilities ─────────────────────────────────────────────────────────────

    private static string PlayerLabel(PlayerId id) =>
        id == PlayerId.Player1 ? "Jogador 1" : "Jogador 2";
}
