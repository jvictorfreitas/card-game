using CardGame.Core.Commands;
using CardGame.Core.Domain;
using CardGame.Core.Services;
using CardGame.Godot.Components;

namespace CardGame.Godot.UI;

/// <summary>
/// Pure C# state machine for board selection (UI_INTERACTIONS.md §4–6).
///
/// Modes:
///   Idle → HandCardSelected (summon targets) → Idle
///   Idle → BoardCardSelected (move=green, attack=red) → Idle
///   Idle → FusionFirstMaterial → FusionAwaitSecond → (FusionCommandReady event) → Idle
///   Idle → PendingChoice → (SelectTargetCommandReady event) → Idle
///
/// Does NOT own any Godot nodes — receives cell/hand click callbacks.
/// </summary>
public sealed class SelectionController
{
    // ── State ──────────────────────────────────────────────────────────────────

    private enum Mode
    {
        Idle,
        HandCardSelected,
        BoardCardSelected,
        FusionFirstMaterial,
        FusionAwaitSecond,
        FusionAwaitDestination,
        PendingChoice,
    }

    private Mode _mode = Mode.Idle;

    // Summon / board selection
    private CardInstance?    _selectedHandCard;
    private BoardPosition?   _selectedBoardPos;

    // Fusion selection
    private CardInstance?  _fusionMat1Card;
    private BoardPosition? _fusionMat1Pos; // null = material comes from hand
    private CardInstance?  _fusionMat2Card;
    private BoardPosition? _fusionMat2Pos; // null = material comes from hand

    // Hand+hand fusion confirmed in the preview, waiting for the destination click (DEC-UI-009)
    private FuseCommand? _pendingFusion;

    // Pending ability choice
    private PendingChoice?  _pendingChoice;
    private readonly List<Guid> _selectedTargets = new();

    private readonly BoardCell[] _cells;

    // ── C# events ─────────────────────────────────────────────────────────────

    /// <summary>Raised when both fusion materials have been selected. GameScene shows FusionPreview.</summary>
    public event Action<FuseCommand>? FusionCommandReady;

    /// <summary>Raised after each pending-choice target click with current progress (selected, required).</summary>
    public event Action<int, int>? PendingChoiceProgressChanged;

    /// <summary>Raised when all required targets are selected. GameScene sends the command.</summary>
    public event Action<SelectTargetCommand>? SelectTargetCommandReady;

    /// <summary>Raised when the selected card changes (or is cleared). Used to update DetailPanel.</summary>
    public event Action<CardInstance?>? SelectionChanged;

    /// <summary>Raised when the hand+hand fusion destination is chosen. GameScene sends the command (Core revalidates).</summary>
    public event Action<FuseCommand>? FusionDestinationChosen;

    /// <summary>Step-by-step instruction for the current mode (null = none). Shown in the ActionPanel.</summary>
    public event Action<string?>? InstructionChanged;

    /// <summary>A command sent from a board click was rejected by the Core (KI-017). Carries the Core's reason.</summary>
    public event Action<string?>? CommandRejected;

    /// <summary>Hand card to mark (Selected / FusionMaterial), or null to clear the hand marks.</summary>
    public event Action<CardInstance?, CardVisualState>? HandCardMarked;

    // ── Constructor ───────────────────────────────────────────────────────────

    public SelectionController(BoardCell[] cells) => _cells = cells;

    public bool IsIdle => _mode == Mode.Idle;
    public bool IsInPendingChoiceMode => _mode == Mode.PendingChoice;

    // ── Public entry points (traced wrappers — F1 instrumentation, behavior-neutral) ──

    /// <summary>Called when a hand card is clicked.</summary>
    public void OnHandCardClicked(CardInstance card) =>
        Traced($"HandClick card={InteractionTrace.Id(card.InstanceId)}", () => OnHandCardClickedImpl(card));

    /// <summary>Called when a board cell is clicked.</summary>
    public void OnCellClicked(BoardCell cell) =>
        Traced($"CellClick pos={InteractionTrace.Pos(cell.DomainPos)} highlight={cell.CurrentHighlight}",
               () => OnCellClickedImpl(cell));

    /// <summary>Resets to Idle and clears all cell highlights. Blocked while pending choice has valid targets.</summary>
    public void Cancel() => Traced("Cancel", CancelImpl);

    /// <summary>Enters fusion material selection mode (DEC-UI-008).</summary>
    public void BeginFusion() => Traced("BeginFusion", BeginFusionImpl);

