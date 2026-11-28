using System.Collections.Frozen;
using System.Drawing;
using ASToolkit.Formats;
using ASToolkit.Generation.Campaign;
using ASToolkit.Generation.Dressing;
using ASToolkit.Generation.Geometry;
using ASToolkit.Generation.Layout;
using ASToolkit.Generation.Output;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Reference;
using ASToolkit.Analysis.Scripting;
using ASToolkit.Core;

namespace ASToolkit.Generation.Content;

internal sealed class ScenePlanner
{
    private const float CannonWalk = 3600;
    private const float CannonClearance = 180;
    private const float CannonLatest = 0.75f;
    private const float CannonNearEnd = 0.3f;
    private const float CannonEnd = 0.6f;
    private const float FarEnd = 0.85f;
    private const float KillZoneDistance = 1000;
    private const float BlastReach = 100;
    private const int SiteCells = 96;
    private const int CellsPerSite = 120;
    private const int HoleGap = 3;
    private const int MinHoleRoomWidth = 4;
    private const int MaxDeathDepth = 3;
    private static readonly float[] RingSteps = [-1, -0.5f, 0, 0.5f, 1];

    private readonly Random _rng;
    private readonly LevelBrief _brief;
    private readonly LayoutPlan _plan;
    private readonly FineLayout _layout;
    private readonly SceneGrammar _grammar;
    private readonly WallClearanceTable _clearance;
    private readonly ObjectTable _objects;
    private readonly FrozenSet<KnownObject> _unitLeavingGenerators;
    private Dictionary<Cell, int> _walk = [];
    private int _walkLength = 1;

    public ScenePlanner(Random rng, LevelBrief brief, LayoutPlan plan, FineLayout layout, SceneGrammar grammar, WallClearanceTable clearance, ObjectTable objects)
    {
        _clearance = clearance;
        _objects = objects;
        _rng = rng;
        _brief = brief;
        _plan = plan;
        _layout = layout;
        _grammar = grammar;

        // Used to keep a hole's alcove free of units that die into units
        _unitLeavingGenerators = Enumerable.Sequence((int)KnownObject.EndlessGenerator1, (int)KnownObject.RedEndlessGenerator6, 1)
            .Select(id => (KnownObject)id)
            .Where(id => !LeavesNoUnit(id))
            .ToFrozenSet();
    }

