using Godot;
using CardGame.Core.Commands;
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
    private PlayerHUD    _opponentHud       = null!;
    private PlayerHUD    _activeHud         = null!;
    private BattleLog    _battleLog         = null!;
    private ActionPanel  _actionPanel       = null!;

    // ── Overlay components (created in code, added after MainVBox) ────────────
    private HotSeatOverlay    _hotSeatOverlay    = null!;
    private FusionPreview     _fusionPreview     = null!;
    private PendingChoicePanel _pendingChoicePanel = null!;
    private CardDetailsPanel  _cardDetailsPanel  = null!;
    private GameEndPanel      _gameEndPanel      = null!;
    private SurrenderConfirmPanel _surrenderConfirm = null!;
    private AnimationQueue    _animations        = null!;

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

        // Board background art (issue #30); without the image the flat ColorRect stays
        AddBackgroundArt(GetNode<Control>("Background"), "board");

        // Grid spacing
        _boardContainer.AddThemeConstantOverride("h_separation", UITheme.Gutter / 2);
        _boardContainer.AddThemeConstantOverride("v_separation", UITheme.Gutter / 2);

        // Load component scenes
        _cardViewScene    = GD.Load<PackedScene>("res://scenes/components/CardView.tscn");
        _boardCellScene   = GD.Load<PackedScene>("res://scenes/components/BoardCell.tscn");
        _playerHudScene   = GD.Load<PackedScene>("res://scenes/components/PlayerHUD.tscn");
        _battleLogScene   = GD.Load<PackedScene>("res://scenes/components/BattleLog.tscn");
        _actionPanelScene = GD.Load<PackedScene>("res://scenes/components/ActionPanel.tscn");

        // ── Instantiate base components ───────────────────────────────────────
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
        _actionPanel.FusionRequested += _selection.BeginFusion;

        // ── Create overlay components (added after MainVBox → renders on top) ──
        _hotSeatOverlay = new HotSeatOverlay();
        AddChild(_hotSeatOverlay);
        _hotSeatOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _hotSeatOverlay.ReadyConfirmed += OnHotSeatReady;

        _fusionPreview = new FusionPreview();
        AddChild(_fusionPreview);
        _fusionPreview.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _fusionPreview.FusionConfirmed += OnFusionConfirmed;

        // Floating panel anchored to top-right corner
        _pendingChoicePanel = new PendingChoicePanel();
        AddChild(_pendingChoicePanel);
        _pendingChoicePanel.SetAnchor(Side.Left,   1.0f);
        _pendingChoicePanel.SetAnchor(Side.Right,  1.0f);
        _pendingChoicePanel.SetAnchor(Side.Top,    0.0f);
        _pendingChoicePanel.SetAnchor(Side.Bottom, 0.0f);
        _pendingChoicePanel.OffsetLeft   = -340;
        _pendingChoicePanel.OffsetRight  = -10;
        _pendingChoicePanel.OffsetTop    = 90;
        _pendingChoicePanel.OffsetBottom = 190;

        _gameEndPanel = new GameEndPanel();
        AddChild(_gameEndPanel);
        _gameEndPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _gameEndPanel.MainMenuRequested += OnMainMenuRequested;

        _cardDetailsPanel = new CardDetailsPanel();
        AddChild(_cardDetailsPanel);
        _cardDetailsPanel.SetAnchor(Side.Left,   0.0f);
        _cardDetailsPanel.SetAnchor(Side.Right,  0.0f);
        _cardDetailsPanel.SetAnchor(Side.Top,    0.0f);
        _cardDetailsPanel.SetAnchor(Side.Bottom, 0.0f);
        _cardDetailsPanel.OffsetLeft   = 10;
        _cardDetailsPanel.OffsetRight  = 260;
        _cardDetailsPanel.OffsetTop    = 200;
        _cardDetailsPanel.OffsetBottom = 640;   // room for the illustration (issue #30)

        // DEC-GAM-001: surrender confirmation, on top of everything except the end screen
        _surrenderConfirm = new SurrenderConfirmPanel();
        AddChild(_surrenderConfirm);
        _surrenderConfirm.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _surrenderConfirm.SurrenderConfirmed += OnSurrenderConfirmed;
        _actionPanel.SurrenderRequested += () =>
            _surrenderConfirm.Present(GameManager.Instance.State.CurrentPlayer);
        MoveChild(_gameEndPanel, -1);

        // DEC-UI-012: animation queue on top of everything; while it plays it takes every click
        _animations = new AnimationQueue();
        AddChild(_animations);
        _animations.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // ── Wire SelectionController C# events ────────────────────────────────
        _selection.FusionCommandReady           += ShowFusionPreview;
        _selection.SelectTargetCommandReady     += OnSelectTargetCommandReady;
        _selection.PendingChoiceProgressChanged += (s, r) => _pendingChoicePanel.UpdateProgress(s, r);
        _selection.SelectionChanged             += card => { if (card != null) _cardDetailsPanel.Present(card); else _cardDetailsPanel.Clear(); };
        _selection.FusionDestinationChosen      += SendFusion;
        _selection.InstructionChanged           += text =>
        {
            if (text is null) _actionPanel.ClearFeedback();
            else _actionPanel.ShowFeedback(text, UITheme.TextSecondary);
        };
        _selection.HandCardMarked               += MarkHandCard;
        // KI-017: a rejected command never changes the board; the player sees the reason (UI_INTERACTIONS §12)
        _selection.CommandRejected              += error =>
            _actionPanel.ShowFeedback(CommandMessages.ToPortuguese(error), UITheme.TextHpLow);
        _pendingChoicePanel.ConfirmRequested    += _selection.CommitPendingChoice;

        // ── Subscribe and render ───────────────────────────────────────────────
        GameManager.Instance.EventsDispatched += OnEventsDispatched;

        RefreshHuds();
        RefreshBoard();
        RefreshHand();

        var state = GameManager.Instance.State;
        _battleLog.AddEntry(
            $"Turno {state.TurnNumber} — {PlayerLabel(state.CurrentPlayer)} começa.",
            UITheme.LogEvent);
        if (PlaytestLog.CurrentPath is { } logPath)
            _battleLog.AddEntry($"Log da partida: {logPath}", UITheme.TextMuted);

        // Check for any pending ability choice at game start
        CheckPendingChoice();
    }

    public override void _ExitTree()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.EventsDispatched -= OnEventsDispatched;
    }

    // ── Event processing ──────────────────────────────────────────────────────

    /// <summary>
    /// DEC-UI-012: each Core event becomes a step of the animation queue, played in order; the
    /// pending-choice check runs after the batch. Events arriving while an animation plays wait
    /// in the queue, so the Hot Seat overlay (TurnStartedEvent) appears only after them.
    /// </summary>
    private void OnEventsDispatched(IReadOnlyList<GameEvent> events)
    {
        foreach (var ev in events)
        {
            var captured = ev;
            _animations.Enqueue(new AnimationStep
            {
                Name    = ev.GetType().Name,
                Start   = () => ProcessEvent(captured),
                Animate = AnimationFor(captured),
            });
        }

        _animations.Enqueue(new AnimationStep { Name = "CheckPendingChoice", Start = CheckPendingChoice });
    }

    /// <summary>
    /// Animation of an event, played after its immediate UI update. Phase 2 (issue #32) only builds
    /// the queue: no event has an animation yet; Phases 3–4 fill this in.
    /// </summary>
    private Func<Tween?>? AnimationFor(GameEvent ev) => null;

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

            case CardAttackedEvent e:
                // KI-006 (F6): combat damage has no per-unit event — re-render both sides.
                // Destroyed units are already off the board here; CardDestroyedEvent clears them.
                UpdateBoardCardAt(e.AttackerPosition);
                UpdateBoardCardAt(e.TargetPosition);
                _battleLog.AddEntry($"Ataque de {e.AttackerPosition} em {e.TargetPosition}.", UITheme.LogDamage);
                break;

            case DamageDealtToPlayerEvent e:
                RefreshHuds();
                _battleLog.AddEntry(
                    $"{PlayerLabel(e.Target)} recebeu {e.Amount} de dano. HP: {e.RemainingHp}.",
                    UITheme.LogDamage);
                break;

            case CardDrawnEvent:
                RefreshHand();
                RefreshHuds(); // deck count
                break;

            case TurnStartedEvent e:
                // Update perspective and clear previous player's hand before showing overlay (DEC-UI-005)
                _bottomPlayer = e.ActivePlayer;
                _selection.Cancel();
                _actionPanel.ClearFeedback();
                RebuildBoardPerspective();
                ClearHandArea();
                RefreshHuds();
                _hotSeatOverlay.ShowForPlayer(e.ActivePlayer, CardArt.FactionOf(state.GetPlayer(e.ActivePlayer)));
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
                _battleLog.AddEntry($"{AbilityNames.Get(e.AbilityId)} ativado.", UITheme.LogAbility);
                break;

            case CardDiscardedEvent or CardDiscardedByAbilityEvent:
                RefreshHand();
                _battleLog.AddEntry("Carta descartada.", UITheme.LogEvent);
                break;

            case PlayerSurrenderedEvent e:
                _battleLog.AddEntry($"{PlayerLabel(e.Player)} desistiu.", UITheme.LogEvent);
                break;

            case GameEndedEvent e:
                _selection.Cancel();
                _battleLog.AddEntry($"Fim de jogo! {e.Result}", UITheme.LogAbility);
                _gameEndPanel.Present(e.Result);
                break;
        }
    }

    // ── Overlay handlers ──────────────────────────────────────────────────────

    private void OnHotSeatReady()
    {
        _hotSeatOverlay.Hide();
        RefreshHand();
    }

    private void ShowFusionPreview(FuseCommand cmd)
    {
        var validation = GameManager.Instance.PreviewFusion(cmd);
        var hint = IsHandHandFusion(cmd) ? "Após confirmar, clique no destino na retaguarda."
                 : SelectionController.IsBoardBoard(cmd) ? "Após confirmar, clique na posição de um dos materiais."
                 : null;
        _fusionPreview.Present(cmd, validation, hint);
    }

    private void OnFusionConfirmed(FuseCommand cmd)
    {
        // DEC-UI-009 / DEC-UI-010: hand+hand and board+board are previewed with a provisional
        // destination; the player picks the real destination after confirming.
        if (IsHandHandFusion(cmd) || SelectionController.IsBoardBoard(cmd))
            _selection.BeginFusionDestination(cmd);
        else
            SendFusion(cmd);
    }

    private void SendFusion(FuseCommand cmd)
    {
        var result = GameManager.Instance.Send(cmd);
        if (!result.IsSuccess)
            _actionPanel.ShowFeedback(FusionMessages.ToPortuguese(result.Error), UITheme.TextHpLow);
    }

    private static bool IsHandHandFusion(FuseCommand cmd) =>
        cmd.Material1.BoardPosition is null && cmd.Material2.BoardPosition is null;

    /// <summary>Marks one hand card (selected / fusion material) and resets the others.</summary>
    private void MarkHandCard(CardInstance? card, CardVisualState visual)
    {
        foreach (var child in _handAreaSlot.GetChildren())
        {
            if (child is CardView view && !view.IsQueuedForDeletion())
                view.SetVisualState(card != null && view.Instance?.InstanceId == card.InstanceId
                    ? visual
                    : CardVisualState.Normal);
        }
    }

    private void OnSelectTargetCommandReady(SelectTargetCommand cmd)
    {
        var result = GameManager.Instance.Send(cmd);
        if (!result.IsSuccess)
        {
            _actionPanel.ShowFeedback(CommandMessages.ToPortuguese(result.Error), UITheme.TextHpLow);
            CheckPendingChoice();
        }
        // On success: OnEventsDispatched → CheckPendingChoice hides the panel
    }

    private void OnSurrenderConfirmed()
    {
        var result = GameManager.Instance.Send(new SurrenderCommand(GameManager.Instance.State.CurrentPlayer));
        if (!result.IsSuccess)
            _actionPanel.ShowFeedback(CommandMessages.ToPortuguese(result.Error), UITheme.TextHpLow);
    }

    private void OnMainMenuRequested()
    {
        GameManager.Instance.ClearSubscriptions();
        GetTree().ChangeSceneToFile("res://scenes/MainMenu.tscn");
    }

    // ── Pending choice ────────────────────────────────────────────────────────

    private void CheckPendingChoice()
    {
        var state = GameManager.Instance.State;
        if (state.PendingChoice is { } choice)
        {
            if (choice.ValidTargets.Count == 0)
            {
                // Auto-resolve when no valid targets exist (DEC-ABL-002)
                GameManager.Instance.Send(new SelectTargetCommand(choice.ActivePlayer, []));
            }
            else if (!_selection.IsInPendingChoiceMode)
            {
                // Only initialize selection once; re-entry would reset the in-progress target list
                _pendingChoicePanel.Present(choice);
                _selection.BeginPendingChoice(choice);
            }
        }
        else
        {
            _pendingChoicePanel.Hide();
            _selection.ReleaseResolvedPendingChoice();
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
        for (int i = 0; i < BoardCoordinates.TotalCells; i++)
            _cells[i].SetDomainPos(BoardCoordinates.DomainPosition(i, _bottomPlayer));

        RefreshBoard();
    }

    /// <summary>Re-binds the CardView at a domain position to the current Core state (if a unit is there).</summary>
    private void UpdateBoardCardAt(BoardPosition pos)
    {
        var card = GameManager.Instance.State.Board.GetAt(pos);
        var cv   = _cells[BoardCoordinates.CellIndex(pos, _bottomPlayer)].GetCardView();
        if (card != null && cv?.Instance?.InstanceId == card.InstanceId)
            cv.Bind(card);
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

    private void ClearHandArea()
    {
        foreach (var child in _handAreaSlot.GetChildren())
            child.QueueFree();
    }

    private void RefreshHand()
    {
        ClearHandArea();

        var state        = GameManager.Instance.State;
        var activePlayer = state.GetPlayer(state.CurrentPlayer);

        foreach (var card in activePlayer.Hand)
        {
            var view = _cardViewScene.Instantiate<CardView>();
            view.IsHandCard = true;
            view.CustomMinimumSize = new Vector2(UITheme.CardWidthHand, UITheme.CardHeightHand);
            _handAreaSlot.AddChild(view);
            view.Bind(card);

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

    /// <summary>Covers a background node with bg_{name} art, slightly darkened; no-op if the image is missing.</summary>
    public static void AddBackgroundArt(Control background, string name)
    {
        if (CardArt.Background(name) is not { } texture) return;
        var art = new TextureRect
        {
            Texture     = texture,
            ExpandMode  = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            Modulate    = new Color(0.8f, 0.8f, 0.8f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        art.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        background.AddChild(art);
    }

    private static string PlayerLabel(PlayerId id) =>
        id == PlayerId.Player1 ? "Jogador 1" : "Jogador 2";
}