    /// <summary>Enters pending-choice mode and highlights valid targets.</summary>
    public void BeginPendingChoice(PendingChoice choice) =>
        Traced($"BeginPendingChoice ability={choice.AbilityId}", () => BeginPendingChoiceImpl(choice));

    /// <summary>Sends the pending target command. Called when the player clicks "Confirmar Seleção".</summary>
    public void CommitPendingChoice() => Traced("CommitPendingChoice", CommitPendingChoiceImpl);

    /// <summary>
    /// The Core is the source of truth: when it has no pending choice, leave PendingChoice mode.
    /// Normally the UI leaves it on commit; this covers choices resolved by a command sent elsewhere
    /// (e.g. the E2E match replay).
    /// </summary>
    public void ReleaseResolvedPendingChoice()
    {
        if (_mode != Mode.PendingChoice) return;
        Traced("ReleaseResolvedPendingChoice", () =>
        {
            _pendingChoice = null;
            CancelImpl();
        });
    }

    /// <summary>After a hand+hand preview is confirmed: player picks the back-row destination (DEC-UI-009).</summary>
    public void BeginFusionDestination(FuseCommand previewed) =>
        Traced("BeginFusionDestination", () => BeginFusionDestinationImpl(previewed));

    private void Traced(string operation, Action body)
    {
        if (!InteractionTrace.Enabled)
        {
            body();
            return;
        }

        var before = _mode;
        try
        {
            body();
        }
        finally
        {
            InteractionTrace.Mode(operation, before.ToString(), _mode.ToString(), DescribeSelection());
        }
    }

    private string DescribeSelection()
    {
        var state = GameManager.Instance.State;
        return $"turn={state.TurnNumber} active={state.CurrentPlayer} " +
               $"hand={(_selectedHandCard is null ? "-" : InteractionTrace.Id(_selectedHandCard.InstanceId))} " +
               $"board={(_selectedBoardPos is null ? "-" : InteractionTrace.Pos(_selectedBoardPos))} " +
               $"m1={(_fusionMat1Card is null ? "-" : InteractionTrace.Id(_fusionMat1Card.InstanceId) + "@" + InteractionTrace.Pos(_fusionMat1Pos))} " +
               $"m2={(_fusionMat2Card is null ? "-" : InteractionTrace.Id(_fusionMat2Card.InstanceId) + "@" + InteractionTrace.Pos(_fusionMat2Pos))} " +
               $"pendingTargets={_selectedTargets.Count}/{_pendingChoice?.RequiredCount.ToString() ?? "-"}";
    }

    // ── Implementations ──────────────────────────────────────────────────────

    /// <summary>Called when a hand card is clicked.</summary>
    private void OnHandCardClickedImpl(CardInstance card)
    {
        // P2 (KI-004 C2): a mandatory pending choice owns the interaction (DEC-ABL-003).
        // Hand clicks must not leave PendingChoice mode nor clear its target highlights.
        if (_mode == Mode.PendingChoice) return;

        ClearHighlights();

        switch (_mode)
        {
            case Mode.FusionFirstMaterial:
                _fusionMat1Card = card;
                _fusionMat1Pos  = null; // from hand
                _mode = Mode.FusionAwaitSecond;
                HighlightFusionCandidates();
                HandCardMarked?.Invoke(card, CardVisualState.FusionMaterial);
                InstructionChanged?.Invoke("Fusão: escolha o 2º material (mão ou campo).");
                break;

            case Mode.FusionAwaitSecond:
                if (card == _fusionMat1Card && _fusionMat1Pos is null)
                {
                    // Clicked same hand card again → cancel fusion
                    Cancel();
                }
                else
                {
                    EmitFusionCommand(mat2Card: card, mat2Pos: null);
                }
                break;

            case Mode.HandCardSelected when _selectedHandCard == card:
                // Second click on same card → deselect
                _mode = Mode.Idle;
                _selectedHandCard = null;
                HandCardMarked?.Invoke(null, CardVisualState.Normal);
                SelectionChanged?.Invoke(null);
                break;

            case Mode.FusionAwaitDestination:
                // Destination step: hand clicks are ignored (cancel with "Cancelar")
                HighlightFusionDestinations();
                break;

            default:
                _mode = Mode.HandCardSelected;
                _selectedHandCard = card;
                // KI-017: summon destinations only while the turn's summon/fuse action is available
                var state = GameManager.Instance.State;
                var canSummon = state.GetPlayer(state.CurrentPlayer).SummonOrFuseActionAvailable;
                if (canSummon)
                    foreach (var pos in GameManager.Instance.GetValidSummonPositions())
                        SetHighlightAt(pos, CellHighlight.ValidDestination);
                HandCardMarked?.Invoke(card, CardVisualState.Selected);
                InstructionChanged?.Invoke(canSummon ? null : SummonActionUsedText);
                SelectionChanged?.Invoke(card);
                break;
        }
    }

