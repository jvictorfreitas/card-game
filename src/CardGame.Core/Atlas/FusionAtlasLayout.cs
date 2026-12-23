using CardGame.Core.Domain;

namespace CardGame.Core.Atlas;

/// <summary>Sizes of the radial layout, in world units. The defaults fit the 09C views.</summary>
public sealed record AtlasLayoutSettings
{
    /// <summary>Collision radius of a card node.</summary>
    public float CardRadius { get; init; } = 40f;

    /// <summary>Collision radius of a recipe node.</summary>
    public float RecipeRadius { get; init; } = 10f;

    /// <summary>Arc length between neighbouring recipes around their result.</summary>
    public float RecipeSpacing { get; init; } = 26f;

    /// <summary>Smallest distance from a card to the recipes around it.</summary>
    public float MinHaloRadius { get; init; } = 62f;

    /// <summary>Free space between neighbouring clusters on a ring.</summary>
    public float ItemGap { get; init; } = 24f;

    /// <summary>
    /// Most of its share of the ring a group may fill (0–1], so neighbouring groups — sectors and
    /// hybrid pairs — stay apart.
    /// </summary>
    public float GroupFill { get; init; } = 0.75f;

    /// <summary>Free space between rings.</summary>
    public float RingGap { get; init; } = 48f;

    /// <summary>Angle of the first sector (Warrior), in degrees; -90 = top of the screen.</summary>
    public double StartAngleDegrees { get; init; } = -90;

    public static AtlasLayoutSettings Default { get; } = new();
}

/// <summary>Rings of the radial layout, from the centre outwards.</summary>
public enum AtlasRing
{
    /// <summary>Hybrid Legendaries of opposite archetypes (sectors 3 apart).</summary>
    HybridFar,
    /// <summary>Hybrid Legendaries of archetypes 2 sectors apart.</summary>
    HybridMiddle,
    /// <summary>Hybrid Legendaries of neighbouring archetypes, at the sector boundary.</summary>
    HybridNear,
    SpecializedLegendary,
    Advanced,
    Base,
}

/// <summary>Positions of one faction's cards and recipes (Etapa 09B). Immutable.</summary>
public sealed class AtlasLayout
{
    private readonly Dictionary<string, AtlasPoint> _positions;
    private readonly Dictionary<string, float> _radii;

    internal AtlasLayout(
        Faction faction,
        IReadOnlyList<string> nodeIds,
        Dictionary<string, AtlasPoint> positions,
        Dictionary<string, float> radii,
        IReadOnlyDictionary<AtlasRing, float> ringRadii,
        IReadOnlyDictionary<Archetype, double> sectorAngles)
    {
        Faction      = faction;
        NodeIds      = nodeIds;
        _positions   = positions;
        _radii       = radii;
        RingRadii    = ringRadii;
        SectorAngles = sectorAngles;

        var minX = float.MaxValue; var minY = float.MaxValue;
        var maxX = float.MinValue; var maxY = float.MinValue;
        foreach (var id in nodeIds)
        {
            var p = positions[id]; var r = radii[id];
            minX = MathF.Min(minX, p.X - r); minY = MathF.Min(minY, p.Y - r);
            maxX = MathF.Max(maxX, p.X + r); maxY = MathF.Max(maxY, p.Y + r);
        }
        Bounds = nodeIds.Count == 0 ? default : AtlasRect.FromCorners(minX, minY, maxX, maxY);
    }

    public Faction Faction { get; }

    /// <summary>Every laid-out node (cards, then recipes), in a stable order.</summary>
    public IReadOnlyList<string> NodeIds { get; }

    /// <summary>Radius of each ring (distance of its cards from the centre).</summary>
    public IReadOnlyDictionary<AtlasRing, float> RingRadii { get; }

    /// <summary>Centre angle of each archetype sector, in radians.</summary>
    public IReadOnlyDictionary<Archetype, double> SectorAngles { get; }

    /// <summary>Box around every node, collision radius included.</summary>
    public AtlasRect Bounds { get; }

    public bool Contains(string id) => _positions.ContainsKey(id);

    public AtlasPoint PositionOf(string id) => _positions[id];

    /// <summary>Collision radius of the node (card or recipe).</summary>
    public float RadiusOf(string id) => _radii[id];
}

/// <summary>
/// Deterministic radial layout of the Fusion Atlas (Etapa 09B), inspired by the Path of Exile
/// passive tree. Six 60° sectors in archetype order (Warrior at the top, then clockwise).
/// From the outside in: Base cards, Advanced cards (each straight inside its Base), specialized
/// Legendaries, then the hybrid Legendaries at the intersection of their two sectors — neighbouring
/// archetypes at the shared boundary, farther archetypes closer to the centre. Inside each sector
/// the cards follow the element cycle Water, Earth, Fire, Air (each next to its adjacent elements),
/// with two-element Legendaries between their elements. Each card's producing recipes sit on a
/// circle around it, ordered by the direction of their ingredients to reduce crossings.
/// Rings are sized from what they hold, so no node overlaps another and nothing is left out.
/// No randomness and no hash order: the same graph always gives the same layout.
/// </summary>
public static class FusionAtlasLayout
{
    private const int SectorCount = 6;
    private const double SectorAngle = 2 * Math.PI / SectorCount;

