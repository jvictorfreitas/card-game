using CardGame.Core.Commands;
using CardGame.Core.Domain;
using CardGame.Core.Events;
using CardGame.Core.Infrastructure;

namespace CardGame.Core.Services;

/// <summary>
/// Stateless service that processes ability triggers.
/// Automatic effects emit events directly.
/// Effects requiring manual selection create a PendingChoice on GameState (DEC-ABL-003).
/// </summary>
public sealed class AbilityResolver
{
    private readonly IRng _rng;

    public AbilityResolver(IRng rng) => _rng = rng;

    // -------------------------------------------------------------------------
    // Continuous queries (pure, no mutation)
    // -------------------------------------------------------------------------

    public bool HasTaunt(CardInstance card) =>
        AbilityRegistry.HasContinuousAbility(card, EffectType.Taunt);

    public bool HasRange(CardInstance card) =>
        AbilityRegistry.HasContinuousAbility(card, EffectType.Range);

    /// <summary>Returns +N attack modifier from Fúria Dracônica (ability-warrior-dragon).</summary>
    public int GetAttackModifier(CardInstance card)
    {
        var spec = AbilityRegistry.Get(card.Definition.AbilityId);
        if (spec?.Trigger != TriggerType.OnAttack) return 0;
        return spec.Effects.FirstOrDefault(e => e.Type == EffectType.ModifyAttackDamage)?.Param ?? 0;
    }

    // -------------------------------------------------------------------------
    // OnEnter
    // -------------------------------------------------------------------------

    public IReadOnlyList<GameEvent> OnEnter(GameState state, CardInstance card, BoardPosition pos)
    {
        var spec = AbilityRegistry.Get(card.Definition.AbilityId);
        if (spec?.Trigger != TriggerType.OnEnter) return Array.Empty<GameEvent>();

        var events = new List<GameEvent>();
        events.Add(new AbilityTriggeredEvent(card.InstanceId, card.Definition.AbilityId!, TriggerType.OnEnter));
        ProcessOnEnterEffects(state, card, pos, spec, events);
        return events;
    }