    /// <summary>Called when a board cell is clicked.</summary>
    private void OnCellClickedImpl(BoardCell cell)
    {
        if (cell.DomainPos is not { } clickedPos) return;

        switch (_mode)
        {
            case Mode.HandCardSelected:
                HandleSummonAttempt(clickedPos);
                break;

            case Mode.BoardCardSelected:
                HandleBoardTargetClicked(cell, clickedPos);
                break;

            case Mode.FusionFirstMaterial:
                HandleFusionFirstFromBoard(cell, clickedPos);
                break;

            case Mode.FusionAwaitSecond:
                HandleFusionSecondFromBoard(cell, clickedPos);
                break;

            case Mode.FusionAwaitDestination:
                HandleFusionDestinationClicked(cell, clickedPos);
                break;

            case Mode.PendingChoice:
                HandlePendingChoiceClick(cell, clickedPos);
                break;

            case Mode.Idle:
                TrySelectBoardCard(cell, clickedPos);
                break;
        }
    }

    /// <summary>Resets to Idle and clears all cell highlights. Blocked while pending choice has valid targets.</summary>
    private void CancelImpl()
    {
        // DEC-ABL-003: cannot cancel out of a pending choice that has valid targets
        if (_mode == Mode.PendingChoice && (_pendingChoice?.ValidTargets.Count ?? 0) > 0)
            return;

        _mode             = Mode.Idle;
        _selectedHandCard = null;
        _selectedBoardPos = null;
        _fusionMat1Card   = null;
        _fusionMat1Pos    = null;
        _fusionMat2Card   = null;
        _fusionMat2Pos    = null;
        _pendingFusion    = null;
        _pendingChoice    = null;
        _selectedTargets.Clear();
        ClearHighlights();
        HandCardMarked?.Invoke(null, CardVisualState.Normal);
        InstructionChanged?.Invoke(null);
        SelectionChanged?.Invoke(null);
    }

    /// <summary>Enters fusion material selection mode. No-op if a pending choice is active.
    /// If a card is already selected, it becomes the first fusion material (DEC-UI-008).</summary>
    private void BeginFusionImpl()
    {
        if (_mode == Mode.PendingChoice && (_pendingChoice?.ValidTargets.Count ?? 0) > 0)
            return;

        switch (_mode)
        {
            case Mode.HandCardSelected when _selectedHandCard != null:
                _fusionMat1Card   = _selectedHandCard;
                _fusionMat1Pos    = null;
                _selectedHandCard = null;
                _selectedBoardPos = null;
                _mode = Mode.FusionAwaitSecond;
                ClearHighlights();
                HighlightFusionCandidates();
                HandCardMarked?.Invoke(_fusionMat1Card, CardVisualState.FusionMaterial);
                InstructionChanged?.Invoke("Fusão: escolha o 2º material (mão ou campo).");
                break;

            case Mode.BoardCardSelected when _selectedBoardPos.HasValue:
                _fusionMat1Card   = GameManager.Instance.State.Board.GetAt(_selectedBoardPos.Value);
                _fusionMat1Pos    = _selectedBoardPos;
                _selectedHandCard = null;
                _selectedBoardPos = null;
                _mode = Mode.FusionAwaitSecond;
                ClearHighlights();
                HighlightFusionCandidates();
                if (_fusionMat1Pos.HasValue)
                    SetHighlightAt(_fusionMat1Pos.Value, CellHighlight.Selected);
                InstructionChanged?.Invoke("Fusão: escolha o 2º material (mão ou campo).");
                break;

            default:
                Cancel();
                _mode = Mode.FusionFirstMaterial;
                HighlightFusionCandidates();
                InstructionChanged?.Invoke("Fusão: escolha o 1º material (mão ou campo).");
                break;
        }
    }