    public static AtlasLayout Compute(FusionAtlasGraph graph, Faction faction) =>
        Compute(graph, faction, AtlasLayoutSettings.Default);

    public static AtlasLayout Compute(FusionAtlasGraph graph, Faction faction, AtlasLayoutSettings settings)
    {
        var start  = settings.StartAngleDegrees * Math.PI / 180;
        var cards  = graph.CardsOf(faction).ToList();

        // ── Cluster size of each card: the card plus the recipes around it ──────
        var haloRadius = new Dictionary<string, float>(StringComparer.Ordinal);
        var footprint  = new Dictionary<string, float>(StringComparer.Ordinal);
        foreach (var card in cards)
        {
            var n = graph.RecipesProducing(card.Id).Count;
            var halo = n == 0 ? 0f : MathF.Max(settings.MinHaloRadius, n * settings.RecipeSpacing / (2 * MathF.PI));
            haloRadius[card.Id] = halo;
            footprint[card.Id]  = n == 0 ? settings.CardRadius : halo + settings.RecipeRadius;
        }

        // ── Rings and groups ───────────────────────────────────────────────────
        var rings = new Dictionary<AtlasRing, SortedDictionary<double, List<CardNode>>>();
        foreach (var ring in Enum.GetValues<AtlasRing>())
            rings[ring] = new SortedDictionary<double, List<CardNode>>();

        foreach (var card in cards)
        {
            var (ring, groupPosition) = Place(card);
            if (!rings[ring].TryGetValue(groupPosition, out var group))
                rings[ring][groupPosition] = group = [];
            group.Add(card);
        }
        foreach (var groups in rings.Values)
            foreach (var group in groups.Values)
                group.Sort((a, b) => ElementSlot(a).CompareTo(ElementSlot(b)));

        // ── Radii, from the centre out; Base follows the Advanced angles ───────
        var positions = new Dictionary<string, AtlasPoint>(StringComparer.Ordinal);
        var radii     = new Dictionary<string, float>(StringComparer.Ordinal);
        var ringRadii = new Dictionary<AtlasRing, float>();
        var angles    = new Dictionary<string, double>(StringComparer.Ordinal);

        float previousRadius = 0, previousFootprint = 0;
        foreach (var ring in Enum.GetValues<AtlasRing>())
        {
            var groups = rings[ring];
            if (groups.Count == 0) continue;

            var maxFootprint = groups.Values.SelectMany(g => g).Max(c => footprint[c.Id]);
            float radius;

            if (ring == AtlasRing.Base && ringRadii.ContainsKey(AtlasRing.Advanced))
            {
                // Each Base straight outside its Advanced (same archetype and element).
                radius = previousRadius + previousFootprint + maxFootprint + settings.RingGap;
                foreach (var card in groups.Values.SelectMany(g => g))
                {
                    var twin = cards.FirstOrDefault(c => c.Level == CardLevel.Advanced &&
                        c.Archetypes[0] == card.Archetypes[0] && c.Elements[0] == card.Elements[0]);
                    angles[card.Id] = twin is not null && angles.TryGetValue(twin.Id, out var a)
                        ? a
                        : GroupAngles(groups, footprint, radius, settings, start)[card.Id];
                }
            }
            else
            {
                var span = 2 * Math.PI / groups.Count;
                var fit  = (float)(groups.Values.Max(g => GroupNeed(g, footprint, settings)) / (span * settings.GroupFill));
                radius = previousRadius == 0
                    ? MathF.Max(fit, maxFootprint + settings.RingGap)
                    : MathF.Max(fit, previousRadius + previousFootprint + maxFootprint + settings.RingGap);
                foreach (var (id, a) in GroupAngles(groups, footprint, radius, settings, start))
                    angles[id] = a;
            }

            foreach (var card in groups.Values.SelectMany(g => g))
            {
                positions[card.Id] = AtlasPoint.Polar(radius, angles[card.Id]);
                radii[card.Id]     = settings.CardRadius;
            }

            ringRadii[ring]   = radius;
            previousRadius    = radius;
            previousFootprint = maxFootprint;
        }

        // ── Recipes around their result ─────────────────────────────────────────
        var recipeIds = new List<string>();
        foreach (var card in cards)
        {
            var producing = graph.RecipesProducing(card.Id);
            if (producing.Count == 0) continue;

            var center = positions[card.Id];
            var desired = producing
                .Select(r => (Recipe: r, Angle: DirectionToIngredients(center, r, positions)))
                .OrderBy(x => x.Angle)
                .ThenBy(x => x.Recipe.Id, StringComparer.Ordinal)
                .ToList();

            var n = desired.Count;
            var step = 2 * Math.PI / n;
            // Rotate the evenly spaced slots towards the ingredients (circular mean of the offsets).
            double sx = 0, sy = 0;
            for (var k = 0; k < n; k++)
            {
                var offset = desired[k].Angle - k * step;
                sx += Math.Cos(offset);
                sy += Math.Sin(offset);
            }
            var rotation = n == 1 ? desired[0].Angle : Math.Atan2(sy, sx);

            for (var k = 0; k < n; k++)
            {
                var id = desired[k].Recipe.Id;
                positions[id] = center + AtlasPoint.Polar(haloRadius[card.Id], rotation + k * step);
                radii[id]     = settings.RecipeRadius;
                recipeIds.Add(id);
            }
        }

        var sectorAngles = Enum.GetValues<Archetype>()
            .ToDictionary(a => a, a => Normalize(start + (int)a * SectorAngle));

        var nodeIds = cards.Select(c => c.Id).Concat(recipeIds).ToList();
        return new AtlasLayout(faction, nodeIds, positions, radii, ringRadii, sectorAngles);
    }

