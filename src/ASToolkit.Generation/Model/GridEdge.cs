using System.Drawing;

namespace ASToolkit.Generation.Model;

internal readonly record struct GridEdge(EdgeAxis Axis, Point At)
{
    public Point First => Axis == EdgeAxis.V ? new Point(At.X, At.Y - 1) : new Point(At.X - 1, At.Y);

    public Point Second => At;

    public int Line => Axis == EdgeAxis.U ? At.X : At.Y;

    public int Along => Axis == EdgeAxis.U ? At.Y : At.X;

    public bool IsSlash => Axis == EdgeAxis.V;

    public Point End => Axis == EdgeAxis.U ? new Point(At.X, At.Y + 1) : new Point(At.X + 1, At.Y);

    public static GridEdge Between(Point first, Point second) => new Size(second.X - first.X, second.Y - first.Y) switch
    {
        { Width: 1, Height: 0 } => new GridEdge(EdgeAxis.U, second),
        { Width: -1, Height: 0 } => new GridEdge(EdgeAxis.U, first),
        { Width: 0, Height: 1 } => new GridEdge(EdgeAxis.V, second),
        { Width: 0, Height: -1 } => new GridEdge(EdgeAxis.V, first),
        _ => throw new ArgumentException("The cells are not neighbors.")
    };

    public static GridEdge Of(Point cell, int side) => side switch
    {
        0 => new GridEdge(EdgeAxis.U, new Point(cell.X + 1, cell.Y)),
        1 => new GridEdge(EdgeAxis.U, cell),
        2 => new GridEdge(EdgeAxis.V, new Point(cell.X, cell.Y + 1)),
        _ => new GridEdge(EdgeAxis.V, cell)
    };

    public Point GetOther(Point cell) => cell == First ? Second : First;

    public bool IsNear(GridEdge other, int distance) => Axis == other.Axis && Math.Abs(At.X - other.At.X) + Math.Abs(At.Y - other.At.Y) <= distance;

    public GridEdge ScaleCoordinates(int factor) => this with { At = new Point(At.X * factor, At.Y * factor) };

    public GridEdge MoveAlong(int distance) => Axis == EdgeAxis.U ? this with { At = new Point(At.X, At.Y + distance) } : this with { At = new Point(At.X + distance, At.Y) };
}
