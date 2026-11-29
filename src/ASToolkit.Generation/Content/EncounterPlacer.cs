using System.Drawing;
using ASToolkit.Formats;
using ASToolkit.Generation.Geometry;
using ASToolkit.Generation.Layout;
using ASToolkit.Generation.Output;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Reference;
using ASToolkit.Analysis.Scripting;
using ASToolkit.Analysis.Survey;
using ASToolkit.Core;

namespace ASToolkit.Generation.Content;

internal sealed class EncounterPlacer
{
    private const float StartGap = 681;
    private const float CannonGap = 600;
    private const float KillZoneReach = 1100;
    private const float MaxStagedRadius = 600;
    private const float StagedRadiusStep = 50;
    private const int StagedTries = 6;
    private const int ApartTries = 40;
    private const int AnchorTries = 12;
    private const int SpawnerTries = 8;
    private const float GoldenAngle = 2.39996f;
    private const int MaxClustered = 47;
    private static readonly float[] SpotShares = [0.25f, 0.5f, 0.75f];
    private static readonly (int Item, float Weight)[] SpawnerDistances =
        [(900, 1), (1000, 6), (1100, 2), (1200, 2), (1300, 5), (1400, 5), (1500, 1), (1700, 1), (1900, 1), (2000, 3)];

    private readonly PlacementContext _ctx;
    private readonly EncounterModel _model;
    private readonly List<PointF> _spawners = [];
    private readonly IReadOnlyDictionary<EdgeKey, int> _spawnWalls;
    private readonly PointF _start;
    private readonly PointF[] _cannons;
    private readonly Dictionary<int, Cell[]> _floors = [];
    private readonly Dictionary<int, float> _crowds = [];
    private readonly Dictionary<int, int> _stood = [];
    private readonly Dictionary<int, (PointF Center, int Radius)> _linkAreas = [];
    private readonly List<(PointF Center, int Radius, (int Region, int Wave) Fight)> _marked = [];
    private HashSet<Cell> _end = [];
    private int? _keyFight;
    private HashSet<int> _waved = [];
    private (PointF Center, int Radius)? _keyArea;

    public EncounterPlacer(PlacementContext ctx, EncounterModel model, IReadOnlyDictionary<EdgeKey, int> spawnWalls)
    {
        _ctx = ctx;
        _model = model;
        _spawnWalls = spawnWalls;
        _start = ctx.Layout.Lattice.GetCenter(ctx.Start);
        _cannons = ctx.Map.Sprites
            .Where(sprite => sprite.Id == KnownObject.MountedCannon)
            .Select(sprite => new PointF(sprite.Position.X, sprite.Position.Y))
            .ToArray();
    }

    public void Place(IReadOnlyList<PlannedFight> fights)
    {
        _end = _ctx.GetRegionCells(_ctx.Plan.Stations[^1]).ToHashSet();
        _keyFight = fights
            .Where(fight => fight.Trigger is not null && IsMarked(fight.Region))
            .GroupBy(fight => fight.Region)
            .MaxBy(group => group.Sum(fight => fight.HitPoints))?.Key;
        _waved = fights.Where(fight => fight.Wave > 0).Select(fight => fight.Region).ToHashSet();
        foreach (var fight in fights.Where(fight => fight.Trigger is null || !Release(fight)))
        {
            int[] rooms = GetSpawnRooms(fight);
            foreach (var group in fight.Groups)
            {
                Stand(group, rooms);
            }
        }
    }

    private static bool IsApart(List<(int Index, PointF Point)> placed, PointF point)
    {
        foreach (var (_, other) in placed)
        {
            float x = other.X - point.X, y = other.Y - point.Y;
            if (x * x + y * y < LevelOccupancy.UnitGap * LevelOccupancy.UnitGap)
            {
                return false;
            }
        }

        return true;
    }

    private IEnumerable<int> GetPhaseRooms(PlannedFight fight)
    {
        int phase = _ctx.Plan.Regions[fight.Region].Phase;
        return _ctx.Plan.Regions
            .Where(region => region.Phase == phase && region.Kind is RegionKind.Station or RegionKind.SideRoom && _ctx.Plan.HoldsFights(region))
            .OrderByDescending(region => _ctx.Layout.GetRegionCells(region.Id).Count)
            .Select(region => region.Id);
    }

