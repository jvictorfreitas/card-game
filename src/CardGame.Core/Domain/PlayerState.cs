namespace CardGame.Core.Domain;

public sealed class PlayerState
{
    public const int StartingLifePoints = 20;

    public PlayerId Id { get; }
    public int LifePoints { get; set; }

    public List<CardInstance> Deck { get; } = new();
    public List<CardInstance> Hand { get; } = new();
    public List<CardInstance> Graveyard { get; } = new();
    public List<CardInstance> RemovedFromGame { get; } = new();
    public List<CardInstance> FusionZone { get; } = new();

    /// <summary>Ação compartilhada de invocação ou fusão por turno.</summary>
    public bool SummonOrFuseActionAvailable { get; set; }

    public PlayerState(PlayerId id)
    {
        Id = id;
        LifePoints = StartingLifePoints;
    }
}
