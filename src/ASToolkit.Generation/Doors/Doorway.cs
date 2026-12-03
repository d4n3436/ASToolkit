using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Doors;

internal sealed class Doorway
{
    public required int A { get; init; }

    public required int B { get; init; }

    public required DoorStyle Style { get; init; }

    public required ReadOnlyMemory<GridEdge> Boundary { get; init; }

    public GridEdge Origin { get; set; }

    public int Width { get; set; }

    public bool IsPassable => Style is DoorStyle.Door or DoorStyle.Arch or DoorStyle.Lock;

    public ReadOnlySpan<GridEdge> GetInner() => Boundary.Length > 2 ? Boundary.Span[1..^1] : Boundary.Span;

    public IEnumerable<GridEdge> GetEdges() => Enumerable.Range(0, Width).Select(Origin.MoveAlong);
}
