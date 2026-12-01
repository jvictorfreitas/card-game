namespace CardGame.Core.Domain;

/// <summary>
/// Tabuleiro compartilhado. Cada jogador possui 2 linhas × 5 colunas.
/// Indexado por [PlayerId, Row, Column].
/// </summary>
public sealed class Board
{
    // Dimensões: 2 jogadores × 2 linhas × 5 colunas
    private readonly CardInstance?[,,] _cells = new CardInstance?[2, 2, 5];

    public bool IsEmpty(BoardPosition pos) =>
        _cells[(int)pos.Player, pos.Row, pos.Column] is null;

    public CardInstance? GetAt(BoardPosition pos) =>
        _cells[(int)pos.Player, pos.Row, pos.Column];

    /// <summary>
    /// Coloca uma carta na posição. Retorna false (sem mutação) se já ocupada.
    /// </summary>
    public bool TryPlace(BoardPosition pos, CardInstance card)
    {
        if (!IsEmpty(pos))
            return false;

        _cells[(int)pos.Player, pos.Row, pos.Column] = card;
        return true;
    }

    /// <summary>Remove e retorna a carta da posição. Retorna null se já vazia.</summary>
    public CardInstance? Remove(BoardPosition pos)
    {
        var card = _cells[(int)pos.Player, pos.Row, pos.Column];
        _cells[(int)pos.Player, pos.Row, pos.Column] = null;
        return card;
    }

    /// <summary>Enumera todas as cartas de um jogador com suas posições.</summary>
    public IEnumerable<(BoardPosition Position, CardInstance Card)> GetPlayerCards(PlayerId player)
    {
        for (var row = 0; row < 2; row++)
        for (var col = 0; col < 5; col++)
        {
            var card = _cells[(int)player, row, col];
            if (card is not null)
                yield return (new BoardPosition(player, row, col), card);
        }
    }
}
