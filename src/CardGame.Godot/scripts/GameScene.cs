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
    private BoardAnimator     _animator          = null!;
    private readonly List<Guid> _drawnThisTurn   = new();   // drawn at turn start, animated after "Estou pronto"
    private Guid?             _abilitySource;            // ability being resolved (element of its damage effect)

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
        _cardDetailsPanel.OffsetRight  = 290;
        _cardDetailsPanel.OffsetTop    = 200;
        _cardDetailsPanel.OffsetBottom = 810;   // whole 2:3 illustration + texts, above the P1 HUD (issue #40)

        // DEC-GAM-001: surrender confirmation, on top of everything except the end screen
        _surrenderConfirm = new SurrenderConfirmPanel();
        AddChild(_surrenderConfirm);
        _surrenderConfirm.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _surrenderConfirm.SurrenderConfirmed += OnSurrenderConfirmed;
        _actionPanel.SurrenderRequested += () =>
            _surrenderConfirm.Present(GameManager.Instance.State.CurrentPlayer);
        MoveChild(_gameEndPanel, -1);

        // Phase 3 (issue #34): click-through layer for effects, numbers and ghosts, above raised cards
        var fxLayer = new Control { Name = "FxLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = 20 };
        AddChild(fxLayer);
        fxLayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _animator = new BoardAnimator(fxLayer);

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
            _animations.Enqueue(StepFor(ev));

        _animations.Enqueue(new AnimationStep { Name = "CheckPendingChoice", Start = CheckPendingChoice });
    }

    /// <summary>
    /// Queue step of one event. Phase 3 (issue #34) animates the actions, Phase 4 (issue #36) the
    /// abilities and states; any other event is an instant step (ProcessEvent). Each step's Start/Finish alone leave the UI in the
    /// Core's final state, so an instant (speed 0) or skipped step ends exactly like an animated one.
    /// </summary>
    private AnimationStep StepFor(GameEvent ev)
    {
        var state = GameManager.Instance.State;
        var name  = ev.GetType().Name;

        switch (ev)
        {
            case CardSummonedEvent e:
            {
                Vector2? from = null;
                CardView? view = null;
                return new AnimationStep
                {
                    Name  = name,
                    Start = () =>
                    {
                        from = HandViewOf(e.InstanceId)?.GlobalPosition;
                        _selection.Cancel();
                        var card = state.Board.GetAt(e.Position);
                        if (card != null) view = PlaceCardOnBoard(card, e.Position);
                        RefreshHand();
                        RefreshHuds();
                        _battleLog.AddEntry($"Carta invocada em {e.Position}.", UITheme.LogEvent);
                    },
                    Animate = () => view is null ? null : _animator.Summon(view, from),
                    Finish  = () => CellAt(e.Position).ResetCardLayout(),
                };
            }

            case CardMovedEvent e:
            {
                CardView? view = null;
                var offset = Vector2.Zero;
                return new AnimationStep
                {
                    Name  = name,
                    Start = () =>
                    {
                        _selection.Cancel();
                        offset = CellAt(e.From).GlobalPosition - CellAt(e.To).GlobalPosition;
                        CellAt(e.From).ClearCard();
                        var card = state.Board.GetAt(e.To);
                        if (card != null) view = PlaceCardOnBoard(card, e.To);
                        _battleLog.AddEntry($"Carta moveu para {e.To}.", UITheme.LogEvent);
                    },
                    Animate = () => view is null ? null : _animator.Move(view, offset),
                    Finish  = () => CellAt(e.To).ResetCardLayout(),
                };
            }

            case CardAttackedEvent e:
            {
                // KI-006 (F6): combat damage has no per-unit event — both sides are re-rendered from
                // the Core at the hit (or in Finish). Destroyed units stay drawn until CardDestroyedEvent.
                CardView? attacker = null, target = null;
                int attackerBefore = 0, targetBefore = 0;
                return new AnimationStep
                {
                    Name  = name,
                    Start = () =>
                    {
                        attacker = CellAt(e.AttackerPosition).GetCardView();
                        target   = CellAt(e.TargetPosition).GetCardView();
                        attackerBefore = attacker?.ShownPower ?? 0;
                        targetBefore   = target?.ShownPower ?? 0;
                        _battleLog.AddEntry($"Ataque de {e.AttackerPosition} em {e.TargetPosition}.", UITheme.LogDamage);
                    },
                    Animate = () =>
                    {
                        int attackerLost = attackerBefore - PowerAfter(attacker, e.AttackerPosition);
                        int targetLost   = targetBefore   - PowerAfter(target,   e.TargetPosition);
                        var targetCenter   = CellAt(e.TargetPosition).GetGlobalRect().GetCenter();
                        var attackerCenter = CellAt(e.AttackerPosition).GetGlobalRect().GetCenter();
                        var size = CellAt(e.TargetPosition).Size.X;
                        return _animator.Attack(attacker, CellAt(e.AttackerPosition), CellAt(e.TargetPosition),
                            impact: () =>
                            {
                                _animator.Effect("slash",  targetCenter, size * 1.4f, 0.35f);
                                _animator.Effect("impact", targetCenter, size * 1.1f, 0.4f);
                                if (target is not null)
                                {
                                    UpdateBoardCardAt(e.TargetPosition);
                                    _animator.Shake(target);
                                    if (targetLost > 0) _animator.FloatingText($"-{targetLost}", UITheme.LogDamage, targetCenter);
                                }
                            },
                            retaliation: target is not null && attackerLost > 0
                                ? () =>
                                {
                                    UpdateBoardCardAt(e.AttackerPosition);
                                    _animator.Effect("impact", attackerCenter, size * 0.9f, 0.35f);
                                    if (attacker is not null) _animator.Shake(attacker);
                                    _animator.FloatingText($"-{attackerLost}", UITheme.LogDamage, attackerCenter);
                                }
                                : null);
                    },
                    Finish = () =>
                    {
                        UpdateBoardCardAt(e.AttackerPosition);
                        UpdateBoardCardAt(e.TargetPosition);
                        CellAt(e.AttackerPosition).ResetCardLayout();
                        CellAt(e.TargetPosition).ResetCardLayout();
                    },
                };
            }

            case CardDestroyedEvent e:
            {
                CardView? view = null;
                return new AnimationStep
                {
                    Name  = name,
                    Start = () =>
                    {
                        _selection.Cancel();
                        view = CellAt(e.Position).GetCardView();
                        _battleLog.AddEntry($"Carta destruída em {e.Position}.", UITheme.LogDamage);
                    },
                    Animate = () => view is null ? null
                        : _animator.Destroy(view, CellAt(e.Position).GetGlobalRect().GetCenter()),
                    Finish  = () => CellAt(e.Position).ClearCard(),
                };
            }

            case DamageDealtToPlayerEvent e:
                return new AnimationStep
                {
                    Name  = name,
                    Start = () =>
                    {
                        RefreshHuds();
                        _battleLog.AddEntry(
                            $"{PlayerLabel(e.Target)} recebeu {e.Amount} de dano. HP: {e.RemainingHp}.",
                            UITheme.LogDamage);
                    },
                    Animate = () =>
                    {
                        var hud = e.Target == state.CurrentPlayer ? _activeHud : _opponentHud;
                        return _animator.PlayerHit(hud, hud.HpCenter, e.Amount);
                    },
                };

            // ── Phase 4 (issue #36): abilities and states ─────────────────────────
            case AbilityTriggeredEvent e:
            {
                BoardCell? cell = null;
                return new AnimationStep
                {
                    Name  = name,
                    Start = () =>
                    {
                        _abilitySource = e.SourceInstanceId;
                        cell = CellOf(e.SourceInstanceId);
                        _battleLog.AddEntry($"{AbilityTexts.Name(e.AbilityId)} ativado.", UITheme.LogAbility);
                    },
                    Animate = () => cell?.GetCardView() is { } view
                        ? _animator.AbilityTriggered(view, cell.GetGlobalRect().GetCenter(), AbilityTexts.Name(e.AbilityId))
                        : null,
                    Finish = () => cell?.ResetCardLayout(),
                };
            }

            case TargetSelectedEvent e:
                return new AnimationStep { Name = name, Start = () => _abilitySource = e.AbilitySourceId };

            case UnitStunnedEvent e:
            {
                BoardCell? cell = null;
                return new AnimationStep
                {
                    Name  = name,
                    Start = () =>
                    {
                        UpdateBoardCard(e.InstanceId);
                        cell = CellOf(e.InstanceId);
                        _battleLog.AddEntry("Unidade atordoada.", UITheme.LogAbility);
                    },
                    Animate = () => cell?.GetCardView() is { } view
                        ? _animator.Stun(view, cell.GetGlobalRect().GetCenter())
                        : null,
                    Finish = () => cell?.ResetCardLayout(),
                };
            }

            case UnitHealedEvent e:
            {
                BoardCell? cell = null;
                return new AnimationStep
                {
                    Name  = name,
                    Start = () =>
                    {
                        cell = CellOf(e.InstanceId);
                        _battleLog.AddEntry($"Cura aplicada. Dano acumulado: {e.NewAccumulatedDamage}.", UITheme.LogHeal);
                    },
                    Animate = () => cell is null ? null
                        : _animator.Burst(cell.GetCardView(), cell.GetGlobalRect().GetCenter(), cell.Size.X,
                            "heal", null, $"+{e.Amount}", UITheme.LogHeal, shake: false,
                            hit: () => UpdateBoardCard(e.InstanceId), BoardAnimator.HealTime),
                    Finish = () =>
                    {
                        UpdateBoardCard(e.InstanceId);
                        cell?.ResetCardLayout();
                    },
                };
            }

            case AbilityDamageDealtEvent e:
            {
                BoardCell? cell = null;
                var fx = "impact";
                return new AnimationStep
                {
                    Name  = name,
                    Start = () =>
                    {
                        cell = CellOf(e.TargetInstanceId);
                        // The event has no source: use the element of the ability being resolved
                        if (_abilitySource is { } src && DefinitionOf(src) is { } def && def.Elements.Count > 0)
                            fx = BoardAnimator.ElementFx(def.Elements[0]);
                        _battleLog.AddEntry($"Dano de habilidade: {e.Amount}.", UITheme.LogDamage);
                    },
                    Animate = () => cell is null ? null
                        : _animator.Burst(cell.GetCardView(), cell.GetGlobalRect().GetCenter(), cell.Size.X,
                            fx, null, $"-{e.Amount}", UITheme.LogDamage, shake: true,
                            hit: () => UpdateBoardCard(e.TargetInstanceId), BoardAnimator.AbilityTime),
                    Finish = () =>
                    {
                        UpdateBoardCard(e.TargetInstanceId);
                        cell?.ResetCardLayout();
                    },
                };
            }

            case CardFusedEvent e:
            {
                var materials = new List<(Texture2D? Art, Rect2 Rect)>();
                CardView? result = null;
                return new AnimationStep
                {
                    Name  = name,
                    Start = () =>
                    {
                        _selection.Cancel();
                        foreach (var id in new[] { e.Material1InstanceId, e.Material2InstanceId })
                        {
                            var view = CellOf(id)?.GetCardView() ?? HandViewOf(id);
                            if (view?.Instance is { } inst)
                                materials.Add((CardArt.ForCard(inst.Definition), view.GetGlobalRect()));
                        }
                        for (int i = 0; i < BoardCoordinates.TotalCells; i++)
                        {
                            var cv = _cells[i].GetCardView();
                            if (cv?.Instance?.InstanceId == e.Material1InstanceId ||
                                cv?.Instance?.InstanceId == e.Material2InstanceId)
                                _cells[i].ClearCard();
                        }
                        var card = state.Board.GetAt(e.ResultPosition);
                        if (card != null) result = PlaceCardOnBoard(card, e.ResultPosition);
                        RefreshHand();
                        RefreshHuds();
                        _battleLog.AddEntry($"Fusão em {e.ResultPosition}.", UITheme.LogAbility);
                    },
                    Animate = () => result is null ? null
                        : _animator.Fuse(materials, result, CellAt(e.ResultPosition).GetGlobalRect().GetCenter()),
                    Finish = () => CellAt(e.ResultPosition).ResetCardLayout(),
                };
            }

            case CardDiscardedEvent or CardDiscardedByAbilityEvent:
            {
                var (player, instanceId) = ev switch
                {
                    CardDiscardedEvent d => (d.Player, d.InstanceId),
                    CardDiscardedByAbilityEvent d => (d.Player, d.InstanceId),
                    _ => throw new InvalidOperationException(),
                };
                Texture2D? texture = null;
                var rect = new Rect2();
                return new AnimationStep
                {
                    Name  = name,
                    Start = () =>
                    {
                        // The current player's hand is shown; the opponent's is hidden (card back at its HUD)
                        if (player == state.CurrentPlayer && HandViewOf(instanceId) is { Instance: { } inst } view)
                        {
                            texture = CardArt.ForCard(inst.Definition);
                            rect    = view.GetGlobalRect();
                        }
                        else
                        {
                            var hud  = player == state.CurrentPlayer ? _activeHud : _opponentHud;
                            var size = new Vector2(UITheme.CardWidthHand, UITheme.CardHeightHand) * 0.7f;
                            texture  = CardArt.CardBack(CardArt.FactionOf(state.GetPlayer(player)));
                            rect     = new Rect2(hud.HandCenter - size / 2, size);
                        }
                        RefreshHand();
                        RefreshHuds();   // opponent hand count
                        _battleLog.AddEntry("Carta descartada.", UITheme.LogEvent);
                    },
                    Animate = () => _animator.Discard(texture, rect),
                };
            }

            case GameEndedEvent e:
                return new AnimationStep
                {
                    Name  = name,
                    Start = () =>
                    {
                        _selection.Cancel();
                        _battleLog.AddEntry($"Fim de jogo! {e.Result}", UITheme.LogAbility);
                        _gameEndPanel.Present(e.Result);
                    },
                    Animate = () => _animator.GameEnd(_gameEndPanel),
                    Finish  = () => _gameEndPanel.Modulate = new Color(_gameEndPanel.Modulate, 1f),
                };

            default:
                return new AnimationStep { Name = name, Start = () => ProcessEvent(ev) };
        }
    }

    /// <summary>Board cell currently drawing the unit with this instance id (null if not on the board).</summary>
    private BoardCell? CellOf(Guid instanceId)
    {
        foreach (var cell in _cells)
            if (cell.GetCardView()?.Instance?.InstanceId == instanceId)
                return cell;
        return null;
    }

    /// <summary>Definition of a card instance wherever it is (board drawing, hands, graveyards).</summary>
    private CardDefinition? DefinitionOf(Guid instanceId)
    {
        if (CellOf(instanceId)?.GetCardView()?.Instance is { } shown) return shown.Definition;
        var state = GameManager.Instance.State;
        foreach (var player in new[] { state.Player1, state.Player2 })
            foreach (var card in player.Hand.Concat(player.Graveyard).Concat(player.FusionZone))
                if (card.InstanceId == instanceId) return card.Definition;
        return null;
    }

    /// <summary>Power of the unit after the Core resolved everything (0 if it is no longer on its position).</summary>
    private static int PowerAfter(CardView? view, BoardPosition pos)
    {
        var now = GameManager.Instance.State.Board.GetAt(pos);
        return view?.Instance is { } inst && now?.InstanceId == inst.InstanceId ? now.CurrentPower : 0;
    }

    private BoardCell CellAt(BoardPosition pos) => _cells[BoardCoordinates.CellIndex(pos, _bottomPlayer)];

    private CardView? HandViewOf(Guid instanceId)
    {
        foreach (var child in _handAreaSlot.GetChildren())
            if (child is CardView view && !view.IsQueuedForDeletion() && view.Instance?.InstanceId == instanceId)
                return view;
        return null;
    }

    private void ProcessEvent(GameEvent ev)
    {
        var state = GameManager.Instance.State;

        switch (ev)
        {
            case CardDrawnEvent e:
                // The draw animation plays after "Estou pronto" (behind the Hot Seat overlay it would be hidden).
                // Turn-start draws arrive before TurnStartedEvent, so the player is not yet the current one.
                _drawnThisTurn.Add(e.InstanceId);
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
                // The Core emits the next player's CardDrawnEvents before TurnStartedEvent: reset here
                _drawnThisTurn.Clear();
                _battleLog.AddEntry("Turno encerrado.", UITheme.LogEvent);
                break;

            case StunExpiredEvent e:
                UpdateBoardCard(e.InstanceId);   // the stun ring goes away with the re-render
                _battleLog.AddEntry("Atordoamento expirou.", UITheme.LogEvent);
                break;

            case PlayerSurrenderedEvent e:
                _battleLog.AddEntry($"{PlayerLabel(e.Player)} desistiu.", UITheme.LogEvent);
                break;
        }
    }

    // ── Overlay handlers ──────────────────────────────────────────────────────

    private void OnHotSeatReady()
    {
        _hotSeatOverlay.Hide();
        RefreshHand();
        var state = GameManager.Instance.State;

        // Phase 4 (issue #36): "Turno N — Jogador X" banner, then the draw
        var banner = $"Turno {state.TurnNumber} — {PlayerLabel(state.CurrentPlayer)}";
        PlaytestLog.Line("ANIM", $"faixa \"{banner}\"");

        // Phase 3 (issue #34): the cards drawn at the start of this turn fly in from the deck
        var drawn = _drawnThisTurn.ToHashSet();
        _drawnThisTurn.Clear();
        var views = _handAreaSlot.GetChildren().OfType<CardView>()
            .Where(v => !v.IsQueuedForDeletion() && v.Instance is { } i && drawn.Contains(i.InstanceId))
            .ToList();
        if (!AnimationSettings.Instant)   // hidden behind the banner; the draw step's Finish shows them
            foreach (var v in views) v.Modulate = new Color(v.Modulate, 0f);

        _animations.Enqueue(new AnimationStep { Name = "Turno", Animate = () => _animator.TurnBanner(banner) });
        if (views.Count == 0) return;
        _animations.Enqueue(new AnimationStep
        {
            Name    = "Compra",
            Animate = () => _animator.Draw(views, _activeHud.DeckRect,
                CardArt.CardBack(CardArt.FactionOf(state.GetPlayer(state.CurrentPlayer)))),
            Finish  = () =>
            {
                foreach (var v in views)
                    if (IsInstanceValid(v)) v.Modulate = new Color(v.Modulate, 1f);
            },
        });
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

    private CardView PlaceCardOnBoard(CardInstance card, BoardPosition pos)
    {
        var idx = BoardCoordinates.CellIndex(pos, _bottomPlayer);
        return PlaceCardOnBoardAt(card, idx);
    }

    private CardView PlaceCardOnBoardAt(CardInstance card, int cellIndex)
    {
        var view = _cardViewScene.Instantiate<CardView>();
        view.IsHandCard = false;
        _cells[cellIndex].PlaceCard(view);
        view.Bind(card);
        return view;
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
