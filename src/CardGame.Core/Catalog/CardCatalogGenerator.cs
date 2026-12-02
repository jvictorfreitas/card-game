using CardGame.Core.Domain;

namespace CardGame.Core.Catalog;

/// <summary>
/// Generates all 432 canonical CardDefinitions deterministically.
/// This is the single source of truth for catalog content.
/// </summary>
public static class CardCatalogGenerator
{
    public const string CatalogVersion = "1.0.0";
    public const int    SchemaVersion  = 1;

    private static readonly Archetype[] Archetypes = (Archetype[])Enum.GetValues(typeof(Archetype));
    private static readonly Element[]   Elements   = (Element[])  Enum.GetValues(typeof(Element));
    private static readonly Faction[]   Factions   = (Faction[])  Enum.GetValues(typeof(Faction));

    // Cross-compatible element pairs, each sorted by enum value (ascending).
    // Incompatible pairs (Fire+Water, Earth+Air) are excluded.
    private static readonly (Element E1, Element E2)[] CrossCompatiblePairs =
    {
        (Element.Water, Element.Earth), // 0+1
        (Element.Earth, Element.Fire),  // 1+2
        (Element.Water, Element.Air),   // 0+3
        (Element.Fire,  Element.Air),   // 2+3
    };

    /// <summary>
    /// Returns all 432 definitions in a stable, deterministic order:
    /// factions → levels (Base, Advanced, LegendarySpecialized, LegendaryHybrid)
    /// → archetypes → elements.
    /// </summary>
    public static IReadOnlyList<CardDefinition> Generate()
    {
        var defs = new List<CardDefinition>(432);

        foreach (var faction in Factions)
        {
            // ── Base (6 × 4 = 24 per faction, 48 total) ────────────────────────
            foreach (var arch in Archetypes)
            foreach (var elem in Elements)
                defs.Add(CreateBase(faction, arch, elem));

            // ── Advanced (6 × 4 = 24 per faction, 48 total) ────────────────────
            foreach (var arch in Archetypes)
            foreach (var elem in Elements)
                defs.Add(CreateAdvanced(faction, arch, elem));

            // ── Legendary Specialized (8 per arch × 6 = 48 per faction, 96 total)
            // 4 single-element + 4 dual cross-compatible per archetype
            foreach (var arch in Archetypes)
            {
                foreach (var elem in Elements)
                    defs.Add(CreateLegendarySpecialized(faction, arch, elem));

                foreach (var (e1, e2) in CrossCompatiblePairs)
                    defs.Add(CreateLegendarySpecializedDual(faction, arch, e1, e2));
            }

            // ── Legendary Hybrid (C(6,2)×8 = 120 per faction, 240 total) ───────
            // arch pairs already sorted by enum value (loop i < j)
            for (var i = 0; i < Archetypes.Length; i++)
            for (var j = i + 1; j < Archetypes.Length; j++)
            {
                var a1 = Archetypes[i];
                var a2 = Archetypes[j];

                foreach (var elem in Elements)
                    defs.Add(CreateLegendaryHybrid(faction, a1, a2, elem));

                foreach (var (e1, e2) in CrossCompatiblePairs)
                    defs.Add(CreateLegendaryHybridDual(faction, a1, a2, e1, e2));
            }
        }

        return defs;
    }

    // ── Factories ──────────────────────────────────────────────────────────────

    private static CardDefinition CreateBase(Faction faction, Archetype arch, Element elem) =>
        new()
        {
            Id         = $"base-{faction}-{arch}-{elem}",
            Name       = $"{arch} {elem}",
            Level      = CardLevel.Base,
            Archetypes = new[] { arch },
            Elements   = new[] { elem },
            Faction    = faction,
            BasePower  = 2,
            AbilityId  = ConventionalAbilityId(arch),
        };

    private static CardDefinition CreateAdvanced(Faction faction, Archetype arch, Element elem) =>
        new()
        {
            Id         = $"adv-{faction}-{arch}-{elem}",
            Name       = $"{arch} {elem}",
            Level      = CardLevel.Advanced,
            Archetypes = new[] { arch },
            Elements   = new[] { elem },
            Faction    = faction,
            BasePower  = 4,
            AbilityId  = ConventionalAbilityId(arch),
        };

    /// <summary>Single-element specialized (produced by Advanced+Base with same element).</summary>
    private static CardDefinition CreateLegendarySpecialized(
        Faction faction, Archetype arch, Element elem) =>
        new()
        {
            Id         = $"leg-{faction}-{arch}-{elem}",
            Name       = $"{arch} {elem}",
            Level      = CardLevel.Legendary,
            Archetypes = new[] { arch },
            Elements   = new[] { elem },
            Faction    = faction,
            BasePower  = 6,
            AbilityId  = ConventionalAbilityId(arch),
        };

    /// <summary>Dual-element specialized (produced by Advanced+Advanced, same arch, cross-compat elems).</summary>
    private static CardDefinition CreateLegendarySpecializedDual(
        Faction faction, Archetype arch, Element e1, Element e2)
    {
        // e1 < e2 by enum value (enforced by CrossCompatiblePairs definition)
        var elements = new[] { e1, e2 };
        var elemStr  = $"{e1}+{e2}";
        return new()
        {
            Id         = $"leg-{faction}-{arch}-{elemStr}",
            Name       = $"{arch} {elemStr}",
            Level      = CardLevel.Legendary,
            Archetypes = new[] { arch },
            Elements   = elements,
            Faction    = faction,
            BasePower  = 6,
            AbilityId  = ConventionalAbilityId(arch),
        };
    }

    /// <summary>Single-element hybrid (two archetypes, one element).</summary>
    private static CardDefinition CreateLegendaryHybrid(
        Faction faction, Archetype a1, Archetype a2, Element elem)
    {
        // a1 < a2 by enum value (enforced by loop)
        var arcStr    = $"{a1}+{a2}";
        var abilityId = HybridAbilityId(a1, a2);
        return new()
        {
            Id         = $"leg-{faction}-{arcStr}-{elem}",
            Name       = $"{a1} {a2} {elem}",
            Level      = CardLevel.Legendary,
            Archetypes = new[] { a1, a2 },
            Elements   = new[] { elem },
            Faction    = faction,
            BasePower  = 7,
            AbilityId  = abilityId,
        };
    }

    /// <summary>Dual-element hybrid (two archetypes, two cross-compatible elements).</summary>
    private static CardDefinition CreateLegendaryHybridDual(
        Faction faction, Archetype a1, Archetype a2, Element e1, Element e2)
    {
        var arcStr    = $"{a1}+{a2}";
        var elemStr   = $"{e1}+{e2}";
        var abilityId = HybridAbilityId(a1, a2);
        return new()
        {
            Id         = $"leg-{faction}-{arcStr}-{elemStr}",
            Name       = $"{a1} {a2} {elemStr}",
            Level      = CardLevel.Legendary,
            Archetypes = new[] { a1, a2 },
            Elements   = new[] { e1, e2 },
            Faction    = faction,
            BasePower  = 7,
            AbilityId  = abilityId,
        };
    }

    // ── Helpers ────────────────────────────────────────────────────────────────

    private static string ConventionalAbilityId(Archetype arch) =>
        $"ability-{arch.ToString().ToLowerInvariant()}";

    private static string HybridAbilityId(Archetype a1, Archetype a2) =>
        $"ability-{a1.ToString().ToLowerInvariant()}-{a2.ToString().ToLowerInvariant()}";
}
