using System.Drawing;
using System.Numerics;
using ASToolkit.Formats;
using ASToolkit.Generation.Furnishing;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Output;
using ASToolkit.Generation.Structure;

namespace ASToolkit.Generation.Stages;

internal sealed partial class ContentStage
{
    private const int BlackoutDoorGap = 94;
    private const float BossStartProgress = 0.65f;
    private const float CheckpointWalkerMargin = 12;
    private const float CheckpointOffsetStep = 8;
    private const int CheckpointOffsets = 12;
    private const int GoreDrops = 6;
    private const int GoreCorpses = 2;
    private const float GoreNear = 60;
    private const float GoreSpread = 120;
    private const float GoreSquash = 0.7f;
    private const float GoreClearance = 1;
    private static readonly float[] CheckpointSides = [1, -1];
    private static readonly KnownObject[] GorePools = [KnownObject.SmallBloodPool, KnownObject.BloodPool];

    private Room? FindRoom(RoomRole role) => _level.TryFindRoom(role, out int id) ? _level[id] : null;

    private TriggerArea CreateBlackout(Room trigger)
    {
        var cells = _roomCells[trigger.Id];
        var entry = _level.Doors
            .Where(other => (other.A == trigger.Id || other.B == trigger.Id) && other.Style is not (DoorStyle.SecretWall or DoorStyle.SpawnWall))
            .SelectMany(other => other.GetEdges())
            .MinBy(edge => _occupancy.Distance.GetValueOrDefault(edge.First, int.MaxValue) + _occupancy.Distance.GetValueOrDefault(edge.Second, int.MaxValue));

        var door = _structure.Grid.GetEdgeCenter(entry);
        float band = _structure.Grid.Step.X * 2;
        float firstLock = _level.Doors
            .Where(other => (other.A == trigger.Id || other.B == trigger.Id) && other.Style is DoorStyle.Door or DoorStyle.Lock && !other.GetEdges().Contains(entry))
            .SelectMany(other => other.GetEdges())
            .Select(edge => Vector2.Distance(_structure.Grid.GetEdgeCenter(edge), door))
            .DefaultIfEmpty(float.PositiveInfinity)
            .Min();

        foreach (var group in cells.GroupBy(cell => (int)(Along(cell) / band)).OrderBy(group => group.Key).TakeWhile(group => (group.Key + 1) * band <= firstLock))
        {
            var points = group.Select(GetCenter).ToArray();
            var center = new Vector2(points.Average(point => point.X), points.Average(point => point.Y));
            int radius = (int)MathF.Ceiling(points.Max(point => Vector2.Distance(center, point)) + _structure.Grid.Step.X / 2);
            if (Vector2.Distance(center, door) - radius >= BlackoutDoorGap)
            {
                return new TriggerArea(Point.Truncate(new PointF(center)), radius);
            }
        }

        _level.Fail($"Could not put the blackout trigger of level {_brief.Number} inside its room and before the room's lockable doors.");
        return new TriggerArea(Point.Truncate(new PointF(door)), BlackoutDoorGap);

        float Along(Point cell) => Vector2.Distance(GetCenter(cell), door);
    }

    private void PlaceBosses()
    {
        if (_brief.Bosses.Count == 0)
        {
            return;
        }

        var wallSet = _brief.WallSet;
        var directions = _model.GetDirections(wallSet);
        var fighting = GetFightRooms();
        var final = fighting
            .Where(room => room.Role != RoomRole.Key && GetProgress(room) >= BossStartProgress && _flow.Links.Count(link => link.From == room.Id || link.To == room.Id) == 1 && _flow.Links.Any(link => link.To == room.Id))
            .OrderByDescending(room => _roomCells[room.Id].Max(cell => _occupancy.Distance.GetValueOrDefault(cell)))
            .FirstOrDefault() ?? fighting[^1];

        var entry = _flow.Links.FirstOrDefault(link => link.To == final.Id) ?? _flow.Links.First(link => link.From == final.Id);
        var entrance = entry.Door
            .GetEdges()
            .Select(edge => _structure.Cells.GetValueOrDefault(edge.First, -1) == final.Id ? edge.First : edge.Second)
            .First();

        var far = GetFree(final, true).OrderByDescending(cell => Math.Abs(cell.X - entrance.X) + Math.Abs(cell.Y - entrance.Y)).ToArray();
        foreach (var id in _brief.Bosses)
        {
            if (!_placer.TryPlace(id, _placer.GetSpots(far.Take(Math.Max(1, far.Length / 5))), out var boss, default(Angle), MapWriter.MonsterPayload, Army.Monsters))
            {
                continue;
            }

            for (int index = 0; index < GoreDrops; index++)
            {
                float angle = _rng.NextSingle() * 2 * MathF.PI;
                float distance = GoreNear + GoreSpread * _rng.NextSingle();
                var point = boss + new Vector2(MathF.Cos(angle) * distance, MathF.Sin(angle) * distance * GoreSquash);
                if (!_structure.Cells.ContainsKey(_structure.Grid.GetCell(point)) || _occupancy.IsInWall(point) || !(_occupancy.Walls.MeasureClearance(point) >= GoreClearance))
                {
                    continue;
                }

                var wall = _occupancy.Walls.FindNearestWall(_structure.Grid.ToGrid(point));
                var pool = GorePools[_rng.Next(GorePools.Length)];
                _structure.Writer.Add(pool, point, 0, directions.PickDirection(_rng, pool, wall), false);
                if (index >= GoreCorpses)
                {
                    continue;
                }

                var corpse = KnownObject.SoldierCorpse + index;
                var lying = FurnitureGrammar.For(wallSet).Poses[corpse].DrawLying(_rng);
                if (directions.IsDirectionAllowed(corpse, lying, wall))
                {
                    _structure.Writer.Add(corpse, point, 0, lying, false);
                }
            }
        }
    }

