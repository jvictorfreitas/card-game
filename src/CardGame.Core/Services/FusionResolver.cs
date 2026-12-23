using CardGame.Core.Commands;
using CardGame.Core.Domain;

namespace CardGame.Core.Services;

public sealed class FusionResolver
{
    public FusionValidation Validate(GameState state, FuseCommand cmd)
    {
        if (state.Result != GameResult.Ongoing)
            return Fail("The game has ended.");

        if (cmd.Player != state.CurrentPlayer)
            return Fail("Only the active player can fuse.");

        if (state.Phase != TurnPhase.Action)
            return Fail("Fusion is only allowed during the Action phase.");

        if (!state.GetPlayer(cmd.Player).SummonOrFuseActionAvailable)
            return Fail("The summon/fuse action has already been used this turn.");

        if (cmd.Material1.InstanceId == cmd.Material2.InstanceId)
            return Fail("A card instance cannot be used as both fusion materials.");

        var mat1 = FindInstance(state, cmd.Player, cmd.Material1);
        if (mat1 is null)
            return Fail("Material 1 was not found in the expected zone.");

        var mat2 = FindInstance(state, cmd.Player, cmd.Material2);
        if (mat2 is null)
            return Fail("Material 2 was not found in the expected zone.");

        var combination = ResolveCombination(mat1.Definition, mat2.Definition);
        if (!combination.IsValid)
            return Fail(combination.Error!);
        var options = combination.ResultOptions;

        if (!TryChooseResult(cmd.ResultArchetype, mat1.Definition, mat2.Definition, options,
                out var resultDef, out var choiceError))
            return Fail(choiceError!) with { ResultOptions = options };

        if (!ValidateTargetPosition(cmd, state, out var posError))
            return Fail(posError!) with { ResultOptions = options };

        return new FusionValidation
        {
            IsValid = true,
            Material1 = mat1,
            Material2 = mat2,
            ResultDefinition = resultDef,
            ResultOptions = options,
            ResultPosition = cmd.Target,
            AnyMaterialFromBoard = cmd.Material1.BoardPosition.HasValue || cmd.Material2.BoardPosition.HasValue
        };
    }

    private static CardInstance? FindInstance(GameState state, PlayerId player, FusionMaterial material)
    {
        var playerState = state.GetPlayer(player);

        if (material.BoardPosition is null)
            return playerState.Hand.Find(c => c.InstanceId == material.InstanceId);

        // Board material: position must belong to the active player
        if (material.BoardPosition.Value.Player != player)
            return null;

        var card = state.Board.GetAt(material.BoardPosition.Value);
        return card?.InstanceId == material.InstanceId ? card : null;
    }

    /// <summary>
    /// Pure, state-free check of whether two definitions can be fused, and into what. Applies the
    /// definition rules of <see cref="Validate"/> in the same order and with the same messages
    /// (Legendary materials → faction → level/element/archetype combination); everything that
    /// depends on a match (turn, phase, action, zones, target position, result choice) is left to
    /// <see cref="Validate"/>. Used by the Fusion Atlas to enumerate recipes (Etapa 09A).
    /// </summary>
    public static FusionCombination ResolveCombination(CardDefinition def1, CardDefinition def2)
    {
        if (def1.Level == CardLevel.Legendary || def2.Level == CardLevel.Legendary)
            return FusionCombination.Invalid("Legendary cards cannot be used as fusion materials.");

        if (def1.Faction != def2.Faction)
            return FusionCombination.Invalid("Both fusion materials must belong to the same faction.");

        var options = ResolveResultOptions(def1, def2, out var error);
        return options.Count == 0
            ? FusionCombination.Invalid(error!)
            : new FusionCombination(options, null);
    }

    /// <summary>
    /// Every result the two definitions can produce, in canonical order (independent of material
    /// order). Empty, with <paramref name="error"/> set, when they cannot be fused.
    /// </summary>
    private static IReadOnlyList<CardDefinition> ResolveResultOptions(
        CardDefinition def1,
        CardDefinition def2,
        out string? error)
    {
        error = null;

        if (def1.Level == CardLevel.Base && def2.Level == CardLevel.Base)
        {
            if (def1.Elements[0] != def2.Elements[0])
            {
                error = "Base+Base fusion requires matching elements.";
                return [];
            }
            // DEC-FUS-006: archetypes may differ; the result takes the archetype of either material.
            return new[] { def1.Archetypes[0], def2.Archetypes[0] }
                .Distinct()
                .OrderBy(a => (int)a)
                .Select(arch => ResolveAdvanced(def1.Faction, arch, def1.Elements[0]))
                .ToArray();
        }

        // Legendary-producing combinations require elemental compatibility
        if (!AreElementsCompatible(def1.Elements[0], def2.Elements[0]))
        {
            error = $"Elements {def1.Elements[0]} and {def2.Elements[0]} are incompatible for fusion.";
            return [];
        }

        if (def1.Level == CardLevel.Advanced && def2.Level == CardLevel.Base)
            return [ResolveLegendaryAdvancedBase(def1)];

        if (def1.Level == CardLevel.Base && def2.Level == CardLevel.Advanced)
            return [ResolveLegendaryAdvancedBase(def2)];

        if (def1.Level == CardLevel.Advanced && def2.Level == CardLevel.Advanced)
            return [ResolveLegendaryAdvancedAdvanced(def1, def2)];

        error = "Invalid level combination for fusion.";
        return [];
    }

