namespace CardGame.Core.Domain;

/// <summary>
/// Coordenada imutável no tabuleiro de um jogador.
/// Row 0 = retaguarda (back), Row 1 = vanguarda (front). Colunas 0–4.
/// </summary>
public readonly record struct BoardPosition
{
    public PlayerId Player { get; }
    public int Row { get; }    // 0 = retaguarda, 1 = vanguarda
    public int Column { get; } // 0–4

    public BoardPosition(PlayerId player, int row, int column)
    {
        if (row is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(row), row, "Row must be 0 (retaguarda) or 1 (vanguarda).");
        if (column is < 0 or > 4)
            throw new ArgumentOutOfRangeException(nameof(column), column, "Column must be between 0 and 4.");

        Player = player;
        Row = row;
        Column = column;
    }

    public bool IsFrontRow => Row == 1;
    public bool IsBackRow  => Row == 0;

    public static bool IsValid(int row, int column) =>
        row is >= 0 and <= 1 && column is >= 0 and <= 4;

    public override string ToString() => $"{Player}[{Row},{Column}]";
}
