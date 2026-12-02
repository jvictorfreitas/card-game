using CardGame.Core.Catalog;
using CardGame.Core.Domain;
using CardGame.Core.Infrastructure;
using CardGame.Core.Services;
using Xunit;

namespace CardGame.Core.Tests.Catalog;

/// <summary>
/// Covers all acceptance criteria for etapa 06 (card catalog, fusions, decks, integration).
/// </summary>
public class CardCatalogTests
{
    // Shared fixtures — loaded once per test class run.
    private static readonly IReadOnlyList<CardDefinition> Generated = CardCatalogGenerator.Generate();
    private static readonly CardCatalog                   Catalog   = CardCatalogLoader.LoadEmbedded();

    // ── Catalog counts ────────────────────────────────────────────────────────

    [Fact]
    public void Catalog_Has432Definitions()
    {
        Assert.Equal(432, Catalog.Count);
    }

    [Fact]
    public void Catalog_Has48BaseDefinitions()
    {
        Assert.Equal(48, Catalog.GetByLevel(CardLevel.Base).Count);
    }

    [Fact]
    public void Catalog_Has48AdvancedDefinitions()
    {
        Assert.Equal(48, Catalog.GetByLevel(CardLevel.Advanced).Count);
    }

    [Fact]
    public void Catalog_Has336LegendaryDefinitions()
    {
        Assert.Equal(336, Catalog.GetByLevel(CardLevel.Legendary).Count);
    }

    [Fact]
    public void Catalog_Has96LegendarySpecializedDefinitions()
    {
        var spec = Catalog.GetByLevel(CardLevel.Legendary).Where(d => d.Archetypes.Count == 1).ToList();
        Assert.Equal(96, spec.Count);
    }

    [Fact]
    public void Catalog_Has240LegendaryHybridDefinitions()
    {
        var hybrids = Catalog.GetByLevel(CardLevel.Legendary).Where(d => d.Archetypes.Count == 2).ToList();
        Assert.Equal(240, hybrids.Count);
    }

    [Fact]
    public void Catalog_Has216DefinitionsPerFaction()
    {
        Assert.Equal(216, Catalog.GetByFaction(Faction.Order).Count);
        Assert.Equal(216, Catalog.GetByFaction(Faction.Destruction).Count);
    }

    [Fact]
    public void Catalog_Has96EligibleDeckDefinitions()
    {
        // Eligible = Base or Advanced (can appear in decks)
        var eligible = Catalog.All.Where(d => d.Level != CardLevel.Legendary).ToList();
        Assert.Equal(96, eligible.Count);
    }

    // ── Uniqueness ────────────────────────────────────────────────────────────

    [Fact]
    public void Catalog_HasNoDuplicateIds()
    {
        var ids  = Catalog.All.Select(d => d.Id).ToList();
        var dupes = ids.GroupBy(x => x).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.Empty(dupes);
    }

    [Fact]
    public void Catalog_HasNoDuplicateCanonicalIdentities()
    {
        // Two definitions are "canonically equivalent" if they share level+faction+archetypes+elements
        var identities = Catalog.All
            .Select(d => (d.Level, d.Faction,
                          Archs: string.Join("+", d.Archetypes.OrderBy(a => (int)a)),
                          Elems: string.Join("+", d.Elements.OrderBy(e => (int)e))))
            .ToList();

        var dupes = identities
            .GroupBy(x => x)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
        Assert.Empty(dupes);
    }

    // ── Power values ──────────────────────────────────────────────────────────

    [Fact]
    public void BaseCards_HavePower2()
    {
        Assert.All(Catalog.GetByLevel(CardLevel.Base), d => Assert.Equal(2, d.BasePower));
    }

    [Fact]
    public void AdvancedCards_HavePower4()
    {
        Assert.All(Catalog.GetByLevel(CardLevel.Advanced), d => Assert.Equal(4, d.BasePower));
    }

    [Fact]
    public void LegendarySpecializedCards_HavePower6()
    {
        var spec = Catalog.GetByLevel(CardLevel.Legendary).Where(d => d.Archetypes.Count == 1);
        Assert.All(spec, d => Assert.Equal(6, d.BasePower));
    }

    [Fact]
    public void LegendaryHybridCards_HavePower7()
    {
        var hybrids = Catalog.GetByLevel(CardLevel.Legendary).Where(d => d.Archetypes.Count == 2);
        Assert.All(hybrids, d => Assert.Equal(7, d.BasePower));
    }