    /// <summary>
    /// Applies the player's result choice (DEC-FUS-006). Mandatory when there are two options;
    /// otherwise optional, and only a Base+Base fusion may name the (single) result archetype.
    /// </summary>
    private static bool TryChooseResult(
        Archetype? choice,
        CardDefinition def1,
        CardDefinition def2,
        IReadOnlyList<CardDefinition> options,
        out CardDefinition? resultDef,
        out string? error)
    {
        resultDef = null;
        error     = null;

        if (choice is null)
        {
            if (options.Count > 1)
            {
                error = "Choose the result archetype: these materials can produce more than one Advanced card.";
                return false;
            }
            resultDef = options[0];
            return true;
        }

        var isBaseBase = def1.Level == CardLevel.Base && def2.Level == CardLevel.Base;
        if (!isBaseBase)
        {
            error = "A result archetype can only be chosen in a Base+Base fusion.";
            return false;
        }

        resultDef = options.FirstOrDefault(o => o.Archetypes[0] == choice.Value);
        if (resultDef is null)
        {
            error = "The chosen result archetype must be the archetype of one of the materials.";
            return false;
        }
        return true;
    }

    private static bool ValidateTargetPosition(FuseCommand cmd, GameState state, out string? error)
    {
        var target = cmd.Target;

        if (target.Player != cmd.Player)
        {
            error = "Target position must belong to the active player.";
            return false;
        }

        var mat1FromBoard = cmd.Material1.BoardPosition.HasValue;
        var mat2FromBoard = cmd.Material2.BoardPosition.HasValue;

        if (!mat1FromBoard && !mat2FromBoard)
        {
            // Hand+Hand: empty back row
            if (!target.IsBackRow)
            {
                error = "Hand+Hand fusion result must be placed in the back row.";
                return false;
            }
            if (!state.Board.IsEmpty(target))
            {
                error = "Target position is already occupied.";
                return false;
            }
        }
        else if (mat1FromBoard && !mat2FromBoard)
        {
            // Board+Hand: target must equal the board material's position
            if (target != cmd.Material1.BoardPosition!.Value)
            {
                error = "Board+Hand fusion result must be placed at the board material's position.";
                return false;
            }
        }
        else if (!mat1FromBoard && mat2FromBoard)
        {
            // Hand+Board: target must equal the board material's position
            if (target != cmd.Material2.BoardPosition!.Value)
            {
                error = "Hand+Board fusion result must be placed at the board material's position.";
                return false;
            }
        }
        else
        {
            // Board+Board: target must be one of the two original positions (DEC-FUS-002)
            if (target != cmd.Material1.BoardPosition!.Value && target != cmd.Material2.BoardPosition!.Value)
            {
                error = "Board+Board fusion result must be placed at one of the two material positions (DEC-FUS-002).";
                return false;
            }
        }

        error = null;
        return true;
    }

    public static bool AreElementsCompatible(Element e1, Element e2)
    {
        if (e1 == e2) return true;
        return (e1, e2) switch
        {
            (Element.Fire,  Element.Air)   or (Element.Air,   Element.Fire)  => true,
            (Element.Fire,  Element.Earth) or (Element.Earth, Element.Fire)  => true,
            (Element.Water, Element.Air)   or (Element.Air,   Element.Water) => true,
            (Element.Water, Element.Earth) or (Element.Earth, Element.Water) => true,
            _ => false
        };
    }

    private static CardDefinition ResolveAdvanced(Faction faction, Archetype arch, Element elem)
    {
        return new CardDefinition
        {
            Id         = $"adv-{faction}-{arch}-{elem}",
            Name       = $"{arch} {elem} Advanced",
            Level      = CardLevel.Advanced,
            Archetypes = new[] { arch },
            Elements   = new[] { elem },
            Faction    = faction,
            BasePower  = 4,
            AbilityId  = $"ability-{arch.ToString().ToLower()}"
        };
    }

    private static CardDefinition ResolveLegendaryAdvancedBase(CardDefinition advanced)
    {
        var arch    = advanced.Archetypes[0];
        var elem    = advanced.Elements[0];
        var faction = advanced.Faction;
        return new CardDefinition
        {
            Id         = $"leg-{faction}-{arch}-{elem}",
            Name       = $"{arch} {elem} Legendary",
            Level      = CardLevel.Legendary,
            Archetypes = new[] { arch },
            Elements   = new[] { elem },
            Faction    = faction,
            BasePower  = 6,
            AbilityId  = $"ability-{arch.ToString().ToLower()}"
        };
    }

    private static CardDefinition ResolveLegendaryAdvancedAdvanced(CardDefinition mat1, CardDefinition mat2)
    {
        var faction = mat1.Faction;

        var archetypes = new[] { mat1.Archetypes[0], mat2.Archetypes[0] }
            .Distinct()
            .OrderBy(a => (int)a)
            .ToArray();

        var elements = new[] { mat1.Elements[0], mat2.Elements[0] }
            .Distinct()
            .OrderBy(e => (int)e)
            .ToArray();

        var arcStr    = string.Join("+", archetypes);
        var elemStr   = string.Join("+", elements);
        var abilityId = "ability-" + string.Join("-", archetypes.Select(a => a.ToString().ToLower()));

        return new CardDefinition
        {
            Id         = $"leg-{faction}-{arcStr}-{elemStr}",
            Name       = $"{arcStr} {elemStr} Legendary",
            Level      = CardLevel.Legendary,
            Archetypes = archetypes,
            Elements   = elements,
            Faction    = faction,
            BasePower  = archetypes.Length == 1 ? 6 : 7,
            AbilityId  = abilityId
        };
    }

    private static FusionValidation Fail(string error) =>
        new() { IsValid = false, Error = error };
}
