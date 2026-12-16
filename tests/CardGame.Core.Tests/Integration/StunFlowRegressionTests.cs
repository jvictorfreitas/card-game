using CardGame.Core.Catalog;
using CardGame.Core.Commands;
using CardGame.Core.Domain;
using CardGame.Core.Events;
using CardGame.Core.Infrastructure;
using CardGame.Core.Services;
using Xunit;

namespace CardGame.Core.Tests.Integration;

/// <summary>
/// Regression tests for KI-004 / BUG-PT-004 (Atordoar não resolvido), driven end-to-end through
/// TurnEngine with real catalog definitions. The original defect lived in the Godot interaction layer
/// (empty SelectTargetCommand); these tests pin the Core contract the UI depends on.
/// Rules: ABILITIES (Mago 1/1/2 alvos, até o fim do próximo turno do controlador do alvo;
/// impede mover, atacar e retaliar); DEC-ABL-002, DEC-ABL-003, DEC-ABL-008, DEC-ABL-009.
/// </summary>
public class StunFlowRegressionTests
{
    private static readonly CardCatalog Catalog = CardCatalogLoader.LoadEmbedded();

    private static readonly PlayerId P1 = PlayerId.Player1;
    private static readonly PlayerId P2 = PlayerId.Player2;

    // ─── Helpers ──────────────────────────────────────────────────────────────

    private static CardDefinition Def(Faction faction, CardLevel level, string? abilityId = null, Archetype? only = null) =>
        Catalog.All.First(d => d.Faction == faction && d.Level == level
            && (abilityId is null || d.AbilityId == abilityId)
            && (only is null || d.Archetypes.SequenceEqual(new[] { only.Value })));

    private static CardDefinition MageBase     => Def(Faction.Order, CardLevel.Base, "ability-mage");
    private static CardDefinition MageAdvanced => Def(Faction.Order, CardLevel.Advanced, "ability-mage");
    private static CardDefinition MageLegendary => Def(Faction.Order, CardLevel.Legendary, "ability-mage");
    private static CardDefinition OrderWarrior => Def(Faction.Order, CardLevel.Base, only: Archetype.Warrior);
    private static CardDefinition EnemyWarrior => Def(Faction.Destruction, CardLevel.Base, only: Archetype.Warrior);
    private static CardDefinition EnemyAdvancedWarrior => Def(Faction.Destruction, CardLevel.Advanced, only: Archetype.Warrior);

    private static (GameState State, TurnEngine Engine) NewGame()
    {
        var state = new GameState { CurrentPlayer = P1, Phase = TurnPhase.Action, TurnNumber = 1 };
        state.Player1.SummonOrFuseActionAvailable = true;
        foreach (var player in new[] { state.Player1, state.Player2 })
            for (var i = 0; i < 20; i++)
                player.Deck.Add(CardInstance.Create(player.Id == P1 ? OrderWarrior : EnemyWarrior, player.Id));
        return (state, new TurnEngine(new SeededRng(7)));
    }

    private static CardInstance Place(GameState state, BoardPosition pos, CardDefinition def)
    {
        var card = CardInstance.Create(def, pos.Player);
        card.CanMove = true;
        card.CanAttack = true;
        Assert.True(state.Board.TryPlace(pos, card));
        return card;
    }

    private static CardInstance AddToHand(GameState state, PlayerId owner, CardDefinition def)
    {
        var card = CardInstance.Create(def, owner);
        state.GetPlayer(owner).Hand.Add(card);
        return card;
    }

    private static BoardPosition Pos(PlayerId p, int row, int col) => new(p, row, col);

    // ─── Mago Base: fluxo completo (passos 1–13) ─────────────────────────────