    private void ProcessOnEnterEffects(
        GameState state, CardInstance card, BoardPosition pos,
        AbilitySpec spec, List<GameEvent> events)
    {
        var opponent = pos.Player == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1;

        foreach (var effect in spec.Effects)
        {
            switch (effect.Type)
            {
                case EffectType.Stun:
                    if (spec.TargetCount > 0)
                    {
                        // Mage / Ruptura Mental: manual target selection
                        int count = card.Definition.AbilityId == "ability-mage"
                            ? AbilityRegistry.GetStunCount(card)
                            : effect.Param;
                        var validTargets = GetEnemyTargets(state, opponent);
                        if (validTargets.Count > 0)
                        {
                            int effective = Math.Min(count, validTargets.Count);
                            CreateStunChoice(state, card, opponent, validTargets, effective,
                                spec.Effects.SkipWhile(e => e != effect).Skip(1).ToArray(), events);
                        }
                        // remaining effects in the spec after the stun are handled in continuation
                        return;
                    }
                    break;

                case EffectType.Heal:
                {
                    int amount = card.Definition.AbilityId == "ability-fairy"
                        ? AbilityRegistry.GetConventionalParam(card)
                        : effect.Param;
                    var validTargets = GetAllyTargetsExcludingSelf(state, card, pos.Player);
                    if (validTargets.Count > 0)
                    {
                        int effective = Math.Min(1, validTargets.Count);
                        CreateHealChoice(state, card, pos.Player, validTargets, effective, amount, events);
                        return;
                    }
                    break;
                }

                case EffectType.Discard:
                {
                    int count = card.Definition.AbilityId == "ability-demon"
                        ? AbilityRegistry.GetConventionalParam(card)
                        : effect.Param;
                    ExecuteDiscard(state, card, opponent, count, events);
                    break;
                }

                case EffectType.StunColumn:
                {
                    // Sopro Arcano: stun all enemies in same column
                    var targets = GetEnemyColumnTargets(state, opponent, pos.Column);
                    foreach (var t in targets)
                        ApplyStun(state, t, events);
                    break;
                }

                case EffectType.DamageColumn:
                {
                    // Sopro da Morte: damage to all enemies in column
                    var targets = GetEnemyColumnTargets(state, opponent, pos.Column);
                    foreach (var t in targets)
                        ApplyAbilityDamage(state, t, effect.Param, events);
                    break;
                }

                case EffectType.RemoveStunAdjacent:
                {
                    // Purificação Arcana: remove stun from ortho allies
                    foreach (var t in GetOrthogonalAllies(state, pos))
                    {
                        if (t.IsStunned)
                        {
                            t.IsStunned = false;
                            t.StunExpiresTurnNumber = 0;
                            events.Add(new StunExpiredEvent(t.InstanceId));
                        }
                    }
                    break;
                }

                case EffectType.HealAdjacent:
                {
                    // Purificação Arcana / Ciclo da Vida: heal ortho allies
                    int amount = effect.Param;
                    foreach (var t in GetOrthogonalAllies(state, pos))
                    {
                        int healed = Math.Min(amount, t.AccumulatedDamage);
                        if (healed > 0)
                        {
                            t.AccumulatedDamage -= healed;
                            events.Add(new UnitHealedEvent(t.InstanceId, healed, t.AccumulatedDamage));
                        }
                    }
                    break;
                }

                case EffectType.Damage:
                {
                    // Chamas Abissais: damage to chosen enemy
                    var validTargets = GetEnemyTargets(state, opponent);
                    if (validTargets.Count > 0)
                    {
                        int amount = effect.Param;
                        var remainingEffects = spec.Effects.SkipWhile(e => e != effect).Skip(1).ToArray();
                        CreateDamageChoice(state, card, opponent, validTargets, 1, amount, remainingEffects, events);
                        return;
                    }
                    break;
                }

                case EffectType.DrainVital:
                {
                    // Drenagem Vital: choose enemy first, then ally
                    var validEnemyTargets = GetEnemyTargets(state, opponent);
                    if (validEnemyTargets.Count > 0)
                    {
                        int nominal = effect.Param;
                        CreateDrainVitalChoice(state, card, pos.Player, opponent, validEnemyTargets, nominal, events);
                        return;
                    }
                    break;
                }
            }
        }
    }

    // -------------------------------------------------------------------------
    // BeforeDestroy — returns true if destruction was prevented
    // -------------------------------------------------------------------------

    public (bool Prevented, IReadOnlyList<GameEvent> Events) BeforeDestroy(
        GameState state, CardInstance card, BoardPosition pos)
    {
        var spec = AbilityRegistry.Get(card.Definition.AbilityId);
        if (spec?.Trigger != TriggerType.BeforeDestroy)
            return (false, Array.Empty<GameEvent>());

        if (card.HasUsedRegenerate)
            return (false, Array.Empty<GameEvent>());

        var events = new List<GameEvent>();
        events.Add(new AbilityTriggeredEvent(card.InstanceId, card.Definition.AbilityId!, TriggerType.BeforeDestroy));

        var effect = spec.Effects[0];
        int restoreTo = effect.Type == EffectType.Regenerate
            ? AbilityRegistry.GetConventionalParam(card)
            : effect.Param; // PreventDestroy param

        // Restore power: adjust AccumulatedDamage so CurrentPower == restoreTo
        card.AccumulatedDamage = Math.Max(0, card.Definition.BasePower - restoreTo);
        card.HasUsedRegenerate = true;

        // Additional effects (HealAdjacent for Ciclo da Vida, Discard for Pacto Profano)
        if (spec.Effects.Length > 1)
        {
            foreach (var extra in spec.Effects.Skip(1))
            {
                switch (extra.Type)
                {
                    case EffectType.HealAdjacent:
                        foreach (var t in GetOrthogonalAllies(state, pos))
                        {
                            int healed = Math.Min(extra.Param, t.AccumulatedDamage);
                            if (healed > 0)
                            {
                                t.AccumulatedDamage -= healed;
                                events.Add(new UnitHealedEvent(t.InstanceId, healed, t.AccumulatedDamage));
                            }
                        }
                        break;
                    case EffectType.Discard:
                    {
                        var opponent = pos.Player == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1;
                        ExecuteDiscard(state, card, opponent, extra.Param, events);
                        break;
                    }
                }
            }
        }

        return (true, events);
    }

