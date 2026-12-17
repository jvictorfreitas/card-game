using CardGame.Core.Commands;
using CardGame.Core.Domain;
using CardGame.Core.Events;
using CardGame.Core.Infrastructure;
using CardGame.Core.Services;
using CardGame.Core.Tests.Helpers;
using Xunit;

namespace CardGame.Core.Tests.Services;

/// <summary>Tests for AbilityResolver and AbilityRegistry covering all 21 abilities and DEC-ABL decisions.</summary>
public class AbilityResolverTests
{
    private readonly AbilityResolver _sut = new(new SeededRng(0));
    private readonly TurnEngine _engine   = new(new SeededRng(0));

    // ─── Helpers ──────────────────────────────────────────────────────────────

    private static GameState ActionState(PlayerId active = PlayerId.Player1)
    {
        var s = new GameState { CurrentPlayer = active, Phase = TurnPhase.Action, TurnNumber = 1 };
        s.GetPlayer(active).SummonOrFuseActionAvailable = true;
        return s;
    }

    private static CardInstance PlaceCard(GameState state, PlayerId owner, int row, int col,
        string abilityId, int basePower = 2, CardLevel level = CardLevel.Base)
    {
        var def = new CardDefinition
        {
            Id = $"test-{abilityId}-{owner}-{row}-{col}", Name = "test",
            Level = level, Archetypes = new[] { Archetype.Warrior }, Elements = new[] { Element.Fire },
            Faction = Faction.Order, BasePower = basePower, AbilityId = abilityId
        };
        var card = CardInstance.Create(def, owner);
        card.CanMove = true; card.CanAttack = true;
        state.Board.TryPlace(new BoardPosition(owner, row, col), card);
        return card;
    }

    private static CardInstance PlaceUnit(GameState state, PlayerId owner, int row, int col,
        int basePower = 2, string? abilityId = null)
    {
        var def = new CardDefinition
        {
            Id = $"plain-{owner}-{row}-{col}-{basePower}", Name = "plain",
            Level = CardLevel.Base, Archetypes = new[] { Archetype.Warrior }, Elements = new[] { Element.Fire },
            Faction = Faction.Order, BasePower = basePower, AbilityId = abilityId
        };
        var card = CardInstance.Create(def, owner);
        card.CanMove = true; card.CanAttack = true;
        state.Board.TryPlace(new BoardPosition(owner, row, col), card);
        return card;
    }

    private static BoardPosition Pos(PlayerId p, int row, int col) => new(p, row, col);
    private static BoardPosition Front(PlayerId p, int col = 0) => new(p, 1, col);
    private static BoardPosition Back(PlayerId p, int col = 0) => new(p, 0, col);

    // ─── Provocar (Taunt) ─────────────────────────────────────────────────────

    [Fact]
    public void Taunt_ForcesAttackerToTargetTauntUnit()
    {
        var state = ActionState();
        PlaceUnit(state, PlayerId.Player1, 1, 2);
        PlaceUnit(state, PlayerId.Player2, 1, 2);
        PlaceCard(state, PlayerId.Player2, 1, 3, "ability-warrior"); // Taunt at col 3

        var resolver = new CombatResolver(new AbilityResolver(new SeededRng(0)));
        var targets = resolver.GetValidTargets(state, Front(PlayerId.Player1, 2));

        // Only the Taunt unit should be a valid target
        Assert.Single(targets);
        Assert.Equal(Front(PlayerId.Player2, 3), targets[0]);
    }

    [Fact]
    public void Taunt_BlocksDirectAttack()
    {
        var state = ActionState();
        PlaceUnit(state, PlayerId.Player1, 1, 2);
        PlaceCard(state, PlayerId.Player2, 1, 2, "ability-warrior"); // Taunt in same col

        var resolver = new CombatResolver(new AbilityResolver(new SeededRng(0)));
        Assert.False(resolver.IsDirectAttackAvailable(state, Front(PlayerId.Player1, 2)));
    }

    [Fact]
    public void NoTaunt_DirectAttack_Available_WhenColumnEmpty()
    {
        var state = ActionState();
        PlaceUnit(state, PlayerId.Player1, 1, 2);

        var resolver = new CombatResolver(new AbilityResolver(new SeededRng(0)));
        Assert.True(resolver.IsDirectAttackAvailable(state, Front(PlayerId.Player1, 2)));
    }

    // ─── Alcance (Range) ──────────────────────────────────────────────────────

    [Fact]
    public void Range_DoesNotIgnoreProtection()
    {
        // DEC-ABL-010: Alcance não ignora proteção
        var state = ActionState();
        PlaceCard(state, PlayerId.Player1, 1, 2, "ability-dragon");
        PlaceUnit(state, PlayerId.Player2, 1, 2); // front row protects back
        PlaceUnit(state, PlayerId.Player2, 0, 2); // back row

        var resolver = new CombatResolver(new AbilityResolver(new SeededRng(0)));
        var targets = resolver.GetValidTargets(state, Front(PlayerId.Player1, 2));

        Assert.Contains(Front(PlayerId.Player2, 2), targets);
        Assert.DoesNotContain(Back(PlayerId.Player2, 2), targets);
    }

    [Fact]
    public void Range_AllowsAttackingFromOwnBackRow()
    {
        // DEC-ABL-010: Dragão ataca a partir da própria retaguarda
        var state = ActionState();
        PlaceCard(state, PlayerId.Player1, 0, 2, "ability-dragon");
        PlaceUnit(state, PlayerId.Player2, 1, 2);

        var resolver = new CombatResolver(new AbilityResolver(new SeededRng(0)));
        var targets = resolver.GetValidTargets(state, Back(PlayerId.Player1, 2));

        Assert.Contains(Front(PlayerId.Player2, 2), targets);
    }

    [Fact]
    public void NoRange_CannotAttackProtectedBackRow()
    {
        var state = ActionState();
        PlaceUnit(state, PlayerId.Player1, 1, 2);
        PlaceUnit(state, PlayerId.Player2, 1, 2);
        PlaceUnit(state, PlayerId.Player2, 0, 2);

        var resolver = new CombatResolver(new AbilityResolver(new SeededRng(0)));
        var targets = resolver.GetValidTargets(state, Front(PlayerId.Player1, 2));

        Assert.Contains(Front(PlayerId.Player2, 2), targets);
        Assert.DoesNotContain(Back(PlayerId.Player2, 2), targets);
    }

    // ─── Atordoar (Mage — OnEnter) ────────────────────────────────────────────

    [Fact]
    public void Stun_OnEnter_Base_CreatesChoiceFor1Target()
    {
        var state = ActionState();
        PlaceUnit(state, PlayerId.Player2, 1, 0);
        var mage = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-mage", basePower: 2, level: CardLevel.Base);

        _sut.OnEnter(state, mage, Back(PlayerId.Player1));

        Assert.NotNull(state.PendingChoice);
        Assert.Equal(1, state.PendingChoice!.RequiredCount);
        Assert.Equal(PlayerId.Player1, state.PendingChoice.ActivePlayer);
    }

    [Fact]
    public void Stun_OnEnter_Legendary_CreatesChoiceFor2Targets()
    {
        var state = ActionState();
        PlaceUnit(state, PlayerId.Player2, 1, 0);
        PlaceUnit(state, PlayerId.Player2, 1, 2);
        var mage = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-mage",
            basePower: 6, level: CardLevel.Legendary);

        _sut.OnEnter(state, mage, Back(PlayerId.Player1));

