using CardGame.Core.Domain;

namespace CardGame.Godot.UI;

/// <summary>
/// Centralized visual-to-domain coordinate mapping (DEC-UI-004).
///
/// Translates between domain BoardPosition and visual cell index (0–19) in the
/// 5-column × 4-row GridContainer, depending on which player is at the bottom.
///
/// Visual layout when bottomPlayer = Player1:
///   Visual row 0 (top):    Player2 Back  (domain Row 0)
///   Visual row 1:          Player2 Front (domain Row 1)
///   Visual row 2:          Player1 Front (domain Row 1)
///   Visual row 3 (bottom): Player1 Back  (domain Row 0)
///
/// When bottomPlayer = Player2 the layout is mirrored.
/// Domain coordinates (BoardPosition) are NEVER modified by this class.
/// </summary>
public static class BoardCoordinates
{
    public const int Rows    = 4;
    public const int Columns = 5;
    public const int TotalCells = Rows * Columns;

    /// <summary>Returns the visual row (0–3) for a domain position.</summary>
    public static int VisualRow(BoardPosition pos, PlayerId bottomPlayer)
    {
        bool isBottom = pos.Player == bottomPlayer;
        return (isBottom, pos.Row) switch
        {
            (true,  0) => 3,  // bottom back row
            (true,  1) => 2,  // bottom front row
            (false, 1) => 1,  // top front row
            _          => 0   // top back row
        };
    }

    /// <summary>Returns the visual column (0–4) for a domain position.</summary>
    public static int VisualColumn(BoardPosition pos, PlayerId bottomPlayer) =>
        pos.Column; // no column mirroring in MVP

    /// <summary>Returns the cell index (0–19) in the GridContainer.</summary>
    public static int CellIndex(BoardPosition pos, PlayerId bottomPlayer) =>
        VisualRow(pos, bottomPlayer) * Columns + VisualColumn(pos, bottomPlayer);

    /// <summary>Converts a visual cell index back to a domain BoardPosition.</summary>
    public static BoardPosition DomainPosition(int cellIndex, PlayerId bottomPlayer)
    {
        int visualRow = cellIndex / Columns;
        int col       = cellIndex % Columns;
        var (player, row) = VisualRowToDomain(visualRow, bottomPlayer);
        return new BoardPosition(player, row, col);
    }

    private static (PlayerId player, int row) VisualRowToDomain(int visualRow, PlayerId bottomPlayer)
    {
        PlayerId topPlayer = bottomPlayer == PlayerId.Player1
            ? PlayerId.Player2 : PlayerId.Player1;

        return visualRow switch
        {
            0 => (topPlayer,    0),  // top back
            1 => (topPlayer,    1),  // top front
            2 => (bottomPlayer, 1),  // bottom front
            _ => (bottomPlayer, 0)   // bottom back
        };
    }
}
