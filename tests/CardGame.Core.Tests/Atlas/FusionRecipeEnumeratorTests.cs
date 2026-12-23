using CardGame.Core.Atlas;
using CardGame.Core.Catalog;
using CardGame.Core.Domain;
using CardGame.Core.Services;
using Xunit;

namespace CardGame.Core.Tests.Atlas;

/// <summary>Fusion Atlas recipe enumeration (Etapa 09A, issue #45).</summary>
public class FusionRecipeEnumeratorTests
{
    private static readonly CardCatalog Catalog = CardCatalogLoader.LoadEmbedded();
    private static readonly IReadOnlyList<FusionRecipe> Recipes = FusionRecipeEnumerator.Enumerate(Catalog);

    private static IEnumerable<FusionRecipe> Producing(string resultId) =>
        Recipes.Where(r => r.ResultId == resultId);

    private static string UnorderedKey(FusionRecipe r) =>
        string.Join("|", new[] { r.IngredientAId, r.IngredientBId }.OrderBy(x => x, StringComparer.Ordinal))
        + "->" + r.ResultId;

    // ─── Totals ───────────────────────────────────────────────────────────────

    // Derived from FUSION_RULES per faction:
    //   Base+Base: 4 elements × (6 same-archetype + 15 mixed pairs × 2 options) = 144
    //   Advanced+Base: 24 Advanced × 18 Bases of an equal or adjacent element  = 432
    //   Advanced+Advanced: (24 × 18 ordered − 24 copies) / 2 + 24 copies        = 228
    [Theory]
    [InlineData(Faction.Order)]
    [InlineData(Faction.Destruction)]
    public void Enumerate_CountsPerFactionAndKind_MatchTheRules(Faction faction)
    {
        var mine = Recipes.Where(r => r.Faction == faction).ToList();

        Assert.Equal(144, mine.Count(r => r.Kind == FusionRecipeKind.BaseBase));
        Assert.Equal(432, mine.Count(r => r.Kind == FusionRecipeKind.AdvancedBase));
        Assert.Equal(228, mine.Count(r => r.Kind == FusionRecipeKind.AdvancedAdvanced));
        Assert.Equal(804, mine.Count);
    }

    [Fact]
    public void Enumerate_TotalIsBothFactions()
    {
        Assert.Equal(1608, Recipes.Count);
    }

    // ─── No duplicates ────────────────────────────────────────────────────────