    // -------------------------------------------------------------------------
    // OnKill
    // -------------------------------------------------------------------------

    public IReadOnlyList<GameEvent> OnKill(
        GameState state, CardInstance killer, BoardPosition killerPos,
        CardInstance killed, BoardPosition killedPos)
    {
        var spec = AbilityRegistry.Get(killer.Definition.AbilityId);
        if (spec?.Trigger != TriggerType.OnKill) return Array.Empty<GameEvent>();

        var events = new List<GameEvent>();
        events.Add(new AbilityTriggeredEvent(killer.InstanceId, killer.Definition.AbilityId!, TriggerType.OnKill));

        var opponent = killerPos.Player == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1;

        foreach (var effect in spec.Effects)
        {
            switch (effect.Type)
            {
                case EffectType.Discard:
                    // Terror Marcial: discard 1 random from enemy hand
                    ExecuteDiscard(state, killer, opponent, effect.Param, events);
                    break;

                case EffectType.HealAllyOnKill:
                {
                    // Sopro Vital: heal ally 3 (manual selection)
                    var validTargets = GetAllyTargets(state, killerPos.Player);
                    if (validTargets.Count > 0)
                    {
                        int effective = Math.Min(1, validTargets.Count);
                        CreateHealChoice(state, killer, killerPos.Player, validTargets, effective, effect.Param, events);
                    }
                    return events;
                }
            }
        }

        return events;
    }

    // -------------------------------------------------------------------------
    // OnDestroyed
    // -------------------------------------------------------------------------

    public IReadOnlyList<GameEvent> OnDestroyed(
        GameState state, CardInstance card, BoardPosition pos)
    {
        var spec = AbilityRegistry.Get(card.Definition.AbilityId);
        if (spec?.Trigger != TriggerType.OnDestroyed) return Array.Empty<GameEvent>();

        var events = new List<GameEvent>();
        events.Add(new AbilityTriggeredEvent(card.InstanceId, card.Definition.AbilityId!, TriggerType.OnDestroyed));

        var opponent = pos.Player == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1;

        foreach (var effect in spec.Effects)
        {
            if (effect.Type == EffectType.StunTargetOnKill)
            {
                // Maldição Eterna: stun chosen enemy
                var validTargets = GetEnemyTargets(state, opponent);
                if (validTargets.Count > 0)
                {
                    CreateStunChoice(state, card, opponent, validTargets, 1,
                        Array.Empty<AbilityEffect>(), events);
                }
                return events;
            }
        }

        return events;
    }

    // -------------------------------------------------------------------------
    // AfterCombat
    // -------------------------------------------------------------------------

    public IReadOnlyList<GameEvent> AfterCombat(
        GameState state, CardInstance card, BoardPosition pos,
        bool survived, bool wasAttacker,
        CardInstance? opponent, BoardPosition? opponentPos)
    {
        var spec = AbilityRegistry.Get(card.Definition.AbilityId);
        if (spec?.Trigger != TriggerType.AfterCombat) return Array.Empty<GameEvent>();
        if (!survived) return Array.Empty<GameEvent>();

        var events = new List<GameEvent>();

        foreach (var effect in spec.Effects)
        {
            switch (effect.Type)
            {
                case EffectType.Stun when !wasAttacker && opponent is not null:
                    // Guardião Arcano: stun surviving attacker after defending
                    if (opponent is not null)
                    {
                        // Attacker might have been destroyed; check it's still alive
                        var attackerPos = opponentPos!.Value;
                        var stillAlive = state.Board.GetAt(attackerPos);
                        if (stillAlive?.InstanceId == opponent.InstanceId)
                        {
                            events.Add(new AbilityTriggeredEvent(card.InstanceId, card.Definition.AbilityId!, TriggerType.AfterCombat));
                            ApplyStun(state, opponent, events);
                        }
                    }
                    break;

                case EffectType.HealSelfAfterDefend when !wasAttacker:
                    // Guardião Sagrado: heal self 2 after surviving defense
                    events.Add(new AbilityTriggeredEvent(card.InstanceId, card.Definition.AbilityId!, TriggerType.AfterCombat));
                    int healed = Math.Min(effect.Param, card.AccumulatedDamage);
                    if (healed > 0)
                    {
                        card.AccumulatedDamage -= healed;
                        events.Add(new UnitHealedEvent(card.InstanceId, healed, card.AccumulatedDamage));
                    }
                    break;
            }
        }

        return events;
    }

