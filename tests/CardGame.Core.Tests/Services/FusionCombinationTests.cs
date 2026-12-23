using CardGame.Core.Catalog;
using CardGame.Core.Commands;
using CardGame.Core.Domain;
using CardGame.Core.Services;
using CardGame.Core.Tests.Helpers;
using Xunit;

namespace CardGame.Core.Tests.Services;

/// <summary>
/// Regression tests for the pure extraction <see cref="FusionResolver.ResolveCombination"/>
/// (Etapa 09A): it must agree with <see cref="FusionResolver.Validate"/> in a real match state.
/// </summary>
public class FusionCombinationTests
{
    private static readonly CardCatalog Catalog = CardCatalogLoader.LoadEmbedded();
    private readonly FusionResolver _resolver = new();

    private static CardDefinition Def(CardLevel level, string id, Archetype arch, Element elem,
        Faction faction = Faction.Order) =>
        TestDeckFactory.CreateDefinition(level, id, faction, arch, elem);

    private static GameState MakeActiveState()
    {
        var state = new GameState
        {
            CurrentPlayer = PlayerId.Player1,
            Phase         = TurnPhase.Action,
        };
        state.GetPlayer(PlayerId.Player1).SummonOrFuseActionAvailable = true;
        return state;
    }

    /// <summary>Validates a hand+hand fusion of the two definitions in a fresh match state.</summary>
    private FusionValidation ValidateHandHand(CardDefinition d1, CardDefinition d2, Archetype? choice)
    {
        var state = MakeActiveState();
        var i1 = CardInstance.Create(d1, PlayerId.Player1);
        var i2 = CardInstance.Create(d2, PlayerId.Player1);
        state.GetPlayer(PlayerId.Player1).Hand.Add(i1);
        state.GetPlayer(PlayerId.Player1).Hand.Add(i2);
        var cmd = new FuseCommand(PlayerId.Player1,
            new FusionMaterial(i1.InstanceId, null),
            new FusionMaterial(i2.InstanceId, null),
            new BoardPosition(PlayerId.Player1, 0, 0),
            choice);
        return _resolver.Validate(state, cmd);
    }

    // ─── Rejections: same messages, same order as Validate ────────────────────

    [Fact]
    public void LegendaryMaterial_IsInvalid_WithValidateMessage()
    {
        var leg  = Def(CardLevel.Legendary, "l", Archetype.Warrior, Element.Fire);
        var adv  = Def(CardLevel.Advanced,  "a", Archetype.Warrior, Element.Fire);

        var combination = FusionResolver.ResolveCombination(leg, adv);

        Assert.False(combination.IsValid);
        Assert.Empty(combination.ResultOptions);
        Assert.Equal("Legendary cards cannot be used as fusion materials.", combination.Error);
        Assert.Equal(combination.Error, ValidateHandHand(leg, adv, null).Error);
    }

    [Fact]
    public void LegendaryCheck_ComesBeforeFactionCheck()
    {
        var leg = Def(CardLevel.Legendary, "l", Archetype.Warrior, Element.Fire, Faction.Order);
        var adv = Def(CardLevel.Advanced,  "a", Archetype.Warrior, Element.Fire, Faction.Destruction);

        Assert.Equal("Legendary cards cannot be used as fusion materials.",
            FusionResolver.ResolveCombination(adv, leg).Error);
    }

    [Fact]
    public void DifferentFactions_AreInvalid_WithValidateMessage()
    {
        var b1 = Def(CardLevel.Base, "b1", Archetype.Warrior, Element.Fire, Faction.Order);
        var b2 = Def(CardLevel.Base, "b2", Archetype.Warrior, Element.Fire, Faction.Destruction);

        var combination = FusionResolver.ResolveCombination(b1, b2);

        Assert.False(combination.IsValid);
        Assert.Equal("Both fusion materials must belong to the same faction.", combination.Error);
        Assert.Equal(combination.Error, ValidateHandHand(b1, b2, null).Error);
    }

    [Fact]
    public void BaseBase_DifferentElements_IsInvalid()
    {
        var b1 = Def(CardLevel.Base, "b1", Archetype.Warrior, Element.Fire);
        var b2 = Def(CardLevel.Base, "b2", Archetype.Warrior, Element.Air);

        var combination = FusionResolver.ResolveCombination(b1, b2);

        Assert.False(combination.IsValid);
        Assert.Equal("Base+Base fusion requires matching elements.", combination.Error);
    }

