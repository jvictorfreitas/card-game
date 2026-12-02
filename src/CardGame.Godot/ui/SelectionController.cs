using CardGame.Core.Commands;
using CardGame.Core.Domain;
using CardGame.Godot.Components;

namespace CardGame.Godot.UI;

/// <summary>
/// Pure C# state machine for board selection (UI_INTERACTIONS.md §4–6).
/// Modes: Idle → HandCardSelected (summon targets) → Idle
///         Idle → BoardCardSelected (move=green, attack=red) → Idle
/// Does NOT own any Godot nodes — receives cell/hand click callbacks.
/// </summary>
public sealed class SelectionController
{
    // ── State ──────────────────────────────────────────────────────────────────

    private enum Mode { Idle, HandCardSelected, BoardCardSelected }

    private Mode _mode = Mode.Idle;
    private CardInstance? _selectedHandCard;
    private BoardPosition? _selectedBoardPos;

    private readonly BoardCell[] _cells;

    public SelectionController(BoardCell[] cells) => _cells = cells;

    public bool IsIdle => _mode == Mode.Idle;

    // ── Entry points ──────────────────────────────────────────────────────────

    /// <summary>Called when a hand card is clicked.</summary>
    public void OnHandCardClicked(CardInstance card)
    {
        ClearHighlights();

        if (_mode == Mode.HandCardSelected && _selectedHandCard == card)
        {
            // Second click on same card → deselect
            _mode = Mode.Idle;
            _selectedHandCard = null;
            return;
        }

        _mode = Mode.HandCardSelected;
        _selectedHandCard = card;

        var destinations = GameManager.Instance.GetValidSummonPositions();
        foreach (var pos in destinations)
            SetHighlightAt(pos, CellHighlight.ValidDestination);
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

            case Mode.Idle:
                TrySelectBoardCard(cell, clickedPos);
                break;
        }
    }

    /// <summary>Resets to Idle and clears all cell highlights.</summary>
    public void Cancel()
    {
        _mode = Mode.Idle;
        _selectedHandCard = null;
        _selectedBoardPos = null;
        ClearHighlights();
    }

    // ── Mode: HandCardSelected ─────────────────────────────────────────────────

    private void HandleSummonAttempt(BoardPosition targetPos)
    {
        // Check if cell was highlighted as valid destination
        var cell = FindCell(targetPos);
        if (cell?.CurrentHighlight != CellHighlight.ValidDestination)
        {
            Cancel();
            return;
        }

        var cmd = new SummonCommand(
            GameManager.Instance.State.CurrentPlayer,
            _selectedHandCard!.InstanceId,
            targetPos);

        GameManager.Instance.Send(cmd);
        Cancel();
    }

    // ── Mode: Idle → BoardCardSelected ────────────────────────────────────────

    private void TrySelectBoardCard(BoardCell cell, BoardPosition pos)
    {
        var state = GameManager.Instance.State;
        var card = state.Board.GetAt(pos);

        // Only active player's own cards can be selected
        if (card is null || pos.Player != state.CurrentPlayer) return;

        ClearHighlights();
        cell.SetHighlight(CellHighlight.Selected);
        _selectedBoardPos = pos;
        _mode = Mode.BoardCardSelected;

        // Highlight move destinations
        foreach (var dest in GameManager.Instance.GetValidMoveDestinations(pos))
            SetHighlightAt(dest, CellHighlight.ValidDestination);

        // Highlight attack targets
        foreach (var target in GameManager.Instance.GetValidAttackTargets(pos))
            SetHighlightAt(target, CellHighlight.EnemyTarget);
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
                // Clicked a non-highlighted cell → try selecting it instead
                Cancel();
                TrySelectBoardCard(cell, targetPos);
                return;
        }

        Cancel();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private void ClearHighlights()
    {
        foreach (var cell in _cells)
            cell.SetHighlight(CellHighlight.None);
    }

    private void SetHighlightAt(BoardPosition pos, CellHighlight highlight)
    {
        var cell = FindCell(pos);
        cell?.SetHighlight(highlight);
    }

    private BoardCell? FindCell(BoardPosition pos)
    {
        var state = GameManager.Instance.State;
        var bottomPlayer = state.CurrentPlayer; // perspective not stored here; computed below
        // Walk cells to find matching DomainPos
        foreach (var cell in _cells)
            if (cell.DomainPos == pos) return cell;
        return null;
    }
}