    // -------------------------------------------------------------------------
    // SelectTarget resolution
    // -------------------------------------------------------------------------

    public (IReadOnlyList<GameEvent> Events, bool Valid) ResolveSelection(
        GameState state, SelectTargetCommand cmd)
    {
        var choice = state.PendingChoice;
        if (choice is null)
            return (Array.Empty<GameEvent>(), false);

        if (cmd.Player != choice.ActivePlayer)
            return (Array.Empty<GameEvent>(), false);

        if (cmd.SelectedTargets.Count != choice.RequiredCount)
            return (Array.Empty<GameEvent>(), false);

        // Validate each selected target is in the valid set
        var validSet = choice.ValidTargets
            .Select(p => state.Board.GetAt(p)?.InstanceId)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .ToHashSet();

        foreach (var id in cmd.SelectedTargets)
        {
            if (!validSet.Contains(id))
                return (Array.Empty<GameEvent>(), false);
        }

        // Distinct check
        if (cmd.SelectedTargets.Distinct().Count() != cmd.SelectedTargets.Count)
            return (Array.Empty<GameEvent>(), false);

        var events = new List<GameEvent>();
        events.Add(new TargetSelectedEvent(cmd.Player,
            choice.ValidTargets.Any() ? choice.ValidTargets[0].Player == cmd.Player
                ? Guid.Empty : Guid.Empty : Guid.Empty, // placeholder
            cmd.SelectedTargets));

        state.PendingChoice = null;

        var (continuationEvents, next) = choice.Continue(state, cmd.SelectedTargets);
        events.AddRange(continuationEvents);
        state.PendingChoice = next;

        return (events, true);
    }

    // -------------------------------------------------------------------------
    // Helper: stun application
    // -------------------------------------------------------------------------

    public void ApplyStun(GameState state, CardInstance card, List<GameEvent> events)
    {
        card.IsStunned = true;
        card.StunExpiresTurnNumber = state.TurnNumber + 2;
        events.Add(new UnitStunnedEvent(card.InstanceId, card.StunExpiresTurnNumber));
    }

    // -------------------------------------------------------------------------
    // Helper: ability damage (no overflow, DEC-ABL-002 partial)
    // -------------------------------------------------------------------------

    private static void ApplyAbilityDamage(GameState state, CardInstance card, int amount, List<GameEvent> events)
    {
        card.AccumulatedDamage += amount;
        events.Add(new AbilityDamageDealtEvent(card.InstanceId, amount));
        // Note: no overflow for ability damage per GAME_RULES
    }

    // -------------------------------------------------------------------------
    // Helper: discard random cards from enemy hand
    // -------------------------------------------------------------------------

    private void ExecuteDiscard(GameState state, CardInstance source,
        PlayerId targetPlayer, int count, List<GameEvent> events)
    {
        var hand = state.GetPlayer(targetPlayer).Hand;
        var removed = state.GetPlayer(targetPlayer).RemovedFromGame;
        int actual = Math.Min(count, hand.Count);
        for (int i = 0; i < actual; i++)
        {
            int idx = _rng.Next(0, hand.Count);
            var card = hand[idx];
            hand.RemoveAt(idx);
            removed.Add(card);
            events.Add(new CardDiscardedByAbilityEvent(targetPlayer, card.InstanceId));
        }
    }

    // -------------------------------------------------------------------------
    // Helper: target queries
    // -------------------------------------------------------------------------

