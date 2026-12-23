using CardGame.Core.Atlas;
using CardGame.Core.Catalog;
using CardGame.Core.Domain;
using Xunit;

namespace CardGame.Core.Tests.Atlas;

/// <summary>Fusion Atlas graph model (Etapa 09B, issue #46).</summary>
public class FusionAtlasGraphTests
{
    private static readonly CardCatalog Catalog = CardCatalogLoader.LoadEmbedded();
    private static readonly FusionAtlasGraph Graph = FusionAtlasGraph.Build(Catalog);

    [Fact]
    public void Build_HasOneCardNodePerCatalogDefinition()
    {
        Assert.Equal(432, Graph.Cards.Count);
        Assert.Equal(Catalog.All.Select(d => d.Id), Graph.Cards.Select(c => c.Id));
        Assert.Equal(Graph.Cards.Count, Graph.Cards.Select(c => c.Id).Distinct().Count());
    }

    [Fact]
    public void Build_HasOneRecipeNodePerRecipe()
    {
        Assert.Equal(1608, Graph.Recipes.Count);
        Assert.Equal(Graph.Recipes.Count, Graph.Recipes.Select(r => r.Id).Distinct().Count());
    }

    [Fact]
    public void CardNode_ExposesTheCatalogDefinition()
    {
        var node = Graph.GetCard("leg-Order-Mage+Dragon-Water+Air")!;
        var def  = Catalog.GetById("leg-Order-Mage+Dragon-Water+Air")!;

        Assert.Same(def, node.Definition);
        Assert.Equal(def.Name, node.Name);
        Assert.Equal(def.BasePower, node.Power);
        Assert.Equal(def.AbilityId, node.AbilityId);
        Assert.Equal(new[] { Archetype.Mage, Archetype.Dragon }, node.Archetypes);
        Assert.Equal(new[] { Element.Water, Element.Air }, node.Elements);
        Assert.True(node.IsHybrid);
    }

    [Fact]
    public void Edges_EveryEndpointExists_NoOrphans()
    {
        Assert.All(Graph.Edges, e =>
        {
            if (e.Kind == AtlasEdgeKind.Ingredient)
            {
                Assert.NotNull(Graph.GetCard(e.FromId));
                Assert.NotNull(Graph.GetRecipe(e.ToId));
            }
            else
            {
                Assert.NotNull(Graph.GetRecipe(e.FromId));
                Assert.NotNull(Graph.GetCard(e.ToId));
            }
        });
    }

    [Fact]
    public void Edges_EachRecipe_HasTwoIngredientsAndOneResult()
    {
        var byRecipe = Graph.Edges.ToLookup(e => e.Kind == AtlasEdgeKind.Ingredient ? e.ToId : e.FromId);
        foreach (var r in Graph.Recipes)
        {
            var edges = byRecipe[r.Id].ToList();
            Assert.Equal(2, edges.Where(e => e.Kind == AtlasEdgeKind.Ingredient).Sum(e => e.Count));
            var result = Assert.Single(edges, e => e.Kind == AtlasEdgeKind.Result);
            Assert.Equal(r.ResultId, result.ToId);
        }
    }

    [Fact]
    public void Edges_TwoCopies_AreOneEdgeWithCountTwo()
    {
        var recipe = Graph.Recipes.First(r => r.IsSameCard);
        var edge = Assert.Single(Graph.Edges, e => e.ToId == recipe.Id);
        Assert.Equal(2, edge.Count);
        Assert.Equal(recipe.IngredientAId, edge.FromId);
    }

    [Fact]
    public void Edges_NeverCrossFactions()
    {
        Assert.All(Graph.Edges, e =>
        {
            var card   = Graph.GetCard(e.Kind == AtlasEdgeKind.Ingredient ? e.FromId : e.ToId)!;
            var recipe = Graph.GetRecipe(e.Kind == AtlasEdgeKind.Ingredient ? e.ToId : e.FromId)!;
            Assert.Equal(card.Faction, recipe.Faction);
        });
    }

    [Fact]
    public void RecipesProducing_AndUsing_MatchTheRecipeList()
    {
        foreach (var card in Graph.Cards)
        {
            Assert.Equal(
                Graph.Recipes.Where(r => r.ResultId == card.Id).Select(r => r.Id),
                Graph.RecipesProducing(card.Id).Select(r => r.Id));
            Assert.Equal(
                Graph.Recipes.Where(r => r.IngredientAId == card.Id || r.IngredientBId == card.Id).Select(r => r.Id),
                Graph.RecipesUsing(card.Id).Select(r => r.Id));
        }
    }

    [Fact]
    public void Queries_ForUnknownIds_AreEmpty()
    {
        Assert.Null(Graph.GetCard("nope"));
        Assert.Null(Graph.GetRecipe("nope"));
        Assert.Empty(Graph.RecipesProducing("nope"));
        Assert.Empty(Graph.RecipesUsing("nope"));
    }

    [Fact]
    public void CardLinks_SumToTheIngredientRecipePairs()
    {
        Assert.Equal(
            Graph.Recipes.Sum(r => r.IsSameCard ? 1 : 2),
            Graph.CardLinks.Sum(l => l.RecipeCount));
        Assert.Equal(Graph.CardLinks.Count, Graph.CardLinks.Select(l => (l.IngredientId, l.ResultId)).Distinct().Count());
        Assert.All(Graph.CardLinks, l =>
            Assert.Equal(Graph.GetCard(l.IngredientId)!.Faction, Graph.GetCard(l.ResultId)!.Faction));
    }

    [Fact]
    public void CardsOf_AndRecipesOf_SplitByFaction()
    {
        foreach (var faction in Enum.GetValues<Faction>())
        {
            Assert.Equal(216, Graph.CardsOf(faction).Count());
            Assert.Equal(804, Graph.RecipesOf(faction).Count());
        }
    }

    [Fact]
    public void Build_Throws_WhenARecipeReferencesAMissingCard()
    {
        var recipe = FusionRecipeEnumerator.Enumerate(Catalog)[0];
        var partial = new CardCatalog(Catalog.All.Where(d => d.Id != recipe.ResultId).ToList());

        Assert.Throws<InvalidOperationException>(() => FusionAtlasGraph.Build(partial, [recipe]));
    }

    [Fact]
    public void Cache_ReusesTheSameGraphLayoutAndIndex()
    {
        Assert.Same(FusionAtlas.Graph, FusionAtlas.Graph);
        Assert.Same(FusionAtlas.LayoutFor(Faction.Order), FusionAtlas.LayoutFor(Faction.Order));
        Assert.Same(FusionAtlas.IndexFor(Faction.Destruction), FusionAtlas.IndexFor(Faction.Destruction));
        Assert.Equal(Faction.Destruction, FusionAtlas.LayoutFor(Faction.Destruction).Faction);
    }
}
