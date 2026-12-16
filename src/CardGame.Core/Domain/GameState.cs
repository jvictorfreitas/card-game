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

    private readonly List<PendingChoice> _queuedChoices = new();

    /// <summary>
    /// Choices waiting behind <see cref="PendingChoice"/>, in resolution order (DEC-ABL-007).
    /// The next one becomes the PendingChoice when the current one is resolved.
    /// </summary>
    public IReadOnlyList<PendingChoice> QueuedChoices => _queuedChoices;

    internal void EnqueueChoice(PendingChoice choice) => _queuedChoices.Add(choice);

    internal PendingChoice? DequeueChoice()
    {
        if (_queuedChoices.Count == 0) return null;
        var next = _queuedChoices[0];
        _queuedChoices.RemoveAt(0);
        return next;
    }

    /// <summary>Removes and returns every queued choice (used to put new choices ahead of them).</summary>
    internal List<PendingChoice> TakeQueuedChoices()
    {
        var taken = new List<PendingChoice>(_queuedChoices);
        _queuedChoices.Clear();
        return taken;
    }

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
