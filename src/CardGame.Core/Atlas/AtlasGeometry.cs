namespace CardGame.Core.Atlas;

/// <summary>Point in Atlas world units (y grows downwards, as on screen).</summary>
public readonly record struct AtlasPoint(float X, float Y)
{
    public static AtlasPoint operator +(AtlasPoint a, AtlasPoint b) => new(a.X + b.X, a.Y + b.Y);
    public static AtlasPoint operator -(AtlasPoint a, AtlasPoint b) => new(a.X - b.X, a.Y - b.Y);

    public float DistanceTo(AtlasPoint other) => MathF.Sqrt(DistanceSquaredTo(other));

    public float DistanceSquaredTo(AtlasPoint other)
    {
        var dx = X - other.X;
        var dy = Y - other.Y;
        return dx * dx + dy * dy;
    }

    /// <summary>Point at <paramref name="radius"/> from the origin in direction <paramref name="angle"/> (radians).</summary>
    public static AtlasPoint Polar(double radius, double angle) =>
        new((float)(radius * Math.Cos(angle)), (float)(radius * Math.Sin(angle)));
}

/// <summary>Axis-aligned rectangle in Atlas world units.</summary>
public readonly record struct AtlasRect(float X, float Y, float Width, float Height)
{
    public float Right  => X + Width;
    public float Bottom => Y + Height;
    public AtlasPoint Center => new(X + Width / 2, Y + Height / 2);

    public static AtlasRect FromCorners(float x1, float y1, float x2, float y2) =>
        new(MathF.Min(x1, x2), MathF.Min(y1, y2), MathF.Abs(x2 - x1), MathF.Abs(y2 - y1));

    /// <summary>True when a circle overlaps the rectangle.</summary>
    public bool IntersectsCircle(AtlasPoint center, float radius)
    {
        var nx = Math.Clamp(center.X, X, Right);
        var ny = Math.Clamp(center.Y, Y, Bottom);
        return center.DistanceSquaredTo(new AtlasPoint(nx, ny)) <= radius * radius;
    }
}
