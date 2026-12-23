using CardGame.Core.Commands;
using CardGame.Core.Domain;
using CardGame.Core.Events;
using CardGame.Core.Services;
using CardGame.Core.Tests.Helpers;
using Xunit;

namespace CardGame.Core.Tests.Services;

public class FusionResolverTests
{
    private readonly FusionResolver _sut = new();
    private readonly TurnEngine _engine = new();

    // ─── Helpers ──────────────────────────────────────────────────────────────

    private static GameState MakeActiveState(PlayerId player = PlayerId.Player1)
    {
        var state = new GameState();
        state.CurrentPlayer = player;
        state.Phase = TurnPhase.Action;
        state.GetPlayer(player).SummonOrFuseActionAvailable = true;
        return state;
    }

    private static CardDefinition Def(CardLevel level, string id,
        Archetype arch = Archetype.Warrior, Element elem = Element.Fire,
        Faction faction = Faction.Order) =>
        TestDeckFactory.CreateDefinition(level, id, faction, arch, elem);

    private static (CardInstance I1, CardInstance I2) AddToHand(
        GameState state, PlayerId player, CardDefinition def1, CardDefinition def2)
    {
        var i1 = CardInstance.Create(def1, player);
        var i2 = CardInstance.Create(def2, player);
        state.GetPlayer(player).Hand.Add(i1);
        state.GetPlayer(player).Hand.Add(i2);
        return (i1, i2);
    }

    private static BoardPosition Place(GameState state, CardInstance card, int row = 0, int col = 0)
    {
        var pos = new BoardPosition(card.Owner, row, col);
        state.Board.TryPlace(pos, card);
        return pos;
    }

    private static FuseCommand HH(PlayerId p, CardInstance m1, CardInstance m2, BoardPosition t) =>
        new(p, new FusionMaterial(m1.InstanceId, null), new FusionMaterial(m2.InstanceId, null), t);

    private static FuseCommand BH(PlayerId p, CardInstance board, BoardPosition bPos, CardInstance hand, BoardPosition t) =>
        new(p, new FusionMaterial(board.InstanceId, bPos), new FusionMaterial(hand.InstanceId, null), t);

    private static FuseCommand BB(PlayerId p, CardInstance b1, BoardPosition p1, CardInstance b2, BoardPosition p2, BoardPosition t) =>
        new(p, new FusionMaterial(b1.InstanceId, p1), new FusionMaterial(b2.InstanceId, p2), t);

    private static BoardPosition BackRow(PlayerId player, int col = 0) => new(player, 0, col);

    // ─── Compatibility ────────────────────────────────────────────────────────

