using CardGame.Core.Atlas;
using CardGame.Core.Catalog;
using CardGame.Core.Domain;
using Xunit;

namespace CardGame.Core.Tests.Atlas;

/// <summary>Filters, search, highlight and spatial index of the Fusion Atlas (Etapa 09B, issue #46).</summary>
public class AtlasQueryTests
{
    private static readonly FusionAtlasGraph Graph = FusionAtlasGraph.Build(CardCatalogLoader.LoadEmbedded());

    private static void AssertNoOrphans(AtlasView view)
    {
        Assert.All(view.Recipes, r =>
        {
            Assert.Contains(r.IngredientAId, view.CardIds);
            Assert.Contains(r.IngredientBId, view.CardIds);
            Assert.Contains(r.ResultId, view.CardIds);
        });
        Assert.All(view.Links, l =>
        {
            Assert.Contains(l.IngredientId, view.CardIds);
            Assert.Contains(l.ResultId, view.CardIds);
        });
    }

    // ─── View and filters ─────────────────────────────────────────────────────

    [Theory]
    [InlineData(Faction.Order)]
    [InlineData(Faction.Destruction)]
    public void View_WithoutFilter_ShowsTheWholeFaction(Faction faction)
    {
        var view = AtlasQuery.View(Graph, faction, AtlasFilter.None);

        Assert.Equal(216, view.Cards.Count);
        Assert.Equal(804, view.Recipes.Count);
        Assert.All(view.Cards, c => Assert.Equal(faction, c.Faction));
        Assert.All(view.Recipes, r => Assert.Equal(faction, r.Faction));
        Assert.Equal(Graph.CardLinks.Count(l => Graph.GetCard(l.ResultId)!.Faction == faction), view.Links.Count);
        AssertNoOrphans(view);
    }

    [Fact]
    public void SwitchingFaction_ShowsOnlyTheOtherFaction()
    {
        var order = AtlasQuery.View(Graph, Faction.Order, AtlasFilter.None);
        var destruction = AtlasQuery.View(Graph, Faction.Destruction, AtlasFilter.None);

        Assert.Empty(order.CardIds.Intersect(destruction.CardIds));
        Assert.Empty(order.RecipeIds.Intersect(destruction.RecipeIds));
    }

    [Fact]
    public void ArchetypeFilter_KeepsCardsWithThatArchetype_AndNoOrphans()
    {
        var view = AtlasQuery.View(Graph, Faction.Order,
            new AtlasFilter { Archetypes = new HashSet<Archetype> { Archetype.Warrior } });

        Assert.All(view.Cards, c => Assert.Contains(Archetype.Warrior, c.Archetypes));
        Assert.Contains(view.Cards, c => c.IsHybrid);
        Assert.NotEmpty(view.Recipes);
        AssertNoOrphans(view);
    }

    [Fact]
    public void ElementFilter_KeepsCardsWithThatElement()
    {
        var view = AtlasQuery.View(Graph, Faction.Order,
            new AtlasFilter { Elements = new HashSet<Element> { Element.Fire } });

        Assert.All(view.Cards, c => Assert.Contains(Element.Fire, c.Elements));
        AssertNoOrphans(view);
    }

    [Fact]
    public void LevelFilter_BaseOnly_HasNoRecipes()
    {
        var view = AtlasQuery.View(Graph, Faction.Order,
            new AtlasFilter { Levels = new HashSet<CardLevel> { CardLevel.Base } });

        Assert.Equal(24, view.Cards.Count);
        Assert.Empty(view.Recipes);
        Assert.Empty(view.Links);
    }

    [Fact]
    public void RecipeKindFilter_KeepsOnlyThatKind_AndAllCards()
    {
        var view = AtlasQuery.View(Graph, Faction.Order,
            new AtlasFilter { RecipeKinds = new HashSet<FusionRecipeKind> { FusionRecipeKind.AdvancedBase } });

        Assert.Equal(216, view.Cards.Count);
        Assert.Equal(432, view.Recipes.Count);
        Assert.All(view.Recipes, r => Assert.Equal(FusionRecipeKind.AdvancedBase, r.Kind));
    }

    [Fact]
    public void LegendaryKindFilter_Specialized_HidesHybridsOnly()
    {
        var view = AtlasQuery.View(Graph, Faction.Order, new AtlasFilter { LegendaryKind = LegendaryKindFilter.Specialized });

        Assert.DoesNotContain(view.Cards, c => c.IsHybrid);
        Assert.Equal(24 + 24 + 48, view.Cards.Count);
        AssertNoOrphans(view);
    }