    /// <summary>
    /// Ring of a card and the position of its group, in sector units (0 = Warrior, 0.5 = boundary
    /// between Warrior and Mage, …).
    /// </summary>
    internal static (AtlasRing Ring, double GroupPosition) Place(CardNode card)
    {
        if (card.Level == CardLevel.Base)     return (AtlasRing.Base, (int)card.Archetypes[0]);
        if (card.Level == CardLevel.Advanced) return (AtlasRing.Advanced, (int)card.Archetypes[0]);
        if (!card.IsHybrid)                   return (AtlasRing.SpecializedLegendary, (int)card.Archetypes[0]);

        var a = (int)card.Archetypes[0];
        var b = (int)card.Archetypes[1];
        var diff = b - a;
        var distance = Math.Min(diff, SectorCount - diff);
        var middle = (a + b) / 2.0;

        return distance switch
        {
            // Neighbours: the boundary they share (Warrior+Demon wraps to 5.5).
            1 => (AtlasRing.HybridNear, diff == 1 ? middle : middle + 3),
            // Two apart: the sector between them (Warrior+Fairy → Demon, Mage+Demon → Warrior).
            2 => (AtlasRing.HybridMiddle, diff == 2 ? middle : (middle + 3) % SectorCount),
            // Opposite: either side is "between"; alternate sides so the three pairs sit 120° apart.
            _ => (AtlasRing.HybridFar, a % 2 == 0 ? middle : middle + 3),
        };
    }

    /// <summary>
    /// Order inside a group along the element cycle Water, Earth, Fire, Air: single elements on
    /// even slots, each cross-compatible pair between its two elements (Water+Air last, next to Water).
    /// </summary>
    internal static int ElementSlot(CardNode card)
    {
        var e = card.Elements.Select(x => (int)x).OrderBy(x => x).ToArray();
        if (e.Length == 1) return 2 * e[0];
        return e[1] == e[0] + 1 ? 2 * e[0] + 1 : 7;
    }

    private static float GroupNeed(List<CardNode> group, Dictionary<string, float> footprint, AtlasLayoutSettings s) =>
        group.Sum(c => 2 * footprint[c.Id] + s.ItemGap);

    /// <summary>
    /// Angle of every card of a ring: each group is centred on its position and its cards follow
    /// one another along the arc, each taking the arc its cluster needs.
    /// </summary>
    private static Dictionary<string, double> GroupAngles(
        SortedDictionary<double, List<CardNode>> groups,
        Dictionary<string, float> footprint,
        float radius,
        AtlasLayoutSettings s,
        double start)
    {
        var result = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var (position, group) in groups)
        {
            var center = start + position * SectorAngle;
            var total  = GroupNeed(group, footprint, s) / radius;
            var cursor = center - total / 2;
            foreach (var card in group)
            {
                var arc = (2 * footprint[card.Id] + s.ItemGap) / radius;
                result[card.Id] = Normalize(cursor + arc / 2);
                cursor += arc;
            }
        }
        return result;
    }

    private static double DirectionToIngredients(
        AtlasPoint center, FusionRecipeNode recipe, Dictionary<string, AtlasPoint> positions)
    {
        var a = positions[recipe.IngredientAId];
        var b = positions[recipe.IngredientBId];
        var target = new AtlasPoint((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        return Normalize(Math.Atan2(target.Y - center.Y, target.X - center.X));
    }

    private static double Normalize(double angle)
    {
        var a = angle % (2 * Math.PI);
        return a < 0 ? a + 2 * Math.PI : a;
    }
}