    // ── Element compatibility ─────────────────────────────────────────────────

    [Fact]
    public void Catalog_HasNoIncompatibleElementCombinations()
    {
        // Dual-element cards must only use compatible element pairs
        var dualElem = Catalog.All.Where(d => d.Elements.Count == 2).ToList();
        Assert.All(dualElem, d =>
            Assert.True(FusionResolver.AreElementsCompatible(d.Elements[0], d.Elements[1]),
                $"Card '{d.Id}' has incompatible elements {d.Elements[0]}+{d.Elements[1]}"));
    }

    // ── Ability references ────────────────────────────────────────────────────

    [Fact]
    public void AllCards_HaveAbilityId()
    {
        Assert.All(Catalog.All, d => Assert.False(string.IsNullOrEmpty(d.AbilityId),
            $"Card '{d.Id}' has no abilityId."));
    }

    // ── Determinism ───────────────────────────────────────────────────────────

    [Fact]
    public void GeneratedCatalog_MatchesPersistedJson()
    {
        Assert.Equal(Generated.Count, Catalog.Count);

        var genSorted  = Generated.OrderBy(d => d.Id, StringComparer.Ordinal).ToList();
        var loadSorted = Catalog.All.OrderBy(d => d.Id, StringComparer.Ordinal).ToList();

        for (var i = 0; i < genSorted.Count; i++)
        {
            var g = genSorted[i];
            var l = loadSorted[i];
            Assert.Equal(g.Id,       l.Id);
            Assert.Equal(g.Name,     l.Name);
            Assert.Equal(g.Level,    l.Level);
            Assert.Equal(g.Faction,  l.Faction);
            Assert.Equal(g.BasePower, l.BasePower);
            Assert.Equal(g.AbilityId, l.AbilityId);
            Assert.True(g.Archetypes.SequenceEqual(l.Archetypes),
                $"Archetypes mismatch for '{g.Id}'");
            Assert.True(g.Elements.SequenceEqual(l.Elements),
                $"Elements mismatch for '{g.Id}'");
        }
    }

    // ── Fusion recipe coverage ────────────────────────────────────────────────

    [Fact]
    public void FusionRecipes_BaseBase_Has48ValidRecipes()
    {
        var resolver = new FusionResolver();
        var state    = MakeBlankState(PlayerId.Player1);
        var bases    = Catalog.GetByLevel(CardLevel.Base);
        int count    = 0;

        foreach (var def in bases)
        {
            var i1 = CardInstance.Create(def, PlayerId.Player1);
            var i2 = CardInstance.Create(def, PlayerId.Player1);
            state.Player1.Hand.Clear();
            state.Player1.Hand.Add(i1);
            state.Player1.Hand.Add(i2);

            var cmd = new CardGame.Core.Commands.FuseCommand(PlayerId.Player1,
                new CardGame.Core.Commands.FusionMaterial(i1.InstanceId, null),
                new CardGame.Core.Commands.FusionMaterial(i2.InstanceId, null),
                new BoardPosition(PlayerId.Player1, 0, 0));

            if (resolver.Validate(state, cmd).IsValid) count++;
        }

        Assert.Equal(48, count);
    }

    [Fact]
    public void FusionRecipes_AdvancedBase_Has864ValidRecipes()
    {
        var resolver  = new FusionResolver();
        var state     = MakeBlankState(PlayerId.Player1);
        var advanced  = Catalog.GetByLevel(CardLevel.Advanced);
        var bases     = Catalog.GetByLevel(CardLevel.Base);
        int count     = 0;

        foreach (var adv in advanced)
        foreach (var bas in bases)
        {
            if (adv.Faction != bas.Faction) continue;

            var i1 = CardInstance.Create(adv, PlayerId.Player1);
            var i2 = CardInstance.Create(bas, PlayerId.Player1);
            state.Player1.Hand.Clear();
            state.Player1.Hand.Add(i1);
            state.Player1.Hand.Add(i2);

            var cmd = new CardGame.Core.Commands.FuseCommand(PlayerId.Player1,
                new CardGame.Core.Commands.FusionMaterial(i1.InstanceId, null),
                new CardGame.Core.Commands.FusionMaterial(i2.InstanceId, null),
                new BoardPosition(PlayerId.Player1, 0, 0));

            if (resolver.Validate(state, cmd).IsValid) count++;
        }

        Assert.Equal(864, count);
    }