    [Fact]
    public void LegendaryKindFilter_Hybrid_HidesSpecializedOnly()
    {
        var view = AtlasQuery.View(Graph, Faction.Order, new AtlasFilter { LegendaryKind = LegendaryKindFilter.Hybrid });

        Assert.DoesNotContain(view.Cards, c => c.IsSpecialized);
        Assert.Equal(24 + 24 + 120, view.Cards.Count);
        Assert.All(view.Recipes, r => Assert.NotEqual(CardLevel.Base, Graph.GetCard(r.ResultId)!.Level));
    }

    [Fact]
    public void Filters_Combine_AndNeverChangeTheGraph()
    {
        var before = (Graph.Cards.Count, Graph.Recipes.Count, Graph.Edges.Count);

        var view = AtlasQuery.View(Graph, Faction.Destruction, new AtlasFilter
        {
            Archetypes = new HashSet<Archetype> { Archetype.Dragon },
            Elements   = new HashSet<Element> { Element.Water },
            Levels     = new HashSet<CardLevel> { CardLevel.Base, CardLevel.Advanced },
        });

        Assert.Equal(new[] { "base-Destruction-Dragon-Water", "adv-Destruction-Dragon-Water" }, view.Cards.Select(c => c.Id));
        var recipe = Assert.Single(view.Recipes);
        Assert.True(recipe.IsSameCard);
        Assert.Equal(before, (Graph.Cards.Count, Graph.Recipes.Count, Graph.Edges.Count));
    }

    [Fact]
    public void EmptySets_MeanAll()
    {
        var view = AtlasQuery.View(Graph, Faction.Order, new AtlasFilter
        {
            Archetypes = new HashSet<Archetype>(), Elements = new HashSet<Element>(),
            Levels = new HashSet<CardLevel>(), RecipeKinds = new HashSet<FusionRecipeKind>(),
        });
        Assert.Equal(804, view.Recipes.Count);
    }

    // ─── Search ───────────────────────────────────────────────────────────────

    [Fact]
    public void Search_MatchesEveryWord_InTheFaction()
    {
        var found = AtlasQuery.Search(Graph, Faction.Order, "warrior FIRE legendary");

        Assert.NotEmpty(found);
        Assert.All(found, c =>
        {
            Assert.Equal(Faction.Order, c.Faction);
            Assert.Contains(Archetype.Warrior, c.Archetypes);
            Assert.Contains(Element.Fire, c.Elements);
            Assert.Equal(CardLevel.Legendary, c.Level);
        });
        Assert.Contains(found, c => c.Id == "leg-Order-Warrior-Fire");
    }