    private bool TryFindCheckpointSpot(int[] entered, Point[] fightCells, out Vector2 spot)
    {
        foreach (var door in _level.Doors.OrderBy(door => GetDoorDistance(door, fightCells)))
        {
            if (TryFindSpotAtDoor(door, entered, fightCells, out spot) && !HasWayAround(door.GetEdges().ToHashSet(), fightCells))
            {
                return true;
            }
        }

        spot = default;
        return false;
    }

    private bool TryFindSpotAtDoor(Door door, int[] entered, Point[] fightCells, out Vector2 spot)
    {
        var edges = door.GetEdges();
        var edgeCenters = edges.Select(edge => _structure.Grid.GetEdgeCenter(edge)).ToArray();
        var doorCenter = _structure.Grid.GetEdgeCenter(door.Origin);
        var across = Vector2.Normalize(GetCenter(edges[0].Second) - GetCenter(edges[0].First));
        for (int step = 1; step <= CheckpointOffsets; step++)
        {
            foreach (float side in CheckpointSides)
            {
                spot = doorCenter + across * (side * step * CheckpointOffsetStep);
                if (IsInReachOfDoor(spot, edgeCenters) && IsCheckpointSpot(spot, door, entered, fightCells))
                {
                    return true;
                }
            }
        }

        spot = default;
        return false;
    }

    private float GetDoorDistance(Door door, Point[] fightCells)
    {
        var center = _structure.Grid.GetEdgeCenter(door.Origin);
        return fightCells.Min(cell => Vector2.Distance(GetCenter(cell), center));
    }

    private bool IsInReachOfDoor(Vector2 point, Vector2[] edgeCenters) =>
        edgeCenters.All(center => Vector2.Distance(point, center) + _structure.Grid.CellSide / 2 + CheckpointWalkerMargin < LevelScript.CheckpointRadius);

    private bool IsCheckpointSpot(Vector2 point, Door door, int[] entered, Point[] fightCells)
    {
        var cell = _structure.Grid.GetCell(point);
        return _structure.Cells.TryGetValue(cell, out int room) && (room == door.A || room == door.B) && !entered.Contains(room) && _occupancy.IsFree(cell) && !_occupancy.IsInWall(point, 24)
            && fightCells.All(inside => Vector2.Distance(point, GetCenter(inside)) > LevelScript.CheckpointRadius + _structure.Grid.Step.X);
    }

    private bool HasWayAround(HashSet<GridEdge> closed, Point[] target)
    {
        var reached = _occupancy.MeasureDistances(_start, closed);
        return target.Any(reached.ContainsKey);
    }

    private void PlaceCheckpoint(IReadOnlyList<PlannedFight> fights)
    {
        if (_rng.NextSingle() >= _model.Economy.CheckpointShare || _script.Blackout is not null || fights.Count == 0)
        {
            return;
        }

        var climax = fights.MaxBy(fight => fight.HitPoints)!;
        int[] entered = new[] { climax.Room, climax.Trigger?.Room ?? climax.Room }.Distinct().ToArray();
        var cells = entered
            .SelectMany(room => _roomCells[room])
            .Where(_occupancy.Distance.ContainsKey)
            .ToArray();

        if (cells.Length == 0)
        {
            return;
        }

        if (TryFindCheckpointSpot(entered, cells, out var spot))
        {
            _script.Checkpoint = new PointF(spot);
        }
    }
}