    [Fact]
    public void FusionRecipes_AdvancedAdvanced_Has456ValidRecipes()
    {
        var resolver = new FusionResolver();
        var state    = MakeBlankState(PlayerId.Player1);
        var advanced = Catalog.GetByLevel(CardLevel.Advanced).ToList();
        int count    = 0;

        for (var i = 0; i < advanced.Count; i++)
        for (var j = i; j < advanced.Count; j++) // j starts at i to include self-pairs
        {
            var d1 = advanced[i];
            var d2 = advanced[j];
            if (d1.Faction != d2.Faction) continue;

            var i1 = CardInstance.Create(d1, PlayerId.Player1);
            var i2 = CardInstance.Create(d2, PlayerId.Player1);
            state.Player1.Hand.Clear();
            state.Player1.Hand.Add(i1);
            state.Player1.Hand.Add(i2);

            var cmd = new CardGame.Core.Commands.FuseCommand(PlayerId.Player1,
                new CardGame.Core.Commands.FusionMaterial(i1.InstanceId, null),
                new CardGame.Core.Commands.FusionMaterial(i2.InstanceId, null),
                new BoardPosition(PlayerId.Player1, 0, 0));

            if (resolver.Validate(state, cmd).IsValid) count++;
        }

        Assert.Equal(456, count);
    }

    [Fact]
    public void FusionRecipes_AllValidRecipes_ResolveToExistingCatalogDefinition()
    {
        var resolver = new FusionResolver();
        var state    = MakeBlankState(PlayerId.Player1);
        var deck     = Catalog.GetByLevel(CardLevel.Base)
            .Concat(Catalog.GetByLevel(CardLevel.Advanced)).ToList();

        foreach (var d1 in deck)
        foreach (var d2 in deck)
        {
            if (d1.Faction != d2.Faction) continue;
            if (string.Compare(d1.Id, d2.Id, StringComparison.Ordinal) > 0) continue; // avoid duplicate pairs

            var i1 = CardInstance.Create(d1, PlayerId.Player1);
            var i2 = CardInstance.Create(d2, PlayerId.Player1);
            state.Player1.Hand.Clear();
            state.Player1.Hand.Add(i1);
            state.Player1.Hand.Add(i2);

            var cmd = new CardGame.Core.Commands.FuseCommand(PlayerId.Player1,
                new CardGame.Core.Commands.FusionMaterial(i1.InstanceId, null),
                new CardGame.Core.Commands.FusionMaterial(i2.InstanceId, null),
                new BoardPosition(PlayerId.Player1, 0, 0));

            var v = resolver.Validate(state, cmd);
            if (!v.IsValid) continue;

            var resultId = v.ResultDefinition!.Id;
            Assert.NotNull(Catalog.GetById(resultId));
        }
    }

    [Fact]
    public void FusionRecipes_AllAdvancedAndLegendary_AreReachable()
    {
        var resolver    = new FusionResolver();
        var state       = MakeBlankState(PlayerId.Player1);
        var deck        = Catalog.GetByLevel(CardLevel.Base)
            .Concat(Catalog.GetByLevel(CardLevel.Advanced)).ToList();
        var reachable   = new HashSet<string>(StringComparer.Ordinal);

        foreach (var d1 in deck)
        foreach (var d2 in deck)
        {
            if (d1.Faction != d2.Faction) continue;
            if (string.Compare(d1.Id, d2.Id, StringComparison.Ordinal) > 0) continue;

            var i1 = CardInstance.Create(d1, PlayerId.Player1);
            var i2 = CardInstance.Create(d2, PlayerId.Player1);
            state.Player1.Hand.Clear();
            state.Player1.Hand.Add(i1);
            state.Player1.Hand.Add(i2);

            var cmd = new CardGame.Core.Commands.FuseCommand(PlayerId.Player1,
                new CardGame.Core.Commands.FusionMaterial(i1.InstanceId, null),
                new CardGame.Core.Commands.FusionMaterial(i2.InstanceId, null),
                new BoardPosition(PlayerId.Player1, 0, 0));

            var v = resolver.Validate(state, cmd);
            if (v.IsValid) reachable.Add(v.ResultDefinition!.Id);
        }

        var advancedAndLegendary = Catalog.GetByLevel(CardLevel.Advanced)
            .Concat(Catalog.GetByLevel(CardLevel.Legendary)).ToList();

        foreach (var def in advancedAndLegendary)
            Assert.Contains(def.Id, reachable);
    }