    private void Stand(IReadOnlyList<KnownObject> group, IReadOnlyList<int> rooms)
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
            var floor = _ctx.GetFreeCells(_ctx.Plan.Regions[room]);
            while (left.Count > 0 && GetRoomLeft(room, densest: true) > 0
                   && _ctx.Place(floor, left[^1], dir: null, MapBuilder.MonsterPayload, army: Army.Monsters, take: false) is not null)
            {
                left.RemoveAt(left.Count - 1);
                _stood[room] = _stood.GetValueOrDefault(room) + 1;
            }
        }
    }

    private int GetRoomLeft(int room, bool densest) => GetCrowd(room, densest) - _stood.GetValueOrDefault(room);

    private int GetCrowd(int room, bool densest)
    {
        var region = _ctx.Plan.Regions[room];
        float area = region.Units.Count * _ctx.Plan.Settings.UnitPixels;
        var densities = _model.GetStandingDensities(_ctx.Plan.Settings.WallSet, region.IsLong, area);
        if (!_crowds.TryGetValue(room, out float density))
        {
            density = _crowds[room] = densities[_ctx.Rng.Next(densities.Count)];
        }

        return (int)(area * (densest ? densities[^1] : density));
    }

    private Cell[] GetFloor(int room)
    {
        if (_floors.TryGetValue(room, out var floor))
            return floor;
        
        var cells = _ctx.GetFreeCells(_ctx.Plan.Regions[room]);
        var clear = cells
            .Where(cell => _ctx.Layout.Lattice.GetCenter(cell).DistanceTo(_start) >= StartGap
                           && _cannons.All(cannon => _ctx.Layout.Lattice.GetCenter(cell).DistanceTo(cannon) >= CannonGap))
            .ToArray();

        floor = _floors[room] = clear.Length > 0 ? clear : cells;

        return floor;
    }

    private HashSet<int> PlaceCluster(List<KnownObject> group, int room, Cell[] free)
    {
        var best = new List<(int Index, PointF Point)>();
        for (int attempt = 0; attempt < AnchorTries && best.Count < Math.Min(group.Count, MaxClustered); attempt++)
        {
            var anchor = _ctx.Layout.Lattice.GetCenter(free[_ctx.Rng.Next(free.Length)]);
            var placed = new List<(int Index, PointF Point)>(MaxClustered);
            for (int i = 0; i < Math.Min(group.Count, MaxClustered); i++)
            {
                float radius = _model.Spacing.Value * 0.55f * MathF.Sqrt(i), angle = i * GoldenAngle;
                var point = new PointF(anchor.X + radius * MathF.Cos(angle), anchor.Y + radius * MathF.Sin(angle));
                var cell = _ctx.Layout.Lattice.GetCell(point);
                if (_ctx.Layout.Cells.GetValueOrDefault(cell, -1) == room && _ctx.Distance.ContainsKey(cell) && IsApart(placed, point) && _ctx.IsVisible(point)
                    && !_ctx.IsInWall(point, GetHalfSize(group[i])) && _ctx.Occupancy.Fits(group[i], point, 0))
                {
                    placed.Add((i, point));
                }
            }

            best = placed.Count > best.Count ? placed : best;
        }

        foreach ((int i, var point) in best)
        {
            _ctx.Map.Add(group[i], point.X, point.Y, 0, _ctx.Rng.NextAngle(), MapBuilder.MonsterPayload, Army.Monsters, unique: false, source: SpriteSource.Model);
            _ctx.Occupancy.Add(group[i], point, 0);
        }

        return best.Select(member => member.Index).ToHashSet();
    }

    private float GetHalfSize(KnownObject id) => _ctx.Objects.TryFind(id, out var obj) ? Math.Max(obj.Size.X, obj.Size.Y) / 2 : 0;

    private bool Release(PlannedFight fight)
    {
        var trigger = fight.Trigger!.Value;
        var center = _ctx.Layout.Lattice.GetCenter(_ctx.Layout.GetDoorwayCell(trigger.Link, trigger.Region));
        int radius = (int)MathF.Ceiling(_ctx.Layout.LinkEdges[trigger.Link].Max(edge => GetMiddle(edge).DistanceTo(center)) + _ctx.Step);

        bool isMarked = IsMarked(fight.Region) || _waved.Contains(fight.Region);
        if (isMarked && IsNearOther(fight, center, radius))
        {
            var apart = FindApartArea(fight);
            if (apart is not null)
            {
                (center, radius) = apart.Value;
            }
        }
        else if (_linkAreas.TryGetValue(trigger.Link, out var previous))
        {
            var staged = FindStagedArea(trigger.Region, previous.Center, previous.Radius);
            if (staged is not null)
            {
                (center, radius) = staged.Value;
            }
        }

        if (fight.Closet is not null)
        {
            _linkAreas[trigger.Link] = (center, radius);
            return ReleaseFromCloset(fight, center, radius);
        }

        var keyArea = fight.Region == _keyFight && _ctx.Plan.KeyRoom is not null ? _keyArea ??= FindKeyArea(_ctx.Plan.KeyRoom) : null;
        var spots = keyArea is null || IsNearOther(fight, keyArea.Value.Center, keyArea.Value.Radius) ? [] : GetSpotsAhead(fight, keyArea.Value.Center, keyArea.Value.Radius);
        if (spots.Length > 0)
        {
            (center, radius) = keyArea!.Value;
        }
        else
        {
            spots = GetSpotsAhead(fight, center, radius);
            if (spots.Length == 0)
            {
                var earlier = FindEarlierArea(fight, center);
                if (earlier is null)
                {
                    return false;
                }

                (center, radius, spots) = earlier.Value;
            }

            _linkAreas[trigger.Link] = (center, radius);
        }

        if (isMarked)
        {
            _marked.Add((center, radius, (fight.Region, fight.Wave)));
        }

        var arena = spots.Where(spot => _cannons.All(cannon => !IsInRoomOf(spot.Cell, cannon) || spot.Point.DistanceTo(cannon) >= KillZoneReach)).ToArray();
        spots = arena.Length > 0 ? arena : spots;
        float distance = Math.Min(_model.SpawnerReach.Value, SpawnerDistances[_ctx.Rng.NextWeighted(SpawnerDistances.Select(entry => entry.Weight).ToArray())].Item);
        var near = spots.OrderBy(spot => MathF.Abs(spot.Point.DistanceTo(center) - distance)).ToArray();
        foreach (var group in fight.Groups)
        {
            byte[] payload = SpawnerProgram.Create(group, new TriggerArea(Point.Truncate(center), radius), [center]).ToPayload();
            PointF? point = null;
            var clear = near
                .Where(spot => _spawners.All(other => other.DistanceTo(spot.Point) >= _model.SpawnerSpacing.Value) && _ctx.Occupancy.HasRoomAround(spot.Point))
                .Take(SpawnerTries)
                .ToArray();

            foreach (var spot in clear)
            {
                var placed = _ctx.Place([spot.Cell], KnownObject.Spawner, dir: 0, payload: payload, army: Army.Monsters, take: false);
                if (placed is null) 
                    continue;
                
                point = placed.Value.Point;
                break;
            }

            if (point is null)
            {
                var ordered = near.OrderByDescending(spot => _ctx.Occupancy.HasRoomAround(spot.Point)).ToArray();
                var placed = _ctx.Place(ordered.Select(spot => spot.Cell).ToArray(), KnownObject.Spawner, dir: 0, payload: payload, army: Army.Monsters, take: false);
                point = placed?.Point ?? ordered[0].Point;
                if (placed is null)
                {
                    _ctx.Map.Add(KnownObject.Spawner, point.Value.X, point.Value.Y, 0, 0, payload, Army.Monsters, unique: false, source: SpriteSource.Model);
                }
            }

            _spawners.Add(point.Value);
        }

        return true;
    }

    private (Cell Cell, PointF Point)[] GetSpotsAhead(PlannedFight fight, PointF center, int radius)
    {
        var inside = _ctx.Layout.Cells.Keys.Where(cell => _ctx.Layout.Lattice.GetCenter(cell).DistanceTo(center) < radius).ToHashSet();
        var around = _ctx.Layout.MeasureWalk(_ctx.Start, inside);
        var trigger = _ctx.Layout.Lattice.GetCell(center);
        int reached = _ctx.Distance.GetValueOrDefault(trigger, 0);
        var through = _ctx.Layout.MeasureWalk(trigger, new HashSet<Cell>());
        return GetOffScreenSpots(GetSpawnRooms(fight), center, radius)
            .Where(spot => !inside.Contains(spot.Cell) && through.TryGetValue(spot.Cell, out int walk) && (!around.TryGetValue(spot.Cell, out int detour) || detour > reached + walk))
            .ToArray();
    }

    private int[] GetSpawnRooms(PlannedFight fight) => fight.Rooms.Concat(GetPhaseRooms(fight)).Distinct().ToArray();

    private IEnumerable<Cell> GetFightCells(int phase) => _ctx.Distance.Keys.Where(cell => !_end.Contains(cell) && _ctx.Layout.Cells.TryGetValue(cell, out int region)
        && _ctx.Plan.Regions[region].Phase == phase && _ctx.Plan.HoldsFights(_ctx.Plan.Regions[region]));

    private (PointF Center, int Radius, (Cell Cell, PointF Point)[] Spots)? FindEarlierArea(PlannedFight fight, PointF trigger)
    {
        int reached = _ctx.Distance.GetValueOrDefault(_ctx.Layout.Lattice.GetCell(trigger), 0);
        var cells = GetFightCells(_ctx.Plan.Regions[fight.Region].Phase)
            .Where(cell => _ctx.Distance[cell] < reached)
            .OrderByDescending(cell => _ctx.Distance[cell])
            .ToArray();

        int stride = Math.Max(1, cells.Length / StagedTries);
        for (int i = 0; i < cells.Length; i += stride)
        {
            var area = MeasureArea(cells[i]);
            if (area is null)
                continue;

            var spots = GetSpotsAhead(fight, area.Value.Center, area.Value.Radius);
            if (spots.Length > 0)
                return (area.Value.Center, area.Value.Radius, spots);
        }

        return null;
    }

    private (PointF Center, int Radius)? FindApartArea(PlannedFight fight)
    {
        int reached = _marked.Select(used => _ctx.Distance.GetValueOrDefault(_ctx.Layout.Lattice.GetCell(used.Center))).DefaultIfEmpty(0).Max();
        var cells = GetFightCells(_ctx.Plan.Regions[fight.Region].Phase)
            .Where(cell => !IsNearOther(fight, _ctx.Layout.Lattice.GetCenter(cell), 0))
            .OrderBy(cell => _ctx.Distance[cell] < reached)
            .ThenBy(cell => _ctx.Distance[cell] < reached ? -_ctx.Distance[cell] : _ctx.Distance[cell])
            .ToArray();

        int stride = Math.Max(1, cells.Length / ApartTries);
        for (int i = 0; i < cells.Length; i += stride)
        {
            var area = MeasureArea(cells[i]);
            if (area is not null && !IsNearOther(fight, area.Value.Center, area.Value.Radius) && (fight.Closet is not null || GetSpotsAhead(fight, area.Value.Center, area.Value.Radius).Length > 0))
            {
                return area;
            }
        }

        return null;
    }

    private bool IsNearOther(PlannedFight fight, PointF center, int radius)
    {
        float entry = _ctx.Distance.GetValueOrDefault(_ctx.Layout.Lattice.GetCell(center)) * _ctx.Step - radius;
        return _marked.Any(used => used.Fight != (fight.Region, fight.Wave)
            && MathF.Abs(entry - (_ctx.Distance.GetValueOrDefault(_ctx.Layout.Lattice.GetCell(used.Center)) * _ctx.Step - used.Radius)) < BeatMeasurer.FightReach);
    }

    private bool IsMarked(int region) => _ctx.Plan.FightShares.ContainsKey(_ctx.Plan.Regions[region]);

    private (PointF Center, int Radius)? FindStagedArea(int region, PointF after, int afterRadius)
    {
        float reached = _ctx.Distance.GetValueOrDefault(_ctx.Layout.Lattice.GetCell(after), 0);
        var cells = _ctx.GetRegionCells(_ctx.Plan.Regions[region])
            .Where(cell => _ctx.Distance.TryGetValue(cell, out int walk) && walk > reached && !_end.Contains(cell))
            .OrderBy(cell => _ctx.Distance[cell])
            .ToArray();

        int stride = Math.Max(1, cells.Length / StagedTries);
        for (int i = 0; i < cells.Length; i += stride)
        {
            var area = MeasureArea(cells[i]);
            if (area is not null && area.Value.Center.DistanceTo(after) >= area.Value.Radius + afterRadius)
            {
                return area;
            }
        }

        return null;
    }

    private (PointF Center, int Radius)? FindKeyArea(PlanRegion key)
    {
        var keyCells = _ctx.GetRegionCells(key).ToHashSet();
        int entrance = keyCells.Where(_ctx.Distance.ContainsKey).Select(cell => _ctx.Distance[cell]).DefaultIfEmpty(int.MaxValue).Min();
        foreach (var cell in GetFightCells(key.Phase).Where(cell => _ctx.Distance[cell] < entrance).OrderByDescending(cell => _ctx.Distance[cell]))
        {
            var area = MeasureArea(cell);
            if (area is not null && !keyCells.Any(inside => _ctx.Layout.Lattice.GetCenter(inside).DistanceTo(area.Value.Center) < area.Value.Radius))
            {
                return area;
            }
        }

        return null;
    }

    private (PointF Center, int Radius)? MeasureArea(Cell cell)
    {
        var center = _ctx.Layout.Lattice.GetCenter(cell);
        var near = _ctx.Layout.Cells.Keys
            .Select(other => (Cell: other, Distance: _ctx.Layout.Lattice.GetCenter(other).DistanceTo(center)))
            .Where(pair => pair.Distance < MaxStagedRadius)
            .OrderBy(pair => pair.Distance)
            .ToArray();

        if (near.Any(pair => pair.Cell == _ctx.Start || _end.Contains(pair.Cell)) || !IsCrossed(near.Select(pair => pair.Cell).ToHashSet()))
        {
            return null;
        }

        int low = 1, high = (int)(MaxStagedRadius / StagedRadiusStep);
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (IsCrossed(near.Where(pair => pair.Distance < middle * StagedRadiusStep).Select(pair => pair.Cell).ToHashSet()))
                high = middle;
            else
                low = middle + 1;
        }

        return (center, (int)(low * StagedRadiusStep));
    }

    private bool IsCrossed(HashSet<Cell> blocked)
    {
        var reached = _ctx.Layout.MeasureWalk(_ctx.Start, blocked).Keys;
        var key = _ctx.Plan.KeyRoom;
        return !reached.Any(_end.Contains) || key is not null && !reached.Any(cell => _ctx.Layout.Cells.GetValueOrDefault(cell, -1) == key.Id);
    }

    private bool IsInRoomOf(Cell cell, PointF cannon) =>
        _ctx.Layout.Cells.GetValueOrDefault(cell, -1) == _ctx.Layout.Cells.GetValueOrDefault(_ctx.Layout.Lattice.GetCell(cannon), -2);

    private (Cell Cell, PointF Point)[] GetOffScreenSpots(IReadOnlyList<int> rooms, PointF center, int radius) => rooms
        .SelectMany(room => _ctx.GetFreeCells(_ctx.Plan.Regions[room], inner: true))
        .Select(free => (Cell: free, Point: _ctx.Layout.Lattice.GetCenter(free)))
        .Where(spot => MathF.Abs(spot.Point.X - center.X) >= EncounterModel.Screen.Width / 2 + radius + _ctx.Step || MathF.Abs(spot.Point.Y - center.Y) >= EncounterModel.Screen.Height / 2 + radius + _ctx.Step)
        .OrderBy(spot => spot.Point.DistanceTo(center))
        .ToArray();

    private bool ReleaseFromCloset(PlannedFight fight, PointF center, int radius)
    {
        int closet = fight.Closet!.Value;
        var link = _ctx.Plan.Links.FirstOrDefault(link => link.To == closet);
        if (link is null || !_spawnWalls.TryGetValue(_ctx.Layout.LinkEdges[link.Id][0], out int wallIndex))
        {
            return false;
        }

        var edge = _ctx.Layout.LinkEdges[link.Id][0];
        float margin = fight.Groups.SelectMany(group => group).Max(GetHalfSize);
        var spots = _ctx.GetRegionCells(_ctx.Plan.Regions[closet])
            .SelectMany(cell => SpotShares.SelectMany(u => SpotShares.Select(v => _ctx.Layout.Lattice.ToWorld(cell.U + u, cell.V + v))))
            .Where(spot => !_ctx.IsInWall(spot, margin))
            .OrderBy(spot => spot.DistanceTo(GetMiddle(edge)))
            .ToArray();

        if (spots.Length == 0)
        {
            return false;
        }

        for (int i = 0; i < fight.Groups.Count; i++)
        {
            var point = spots[i % spots.Length];
            _spawners.Add(point);
            _ctx.Map.Add(KnownObject.Spawner, point.X, point.Y, 0, 0, SpawnerProgram.Create(fight.Groups[i], new TriggerArea(Point.Truncate(center), radius), [center]).ToPayload(), Army.Monsters, unique: false,
                source: SpriteSource.Model);
        }

        // Break the wall when the player enters the trigger
        var wall = new SpawnerProgram
        {
            Actions = [new StackAction((int)ActionCode.StopStack, 0, 0, 0), new StackAction(15, 0, 0, 0), new StackAction((int)ActionCode.FlagmanTrigger, (int)center.X, (int)center.Y, radius)],
            Trailer = new byte[4]
        };
        _ctx.Map.Sprites[wallIndex] = _ctx.Map.Sprites[wallIndex] with { Payload = wall.ToPayload() };
        return true;
    }

    private PointF GetMiddle(EdgeKey edge)
    {
        var (a, b) = edge.Cells;
        var (first, second) = (_ctx.Layout.Lattice.GetCenter(a), _ctx.Layout.Lattice.GetCenter(b));
        return new PointF((first.X + second.X) / 2, (first.Y + second.Y) / 2);
    }
}