    private static List<CardInstance> GetEnemyTargets(GameState state, PlayerId opponent)
    {
        var result = new List<CardInstance>();
        foreach (var (_, card) in state.Board.GetPlayerCards(opponent))
            result.Add(card);
        return result;
    }

    private static List<CardInstance> GetAllyTargets(GameState state, PlayerId owner)
    {
        var result = new List<CardInstance>();
        foreach (var (_, card) in state.Board.GetPlayerCards(owner))
            result.Add(card);
        return result;
    }

    private static List<CardInstance> GetAllyTargetsExcludingSelf(
        GameState state, CardInstance self, PlayerId owner)
    {
        var result = new List<CardInstance>();
        foreach (var (_, card) in state.Board.GetPlayerCards(owner))
        {
            if (card.InstanceId != self.InstanceId)
                result.Add(card);
        }
        return result;
    }

    private static List<CardInstance> GetEnemyColumnTargets(
        GameState state, PlayerId opponent, int column)
    {
        var result = new List<CardInstance>();
        for (var row = 0; row < 2; row++)
        {
            var card = state.Board.GetAt(new BoardPosition(opponent, row, column));
            if (card is not null) result.Add(card);
        }
        return result;
    }

    private static List<CardInstance> GetOrthogonalAllies(GameState state, BoardPosition pos)
    {
        var result = new List<CardInstance>();
        int[] dRow = { -1, 1, 0, 0 };
        int[] dCol = { 0, 0, -1, 1 };
        for (int i = 0; i < 4; i++)
        {
            int nr = pos.Row + dRow[i];
            int nc = pos.Column + dCol[i];
            if (!BoardPosition.IsValid(nr, nc)) continue;
            var card = state.Board.GetAt(new BoardPosition(pos.Player, nr, nc));
            if (card is not null) result.Add(card);
        }
        return result;
    }

    // -------------------------------------------------------------------------
    // PendingChoice builders
    // -------------------------------------------------------------------------

    private void CreateStunChoice(
        GameState state, CardInstance source, PlayerId targetPlayer,
        List<CardInstance> validTargets, int count,
        AbilityEffect[] remainingEffects, List<GameEvent> events)
    {
        var validPositions = TargetsToPositions(state, validTargets, targetPlayer);

        state.PendingChoice = new PendingChoice
        {
            ActivePlayer   = source.Owner,
            AbilityId      = source.Definition.AbilityId!,
            ValidTargets   = validPositions,
            RequiredCount  = count,
            Continue       = (gs, ids) =>
            {
                var evts = new List<GameEvent>();
                foreach (var id in ids)
                {
                    var card = FindCardById(gs, id);
                    if (card is not null)
                        ApplyStun(gs, card, evts);
                }
                // Execute remaining effects (e.g., Discard after Stun in Ruptura Mental)
                foreach (var extra in remainingEffects)
                {
                    if (extra.Type == EffectType.Discard)
                        ExecuteDiscard(gs, source,
                            source.Owner == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1,
                            extra.Param, evts);
                }
                return (evts, null);
            }
        };
    }

    private static void CreateHealChoice(
        GameState state, CardInstance source, PlayerId owner,
        List<CardInstance> validTargets, int count, int amount, List<GameEvent> events)
    {
        var validPositions = TargetsToPositions(state, validTargets, owner);

        state.PendingChoice = new PendingChoice
        {
            ActivePlayer  = owner,
            AbilityId     = source.Definition.AbilityId!,
            ValidTargets  = validPositions,
            RequiredCount = count,
            Continue      = (gs, ids) =>
            {
                var evts = new List<GameEvent>();
                foreach (var id in ids)
                {
                    var card = FindCardById(gs, id);
                    if (card is not null)
                    {
                        int healed = Math.Min(amount, card.AccumulatedDamage);
                        if (healed > 0)
                        {
                            card.AccumulatedDamage -= healed;
                            evts.Add(new UnitHealedEvent(card.InstanceId, healed, card.AccumulatedDamage));
                        }
                    }
                }
                return (evts, null);
            }
        };
    }