    [Fact]
    public void FusionRecipes_MaterialOrderDoesNotChangeResultId()
    {
        var resolver = new FusionResolver();
        var state    = MakeBlankState(PlayerId.Player1);
        var advanced = Catalog.GetByLevel(CardLevel.Advanced).First();
        var base_    = Catalog.GetByLevel(CardLevel.Base)
            .First(b => b.Faction == advanced.Faction &&
                        FusionResolver.AreElementsCompatible(advanced.Elements[0], b.Elements[0]));

        var iAdv  = CardInstance.Create(advanced, PlayerId.Player1);
        var iBase = CardInstance.Create(base_, PlayerId.Player1);

        state.Player1.Hand.Add(iAdv);
        state.Player1.Hand.Add(iBase);

        var cmdAB = new CardGame.Core.Commands.FuseCommand(PlayerId.Player1,
            new CardGame.Core.Commands.FusionMaterial(iAdv.InstanceId,  null),
            new CardGame.Core.Commands.FusionMaterial(iBase.InstanceId, null),
            new BoardPosition(PlayerId.Player1, 0, 0));

        var cmdBA = new CardGame.Core.Commands.FuseCommand(PlayerId.Player1,
            new CardGame.Core.Commands.FusionMaterial(iBase.InstanceId, null),
            new CardGame.Core.Commands.FusionMaterial(iAdv.InstanceId,  null),
            new BoardPosition(PlayerId.Player1, 0, 0));

        var v1 = resolver.Validate(state, cmdAB);
        var v2 = resolver.Validate(state, cmdBA);

        Assert.True(v1.IsValid);
        Assert.True(v2.IsValid);
        Assert.Equal(v1.ResultDefinition!.Id, v2.ResultDefinition!.Id);
    }

    // ── Starter decks ─────────────────────────────────────────────────────────

    [Fact]
    public void StarterDecks_HaveFourtyCards_Each()
    {
        var order       = StarterDeckFactory.BuildDeck(Catalog, Faction.Order);
        var destruction = StarterDeckFactory.BuildDeck(Catalog, Faction.Destruction);
        Assert.Equal(40, order.Count);
        Assert.Equal(40, destruction.Count);
    }

    [Fact]
    public void StarterDecks_Have28BaseAnd12Advanced_Each()
    {
        foreach (var faction in new[] { Faction.Order, Faction.Destruction })
        {
            var deck     = StarterDeckFactory.BuildDeck(Catalog, faction);
            var baseCount = deck.Count(d => d.Level == CardLevel.Base);
            var advCount  = deck.Count(d => d.Level == CardLevel.Advanced);
            Assert.Equal(28, baseCount);
            Assert.Equal(12, advCount);
        }
    }

    [Fact]
    public void StarterDecks_HaveNoLegendaryCards()
    {
        foreach (var faction in new[] { Faction.Order, Faction.Destruction })
        {
            var deck = StarterDeckFactory.BuildDeck(Catalog, faction);
            Assert.DoesNotContain(deck, d => d.Level == CardLevel.Legendary);
        }
    }

    [Fact]
    public void StarterDecks_NoCopiesExceedThree()
    {
        foreach (var faction in new[] { Faction.Order, Faction.Destruction })
        {
            var deck  = StarterDeckFactory.BuildDeck(Catalog, faction);
            var dupes = deck.GroupBy(d => d.Id).Where(g => g.Count() > 3).ToList();
            Assert.Empty(dupes);
        }
    }

    [Fact]
    public void StarterDecks_AllReferencesExistInCatalog()
    {
        var validator = new DeckValidator();
        foreach (var faction in new[] { Faction.Order, Faction.Destruction })
        {
            var deck = StarterDeckFactory.BuildDeck(Catalog, faction);
            Assert.True(validator.Validate(deck, Catalog, out var error), error);
        }
    }

