namespace CardGame.Core.Atlas;

/// <summary>
/// Uniform grid over a layout, for the UI's culling (which nodes touch the visible rectangle) and
/// hit testing (which node is under the cursor) without scanning every node (Etapa 09B).
/// Built once per layout; results come back in the layout's node order, so they are stable.
/// </summary>
public sealed class AtlasSpatialIndex
{
    private readonly AtlasLayout _layout;
    private readonly float _cellSize;
    private readonly Dictionary<(int, int), List<int>> _cells = new();
    private readonly IReadOnlyList<string> _ids;

    public AtlasSpatialIndex(AtlasLayout layout, float cellSize = 256f)
    {
        if (cellSize <= 0) throw new ArgumentOutOfRangeException(nameof(cellSize));
        _layout   = layout;
        _cellSize = cellSize;
        _ids      = layout.NodeIds;

        for (var i = 0; i < _ids.Count; i++)
        {
            var p = layout.PositionOf(_ids[i]);
            var r = layout.RadiusOf(_ids[i]);
            var (x1, y1) = Cell(p.X - r, p.Y - r);
            var (x2, y2) = Cell(p.X + r, p.Y + r);
            for (var x = x1; x <= x2; x++)
            for (var y = y1; y <= y2; y++)
            {
                if (!_cells.TryGetValue((x, y), out var list))
                    _cells[(x, y)] = list = [];
                list.Add(i);
            }
        }
    }

    /// <summary>Nodes whose circle touches the rectangle, in layout order.</summary>
    public IReadOnlyList<string> Query(AtlasRect rect)
    {
        var found = new SortedSet<int>();
        var (x1, y1) = Cell(rect.X, rect.Y);
        var (x2, y2) = Cell(rect.Right, rect.Bottom);
        for (var x = x1; x <= x2; x++)
        for (var y = y1; y <= y2; y++)
        {
            if (!_cells.TryGetValue((x, y), out var list)) continue;
            foreach (var i in list)
                if (rect.IntersectsCircle(_layout.PositionOf(_ids[i]), _layout.RadiusOf(_ids[i])))
                    found.Add(i);
        }
        return found.Select(i => _ids[i]).ToList();
    }

    /// <summary>
    /// The node under <paramref name="point"/>: the one whose edge is closest, among those within
    /// their radius plus <paramref name="tolerance"/>; null when there is none. Optionally limited
    /// to nodes accepted by <paramref name="include"/> (e.g. only visible ones).
    /// </summary>
    public string? HitTest(AtlasPoint point, float tolerance = 0f, Func<string, bool>? include = null)
    {
        var area = new AtlasRect(point.X - tolerance, point.Y - tolerance, 2 * tolerance, 2 * tolerance);
        string? best = null;
        var bestScore = float.MaxValue;
        foreach (var id in Query(area))
        {
            if (include is not null && !include(id)) continue;
            var score = point.DistanceTo(_layout.PositionOf(id)) - _layout.RadiusOf(id);
            if (score <= tolerance && score < bestScore)
            {
                best = id;
                bestScore = score;
            }
        }
        return best;
    }

    private (int, int) Cell(float x, float y) =>
        ((int)MathF.Floor(x / _cellSize), (int)MathF.Floor(y / _cellSize));
}