    /// <summary>Enters pending-choice mode and highlights valid targets as PendingTarget.</summary>
    private void BeginPendingChoiceImpl(PendingChoice choice)
    {
        // Don't use Cancel() here — that would be blocked if already in PendingChoice
        _mode             = Mode.PendingChoice;
        _selectedHandCard = null;
        _selectedBoardPos = null;
        _fusionMat1Card   = null;
        _fusionMat1Pos    = null;
        _pendingChoice    = choice;
        _selectedTargets.Clear();

        ClearHighlights();
        foreach (var targetPos in choice.ValidTargets)
            SetHighlightAt(targetPos, CellHighlight.PendingTarget);
    }

    // ── Mode: HandCardSelected ─────────────────────────────────────────────────

    private void HandleSummonAttempt(BoardPosition targetPos)
    {
        var cell = FindCell(targetPos);
        if (cell?.CurrentHighlight != CellHighlight.ValidDestination)
        {
            Cancel();
            return;
        }

        var result = GameManager.Instance.Send(new SummonCommand(
            GameManager.Instance.State.CurrentPlayer,
            _selectedHandCard!.InstanceId,
            targetPos));
        Cancel();
        if (!result.IsSuccess) CommandRejected?.Invoke(result.Error);
    }

    /// <summary>Shown when a hand card is selected after the turn's summon/fuse action was used (KI-017).</summary>
    public const string SummonActionUsedText = "A ação de invocar/fundir já foi usada neste turno.";

    // ── Mode: Idle → BoardCardSelected ────────────────────────────────────────

    private void TrySelectBoardCard(BoardCell cell, BoardPosition pos)
    {
        var state = GameManager.Instance.State;
        var card = state.Board.GetAt(pos);

        if (card is null)
        {
            ClearSelection();
            return;
        }

        if (pos.Player != state.CurrentPlayer)
        {
            // KI-011: enemy units are public (UI_INTERACTIONS §2, §13) — show details, offer no actions.
            ClearSelection();
            cell.SetHighlight(CellHighlight.Selected);
            SelectionChanged?.Invoke(card);
            return;
        }

        ClearHighlights();
        cell.SetHighlight(CellHighlight.Selected);
        _selectedBoardPos = pos;
        _mode = Mode.BoardCardSelected;

        foreach (var dest in GameManager.Instance.GetValidMoveDestinations(pos))
            SetHighlightAt(dest, CellHighlight.ValidDestination);

        // Targets are always shown for planning; they are clickable only when the unit can attack now.
        // Stunned / already-attacked units get the informative AttackPreview (never sends a command).
        var attackHighlight = card.CanAttack && !card.IsStunned
            ? CellHighlight.EnemyTarget
            : CellHighlight.AttackPreview;

        foreach (var target in GameManager.Instance.GetValidAttackTargets(pos))
            SetHighlightAt(target, attackHighlight);

        // KI-006: direct attack — the empty enemy front cell in the attacker's column (UI_INTERACTIONS §7)
        if (GameManager.Instance.IsDirectAttackAvailable(pos))
            SetHighlightAt(DirectAttackCell(pos), attackHighlight);

        SelectionChanged?.Invoke(card);
    }

    private static BoardPosition DirectAttackCell(BoardPosition attackerPos) =>
        new(attackerPos.Player == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1, 1, attackerPos.Column);

    /// <summary>Clears an enemy-detail view or an empty-cell click without touching other modes.</summary>
    private void ClearSelection()
    {
        ClearHighlights();
        SelectionChanged?.Invoke(null);
    }

    // ── Mode: BoardCardSelected ───────────────────────────────────────────────

    private void HandleBoardTargetClicked(BoardCell cell, BoardPosition targetPos)
    {
        CommandResult? result = null;
        switch (cell.CurrentHighlight)
        {
            case CellHighlight.ValidDestination:
                result = GameManager.Instance.Send(new MoveCommand(
                    GameManager.Instance.State.CurrentPlayer,
                    _selectedBoardPos!.Value,
                    targetPos));
                break;

            case CellHighlight.EnemyTarget:
                result = GameManager.Instance.Send(new AttackCommand(
                    GameManager.Instance.State.CurrentPlayer,
                    _selectedBoardPos!.Value,
                    targetPos));
                break;

            case CellHighlight.Selected:
                // Clicked own selected cell → deselect
                break;

            default:
                Cancel();
                TrySelectBoardCard(cell, targetPos);
                return;
        }

        Cancel();
        if (result is { IsSuccess: false }) CommandRejected?.Invoke(result.Error);
    }

