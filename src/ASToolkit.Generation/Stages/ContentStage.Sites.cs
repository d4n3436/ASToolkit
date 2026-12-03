using System.Drawing;
using System.Numerics;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Placement;
using ASToolkit.Generation.Structure;
using EdgeKind = ASToolkit.Generation.Model.EdgeKind;

namespace ASToolkit.Generation.Stages;

internal sealed partial class ContentStage
{
    private const int SiteCells = 96;
    private const int CellsPerSite = 120;
    private const int HoleGap = 3;
    private const int HoleFrontDepth = 5;
    private const int HoleCornerGap = 2;
    private const int MinHoleWallRun = 6;
    private const int MinHoleRoomWidth = 4;
    private const float ChargeSiteGap = 588;
    private const float SiteFrontClearance = 57;
    private const int MaxDeathDepth = 3;
    private const float CannonWalk = 3600;
    private const float CannonClearance = 180;
    private const float CannonLatest = 0.75f;
    private const float CannonNearEnd = 0.3f;
    private const float CannonEnd = 0.6f;
    private const float FarEnd = 0.85f;
    private const float KillZoneDistance = 1000;
    private const float GateClearance = 77;
    private const float SiteClearance = 111;
    private const float BasementSiteClearance = 20;
    private const float GeneratorClearance = 25;
    private const float LaneClearance = 100;
    private const float LaneStep = 40;
    private static readonly float[] RingSteps = [-1, -0.5f, 0, 0.5f, 1];
    private static readonly Vector2 BreakerOffset = new(-8, 3);
    private static readonly SceneGrammar Grammar = SceneGrammar.Default;

    private readonly Dictionary<GridEdge, Room> _holes = [];
    private readonly List<PlannedSite> _planned = [];
    private readonly List<StoodSite> _sites = [];
    private Vector2? _cannon;
    private Vector2 _cannonFar;
    private int _cannonHall;
    private Angle _cannonDirection;
    private BreakerSpot? _breaker;
    private HashSet<KnownObject> _unitLeavingGenerators = [];

    public IReadOnlyCollection<GridEdge> Holes => _holes.Keys;

    private int GetWidth(Room room)
    {
        var cells = _roomCells[room.Id];
        return Math.Min(cells.Max(cell => cell.X) - cells.Min(cell => cell.X), cells.Max(cell => cell.Y) - cells.Min(cell => cell.Y)) + 1;
    }

    private Vector2 GetHoleSite(GridEdge edge) => _structure.Grid.GetPiecePosition(edge) + new Vector2(Grammar.Site.X * (edge.IsSlash ? 1 : -1), Grammar.Site.Y);

    private bool IsDropClear(Vector2 point) => _occupancy.IsDropClear(KnownObject.DynamiteSite, point);

    private void PlanSites()
    {
        _unitLeavingGenerators = Enumerable.Sequence((int)KnownObject.EndlessGenerator1, (int)KnownObject.RedEndlessGenerator6, 1)
            .Select(id => (KnownObject)id)
            .Where(id => !_objects.Contains(id) || HasDeathUnit(_objects[id].Children[0], 0))
            .ToHashSet();

        int count = _brief.DynamiteSites;
        bool isBasement = _structure.Grid.IsBasement;
        var rooms = GetFightRooms().Where(room => (room.Role & (RoomRole.Key | RoomRole.Trigger)) == 0 && (isBasement ? GetWidth(room) >= MinHoleRoomWidth : _roomCells[room.Id].Length >= SiteCells)).ToArray();
        var lockedRooms = rooms.Where(room => room.Role.HasFlag(RoomRole.LockedSite)).ToArray();
        int lockedSites = lockedRooms.Length == 0 ? 0 : Math.Max(1, (int)MathF.Round(count / 3f));
        var inLocked = Enumerable.Range(0, lockedSites)
            .Select(index => (index + 1) * count / (lockedSites + 1))
            .ToHashSet();

        float[] targets = Enumerable.Range(0, count)
            .Select(_ => _model.Economy.SitePositions[_rng.Next(_model.Economy.SitePositions.Count)])
            .Order()
            .ToArray();

        for (int i = 0; i < count; i++)
        {
            var candidates = (inLocked.Contains(i) ? lockedRooms : rooms)
                .OrderBy(room => Math.Abs(GetProgress(room) - targets[i]))
                .ThenBy(room => room.Id)
                .ToArray();

            if (isBasement)
            {
                if (!TryReserveHole(candidates))
                {
                    _level.Fail("A dynamite site has no far wall for its monster hole.");
                    return;
                }

                continue;
            }

            var open = candidates.Where(room => _planned.Count(other => other.Room == room) < Math.Max(1, _roomCells[room.Id].Length / CellsPerSite)).ToArray();
            if (open.Length > 0)
            {
                _planned.Add(new PlannedSite(open[0], open.Skip(1).Select(room => room.Id).ToArray()));
            }
        }
    }

