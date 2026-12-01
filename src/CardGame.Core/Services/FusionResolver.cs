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

        if (mat1.Definition.Level == CardLevel.Legendary || mat2.Definition.Level == CardLevel.Legendary)
            return Fail("Legendary cards cannot be used as fusion materials.");

        if (mat1.Definition.Faction != mat2.Definition.Faction)
            return Fail("Both fusion materials must belong to the same faction.");

        if (!ValidateCombination(mat1.Definition, mat2.Definition, out var combError, out var resultDef))
            return Fail(combError!);

        if (!ValidateTargetPosition(cmd, state, out var posError))
            return Fail(posError!);

        return new FusionValidation
        {
            IsValid = true,
            Material1 = mat1,
            Material2 = mat2,
            ResultDefinition = resultDef,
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

    private static bool ValidateCombination(
        CardDefinition def1,
        CardDefinition def2,
        out string? error,
        out CardDefinition? resultDef)
    {
        resultDef = null;

        if (def1.Level == CardLevel.Base && def2.Level == CardLevel.Base)
        {
            if (def1.Archetypes[0] != def2.Archetypes[0])
            {
                error = "Base+Base fusion requires matching archetypes.";
                return false;
            }
            if (def1.Elements[0] != def2.Elements[0])
            {
                error = "Base+Base fusion requires matching elements.";
                return false;
            }
            resultDef = ResolveAdvanced(def1);
            error = null;
            return true;
        }

        // Legendary-producing combinations require elemental compatibility
        if (!AreElementsCompatible(def1.Elements[0], def2.Elements[0]))
        {
            error = $"Elements {def1.Elements[0]} and {def2.Elements[0]} are incompatible for fusion.";
            return false;
        }

        if (def1.Level == CardLevel.Advanced && def2.Level == CardLevel.Base)
        {
            resultDef = ResolveLegendaryAdvancedBase(def1);
            error = null;
            return true;
        }

        if (def1.Level == CardLevel.Base && def2.Level == CardLevel.Advanced)
        {
            resultDef = ResolveLegendaryAdvancedBase(def2);
            error = null;
            return true;
        }

        if (def1.Level == CardLevel.Advanced && def2.Level == CardLevel.Advanced)
        {
            resultDef = ResolveLegendaryAdvancedAdvanced(def1, def2);
            error = null;
            return true;
        }

        error = "Invalid level combination for fusion.";
        return false;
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

    private static CardDefinition ResolveAdvanced(CardDefinition baseCard)
    {
        var arch    = baseCard.Archetypes[0];
        var elem    = baseCard.Elements[0];
        var faction = baseCard.Faction;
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
