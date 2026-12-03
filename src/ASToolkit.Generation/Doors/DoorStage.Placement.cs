using System.Drawing;
using System.Numerics;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Doors;

internal sealed partial class DoorStage
{
    private static float MeasureGap(Doorway[] doors, Doorway doorway, GridEdge origin)
    {
        float gap = float.MaxValue;
        var grid = Grid.Basement;
        foreach (var other in doors.Where(other => other != doorway))
        {
            foreach (var otherEdge in other.GetEdges())
            {
                for (int i = 0; i < doorway.Width; i++)
                {
                    gap = MathF.Min(gap, Vector2.Distance(grid.GetPiecePosition(origin.MoveAlong(i)), grid.GetPiecePosition(otherEdge)));
                }
            }
        }

        return gap;
    }

    private void AlignDoorway(Doorway doorway)
    {
        var inner = doorway.GetInner();
        int start = doorway.Boundary.Span.IndexOf(doorway.Origin);
        if (inner.Contains(doorway.Origin) && inner.Contains(doorway.Origin.MoveAlong(doorway.Width - 1)) && IsClear(doorway.Origin, doorway.Width))
        {
            return;
        }

        if (!TryAlign(doorway, inner, start))
        {
            TryAlign(doorway, doorway.Boundary.Span, start);
        }
    }

    private bool TryAlign(Doorway doorway, ReadOnlySpan<GridEdge> span, int start)
    {
        int offset = doorway.Boundary.Span.IndexOf(span[0]);
        for (int width = doorway.Width; width >= 1; width--)
        {
            int best = -1;
            for (int i = 0; i + width <= span.Length; i++)
            {
                if (IsClear(span[i], width) && (best < 0 || Math.Abs(i + offset - start) < Math.Abs(best + offset - start)))
                {
                    best = i;
                }
            }

            if (best >= 0)
            {
                doorway.Origin = span[best];
                doorway.Width = width;
                return true;
            }
        }

        return false;
    }

    private bool IsClear(GridEdge origin, int width)
    {
        for (int i = 0; i < width; i++)
        {
            var edge = origin.MoveAlong(i);
            ReadOnlySpan<Point> vertices = [edge.At, edge.End];
            foreach (var vertex in vertices)
            {
                int northWest = _level.GetOwner(vertex + new Size(-1, -1));
                int southWest = _level.GetOwner(vertex + new Size(-1, 0));
                int northEast = _level.GetOwner(vertex + new Size(0, -1));
                int southEast = _level.GetOwner(vertex);
                bool isClear = edge.Axis == EdgeAxis.U
                    ? northWest == southWest && northEast == southEast
                    : northWest == northEast && southWest == southEast;

                if (!isClear)
                    return false;
            }

            if (IsFacingPillar(edge.First, edge.Second) || IsFacingPillar(edge.Second, edge.First))
                return false;
        }

        return true;
    }

    private bool IsFacingPillar(Point from, Point into)
    {
        int room = _level.GetOwner(into);
        var step = new Size(into.X - from.X, into.Y - from.Y);
        var cell = into;
        for (int depth = 1; depth <= PillarDepth; depth++)
        {
            cell += step;
            if (_level.GetOwner(cell) == room)
                continue;

            var beyond = cell;
            for (int far = 0; far < PillarDepth; far++)
            {
                beyond += step;
                if (_level.GetOwner(beyond) == room)
                    return true;
            }

            return false;
        }

        return false;
    }

    private void SpaceDoorways()
    {
        if (!_level.Grid.IsBasement)
        {
            return;
        }

        var doors = _doorways.Where(doorway => doorway is { Width: > 0, IsPassable: true }).ToArray();
        foreach (var doorway in doors)
        {
            float current = MeasureGap(doors, doorway, doorway.Origin);
            if (current >= MinDoorGap)
            {
                continue;
            }

            var inner = doorway.GetInner();
            int best = -1;
            float bestGap = current;
            for (int i = 0; i + doorway.Width <= inner.Length; i++)
            {
                float gap = IsClear(inner[i], doorway.Width) ? MeasureGap(doors, doorway, inner[i]) : 0;
                if (gap > bestGap)
                {
                    best = i;
                    bestGap = gap;
                }
            }

            if (best >= 0)
            {
                doorway.Origin = inner[best];
            }
        }
    }

    private void AddJammedDoorways()
    {
        var taken = _doorways.SelectMany(doorway => doorway.GetEdges()).ToHashSet();
        foreach (var doorway in _doorways.Where(doorway => doorway.Style == DoorStyle.Jammed && _level.Grid.IsBasement))
        {
            var inner = doorway.GetInner();
            int chosen = _level[doorway.A].Type == RoomType.Depot && _level[doorway.B].Type == RoomType.Depot
                ? FindOpenEdgeNearMiddle(inner, taken)
                : inner.Length > 0 && !IsAnyTaken(inner, taken) ? inner.Length / 2 : -1;

            if (chosen < 0)
                continue;

            doorway.Origin = inner[chosen];
            doorway.Width = 1;
            foreach (var edge in inner)
            {
                taken.Add(edge);
            }
        }
    }

    private static bool IsAnyTaken(ReadOnlySpan<GridEdge> edges, HashSet<GridEdge> taken)
    {
        foreach (var edge in edges)
        {
            if (taken.Contains(edge))
                return true;
        }

        return false;
    }

    private int FindOpenEdgeNearMiddle(ReadOnlySpan<GridEdge> edges, HashSet<GridEdge> taken)
    {
        int middle = edges.Length / 2;
        int best = -1;
        for (int i = 0; i < edges.Length; i++)
        {
            if (!taken.Contains(edges[i]) && IsOpen(edges[i]) && (best < 0 || Math.Abs(i - middle) < Math.Abs(best - middle)))
            {
                best = i;
            }
        }

        return best;
    }

    private bool IsOpen(GridEdge edge)
    {
        var step = edge.Axis == EdgeAxis.U ? new Size(1, 0) : new Size(0, 1);
        int ownerFirst = _level.GetOwner(edge.First);
        int ownerSecond = _level.GetOwner(edge.Second);
        for (int shift = -1; shift <= 1; shift++)
        {
            var shifted = edge.MoveAlong(shift);
            if (!IsClear(shifted, 1))
                return false;

            for (int depth = 1; depth <= 2; depth++)
            {
                if (_level.GetOwner(shifted.First - (step * depth)) != ownerFirst || _level.GetOwner(shifted.Second + (step * depth)) != ownerSecond)
                    return false;
            }
        }

        return true;
    }
}