    public SitePlan PlanSites(int count, EconomyModel economy, Cell start, IReadOnlyDictionary<EdgeKey, EdgeKind> visibleEdges)
    {
        _walk = _layout.MeasureWalk(start, new HashSet<Cell>());
        _walkLength = Math.Max(1, _walk.Values.DefaultIfEmpty(0).Max());
        bool basement = _plan.Settings.WallSet == WallSet.Basement;
        var doorways = _layout.GetDoorwaySpans(_plan);
        float siteHalf = _objects.TryFind(KnownObject.DynamiteSite, out var site) ? 0.5f * MathF.Max(site.Size.X, site.Size.Y) : 0;
        var rooms = _plan.Regions
            .Where(region => region.Kind is RegionKind.Station or RegionKind.SideRoom && region != _plan.KeyRoom && region != _plan.TriggerRoom
                && _plan.HoldsFights(region) && (basement ? GetWidth(region) >= MinHoleRoomWidth : _layout.GetRegionCells(region.Id).Count >= SiteCells))
            .ToArray();

        var lockedRooms = rooms.Where(_plan.LockedSiteRooms.Contains).ToArray();
        int lockedSites = lockedRooms.Length == 0 ? 0 : Math.Max(1, (int)MathF.Round(count / 3f));
        var inLocked = Enumerable.Range(0, lockedSites).Select(index => (index + 1) * count / (lockedSites + 1)).ToHashSet();
        float[] targets = Enumerable.Range(0, count).Select(_ => economy.SitePositions.Value[_rng.Next(economy.SitePositions.Value.Count)]).Order().ToArray();
        var plan = new SitePlan([], []);
        for (int i = 0; i < count; i++)
        {
            var candidates = (inLocked.Contains(i) ? lockedRooms : rooms)
                .OrderBy(room => Math.Abs(GetProgress(room) - targets[i]))
                .ThenBy(room => room.Id)
                .ToArray();

            if (basement)
            {
                var hole = candidates.Select(room => new { Room = room, Wall = FindHoleWall(room) }).FirstOrDefault(pair => pair.Wall is not null);
                if (hole is not null)
                {
                    plan.Holes[hole.Wall!.Value] = hole.Room;
                }
            }
            else
            {
                var open = candidates.Where(room => plan.Sites.Count(other => other.Room == room) < Math.Max(1, _layout.GetRegionCells(room.Id).Count / CellsPerSite)).ToArray();
                if (open.Length > 0)
                {
                    plan.Sites.Add(new PlannedSite(open[0], open.Skip(1).Select(room => room.Id).ToArray()));
                }
            }
        }

        return plan;

        EdgeKey? FindHoleWall(PlanRegion room)
        {
            var cells = _layout.GetRegionCells(room.Id).ToHashSet();
            var walls = visibleEdges.Keys
                .Where(edge => IsHoleWall(edge) && IsHoleWall(StructureBuilder.GetPreviousEdge(edge)) && IsHoleWall(edge.Axis == 'v' ? new EdgeKey('v', edge.A + 1, edge.B) : new EdgeKey('u', edge.A, edge.B + 1)))
                .Where(edge => plan.Holes.Keys.All(other => other.Axis != edge.Axis || Math.Abs(other.A - edge.A) + Math.Abs(other.B - edge.B) > HoleGap)
                               && KeepsDrop(GetHoleSite(edge))
                               && !doorways.Any(doorway => LevelOccupancy.IsInDoorFront(doorway, GetHoleSite(edge), siteHalf))
                               && HasRoomForAlcove(edge))
                .OrderBy(edge => edge.Axis)
                .ThenBy(edge => edge.A)
                .ThenBy(edge => edge.B)
                .ToArray();

            return walls.Length == 0 ? null : walls[_rng.Next(walls.Length)];

            bool HasRoomForAlcove(EdgeKey edge)
            {
                var taken = plan.Holes.Keys.SelectMany(StructureBuilder.GetHoleAlcove).ToHashSet();
                return StructureBuilder.GetHoleAlcove(edge, 1).All(cell => !_layout.Cells.ContainsKey(cell) && !taken.Contains(cell));
            }

            bool IsHoleWall(EdgeKey edge)
            {
                var (first, second) = edge.Cells;
                var (floor, outside) = edge.Axis == 'v' ? (second, first) : (first, second);
                return visibleEdges.GetValueOrDefault(edge) == EdgeKind.Wall && cells.Contains(floor) && _walk.ContainsKey(floor) && !_layout.Cells.ContainsKey(outside);
            }
        }
    }

    public PlacedCannon? PlaceCannon(PlacementContext ctx, LevelBudget budget)
    {
        if (budget.MountedCannons == 0)
        {
            return null;
        }

        var halls = _plan.Stations
            .Union(_plan.ArenaRoom is null ? [] : [_plan.ArenaRoom])
            .Where(station => station == _plan.ArenaRoom || ctx.GetProgress(station) is >= 0.15f and <= 0.8f)
            .OrderByDescending(station => station == _plan.ArenaRoom)
            .ThenByDescending(station => ctx.GetRegionCells(station).Any(cell => ctx.Distance.GetValueOrDefault(cell) * ctx.Step >= CannonWalk))
            .ThenByDescending(station => ctx.GetRegionCells(station).Count)
            .ToArray();

        foreach (bool strict in new[] { true, false })
        {
            float clear = strict ? CannonClearance : CannonClearance / 2;
            foreach (var hall in halls)
            {
                var axis = HallAxis.Measure(ctx, hall);
                var far = axis.GetFarPoint(FarEnd);
                var cells = ctx.GetFreeCells(hall, inner: true)
                    .Where(cell => ctx.Distance.GetValueOrDefault(cell) * ctx.Step >= CannonWalk && (hall == _plan.ArenaRoom || ctx.GetProgress(cell) <= CannonLatest) && (!strict || axis.GetEntryShare(cell) >= CannonNearEnd))
                    .ToArray();

                _rng.Shuffle(cells);
                foreach (var cell in cells.OrderBy(cell => _layout.Edges.MeasureClearance(cell.U + 0.5f, cell.V + 0.5f)).ThenBy(cell => MathF.Abs(axis.GetEntryShare(cell) - CannonEnd)))
                {
                    var point = _layout.Lattice.GetCenter(cell);
                    var ring = RingSteps.SelectMany(dx => RingSteps.Select(dy => new PointF(point.X + dx * clear, point.Y + dy * clear * 0.7f))).ToArray();
                    if (strict && point.DistanceTo(far) < KillZoneDistance
                        || !ring.All(spot => _layout.Cells.ContainsKey(GetCell(spot)) && ctx.IsFree(GetCell(spot)) && !ctx.IsInWall(spot, 8)))
                    {
                        continue;
                    }

                    var dir = _rng.Next(2) == 0 ? Angle.North : Angle.South;
                    ctx.Map.Add(KnownObject.MountedCannon, point.X, point.Y, 0, dir, unique: false);
                    ctx.Occupancy.Add(KnownObject.MountedCannon, point, 0);
                    ctx.Taken.UnionWith(ring.Select(GetCell));
                    return new PlacedCannon(hall, point, dir, far);
                }
            }
        }

        return null;
    }

