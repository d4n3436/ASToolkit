using System.Numerics;

namespace ASToolkit.Generation.Placement;

internal readonly record struct Box(Vector2 Center, Vector2 Half)
{
    public static Box Create(Vector3 size, Vector2 center, float share) => new(center, size.AsVector2() * share);

    public bool Contains(Vector2 point, float margin = 0) => Math.Abs(point.X - Center.X) < Half.X + margin && Math.Abs(point.Y - Center.Y) < Half.Y + margin;

    public bool Overlaps(Box other) => Math.Abs(Center.X - other.Center.X) < Half.X + other.Half.X && Math.Abs(Center.Y - other.Center.Y) < Half.Y + other.Half.Y;

    public float GetDistance(Vector2 point) => Vector2.Max(Vector2.Zero, Vector2.Abs(Center - point) - Half).Length();
}
