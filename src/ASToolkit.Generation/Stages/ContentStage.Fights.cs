using System.Drawing;
using System.Numerics;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Placement;
using ASToolkit.Generation.Structure;

namespace ASToolkit.Generation.Stages;

internal sealed partial class ContentStage
{
    private const float StartGap = 681;
    private const float CannonGap = 600;
    private const float KillZoneReach = 1100;
    private const int AnchorTries = 12;
    private const float GoldenAngle = 2.39996f;
    private const int MaxClustered = 47;
    private static readonly float[] SpotShares = [0.25f, 0.5f, 0.75f];
    private static readonly Dictionary<int, float> SpawnerDistances = new() { [900] = 1, [1000] = 6, [1100] = 2, [1200] = 2, [1300] = 5, [1400] = 5, [1500] = 1, [1700] = 1, [1900] = 1, [2000] = 3 };

    private readonly List<Vector2> _spawners = [];
    private readonly Dictionary<int, Point[]> _floors = [];
    private readonly Dictionary<int, float> _crowds = [];
    private readonly Dictionary<int, int> _stood = [];
    private readonly Flow _flow;
    private Vector2[] _cannons = [];

    private void ReleaseFights(IReadOnlyList<PlannedFight> fights)
    {
        _cannons = _structure.Writer.Sprites
            .Where(sprite => sprite.Id == KnownObject.MountedCannon)
            .Select(sprite => sprite.Position.AsVector2())
            .ToArray();

        foreach (var fight in fights.Where(fight => fight.Trigger is not null))
        {
            ReleaseFight(fight);
        }
    }

    private void StandFights(IReadOnlyList<PlannedFight> fights)
    {
        foreach (var fight in fights.Where(fight => fight.Trigger is null))
        {
            int[] rooms = GetSpawnRooms(fight);
            foreach (var group in fight.Groups)
            {
                PlaceGroup(group, rooms);
            }
        }
    }

    private bool IsMarked(int room) => _level[room].FightShare > 0;

    private float GetHalfSize(KnownObject id) => _objects.TryFind(id, out var gameObject) ? Math.Max(gameObject.Size.X, gameObject.Size.Y) / 2 : 0;

    private int[] GetSpawnRooms(PlannedFight fight)
    {
        int phase = _level[fight.Room].Phase;
        var phaseRooms = _level.Rooms
            .Where(room => room.Phase == phase && _planner.IsFightRoom(room))
            .OrderByDescending(room => _roomCells[room.Id].Length)
            .Select(room => room.Id);

        return fight.Rooms
            .Concat(phaseRooms)
            .Distinct()
            .ToArray();
    }

    private void PlaceGroup(IReadOnlyList<KnownObject> group, int[] rooms)
    {
        var left = group.ToList();
        foreach (bool densest in new[] { false, true })
        {
            foreach (int room in rooms)
            {
                var free = GetFloor(room);
                while (left.Count > 0 && free.Length > 0 && GetRoomLeft(room, densest) > 0)
                {
                    var placed = PlaceCluster(left.Take(GetRoomLeft(room, densest)).ToList(), room, free);
                    if (placed.Count == 0)
                    {
                        break;
                    }

                    left = left.Where((_, member) => !placed.Contains(member)).ToList();
                    _stood[room] = _stood.GetValueOrDefault(room) + placed.Count;
                }
            }
        }

        foreach (int room in rooms)
        {
            var floor = GetFree(_level[room]);
            while (left.Count > 0 && GetRoomLeft(room, true) > 0 && _placer.TryPlace(left[^1], _placer.GetSpots(floor), out _, null, MapWriter.MonsterPayload, Army.Monsters, shouldTake: false))
            {
                left.RemoveAt(left.Count - 1);
                _stood[room] = _stood.GetValueOrDefault(room) + 1;
            }
        }
    }

    private int GetRoomLeft(int room, bool densest) => GetCrowd(room, densest) - _stood.GetValueOrDefault(room);

    private int GetCrowd(int room, bool densest)
    {
        float area = _level[room].Cells.Count * _structure.Grid.UnitPixels;
        var densities = _model.Encounters.GetStandingDensities(_brief.WallSet, _flow.IsLong(_level[room]), area);
        if (!_crowds.TryGetValue(room, out float density))
        {
            density = _crowds[room] = densities[_rng.Next(densities.Count)];
        }

        return (int)(area * (densest ? densities[^1] : density));
    }

    private Point[] GetFloor(int room)
    {
        if (_floors.TryGetValue(room, out var floor))
        {
            return floor;
        }

        var cells = GetFree(_level[room]);
        var start = GetCenter(_start);
        var clear = cells.Where(cell => Vector2.Distance(GetCenter(cell), start) >= StartGap && _cannons.All(cannon => Vector2.Distance(GetCenter(cell), cannon) >= CannonGap)).ToArray();
        return _floors[room] = clear.Length > 0 ? clear : cells;
    }

    private HashSet<int> PlaceCluster(List<KnownObject> group, int room, Point[] free)
    {
        var best = new List<ClusterSpot>();
        for (int attempt = 0; attempt < AnchorTries && best.Count < Math.Min(group.Count, MaxClustered); attempt++)
        {
            var anchor = GetCenter(free[_rng.Next(free.Length)]);
            var placed = new List<ClusterSpot>(MaxClustered);
            for (int i = 0; i < Math.Min(group.Count, MaxClustered); i++)
            {
                float radius = _model.Encounters.Spacing * 0.55f * MathF.Sqrt(i), angle = i * GoldenAngle;
                var point = anchor + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
                var cell = _structure.Grid.GetCell(point);
                if (_structure.Cells.GetValueOrDefault(cell, -1) == room && _occupancy.Distance.ContainsKey(cell) && placed.TrueForAll(other => Vector2.DistanceSquared(other.Point, point) >= Occupancy.UnitGap * Occupancy.UnitGap)
                    && _occupancy.IsVisible(point) && !_occupancy.IsInWall(point, GetHalfSize(group[i])) && _occupancy.CanPlace(group[i], point, 0))
                {
                    placed.Add(new ClusterSpot(i, point));
                }
            }

            best = placed.Count > best.Count ? placed : best;
        }

        foreach ((int i, var point) in best)
        {
            _placer.CommitObject(group[i], point, 0, null, MapWriter.MonsterPayload, Army.Monsters);
        }

        return best.Select(member => member.Index).ToHashSet();
    }

