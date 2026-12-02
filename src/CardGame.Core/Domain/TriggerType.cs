namespace CardGame.Core.Domain;

public enum TriggerType
{
    Continuous,
    OnEnter,
    OnAttack,
    BeforeDestroy,
    AfterCombat,
    OnKill,
    OnDestroyed
}
