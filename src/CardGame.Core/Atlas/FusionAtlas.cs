using CardGame.Core.Catalog;
using CardGame.Core.Domain;

namespace CardGame.Core.Atlas;

/// <summary>
/// In-memory cache of the Atlas data derived from the embedded catalog (Etapa 09B): the graph and
/// each faction's layout and spatial index are built on first use and reused afterwards — never
/// per frame. Read-only; thread-safe through <see cref="Lazy{T}"/>.
/// </summary>
public static class FusionAtlas
{
    private static readonly Lazy<FusionAtlasGraph> LazyGraph =
        new(() => FusionAtlasGraph.Build(CardCatalogLoader.LoadEmbedded()));

    private static readonly Dictionary<Faction, Lazy<(AtlasLayout Layout, AtlasSpatialIndex Index)>> Layouts =
        Enum.GetValues<Faction>().ToDictionary(
            f => f,
            f => new Lazy<(AtlasLayout, AtlasSpatialIndex)>(() =>
            {
                var layout = FusionAtlasLayout.Compute(Graph, f);
                return (layout, new AtlasSpatialIndex(layout));
            }));

    public static FusionAtlasGraph Graph => LazyGraph.Value;

    public static AtlasLayout LayoutFor(Faction faction) => Layouts[faction].Value.Layout;

    public static AtlasSpatialIndex IndexFor(Faction faction) => Layouts[faction].Value.Index;
}