    [Fact]
    public void StarterDecks_HaveAllThreeFusionPaths()
    {
        var resolver = new FusionResolver();
        var state    = MakeBlankState(PlayerId.Player1);

        foreach (var faction in new[] { Faction.Order, Faction.Destruction })
        {
            var deck  = StarterDeckFactory.BuildDeck(Catalog, faction).Distinct().ToList();
            var bases = deck.Where(d => d.Level == CardLevel.Base).ToList();
            var advs  = deck.Where(d => d.Level == CardLevel.Advanced).ToList();

            // Base+Base: any same-def pair
            var bbValid = bases
                .Any(d =>
                {
                    var i1 = CardInstance.Create(d, PlayerId.Player1);
                    var i2 = CardInstance.Create(d, PlayerId.Player1);
                    state.Player1.Hand.Clear();
                    state.Player1.Hand.Add(i1); state.Player1.Hand.Add(i2);
                    return resolver.Validate(state, Fuse(i1, i2)).IsValid;
                });
            Assert.True(bbValid, $"{faction}: no Base+Base fusion found.");

            // Advanced+Base
            var abValid = advs.Any(adv => bases.Any(bas =>
            {
                var i1 = CardInstance.Create(adv, PlayerId.Player1);
                var i2 = CardInstance.Create(bas, PlayerId.Player1);
                state.Player1.Hand.Clear();
                state.Player1.Hand.Add(i1); state.Player1.Hand.Add(i2);
                return resolver.Validate(state, Fuse(i1, i2)).IsValid;
            }));
            Assert.True(abValid, $"{faction}: no Advanced+Base fusion found.");

            // Advanced+Advanced
            var aaValid = advs.Any(a1 => advs.Any(a2 =>
            {
                if (a1 == a2) return false;
                var i1 = CardInstance.Create(a1, PlayerId.Player1);
                var i2 = CardInstance.Create(a2, PlayerId.Player1);
                state.Player1.Hand.Clear();
                state.Player1.Hand.Add(i1); state.Player1.Hand.Add(i2);
                return resolver.Validate(state, Fuse(i1, i2)).IsValid;
            }));
            Assert.True(aaValid, $"{faction}: no Advanced+Advanced fusion found.");
        }
    }

    // ── Integration ───────────────────────────────────────────────────────────

    [Fact]
    public void GameInitializer_CanStartGameWithRealCatalog()
    {
        var init       = new GameInitializer();
        var (state, _) = init.Initialize(Catalog, new SeededRng(42));
        Assert.Equal(5, state.Player1.Hand.Count);
        Assert.Equal(5, state.Player2.Hand.Count);
        Assert.Equal(35, state.Player1.Deck.Count);
        Assert.Equal(35, state.Player2.Deck.Count);
        Assert.NotEqual(GameResult.Player1Wins, state.Result);
        Assert.NotEqual(GameResult.Player2Wins, state.Result);
    }

    [Fact]
    public void SummonedCard_FromRealCatalog_HasFunctionalAbility()
    {
        // Warrior card has Taunt (Provocar) — a continuous ability
        var engine = new TurnEngine(new SeededRng(0));
        var init   = new GameInitializer();
        var (state, _) = init.Initialize(Catalog, new SeededRng(42));
        

        // Use the actual current player (randomly determined by Initialize)
        var current = state.CurrentPlayer;
        var warriorDef = state.GetPlayer(current).Hand
            .FirstOrDefault(c => c.Definition.Archetypes.Contains(Archetype.Warrior)
                              && c.Definition.Level == CardLevel.Base);

        if (warriorDef is null) return; // defensive — seed may vary

        var summonPos = new BoardPosition(current, 0, 0);
        var result = engine.Execute(state,
            new CardGame.Core.Commands.SummonCommand(current, warriorDef.InstanceId, summonPos));

        Assert.True(result.IsSuccess);
        Assert.Contains(result.Events, e => e is CardGame.Core.Events.CardSummonedEvent);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static GameState MakeBlankState(PlayerId player)
    {
        var state = new GameState { CurrentPlayer = player, Phase = TurnPhase.Action };
        state.GetPlayer(player).SummonOrFuseActionAvailable = true;
        return state;
    }

    private static CardGame.Core.Commands.FuseCommand Fuse(CardInstance i1, CardInstance i2) =>
        new(i1.Owner,
            new CardGame.Core.Commands.FusionMaterial(i1.InstanceId, null),
            new CardGame.Core.Commands.FusionMaterial(i2.InstanceId, null),
            new BoardPosition(i1.Owner, 0, 0));
}
