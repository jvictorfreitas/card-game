using CardGame.Core.Domain;
using Xunit;

namespace CardGame.Core.Tests.Domain;

public class CardInstanceTests
{
    private static CardDefinition MakeDef(int basePower = 4) => new()
    {
        Id = "def-1",
        Name = "Test Card",
        Level = CardLevel.Advanced,
        Archetypes = new[] { Archetype.Warrior },
        Elements = new[] { Element.Fire },
        Faction = Faction.Order,
        BasePower = basePower
    };

    [Fact]
    public void TwoInstances_SameDefinition_HaveDifferentInstanceIds()
    {
        var def = MakeDef();
        var a = CardInstance.Create(def, PlayerId.Player1);
        var b = CardInstance.Create(def, PlayerId.Player1);
        Assert.NotEqual(a.InstanceId, b.InstanceId);
    }

    [Fact]
    public void CurrentPower_Initially_EqualsBasePower()
    {
        var instance = CardInstance.Create(MakeDef(4), PlayerId.Player1);
        Assert.Equal(4, instance.CurrentPower);
    }

    [Fact]
    public void CurrentPower_WithDamage_DecreasesCorrectly()
    {
        var instance = CardInstance.Create(MakeDef(4), PlayerId.Player1);
        instance.AccumulatedDamage = 2;
        Assert.Equal(2, instance.CurrentPower);
    }

    [Fact]
    public void CurrentPower_NeverNegative()
    {
        var instance = CardInstance.Create(MakeDef(2), PlayerId.Player1);
        instance.AccumulatedDamage = 10;
        Assert.Equal(0, instance.CurrentPower);
    }

    [Fact]
    public void CurrentPower_WithBuffs_IncreasesCorrectly()
    {
        var instance = CardInstance.Create(MakeDef(4), PlayerId.Player1);
        instance.PowerBuffs = 3;
        Assert.Equal(7, instance.CurrentPower);
    }

    [Fact]
    public void CurrentPower_WithDebuffs_DecreasesCorrectly()
    {
        var instance = CardInstance.Create(MakeDef(4), PlayerId.Player1);
        instance.PowerDebuffs = 2;
        Assert.Equal(2, instance.CurrentPower);
    }

    [Fact]
    public void CurrentPower_CombinesAllModifiers()
    {
        var instance = CardInstance.Create(MakeDef(4), PlayerId.Player1);
        instance.PowerBuffs = 3;
        instance.PowerDebuffs = 1;
        instance.AccumulatedDamage = 2;
        // 4 + 3 - 1 - 2 = 4
        Assert.Equal(4, instance.CurrentPower);
    }

    [Fact]
    public void FreshInstance_IsNotStunned()
    {
        var instance = CardInstance.Create(MakeDef(), PlayerId.Player1);
        Assert.False(instance.IsStunned);
    }

    [Fact]
    public void FreshInstance_HasNotUsedRegenerate()
    {
        var instance = CardInstance.Create(MakeDef(), PlayerId.Player1);
        Assert.False(instance.HasUsedDestroyPrevention);
    }

    [Fact]
    public void Instances_HaveIndependentState()
    {
        var def = MakeDef(4);
        var a = CardInstance.Create(def, PlayerId.Player1);
        var b = CardInstance.Create(def, PlayerId.Player2);

        a.AccumulatedDamage = 3;
        a.IsStunned = true;

        Assert.Equal(0, b.AccumulatedDamage);
        Assert.False(b.IsStunned);
        Assert.Equal(4, b.CurrentPower);
        Assert.Equal(PlayerId.Player2, b.Owner);
    }
}