    private bool TryReserveHole(ReadOnlySpan<Room> candidates)
    {
        foreach (var room in candidates)
        {
            var wall = FindHoleWall(room);
            if (wall is null)
                continue;

            _holes[wall.Value] = room;
            return true;
        }

        return false;
    }

    private GridEdge? FindHoleWall(Room room)
    {
        var cells = _roomCells[room.Id].ToHashSet();

        var taken = _holes.Keys.SelectMany(hole => StructureBuilder.GetHoleAlcove(hole)).ToHashSet();
        var walls = cells
            .SelectMany(cell => Enumerable.Range(0, 4).Select(side => GridEdge.Of(cell, side)))
            .Distinct()
            .Where(edge => IsHoleWall(edge) && IsHoleWall(edge.MoveAlong(edge.IsSlash ? 1 : -1)) && Enumerable.Range(1, HoleCornerGap).All(step => IsHoleWall(edge.MoveAlong(edge.IsSlash ? -step : step))) && MeasureWallRun(edge) >= MinHoleWallRun)
            .Where(edge => _holes.Keys.All(other => !other.IsNear(edge, HoleGap)) && _structure.FakeDoors.Keys.All(door => !door.IsNear(edge, HoleGap))
                && IsDropClear(GetHoleSite(edge)) && !_occupancy.IsInDoorFront(GetHoleSite(edge), 0.5f * GetSize(KnownObject.DynamiteSite))
                && HasOpenFront(edge) && StructureBuilder.GetHoleAlcove(edge, 1).All(cell => !_structure.Cells.ContainsKey(cell) && !taken.Contains(cell)))
            .OrderBy(edge => edge.Axis)
            .ThenBy(edge => edge.At.X)
            .ThenBy(edge => edge.At.Y)
            .ToArray();

        return walls.Length == 0 ? null : walls[_rng.Next(walls.Length)];

        int MeasureWallRun(GridEdge edge)
        {
            int run = 1;
            for (int step = 1; IsHoleWall(edge.MoveAlong(step)); step++)
            {
                run++;
            }

            for (int step = 1; IsHoleWall(edge.MoveAlong(-step)); step++)
            {
                run++;
            }

            return run;
        }

        bool HasOpenFront(GridEdge edge)
        {
            var (floor, along, inward) = edge.IsSlash ? (edge.Second, new Size(1, 0), new Size(0, 1)) : (edge.First, new Size(0, 1), new Size(-1, 0));
            for (int offset = -1; offset <= 1; offset++)
            {
                var cell = floor + along * offset;
                for (int depth = 1; depth < HoleFrontDepth; depth++)
                {
                    var next = cell + inward;
                    if (!cells.Contains(next) || _structure.Edges.ContainsKey(GridEdge.Between(cell, next)))
                    {
                        return false;
                    }

                    cell = next;
                }
            }

            return true;
        }

        bool IsHoleWall(GridEdge edge)
        {
            var (floor, outside) = edge.IsSlash ? (edge.Second, edge.First) : (edge.First, edge.Second);
            return _structure.Edges.GetValueOrDefault(edge, EdgeKind.Doorway) == EdgeKind.Wall && cells.Contains(floor) && _occupancy.Distance.ContainsKey(floor) && !_structure.Cells.ContainsKey(outside);
        }
    }

    private float GetSize(KnownObject id) => MathF.Max(_objects.GetValueOrDefault(id).Size.X, _objects.GetValueOrDefault(id).Size.Y);