    [Fact]
    public void Search_UsesExtraTerms_IgnoringAccents()
    {
        static IEnumerable<string> Portuguese(CardNode c)
        {
            if (c.Archetypes.Contains(Archetype.Fairy)) yield return "Fada";
            if (c.Level == CardLevel.Legendary) yield return "Lendária";
            if (c.Elements.Contains(Element.Water)) yield return "Água";
        }

        var found = AtlasQuery.Search(Graph, Faction.Destruction, "lendaria agua fada", Portuguese);

        Assert.NotEmpty(found);
        Assert.Contains(found, c => c.Id == "leg-Destruction-Fairy-Water");
        Assert.All(found, c => Assert.Equal(Faction.Destruction, c.Faction));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Search_EmptyText_FindsNothing(string? text)
    {
        Assert.Empty(AtlasQuery.Search(Graph, Faction.Order, text));
    }

    [Fact]
    public void Search_ByExactId_FindsTheCard()
    {
        var found = AtlasQuery.Search(Graph, Faction.Order, "adv-Order-Mage-Air");
        Assert.Equal("adv-Order-Mage-Air", Assert.Single(found).Id);
    }

    // ─── Highlight ────────────────────────────────────────────────────────────

    [Fact]
    public void HighlightCard_IncludesProducingAndUsingRecipes_AndTheirCards()
    {
        const string id = "adv-Order-Warrior-Fire";
        var h = AtlasQuery.HighlightCard(Graph, id)!;

        Assert.Equal(id, h.SelectedId);
        foreach (var r in Graph.RecipesProducing(id).Concat(Graph.RecipesUsing(id)))
        {
            Assert.Contains(r.Id, h.RecipeIds);
            Assert.Contains(r.IngredientAId, h.CardIds);
            Assert.Contains(r.IngredientBId, h.CardIds);
            Assert.Contains(r.ResultId, h.CardIds);
        }
        Assert.Equal(Graph.RecipesProducing(id).Count + Graph.RecipesUsing(id).Count, h.RecipeIds.Count);
        Assert.DoesNotContain("base-Order-Mage-Water", h.CardIds);
    }

    [Fact]
    public void HighlightCard_ForABase_HasOnlyRecipesUsingIt()
    {
        var h = AtlasQuery.HighlightCard(Graph, "base-Order-Zombie-Earth")!;
        Assert.Equal(Graph.RecipesUsing("base-Order-Zombie-Earth").Count, h.RecipeIds.Count);
    }

    [Fact]
    public void HighlightRecipe_IsTheRecipeItsIngredientsAndItsResult()
    {
        var r = Graph.RecipesProducing("leg-Order-Fairy+Demon-Earth+Fire")[0];
        var h = AtlasQuery.HighlightRecipe(Graph, r.Id)!;

        Assert.Equal(new HashSet<string> { r.IngredientAId, r.IngredientBId, r.ResultId }, h.CardIds);
        Assert.Equal(new HashSet<string> { r.Id }, h.RecipeIds);
    }

    [Fact]
    public void Highlight_UnknownId_IsNull()
    {
        Assert.Null(AtlasQuery.HighlightCard(Graph, "nope"));
        Assert.Null(AtlasQuery.HighlightRecipe(Graph, "nope"));
    }

    [Fact]
    public void BelongsTo_DropsSelectionsOfTheOtherFaction()
    {
        var recipe = Graph.RecipesOf(Faction.Order).First();
        Assert.True(AtlasQuery.BelongsTo(Graph, "base-Order-Mage-Fire", Faction.Order));
        Assert.False(AtlasQuery.BelongsTo(Graph, "base-Order-Mage-Fire", Faction.Destruction));
        Assert.True(AtlasQuery.BelongsTo(Graph, recipe.Id, Faction.Order));
        Assert.False(AtlasQuery.BelongsTo(Graph, recipe.Id, Faction.Destruction));
        Assert.False(AtlasQuery.BelongsTo(Graph, "nope", Faction.Order));
    }

    // ─── Spatial index ────────────────────────────────────────────────────────

    [Fact]
    public void SpatialIndex_Query_MatchesBruteForce()
    {
        var layout = FusionAtlasLayout.Compute(Graph, Faction.Order);
        var index  = new AtlasSpatialIndex(layout, 200f);

        var rects = new[]
        {
            layout.Bounds,
            new AtlasRect(-300, -300, 600, 600),
            new AtlasRect(500, -1800, 900, 700),
            new AtlasRect(-5000, -5000, 10, 10),
        };
        foreach (var rect in rects)
        {
            var expected = layout.NodeIds.Where(id => rect.IntersectsCircle(layout.PositionOf(id), layout.RadiusOf(id))).ToList();
            Assert.Equal(expected, index.Query(rect));
        }
        Assert.Equal(layout.NodeIds, index.Query(layout.Bounds));
    }

    [Fact]
    public void SpatialIndex_HitTest_FindsTheNodeUnderThePoint()
    {
        var layout = FusionAtlas.LayoutFor(Faction.Order);
        var index  = FusionAtlas.IndexFor(Faction.Order);
        var recipe = Graph.RecipesOf(Faction.Order).First();

        Assert.Equal("leg-Order-Warrior-Fire", index.HitTest(layout.PositionOf("leg-Order-Warrior-Fire")));
        Assert.Equal(recipe.Id, index.HitTest(layout.PositionOf(recipe.Id)));
        Assert.Null(index.HitTest(new AtlasPoint(1e6f, 1e6f), 10));
    }

    [Fact]
    public void SpatialIndex_HitTest_SkipsExcludedNodes()
    {
        var layout = FusionAtlas.LayoutFor(Faction.Order);
        var index  = FusionAtlas.IndexFor(Faction.Order);
        var p = layout.PositionOf("base-Order-Demon-Air");

        Assert.Null(index.HitTest(p, 0, id => id != "base-Order-Demon-Air"));
    }
}