    [Fact]
    public void MageBase_FullFlow_StunAppliedChoiceClosedGameContinues_ExpiresAndRestores()
    {
        var (s, engine) = NewGame();
        var mage   = AddToHand(s, P1, MageBase);
        var target = Place(s, Pos(P2, 1, 2), EnemyAdvancedWarrior);
        var attacker = Place(s, Pos(P1, 1, 2), OrderWarrior);
        Place(s, Pos(P1, 0, 4), OrderWarrior);

        // 1. Invocar o Mago
        var summon = engine.Execute(s, new SummonCommand(P1, mage.InstanceId, Pos(P1, 0, 2)));
        Assert.True(summon.IsSuccess, summon.Error);

        // 2. PendingChoice criada para o jogador ativo, 1 alvo
        var choice = Assert.IsType<PendingChoice>(s.PendingChoice);
        Assert.Equal(P1, choice.ActivePlayer);
        Assert.Equal(1, choice.RequiredCount);
        Assert.Contains(Pos(P2, 1, 2), choice.ValidTargets);

        // 3–5. Selecionar, confirmar e processar
        var select = engine.Execute(s, new SelectTargetCommand(P1, new[] { target.InstanceId }));
        Assert.True(select.IsSuccess, select.Error);
        var stunned = Assert.Single(select.Events.OfType<UnitStunnedEvent>());

        // 6. Atordoamento persistido na instância correta
        Assert.Equal(target.InstanceId, stunned.InstanceId);
        Assert.True(target.IsStunned);
        Assert.False(attacker.IsStunned);

        // 7. PendingChoice concluída
        Assert.Null(s.PendingChoice);

        // 8. Ações normais retomadas
        Assert.True(engine.Execute(s, new MoveCommand(P1, Pos(P1, 0, 4), Pos(P1, 1, 4))).IsSuccess);

        // 11. Unidade atordoada não retalia
        var damageBefore = attacker.AccumulatedDamage;
        var attack = engine.Execute(s, new AttackCommand(P1, Pos(P1, 1, 2), Pos(P2, 1, 2)));
        Assert.True(attack.IsSuccess, attack.Error);
        Assert.Equal(damageBefore, attacker.AccumulatedDamage);
        Assert.True(target.CurrentPower > 0, "target must survive to continue the scenario");

        // Turno 2 (controlador do alvo): ainda atordoado
        Assert.True(engine.Execute(s, new EndPhaseCommand(P1)).IsSuccess);
        Assert.True(target.IsStunned);

        // 9. Movimento bloqueado
        var move = engine.Execute(s, new MoveCommand(P2, Pos(P2, 1, 2), Pos(P2, 1, 3)));
        Assert.False(move.IsSuccess);

        // 10. Ataque bloqueado
        var counter = engine.Execute(s, new AttackCommand(P2, Pos(P2, 1, 2), Pos(P1, 1, 2)));
        Assert.False(counter.IsSuccess);

        // 12. Expira ao fim do próximo turno do controlador do alvo
        var endTurn2 = engine.Execute(s, new EndPhaseCommand(P2));
        Assert.True(endTurn2.IsSuccess, endTurn2.Error);
        Assert.Contains(endTurn2.Events.OfType<StunExpiredEvent>(), e => e.InstanceId == target.InstanceId);
        Assert.False(target.IsStunned);

        // 13. Elegibilidade restaurada no próximo turno do controlador
        Assert.True(engine.Execute(s, new EndPhaseCommand(P1)).IsSuccess);
        Assert.True(target.CanMove);
        Assert.True(target.CanAttack);
        Assert.True(engine.Execute(s, new MoveCommand(P2, Pos(P2, 1, 2), Pos(P2, 1, 3))).IsSuccess);
    }

    [Fact]
    public void MageBase_PendingChoice_BlocksGameplayUntilResolved()
    {
        var (s, engine) = NewGame();
        var mage = AddToHand(s, P1, MageBase);
        Place(s, Pos(P2, 1, 2), EnemyWarrior);
        Place(s, Pos(P1, 0, 4), OrderWarrior);
        engine.Execute(s, new SummonCommand(P1, mage.InstanceId, Pos(P1, 0, 2)));

        Assert.False(engine.Execute(s, new MoveCommand(P1, Pos(P1, 0, 4), Pos(P1, 1, 4))).IsSuccess);
        Assert.False(engine.Execute(s, new EndPhaseCommand(P1)).IsSuccess);
        Assert.NotNull(s.PendingChoice);
    }

    // ─── Rejeições (incluindo a manifestação do BUG-PT-004 na fronteira do Core) ─