    [Fact]
    public void OppositeElements_AreInvalid_ForLegendaryRecipes()
    {
        var adv  = Def(CardLevel.Advanced, "a", Archetype.Warrior, Element.Fire);
        var bas  = Def(CardLevel.Base,     "b", Archetype.Warrior, Element.Water);

        Assert.False(FusionResolver.ResolveCombination(adv, bas).IsValid);
    }

    // ─── Successes ────────────────────────────────────────────────────────────

    [Fact]
    public void BaseBase_DifferentArchetypes_HasTwoOptions_AndRequiresChoice()
    {
        var b1 = Def(CardLevel.Base, "b1", Archetype.Mage,    Element.Fire);
        var b2 = Def(CardLevel.Base, "b2", Archetype.Warrior, Element.Fire);

        var combination = FusionResolver.ResolveCombination(b1, b2);

        Assert.True(combination.IsValid);
        Assert.True(combination.RequiresResultChoice);
        Assert.Equal(new[] { "adv-Order-Warrior-Fire", "adv-Order-Mage-Fire" },
            combination.ResultOptions.Select(r => r.Id));
    }

    [Fact]
    public void TwoCopiesOfTheSameDefinition_AreACombination()
    {
        var adv = Catalog.GetById("adv-Order-Dragon-Earth")!;

        var combination = FusionResolver.ResolveCombination(adv, adv);

        Assert.True(combination.IsValid);
        Assert.Equal("leg-Order-Dragon-Earth", Assert.Single(combination.ResultOptions).Id);
    }

    [Fact]
    public void ResolveCombination_DoesNotChangeTheDefinitions()
    {
        var a = Catalog.GetById("adv-Order-Mage-Water")!;
        var b = Catalog.GetById("adv-Order-Fairy-Air")!;
        var before = (a with { }, b with { });

        FusionResolver.ResolveCombination(a, b);

        Assert.Equal(before.Item1.Archetypes, a.Archetypes);
        Assert.Equal(before.Item1.Elements,   a.Elements);
        Assert.Equal(before.Item2.Archetypes, b.Archetypes);
        Assert.Equal(before.Item2.Elements,   b.Elements);
    }

    // ─── Exhaustive consistency with Validate ─────────────────────────────────

    /// <summary>
    /// Every ordered pair of definitions of one faction: ResolveCombination agrees with
    /// Validate on validity, error message and result — with no choice, and with each option's
    /// archetype as the choice.
    /// </summary>
    [Theory]
    [InlineData(Faction.Order)]
    [InlineData(Faction.Destruction)]
    public void ResolveCombination_AgreesWithValidate_ForEveryPairOfAFaction(Faction faction)
    {
        var defs = Catalog.GetByFaction(faction);

        foreach (var d1 in defs)
        foreach (var d2 in defs)
        {
            var combination = FusionResolver.ResolveCombination(d1, d2);
            var noChoice    = ValidateHandHand(d1, d2, null);

            if (!combination.IsValid)
            {
                Assert.False(noChoice.IsValid, $"{d1.Id} + {d2.Id}");
                Assert.Equal(combination.Error, noChoice.Error);
                continue;
            }

            Assert.Equal(combination.ResultOptions.Select(r => r.Id), noChoice.ResultOptions.Select(r => r.Id));

            if (combination.RequiresResultChoice)
            {
                Assert.False(noChoice.IsValid, $"{d1.Id} + {d2.Id} requires a choice");
                foreach (var option in combination.ResultOptions)
                {
                    var chosen = ValidateHandHand(d1, d2, option.Archetypes[0]);
                    Assert.True(chosen.IsValid, $"{d1.Id} + {d2.Id} → {option.Id}");
                    Assert.Equal(option.Id, chosen.ResultDefinition!.Id);
                }
            }
            else
            {
                Assert.True(noChoice.IsValid, $"{d1.Id} + {d2.Id}");
                Assert.Equal(combination.ResultOptions[0].Id, noChoice.ResultDefinition!.Id);
            }
        }
    }

    [Fact]
    public void ResolveCombination_AgreesWithValidate_AcrossFactions()
    {
        foreach (var d1 in Catalog.GetByFaction(Faction.Order).Where(d => d.Level != CardLevel.Legendary))
        foreach (var d2 in Catalog.GetByFaction(Faction.Destruction).Where(d => d.Level != CardLevel.Legendary))
        {
            var combination = FusionResolver.ResolveCombination(d1, d2);
            Assert.False(combination.IsValid);
            Assert.Equal(combination.Error, ValidateHandHand(d1, d2, null).Error);
        }
    }
}
