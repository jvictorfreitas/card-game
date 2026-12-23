using CardGame.Core.Atlas;
using CardGame.Core.Catalog;
using CardGame.Core.Domain;
using Xunit;

namespace CardGame.Core.Tests.Atlas;

/// <summary>Radial layout of the Fusion Atlas (Etapa 09B, issue #46).</summary>
public class FusionAtlasLayoutTests
{
    private static readonly FusionAtlasGraph Graph = FusionAtlasGraph.Build(CardCatalogLoader.LoadEmbedded());
    private static readonly AtlasLayout Order = FusionAtlasLayout.Compute(Graph, Faction.Order);
    private static readonly AtlasLayout Destruction = FusionAtlasLayout.Compute(Graph, Faction.Destruction);

    public static TheoryData<Faction> Factions => new() { Faction.Order, Faction.Destruction };

    private static AtlasLayout LayoutOf(Faction f) => f == Faction.Order ? Order : Destruction;

    private static double AngleOf(AtlasPoint p) => Normalize(Math.Atan2(p.Y, p.X));

    private static double Normalize(double a)
    {
        a %= 2 * Math.PI;
        return a < 0 ? a + 2 * Math.PI : a;
    }

    /// <summary>Smallest angle between two directions, in radians.</summary>
    private static double AngleBetween(double a, double b)
    {
        var d = Math.Abs(Normalize(a) - Normalize(b));
        return Math.Min(d, 2 * Math.PI - d);
    }

    private static void AssertNoOverlap(AtlasLayout layout)
    {
        var ids = layout.NodeIds;
        for (var i = 0; i < ids.Count; i++)
        for (var j = i + 1; j < ids.Count; j++)
        {
            var distance = layout.PositionOf(ids[i]).DistanceTo(layout.PositionOf(ids[j]));
            var needed   = layout.RadiusOf(ids[i]) + layout.RadiusOf(ids[j]);
            Assert.True(distance >= needed, $"{ids[i]} and {ids[j]} overlap: {distance:F1} < {needed:F1}");
        }
    }

    // ─── Completeness and separation ──────────────────────────────────────────

    [Theory]
    [MemberData(nameof(Factions))]
    public void Layout_PlacesEveryCardAndRecipeOfTheFaction_AndNothingElse(Faction faction)
    {
        var layout = LayoutOf(faction);
        var expected = Graph.CardsOf(faction).Select(c => c.Id)
            .Concat(Graph.RecipesOf(faction).Select(r => r.Id))
            .ToHashSet();

        Assert.Equal(216 + 804, layout.NodeIds.Count);
        Assert.True(expected.SetEquals(layout.NodeIds));
        Assert.Equal(layout.NodeIds.Count, layout.NodeIds.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(Factions))]
    public void Layout_NoNodesOverlap(Faction faction) => AssertNoOverlap(LayoutOf(faction));

    [Fact]
    public void Layout_NoNodesOverlap_WithOtherSizes()
    {
        var settings = new AtlasLayoutSettings { CardRadius = 70, RecipeRadius = 16, RecipeSpacing = 40, MinHaloRadius = 100, ItemGap = 8, RingGap = 10 };
        AssertNoOverlap(FusionAtlasLayout.Compute(Graph, Faction.Order, settings));
    }

    // ─── Determinism ──────────────────────────────────────────────────────────

    [Fact]
    public void Layout_IsDeterministic()
    {
        var again = FusionAtlasLayout.Compute(FusionAtlasGraph.Build(CardCatalogLoader.LoadEmbedded()), Faction.Order);

        Assert.Equal(Order.NodeIds, again.NodeIds);
        foreach (var id in Order.NodeIds)
            Assert.Equal(Order.PositionOf(id), again.PositionOf(id));
    }

    [Fact]
    public void Layout_SameShapeForBothFactions()
    {
        foreach (var card in Graph.CardsOf(Faction.Order))
        {
            var twin = card.Id.Replace("-Order-", "-Destruction-");
            Assert.Equal(Order.PositionOf(card.Id), Destruction.PositionOf(twin));
        }
    }

    // ─── Rings and sectors ────────────────────────────────────────────────────

    [Fact]
    public void Rings_GoFromHybridsInsideToBaseOutside()
    {
        var r = Order.RingRadii;
        Assert.True(r[AtlasRing.HybridFar] < r[AtlasRing.HybridMiddle]);
        Assert.True(r[AtlasRing.HybridMiddle] < r[AtlasRing.HybridNear]);
        Assert.True(r[AtlasRing.HybridNear] < r[AtlasRing.SpecializedLegendary]);
        Assert.True(r[AtlasRing.SpecializedLegendary] < r[AtlasRing.Advanced]);
        Assert.True(r[AtlasRing.Advanced] < r[AtlasRing.Base]);
    }

    [Fact]
    public void Cards_SitOnTheRingOfTheirLevel()
    {
        var origin = new AtlasPoint(0, 0);
        foreach (var card in Graph.CardsOf(Faction.Order))
        {
            var ring = card.Level switch
            {
                CardLevel.Base     => AtlasRing.Base,
                CardLevel.Advanced => AtlasRing.Advanced,
                _ when card.IsSpecialized => AtlasRing.SpecializedLegendary,
                _ => (Math.Min(Math.Abs((int)card.Archetypes[1] - (int)card.Archetypes[0]),
                               6 - Math.Abs((int)card.Archetypes[1] - (int)card.Archetypes[0]))) switch
                {
                    1 => AtlasRing.HybridNear,
                    2 => AtlasRing.HybridMiddle,
                    _ => AtlasRing.HybridFar,
                },
            };
            Assert.Equal(Order.RingRadii[ring], Order.PositionOf(card.Id).DistanceTo(origin), 1.0);
        }
    }