    [Fact]
    public void EmptySelection_IsRejected_ChoiceKept_NoMutation()
    {
        var (s, engine) = NewGame();
        var mage = AddToHand(s, P1, MageBase);
        var target = Place(s, Pos(P2, 1, 2), EnemyWarrior);
        engine.Execute(s, new SummonCommand(P1, mage.InstanceId, Pos(P1, 0, 2)));
        var choice = s.PendingChoice;

        var result = engine.Execute(s, new SelectTargetCommand(P1, Array.Empty<Guid>()));

        Assert.False(result.IsSuccess);
        Assert.Empty(result.Events);
        Assert.Same(choice, s.PendingChoice);
        Assert.False(target.IsStunned);
    }

    [Fact]
    public void InvalidSelections_AreRejected_ChoiceKept_NoMutation()
    {
        var (s, engine) = NewGame();
        var mage = AddToHand(s, P1, MageBase);
        var target = Place(s, Pos(P2, 1, 2), EnemyWarrior);
        var ally = Place(s, Pos(P1, 0, 4), OrderWarrior);
        engine.Execute(s, new SummonCommand(P1, mage.InstanceId, Pos(P1, 0, 2)));
        var choice = s.PendingChoice;

        Assert.False(engine.Execute(s, new SelectTargetCommand(P1, new[] { ally.InstanceId })).IsSuccess);
        Assert.False(engine.Execute(s, new SelectTargetCommand(P1, new[] { Guid.NewGuid() })).IsSuccess);
        Assert.False(engine.Execute(s, new SelectTargetCommand(P2, new[] { target.InstanceId })).IsSuccess);
        Assert.False(engine.Execute(s, new SelectTargetCommand(P1, new[] { target.InstanceId, target.InstanceId })).IsSuccess);

        Assert.Same(choice, s.PendingChoice);
        Assert.False(target.IsStunned);
        Assert.False(ally.IsStunned);

        // The choice is still resolvable after the rejections
        Assert.True(engine.Execute(s, new SelectTargetCommand(P1, new[] { target.InstanceId })).IsSuccess);
        Assert.True(target.IsStunned);
    }

    // ─── Níveis do Mago ──────────────────────────────────────────────────────

    [Fact]
    public void MageAdvanced_RequiresOneTarget_AndAppliesStun()
    {
        var (s, engine) = NewGame();
        var mage = AddToHand(s, P1, MageAdvanced);
        var a = Place(s, Pos(P2, 1, 1), EnemyWarrior);
        Place(s, Pos(P2, 1, 3), EnemyWarrior);

        Assert.True(engine.Execute(s, new SummonCommand(P1, mage.InstanceId, Pos(P1, 0, 2))).IsSuccess);
        Assert.Equal(1, s.PendingChoice!.RequiredCount);

        Assert.True(engine.Execute(s, new SelectTargetCommand(P1, new[] { a.InstanceId })).IsSuccess);
        Assert.True(a.IsStunned);
        Assert.Null(s.PendingChoice);
    }

    [Fact]
    public void MageLegendarySpecialized_RequiresTwoTargets_RejectsPartial_AppliesBoth()
    {
        var (s, engine) = NewGame();
        var a = Place(s, Pos(P2, 1, 1), EnemyWarrior);
        var b = Place(s, Pos(P2, 1, 3), EnemyWarrior);
        var mage = CardInstance.Create(MageLegendary, P1);
        s.Board.TryPlace(Pos(P1, 0, 2), mage);
        new AbilityResolver(new SeededRng(1)).OnEnter(s, mage, Pos(P1, 0, 2));

        Assert.True(MageLegendary.IsSpecialized);
        Assert.Equal(2, s.PendingChoice!.RequiredCount);
        Assert.False(engine.Execute(s, new SelectTargetCommand(P1, new[] { a.InstanceId })).IsSuccess);
        Assert.NotNull(s.PendingChoice);

        var result = engine.Execute(s, new SelectTargetCommand(P1, new[] { a.InstanceId, b.InstanceId }));
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(2, result.Events.OfType<UnitStunnedEvent>().Count());
        Assert.True(a.IsStunned && b.IsStunned);
        Assert.Null(s.PendingChoice);
    }

    [Fact]
    public void MageLegendary_FewerTargetsThanRequested_UsesAvailable() // DEC-ABL-002
    {
        var (s, engine) = NewGame();
        var only = Place(s, Pos(P2, 1, 1), EnemyWarrior);
        var mage = CardInstance.Create(MageLegendary, P1);
        s.Board.TryPlace(Pos(P1, 0, 2), mage);
        new AbilityResolver(new SeededRng(1)).OnEnter(s, mage, Pos(P1, 0, 2));

        Assert.Equal(1, s.PendingChoice!.RequiredCount);
        Assert.True(engine.Execute(s, new SelectTargetCommand(P1, new[] { only.InstanceId })).IsSuccess);
        Assert.True(only.IsStunned);
        Assert.Null(s.PendingChoice);
    }

