namespace CardGame.Core.Domain;

/// <summary>
/// Instância mutável de uma carta durante uma partida.
/// Duas instâncias da mesma definição possuem InstanceId distintos e estados independentes.
/// </summary>
public sealed class CardInstance
{
    public Guid InstanceId { get; }
    public CardDefinition Definition { get; }
    public PlayerId Owner { get; }

    public int AccumulatedDamage { get; set; }
    public int PowerBuffs { get; set; }
    public int PowerDebuffs { get; set; }

    /// <summary>
    /// Poder atual = max(0, BasePower + PowerBuffs − PowerDebuffs − AccumulatedDamage).
    /// </summary>
    public int CurrentPower =>
        Math.Max(0, Definition.BasePower + PowerBuffs - PowerDebuffs - AccumulatedDamage);

    public bool IsStunned { get; set; }
    /// <summary>Turn number at which stun clears (0 = not stunned). Set to TurnNumber+2 when stunned.</summary>
    public int StunExpiresTurnNumber { get; set; }
    public bool HasUsedRegenerate { get; set; }
    public bool CanMove { get; set; }
    public bool CanAttack { get; set; }

    private CardInstance(CardDefinition definition, PlayerId owner)
    {
        InstanceId = Guid.NewGuid();
        Definition = definition;
        Owner = owner;
    }

    /// <summary>
    /// Cria uma nova instância com InstanceId único.
    /// CanMove e CanAttack são gerenciados pelo TurnEngine.
    /// </summary>
    public static CardInstance Create(CardDefinition definition, PlayerId owner)
        => new(definition, owner);
}
