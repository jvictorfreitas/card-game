using CardGame.Core.Domain;
using Xunit;

namespace CardGame.Core.Tests.Domain;

public class CardDefinitionTests
{
    private static CardDefinition MakeBase(string id = "base-1") => new()
    {
        Id = id,
        Name = "Test Base",
        Level = CardLevel.Base,
        Archetypes = new[] { Archetype.Warrior },
        Elements = new[] { Element.Fire },
        Faction = Faction.Order,
        BasePower = 2
    };

    private static CardDefinition MakeLegendaryHybrid() => new()
    {
        Id = "leg-hybrid",
        Name = "Test Hybrid",
        Level = CardLevel.Legendary,
        Archetypes = new[] { Archetype.Warrior, Archetype.Mage },
        Elements = new[] { Element.Fire, Element.Air },
        Faction = Faction.Order,
        BasePower = 7
    };

    private static CardDefinition MakeLegendarySpecialized() => new()
    {
        Id = "leg-spec",
        Name = "Test Specialized",
        Level = CardLevel.Legendary,
        Archetypes = new[] { Archetype.Dragon },
        Elements = new[] { Element.Fire },
        Faction = Faction.Destruction,
        BasePower = 6
    };

    [Fact]
    public void BaseCard_HasSingleArchetypeAndElement()
    {
        var def = MakeBase();
        Assert.Single(def.Archetypes);
        Assert.Single(def.Elements);
    }

    [Fact]
    public void LegendaryHybrid_IsHybridTrue_IsSpecializedFalse()
    {
        var def = MakeLegendaryHybrid();
        Assert.True(def.IsHybrid);
        Assert.False(def.IsSpecialized);
    }

    [Fact]
    public void LegendarySpecialized_IsSpecializedTrue_IsHybridFalse()
    {
        var def = MakeLegendarySpecialized();
        Assert.True(def.IsSpecialized);
        Assert.False(def.IsHybrid);
    }

    [Fact]
    public void BaseCard_IsNeitherHybridNorSpecialized()
    {
        var def = MakeBase();
        Assert.False(def.IsHybrid);
        Assert.False(def.IsSpecialized);
    }

    [Fact]
    public void Definitions_WithSameId_AreEqual()
    {
        var a = MakeBase("same-id");
        var b = MakeBase("same-id");
        Assert.Equal(a, b);
    }

    [Fact]
    public void Definitions_WithDifferentIds_AreNotEqual()
    {
        var a = MakeBase("id-a");
        var b = MakeBase("id-b");
        Assert.NotEqual(a, b);
    }
}
