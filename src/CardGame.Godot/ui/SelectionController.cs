using CardGame.Core.Commands;
using CardGame.Core.Domain;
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

    // ── Constructor ───────────────────────────────────────────────────────────

    public SelectionController(BoardCell[] cells) => _cells = cells;

    public bool IsIdle => _mode == Mode.Idle;
    public bool IsInPendingChoiceMode => _mode == Mode.PendingChoice;

    // ── Entry points ──────────────────────────────────────────────────────────

    /// <summary>Called when a hand card is clicked.</summary>
    public void OnHandCardClicked(CardInstance card)
    {
        ClearHighlights();

        switch (_mode)
        {
            case Mode.FusionFirstMaterial:
                _fusionMat1Card = card;
                _fusionMat1Pos  = null; // from hand
                _mode = Mode.FusionAwaitSecond;
                HighlightFusionCandidates();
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
                SelectionChanged?.Invoke(null);
                break;

            default:
                _mode = Mode.HandCardSelected;
                _selectedHandCard = card;
                var destinations = GameManager.Instance.GetValidSummonPositions();
                foreach (var pos in destinations)
                    SetHighlightAt(pos, CellHighlight.ValidDestination);
                SelectionChanged?.Invoke(card);
                break;
        }
    }

    /// <summary>Called when a board cell is clicked.</summary>
    public void OnCellClicked(BoardCell cell)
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
    public void Cancel()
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
        _pendingChoice    = null;
        _selectedTargets.Clear();
        ClearHighlights();
        SelectionChanged?.Invoke(null);
    }

    /// <summary>Enters fusion material selection mode. No-op if a pending choice is active.
    /// If a card is already selected, it becomes the first fusion material (DEC-UI-008).</summary>
    public void BeginFusion()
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
                break;

            default:
                Cancel();
                _mode = Mode.FusionFirstMaterial;
                HighlightFusionCandidates();
                break;
        }
    }

    /// <summary>Enters pending-choice mode and highlights valid targets as PendingTarget.</summary>
    public void BeginPendingChoice(PendingChoice choice)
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

        GameManager.Instance.Send(new SummonCommand(
            GameManager.Instance.State.CurrentPlayer,
            _selectedHandCard!.InstanceId,
            targetPos));
        Cancel();
    }

    // ── Mode: Idle → BoardCardSelected ────────────────────────────────────────

    private void TrySelectBoardCard(BoardCell cell, BoardPosition pos)
    {
        var state = GameManager.Instance.State;
        var card = state.Board.GetAt(pos);

        if (card is null || pos.Player != state.CurrentPlayer) return;

        ClearHighlights();
        cell.SetHighlight(CellHighlight.Selected);
        _selectedBoardPos = pos;
        _mode = Mode.BoardCardSelected;

        foreach (var dest in GameManager.Instance.GetValidMoveDestinations(pos))
            SetHighlightAt(dest, CellHighlight.ValidDestination);

        foreach (var target in GameManager.Instance.GetValidAttackTargets(pos))
            SetHighlightAt(target, CellHighlight.EnemyTarget);

        SelectionChanged?.Invoke(card);
    }

    // ── Mode: BoardCardSelected ───────────────────────────────────────────────

    private void HandleBoardTargetClicked(BoardCell cell, BoardPosition targetPos)
    {
        switch (cell.CurrentHighlight)
        {
            case CellHighlight.ValidDestination:
                GameManager.Instance.Send(new MoveCommand(
                    GameManager.Instance.State.CurrentPlayer,
                    _selectedBoardPos!.Value,
                    targetPos));
                break;

            case CellHighlight.EnemyTarget:
                GameManager.Instance.Send(new AttackCommand(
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
            // board+hand or board+board: target = mat1 board position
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
            // hand+hand: player must choose destination — enter FusionAwaitDestination
            _fusionMat2Card = mat2Card;
            _fusionMat2Pos  = null;
            _mode = Mode.FusionAwaitDestination;
            ClearHighlights();
            foreach (var pos in GameManager.Instance.GetValidSummonPositions())
                SetHighlightAt(pos, CellHighlight.ValidDestination);
        }
    }

    // ── Mode: FusionAwaitDestination ──────────────────────────────────────────

    private void HandleFusionDestinationClicked(BoardCell cell, BoardPosition pos)
    {
        if (cell.CurrentHighlight != CellHighlight.ValidDestination) return;

        var state = GameManager.Instance.State;
        var mat1  = new FusionMaterial(_fusionMat1Card!.InstanceId, _fusionMat1Pos);
        var mat2  = new FusionMaterial(_fusionMat2Card!.InstanceId, _fusionMat2Pos);
        var cmd   = new FuseCommand(state.CurrentPlayer, mat1, mat2, pos);
        Cancel();
        FusionCommandReady?.Invoke(cmd);
    }

    // ── Mode: PendingChoice ───────────────────────────────────────────────────

    private void HandlePendingChoiceClick(BoardCell cell, BoardPosition pos)
    {
        if (_pendingChoice is null) return;
        if (cell.CurrentHighlight != CellHighlight.PendingTarget) return;

        var card = GameManager.Instance.State.Board.GetAt(pos);
        if (card is null) return;

        _selectedTargets.Add(card.InstanceId);
        cell.SetHighlight(CellHighlight.Selected);

        PendingChoiceProgressChanged?.Invoke(_selectedTargets.Count, _pendingChoice.RequiredCount);
        // "Confirmar Seleção" button in PendingChoicePanel is enabled when count is reached.
        // CommitPendingChoice() sends the command when the player confirms.
    }

    /// <summary>Sends the pending target command. Called when the player clicks "Confirmar Seleção".</summary>
    public void CommitPendingChoice()
    {
        if (_mode != Mode.PendingChoice || _pendingChoice is null) return;
        if (_selectedTargets.Count < _pendingChoice.RequiredCount) return;

        var cmd = new SelectTargetCommand(_pendingChoice.ActivePlayer, _selectedTargets.AsReadOnly());
        _mode          = Mode.Idle;
        _pendingChoice = null;
        _selectedTargets.Clear();
        ClearHighlights();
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
}
