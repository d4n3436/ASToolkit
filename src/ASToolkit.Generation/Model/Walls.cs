using System.Drawing;
using System.Numerics;

namespace ASToolkit.Generation.Model;

internal sealed class Walls
{
    private const int ClearanceSearch = 3;
    private const int NearSearch = 2;
    private const float NearReach = 1.5f;

    private readonly Grid _grid;
    private readonly IReadOnlyDictionary<GridEdge, EdgeKind> _edges;

    public Walls(Grid grid, IReadOnlyDictionary<GridEdge, EdgeKind> edges)
    {
        _grid = grid;
        _edges = edges;
    }

    public bool IsBlocking(GridEdge edge) => _edges.TryGetValue(edge, out var kind) && kind is EdgeKind.Wall or EdgeKind.SecretWall or EdgeKind.SpawnWall;

    public float MeasureClearance(Vector2 point)
    {
        var at = _grid.ToGrid(point);
        float best = float.PositiveInfinity;
        int cu = (int)MathF.Floor(at.X), cv = (int)MathF.Floor(at.Y);
        for (int a = cu - ClearanceSearch; a <= cu + ClearanceSearch + 1; a++)
        {
            for (int b = cv - ClearanceSearch; b <= cv + ClearanceSearch + 1; b++)
            {
                if (_edges.TryGetValue(new GridEdge(EdgeAxis.U, new Point(a, b)), out var uKind) && uKind != EdgeKind.DoubleDoorEnd)
                {
                    float dv = Math.Max(0, Math.Max(b - at.Y, at.Y - (b + 1)));
                    best = Math.Min(best, MathF.Sqrt((at.X - a) * (at.X - a) + dv * dv));
                }

                if (_edges.TryGetValue(new GridEdge(EdgeAxis.V, new Point(a, b)), out var vKind) && vKind != EdgeKind.DoubleDoorEnd)
                {
                    float du = Math.Max(0, Math.Max(a - at.X, at.X - (a + 1)));
                    best = Math.Min(best, MathF.Sqrt((at.Y - b) * (at.Y - b) + du * du));
                }
            }
        }

        return best;
    }

    public float MeasureDrop(Vector2 point, float side, float reach) =>
        MathF.Min(MeasureDrop(point, reach), MathF.Min(MeasureDrop(point - new Vector2(side, 0), reach), MeasureDrop(point + new Vector2(side, 0), reach)));

    public float MeasureDrop(Vector2 point, float reach)
    {
        var at = _grid.ToGrid(point);
        float period = 2 * _grid.Step.Y;
        float toU = (at.X - MathF.Floor(at.X)) * period;
        float toV = (MathF.Floor(at.Y) + 1 - at.Y) * period;
        var cell = new Point((int)MathF.Floor(at.X), (int)MathF.Floor(at.Y));
        while (true)
        {
            int dropU = (int)MathF.Floor(toU) + 1;
            int dropV = (int)MathF.Floor(toV) + 1;
            int drop = Math.Min(dropU, dropV);
            if (drop >= reach)
            {
                return reach;
            }

            var next = new Point(dropU == drop ? cell.X - 1 : cell.X, dropV == drop ? cell.Y + 1 : cell.Y);
            bool isBlocked = dropU != dropV
                ? IsBlocked(cell, next)
                : (IsBlocked(cell, new Point(next.X, cell.Y)) || IsBlocked(new Point(next.X, cell.Y), next)) && (IsBlocked(cell, new Point(cell.X, next.Y)) || IsBlocked(new Point(cell.X, next.Y), next));

            if (isBlocked)
            {
                return drop;
            }

            toU += dropU == drop ? period : 0;
            toV += dropV == drop ? period : 0;
            cell = next;
        }
    }

    public bool IsClosed(GridEdge edge) => _edges.TryGetValue(edge, out var kind) && kind is EdgeKind.Wall or EdgeKind.ShutDoor or EdgeKind.SecretWall;

    public bool IsShut(GridEdge edge) => _edges.TryGetValue(edge, out var kind) && kind is EdgeKind.Wall or EdgeKind.ShutDoor;

    public NearestWall? FindNearestWall(Vector2 position)
    {
        float u = position.X;
        float v = position.Y;
        int cu = (int)MathF.Floor(u), cv = (int)MathF.Floor(v);
        float best = NearReach;
        WallSides? face = null;
        for (int a = cu - NearSearch; a <= cu + NearSearch + 1; a++)
        {
            for (int b = cv - NearSearch; b <= cv + NearSearch + 1; b++)
            {
                if (MathF.Abs(u - a) < NearReach && b < v + NearReach && b + 1 > v - NearReach && IsBlocking(new GridEdge(EdgeAxis.U, new Point(a, b))))
                {
                    float distance = MathF.Sqrt((u - a) * (u - a) + MathF.Pow(Math.Max(0, Math.Max(b - v, v - (b + 1))), 2));
                    if (distance < best)
                    {
                        (best, face) = (distance, u >= a ? WallSides.LowerBack : WallSides.UpperBack);
                    }
                }

                if (MathF.Abs(v - b) < NearReach && a < u + NearReach && a + 1 > u - NearReach && IsBlocking(new GridEdge(EdgeAxis.V, new Point(a, b))))
                {
                    float distance = MathF.Sqrt((v - b) * (v - b) + MathF.Pow(Math.Max(0, Math.Max(a - u, u - (a + 1))), 2));
                    if (distance < best)
                    {
                        (best, face) = (distance, v >= b ? WallSides.UpperSlash : WallSides.LowerSlash);
                    }
                }
            }
        }

        return face is null ? null : new NearestWall(face.Value, best);
    }

    public float CastRay(Vector2 position, WallSides face, IReadOnlyDictionary<Point, int> floor, int maxCells)
    {
        float u = position.X;
        float v = position.Y;
        var at = new Point((int)MathF.Floor(u), (int)MathF.Floor(v));
        (int du, int dv) = face switch { WallSides.UpperBack => (1, 0), WallSides.LowerBack => (-1, 0), WallSides.LowerSlash => (0, 1), _ => (0, -1) };
        float distance = du > 0 ? at.X + 1 - u : du < 0 ? u - at.X : dv > 0 ? at.Y + 1 - v : v - at.Y;
        for (int step = 0; step < maxCells; step++)
        {
            var next = new Point(at.X + du, at.Y + dv);
            var edge = GridEdge.Between(at, next);
            if (_edges.TryGetValue(edge, out var kind))
            {
                return kind is EdgeKind.Wall or EdgeKind.SecretWall or EdgeKind.SpawnWall ? distance : float.PositiveInfinity;
            }

            if (!floor.ContainsKey(next))
            {
                return float.PositiveInfinity;
            }

            distance += 1;
            at = next;
        }

        return float.PositiveInfinity;
    }

    private bool IsBlocked(Point from, Point to)
    {
        if (Math.Abs(from.X - to.X) + Math.Abs(from.Y - to.Y) != 1)
            return false;

        var edge = GridEdge.Between(from, to);

        return IsBlocking(edge) || _edges.GetValueOrDefault(edge) == EdgeKind.ShutDoor;
    }
}