    public SceneRequest[] GetRequests(SitePlan sites, BreakerSpot? breaker, PlacedCannon? cannon, float generatorsPerRoom)
    {
        var requests = new List<SceneRequest>();
        if (_plan is { Gate: GateKind.Fences, KeyRoom: not null })
        {
            var rooms = _plan.GeneratorRooms.Count > 0 ? _plan.GeneratorRooms.ToArray() : [_plan.KeyRoom];
            int count = Math.Max(rooms.Length, (int)MathF.Round(rooms.Length * generatorsPerRoom));
            requests.AddRange(Enumerable.Range(0, count).Select(index => new SceneRequest(rooms[index % rooms.Length].Id, KnownObject.Generator, null, 0, [])));
        }

        if (_plan.Settings.WallSet == WallSet.Concrete)
        {
            var big = _plan.Regions
                .Where(region => region.Kind is RegionKind.Station or RegionKind.SideRoom && _layout.GetRegionCells(region.Id).Count >= _grammar.RackCells)
                .ToArray();

            _rng.Shuffle(big);
            requests.AddRange(big.Take(_grammar.Racks[_rng.Next(_grammar.Racks.Length)]).Select(room => new SceneRequest(room.Id, KnownObject.Missile, null, 0, [])));
            requests.AddRange(sites.Sites.Select(site => new SceneRequest(site.Room.Id, KnownObject.DynamiteSite, null, 0, site.Fallbacks)));
        }

        int breakerRoom = breaker is null ? -1 : _layout.Cells.GetValueOrDefault(new Cell(breaker.Wall.A - 1, breaker.Wall.B), -1);
        if (breakerRoom >= 0)
        {
            requests.Add(new SceneRequest(breakerRoom, KnownObject.BreakerOff, breaker!.Position, 0, []));
        }

        if (cannon is not null)
        {
            requests.Add(new SceneRequest(cannon.Hall.Id, KnownObject.MountedCannon, cannon.Point, cannon.Direction, []));
        }

        return requests.ToArray();
    }

    public void StandBasementSites(MapBuilder map, SitePlan sites, int generators)
    {
        if (_plan.Settings.WallSet == WallSet.Basement)
        {
            var stood = GetHoleSites(sites).ToList();
            foreach (var site in sites.Sites)
            {
                var spot = site.Fallbacks
                    .Prepend(site.Room.Id)
                    .Select(room => _layout.GetRegionCells(room))
                    .Select(cells => cells.Select(_layout.Lattice.GetCenter).Where(point => KeepsDrop(point) && HasClearFront(map, point) && stood.All(other => other.DistanceTo(point) >= LevelOccupancy.SiteGap))
                        .OrderBy(point => point.DistanceTo(_layout.Lattice.GetCenter(cells[cells.Count / 2]))).FirstOrDefault())
                    .FirstOrDefault(point => !point.IsEmpty);

                if (!spot.IsEmpty)
                {
                    map.Add(KnownObject.DynamiteSite, spot.X, spot.Y, unique: false);
                    stood.Add(spot);
                }
            }
        }

        int left = sites.Holes.Count;
        foreach (var (edge, room) in sites.Holes)
        {
            ((float hx, float hy), bool slash) = StructureBuilder.GetBasementPosition(_layout.Lattice, edge);
            int side = slash ? 1 : -1;
            var hole = GetHoleSite(edge);
            map.Add(KnownObject.DynamiteSite, hole.X, hole.Y, unique: false);
            int builds = (generators + left - 1) / left--;
            generators -= builds;
            if (builds <= 0)
                continue;
            
            var trigger = GetSiteTrigger(room);
            var program = SpawnerProgram.Create(Enumerable.Range(0, builds).Select(_ => _grammar.DrawEndlessGenerator(_rng, _brief.Level, _unitLeavingGenerators)), new TriggerArea(Point.Truncate(trigger), (int)_grammar.TriggerRadius), []);
            map.Add(KnownObject.Spawner, hx + _grammar.Spawner.X * side, hy + _grammar.Spawner.Y, _grammar.SpawnerZ, 0, program.ToPayload(), Army.Monsters, unique: false);
        }
    }