    private void PlaceSites()
    {
        int left = _holes.Count;
        int generators = Budget.EndlessGenerators;
        foreach (var (edge, room) in _holes.OrderBy(pair => pair.Key.Axis).ThenBy(pair => pair.Key.At.X).ThenBy(pair => pair.Key.At.Y))
        {
            var hole = GetHoleSite(edge);
            _placer.CommitObject(KnownObject.DynamiteSite, hole, 0, default(Angle), default, null);
            _sites.Add(new StoodSite(hole, room));
            int builds = (generators + left - 1) / left--;
            generators -= builds;
            if (builds <= 0)
            {
                continue;
            }

            var target = _level.Rooms.Where(other => (other.Role & (RoomRole.Key | RoomRole.GateRoom)) != 0 && other.Phase == room.Phase - 1 && _roomCells.ContainsKey(other.Id)).MaxBy(GetProgress) ?? room;
            var link = _flow.Links.FirstOrDefault(other => other.To == target.Id);
            var trigger = GetCenter(link is null ? _roomCells[target.Id][0] : link.Door.GetEdges().Select(doorEdge => _structure.Cells.GetValueOrDefault(doorEdge.First, -1) == target.Id ? doorEdge.First : doorEdge.Second).First());
            var program = SpawnerProgram.Create(Enumerable.Range(0, builds).Select(_ => Grammar.DrawEndlessGenerator(_rng, _brief.Level, _unitLeavingGenerators)), new TriggerArea(Point.Truncate(new PointF(trigger)), (int)Grammar.TriggerRadius), []);
            var piece = _structure.Grid.GetPiecePosition(edge);
            _structure.Writer.Add(KnownObject.Spawner, piece + new Vector2(Grammar.Spawner.X * (edge.IsSlash ? 1 : -1), Grammar.Spawner.Y), Grammar.SpawnerZ, default, false, program.ToPayload(), Army.Monsters);
        }
    }

    private void StandFloorSites(IEnumerable<PlannedSite> planned)
    {
        foreach ((var room, int[] fallbacks) in planned)
        {
            var spot = fallbacks
                .Prepend(room.Id)
                .Select(id => _roomCells[id])
                .Select(cells => cells.Select(GetCenter).Where(point => IsDropClear(point) && HasClearFront(point) && !_occupancy.IsInDoorFront(point, 0.5f * GetSize(KnownObject.DynamiteSite)) && _sites.TrueForAll(other => Vector2.Distance(other.Point, point) >= Occupancy.SiteGap))
                    .OrderBy(point => Vector2.Distance(point, GetCenter(cells[cells.Length / 2]))).Cast<Vector2?>().FirstOrDefault())
                .FirstOrDefault(point => point is not null);

            if (spot is not null)
            {
                _placer.CommitObject(KnownObject.DynamiteSite, spot.Value, 0, default(Angle), default, null);
                _sites.Add(new StoodSite(spot.Value, room));
            }
        }
    }

    private bool HasClearFront(Vector2 site) => !_structure.Writer.Sprites.Any(sprite => sprite.Id.Family is not (null or PieceFamily.Site or PieceFamily.Generator) && sprite.Id != KnownObject.TeleportPad && sprite.Position.Z < 5
        && sprite.Position.Y > site.Y && Vector2.Distance(site, sprite.Position.AsVector2()) < SiteFrontClearance);

    private bool HasDeathUnit(int id, int depth)
    {
        if (!_objects.Contains((KnownObject)id))
        {
            return false;
        }

        ref readonly var gameObject = ref _objects[(KnownObject)id];

        foreach (var death in new[] { SpriteAnimation.Death, SpriteAnimation.Death2 })
        {
            int child = gameObject.Children[(int)death];
            if (child != 0 && _objects.Contains((KnownObject)child) && (_objects[(KnownObject)child].SpriteType.HasFlag(SpriteType.Unit) || depth < MaxDeathDepth && HasDeathUnit(child, depth + 1)))
            {
                return true;
            }
        }

        return false;
    }

    private void PlaceBreaker()
    {
        var reserved = _level.BreakerWall;
        if (reserved is null)
        {
            return;
        }

        int scale = _level.Grid.UnitCells;
        var pick = reserved.Value.ScaleCoordinates(scale).MoveAlong(_rng.Next(scale));
        _structure.Writer.Add(KnownObject.BreakerOff, _structure.Grid.GetPiecePosition(pick) + BreakerOffset, 0, default, false);
        _occupancy.Taken.Add(pick.First);
        _occupancy.AddSwitch(_structure.Grid.GetPiecePosition(pick) + BreakerOffset);
        _breaker = new BreakerSpot(_structure.Cells.GetValueOrDefault(pick.First, -1), _structure.Grid.GetPiecePosition(pick) + BreakerOffset);
        var trigger = FindRoom(RoomRole.Trigger);
        _script.DoorsOpen = trigger is not null;
        if (trigger is not null)
        {
            _script.Blackout = CreateBlackout(trigger);
        }
    }