    [Fact]
    public void BaseBase_SameArchetypeAndElement_IsValid()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Base, "b2", Archetype.Warrior, Element.Fire));
        Assert.True(_sut.Validate(state, HH(PlayerId.Player1, i1, i2, BackRow(PlayerId.Player1))).IsValid);
    }

    [Fact]
    public void BaseBase_DifferentArchetype_WithoutResultChoice_IsInvalid()
    {
        // DEC-FUS-006: the combination is allowed, but the player must pick the result.
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Base, "b2", Archetype.Mage,    Element.Fire));
        var v = _sut.Validate(state, HH(PlayerId.Player1, i1, i2, BackRow(PlayerId.Player1)));
        Assert.False(v.IsValid);
        Assert.True(v.RequiresResultChoice);
    }

    [Fact]
    public void BaseBase_DifferentArchetype_WithResultChoice_IsValid()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Base, "b2", Archetype.Mage,    Element.Fire));
        var cmd = HH(PlayerId.Player1, i1, i2, BackRow(PlayerId.Player1)) with { ResultArchetype = Archetype.Mage };
        Assert.True(_sut.Validate(state, cmd).IsValid);
    }

    [Fact]
    public void BaseBase_DifferentElement_IsInvalid()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Base, "b2", Archetype.Warrior, Element.Water));
        Assert.False(_sut.Validate(state, HH(PlayerId.Player1, i1, i2, BackRow(PlayerId.Player1))).IsValid);
    }

    [Fact]
    public void AdvancedBase_EqualElement_IsValid()
    {
        var state = MakeActiveState();
        var (adv, bas) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Base,     "b1", Archetype.Mage,    Element.Fire));
        Assert.True(_sut.Validate(state, HH(PlayerId.Player1, adv, bas, BackRow(PlayerId.Player1))).IsValid);
    }

    [Fact]
    public void AdvancedBase_AdjacentElement_IsValid()
    {
        var state = MakeActiveState();
        var (adv, bas) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Base,     "b1", Archetype.Mage,    Element.Air)); // Fire↔Air adjacent
        Assert.True(_sut.Validate(state, HH(PlayerId.Player1, adv, bas, BackRow(PlayerId.Player1))).IsValid);
    }

    [Fact]
    public void AdvancedBase_OppositeElement_IsInvalid()
    {
        var state = MakeActiveState();
        var (adv, bas) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Base,     "b1", Archetype.Mage,    Element.Water)); // Fire↔Water opposite
        Assert.False(_sut.Validate(state, HH(PlayerId.Player1, adv, bas, BackRow(PlayerId.Player1))).IsValid);
    }

    [Fact]
    public void AdvancedAdvanced_EqualElement_IsValid()
    {
        var state = MakeActiveState();
        var (a1, a2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Advanced, "a2", Archetype.Mage,    Element.Fire));
        Assert.True(_sut.Validate(state, HH(PlayerId.Player1, a1, a2, BackRow(PlayerId.Player1))).IsValid);
    }

    [Fact]
    public void AdvancedAdvanced_AdjacentElement_IsValid()
    {
        var state = MakeActiveState();
        var (a1, a2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Advanced, "a2", Archetype.Mage,    Element.Earth)); // Fire↔Earth adjacent
        Assert.True(_sut.Validate(state, HH(PlayerId.Player1, a1, a2, BackRow(PlayerId.Player1))).IsValid);
    }

    [Fact]
    public void AdvancedAdvanced_OppositeElement_IsInvalid()
    {
        var state = MakeActiveState();
        var (a1, a2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Air),
            Def(CardLevel.Advanced, "a2", Archetype.Mage,    Element.Earth)); // Air↔Earth opposite
        Assert.False(_sut.Validate(state, HH(PlayerId.Player1, a1, a2, BackRow(PlayerId.Player1))).IsValid);
    }

    [Fact]
    public void LegendaryAsMaterial_IsInvalid()
    {
        var state = MakeActiveState();
        var leg = CardInstance.Create(new CardDefinition
        {
            Id = "leg", Name = "Leg", Level = CardLevel.Legendary,
            Archetypes = new[] { Archetype.Warrior, Archetype.Mage },
            Elements   = new[] { Element.Fire, Element.Air },
            Faction = Faction.Order, BasePower = 7
        }, PlayerId.Player1);
        var bas = CardInstance.Create(Def(CardLevel.Base, "b1"), PlayerId.Player1);
        state.Player1.Hand.Add(leg);
        state.Player1.Hand.Add(bas);
        Assert.False(_sut.Validate(state, HH(PlayerId.Player1, leg, bas, BackRow(PlayerId.Player1))).IsValid);
    }

    [Fact]
    public void DifferentFactions_IsInvalid()
    {
        var state = MakeActiveState();
        var (m1, m2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire, Faction.Order),
            Def(CardLevel.Advanced, "a2", Archetype.Warrior, Element.Fire, Faction.Destruction));
        Assert.False(_sut.Validate(state, HH(PlayerId.Player1, m1, m2, BackRow(PlayerId.Player1))).IsValid);
    }

    [Fact]
    public void SameInstance_AsBothMaterials_IsInvalid()
    {
        var state = MakeActiveState();
        var card = CardInstance.Create(Def(CardLevel.Base, "b1"), PlayerId.Player1);
        state.Player1.Hand.Add(card);
        var cmd = new FuseCommand(PlayerId.Player1,
            new FusionMaterial(card.InstanceId, null),
            new FusionMaterial(card.InstanceId, null),
            BackRow(PlayerId.Player1));
        Assert.False(_sut.Validate(state, cmd).IsValid);
    }

    [Fact]
    public void DistinctInstances_SameDefinition_IsValid()
    {
        var state = MakeActiveState();
        var def = Def(CardLevel.Base, "b-shared", Archetype.Warrior, Element.Fire);
        var i1  = CardInstance.Create(def, PlayerId.Player1);
        var i2  = CardInstance.Create(def, PlayerId.Player1);
        state.Player1.Hand.Add(i1);
        state.Player1.Hand.Add(i2);
        Assert.True(_sut.Validate(state, HH(PlayerId.Player1, i1, i2, BackRow(PlayerId.Player1))).IsValid);
    }

    // ─── Elemental compatibility matrix ───────────────────────────────────────

    [Theory]
    [InlineData(Element.Fire,  Element.Air,   true)]
    [InlineData(Element.Fire,  Element.Earth, true)]
    [InlineData(Element.Water, Element.Air,   true)]
    [InlineData(Element.Water, Element.Earth, true)]
    [InlineData(Element.Fire,  Element.Water, false)]
    [InlineData(Element.Air,   Element.Earth, false)]
    [InlineData(Element.Fire,  Element.Fire,  true)]
    [InlineData(Element.Water, Element.Water, true)]
    [InlineData(Element.Earth, Element.Earth, true)]
    [InlineData(Element.Air,   Element.Air,   true)]
    public void ElementalCompatibility_IsSymmetric(Element e1, Element e2, bool expected)
    {
        Assert.Equal(expected, FusionResolver.AreElementsCompatible(e1, e2));
        Assert.Equal(expected, FusionResolver.AreElementsCompatible(e2, e1));
    }

    // ─── Identity ─────────────────────────────────────────────────────────────

    [Fact]
    public void BaseBase_ResultIsAdvanced_PowerFour()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1", Archetype.Dragon, Element.Fire),
            Def(CardLevel.Base, "b2", Archetype.Dragon, Element.Fire));
        var v = _sut.Validate(state, HH(PlayerId.Player1, i1, i2, BackRow(PlayerId.Player1)));
        Assert.True(v.IsValid);
        Assert.Equal(CardLevel.Advanced, v.ResultDefinition!.Level);
        Assert.Equal(4, v.ResultDefinition.BasePower);
    }

    [Fact]
    public void BaseBase_OrderDoesNotChangeResultId()
    {
        var def1 = Def(CardLevel.Base, "b1", Archetype.Dragon, Element.Fire);
        var def2 = Def(CardLevel.Base, "b2", Archetype.Dragon, Element.Fire);
        var target = BackRow(PlayerId.Player1);

        var s1 = MakeActiveState();
        var (a, b) = AddToHand(s1, PlayerId.Player1, def1, def2);
        var r1 = _sut.Validate(s1, HH(PlayerId.Player1, a, b, target));

        var s2 = MakeActiveState();
        var (c, d) = AddToHand(s2, PlayerId.Player1, def1, def2);
        var r2 = _sut.Validate(s2, HH(PlayerId.Player1, d, c, target)); // reversed

        Assert.Equal(r1.ResultDefinition!.Id, r2.ResultDefinition!.Id);
    }

    [Fact]
    public void AdvancedBase_PreservesAdvancedAttributes_PowerSix()
    {
        var state = MakeActiveState();
        var (adv, bas) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Advanced, "a1", Archetype.Dragon, Element.Air),
            Def(CardLevel.Base,     "b1", Archetype.Mage,   Element.Fire)); // Air↔Fire adjacent
        var v = _sut.Validate(state, HH(PlayerId.Player1, adv, bas, BackRow(PlayerId.Player1)));
        Assert.True(v.IsValid);
        var r = v.ResultDefinition!;
        Assert.Equal(CardLevel.Legendary, r.Level);
        Assert.Equal(Archetype.Dragon, r.Archetypes[0]);
        Assert.Equal(Element.Air,      r.Elements[0]);
        Assert.Equal(6, r.BasePower);
    }

    [Fact]
    public void AdvancedBase_OrderDoesNotChangeResultId()
    {
        var advDef = Def(CardLevel.Advanced, "a1", Archetype.Dragon, Element.Air);
        var basDef = Def(CardLevel.Base,     "b1", Archetype.Mage,   Element.Fire);
        var target = BackRow(PlayerId.Player1);

        var s1 = MakeActiveState();
        var (adv1, bas1) = AddToHand(s1, PlayerId.Player1, advDef, basDef);
        var r1 = _sut.Validate(s1, HH(PlayerId.Player1, adv1, bas1, target));

        var s2 = MakeActiveState();
        var (bas2, adv2) = AddToHand(s2, PlayerId.Player1, basDef, advDef);
        var r2 = _sut.Validate(s2, HH(PlayerId.Player1, bas2, adv2, target)); // base first

        Assert.Equal(r1.ResultDefinition!.Id, r2.ResultDefinition!.Id);
    }

    [Fact]
    public void AdvancedAdvanced_SameArchetype_Specialized_PowerSix()
    {
        var state = MakeActiveState();
        var (a1, a2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Advanced, "a2", Archetype.Warrior, Element.Air)); // adjacent
        var v = _sut.Validate(state, HH(PlayerId.Player1, a1, a2, BackRow(PlayerId.Player1)));
        Assert.True(v.IsValid);
        Assert.True(v.ResultDefinition!.IsSpecialized);
        Assert.Equal(6, v.ResultDefinition.BasePower);
    }

    [Fact]
    public void AdvancedAdvanced_DifferentArchetypes_Hybrid_PowerSeven()
    {
        var state = MakeActiveState();
        var (a1, a2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Advanced, "a2", Archetype.Mage,    Element.Fire));
        var v = _sut.Validate(state, HH(PlayerId.Player1, a1, a2, BackRow(PlayerId.Player1)));
        Assert.True(v.IsValid);
        Assert.True(v.ResultDefinition!.IsHybrid);
        Assert.Equal(7, v.ResultDefinition.BasePower);
    }

    [Fact]
    public void AdvancedAdvanced_SameElements_OneElementInResult()
    {
        var state = MakeActiveState();
        var (a1, a2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Advanced, "a2", Archetype.Mage,    Element.Fire));
        var v = _sut.Validate(state, HH(PlayerId.Player1, a1, a2, BackRow(PlayerId.Player1)));
        Assert.Single(v.ResultDefinition!.Elements);
    }

    [Fact]
    public void AdvancedAdvanced_DifferentAdjacentElements_TwoElementsInResult()
    {
        var state = MakeActiveState();
        var (a1, a2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Advanced, "a2", Archetype.Mage,    Element.Air));
        var v = _sut.Validate(state, HH(PlayerId.Player1, a1, a2, BackRow(PlayerId.Player1)));
        Assert.Equal(2, v.ResultDefinition!.Elements.Count);
    }

    [Fact]
    public void AdvancedAdvanced_OrderDoesNotChangeResultId()
    {
        var def1 = Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire);
        var def2 = Def(CardLevel.Advanced, "a2", Archetype.Dragon,  Element.Fire);
        var target = BackRow(PlayerId.Player1);

        var s1 = MakeActiveState();
        var (a, b) = AddToHand(s1, PlayerId.Player1, def1, def2);
        var r1 = _sut.Validate(s1, HH(PlayerId.Player1, a, b, target));

        var s2 = MakeActiveState();
        var (c, d) = AddToHand(s2, PlayerId.Player1, def1, def2);
        var r2 = _sut.Validate(s2, HH(PlayerId.Player1, d, c, target));

        Assert.Equal(r1.ResultDefinition!.Id, r2.ResultDefinition!.Id);
    }

    [Fact]
    public void EquivalentRecipes_ProduceSameCanonicalId()
    {
        // Any base paired with the same advanced should produce the same legendary
        var advDef  = Def(CardLevel.Advanced, "a1", Archetype.Dragon, Element.Fire);
        var base1   = Def(CardLevel.Base, "b1", Archetype.Warrior, Element.Fire);
        var base2   = Def(CardLevel.Base, "b2", Archetype.Mage,    Element.Earth); // Fire↔Earth adjacent

        var s1 = MakeActiveState();
        var (adv1, b1) = AddToHand(s1, PlayerId.Player1, advDef, base1);
        var r1 = _sut.Validate(s1, HH(PlayerId.Player1, adv1, b1, BackRow(PlayerId.Player1)));

        var s2 = MakeActiveState();
        var (adv2, b2) = AddToHand(s2, PlayerId.Player1, advDef, base2);
        var r2 = _sut.Validate(s2, HH(PlayerId.Player1, adv2, b2, BackRow(PlayerId.Player1)));

        Assert.Equal(r1.ResultDefinition!.Id, r2.ResultDefinition!.Id);
    }

    [Fact]
    public void ResultDefinition_HasAbilityIdSet()
    {
        var state = MakeActiveState();
        var (a1, a2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Advanced, "a2", Archetype.Mage,    Element.Fire));
        var v = _sut.Validate(state, HH(PlayerId.Player1, a1, a2, BackRow(PlayerId.Player1)));
        Assert.NotNull(v.ResultDefinition!.AbilityId);
    }

    // ─── Base+Base with different archetypes (DEC-FUS-006) ───────────────────

    [Theory]
    [InlineData(Archetype.Warrior)]
    [InlineData(Archetype.Mage)]
    public void MixedBaseBase_ChosenArchetype_DefinesAdvancedResult(Archetype choice)
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Base, "b2", Archetype.Mage,    Element.Fire));
        var cmd = HH(PlayerId.Player1, i1, i2, BackRow(PlayerId.Player1)) with { ResultArchetype = choice };

        var v = _sut.Validate(state, cmd);

        Assert.True(v.IsValid);
        Assert.Equal(CardLevel.Advanced, v.ResultDefinition!.Level);
        Assert.Equal(4, v.ResultDefinition.BasePower);
        Assert.Equal(new[] { choice }, v.ResultDefinition.Archetypes);
        Assert.Equal(new[] { Element.Fire }, v.ResultDefinition.Elements);
        Assert.Equal($"adv-Order-{choice}-Fire", v.ResultDefinition.Id);
    }

    [Fact]
    public void MixedBaseBase_ResultOptions_AreBothArchetypes_InCanonicalOrder()
    {
        var def1 = Def(CardLevel.Base, "b1", Archetype.Mage,    Element.Water);
        var def2 = Def(CardLevel.Base, "b2", Archetype.Warrior, Element.Water);
        var target = BackRow(PlayerId.Player1);

        var s1 = MakeActiveState();
        var (a, b) = AddToHand(s1, PlayerId.Player1, def1, def2);
        var r1 = _sut.Validate(s1, HH(PlayerId.Player1, a, b, target));

        var s2 = MakeActiveState();
        var (c, d) = AddToHand(s2, PlayerId.Player1, def1, def2);
        var r2 = _sut.Validate(s2, HH(PlayerId.Player1, d, c, target)); // reversed

        var expected = new[] { "adv-Order-Warrior-Water", "adv-Order-Mage-Water" };
        Assert.Equal(expected, r1.ResultOptions.Select(o => o.Id));
        Assert.Equal(expected, r2.ResultOptions.Select(o => o.Id));
    }

    [Fact]
    public void MixedBaseBase_OrderDoesNotChangeChosenResult()
    {
        var def1 = Def(CardLevel.Base, "b1", Archetype.Dragon, Element.Air);
        var def2 = Def(CardLevel.Base, "b2", Archetype.Fairy,  Element.Air);
        var target = BackRow(PlayerId.Player1);

        var s1 = MakeActiveState();
        var (a, b) = AddToHand(s1, PlayerId.Player1, def1, def2);
        var r1 = _sut.Validate(s1, HH(PlayerId.Player1, a, b, target) with { ResultArchetype = Archetype.Fairy });

        var s2 = MakeActiveState();
        var (c, d) = AddToHand(s2, PlayerId.Player1, def1, def2);
        var r2 = _sut.Validate(s2, HH(PlayerId.Player1, d, c, target) with { ResultArchetype = Archetype.Fairy });

        Assert.Equal(r1.ResultDefinition!.Id, r2.ResultDefinition!.Id);
    }

    [Fact]
    public void MixedBaseBase_ChoiceOfThirdArchetype_IsInvalid()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Base, "b2", Archetype.Mage,    Element.Fire));
        var cmd = HH(PlayerId.Player1, i1, i2, BackRow(PlayerId.Player1)) with { ResultArchetype = Archetype.Dragon };

        var v = _sut.Validate(state, cmd);

        Assert.False(v.IsValid);
        Assert.Equal(2, v.ResultOptions.Count); // options still offered to the preview
    }

    [Fact]
    public void MixedBaseBase_DifferentElement_IsInvalid_WithoutOptions()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Base, "b2", Archetype.Mage,    Element.Air)); // adjacent is not enough for B+B
        var cmd = HH(PlayerId.Player1, i1, i2, BackRow(PlayerId.Player1)) with { ResultArchetype = Archetype.Warrior };

        var v = _sut.Validate(state, cmd);

        Assert.False(v.IsValid);
        Assert.Empty(v.ResultOptions);
    }

    [Fact]
    public void MixedBaseBase_DifferentFactions_IsInvalid()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1", Archetype.Warrior, Element.Fire, Faction.Order),
            Def(CardLevel.Base, "b2", Archetype.Mage,    Element.Fire, Faction.Destruction));
        var cmd = HH(PlayerId.Player1, i1, i2, BackRow(PlayerId.Player1)) with { ResultArchetype = Archetype.Warrior };
        Assert.False(_sut.Validate(state, cmd).IsValid);
    }

    [Fact]
    public void SameArchetypeBaseBase_HasSingleOption_ChoiceOptional()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1", Archetype.Zombie, Element.Earth),
            Def(CardLevel.Base, "b2", Archetype.Zombie, Element.Earth));
        var target = BackRow(PlayerId.Player1);

        var noChoice   = _sut.Validate(state, HH(PlayerId.Player1, i1, i2, target));
        var sameChoice = _sut.Validate(state, HH(PlayerId.Player1, i1, i2, target) with { ResultArchetype = Archetype.Zombie });
        var badChoice  = _sut.Validate(state, HH(PlayerId.Player1, i1, i2, target) with { ResultArchetype = Archetype.Demon });

        Assert.True(noChoice.IsValid);
        Assert.False(noChoice.RequiresResultChoice);
        Assert.True(sameChoice.IsValid);
        Assert.False(badChoice.IsValid);
    }

    [Fact]
    public void AdvancedBase_WithResultChoice_IsInvalid()
    {
        // The choice exists only for Base+Base; legendary identity rules are unchanged.
        var state = MakeActiveState();
        var (adv, bas) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Base,     "b1", Archetype.Mage,    Element.Fire));
        var cmd = HH(PlayerId.Player1, adv, bas, BackRow(PlayerId.Player1)) with { ResultArchetype = Archetype.Warrior };
        Assert.False(_sut.Validate(state, cmd).IsValid);
    }

    [Fact]
    public void MixedBaseBase_MissingChoice_Execute_DoesNotModifyState()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Base, "b2", Archetype.Mage,    Element.Fire));
        var target = BackRow(PlayerId.Player1);

        var result = _engine.Execute(state, HH(PlayerId.Player1, i1, i2, target));

        Assert.False(result.IsSuccess);
        Assert.Equal(2, state.Player1.Hand.Count);
        Assert.Empty(state.Player1.FusionZone);
        Assert.True(state.Player1.SummonOrFuseActionAvailable);
        Assert.True(state.Board.IsEmpty(target));
    }

    [Fact]
    public void MixedBaseBase_Execute_PlacesChosenAdvanced_AndConsumesMaterials()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Base, "b2", Archetype.Mage,    Element.Fire));
        var target = BackRow(PlayerId.Player1, col: 2);
        var cmd = HH(PlayerId.Player1, i1, i2, target) with { ResultArchetype = Archetype.Warrior };

        var result = _engine.Execute(state, cmd);

        Assert.True(result.IsSuccess);
        var unit = state.Board.GetAt(target);
        Assert.NotNull(unit);
        Assert.Equal("adv-Order-Warrior-Fire", unit!.Definition.Id);
        Assert.Empty(state.Player1.Hand);
        Assert.Equal(2, state.Player1.FusionZone.Count);
        Assert.False(state.Player1.SummonOrFuseActionAvailable);
    }

    [Fact]
    public void MixedBaseBase_BoardAndHand_WithChoice_IsValid()
    {
        var state = MakeActiveState();
        var onBoard = CardInstance.Create(Def(CardLevel.Base, "b1", Archetype.Demon, Element.Earth), PlayerId.Player1);
        var inHand  = CardInstance.Create(Def(CardLevel.Base, "b2", Archetype.Zombie, Element.Earth), PlayerId.Player1);
        var pos = Place(state, onBoard, row: 1, col: 3);
        state.Player1.Hand.Add(inHand);

        var cmd = BH(PlayerId.Player1, onBoard, pos, inHand, pos) with { ResultArchetype = Archetype.Zombie };
        var v = _sut.Validate(state, cmd);

        Assert.True(v.IsValid);
        Assert.Equal("adv-Order-Zombie-Earth", v.ResultDefinition!.Id);
    }

    // ─── Positioning ──────────────────────────────────────────────────────────

    [Fact]
    public void HandHand_BackRowEmpty_IsValid()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1"), Def(CardLevel.Base, "b2"));
        var target = BackRow(PlayerId.Player1, 2);
        var v = _sut.Validate(state, HH(PlayerId.Player1, i1, i2, target));
        Assert.True(v.IsValid);
        Assert.Equal(target, v.ResultPosition);
    }

    [Fact]
    public void HandHand_FrontRow_IsInvalid()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1"), Def(CardLevel.Base, "b2"));
        Assert.False(_sut.Validate(state,
            HH(PlayerId.Player1, i1, i2, new BoardPosition(PlayerId.Player1, 1, 0))).IsValid);
    }

    [Fact]
    public void HandHand_OccupiedPosition_IsInvalid()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1"), Def(CardLevel.Base, "b2"));
        var target = BackRow(PlayerId.Player1);
        state.Board.TryPlace(target, CardInstance.Create(Def(CardLevel.Base, "occ"), PlayerId.Player1));
        Assert.False(_sut.Validate(state, HH(PlayerId.Player1, i1, i2, target)).IsValid);
    }

    [Fact]
    public void BoardHand_Target_EqualsBoardPosition_IsValid()
    {
        var state    = MakeActiveState();
        var advCard  = CardInstance.Create(Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire), PlayerId.Player1);
        var boardPos = Place(state, advCard, 0, 1);
        var handCard = CardInstance.Create(Def(CardLevel.Base, "b1", Archetype.Mage, Element.Fire), PlayerId.Player1);
        state.Player1.Hand.Add(handCard);
        Assert.True(_sut.Validate(state, BH(PlayerId.Player1, advCard, boardPos, handCard, boardPos)).IsValid);
    }

    [Fact]
    public void BoardHand_Target_DifferentFromBoardPosition_IsInvalid()
    {
        var state    = MakeActiveState();
        var advCard  = CardInstance.Create(Def(CardLevel.Advanced, "a1"), PlayerId.Player1);
        var boardPos = Place(state, advCard, 0, 1);
        var handCard = CardInstance.Create(Def(CardLevel.Base, "b1"), PlayerId.Player1);
        state.Player1.Hand.Add(handCard);
        var wrongTarget = BackRow(PlayerId.Player1, 3);
        Assert.False(_sut.Validate(state, BH(PlayerId.Player1, advCard, boardPos, handCard, wrongTarget)).IsValid);
    }

    [Fact]
    public void BoardBoard_Target_EqualsMat1Position_IsValid()
    {
        var state = MakeActiveState();
        var c1 = CardInstance.Create(Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire), PlayerId.Player1);
        var c2 = CardInstance.Create(Def(CardLevel.Advanced, "a2", Archetype.Mage,    Element.Fire), PlayerId.Player1);
        var p1 = Place(state, c1, 0, 0);
        var p2 = Place(state, c2, 0, 2);
        Assert.True(_sut.Validate(state, BB(PlayerId.Player1, c1, p1, c2, p2, p1)).IsValid);
    }

    [Fact]
    public void BoardBoard_Target_EqualsMat2Position_IsValid()
    {
        var state = MakeActiveState();
        var c1 = CardInstance.Create(Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire), PlayerId.Player1);
        var c2 = CardInstance.Create(Def(CardLevel.Advanced, "a2", Archetype.Mage,    Element.Fire), PlayerId.Player1);
        var p1 = Place(state, c1, 0, 0);
        var p2 = Place(state, c2, 0, 2);
        Assert.True(_sut.Validate(state, BB(PlayerId.Player1, c1, p1, c2, p2, p2)).IsValid);
    }

    [Fact]
    public void BoardBoard_ThirdPosition_IsInvalid()
    {
        var state = MakeActiveState();
        var c1 = CardInstance.Create(Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire), PlayerId.Player1);
        var c2 = CardInstance.Create(Def(CardLevel.Advanced, "a2", Archetype.Mage,    Element.Fire), PlayerId.Player1);
        var p1 = Place(state, c1, 0, 0);
        var p2 = Place(state, c2, 0, 2);
        var third = BackRow(PlayerId.Player1, 4); // empty but not mat1 or mat2 pos
        Assert.False(_sut.Validate(state, BB(PlayerId.Player1, c1, p1, c2, p2, third)).IsValid);
    }

    // ─── Stunned materials (DEC-FUS-003) ─────────────────────────────────────

    [Fact]
    public void StunnedMaterial_FromBoard_IsAccepted()
    {
        var state   = MakeActiveState();
        var advCard = CardInstance.Create(Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire), PlayerId.Player1);
        advCard.IsStunned = true;
        var pos     = Place(state, advCard, 0, 0);
        var basCard = CardInstance.Create(Def(CardLevel.Base, "b1", Archetype.Mage, Element.Fire), PlayerId.Player1);
        state.Player1.Hand.Add(basCard);
        Assert.True(_sut.Validate(state, BH(PlayerId.Player1, advCard, pos, basCard, pos)).IsValid);
    }

    [Fact]
    public void TwoStunnedMaterials_AreAccepted()
    {
        var state = MakeActiveState();
        var c1 = CardInstance.Create(Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire), PlayerId.Player1);
        var c2 = CardInstance.Create(Def(CardLevel.Advanced, "a2", Archetype.Mage,    Element.Fire), PlayerId.Player1);
        c1.IsStunned = true;
        c2.IsStunned = true;
        var p1 = Place(state, c1, 0, 0);
        var p2 = Place(state, c2, 0, 1);
        Assert.True(_sut.Validate(state, BB(PlayerId.Player1, c1, p1, c2, p2, p1)).IsValid);
    }

    // ─── Atomicity ────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_DoesNotModifyState()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1"), Def(CardLevel.Base, "b2"));
        var target = BackRow(PlayerId.Player1);

        var handBefore   = state.Player1.Hand.Count;
        var actionBefore = state.Player1.SummonOrFuseActionAvailable;

        _sut.Validate(state, HH(PlayerId.Player1, i1, i2, target));

        Assert.Equal(handBefore, state.Player1.Hand.Count);
        Assert.Equal(actionBefore, state.Player1.SummonOrFuseActionAvailable);
        Assert.True(state.Board.IsEmpty(target));
    }

    [Fact]
    public void InvalidFusion_DoesNotModifyState()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1", Archetype.Warrior, Element.Fire),
            Def(CardLevel.Base, "b2", Archetype.Warrior, Element.Water)); // different element → invalid B+B
        var handBefore = state.Player1.Hand.Count;

        _sut.Validate(state, HH(PlayerId.Player1, i1, i2, BackRow(PlayerId.Player1)));

        Assert.Equal(handBefore, state.Player1.Hand.Count);
        Assert.True(state.Player1.SummonOrFuseActionAvailable);
    }

    [Fact]
    public void MaterialInWrongZone_IsInvalid()
    {
        var state   = MakeActiveState();
        var card    = CardInstance.Create(Def(CardLevel.Base, "b1"), PlayerId.Player1);
        var card2   = CardInstance.Create(Def(CardLevel.Base, "b2"), PlayerId.Player1);
        state.Player1.Hand.Add(card);
        state.Player1.Hand.Add(card2);
        var fakePos = BackRow(PlayerId.Player1); // board is empty here

        // Claims card is from board but it's actually in hand
        var cmd = new FuseCommand(PlayerId.Player1,
            new FusionMaterial(card.InstanceId, fakePos),
            new FusionMaterial(card2.InstanceId, null),
            fakePos);
        Assert.False(_sut.Validate(state, cmd).IsValid);
    }

    // ─── TurnEngine integration (execution path) ──────────────────────────────

    [Fact]
    public void Fuse_HandHand_Succeeds_MaterialsInFusionZone()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1"), Def(CardLevel.Base, "b2"));
        var target = BackRow(PlayerId.Player1);

        var result = _engine.Execute(state, HH(PlayerId.Player1, i1, i2, target));

        Assert.True(result.IsSuccess);
        Assert.Empty(state.Player1.Hand);
        Assert.Equal(2, state.Player1.FusionZone.Count);
        Assert.Contains(i1, state.Player1.FusionZone);
        Assert.Contains(i2, state.Player1.FusionZone);
    }

    [Fact]
    public void Fuse_HandHand_ResultOnBoard_NoInheritedState()
    {
        var state = MakeActiveState();
        var def1 = Def(CardLevel.Base, "b1", Archetype.Dragon, Element.Fire);
        var def2 = Def(CardLevel.Base, "b2", Archetype.Dragon, Element.Fire);
        var (i1, i2) = AddToHand(state, PlayerId.Player1, def1, def2);
        // Give materials some state to verify non-inheritance
        i1.AccumulatedDamage = 1;
        i2.PowerBuffs = 2;
        i1.IsStunned = true;
        var target = BackRow(PlayerId.Player1);

        _engine.Execute(state, HH(PlayerId.Player1, i1, i2, target));

        var resultCard = state.Board.GetAt(target)!;
        Assert.NotNull(resultCard);
        Assert.Equal(0, resultCard.AccumulatedDamage);
        Assert.Equal(0, resultCard.PowerBuffs);
        Assert.Equal(0, resultCard.PowerDebuffs);
        Assert.False(resultCard.IsStunned);
        Assert.False(resultCard.HasUsedDestroyPrevention);
        Assert.NotEqual(i1.InstanceId, resultCard.InstanceId);
        Assert.NotEqual(i2.InstanceId, resultCard.InstanceId);
    }

    [Fact]
    public void Fuse_HandHand_ResultCanMove_CannotAttack()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1"), Def(CardLevel.Base, "b2"));
        var target = BackRow(PlayerId.Player1);

        _engine.Execute(state, HH(PlayerId.Player1, i1, i2, target));

        var resultCard = state.Board.GetAt(target)!;
        Assert.True(resultCard.CanMove);
        Assert.False(resultCard.CanAttack);
    }

    [Fact]
    public void Fuse_WithBoardMaterial_ResultCannotMoveOrAttack()
    {
        var state   = MakeActiveState();
        var advCard = CardInstance.Create(Def(CardLevel.Advanced, "a1", Archetype.Warrior, Element.Fire), PlayerId.Player1);
        var pos     = Place(state, advCard, 0, 0);
        var basCard = CardInstance.Create(Def(CardLevel.Base, "b1", Archetype.Mage, Element.Fire), PlayerId.Player1);
        state.Player1.Hand.Add(basCard);

        _engine.Execute(state, BH(PlayerId.Player1, advCard, pos, basCard, pos));

        var resultCard = state.Board.GetAt(pos)!;
        Assert.False(resultCard.CanMove);
        Assert.False(resultCard.CanAttack);
    }

    [Fact]
    public void Fuse_ConsumesAction()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1"), Def(CardLevel.Base, "b2"));
        _engine.Execute(state, HH(PlayerId.Player1, i1, i2, BackRow(PlayerId.Player1)));
        Assert.False(state.Player1.SummonOrFuseActionAvailable);
    }

    [Fact]
    public void Fuse_EmitsCardFusedEvent()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1"), Def(CardLevel.Base, "b2"));
        var result = _engine.Execute(state, HH(PlayerId.Player1, i1, i2, BackRow(PlayerId.Player1)));
        Assert.Single(result.Events);
        Assert.IsType<CardFusedEvent>(result.Events[0]);
    }

    [Fact]
    public void Summon_ThenFuse_FuseIsRejected()
    {
        var state = MakeActiveState();
        var summonDef = Def(CardLevel.Base, "s1", Archetype.Warrior, Element.Fire);
        var card1 = CardInstance.Create(summonDef, PlayerId.Player1);
        state.Player1.Hand.Add(card1);
        _engine.Execute(state, new SummonCommand(PlayerId.Player1, card1.InstanceId, BackRow(PlayerId.Player1)));

        var (f1, f2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1"), Def(CardLevel.Base, "b2"));
        var fuseResult = _engine.Execute(state, HH(PlayerId.Player1, f1, f2, BackRow(PlayerId.Player1, 1)));
        // front row would fail positioning, but action is already spent
        Assert.False(fuseResult.IsSuccess);
    }

    [Fact]
    public void Fuse_ThenSummon_SummonIsRejected()
    {
        var state = MakeActiveState();
        var (i1, i2) = AddToHand(state, PlayerId.Player1,
            Def(CardLevel.Base, "b1"), Def(CardLevel.Base, "b2"));
        _engine.Execute(state, HH(PlayerId.Player1, i1, i2, BackRow(PlayerId.Player1)));

        var card = CardInstance.Create(Def(CardLevel.Base, "s1"), PlayerId.Player1);
        state.Player1.Hand.Add(card);
        var summonResult = _engine.Execute(state, new SummonCommand(PlayerId.Player1, card.InstanceId, BackRow(PlayerId.Player1, 1)));
        Assert.False(summonResult.IsSuccess);
    }

    [Fact]
    public void Fuse_InactivePlayer_IsRejected()
    {
        var state = MakeActiveState(PlayerId.Player1);
        var (i1, i2) = AddToHand(state, PlayerId.Player2,
            Def(CardLevel.Base, "b1"), Def(CardLevel.Base, "b2"));
        state.Player2.SummonOrFuseActionAvailable = true;
        var result = _engine.Execute(state, HH(PlayerId.Player2, i1, i2, BackRow(PlayerId.Player2)));
        Assert.False(result.IsSuccess);
    }
}