    // ── Mode: FusionFirstMaterial ─────────────────────────────────────────────

    private void HandleFusionFirstFromBoard(BoardCell cell, BoardPosition pos)
    {
        var state = GameManager.Instance.State;
        var card  = state.Board.GetAt(pos);
        if (card is null || pos.Player != state.CurrentPlayer) return;

        _fusionMat1Card = card;
        _fusionMat1Pos  = pos;
        _mode = Mode.FusionAwaitSecond;
        HighlightFusionCandidates();
        cell.SetHighlight(CellHighlight.Selected);
        InstructionChanged?.Invoke("Fusão: escolha o 2º material (mão ou campo).");
    }

    // ── Mode: FusionAwaitSecond ───────────────────────────────────────────────

    private void HandleFusionSecondFromBoard(BoardCell cell, BoardPosition pos)
    {
        var state = GameManager.Instance.State;
        var card  = state.Board.GetAt(pos);
        if (card is null || pos.Player != state.CurrentPlayer) return;

        // Clicking the already-selected board material → cancel
        if (_fusionMat1Pos.HasValue && pos == _fusionMat1Pos.Value)
        {
            Cancel();
            return;
        }

        EmitFusionCommand(mat2Card: card, mat2Pos: pos);
    }

    private void EmitFusionCommand(CardInstance? mat2Card, BoardPosition? mat2Pos)
    {
        var state = GameManager.Instance.State;
        var mat1  = new FusionMaterial(_fusionMat1Card!.InstanceId, _fusionMat1Pos);
        var mat2  = new FusionMaterial(mat2Card!.InstanceId, mat2Pos);

        if (_fusionMat1Pos.HasValue)
        {
            // board+hand: target = mat1 board position (only option).
            // board+board (DEC-UI-010): previewed at mat1's position, a valid target; the player
            // chooses between the two material positions after "Confirmar Fusão".
            var cmd = new FuseCommand(state.CurrentPlayer, mat1, mat2, _fusionMat1Pos.Value);
            Cancel();
            FusionCommandReady?.Invoke(cmd);
        }
        else if (mat2Pos.HasValue)
        {
            // hand+board: target = mat2 board position
            var cmd = new FuseCommand(state.CurrentPlayer, mat1, mat2, mat2Pos.Value);
            Cancel();
            FusionCommandReady?.Invoke(cmd);
        }
        else
        {
            // hand+hand (DEC-UI-009): preview first, validated with the first free back-row
            // position (columns 0 → 4). With no free position the preview shows the fusion as
            // invalid (Core: target occupied). The destination is chosen after "Confirmar Fusão".
            var free   = GameManager.Instance.GetValidSummonPositions();
            var target = free.Count > 0 ? free[0] : new BoardPosition(state.CurrentPlayer, 0, 0);
            var cmd    = new FuseCommand(state.CurrentPlayer, mat1, mat2, target);
            Cancel();
            FusionCommandReady?.Invoke(cmd);
        }
    }

    // ── Mode: FusionAwaitDestination (hand+hand or board+board, after the preview) ──

    /// <summary>Text shown while the player picks the fusion destination.</summary>
    public static string DestinationInstruction(FuseCommand cmd) => IsBoardBoard(cmd)
        ? "Fusão: clique na posição de um dos materiais para o resultado."
        : "Fusão: clique no destino na retaguarda.";

    public static bool IsBoardBoard(FuseCommand cmd) =>
        cmd.Material1.BoardPosition.HasValue && cmd.Material2.BoardPosition.HasValue;

    private void BeginFusionDestinationImpl(FuseCommand previewed)
    {
        if (_mode == Mode.PendingChoice) return;

        CancelImpl();
        _pendingFusion = previewed;
        _mode = Mode.FusionAwaitDestination;
        HighlightFusionDestinations();
        InstructionChanged?.Invoke(DestinationInstruction(previewed));
    }

    private void HighlightFusionDestinations()
    {
        ClearHighlights();
        if (_pendingFusion is { } fusion && IsBoardBoard(fusion))
        {
            // DEC-FUS-002 / DEC-UI-010: only the two original material positions
            SetHighlightAt(fusion.Material1.BoardPosition!.Value, CellHighlight.ValidDestination);
            SetHighlightAt(fusion.Material2.BoardPosition!.Value, CellHighlight.ValidDestination);
            return;
        }
        foreach (var pos in GameManager.Instance.GetValidSummonPositions())
            SetHighlightAt(pos, CellHighlight.ValidDestination);
    }