    public void StackEndlessGenerators(MapBuilder map, int generators)
    {
        var pads = map.Sprites.Where(sprite => sprite.Id == KnownObject.TeleportPad).Select(sprite => new PointF(sprite.Position.X, sprite.Position.Y)).ToArray();
        foreach (var site in map.Sprites.Where(sprite => sprite.Id == KnownObject.DynamiteSite).Select(sprite => new PointF(sprite.Position.X, sprite.Position.Y)).ToArray())
        {
            var near = pads.Where(pad => pad.DistanceTo(site) < BlastReach - _grammar.GeneratorRise[1]).ToArray();
            if (generators <= 0 || near.Length == 0)
            {
                continue;
            }

            var pad = near.MinBy(pad => pad.DistanceTo(site));
            for (int count = Math.Min(generators, _rng.Next(_grammar.GeneratorBatch[0], _grammar.GeneratorBatch[1] + 1)); count > 0; count--, generators--)
            {
                float rise = _grammar.GeneratorRise[0] + _rng.NextSingle() * (_grammar.GeneratorRise[1] - _grammar.GeneratorRise[0]);
                map.Add(_grammar.DrawEndlessGenerator(_rng, _brief.Level, FrozenSet<KnownObject>.Empty), pad.X + _grammar.GeneratorJitter * (2 * _rng.NextSingle() - 1), pad.Y - rise, 0, 0, new byte[8], Army.Monsters, unique: false);
            }
        }
    }

    private bool LeavesNoUnit(KnownObject generator) => _objects.TryFind(generator, out var obj) && !LeavesUnit(obj.Children[0], 0);

    private bool LeavesUnit(int id, int depth)
    {
        if (!_objects.TryFind((KnownObject)id, out var obj))
        {
            return false;
        }

        foreach (var death in new[] { SpriteAnimation.Death, SpriteAnimation.Death2 })
        {
            int child = obj.Children[(int)death];
            if (child != 0 && _objects.TryFind((KnownObject)child, out var left)
                && (left.SpriteType.HasFlag(SpriteType.Unit) || depth < MaxDeathDepth && LeavesUnit(child, depth + 1)))
            {
                return true;
            }
        }

        return false;
    }

    private PointF GetHoleSite(EdgeKey edge)
    {
        ((float x, float y), bool slash) = StructureBuilder.GetBasementPosition(_layout.Lattice, edge);
        return new PointF(x + _grammar.Site.X * (slash ? 1 : -1), y + _grammar.Site.Y);
    }

    private bool KeepsDrop(PointF point) => _clearance.KeepsDrop(KnownObject.DynamiteSite, _layout.Lattice, _layout.Edges, point.X, point.Y);

    private static bool HasClearFront(MapBuilder map, PointF site) =>
        !map.Sprites.Any(sprite => LevelOccupancy.IsSiteBlocker(sprite.Id, sprite.Position.Z) && LevelOccupancy.IsInFrontOfSite(site, new PointF(sprite.Position.X, sprite.Position.Y)));

    public PointF[] GetHoleSites(SitePlan sites) => sites.Holes.Keys.Select(GetHoleSite).ToArray();

    private PointF GetSiteTrigger(PlanRegion room)
    {
        var key = _plan.GeneratorRooms
            .Append(_plan.KeyRoom)
            .OfType<PlanRegion>()
            .Where(other => other.Phase == room.Phase - 1)
            .MaxBy(GetProgress);

        var target = key ?? room;
        return _layout.Lattice.GetCenter(_layout.GetDoorwayCell(_plan.Links.FirstOrDefault(link => link.To == target.Id)?.Id ?? -1, target.Id));
    }

    private int GetWidth(PlanRegion room)
    {
        var cells = _layout.GetRegionCells(room.Id);
        return Math.Min(cells.Max(cell => cell.U) - cells.Min(cell => cell.U), cells.Max(cell => cell.V) - cells.Min(cell => cell.V)) + 1;
    }

    private float GetProgress(PlanRegion room) =>
        _layout.GetRegionCells(room.Id).Where(_walk.ContainsKey).Select(cell => _walk[cell] / (float)_walkLength).DefaultIfEmpty(0).Min();

    private Cell GetCell(PointF point) => _layout.Lattice.GetCell(point);
}

internal sealed record SitePlan(List<PlannedSite> Sites, Dictionary<EdgeKey, PlanRegion> Holes);

internal readonly record struct PlannedSite(PlanRegion Room, int[] Fallbacks);

internal sealed record PlacedCannon(PlanRegion Hall, PointF Point, Angle Direction, PointF Far);
