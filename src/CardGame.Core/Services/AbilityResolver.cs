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
                    var validTargets = GetDamagedAllyTargetsExcludingSelf(state, card, pos.Player);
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
                    // Damage is simultaneous; destruction resolves after all of it (DEC-ABL-012)
                    ResolveAbilityDestruction(state, card, targets, events);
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

        // Located by type, not by position in the Effects array.
        var prevention = spec.DestroyPreventionEffect;
        if (prevention is null || card.HasUsedDestroyPrevention)
            return (false, Array.Empty<GameEvent>());

        var events = new List<GameEvent>();
        events.Add(new AbilityTriggeredEvent(card.InstanceId, card.Definition.AbilityId!, TriggerType.BeforeDestroy));

        int restoreTo = prevention.Type == EffectType.Regenerate
            ? AbilityRegistry.GetConventionalParam(card) // Regenerar scales with level (1/2/3)
            : prevention.Param;                          // PreventDestroy: fixed value

        // Restore power: adjust AccumulatedDamage so CurrentPower == restoreTo,
        // taking active buffs/debuffs into account.
        card.AccumulatedDamage = Math.Max(0,
            card.Definition.BasePower + card.PowerBuffs - card.PowerDebuffs - restoreTo);
        card.HasUsedDestroyPrevention = true; // one use per instance (ABILITIES.md, DEC-FUS-005)

        // Remaining effects (HealAdjacent for Ciclo da Vida, Discard for Pacto Profano)
        foreach (var extra in spec.Effects)
        {
            if (extra.PreventsDestruction)
                continue; // already applied above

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
                    var validTargets = GetDamagedAllyTargets(state, killerPos.Player);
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
        events.Add(new TargetSelectedEvent(cmd.Player, choice.SourceInstanceId, cmd.SelectedTargets.ToArray()));

        state.PendingChoice = null;
        RunContinuation(state, choice, cmd.SelectedTargets, events);

        return (events, true);
    }

    /// <summary>
    /// Runs a choice's continuation. Choices it creates (triggers first, then its own next step)
    /// are resolved before the choices that were already queued (DEC-ABL-007, DEC-ABL-012).
    /// </summary>
    private void RunContinuation(
        GameState state, PendingChoice choice, IReadOnlyList<Guid> selected, List<GameEvent> events)
    {
        var alreadyQueued = state.TakeQueuedChoices();

        var (continuationEvents, next) = choice.Continue(state, selected);
        events.AddRange(continuationEvents);

        // Choices raised by triggers inside the continuation are already pending/queued;
        // the continuation's own next step and the older choices go behind them.
        if (next is not null)
            state.EnqueueChoice(next);
        foreach (var queued in alreadyQueued)
            state.EnqueueChoice(queued);

        if (state.PendingChoice is null)
            ActivateNextQueuedChoice(state, events);
    }

    /// <summary>
    /// Promotes the next queued choice to PendingChoice. Its targets are revalidated against the
    /// current board; with fewer targets the available amount is used, and with none the
    /// continuation runs without targets so non-dependent effects still resolve (DEC-ABL-002).
    /// </summary>
    private void ActivateNextQueuedChoice(GameState state, List<GameEvent> events)
    {
        var next = state.DequeueChoice();
        if (next is null) return;

        var stillValid = next.ValidTargets
            .Where(p => state.Board.GetAt(p) is { } unit && (next.TargetFilter?.Invoke(unit) ?? true))
            .ToList();
        if (stillValid.Count == 0)
        {
            RunContinuation(state, next, Array.Empty<Guid>(), events);
            return;
        }

        state.PendingChoice = next.WithTargets(stillValid, Math.Min(next.RequiredCount, stillValid.Count));
    }

    /// <summary>Sets the choice as pending, or queues it behind the current one.</summary>
    private static void OfferChoice(GameState state, PendingChoice choice)
    {
        if (state.PendingChoice is null)
            state.PendingChoice = choice;
        else
            state.EnqueueChoice(choice);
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
    // Helper: destruction caused by ability damage (DEC-ABL-012)
    // -------------------------------------------------------------------------

    /// <summary>
    /// Destroys the damaged units whose Power dropped to 0 or less, mirroring combat:
    /// BeforeDestroy (prevention) → graveyard → OnDestroyed (each unit) → OnKill (source, per unit).
    /// Units resolve front row before back row (DEC-ABL-012). No overflow to players.
    /// </summary>
    private void ResolveAbilityDestruction(
        GameState state, CardInstance source, IEnumerable<CardInstance> damaged, List<GameEvent> events)
    {
        var lethal = new List<(CardInstance Card, BoardPosition Pos)>();
        foreach (var card in damaged)
        {
            var pos = FindPosition(state, card);
            if (pos is not null && card.CurrentPower <= 0)
                lethal.Add((card, pos.Value));
        }
        if (lethal.Count == 0) return;

        // Row 1 = front, Row 0 = back
        lethal = lethal.OrderByDescending(x => x.Pos.Row).ThenBy(x => x.Pos.Column).ToList();

        // 1. Prevention
        var destroyed = new List<(CardInstance Card, BoardPosition Pos)>();
        foreach (var (card, pos) in lethal)
        {
            var (prevented, bdEvents) = BeforeDestroy(state, card, pos);
            events.AddRange(bdEvents);
            if (!prevented) destroyed.Add((card, pos));
        }

        // 2. Destruction
        foreach (var (card, pos) in destroyed)
        {
            state.Board.Remove(pos);
            state.GetPlayer(pos.Player).Graveyard.Add(card);
            events.Add(new CardDestroyedEvent(card.InstanceId, pos));
        }

        // 3. OnDestroyed, then 4. OnKill for the ability's source (DEC-ABL-006, DEC-ABL-012)
        foreach (var (card, pos) in destroyed)
            events.AddRange(OnDestroyed(state, card, pos));

        var sourcePos = FindPosition(state, source);
        if (sourcePos is not null)
        {
            foreach (var (card, pos) in destroyed)
                events.AddRange(OnKill(state, source, sourcePos.Value, card, pos));
        }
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

    /// <summary>DEC-ABL-016: only a damaged ally is a valid target for a chosen heal.</summary>
    private static bool IsHealTarget(CardInstance card) => card.AccumulatedDamage > 0;

    /// <summary>Damaged allies (Sopro Vital, Drenagem Vital ally step — DEC-ABL-016).</summary>
    private static List<CardInstance> GetDamagedAllyTargets(GameState state, PlayerId owner)
    {
        var result = new List<CardInstance>();
        foreach (var (_, card) in state.Board.GetPlayerCards(owner))
        {
            if (IsHealTarget(card))
                result.Add(card);
        }
        return result;
    }

    /// <summary>Damaged allies other than the source (Curar — DEC-ABL-001, DEC-ABL-016).</summary>
    private static List<CardInstance> GetDamagedAllyTargetsExcludingSelf(
        GameState state, CardInstance self, PlayerId owner)
    {
        var result = new List<CardInstance>();
        foreach (var (_, card) in state.Board.GetPlayerCards(owner))
        {
            if (card.InstanceId != self.InstanceId && IsHealTarget(card))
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

        OfferChoice(state, new PendingChoice
        {
            ActivePlayer   = source.Owner,
            AbilityId      = source.Definition.AbilityId!,
            SourceInstanceId = source.InstanceId,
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
        });
    }

    private static void CreateHealChoice(
        GameState state, CardInstance source, PlayerId owner,
        List<CardInstance> validTargets, int count, int amount, List<GameEvent> events)
    {
        var validPositions = TargetsToPositions(state, validTargets, owner);

        OfferChoice(state, new PendingChoice
        {
            ActivePlayer  = owner,
            AbilityId     = source.Definition.AbilityId!,
            SourceInstanceId = source.InstanceId,
            ValidTargets  = validPositions,
            RequiredCount = count,
            TargetFilter  = IsHealTarget,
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
        });
    }

    private void CreateDamageChoice(
        GameState state, CardInstance source, PlayerId targetPlayer,
        List<CardInstance> validTargets, int count, int amount,
        AbilityEffect[] remainingEffects, List<GameEvent> events)
    {
        var validPositions = TargetsToPositions(state, validTargets, targetPlayer);

        OfferChoice(state, new PendingChoice
        {
            ActivePlayer  = source.Owner,
            AbilityId     = source.Definition.AbilityId!,
            SourceInstanceId = source.InstanceId,
            ValidTargets  = validPositions,
            RequiredCount = count,
            Continue      = (gs, ids) =>
            {
                var evts = new List<GameEvent>();
                var damaged = new List<CardInstance>();
                foreach (var id in ids)
                {
                    var card = FindCardById(gs, id);
                    if (card is not null)
                    {
                        ApplyAbilityDamage(gs, card, amount, evts);
                        damaged.Add(card);
                    }
                }
                // DEC-ABL-012: destruction resolves right after the damage, before the remaining effects
                ResolveAbilityDestruction(gs, source, damaged, evts);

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
        });
    }

    private void CreateDrainVitalChoice(
        GameState state, CardInstance source, PlayerId owner, PlayerId opponent,
        List<CardInstance> validEnemyTargets, int nominal, List<GameEvent> events)
    {
        var enemyPositions = TargetsToPositions(state, validEnemyTargets, opponent);

        OfferChoice(state, new PendingChoice
        {
            ActivePlayer  = owner,
            AbilityId     = source.Definition.AbilityId!,
            SourceInstanceId = source.InstanceId,
            ValidTargets  = enemyPositions,
            RequiredCount = 1,
            Continue      = (gs, enemyIds) =>
            {
                var evts = new List<GameEvent>();
                if (enemyIds.Count == 0) return (evts, null); // target gone while queued (DEC-ABL-002)
                var target = FindCardById(gs, enemyIds[0]);
                if (target is null) return (evts, null);

                // DEC-ABL-008: effective = min(nominal, positive power before damage)
                int positivePowerBefore = Math.Max(0, target.CurrentPower);
                int effective = Math.Min(nominal, positivePowerBefore);

                ApplyAbilityDamage(gs, target, effective, evts);

                // DEC-ABL-012: destruction (and its triggers' choices) resolves before the ally choice
                ResolveAbilityDestruction(gs, source, new[] { target }, evts);

                // Now pick ally target for healing
                var allyTargets = GetDamagedAllyTargets(gs, owner);
                if (allyTargets.Count == 0 || effective == 0)
                    return (evts, null);

                int allyCount = Math.Min(1, allyTargets.Count);
                var allyPositions = TargetsToPositions(gs, allyTargets, owner);

                PendingChoice? next = new PendingChoice
                {
                    ActivePlayer  = owner,
                    AbilityId     = source.Definition.AbilityId!,
                    SourceInstanceId = source.InstanceId,
                    ValidTargets  = allyPositions,
                    TargetFilter  = IsHealTarget,
                    RequiredCount = allyCount,
                    Continue      = (gs2, allyIds) =>
                    {
                        var evts2 = new List<GameEvent>();
                        if (allyIds.Count == 0) return (evts2, null); // ally gone while queued (DEC-ABL-002)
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
        });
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

    private static BoardPosition? FindPosition(GameState state, CardInstance card)
    {
        foreach (var (pos, c) in state.Board.GetPlayerCards(card.Owner))
        {
            if (c.InstanceId == card.InstanceId) return pos;
        }
        return null;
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