    [Fact]
    public void SingleArchetypeCards_SitInsideTheirSector()
    {
        foreach (var card in Graph.CardsOf(Faction.Order).Where(c => c.Archetypes.Count == 1))
        {
            var angle = AngleOf(Order.PositionOf(card.Id));
            Assert.True(AngleBetween(angle, Order.SectorAngles[card.Archetypes[0]]) < Math.PI / 6,
                $"{card.Id} is outside the {card.Archetypes[0]} sector");
        }
    }

    [Fact]
    public void Sectors_FollowArchetypeOrder_WarriorAtTheTop()
    {
        Assert.Equal(3 * Math.PI / 2, Order.SectorAngles[Archetype.Warrior], 6);
        Assert.Equal(Normalize(3 * Math.PI / 2 + Math.PI / 3), Order.SectorAngles[Archetype.Mage], 6);
    }

    [Fact]
    public void NeighbourHybrids_SitAtTheSharedSectorBoundary()
    {
        foreach (var card in Graph.CardsOf(Faction.Order).Where(c => c.IsHybrid))
        {
            var (a, b) = ((int)card.Archetypes[0], (int)card.Archetypes[1]);
            if (b - a != 1 && b - a != 5) continue;

            var boundary = Normalize(Order.SectorAngles[(Archetype)a] + (b - a == 1 ? 1 : -1) * Math.PI / 6);
            Assert.True(AngleBetween(AngleOf(Order.PositionOf(card.Id)), boundary) < Math.PI / 6, card.Id);
        }
    }

    [Fact]
    public void AllHybridsOfAPair_AreContiguousOnTheirRing()
    {
        var origin = new AtlasPoint(0, 0);
        var byRing = Graph.CardsOf(Faction.Order).Where(c => c.IsHybrid)
            .GroupBy(c => MathF.Round(Order.PositionOf(c.Id).DistanceTo(origin)));

        foreach (var ring in byRing)
        {
            // Around the circle, the pair changes only once per pair: 8 in a row, never interleaved.
            var pairs = ring.OrderBy(c => AngleOf(Order.PositionOf(c.Id)))
                .Select(c => (c.Archetypes[0], c.Archetypes[1])).ToList();
            var changes = pairs.Where((p, i) => p != pairs[(i + 1) % pairs.Count]).Count();

            Assert.Equal(pairs.Distinct().Count(), changes);
            Assert.All(pairs.GroupBy(p => p), g => Assert.Equal(8, g.Count()));
        }
    }

    [Fact]
    public void Groups_LeaveAGapBetweenSectors()
    {
        // The last Advanced of a sector and the first of the next are farther apart than two
        // neighbours inside the sector.
        var inside  = Order.PositionOf("adv-Order-Warrior-Water").DistanceTo(Order.PositionOf("adv-Order-Warrior-Earth"));
        var between = Order.PositionOf("adv-Order-Warrior-Air").DistanceTo(Order.PositionOf("adv-Order-Mage-Water"));
        Assert.True(between > inside, $"{between:F0} <= {inside:F0}");
    }

    [Fact]
    public void Base_SitsStraightOutsideItsAdvanced()
    {
        foreach (var b in Graph.CardsOf(Faction.Order).Where(c => c.Level == CardLevel.Base))
        {
            var adv = b.Id.Replace("base-", "adv-");
            Assert.Equal(AngleOf(Order.PositionOf(adv)), AngleOf(Order.PositionOf(b.Id)), 4);
        }
    }

    [Fact]
    public void Elements_FollowTheCycle_InsideEachSector()
    {
        // Clockwise (growing angle on screen): Water, Earth, Fire, Air.
        foreach (var arch in Enum.GetValues<Archetype>())
        {
            var center = Order.SectorAngles[arch];
            var offsets = Enum.GetValues<Element>()
                .Select(e => Normalize(AngleOf(Order.PositionOf($"adv-Order-{arch}-{e}")) - center + Math.PI))
                .ToList();
            Assert.Equal(offsets.OrderBy(x => x), offsets);
        }
    }

    // ─── Recipes ──────────────────────────────────────────────────────────────

    [Fact]
    public void Recipes_SitAroundTheirResult_CloserToItThanToAnyOtherCard()
    {
        var cards = Graph.CardsOf(Faction.Order).Select(c => c.Id).ToList();
        foreach (var r in Graph.RecipesOf(Faction.Order))
        {
            var p = Order.PositionOf(r.Id);
            var own = p.DistanceTo(Order.PositionOf(r.ResultId));
            Assert.All(cards.Where(c => c != r.ResultId), c =>
                Assert.True(own < p.DistanceTo(Order.PositionOf(c)), $"{r.Id} is closer to {c}"));
        }
    }

    [Fact]
    public void SingleRecipe_PointsTowardsItsIngredients()
    {
        var r = Graph.RecipesProducing("leg-Order-Warrior+Mage-Fire").Single();
        var result = Order.PositionOf(r.ResultId);
        var a = Order.PositionOf(r.IngredientAId);
        var b = Order.PositionOf(r.IngredientBId);
        var mid = new AtlasPoint((a.X + b.X) / 2, (a.Y + b.Y) / 2);

        Assert.True(AngleBetween(AngleOf(Order.PositionOf(r.Id) - result), AngleOf(mid - result)) < 1e-3);
    }

    [Fact]
    public void Bounds_ContainEveryNode()
    {
        foreach (var id in Order.NodeIds)
        {
            var p = Order.PositionOf(id);
            Assert.InRange(p.X, Order.Bounds.X, Order.Bounds.Right);
            Assert.InRange(p.Y, Order.Bounds.Y, Order.Bounds.Bottom);
        }
    }
}