    private void CreateDamageChoice(
        GameState state, CardInstance source, PlayerId targetPlayer,
        List<CardInstance> validTargets, int count, int amount,
        AbilityEffect[] remainingEffects, List<GameEvent> events)
    {
        var validPositions = TargetsToPositions(state, validTargets, targetPlayer);

        state.PendingChoice = new PendingChoice
        {
            ActivePlayer  = source.Owner,
            AbilityId     = source.Definition.AbilityId!,
            ValidTargets  = validPositions,
            RequiredCount = count,
            Continue      = (gs, ids) =>
            {
                var evts = new List<GameEvent>();
                foreach (var id in ids)
                {
                    var card = FindCardById(gs, id);
                    if (card is not null)
                        ApplyAbilityDamage(gs, card, amount, evts);
                }
                // Execute remaining effects (e.g., Discard in Chamas Abissais)
                foreach (var extra in remainingEffects)
                {
                    if (extra.Type == EffectType.Discard)
                        ExecuteDiscard(gs, source,
                            source.Owner == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1,
                            extra.Param, evts);
                }
                return (evts, null);
            }
        };
    }

    private void CreateDrainVitalChoice(
        GameState state, CardInstance source, PlayerId owner, PlayerId opponent,
        List<CardInstance> validEnemyTargets, int nominal, List<GameEvent> events)
    {
        var enemyPositions = TargetsToPositions(state, validEnemyTargets, opponent);

        state.PendingChoice = new PendingChoice
        {
            ActivePlayer  = owner,
            AbilityId     = source.Definition.AbilityId!,
            ValidTargets  = enemyPositions,
            RequiredCount = 1,
            Continue      = (gs, enemyIds) =>
            {
                var evts = new List<GameEvent>();
                var target = FindCardById(gs, enemyIds[0]);
                if (target is null) return (evts, null);

                // DEC-ABL-008: effective = min(nominal, positive power before damage)
                int positivePowerBefore = Math.Max(0, target.CurrentPower);
                int effective = Math.Min(nominal, positivePowerBefore);

                ApplyAbilityDamage(gs, target, effective, evts);

                // Now pick ally target for healing
                var allyTargets = GetAllyTargets(gs, owner);
                if (allyTargets.Count == 0 || effective == 0)
                    return (evts, null);

                int allyCount = Math.Min(1, allyTargets.Count);
                var allyPositions = TargetsToPositions(gs, allyTargets, owner);

                PendingChoice? next = new PendingChoice
                {
                    ActivePlayer  = owner,
                    AbilityId     = source.Definition.AbilityId!,
                    ValidTargets  = allyPositions,
                    RequiredCount = allyCount,
                    Continue      = (gs2, allyIds) =>
                    {
                        var evts2 = new List<GameEvent>();
                        var ally = FindCardById(gs2, allyIds[0]);
                        if (ally is not null)
                        {
                            // DEC-ABL-008: cura = min(effective, dano acumulado do aliado)
                            int healed = Math.Min(effective, ally.AccumulatedDamage);
                            if (healed > 0)
                            {
                                ally.AccumulatedDamage -= healed;
                                evts2.Add(new UnitHealedEvent(ally.InstanceId, healed, ally.AccumulatedDamage));
                            }
                        }
                        return (evts2, null);
                    }
                };

                return (evts, next);
            }
        };
    }

    // -------------------------------------------------------------------------
    // Utility
    // -------------------------------------------------------------------------

    private static List<BoardPosition> TargetsToPositions(
        GameState state, List<CardInstance> cards, PlayerId owner)
    {
        var result = new List<BoardPosition>();
        foreach (var (pos, card) in state.Board.GetPlayerCards(owner))
        {
            if (cards.Any(c => c.InstanceId == card.InstanceId))
                result.Add(pos);
        }
        return result;
    }

    private static CardInstance? FindCardById(GameState state, Guid id)
    {
        foreach (var player in new[] { PlayerId.Player1, PlayerId.Player2 })
        foreach (var (_, card) in state.Board.GetPlayerCards(player))
        {
            if (card.InstanceId == id) return card;
        }
        return null;
    }
}
