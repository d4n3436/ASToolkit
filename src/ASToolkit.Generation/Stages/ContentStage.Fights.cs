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
    private static readonly Dictionary<int, float> SpawnerDistances = new() { [900] = 1, [1000] = 6, [1100] = 2, [1200] = 2, [1300] = 5, [1400] = 5, [1500] = 1, [1700] = 1, [1900] = 1, [2000] = 3 };

    private readonly List<Vector2> _spawners = [];
    private readonly Dictionary<int, Point[]> _floors = [];
    private readonly Dictionary<int, float> _crowds = [];
    private readonly Dictionary<int, int> _stood = [];
    private readonly Flow _flow;
    private Vector2[] _cannons = [];

    private static byte[] CreateSpawnerPayload(IEnumerable<KnownObject> group, Vector2 center, int radius) => SpawnerProgram.Create(group, new TriggerArea(Point.Truncate(new PointF(center)), radius), [new PointF(center)]).ToPayload();

    private void ReleaseFights(IReadOnlyList<PlannedFight> fights)
    {
        _cannons = _structure.Writer.Sprites
            .Where(sprite => sprite.Id == KnownObject.MountedCannon)
            .Select(sprite => sprite.Position.AsVector2())
            .ToArray();

        foreach (var fight in fights)
        {
            var trigger = fight.Trigger;
            if (trigger is not null)
            {
                ReleaseFight(fight, trigger.Value);
            }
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

    private int[] GetSpawnRooms(PlannedFight fight) => fight.Rooms
        .Concat(_planner.GetPhaseRooms(_level[fight.Room].Phase))
        .Distinct()
        .ToArray();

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
        var densities = _model.Encounters.GetStandingDensities(_brief.WallSet, Flow.IsLong(_level[room]), area);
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
        var clear = cells.Where(cell => Vector2.Distance(GetCenter(cell), GetCenter(_start)) >= StartGap && _cannons.All(cannon => Vector2.Distance(GetCenter(cell), cannon) >= CannonGap)).ToArray();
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
                    && _occupancy.IsVisible(point) && !_occupancy.IsInWall(point, _occupancy.GetSize(group[i]) / 2) && _occupancy.CanPlace(group[i], point, 0))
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

    private void ReleaseFight(PlannedFight fight, FightTrigger trigger)
    {
        var link = _flow.Links[trigger.Link];
        var closetDoor = fight.ClosetDoor;
        if (closetDoor is not null)
        {
            ReleaseFromCloset(fight, closetDoor.Value, link.Point, trigger.Radius);
            return;
        }

        PlaceSpawners(fight, _planner.GetSpotsAhead(GetSpawnRooms(fight), link.Point, trigger.Radius), link.Point, trigger.Radius);
    }

    private void PlaceSpawners(PlannedFight fight, Point[] spots, Vector2 center, int radius)
    {
        var arena = spots.Where(spot => _cannons.All(cannon => _structure.Cells.GetValueOrDefault(spot, -1) != _structure.Cells.GetValueOrDefault(_structure.Grid.GetCell(cannon), -2) || Vector2.Distance(GetCenter(spot), cannon) >= KillZoneReach)).ToArray();
        float distance = Math.Min(_model.Encounters.SpawnerReach, _rng.NextWeighted(SpawnerDistances));
        var near = (arena.Length > 0 ? arena : spots).OrderBy(spot => MathF.Abs(Vector2.Distance(GetCenter(spot), center) - distance)).ToArray();
        foreach (var group in fight.Groups)
        {
            byte[] payload = CreateSpawnerPayload(group, center, radius);
            var spot = near
                .Where(other => _spawners.TrueForAll(placed => Vector2.Distance(placed, GetCenter(other)) >= _model.Encounters.SpawnerSpacing))
                .Concat(near)
                .First();

            var point = GetCenter(spot);
            _placer.CommitObject(KnownObject.Spawner, point, 0, default(Angle), payload, Army.Monsters);
            _occupancy.KeepClear(point, GeneratorClearance);
            _spawners.Add(point);
        }
    }

    private void ReleaseFromCloset(PlannedFight fight, Door door, Vector2 center, int radius)
    {
        int wallIndex = _structure.SpawnWalls[door.Origin];
        var spots = _planner.ListClosetSpots(door, fight.Groups.SelectMany(group => group).Max(_occupancy.GetSize) / 2);
        for (int i = 0; i < fight.Groups.Count; i++)
        {
            var point = spots[i % spots.Length];
            _spawners.Add(point);
            _structure.Writer.Add(KnownObject.Spawner, point, 0, default, false, CreateSpawnerPayload(fight.Groups[i], center, radius), Army.Monsters);
        }

        var wall = new SpawnerProgram
        {
            Actions = [new StackAction((int)ActionCode.StopStack, 0, 0, 0), new StackAction(15, 0, 0, 0), new StackAction((int)ActionCode.FlagmanTrigger, (int)center.X, (int)center.Y, radius)],
            Trailer = new byte[4]
        };

        _structure.Writer.Sprites[wallIndex] = _structure.Writer.Sprites[wallIndex] with { Payload = wall.ToPayload() };
    }
}