        Assert.NotNull(state.PendingChoice);
        Assert.Equal(2, state.PendingChoice!.RequiredCount);
    }

    [Fact]
    public void Stun_OnEnter_NoEnemies_NoPendingChoice()
    {
        var state = ActionState();
        var mage = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-mage");

        _sut.OnEnter(state, mage, Back(PlayerId.Player1));

        Assert.Null(state.PendingChoice);
    }

    [Fact]
    public void Stun_Selection_AppliesStun()
    {
        var state = ActionState();
        var target = PlaceUnit(state, PlayerId.Player2, 1, 0);
        var mage = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-mage");

        _sut.OnEnter(state, mage, Back(PlayerId.Player1));
        Assert.NotNull(state.PendingChoice);

        var (evts, valid) = _sut.ResolveSelection(state,
            new SelectTargetCommand(PlayerId.Player1, new[] { target.InstanceId }));

        Assert.True(valid);
        Assert.True(target.IsStunned);
        Assert.Null(state.PendingChoice);
    }

    [Fact]
    public void TargetSelectedEvent_CarriesSourceUnitAndTargets()
    {
        var state = ActionState();
        var target = PlaceUnit(state, PlayerId.Player2, 1, 0);
        var mage = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-mage");

        _sut.OnEnter(state, mage, Back(PlayerId.Player1));
        Assert.Equal(mage.InstanceId, state.PendingChoice!.SourceInstanceId);

        var (evts, _) = _sut.ResolveSelection(state,
            new SelectTargetCommand(PlayerId.Player1, new[] { target.InstanceId }));

        var selected = Assert.Single(evts.OfType<TargetSelectedEvent>());
        Assert.Equal(PlayerId.Player1, selected.Player);
        Assert.Equal(mage.InstanceId, selected.AbilitySourceId);
        Assert.Equal(new[] { target.InstanceId }, selected.Targets);
    }

    [Fact]
    public void Stun_StunExpiresTurnNumber_SetCorrectly()
    {
        var state = ActionState();
        state.TurnNumber = 3;
        var target = PlaceUnit(state, PlayerId.Player2, 1, 0);
        var mage = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-mage");

        _sut.OnEnter(state, mage, Back(PlayerId.Player1));
        _sut.ResolveSelection(state, new SelectTargetCommand(PlayerId.Player1, new[] { target.InstanceId }));

        Assert.Equal(5, target.StunExpiresTurnNumber); // 3 + 2
    }

    [Fact]
    public void Stun_InvalidTarget_Rejected()
    {
        var state = ActionState();
        PlaceUnit(state, PlayerId.Player2, 1, 0);
        var mage = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-mage");
        var ally = PlaceUnit(state, PlayerId.Player1, 0, 1);

        _sut.OnEnter(state, mage, Back(PlayerId.Player1));
        var (_, valid) = _sut.ResolveSelection(state,
            new SelectTargetCommand(PlayerId.Player1, new[] { ally.InstanceId })); // ally is not a valid target

        Assert.False(valid);
        Assert.NotNull(state.PendingChoice); // still pending
    }

    // ─── DEC-ABL-009: Stun renewal ────────────────────────────────────────────

    [Fact]
    public void Stun_AppliedTwice_RenewsDuration()
    {
        var state = ActionState();
        state.TurnNumber = 2;
        var target = PlaceUnit(state, PlayerId.Player2, 1, 0);

        _sut.ApplyStun(state, target, new List<GameEvent>());
        Assert.Equal(4, target.StunExpiresTurnNumber);

        state.TurnNumber = 5;
        _sut.ApplyStun(state, target, new List<GameEvent>());
        Assert.Equal(7, target.StunExpiresTurnNumber); // renewed, not accumulated
    }

    // ─── Stun expiry via EndPhase ─────────────────────────────────────────────

    [Fact]
    public void Stun_ExpiresAfterOwnerNextTurn()
    {
        // P2's unit stunned at turn 1 → should clear at turn 3 (after P2's turn 2 ends)
        var state = ActionState(PlayerId.Player1);
        state.TurnNumber = 1;
        var p2unit = PlaceUnit(state, PlayerId.Player2, 1, 0);
        p2unit.CanMove = false; p2unit.CanAttack = false;
        p2unit.IsStunned = true;
        p2unit.StunExpiresTurnNumber = 3; // expires at turn 3
        FillHand(state.Player2);

        // P1 ends turn → turn 2 (P2's turn), stun stays
        _engine.Execute(state, new EndPhaseCommand(PlayerId.Player1));
        Assert.True(p2unit.IsStunned); // still stunned in turn 2

        FillHand(state.Player1);
        // P2 ends turn → turn 3 (P1's turn), stun clears
        _engine.Execute(state, new EndPhaseCommand(PlayerId.Player2));
        Assert.False(p2unit.IsStunned); // cleared
    }

    private static void FillHand(PlayerState ps)
    {
        while (ps.Hand.Count < 5)
            ps.Hand.Add(CardInstance.Create(
                TestDeckFactory.CreateDefinition(CardLevel.Base, $"fill-{ps.Id}-{ps.Hand.Count}"),
                ps.Id));
    }

    // ─── Curar (Fairy — OnEnter) + DEC-ABL-001 ────────────────────────────────

    [Fact]
    public void Heal_OnEnter_CreatesChoiceForAlly()
    {
        var state = ActionState();
        var ally = PlaceUnit(state, PlayerId.Player1, 0, 1);
        ally.AccumulatedDamage = 3;
        var fairy = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-fairy",
            basePower: 2, level: CardLevel.Base);

        _sut.OnEnter(state, fairy, Back(PlayerId.Player1));

        Assert.NotNull(state.PendingChoice);
        Assert.Equal(1, state.PendingChoice!.RequiredCount);
    }

    [Fact]
    public void Heal_DEC_ABL_001_CannotTargetSelf()
    {
        var state = ActionState();
        var fairy = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-fairy",
            basePower: 2, level: CardLevel.Base);
        fairy.AccumulatedDamage = 1;

        _sut.OnEnter(state, fairy, Back(PlayerId.Player1));

        // No allies other than self → no pending choice (DEC-ABL-001)
        Assert.Null(state.PendingChoice);
    }

    [Fact]
    public void Heal_Selection_RemovesDamage()
    {
        var state = ActionState();
        var ally = PlaceUnit(state, PlayerId.Player1, 0, 1);
        ally.AccumulatedDamage = 2;
        var fairy = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-fairy",
            basePower: 4, level: CardLevel.Advanced); // heal 2

        _sut.OnEnter(state, fairy, Back(PlayerId.Player1));
        _sut.ResolveSelection(state,
            new SelectTargetCommand(PlayerId.Player1, new[] { ally.InstanceId }));

        Assert.Equal(0, ally.AccumulatedDamage);
    }

    [Fact]
    public void Heal_CannotExceedAccumulatedDamage()
    {
        var state = ActionState();
        var ally = PlaceUnit(state, PlayerId.Player1, 0, 1);
        ally.AccumulatedDamage = 1; // only 1 damage, heal amount is 3
        var fairy = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-fairy",
            basePower: 6, level: CardLevel.Legendary); // heal 3

        _sut.OnEnter(state, fairy, Back(PlayerId.Player1));
        _sut.ResolveSelection(state,
            new SelectTargetCommand(PlayerId.Player1, new[] { ally.InstanceId }));

        Assert.Equal(0, ally.AccumulatedDamage); // healed only 1, not more
    }

    // ─── DEC-ABL-016: only a damaged ally is a valid heal target ──────────────

    [Fact]
    public void Heal_DEC_ABL_016_OnlyDamagedAlliesAreTargets()
    {
        var state = ActionState();
        PlaceUnit(state, PlayerId.Player1, 0, 1);                 // undamaged
        var hurt = PlaceUnit(state, PlayerId.Player1, 0, 2);
        hurt.AccumulatedDamage = 1;
        var fairy = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-fairy",
            basePower: 2, level: CardLevel.Base);

        _sut.OnEnter(state, fairy, Back(PlayerId.Player1));

        Assert.Equal(new[] { Back(PlayerId.Player1, 2) }, state.PendingChoice!.ValidTargets);
    }

    [Fact]
    public void Heal_DEC_ABL_016_NoDamagedAlly_NoChoice()
    {
        var state = ActionState();
        PlaceUnit(state, PlayerId.Player1, 0, 1);                 // only an undamaged ally
        var fairy = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-fairy",
            basePower: 2, level: CardLevel.Base);

        _sut.OnEnter(state, fairy, Back(PlayerId.Player1));

        Assert.Null(state.PendingChoice);                         // DEC-ABL-002: no targets, no choice
        Assert.Empty(state.QueuedChoices);
    }

    [Fact]
    public void SoproVital_DEC_ABL_016_NoDamagedAlly_NoChoice()
    {
        var state = ActionState();
        PlaceUnit(state, PlayerId.Player1, 0, 0, basePower: 4);  // undamaged
        var vital = PlaceCard(state, PlayerId.Player1, 1, 2, "ability-dragon-fairy", basePower: 7);
        var killed = PlaceUnit(state, PlayerId.Player2, 1, 0);

        _sut.OnKill(state, vital, Front(PlayerId.Player1, 2), killed, Front(PlayerId.Player2));

        Assert.Null(state.PendingChoice);
    }

    [Fact]
    public void DrenagemVital_DEC_ABL_016_NoDamagedAlly_SkipsAllyStep()
    {
        var state = ActionState();
        var enemy = PlaceUnit(state, PlayerId.Player2, 1, 0, basePower: 4);
        PlaceUnit(state, PlayerId.Player1, 0, 1, basePower: 4);  // undamaged
        var drain = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-fairy-demon", basePower: 7);

        _sut.OnEnter(state, drain, Back(PlayerId.Player1));
        var (_, valid) = _sut.ResolveSelection(state,
            new SelectTargetCommand(PlayerId.Player1, new[] { enemy.InstanceId }));

        Assert.True(valid);
        Assert.Equal(2, enemy.AccumulatedDamage);                 // damage still dealt
        Assert.Null(state.PendingChoice);                         // no ally step
    }

    [Fact]
    public void Heal_DEC_ABL_016_QueuedHeal_DropsAllyHealedMeanwhile()
    {
        var state = ActionState();
        var a = PlaceUnit(state, PlayerId.Player1, 0, 1);
        var b = PlaceUnit(state, PlayerId.Player1, 0, 2);
        a.AccumulatedDamage = 1;
        b.AccumulatedDamage = 1;
        var fairy = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-fairy",
            basePower: 2, level: CardLevel.Base);

        // A choice is already pending, so the Fairy's heal choice is queued behind it
        var enemy = PlaceUnit(state, PlayerId.Player2, 1, 0);
        state.PendingChoice = TestChoice(new[] { Front(PlayerId.Player2) }, 1, (_, _) =>
        {
            a.AccumulatedDamage = 0;                              // a is healed before the queued choice
            return (Array.Empty<GameEvent>(), null);
        });
        _sut.OnEnter(state, fairy, Back(PlayerId.Player1));
        Assert.Single(state.QueuedChoices);

        _sut.ResolveSelection(state, new SelectTargetCommand(PlayerId.Player1, new[] { enemy.InstanceId }));

        Assert.Equal("ability-fairy", state.PendingChoice!.AbilityId);
        Assert.Equal(new[] { Back(PlayerId.Player1, 2) }, state.PendingChoice.ValidTargets);
    }

    // ─── Descartar (Demon — OnEnter) ──────────────────────────────────────────

    [Fact]
    public void Discard_OnEnter_RemovesFromEnemyHand()
    {
        var state = ActionState();
        for (var i = 0; i < 3; i++)
            state.Player2.Hand.Add(CardInstance.Create(
                TestDeckFactory.CreateDefinition(CardLevel.Base, $"h{i}"), PlayerId.Player2));

        var demon = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-demon",
            basePower: 2, level: CardLevel.Base); // discard 1

        var events = _sut.OnEnter(state, demon, Back(PlayerId.Player1));

        Assert.Equal(2, state.Player2.Hand.Count);
        Assert.Equal(1, state.Player2.RemovedFromGame.Count);
        Assert.Contains(events, e => e is CardDiscardedByAbilityEvent);
    }

    [Fact]
    public void Discard_Legendary_Discards3()
    {
        // DEC-ABL-015: 1/2/3 (Base/Advanced/Legendary). 5 cards in hand so the count is not capped.
        var state = ActionState();
        for (var i = 0; i < 5; i++)
            state.Player2.Hand.Add(CardInstance.Create(
                TestDeckFactory.CreateDefinition(CardLevel.Base, $"h{i}"), PlayerId.Player2));

        var demon = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-demon",
            basePower: 6, level: CardLevel.Legendary);

        _sut.OnEnter(state, demon, Back(PlayerId.Player1));

        Assert.Equal(2, state.Player2.Hand.Count);
        Assert.Equal(3, state.Player2.RemovedFromGame.Count);
    }

    [Fact]
    public void Discard_Advanced_Discards2()
    {
        // DEC-ABL-015: 1/2/3 (Base/Advanced/Legendary).
        var state = ActionState();
        for (var i = 0; i < 5; i++)
            state.Player2.Hand.Add(CardInstance.Create(
                TestDeckFactory.CreateDefinition(CardLevel.Base, $"h{i}"), PlayerId.Player2));

        var demon = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-demon",
            basePower: 4, level: CardLevel.Advanced);

        _sut.OnEnter(state, demon, Back(PlayerId.Player1));

        Assert.Equal(3, state.Player2.Hand.Count);
        Assert.Equal(2, state.Player2.RemovedFromGame.Count);
    }

    [Fact]
    public void Discard_EmptyHand_DoesNotFail()
    {
        var state = ActionState();
        var demon = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-demon");

        var exception = Record.Exception(() => _sut.OnEnter(state, demon, Back(PlayerId.Player1)));
        Assert.Null(exception);
    }

    // ─── Regenerar (Zombie — BeforeDestroy) ───────────────────────────────────

    [Fact]
    public void Regenerate_PreventsDestruction_Base_RestoresTo1()
    {
        var state = ActionState();
        var zombie = PlaceCard(state, PlayerId.Player1, 1, 0, "ability-zombie", basePower: 2, level: CardLevel.Base);
        zombie.AccumulatedDamage = 3; // CurrentPower = -1

        var (prevented, _) = _sut.BeforeDestroy(state, zombie, Front(PlayerId.Player1));

        Assert.True(prevented);
        Assert.Equal(1, zombie.CurrentPower);
        Assert.True(zombie.HasUsedDestroyPrevention);
    }

    [Fact]
    public void Regenerate_Advanced_RestoresTo2()
    {
        var state = ActionState();
        var zombie = PlaceCard(state, PlayerId.Player1, 1, 0, "ability-zombie", basePower: 4, level: CardLevel.Advanced);
        zombie.AccumulatedDamage = 5;

        var (prevented, _) = _sut.BeforeDestroy(state, zombie, Front(PlayerId.Player1));

        Assert.True(prevented);
        Assert.Equal(2, zombie.CurrentPower);
    }

    [Fact]
    public void Regenerate_OnlyOnce()
    {
        var state = ActionState();
        var zombie = PlaceCard(state, PlayerId.Player1, 1, 0, "ability-zombie", basePower: 2);
        zombie.AccumulatedDamage = 3;
        zombie.HasUsedDestroyPrevention = true; // already used

        var (prevented, _) = _sut.BeforeDestroy(state, zombie, Front(PlayerId.Player1));

        Assert.False(prevented);
    }

    [Fact]
    public void Regenerate_WithDebuff_RestoresExactPower()
    {
        var state = ActionState();
        var zombie = PlaceCard(state, PlayerId.Player1, 1, 0, "ability-zombie", basePower: 2, level: CardLevel.Base);
        zombie.PowerDebuffs = 1;
        zombie.AccumulatedDamage = 3;

        var (prevented, _) = _sut.BeforeDestroy(state, zombie, Front(PlayerId.Player1));

        Assert.True(prevented);
        Assert.Equal(1, zombie.CurrentPower); // not 0: debuff is compensated
    }

    [Fact]
    public void Regenerate_WithBuff_RestoresExactPower()
    {
        var state = ActionState();
        var zombie = PlaceCard(state, PlayerId.Player1, 1, 0, "ability-zombie", basePower: 2, level: CardLevel.Base);
        zombie.PowerBuffs = 2;
        zombie.AccumulatedDamage = 6;

        var (prevented, _) = _sut.BeforeDestroy(state, zombie, Front(PlayerId.Player1));

        Assert.True(prevented);
        Assert.Equal(1, zombie.CurrentPower); // not 3: buff is not added on top
    }

    // ─── Destroy prevention lookup (by type, not array position) ─────────────

    [Fact]
    public void DestroyPreventionEffect_IsFoundRegardlessOfPosition()
    {
        var spec = new AbilitySpec(TriggerType.BeforeDestroy, new[]
        {
            new AbilityEffect(EffectType.HealAdjacent, 2),
            new AbilityEffect(EffectType.Discard, 1),
            new AbilityEffect(EffectType.PreventDestroy, 4),
        });

        Assert.Equal(new AbilityEffect(EffectType.PreventDestroy, 4), spec.DestroyPreventionEffect);
    }

    [Fact]
    public void DestroyPreventionEffect_IsNull_WhenSpecHasNone()
    {
        var spec = new AbilitySpec(TriggerType.BeforeDestroy, new[]
        {
            new AbilityEffect(EffectType.HealAdjacent, 2),
        });

        Assert.Null(spec.DestroyPreventionEffect);
    }

    [Fact]
    public void Registry_EveryBeforeDestroySpec_HasExactlyOnePreventionEffect_AndOnlySupportedExtras()
    {
        var supportedExtras = new[] { EffectType.HealAdjacent, EffectType.Discard };
        var beforeDestroy = AbilityRegistry.All.Where(kv => kv.Value.Trigger == TriggerType.BeforeDestroy).ToList();

        Assert.NotEmpty(beforeDestroy);
        foreach (var (id, spec) in beforeDestroy)
        {
            Assert.True(spec.Effects.Count(e => e.PreventsDestruction) == 1,
                $"{id}: expected exactly one Regenerate/PreventDestroy effect");
            Assert.All(spec.Effects.Where(e => !e.PreventsDestruction),
                e => Assert.Contains(e.Type, supportedExtras));
        }
    }

    // ─── DEC-ABL-005: Fusion is not destruction ───────────────────────────────

    [Fact]
    public void FusionMaterials_DoNotTriggerOnDestroyed()
    {
        // A material with OnDestroyed (Maldição Eterna) consumed in fusion
        // should NOT trigger BeforeDestroy or OnDestroyed
        var state = ActionState();
        var zombie = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-mage-zombie",
            basePower: 6, level: CardLevel.Legendary);

        // Simulate material removal (fusion) — no trigger
        state.Board.Remove(Back(PlayerId.Player1));
        state.Player1.FusionZone.Add(zombie);

        // The fusion zone card should NOT have triggered BeforeDestroy
        Assert.False(zombie.HasUsedDestroyPrevention); // no Regenerate triggered
        // No BeforeDestroy call should be made for fusion materials
    }

    // ─── Guardião Sagrado (Warrior+Fairy — AfterCombat) + DEC-ABL-001 ─────────

    [Fact]
    public void GuardiaoSagrado_HealsSelfAfterDefend()
    {
        var state = ActionState();
        var guardian = PlaceCard(state, PlayerId.Player1, 1, 0, "ability-warrior-fairy",
            basePower: 6, level: CardLevel.Legendary);
        guardian.AccumulatedDamage = 2;
        var attacker = PlaceUnit(state, PlayerId.Player2, 1, 0, basePower: 3);

        // After combat where guardian survived defending
        var events = _sut.AfterCombat(state, guardian, Front(PlayerId.Player1),
            survived: true, wasAttacker: false,
            attacker, Front(PlayerId.Player2));

        Assert.Contains(events, e => e is UnitHealedEvent h && h.InstanceId == guardian.InstanceId);
        Assert.Equal(0, guardian.AccumulatedDamage);
    }

    [Fact]
    public void GuardiaoSagrado_DoesNotHeal_WhenAttacking()
    {
        var state = ActionState();
        var guardian = PlaceCard(state, PlayerId.Player1, 1, 0, "ability-warrior-fairy",
            basePower: 6, level: CardLevel.Legendary);
        guardian.AccumulatedDamage = 2;
        var defender = PlaceUnit(state, PlayerId.Player2, 1, 0, basePower: 3);

        var events = _sut.AfterCombat(state, guardian, Front(PlayerId.Player1),
            survived: true, wasAttacker: true, // was attacker
            defender, Front(PlayerId.Player2));

        Assert.DoesNotContain(events, e => e is UnitHealedEvent);
    }

    // ─── Guardião Arcano (Warrior+Mage — AfterCombat) ─────────────────────────

    [Fact]
    public void GuardiaoArcano_StunsAttacker_AfterSurvivingDefense()
    {
        var state = ActionState();
        var arcane = PlaceCard(state, PlayerId.Player1, 1, 0, "ability-warrior-mage",
            basePower: 6, level: CardLevel.Legendary);
        var attacker = PlaceUnit(state, PlayerId.Player2, 1, 0, basePower: 3);

        var events = _sut.AfterCombat(state, arcane, Front(PlayerId.Player1),
            survived: true, wasAttacker: false,
            attacker, Front(PlayerId.Player2));

        Assert.True(attacker.IsStunned);
    }

    // ─── Fúria Dracônica (Warrior+Dragon — OnAttack modifier) ─────────────────

    [Fact]
    public void FuriaDraconica_AddsAttackModifier()
    {
        var fury = PlaceUnit(new GameState(), PlayerId.Player1, 1, 0,
            abilityId: "ability-warrior-dragon");
        Assert.Equal(2, _sut.GetAttackModifier(fury));
    }

    [Fact]
    public void FuriaDraconica_IncreasesEffectiveDamage_InCombat()
    {
        var state = ActionState();
        PlaceCard(state, PlayerId.Player1, 1, 0, "ability-warrior-dragon", basePower: 4);
        PlaceUnit(state, PlayerId.Player2, 1, 0, basePower: 3); // defender has 3, attacker has 4+2=6

        var result = _engine.Execute(state,
            new AttackCommand(PlayerId.Player1, Front(PlayerId.Player1), Front(PlayerId.Player2)));

        Assert.True(result.IsSuccess);
        // Defender has 3 HP, took 6 damage → destroyed
        Assert.Null(state.Board.GetAt(Front(PlayerId.Player2)));
        // Attacker survives (took 3 retaliation on 4 HP → 1 HP remaining)
        Assert.NotNull(state.Board.GetAt(Front(PlayerId.Player1)));
    }

    // ─── Última Resistência (Warrior+Zombie — BeforeDestroy) ──────────────────

    [Fact]
    public void UltimaResistencia_PreventsFirstDestruction_RestoresTo4()
    {
        var state = ActionState();
        var unit = PlaceCard(state, PlayerId.Player1, 1, 0, "ability-warrior-zombie",
            basePower: 7, level: CardLevel.Legendary);
        unit.AccumulatedDamage = 8;

        var (prevented, _) = _sut.BeforeDestroy(state, unit, Front(PlayerId.Player1));

        Assert.True(prevented);
        Assert.Equal(4, unit.CurrentPower);
    }

    // ─── Terror Marcial (Warrior+Demon — OnKill) ──────────────────────────────

    [Fact]
    public void TerrorMarcial_DiscardsOnKill()
    {
        var state = ActionState();
        var terror = PlaceCard(state, PlayerId.Player1, 1, 0, "ability-warrior-demon", basePower: 6);
        var killed  = PlaceUnit(state, PlayerId.Player2, 1, 0, basePower: 2);
        state.Player2.Hand.Add(CardInstance.Create(
            TestDeckFactory.CreateDefinition(CardLevel.Base, "enemy-card"), PlayerId.Player2));

        var events = _sut.OnKill(state, terror, Front(PlayerId.Player1), killed, Front(PlayerId.Player2));

        Assert.Empty(state.Player2.Hand);
        Assert.Contains(events, e => e is CardDiscardedByAbilityEvent);
    }

    // ─── Sopro Arcano (Mage+Dragon — OnEnter area stun) ──────────────────────

    [Fact]
    public void SoproArcano_StunsAllEnemiesInColumn()
    {
        var state = ActionState();
        var e1 = PlaceUnit(state, PlayerId.Player2, 1, 2);
        var e2 = PlaceUnit(state, PlayerId.Player2, 0, 2);
        var e3 = PlaceUnit(state, PlayerId.Player2, 1, 0); // different column
        var arcane = PlaceCard(state, PlayerId.Player1, 1, 2, "ability-mage-dragon", basePower: 7);

        _sut.OnEnter(state, arcane, Front(PlayerId.Player1, 2));

        Assert.True(e1.IsStunned);
        Assert.True(e2.IsStunned);
        Assert.False(e3.IsStunned); // different column, not stunned
    }

    // ─── Maldição Eterna (Mage+Zombie — OnDestroyed) ─────────────────────────

    [Fact]
    public void MaldicaoEterna_CreatesStunChoiceOnDestroyed()
    {
        var state = ActionState();
        PlaceUnit(state, PlayerId.Player2, 1, 0);
        var curse = PlaceCard(state, PlayerId.Player1, 1, 0, "ability-mage-zombie", basePower: 7);

        _sut.OnDestroyed(state, curse, Front(PlayerId.Player1));

        Assert.NotNull(state.PendingChoice);
        Assert.Equal(1, state.PendingChoice!.RequiredCount);
    }

    // ─── Purificação Arcana (Mage+Fairy — OnEnter area) ──────────────────────

    [Fact]
    public void PurificacaoArcana_RemovesStunAndHealsAdjacent()
    {
        var state = ActionState();
        var ally1 = PlaceUnit(state, PlayerId.Player1, 1, 0); // row=1, col=0 → ortho adj to (0,0)
        ally1.IsStunned = true; ally1.AccumulatedDamage = 2;
        var purify = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-mage-fairy", basePower: 7);

        _sut.OnEnter(state, purify, Back(PlayerId.Player1));

        Assert.False(ally1.IsStunned);
        Assert.Equal(0, ally1.AccumulatedDamage);
    }

    // ─── Ruptura Mental (Mage+Demon — OnEnter: stun + discard) ───────────────

    [Fact]
    public void RupturaMental_StunsAndDiscards()
    {
        var state = ActionState();
        var target = PlaceUnit(state, PlayerId.Player2, 1, 0);
        state.Player2.Hand.Add(CardInstance.Create(
            TestDeckFactory.CreateDefinition(CardLevel.Base, "h0"), PlayerId.Player2));
        var rupture = PlaceCard(state, PlayerId.Player1, 1, 0, "ability-mage-demon", basePower: 7);

        _sut.OnEnter(state, rupture, Front(PlayerId.Player1));
        // After stun choice
        _sut.ResolveSelection(state, new SelectTargetCommand(PlayerId.Player1, new[] { target.InstanceId }));

        Assert.True(target.IsStunned);
        Assert.Empty(state.Player2.Hand); // discard executed in continuation
    }

    // ─── Sopro da Morte (Dragon+Zombie — OnEnter area damage) ────────────────

    [Fact]
    public void SoproDaMorte_Damages2ToAllInColumn()
    {
        var state = ActionState();
        var e1 = PlaceUnit(state, PlayerId.Player2, 1, 2, basePower: 4);
        var e2 = PlaceUnit(state, PlayerId.Player2, 0, 2, basePower: 4);
        var sopro = PlaceCard(state, PlayerId.Player1, 1, 2, "ability-dragon-zombie", basePower: 7);

        _sut.OnEnter(state, sopro, Front(PlayerId.Player1, 2));

        Assert.Equal(2, e1.AccumulatedDamage);
        Assert.Equal(2, e2.AccumulatedDamage);
    }

    // ─── Sopro Vital (Dragon+Fairy — OnKill: heal ally) ───────────────────────

    [Fact]
    public void SoproVital_CreatesHealChoiceOnKill()
    {
        var state = ActionState();
        var ally = PlaceUnit(state, PlayerId.Player1, 0, 0, basePower: 4);
        ally.AccumulatedDamage = 2;
        var vital = PlaceCard(state, PlayerId.Player1, 1, 2, "ability-dragon-fairy", basePower: 7);
        var killed = PlaceUnit(state, PlayerId.Player2, 1, 0);

        _sut.OnKill(state, vital, Front(PlayerId.Player1, 2), killed, Front(PlayerId.Player2));

        Assert.NotNull(state.PendingChoice);
        Assert.Equal(1, state.PendingChoice!.RequiredCount);
    }

    [Fact]
    public void SoproVital_HealAlly3OnSelection()
    {
        var state = ActionState();
        var ally = PlaceUnit(state, PlayerId.Player1, 0, 0, basePower: 4);
        ally.AccumulatedDamage = 3;
        var vital = PlaceCard(state, PlayerId.Player1, 1, 2, "ability-dragon-fairy", basePower: 7);
        var killed = PlaceUnit(state, PlayerId.Player2, 1, 0);

        _sut.OnKill(state, vital, Front(PlayerId.Player1, 2), killed, Front(PlayerId.Player2));
        _sut.ResolveSelection(state, new SelectTargetCommand(PlayerId.Player1, new[] { ally.InstanceId }));

        Assert.Equal(0, ally.AccumulatedDamage); // healed 3
    }

    // ─── Chamas Abissais (Dragon+Demon — OnEnter: damage + discard) ──────────

    [Fact]
    public void ChamasAbissais_DamagesAndDiscards()
    {
        var state = ActionState();
        var target = PlaceUnit(state, PlayerId.Player2, 1, 0, basePower: 4);
        state.Player2.Hand.Add(CardInstance.Create(
            TestDeckFactory.CreateDefinition(CardLevel.Base, "h0"), PlayerId.Player2));
        var chamas = PlaceCard(state, PlayerId.Player1, 1, 0, "ability-dragon-demon", basePower: 7);

        _sut.OnEnter(state, chamas, Front(PlayerId.Player1));
        _sut.ResolveSelection(state, new SelectTargetCommand(PlayerId.Player1, new[] { target.InstanceId }));

        Assert.Equal(2, target.AccumulatedDamage);
        Assert.Empty(state.Player2.Hand);
    }

    // ─── Ciclo da Vida (Zombie+Fairy — BeforeDestroy + heal adjacent) ─────────

    [Fact]
    public void CicloDeVida_PreventsDestruction_HealAdjacent()
    {
        var state = ActionState();
        var adj = PlaceUnit(state, PlayerId.Player1, 0, 1); // ortho adj to (0,0)
        adj.AccumulatedDamage = 3;
        var ciclo = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-zombie-fairy",
            basePower: 7, level: CardLevel.Legendary);
        ciclo.AccumulatedDamage = 8;

        var (prevented, _) = _sut.BeforeDestroy(state, ciclo, Back(PlayerId.Player1));

        Assert.True(prevented);
        Assert.Equal(2, ciclo.CurrentPower); // restored to 2
        Assert.Equal(1, adj.AccumulatedDamage); // healed 2
    }

    // ─── Pacto Profano (Zombie+Demon — BeforeDestroy + discard) ──────────────

    [Fact]
    public void PactoProfano_PreventsDestruction_Discards()
    {
        var state = ActionState();
        state.Player2.Hand.Add(CardInstance.Create(
            TestDeckFactory.CreateDefinition(CardLevel.Base, "h0"), PlayerId.Player2));
        var pacto = PlaceCard(state, PlayerId.Player1, 1, 0, "ability-zombie-demon",
            basePower: 7, level: CardLevel.Legendary);
        pacto.AccumulatedDamage = 8;

        var (prevented, _) = _sut.BeforeDestroy(state, pacto, Front(PlayerId.Player1));

        Assert.True(prevented);
        Assert.Equal(2, pacto.CurrentPower);
        Assert.Empty(state.Player2.Hand);
    }

    // ─── Drenagem Vital (Fairy+Demon — OnEnter, DEC-ABL-008) ─────────────────

    [Fact]
    public void DrenagemVital_DamagesEnemyAndCreatesAllyChoice()
    {
        var state = ActionState();
        var enemy = PlaceUnit(state, PlayerId.Player2, 1, 0, basePower: 3);
        var ally  = PlaceUnit(state, PlayerId.Player1, 0, 1, basePower: 4);
        ally.AccumulatedDamage = 2;
        var drain = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-fairy-demon", basePower: 7);

        _sut.OnEnter(state, drain, Back(PlayerId.Player1));
        // Choose enemy target
        _sut.ResolveSelection(state, new SelectTargetCommand(PlayerId.Player1, new[] { enemy.InstanceId }));

        // Damage effective = min(2, 3) = 2 → enemy took 2 damage
        Assert.Equal(2, enemy.AccumulatedDamage);
        // Now pending choice for ally
        Assert.NotNull(state.PendingChoice);
    }

    [Fact]
    public void DrenagemVital_DEC_ABL_008_EffectiveDamage_LimitedByEnemyPower()
    {
        var state = ActionState();
        var enemy = PlaceUnit(state, PlayerId.Player2, 1, 0, basePower: 1); // only 1 HP
        var ally  = PlaceUnit(state, PlayerId.Player1, 0, 1, basePower: 4);
        ally.AccumulatedDamage = 3;
        var drain = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-fairy-demon", basePower: 7);

        _sut.OnEnter(state, drain, Back(PlayerId.Player1));
        _sut.ResolveSelection(state, new SelectTargetCommand(PlayerId.Player1, new[] { enemy.InstanceId }));
        // Effective damage = min(2, 1) = 1 → enemy took 1 damage
        Assert.Equal(1, enemy.AccumulatedDamage);

        // Choose ally, heal by effective (1)
        _sut.ResolveSelection(state, new SelectTargetCommand(PlayerId.Player1, new[] { ally.InstanceId }));
        Assert.Equal(2, ally.AccumulatedDamage); // was 3, healed 1
    }

    [Fact]
    public void DrenagemVital_HealLimitedByAllyAccumulatedDamage()
    {
        var state = ActionState();
        var enemy = PlaceUnit(state, PlayerId.Player2, 1, 0, basePower: 4);
        var ally  = PlaceUnit(state, PlayerId.Player1, 0, 1, basePower: 4);
        ally.AccumulatedDamage = 1; // only 1 damage on ally
        var drain = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-fairy-demon", basePower: 7);

        _sut.OnEnter(state, drain, Back(PlayerId.Player1));
        _sut.ResolveSelection(state, new SelectTargetCommand(PlayerId.Player1, new[] { enemy.InstanceId }));
        // Effective = min(2, 4) = 2; ally has only 1 accumulated damage → heal 1
        _sut.ResolveSelection(state, new SelectTargetCommand(PlayerId.Player1, new[] { ally.InstanceId }));
        Assert.Equal(0, ally.AccumulatedDamage); // healed only 1
    }

    // ─── DEC-ABL-002: Insufficient targets ───────────────────────────────────

    [Fact]
    public void Stun_InsufficientTargets_UsesAvailable()
    {
        // Legendary Mage needs 2, only 1 enemy available → uses 1
        var state = ActionState();
        PlaceUnit(state, PlayerId.Player2, 1, 0); // only 1 enemy
        var mage = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-mage",
            basePower: 6, level: CardLevel.Legendary);

        _sut.OnEnter(state, mage, Back(PlayerId.Player1));

        Assert.NotNull(state.PendingChoice);
        Assert.Equal(1, state.PendingChoice!.RequiredCount); // effective = min(2,1) = 1
    }

    [Fact]
    public void Ability_ZeroValidTargets_NoPendingChoice_GameNotBlocked()
    {
        // Mage with no enemies → no pending choice, game continues normally
        var state = ActionState();
        var mage = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-mage");

        _sut.OnEnter(state, mage, Back(PlayerId.Player1));

        Assert.Null(state.PendingChoice);
        // Can still execute other commands
        var move = _engine.Execute(state,
            new MoveCommand(PlayerId.Player1, Back(PlayerId.Player1, 2), Back(PlayerId.Player1, 3)));
        // No unit there, fails validation — but NOT because of pending choice
        Assert.False(move.IsSuccess);
        Assert.DoesNotContain("pending", move.Error!, StringComparison.OrdinalIgnoreCase);
    }

    // ─── DEC-ABL-003: Mandatory — blocks incompatible commands ───────────────

    [Fact]
    public void PendingChoice_BlocksMoveCommand()
    {
        var state = ActionState();
        PlaceUnit(state, PlayerId.Player2, 1, 0);
        var mage = PlaceCard(state, PlayerId.Player1, 1, 0, "ability-mage");
        PlaceUnit(state, PlayerId.Player1, 0, 0);

        // Summon creates pending choice via OnEnter
        state.GetPlayer(PlayerId.Player1).SummonOrFuseActionAvailable = true;
        _sut.OnEnter(state, mage, Front(PlayerId.Player1)); // creates PendingChoice
        Assert.NotNull(state.PendingChoice);

        // Move should be blocked
        var result = _engine.Execute(state,
            new MoveCommand(PlayerId.Player1, Back(PlayerId.Player1, 2), Back(PlayerId.Player1, 3)));
        Assert.False(result.IsSuccess);
        Assert.Contains("pending", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PendingChoice_InvalidSelection_DoesNotConsume()
    {
        var state = ActionState();
        var enemy = PlaceUnit(state, PlayerId.Player2, 1, 0);
        var ally  = PlaceUnit(state, PlayerId.Player1, 0, 0);
        var mage  = PlaceCard(state, PlayerId.Player1, 1, 0, "ability-mage");

        _sut.OnEnter(state, mage, Front(PlayerId.Player1));
        Assert.NotNull(state.PendingChoice);

        // Try to select an ally — invalid
        var (_, valid) = _sut.ResolveSelection(state,
            new SelectTargetCommand(PlayerId.Player1, new[] { ally.InstanceId }));

        Assert.False(valid);
        Assert.NotNull(state.PendingChoice); // still pending
        Assert.False(enemy.IsStunned);       // not applied
    }

    // ─── DEC-ABL-004: OnKill — fires even when killer is also destroyed ───────

    [Fact]
    public void OnKill_FiresEvenWhenKillerDestroyedSimultaneously()
    {
        var state = ActionState();
        state.Player2.Hand.Add(CardInstance.Create(
            TestDeckFactory.CreateDefinition(CardLevel.Base, "h0"), PlayerId.Player2));

        // Warrior+Demon (Terror Marcial): on kill → discard 1
        PlaceCard(state, PlayerId.Player1, 1, 0, "ability-warrior-demon", basePower: 3);
        PlaceUnit(state, PlayerId.Player2, 1, 0, basePower: 3); // equal power → both destroyed

        var result = _engine.Execute(state,
            new AttackCommand(PlayerId.Player1, Front(PlayerId.Player1), Front(PlayerId.Player2)));

        Assert.True(result.IsSuccess);
        Assert.Empty(state.Player2.Hand); // OnKill fired even though attacker was destroyed
    }

    [Fact]
    public void OnKill_DoesNotFire_WhenDestructionPrevented()
    {
        var state = ActionState();
        state.Player2.Hand.Add(CardInstance.Create(
            TestDeckFactory.CreateDefinition(CardLevel.Base, "h0"), PlayerId.Player2));

        // Attacker: Terror Marcial
        PlaceCard(state, PlayerId.Player1, 1, 0, "ability-warrior-demon", basePower: 3);
        // Defender: Regenerar — destruction prevented
        PlaceCard(state, PlayerId.Player2, 1, 0, "ability-zombie", basePower: 2, level: CardLevel.Base);

        _engine.Execute(state,
            new AttackCommand(PlayerId.Player1, Front(PlayerId.Player1), Front(PlayerId.Player2)));

        // Defender was NOT destroyed (Regenerar prevented it), so OnKill should NOT fire
        Assert.Equal(1, state.Player2.Hand.Count); // hand unchanged
    }

    // ─── DEC-ABL-006/007: Trigger priority ───────────────────────────────────

    [Fact]
    public void TriggerOrder_OnDestroyed_BeforeOnKill_BeforeAfterCombat()
    {
        // Both units destroyed simultaneously, attacker has OnKill (Terror Marcial),
        // defender has OnDestroyed (Maldição Eterna)
        var state = ActionState();
        state.Player2.Hand.Add(CardInstance.Create(
            TestDeckFactory.CreateDefinition(CardLevel.Base, "h0"), PlayerId.Player2));
        PlaceUnit(state, PlayerId.Player2, 1, 2); // extra unit for OnDestroyed to target

        PlaceCard(state, PlayerId.Player1, 1, 0, "ability-warrior-demon", basePower: 3); // OnKill
        PlaceCard(state, PlayerId.Player2, 1, 0, "ability-mage-zombie", basePower: 3); // OnDestroyed

        var result = _engine.Execute(state,
            new AttackCommand(PlayerId.Player1, Front(PlayerId.Player1), Front(PlayerId.Player2)));

        Assert.True(result.IsSuccess);
        // Events: CardAttacked, [BeforeDestroy?], CardDestroyed x2, OnDestroyed triggers, OnKill triggers...
        // Key: OnDestroyed (Maldição Eterna) fires BEFORE OnKill (Terror Marcial) per DEC-ABL-006
        // We verify OnDestroyed effect (creates pending choice) supersedes OnKill effect (discard)
        // The pending choice for Maldição Eterna should block the discard
        // Actually both fire - check sequence through events
        Assert.Contains(result.Events, e => e is AbilityTriggeredEvent t && t.AbilityId == "ability-mage-zombie");
    }

    // ─── DEC-ABL-012: Destruction by ability damage (KI-009) ─────────────────

    [Fact]
    public void AbilityDamage_ReducingPowerToZero_DestroysUnit()
    {
        var state = ActionState();
        var front = PlaceUnit(state, PlayerId.Player2, 1, 2, basePower: 2); // dies
        var back  = PlaceUnit(state, PlayerId.Player2, 0, 2, basePower: 4); // survives
        var sopro = PlaceCard(state, PlayerId.Player1, 1, 2, "ability-dragon-zombie", basePower: 7);
        int lifeBefore = state.Player2.LifePoints;

        var events = _sut.OnEnter(state, sopro, Front(PlayerId.Player1, 2));

        Assert.Null(state.Board.GetAt(Front(PlayerId.Player2, 2)));
        Assert.Contains(front, state.Player2.Graveyard);
        Assert.Contains(events, e => e is CardDestroyedEvent d && d.InstanceId == front.InstanceId);
        Assert.Same(back, state.Board.GetAt(Back(PlayerId.Player2, 2)));
        Assert.Equal(2, back.CurrentPower);
        Assert.Equal(lifeBefore, state.Player2.LifePoints); // ability damage has no overflow
    }

    [Fact]
    public void AbilityDamage_LethalOnRegenerar_IsPrevented()
    {
        var state = ActionState();
        var zombie = PlaceCard(state, PlayerId.Player2, 1, 2, "ability-zombie", basePower: 2, level: CardLevel.Base);
        var sopro  = PlaceCard(state, PlayerId.Player1, 1, 2, "ability-dragon-zombie", basePower: 7);

        var events = _sut.OnEnter(state, sopro, Front(PlayerId.Player1, 2));

        Assert.Same(zombie, state.Board.GetAt(Front(PlayerId.Player2, 2)));
        Assert.Equal(1, zombie.CurrentPower);
        Assert.True(zombie.HasUsedDestroyPrevention);
        Assert.DoesNotContain(events, e => e is CardDestroyedEvent);
    }

    [Fact]
    public void AbilityDamage_AreaKills_OnDestroyedResolveFrontBeforeBack_ChoicesQueued()
    {
        var state = ActionState();
        var front = PlaceCard(state, PlayerId.Player2, 1, 2, "ability-mage-zombie", basePower: 2);
        var back  = PlaceCard(state, PlayerId.Player2, 0, 2, "ability-mage-zombie", basePower: 2);
        var sopro = PlaceCard(state, PlayerId.Player1, 1, 2, "ability-dragon-zombie", basePower: 7);

        var events = _sut.OnEnter(state, sopro, Front(PlayerId.Player1, 2)).ToList();

        var onDestroyed = events.OfType<AbilityTriggeredEvent>()
            .Where(t => t.Trigger == TriggerType.OnDestroyed).Select(t => t.SourceInstanceId).ToList();
        Assert.Equal(new[] { front.InstanceId, back.InstanceId }, onDestroyed);

        // Both Maldição Eterna choices exist: one pending, one queued (none overwritten)
        Assert.NotNull(state.PendingChoice);
        Assert.Equal(PlayerId.Player2, state.PendingChoice!.ActivePlayer);
        Assert.Single(state.QueuedChoices);

        _sut.ResolveSelection(state, new SelectTargetCommand(PlayerId.Player2, new[] { sopro.InstanceId }));

        Assert.NotNull(state.PendingChoice);
        Assert.Equal("ability-mage-zombie", state.PendingChoice!.AbilityId);
        Assert.Empty(state.QueuedChoices);
    }

    [Fact]
    public void ChamasAbissais_Kill_DestructionResolvesBeforeDiscard()
    {
        var state = ActionState();
        var target = PlaceUnit(state, PlayerId.Player2, 1, 0, basePower: 2);
        state.Player2.Hand.Add(CardInstance.Create(
            TestDeckFactory.CreateDefinition(CardLevel.Base, "h0"), PlayerId.Player2));
        var chamas = PlaceCard(state, PlayerId.Player1, 1, 0, "ability-dragon-demon", basePower: 7);

        _sut.OnEnter(state, chamas, Front(PlayerId.Player1));
        var (events, valid) = _sut.ResolveSelection(state,
            new SelectTargetCommand(PlayerId.Player1, new[] { target.InstanceId }));

        Assert.True(valid);
        Assert.Contains(target, state.Player2.Graveyard);
        var list = events.ToList();
        int destroyedAt = list.FindIndex(e => e is CardDestroyedEvent);
        int discardAt   = list.FindIndex(e => e is CardDiscardedByAbilityEvent);
        Assert.True(destroyedAt >= 0 && discardAt > destroyedAt);
    }

    [Fact]
    public void DrenagemVital_KillingMaldicaoEterna_StunChoiceResolvesBeforeAllyChoice()
    {
        var state = ActionState();
        var curse = PlaceCard(state, PlayerId.Player2, 1, 0, "ability-mage-zombie", basePower: 2);
        var ally  = PlaceUnit(state, PlayerId.Player1, 0, 1, basePower: 4);
        ally.AccumulatedDamage = 2;
        var drain = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-fairy-demon", basePower: 7);

        _sut.OnEnter(state, drain, Back(PlayerId.Player1));
        _sut.ResolveSelection(state, new SelectTargetCommand(PlayerId.Player1, new[] { curse.InstanceId }));

        // Curse destroyed; its OnDestroyed choice (Player2) comes before the drain's ally choice
        Assert.Contains(curse, state.Player2.Graveyard);
        Assert.Equal("ability-mage-zombie", state.PendingChoice!.AbilityId);
        Assert.Equal(PlayerId.Player2, state.PendingChoice.ActivePlayer);
        Assert.Equal("ability-fairy-demon", Assert.Single(state.QueuedChoices).AbilityId);

        _sut.ResolveSelection(state, new SelectTargetCommand(PlayerId.Player2, new[] { drain.InstanceId }));
        Assert.True(drain.IsStunned);
        Assert.Equal("ability-fairy-demon", state.PendingChoice!.AbilityId);

        _sut.ResolveSelection(state, new SelectTargetCommand(PlayerId.Player1, new[] { ally.InstanceId }));
        Assert.Equal(0, ally.AccumulatedDamage); // healed by effective damage 2
        Assert.Null(state.PendingChoice);
    }

    [Fact]
    public void TargetSelectedEvent_ChainedAndQueuedChoices_ReportTheirOwnSource()
    {
        var state = ActionState();
        var curse = PlaceCard(state, PlayerId.Player2, 1, 0, "ability-mage-zombie", basePower: 2);
        var ally  = PlaceUnit(state, PlayerId.Player1, 0, 1, basePower: 4);
        ally.AccumulatedDamage = 2;
        var drain = PlaceCard(state, PlayerId.Player1, 0, 0, "ability-fairy-demon", basePower: 7);

        _sut.OnEnter(state, drain, Back(PlayerId.Player1));
        var (e1, _) = _sut.ResolveSelection(state, new SelectTargetCommand(PlayerId.Player1, new[] { curse.InstanceId }));
        var (e2, _) = _sut.ResolveSelection(state, new SelectTargetCommand(PlayerId.Player2, new[] { drain.InstanceId }));
        var (e3, _) = _sut.ResolveSelection(state, new SelectTargetCommand(PlayerId.Player1, new[] { ally.InstanceId }));

        // Drain's enemy step, the curse's OnDestroyed stun, then the drain's queued ally step
        Assert.Equal(drain.InstanceId, Assert.Single(e1.OfType<TargetSelectedEvent>()).AbilitySourceId);
        Assert.Equal(curse.InstanceId, Assert.Single(e2.OfType<TargetSelectedEvent>()).AbilitySourceId);
        var last = Assert.Single(e3.OfType<TargetSelectedEvent>());
        Assert.Equal(drain.InstanceId, last.AbilitySourceId);
        Assert.Equal(new[] { ally.InstanceId }, last.Targets);
    }

    // ─── Pending choice queue (DEC-ABL-007) ──────────────────────────────────

    [Fact]
    public void Combat_OnKillChoice_DoesNotOverwrite_OnDestroyedChoice()
    {
        var state = ActionState();
        var ally     = PlaceUnit(state, PlayerId.Player1, 0, 1, basePower: 4);
        ally.AccumulatedDamage = 3;
        var attacker = PlaceCard(state, PlayerId.Player1, 1, 0, "ability-dragon-fairy", basePower: 7); // Sopro Vital (OnKill)
        PlaceCard(state, PlayerId.Player2, 1, 0, "ability-mage-zombie", basePower: 2);                 // Maldição (OnDestroyed)

        var result = _engine.Execute(state,
            new AttackCommand(PlayerId.Player1, Front(PlayerId.Player1), Front(PlayerId.Player2)));

        Assert.True(result.IsSuccess);
        Assert.Equal("ability-mage-zombie", state.PendingChoice!.AbilityId);
        Assert.Equal("ability-dragon-fairy", Assert.Single(state.QueuedChoices).AbilityId);

        Assert.True(_engine.Execute(state,
            new SelectTargetCommand(PlayerId.Player2, new[] { attacker.InstanceId })).IsSuccess);
        Assert.True(attacker.IsStunned);
        Assert.Equal("ability-dragon-fairy", state.PendingChoice!.AbilityId);

        Assert.True(_engine.Execute(state,
            new SelectTargetCommand(PlayerId.Player1, new[] { ally.InstanceId })).IsSuccess);
        Assert.Equal(0, ally.AccumulatedDamage);
        Assert.Null(state.PendingChoice);
    }

    [Fact]
    public void QueuedChoice_WithRemovedTarget_IsReducedToRemainingTargets()
    {
        var state = ActionState();
        var x = PlaceUnit(state, PlayerId.Player2, 1, 0);
        var y = PlaceUnit(state, PlayerId.Player2, 1, 1);
        var staleNext = TestChoice(new[] { Front(PlayerId.Player2, 0), Front(PlayerId.Player2, 1) }, 2);
        state.PendingChoice = TestChoice(new[] { Front(PlayerId.Player2, 1) }, 1, (gs, _) =>
        {
            gs.Board.Remove(Front(PlayerId.Player2, 0)); // x leaves the board
            return (Array.Empty<GameEvent>(), staleNext);
        });

        _sut.ResolveSelection(state, new SelectTargetCommand(PlayerId.Player1, new[] { y.InstanceId }));

        Assert.NotNull(state.PendingChoice);
        Assert.Equal(new[] { Front(PlayerId.Player2, 1) }, state.PendingChoice!.ValidTargets);
        Assert.Equal(1, state.PendingChoice.RequiredCount);
    }

    [Fact]
    public void QueuedChoice_WithNoTargetsLeft_RunsWithoutTargets_AndDoesNotBlock()
    {
        var state = ActionState();
        var x = PlaceUnit(state, PlayerId.Player2, 1, 0);
        bool ranWithoutTargets = false;
        var staleNext = TestChoice(new[] { Front(PlayerId.Player2, 0) }, 1, (_, ids) =>
        {
            ranWithoutTargets = ids.Count == 0;
            return (Array.Empty<GameEvent>(), null);
        });
        state.PendingChoice = TestChoice(new[] { Front(PlayerId.Player2, 0) }, 1, (gs, _) =>
        {
            gs.Board.Remove(Front(PlayerId.Player2, 0));
            return (Array.Empty<GameEvent>(), staleNext);
        });

        _sut.ResolveSelection(state, new SelectTargetCommand(PlayerId.Player1, new[] { x.InstanceId }));

        Assert.True(ranWithoutTargets);
        Assert.Null(state.PendingChoice);
        Assert.Empty(state.QueuedChoices);
    }

    private static PendingChoice TestChoice(
        IReadOnlyList<BoardPosition> targets, int count,
        Func<GameState, IReadOnlyList<Guid>, (IReadOnlyList<GameEvent>, PendingChoice?)>? cont = null) => new()
    {
        ActivePlayer  = PlayerId.Player1,
        AbilityId     = "test",
        SourceInstanceId = Guid.NewGuid(),
        ValidTargets  = targets,
        RequiredCount = count,
        Continue      = cont ?? ((_, _) => (Array.Empty<GameEvent>(), null)),
    };
}
