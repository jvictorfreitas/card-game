namespace CardGame.Core.Domain;

public sealed class GameState
{
    public PlayerState Player1 { get; }
    public PlayerState Player2 { get; }
    public Board Board { get; }

    public PlayerId CurrentPlayer { get; set; }
    public TurnPhase Phase { get; set; }
    public int TurnNumber { get; set; }
    public GameResult Result { get; set; }

    /// <summary>Pending player target selection. Blocks incompatible commands while set (DEC-ABL-003).</summary>
    public PendingChoice? PendingChoice { get; set; }

    public GameState()
    {
        Player1 = new PlayerState(PlayerId.Player1);
        Player2 = new PlayerState(PlayerId.Player2);
        Board = new Board();
        CurrentPlayer = PlayerId.Player1;
        Phase = TurnPhase.Initial;
        TurnNumber = 1;
        Result = GameResult.Ongoing;
    }

    public PlayerState GetPlayer(PlayerId id) =>
        id == PlayerId.Player1 ? Player1 : Player2;

    public PlayerState GetOpponent(PlayerId id) =>
        id == PlayerId.Player1 ? Player2 : Player1;
}