    [Fact]
    public void Mage_NoValidTargets_NoChoice_GameContinues() // DEC-ABL-002
    {
        var (s, engine) = NewGame();
        var mage = AddToHand(s, P1, MageBase);

        Assert.True(engine.Execute(s, new SummonCommand(P1, mage.InstanceId, Pos(P1, 0, 2))).IsSuccess);
        Assert.Null(s.PendingChoice);
        Assert.True(engine.Execute(s, new EndPhaseCommand(P1)).IsSuccess);
    }

    [Fact]
    public void Stun_ReappliedOnStunnedUnit_RenewsDurationWithoutStacking() // DEC-ABL-009
    {
        var (s, engine) = NewGame();
        var target = Place(s, Pos(P2, 1, 2), EnemyWarrior);
        var first = AddToHand(s, P1, MageBase);
        engine.Execute(s, new SummonCommand(P1, first.InstanceId, Pos(P1, 0, 1)));
        engine.Execute(s, new SelectTargetCommand(P1, new[] { target.InstanceId }));
        Assert.Equal(3, target.StunExpiresTurnNumber);

        // Re-apply during turn 2 (still stunned, would expire at the start of turn 3): duration renews to turn 4
        engine.Execute(s, new EndPhaseCommand(P1));
        var renewer = new AbilityResolver(new SeededRng(1));
        var events = new List<GameEvent>();
        renewer.ApplyStun(s, target, events);   // re-applied while still stunned (turn 2)
        Assert.True(target.IsStunned);
        Assert.Equal(4, target.StunExpiresTurnNumber);
        Assert.Single(events.OfType<UnitStunnedEvent>());

        var endTurn2 = engine.Execute(s, new EndPhaseCommand(P2));
        Assert.True(target.IsStunned);           // renewed: still stunned on turn 3
        Assert.DoesNotContain(endTurn2.Events.OfType<StunExpiredEvent>(), e => e.InstanceId == target.InstanceId);

        var endTurn3 = engine.Execute(s, new EndPhaseCommand(P1));
        Assert.Contains(endTurn3.Events.OfType<StunExpiredEvent>(), e => e.InstanceId == target.InstanceId);
        Assert.False(target.IsStunned);
    }

    // ─── Outras habilidades com seleção manual ───────────────────────────────

    [Theory]
    [InlineData("ability-fairy", CardLevel.Base, 1)]            // Curar (aliado)
    [InlineData("ability-mage-demon", CardLevel.Legendary, 1)]  // Ruptura Mental (atordoar + descartar)
    [InlineData("ability-fairy-demon", CardLevel.Legendary, 2)] // Drenagem Vital (inimigo, depois aliado)
    public void ManualSelectionAbilities_ResolveThroughTurnEngine_AndCloseChoice(
        string abilityId, CardLevel level, int expectedSteps)
    {
        var (s, engine) = NewGame();
        var ally = Place(s, Pos(P1, 0, 4), OrderWarrior);
        ally.AccumulatedDamage = 1;
        Place(s, Pos(P2, 1, 2), EnemyAdvancedWarrior);
        var source = CardInstance.Create(Def(Faction.Order, level, abilityId), P1);
        s.Board.TryPlace(Pos(P1, 0, 2), source);
        new AbilityResolver(new SeededRng(3)).OnEnter(s, source, Pos(P1, 0, 2));

        var steps = 0;
        while (s.PendingChoice is { } choice && steps < 5)
        {
            var picks = choice.ValidTargets.Take(choice.RequiredCount)
                .Select(p => s.Board.GetAt(p)!.InstanceId).ToArray();
            var result = engine.Execute(s, new SelectTargetCommand(choice.ActivePlayer, picks));
            Assert.True(result.IsSuccess, result.Error);
            steps++;
        }

        Assert.Equal(expectedSteps, steps);
        Assert.Null(s.PendingChoice);
        Assert.True(engine.Execute(s, new EndPhaseCommand(P1)).IsSuccess);
    }
}
