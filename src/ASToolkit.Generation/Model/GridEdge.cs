using System.Drawing;

namespace ASToolkit.Generation.Model;

internal readonly record struct GridEdge(EdgeAxis Axis, Point At)
{
    public Point First => Axis == EdgeAxis.V ? At with { Y = At.Y - 1 } : At with { X = At.X - 1 };

    public Point Second => At;

    public int Line => Axis == EdgeAxis.U ? At.X : At.Y;

    public int Along => Axis == EdgeAxis.U ? At.Y : At.X;

    public bool IsSlash => Axis == EdgeAxis.V;

    public Point End => Axis == EdgeAxis.U ? At with { Y = At.Y + 1 } : At with { X = At.X + 1 };

    public static GridEdge Between(Point first, Point second) => (new Size(second) - new Size(first)) switch
    {
        { Width: 1, Height: 0 } => new GridEdge(EdgeAxis.U, second),
        { Width: -1, Height: 0 } => new GridEdge(EdgeAxis.U, first),
        { Width: 0, Height: 1 } => new GridEdge(EdgeAxis.V, second),
        _ => new GridEdge(EdgeAxis.V, first)
    };

    public static GridEdge Of(Point cell, int side) => side switch
    {
        0 => new GridEdge(EdgeAxis.U, cell with { X = cell.X + 1 }),
        1 => new GridEdge(EdgeAxis.U, cell),
        2 => new GridEdge(EdgeAxis.V, cell with { Y = cell.Y + 1 }),
        _ => new GridEdge(EdgeAxis.V, cell)
    };

    public static GridEdge[][] SplitIntoRuns(IEnumerable<GridEdge> edges)
    {
        var sorted = edges
            .OrderBy(edge => edge.Axis)
            .ThenBy(edge => edge.Line)
            .ThenBy(edge => edge.Along)
            .ToArray();

        var runs = new List<GridEdge[]>();
        int start = 0;
        for (int i = 1; i <= sorted.Length; i++)
        {
            if (i == sorted.Length || sorted[i].Axis != sorted[i - 1].Axis || sorted[i].Line != sorted[i - 1].Line || sorted[i].Along != sorted[i - 1].Along + 1)
            {
                runs.Add(sorted[start..i]);
                start = i;
            }
        }

        return runs.ToArray();
    }

    public Point GetOther(Point cell) => cell == First ? Second : First;

    public bool IsNear(GridEdge other, int distance) => Axis == other.Axis && Math.Abs(At.X - other.At.X) + Math.Abs(At.Y - other.At.Y) <= distance;

    public GridEdge ScaleCoordinates(int factor) => this with { At = new Point(At.X * factor, At.Y * factor) };

    public GridEdge MoveAlong(int distance) => Axis == EdgeAxis.U ? this with { At = At with { Y = At.Y + distance } } : this with { At = At with { X = At.X + distance } };
}