    private void ReleaseFight(PlannedFight fight)
    {
        var link = _flow.Links[fight.Trigger!.Value.Link];
        if (fight.Closet is not null)
        {
            ReleaseFromCloset(fight, link.Point, link.Radius);
            return;
        }

        var spots = GetSpotsAhead(fight, link.Point, link.Radius);
        if (spots.Length == 0)
        {
            _level.Fail($"The fight of room {fight.Room} has no spawner spots.");
            return;
        }

        PlaceSpawners(fight, spots, link.Point, link.Radius);
    }

    private void PlaceSpawners(PlannedFight fight, SpawnSpot[] spots, Vector2 center, int radius)
    {
        var arena = spots.Where(spot => _cannons.All(cannon => _structure.Cells.GetValueOrDefault(spot.Cell, -1) != _structure.Cells.GetValueOrDefault(_structure.Grid.GetCell(cannon), -2) || Vector2.Distance(spot.Point, cannon) >= KillZoneReach)).ToArray();
        float distance = Math.Min(_model.Encounters.SpawnerReach, _rng.NextWeighted(SpawnerDistances));
        var near = (arena.Length > 0 ? arena : spots).OrderBy(spot => MathF.Abs(Vector2.Distance(spot.Point, center) - distance)).ToArray();
        foreach (var group in fight.Groups)
        {
            byte[] payload = SpawnerProgram.Create(group, new TriggerArea(Point.Truncate(new PointF(center)), radius), [new PointF(center)]).ToPayload();
            var spot = near
                .Where(other => _spawners.TrueForAll(placed => Vector2.Distance(placed, other.Point) >= _model.Encounters.SpawnerSpacing))
                .Concat(near)
                .First();

            _placer.CommitObject(KnownObject.Spawner, spot.Point, 0, default(Angle), payload, Army.Monsters);
            _occupancy.KeepClear(spot.Point, GeneratorClearance);
            _spawners.Add(spot.Point);
        }
    }

    private SpawnSpot[] GetSpotsAhead(PlannedFight fight, Vector2 center, int radius)
    {
        var inside = _structure.Cells.Keys.Where(cell => Vector2.Distance(GetCenter(cell), center) < radius).ToHashSet();
        var around = _occupancy.MeasureDistances(_start, inside);
        var trigger = _structure.Grid.GetCell(center);
        int reached = _occupancy.Distance.GetValueOrDefault(trigger, 0);
        var through = _occupancy.MeasureDistances(trigger);
        return GetSpawnRooms(fight)
            .SelectMany(room => GetFree(_level[room], true))
            .Select(free => new SpawnSpot(free, GetCenter(free)))
            .Where(spot => FightPlanner.IsOffScreen(spot.Point, center, radius, _structure.Grid.CellSide) && !inside.Contains(spot.Cell) && through.TryGetValue(spot.Cell, out int walk) && (!around.TryGetValue(spot.Cell, out int detour) || detour > reached + walk))
            .OrderBy(spot => Vector2.Distance(spot.Point, center))
            .ToArray();
    }

    private void ReleaseFromCloset(PlannedFight fight, Vector2 center, int radius)
    {
        int closet = fight.Closet!.Value;
        var door = _level.Doors.FirstOrDefault(other => other.Style == DoorStyle.SpawnWall && (other.A == closet || other.B == closet));
        if (door.Length == 0 || !_structure.SpawnWalls.TryGetValue(door.Origin, out int wallIndex))
        {
            _level.Fail($"The closet {closet} has no spawn wall.");
            return;
        }

        var middle = _structure.Grid.GetEdgeCenter(door.Origin);
        float margin = fight.Groups.SelectMany(group => group).Max(GetHalfSize);
        var spots = _roomCells[closet]
            .SelectMany(cell => SpotShares.SelectMany(u => SpotShares.Select(v => _structure.Grid.ToWorld(new Vector2(cell.X + u, cell.Y + v)))))
            .Where(spot => !_occupancy.IsInWall(spot, margin))
            .OrderBy(spot => Vector2.Distance(spot, middle))
            .ToArray();

        if (spots.Length == 0)
        {
            _level.Fail($"The closet {closet} has no spawner spot.");
            return;
        }

        for (int i = 0; i < fight.Groups.Count; i++)
        {
            var point = spots[i % spots.Length];
            _spawners.Add(point);
            _structure.Writer.Add(KnownObject.Spawner, point, 0, default, false, SpawnerProgram.Create(fight.Groups[i], new TriggerArea(Point.Truncate(new PointF(center)), radius), [new PointF(center)]).ToPayload(), Army.Monsters);
        }

        var wall = new SpawnerProgram
        {
            Actions = [new StackAction((int)ActionCode.StopStack, 0, 0, 0), new StackAction(15, 0, 0, 0), new StackAction((int)ActionCode.FlagmanTrigger, (int)center.X, (int)center.Y, radius)],
            Trailer = new byte[4]
        };

        _structure.Writer.Sprites[wallIndex] = _structure.Writer.Sprites[wallIndex] with { Payload = wall.ToPayload() };
    }
}