    [Fact]
    public void Enumerate_RecipeIds_AreUnique()
    {
        Assert.Equal(Recipes.Count, Recipes.Select(r => r.Id).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Enumerate_NoRecipeIsTheReverseOfAnother()
    {
        Assert.Equal(Recipes.Count, Recipes.Select(UnorderedKey).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void FusionOrder_NeverChangesTheResult_SoReversalsAreMerged()
    {
        var defs = Catalog.All;
        foreach (var a in defs)
        foreach (var b in defs.Where(d => d.Faction == a.Faction))
            Assert.Equal(
                FusionResolver.ResolveCombination(a, b).ResultOptions.Select(r => r.Id),
                FusionResolver.ResolveCombination(b, a).ResultOptions.Select(r => r.Id));
    }

    [Fact]
    public void Enumerate_IngredientA_ComesFirstInCatalogOrder()
    {
        var index = Catalog.All.Select((d, i) => (d.Id, i)).ToDictionary(x => x.Id, x => x.i);
        Assert.All(Recipes, r => Assert.True(index[r.IngredientAId] <= index[r.IngredientBId], r.Id));
    }

    // ─── Catalog identity and rules ───────────────────────────────────────────

    [Fact]
    public void Enumerate_EveryIdBelongsToTheCatalog()
    {
        Assert.All(Recipes, r =>
        {
            Assert.NotNull(Catalog.GetById(r.IngredientAId));
            Assert.NotNull(Catalog.GetById(r.IngredientBId));
            Assert.NotNull(Catalog.GetById(r.ResultId));
        });
    }

    [Fact]
    public void Enumerate_IngredientsAndResult_ShareTheRecipeFaction()
    {
        Assert.All(Recipes, r =>
        {
            Assert.Equal(r.Faction, Catalog.GetById(r.IngredientAId)!.Faction);
            Assert.Equal(r.Faction, Catalog.GetById(r.IngredientBId)!.Faction);
            Assert.Equal(r.Faction, Catalog.GetById(r.ResultId)!.Faction);
        });
    }

    [Fact]
    public void Enumerate_LegendaryIsNeverAnIngredient()
    {
        Assert.DoesNotContain(Recipes, r => r.IngredientIds.Any(id => Catalog.GetById(id)!.Level == CardLevel.Legendary));
    }

    [Fact]
    public void Enumerate_ResultLevel_MatchesKind()
    {
        Assert.All(Recipes, r =>
        {
            var expected = r.Kind == FusionRecipeKind.BaseBase ? CardLevel.Advanced : CardLevel.Legendary;
            Assert.Equal(expected, Catalog.GetById(r.ResultId)!.Level);
        });
    }

    [Fact]
    public void Enumerate_Kind_MatchesIngredientLevels()
    {
        Assert.All(Recipes, r =>
        {
            var levels = r.IngredientIds.Select(id => Catalog.GetById(id)!.Level).OrderBy(l => l).ToArray();
            var expected = r.Kind switch
            {
                FusionRecipeKind.BaseBase         => new[] { CardLevel.Base, CardLevel.Base },
                FusionRecipeKind.AdvancedBase     => new[] { CardLevel.Base, CardLevel.Advanced },
                _                                 => new[] { CardLevel.Advanced, CardLevel.Advanced },
            };
            Assert.Equal(expected, levels);
        });
    }

    /// <summary>
    /// The resolver's result agrees with the catalog definition of the same Id in every rule
    /// attribute. (Display names differ — KI-021 — so the Atlas always shows the catalog's.)
    /// </summary>
    [Fact]
    public void ResolverResult_MatchesCatalogDefinition_InEveryRuleAttribute()
    {
        foreach (var r in Recipes)
        {
            var a = Catalog.GetById(r.IngredientAId)!;
            var b = Catalog.GetById(r.IngredientBId)!;
            var resolved = FusionResolver.ResolveCombination(a, b).ResultOptions.Single(o => o.Id == r.ResultId);
            var official = Catalog.GetById(r.ResultId)!;

            Assert.Equal(official.Level,      resolved.Level);
            Assert.Equal(official.Faction,    resolved.Faction);
            Assert.Equal(official.Archetypes, resolved.Archetypes);
            Assert.Equal(official.Elements,   resolved.Elements);
            Assert.Equal(official.BasePower,  resolved.BasePower);
            Assert.Equal(official.AbilityId,  resolved.AbilityId);
        }
    }

    [Fact]
    public void Enumerate_NoIncompatibleElements()
    {
        Assert.DoesNotContain(Recipes, r =>
            !FusionResolver.AreElementsCompatible(
                Catalog.GetById(r.IngredientAId)!.Elements[0],
                Catalog.GetById(r.IngredientBId)!.Elements[0]));
        Assert.DoesNotContain(Recipes, r => r.Kind == FusionRecipeKind.BaseBase &&
            Catalog.GetById(r.IngredientAId)!.Elements[0] != Catalog.GetById(r.IngredientBId)!.Elements[0]);
    }

    // ─── Reachability and alternative recipes ─────────────────────────────────

    [Fact]
    public void EveryNonBaseCard_HasARecipe_AndBaseCardsHaveNone()
    {
        var produced = Recipes.Select(r => r.ResultId).ToHashSet(StringComparer.Ordinal);
        foreach (var def in Catalog.All)
            Assert.Equal(def.Level != CardLevel.Base, produced.Contains(def.Id));
    }

    [Fact]
    public void EveryBaseAndAdvancedCard_IsAnIngredient()
    {
        var used = Recipes.SelectMany(r => r.IngredientIds).ToHashSet(StringComparer.Ordinal);
        foreach (var def in Catalog.All.Where(d => d.Level != CardLevel.Legendary))
            Assert.Contains(def.Id, used);
    }

    [Fact]
    public void AdvancedCard_HasSixRecipes_OneSameArchetypeAndFiveChoices()
    {
        var recipes = Producing("adv-Order-Warrior-Fire").ToList();

        Assert.Equal(6, recipes.Count);
        Assert.Single(recipes, r => r.IsSameCard && !r.IsResultChoice);
        Assert.Equal(5, recipes.Count(r => r.IsResultChoice));
    }

    [Fact]
    public void SpecializedSingleElementLegendary_KeepsAllAlternativeRecipes()
    {
        // 18 Advanced+Base (Bases of Fire, Air or Earth) + 1 Advanced+Advanced with two copies.
        var recipes = Producing("leg-Order-Warrior-Fire").ToList();

        Assert.Equal(19, recipes.Count);
        Assert.Equal(18, recipes.Count(r => r.Kind == FusionRecipeKind.AdvancedBase));
        Assert.All(recipes.Where(r => r.Kind == FusionRecipeKind.AdvancedBase),
            r => Assert.Contains("adv-Order-Warrior-Fire", r.IngredientIds));
    }

    [Fact]
    public void HybridDualElementLegendary_HasBothCrossRecipes()
    {
        var recipes = Producing("leg-Destruction-Warrior+Mage-Earth+Fire").Select(UnorderedKey).ToList();

        Assert.Equal(2, recipes.Count);
        Assert.Contains("adv-Destruction-Mage-Fire|adv-Destruction-Warrior-Earth->leg-Destruction-Warrior+Mage-Earth+Fire", recipes);
        Assert.Contains("adv-Destruction-Mage-Earth|adv-Destruction-Warrior-Fire->leg-Destruction-Warrior+Mage-Earth+Fire", recipes);
    }

    // ─── Same card twice and result choice (decision D1) ──────────────────────

    [Fact]
    public void TwoCopiesOfABase_ProduceTheAdvanced_WithoutChoice()
    {
        var recipe = Assert.Single(Recipes, r =>
            r.IngredientAId == "base-Order-Fairy-Water" && r.IngredientBId == "base-Order-Fairy-Water");

        Assert.True(recipe.IsSameCard);
        Assert.False(recipe.IsResultChoice);
        Assert.Equal("adv-Order-Fairy-Water", recipe.ResultId);
        Assert.Equal(FusionRecipeKind.BaseBase, recipe.Kind);
    }

    [Fact]
    public void TwoCopiesOfAnAdvanced_ProduceTheSpecializedLegendary()
    {
        var recipe = Assert.Single(Recipes, r =>
            r.IngredientAId == "adv-Destruction-Demon-Air" && r.IngredientBId == "adv-Destruction-Demon-Air");

        Assert.Equal("leg-Destruction-Demon-Air", recipe.ResultId);
        Assert.Equal(FusionRecipeKind.AdvancedAdvanced, recipe.Kind);
    }

    [Fact]
    public void MixedBaseBase_BecomesTwoChoiceRecipes_OnePerResult()
    {
        var recipes = Recipes.Where(r =>
            r.IngredientAId == "base-Order-Warrior-Fire" && r.IngredientBId == "base-Order-Mage-Fire").ToList();

        Assert.Equal(2, recipes.Count);
        Assert.All(recipes, r => Assert.True(r.IsResultChoice));
        Assert.Equal(
            new[] { "adv-Order-Warrior-Fire", "adv-Order-Mage-Fire" },
            recipes.Select(r => r.ResultId));
    }

    [Fact]
    public void OnlyMixedBaseBase_IsAChoice()
    {
        Assert.All(Recipes.Where(r => r.IsResultChoice), r =>
        {
            Assert.Equal(FusionRecipeKind.BaseBase, r.Kind);
            Assert.NotEqual(Catalog.GetById(r.IngredientAId)!.Archetypes[0], Catalog.GetById(r.IngredientBId)!.Archetypes[0]);
        });
        Assert.Equal(2 * 4 * 15 * 2, Recipes.Count(r => r.IsResultChoice));
    }

    // ─── Determinism, purity, failure ─────────────────────────────────────────

    [Fact]
    public void Enumerate_IsDeterministic()
    {
        var again = FusionRecipeEnumerator.Enumerate(CardCatalogLoader.LoadEmbedded());
        Assert.Equal(Recipes, again);
    }

    [Fact]
    public void Enumerate_DoesNotChangeTheCatalog()
    {
        var catalog = CardCatalogLoader.LoadEmbedded();
        var before  = catalog.All.ToList();

        FusionRecipeEnumerator.Enumerate(catalog);

        Assert.Equal(before.Count, catalog.Count);
        for (var i = 0; i < before.Count; i++)
            Assert.Same(before[i], catalog.All[i]);
    }

    [Fact]
    public void Enumerate_Throws_WhenAResultIsMissingFromTheCatalog()
    {
        var onlyBases = new CardCatalog(Catalog.GetByLevel(CardLevel.Base));

        var ex = Assert.Throws<InvalidOperationException>(() => FusionRecipeEnumerator.Enumerate(onlyBases));
        Assert.Contains("not in the catalog", ex.Message);
    }

    [Fact]
    public void Enumerate_EmptyWhenNoPairFuses()
    {
        var legendaries = new CardCatalog(Catalog.GetByLevel(CardLevel.Legendary));
        Assert.Empty(FusionRecipeEnumerator.Enumerate(legendaries));
    }
}
