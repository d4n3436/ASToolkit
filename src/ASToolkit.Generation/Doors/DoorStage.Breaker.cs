using System.Drawing;
using System.Numerics;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Doors;

internal sealed partial class DoorStage
{
    private const int BreakerFront = 3;
    private const int BreakerSide = 2;
    private const int BreakerOpenEnd = 3;
    private const int BreakerWallRun = 4;
    private const float BreakerGateReach = 400;
    private const float BreakerGateSlack = 100;

    private static T[] NarrowIfAnyMatch<T>(T[] candidates, Func<T, bool> predicate)
    {
        var matches = candidates.Where(predicate).ToArray();

        return matches.Length > 0 ? matches : candidates;
    }

    private void ReserveBreaker()
    {
        var doors = _doorways.Where(doorway => doorway.Width > 0).ToArray();
        var gates = doors.Where(doorway => doorway.Style == DoorStyle.Lock).ToArray();
        if (!_level.TryFindRoom(RoomRole.Key, out int key) || !_isBlackout && gates.Length == 0)
        {
            return;
        }

        int scale = _level.Grid.UnitCells;
        var cells = _level[key].Cells;
        var doorEdges = doors.SelectMany(doorway => doorway.GetEdges()).ToHashSet();
        var doorCells = doorEdges.SelectMany(edge => new[] { edge.First, edge.Second }).ToHashSet();

        var candidates = cells
            .Select(cell => GridEdge.Of(cell, 0))
            .Where(edge => IsWall(edge) && !doorCells.Contains(edge.First))
            .OrderBy(edge => edge.At.X)
            .ThenBy(edge => edge.At.Y)
            .Select(edge => (Wall: edge, Front: CountOpen(edge.First, new Size(-1, 0)), Side: CountOpen(edge.First, new Size(0, 1)), Run: FindRun(edge)))
            .ToArray();

        candidates = NarrowIfAnyMatch(candidates, candidate => candidate.Run.IsEnclosed);
        candidates = NarrowIfAnyMatch(candidates, candidate => _level.GetOwner(candidate.Wall.Second) < 0);
        candidates = NarrowIfAnyMatch(candidates, candidate => candidate.Run.Length >= BreakerWallRun);
        candidates = NarrowIfAnyMatch(candidates, candidate => candidate.Front >= BreakerFront && candidate.Side >= BreakerSide);
        var walls = NarrowIfAnyMatch(candidates, candidate => candidate.Front >= BreakerFront - 1 && candidate.Side >= BreakerSide - 1)
            .Select(candidate => candidate.Wall)
            .ToArray();

        if (!_isBlackout && walls.Length > 0)
        {
            var centers = gates.Select(gate => _level.Grid.GetEdgeCenter(gate.Origin.ScaleCoordinates(scale))).ToArray();
            float GetReach(GridEdge wall) => centers.Min(center => Vector2.Distance(_level.Grid.GetPiecePosition(wall.ScaleCoordinates(scale)), center));
            float nearest = walls.Min(GetReach);
            walls = walls.Where(wall => GetReach(wall) <= Math.Max(BreakerGateReach, nearest + BreakerGateSlack)).ToArray();
        }

        if (walls.Length == 0)
        {
            _level.Fail("The key room has no wall for the breaker.");
            return;
        }

        _level.BreakerWall = walls[_rng.Next(walls.Length)];
        return;

        bool IsWall(GridEdge edge) => HasEdge(edge) && !doorEdges.Contains(edge);

        bool IsCorner(Point vertex) => HasEdge(new GridEdge(EdgeAxis.V, new Point(vertex.X - 1, vertex.Y))) || HasEdge(new GridEdge(EdgeAxis.V, vertex));

        int CountOpen(Point cell, Size step)
        {
            int count = 0;
            for (var at = cell; cells.Contains(at) && !doorCells.Contains(at); at += step)
            {
                count++;
            }

            return count * scale;
        }

        (int Length, bool IsEnclosed) FindRun(GridEdge edge)
        {
            int before = 0, after = 0;
            while (IsWall(edge.MoveAlong(-before - 1)))
            {
                before++;
            }

            while (IsWall(edge.MoveAlong(after + 1)))
            {
                after++;
            }

            var last = edge.MoveAlong(after);
            return ((before + after + 1) * scale, (IsCorner(edge.MoveAlong(-before).At) || before * scale >= BreakerOpenEnd) && (IsCorner(new Point(last.At.X, last.At.Y + 1)) || after * scale >= BreakerOpenEnd));
        }

        bool HasEdge(GridEdge edge) => _level.GetOwner(edge.First) != _level.GetOwner(edge.Second);
    }
}