    private void HandleFusionDestinationClicked(BoardCell cell, BoardPosition pos)
    {
        if (_pendingFusion is null || cell.CurrentHighlight != CellHighlight.ValidDestination) return;

        var cmd = _pendingFusion with { Target = pos };
        Cancel();
        FusionDestinationChosen?.Invoke(cmd);
    }

    // ── Mode: PendingChoice ───────────────────────────────────────────────────

    private void HandlePendingChoiceClick(BoardCell cell, BoardPosition pos)
    {
        if (_pendingChoice is null) return;

        var card = GameManager.Instance.State.Board.GetAt(pos);
        if (card is null) return;

        // P3 (KI-004 C3): clicking an already selected target deselects it.
        if (cell.CurrentHighlight == CellHighlight.Selected && _selectedTargets.Remove(card.InstanceId))
        {
            cell.SetHighlight(CellHighlight.PendingTarget);
            InstructionChanged?.Invoke(null);
            PendingChoiceProgressChanged?.Invoke(_selectedTargets.Count, _pendingChoice.RequiredCount);
            return;
        }

        if (cell.CurrentHighlight != CellHighlight.PendingTarget) return;

        // P3 (KI-004 C3): never select more targets than the choice requires.
        if (_selectedTargets.Count >= _pendingChoice.RequiredCount)
        {
            if (_pendingChoice.RequiredCount != 1)
            {
                // KI-014: with several targets, the player picks which one to drop.
                InstructionChanged?.Invoke("Seleção completa: desmarque um alvo antes de escolher outro.");
                return;
            }

            // KI-014: single-target choice — clicking another valid target swaps the selection.
            var previous = _selectedTargets[0];
            _selectedTargets.Clear();
            FindCellOf(previous)?.SetHighlight(CellHighlight.PendingTarget);
        }

        _selectedTargets.Add(card.InstanceId);
        cell.SetHighlight(CellHighlight.Selected);

        PendingChoiceProgressChanged?.Invoke(_selectedTargets.Count, _pendingChoice.RequiredCount);
        // "Confirmar Seleção" button in PendingChoicePanel is enabled when count is reached.
        // CommitPendingChoice() sends the command when the player confirms.
    }

    /// <summary>Sends the pending target command. Called when the player clicks "Confirmar Seleção".</summary>
    private void CommitPendingChoiceImpl()
    {
        if (_mode != Mode.PendingChoice || _pendingChoice is null) return;
        if (_selectedTargets.Count < _pendingChoice.RequiredCount) return;

        // P1 (KI-004 C1): snapshot the targets. AsReadOnly() is a live view over _selectedTargets,
        // which is cleared below — the Core would receive an empty selection and reject it.
        var cmd = new SelectTargetCommand(_pendingChoice.ActivePlayer, _selectedTargets.ToArray());
        _mode          = Mode.Idle;
        _pendingChoice = null;
        _selectedTargets.Clear();
        ClearHighlights();
        InstructionChanged?.Invoke(null);
        SelectTargetCommandReady?.Invoke(cmd);
    }

    // ── Fusion highlight ──────────────────────────────────────────────────────

    private void HighlightFusionCandidates()
    {
        ClearHighlights();
        var state = GameManager.Instance.State;
        foreach (var cell in _cells)
        {
            if (cell.DomainPos is { } pos && pos.Player == state.CurrentPlayer && !state.Board.IsEmpty(pos))
                cell.SetHighlight(CellHighlight.FusionMaterial);
        }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private void ClearHighlights()
    {
        foreach (var cell in _cells)
            cell.SetHighlight(CellHighlight.None);
    }

    private void SetHighlightAt(BoardPosition pos, CellHighlight highlight)
    {
        FindCell(pos)?.SetHighlight(highlight);
    }

    private BoardCell? FindCell(BoardPosition pos)
    {
        foreach (var cell in _cells)
            if (cell.DomainPos == pos) return cell;
        return null;
    }

    private BoardCell? FindCellOf(Guid instanceId)
    {
        var board = GameManager.Instance.State.Board;
        foreach (var cell in _cells)
            if (cell.DomainPos is { } pos && board.GetAt(pos)?.InstanceId == instanceId) return cell;
        return null;
    }
}