    private void PlaceCharges()
    {
        var keys = _level.Rooms.Where(room => (room.Role & (RoomRole.Key | RoomRole.GateRoom)) != 0 && _roomCells.ContainsKey(room.Id)).ToArray();
        bool startBatch = _rng.NextSingle() < _model.Economy.StartBatchShare;
        var startRoom = _level[_flow.Start];
        var sites = _sites.ToArray();
        foreach (var batch in sites.GroupBy(site => _structure.Cells.TryGetValue(_structure.Grid.GetCell(site.Point), out int room) ? _level[room].Phase : site.Room.Phase))
        {
            var key = keys.Where(room => room.Phase == batch.Key - 1).MaxBy(GetProgress);
            var first = batch.MinBy(site => _occupancy.Distance.GetValueOrDefault(_structure.Grid.GetCell(site.Point)));
            var firstCell = _structure.Grid.GetCell(first.Point);
            int reach = _occupancy.Distance.GetValueOrDefault(firstCell);
            var start = GetFree(startRoom);
            var nearest = _occupancy.Distance
                .Where(pair => pair.Value <= reach && _occupancy.IsFree(pair.Key))
                .OrderBy(pair => pair.Value)
                .Select(pair => pair.Key)
                .ToArray();

            float target = reach - _model.Economy.ChargeLead * _occupancy.RouteLength;
            var before = _level.Rooms
                .Where(room => _roomCells.ContainsKey(room.Id) && room.Phase <= batch.Key && _roomCells[room.Id].All(other => _occupancy.Distance.GetValueOrDefault(other) < reach))
                .Select(room => room.Id)
                .Append(_structure.Cells.GetValueOrDefault(firstCell, -1))
                .ToHashSet();

            var walk = _occupancy
                .TraceWalk(firstCell)
                .SkipWhile(cell => _occupancy.Distance[cell] > target)
                .Where(cell => _occupancy.IsFree(cell) && _structure.Cells.TryGetValue(cell, out int room) && before.Contains(room) && _level[room].Phase <= batch.Key)
                .ToArray();

            var earlier = _occupancy.Distance
                .Where(pair => pair.Value <= reach && !_occupancy.Taken.Contains(pair.Key))
                .OrderBy(pair => pair.Value)
                .Select(pair => pair.Key)
                .ToArray();

            var options = key is not null || startBatch && batch.Key == 0 ? new[] { GetFree(key ?? startRoom), walk, start, nearest, earlier } : [walk, start, nearest, earlier];
            for (int left = batch.Count(); left > 0;)
            {
                var spot = FindChargeSpot(options, sites, ChargeSiteGap) ?? FindChargeSpot(options, sites, 0);
                if (spot is null)
                {
                    _level.Fail($"Could not place the charges of level {_brief.Number}.");
                    return;
                }

                left -= PlaceChargeCluster(spot.Value, left, sites);
            }
        }
    }

    private int PlaceChargeCluster(Point origin, int count, StoodSite[] sites)
    {
        var room = GetFree(_level[_structure.Cells[origin]])
            .Where(cell => _occupancy.FindSpot(cell, _rng) is not null && sites.All(site => Vector2.Distance(GetCenter(cell), site.Point) >= ChargeSiteGap))
            .Prepend(origin)
            .Distinct()
            .ToArray();

        var cluster = room
            .OrderBy(cell => (cell.X - origin.X) * (cell.X - origin.X) + (cell.Y - origin.Y) * (cell.Y - origin.Y))
            .Take(count)
            .ToArray();

        int placed = 0;
        foreach (var cell in cluster)
        {
            if (_placer.TryPlace(KnownObject.Dynamite, _placer.GetSpots([cell]), out _, default(Angle), shouldTake: false) || _placer.TryPlace(KnownObject.Dynamite, _placer.GetSpots(room), out _, default(Angle), shouldTake: false))
            {
                placed++;
            }
        }

        _occupancy.Taken.UnionWith(cluster);
        _occupancy.ReserveCells(cluster);
        return placed;
    }

    private Point? FindChargeSpot(Point[][] options, StoodSite[] sites, float siteGap) => options
        .Select(cells => cells.Where(cell => !_occupancy.Taken.Contains(cell) && _occupancy.FindSpot(cell, _rng) is not null && sites.All(site => Vector2.Distance(GetCenter(cell), site.Point) >= siteGap)).ToArray())
        .Select(free => free.Where(_occupancy.IsClearAround).Concat(free).Cast<Point?>().FirstOrDefault())
        .FirstOrDefault(found => found is not null);

    private void PlaceCannons()
    {
        if (_brief.MountedCannons == 0)
        {
            return;
        }

        var arena = FindRoom(RoomRole.Arena);
        var halls = GetFightRooms()
            .Union(arena is null ? [] : [arena])
            .Where(room => room == arena || GetProgress(room) is >= 0.15f and <= 0.8f)
            .OrderByDescending(room => room == arena)
            .ThenByDescending(room => _roomCells[room.Id].Any(cell => _occupancy.Distance.GetValueOrDefault(cell) * _structure.Grid.CellSide >= CannonWalk))
            .ThenByDescending(room => _roomCells[room.Id].Length)
            .ToArray();

        foreach (bool isStrict in new[] { true, false })
        {
            float clear = isStrict ? CannonClearance : CannonClearance / 2;
            foreach (var hall in halls)
            {
                var axis = new HallAxis(_structure.Grid, _roomCells[hall.Id], _occupancy.Distance);
                var far = axis.GetFarPoint(FarEnd);
                var cells = GetFree(hall, true).Where(cell => _occupancy.Distance.GetValueOrDefault(cell) * _structure.Grid.CellSide >= CannonWalk && (hall == arena || _occupancy.GetProgress(cell) <= CannonLatest) && (!isStrict || axis.GetEntryShare(cell) >= CannonNearEnd)).ToArray();
                _rng.Shuffle(cells);
                foreach (var cell in cells.OrderBy(cell => _occupancy.GetClearance(GetCenter(cell))).ThenBy(cell => MathF.Abs(axis.GetEntryShare(cell) - CannonEnd)))
                {
                    var point = GetCenter(cell);
                    var ring = RingSteps.SelectMany(dx => RingSteps.Select(dy => point + new Vector2(dx * clear, dy * clear * 0.7f))).ToArray();
                    if (isStrict && Vector2.Distance(point, far) < KillZoneDistance || !ring.All(spot => _structure.Cells.ContainsKey(_structure.Grid.GetCell(spot)) && _occupancy.IsFree(_structure.Grid.GetCell(spot)) && !_occupancy.IsInWall(spot, 8)))
                    {
                        continue;
                    }

                    var facing = _rng.Next(2) == 0 ? Angle.North : Angle.South;
                    _placer.CommitObject(KnownObject.MountedCannon, point, 0, facing, default, null);
                    _occupancy.Taken.UnionWith(ring.Select(_structure.Grid.GetCell));
                    (_cannon, _cannonFar, _cannonHall, _cannonDirection) = (point, far, hall.Id, facing);
                    return;
                }
            }
        }
    }

    private void ReserveSiteSpots()
    {
        var spots = _structure.Writer.Sprites
            .Where(sprite => sprite.Id is KnownObject.DynamiteSite or KnownObject.TeleportPad or KnownObject.Generator)
            .Select(sprite => (Center: sprite.Position.AsVector2(), Reach: sprite.Id == KnownObject.Generator ? GeneratorClearance : _structure.Grid.IsBasement ? BasementSiteClearance : SiteClearance))
            .ToList();

        if (_cannon is not null)
        {
            var from = _cannon.Value;
            int steps = (int)(Vector2.Distance(from, _cannonFar) / LaneStep);
            for (int step = 0; step <= steps; step++)
            {
                spots.Add((Vector2.Lerp(from, _cannonFar, step / (float)Math.Max(1, steps)), LaneClearance));
            }
        }

        var own = spots.Select(spot => _structure.Grid.GetCell(spot.Center)).ToArray();
        _occupancy.ReserveCells(_structure.Cells.Keys.Where(cell => spots.Any(spot => Vector2.DistanceSquared(GetCenter(cell), spot.Center) <= spot.Reach * spot.Reach)).Concat(own));
        foreach ((var center, float reach) in spots)
        {
            _occupancy.KeepClear(center, reach);
        }
    }
}
