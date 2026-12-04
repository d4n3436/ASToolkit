using System.Collections.Frozen;
using System.Drawing;
using System.Numerics;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Structure;
using ASToolkit.Generation.Style;

namespace ASToolkit.Generation.Placement;

internal sealed partial class Occupancy
{
    public const float PickupGap = 13;
    public const float UnitGap = 12;
    public const float SiteGap = 500;
    public const float DoorFrontDepth = 60;
    public static readonly Size[] Steps = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];
    private const float FloorHeight = 5;
    private const float HeadHeight = 40;
    private const float OverlapShare = 0.3f;
    private const float ExtentShare = 0.33f;
    private const float SiteFrontClearance = 57;
    private const float WallBucket = 100;
    private const float SightStep = 6;
    private const float RoofHeight = 90;
    private const float WalkerReach = 12;
    private const float PassageSlack = 6;
    private const float WallHalf = 6;
    private const float PickupSpotReach = 32;
    private const float RouteMargin = 48;
    private static readonly Vector2 WalkerHalf = new(12, 9);
    private static readonly Vector2 WalkerMargin = WalkerHalf + new Vector2(PassageSlack);

    private readonly ObjectTable _objects;
    private readonly StructureBuilder _structure;
    private readonly ObjectRelationTable _relations;
    private readonly WallSet _wallSet;
    private readonly DoorClearance _doorClearance;
    private readonly WallClearanceTable _clearance;
    private readonly WalkRaster _raster;
    private readonly HashSet<Point> _cells = [];
    private readonly HashSet<Point> _closets = [];
    private readonly HashSet<Point> _reserved = [];
    private readonly List<KeptClearCircle> _keepClear = [];
    private readonly List<DoorwayLine> _doorways = [];
    private readonly List<Piece> _standing = [];
    private readonly List<Piece> _raised = [];
    private readonly List<Vector2> _units = [];
    private readonly List<Vector2> _pickups = [];
    private readonly List<Vector2> _switches = [];
    private readonly List<Vector2> _sites = [];
    private readonly List<Box> _obstacles = [];
    private readonly List<Box> _blockers = [];
    private readonly Dictionary<Point, List<Box>> _walls = [];
    private Box[] _walkerBoxes = new Box[4];

    public Occupancy(StructureBuilder structure, ObjectTable objects, Point start, ObjectRelationTable relations, WallSet wallSet, DoorClearance doorClearance, WallClearanceTable clearance)
    {
        _structure = structure;
        _objects = objects;
        _relations = relations;
        _wallSet = wallSet;
        _doorClearance = doorClearance;
        _clearance = clearance;
        Start = start;
        WallGrid = new WallGrid(structure.Grid, structure.Edges);
        Distance = MeasureDistances(start);
        _raster = new WalkRaster(structure.Grid, structure.Cells.Count > 0 ? structure.Cells.Keys.ToHashSet() : structure.Floor);
        foreach (var edge in structure.Edges.Keys.Where(WallGrid.IsBlocking))
        {
            _raster.MarkSegment(Grid.ToWorld(edge.At.ToVector2()), Grid.ToWorld(edge.End.ToVector2()), WalkerReach + PassageSlack + WallHalf);
        }
        RouteLength = Math.Max(1, Distance.Values.Max());
        foreach (var edges in structure.Level.Doors.Where(door => door.Style is DoorStyle.Door or DoorStyle.Arch or DoorStyle.Lock or DoorStyle.Fence).Select(door => door.GetEdges()))
        {
            _doorways.Add(new DoorwayLine(structure.Grid.ToWorld(edges[0].At), structure.Grid.ToWorld(edges[^1].End)));
        }
    }

    public Point Start { get; }

    public WallGrid WallGrid { get; }

    public Dictionary<Point, int> Distance { get; }

    public int RouteLength { get; }

    public HashSet<Point> Taken { get; } = [];

    public Grid Grid => _structure.Grid;

    public IReadOnlySet<Point> Reserved => _reserved;

    public IReadOnlyDictionary<Point, int> Cells => _structure.Cells;

    public static bool IsInDoorFront(DoorwayLine doorway, Vector2 point, float half)
    {
        var along = doorway.To - doorway.From;
        float length = along.Length();
        float position = Vector2.Dot(point - doorway.From, along) / length;
        float across = MathF.Abs((point.X - doorway.From.X) * along.Y - (point.Y - doorway.From.Y) * along.X) / length;
        return across - half <= DoorFrontDepth && position + half > 0 && position - half < length;
    }

    public static bool IsNearAny(List<Vector2> points, Vector2 point, float reach)
    {
        foreach (var other in points)
        {
            if (Vector2.Distance(other, point) < reach)
            {
                return true;
            }
        }

        return false;
    }

    public void IndexWalls()
    {
        _closets.Clear();
        _closets.UnionWith(_structure.Cells.Where(pair => pair.Value < 0 || (_structure.Level[pair.Value].Role & (RoomRole.Closet | RoomRole.Secret)) != 0).Select(pair => pair.Key));
        foreach (var sprite in _structure.Writer.Sprites.Where(sprite => KnownObject.BasementWalls.Contains(sprite.Id) || KnownObject.ConcreteWalls.Contains(sprite.Id) || sprite.Id == KnownObject.Fence))
        {
            if (_objects.Contains(sprite.Id))
            {
                var bucket = GetBucket(sprite.Position.AsVector2());
                (_walls.TryGetValue(bucket, out var list) ? list : _walls[bucket] = []).Add(new Box(sprite.Position.AsVector2(), _objects[sprite.Id].Size.AsVector2()));
            }
        }
    }

    public bool IsDropClear(KnownObject id, Vector2 point) => !_clearance.TryGetDrop(id, out float drop, out float side) || WallGrid.MeasureDrop(point, side, drop) >= drop;

    public bool IsInDoorFront(Vector2 point, float half)
    {
        foreach (var doorway in _doorways)
        {
            if (IsInDoorFront(doorway, point, half))
            {
                return true;
            }
        }

        return false;
    }

    public float GetProgress(Point cell) => Distance.GetValueOrDefault(cell) / (float)RouteLength;

    public bool IsBlocking(GridEdge edge) => WallGrid.IsBlocking(edge);

    public bool IsFree(Point cell) => !Taken.Contains(cell) && Distance.ContainsKey(cell);

    public Point[] ListFreeCells(Point[] cells, int room, bool isInner) => cells
        .Where(cell => IsFree(cell) && (!isInner || Enumerable.Range(0, 4).All(side => _structure.Cells.GetValueOrDefault(GridEdge.Of(cell, side).GetOther(cell), -1) == room)))
        .ToArray();

    public float GetSize(KnownObject id) => MathF.Max(_objects.GetValueOrDefault(id).Size.X, _objects.GetValueOrDefault(id).Size.Y);

    public bool IsClearAround(Point cell) => Steps.All(step => !Taken.Contains(cell + step));

    public void AddFootprint(KnownObject id, Vector2 point, HashSet<Point> cells)
    {
        if (_objects.GetValueOrDefault(id).IsSolid)
        {
            AddCells(in _objects[id], point, cells);
        }
    }

    public void ReserveCells(IEnumerable<Point> cells) => _reserved.UnionWith(cells);

    public void AddSwitch(Vector2 point) => _switches.Add(point);

    public void KeepClear(Vector2 center, float reach) => _keepClear.Add(new KeptClearCircle(center, reach));

    public float GetClearance(Vector2 point) => WallGrid.MeasureClearance(point);

    public float GetRestingHeight(KnownObject id)
    {
        ref readonly var gameObject = ref _objects.GetValueOrDefault(id);
        return gameObject.Link != 0 && gameObject.LinkOffset.Z < 0 ? 1 - gameObject.LinkOffset.Z : 0;
    }

    public bool IsInWall(Vector2 point, float margin = 6)
    {
        var bucket = GetBucket(point);
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                if (_walls.TryGetValue(new Point(bucket.X + x, bucket.Y + y), out var boxes) && boxes.Exists(box => box.Contains(point, margin)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public bool IsVisible(Vector2 point)
    {
        var previous = Grid.GetCell(point);
        for (float d = 0; d <= RoofHeight; d += SightStep)
        {
            var cell = Grid.GetCell(point + new Vector2(0, d));
            if (!_structure.Cells.ContainsKey(cell) || _closets.Contains(cell) || cell != previous && Math.Abs(cell.X - previous.X) + Math.Abs(cell.Y - previous.Y) == 1 && IsBlocking(GridEdge.Between(previous, cell)))
            {
                return false;
            }

            previous = cell;
        }

        return true;
    }

    public bool IsUnit(KnownObject id) => !id.IsDecor && _objects.GetValueOrDefault(id).SpriteType.HasFlag(SpriteType.Unit);

    public bool CanPlace(KnownObject id, Vector2 point, float z, bool isInScene = false, Angle direction = default, bool isSetPiece = false)
    {
        ref readonly var gameObject = ref _objects.GetValueOrDefault(id);
        if (IsUnit(id))
        {
            var unit = Box.Create(gameObject.Size, point, 0.5f);
            foreach (var other in _units)
            {
                if (MathF.Abs(other.X - point.X) < UnitGap && MathF.Abs(other.Y - point.Y) < UnitGap)
                {
                    return false;
                }
            }

            foreach (var obstacle in _obstacles)
            {
                if (obstacle.Overlaps(unit))
                {
                    return false;
                }
            }

            return true;
        }

        if (!isSetPiece && (z < FloorHeight || id.PickupCategory is not null) && _clearance.TryGetDrop(id, out float drop, out float side) && WallGrid.MeasureDrop(point, side, drop) < drop)
        {
            return false;
        }

        if (id == KnownObject.DynamiteSite && IsNearAny(_sites, point, SiteGap))
        {
            return false;
        }

        if (id is { IsDoor: false, IsAttached: false } && IsInDoorFront(point, 0.5f * GetSize(id)))
        {
            return false;
        }

        if (id.PickupCategory is not null)
        {
            if (IsNearAny(_pickups, point, PickupGap))
            {
                return false;
            }

            foreach (var blocker in _blockers)
            {
                if (blocker.Contains(point))
                {
                    return false;
                }
            }

            return _raster.HasSpotNear(point, PickupSpotReach, []);
        }

        bool isSolid = gameObject.IsSolid;
        bool isBlocking = isSolid || gameObject.IsHittable;
        if (!isInScene && z < FloorHeight && (id.Family is not null || isBlocking) && IsInKeptSpace(in gameObject, point))
        {
            return false;
        }

        bool isOnFloor = z < FloorHeight && isBlocking;
        float? clearance = isOnFloor && isSolid ? _doorClearance.Solid : _doorClearance.Hittable;
        if ((isOnFloor || id.IsWallMounted) && clearance is not null)
        {
            foreach (var doorway in _doorways)
            {
                if (MeasureDoorway(doorway, point) < clearance.Value)
                {
                    return false;
                }
            }
        }

        if (!isBlocking)
        {
            return true;
        }

        bool isRaised = z >= FloorHeight;
        var extent = Box.Create(gameObject.Size, point, ExtentShare);
        if (!isRaised && _pickups.Exists(pickup => extent.Contains(pickup, 0)))
        {
            return false;
        }

        foreach (var other in isRaised ? _raised : _standing)
        {
            float share = _relations.GetSpacing(_wallSet, id, other.Id, isRaised);
            if (Math.Abs(other.Position.X - point.X) < share * (gameObject.Size.X + other.Size.X) && Math.Abs(other.Position.Y - point.Y) < share * (gameObject.Size.Y + other.Size.Y))
            {
                return false;
            }
        }

        var box = Box.Create(gameObject.Size, point, OverlapShare);
        if (id.IsWallMounted)
        {
            foreach (var standing in _standing)
            {
                if (Box.Create(standing.Size, standing.Position, OverlapShare).Overlaps(box))
                {
                    return false;
                }
            }
        }

        var walkerBoxes = GetWalkerBoxes(id, in gameObject, point, direction);
        var cells = GetCells(in gameObject, point, walkerBoxes);
        return (isInScene || !cells.Overlaps(_reserved)) &&
            (!IsFloorBlocker(in gameObject, z) || _raster.CanPassAround(walkerBoxes, RouteMargin) && CanReachPoints(_pickups, walkerBoxes) && CanReachPoints(_switches, walkerBoxes));
    }

    public void AddObject(KnownObject id, Vector2 point, float z, Angle direction = default)
    {
        if (id == KnownObject.DynamiteSite)
        {
            _sites.Add(point);
        }

        if (IsUnit(id))
        {
            _units.Add(point);
            return;
        }

        if (id.PickupCategory is not null)
        {
            _pickups.Add(point);
        }

        if (!_objects.Contains(id))
        {
            return;
        }

        ref readonly var gameObject = ref _objects[id];

        if (z < FloorHeight && IsBlockingUnit(id, in gameObject))
        {
            _obstacles.Add(Box.Create(gameObject.Size, point, 0.5f));
        }

        if (gameObject is { IsSolid: false, IsHittable: false })
        {
            return;
        }

        (z < FloorHeight ? _standing : _raised).Add(new Piece(id, gameObject.Size, gameObject.IsSolid, point));
        if (z < FloorHeight)
        {
            _blockers.Add(Box.Create(gameObject.Size, point, ExtentShare));
        }

        if (IsFloorBlocker(in gameObject, z))
        {
            foreach (var box in GetWalkerBoxes(id, in gameObject, point, direction))
            {
                _raster.MarkBox(box);
            }
        }
    }

    public Vector2? FindSpot(Point cell, Random rng)
    {
        for (int i = 0; i < 12; i++)
        {
            var point = Grid.ToWorld(new Vector2(cell.X + 0.3f + 0.4f * rng.NextSingle(), cell.Y + 0.3f + 0.4f * rng.NextSingle()));
            if (!IsInWall(point))
            {
                return point;
            }
        }

        return null;
    }

    public Point[] TraceWalk(Point from)
    {
        var path = new List<Point>();
        var cell = from;
        while (Distance.TryGetValue(cell, out int distance) && distance > 0)
        {
            path.Add(cell);
            var next = Steps.Select(step => cell + step).FirstOrDefault(other => Distance.TryGetValue(other, out int walk) && walk < distance && !IsBlocking(GridEdge.Between(cell, other)), cell);
            if (next == cell)
            {
                break;
            }

            cell = next;
        }

        return path.ToArray();
    }

    public Dictionary<Point, int> MeasureDistances(Point start) => MeasureDistances(start, FrozenSet<Point>.Empty, FrozenSet<GridEdge>.Empty);

    public Dictionary<Point, int> MeasureDistances(Point start, IReadOnlySet<Point> blocked) => MeasureDistances(start, blocked, FrozenSet<GridEdge>.Empty);

    public Dictionary<Point, int> MeasureDistances(Point start, IReadOnlySet<GridEdge> closedEdges) => MeasureDistances(start, FrozenSet<Point>.Empty, closedEdges);

    private static Point GetBucket(Vector2 point) => new((int)MathF.Floor(point.X / WallBucket), (int)MathF.Floor(point.Y / WallBucket));

    private static float MeasureDoorway(DoorwayLine doorway, Vector2 point)
    {
        var along = doorway.To - doorway.From;
        float t = Math.Clamp(Vector2.Dot(point - doorway.From, along) / along.LengthSquared(), 0, 1);
        return Vector2.Distance(point, doorway.From + along * t);
    }

    private static bool IsBlockingUnit(KnownObject id, in GameObject gameObject) =>
        (id == KnownObject.Crate || !(gameObject.SpriteType.HasFlag(SpriteType.Unit) || gameObject.SpriteType.HasFlag(SpriteType.Avia) || gameObject.SpriteType.HasFlag(SpriteType.Cannon) || gameObject.SpriteClass == SpriteClass.Man))
        && (gameObject.IsSolid || gameObject.Properties.HasFlag(ObjectProperties.BuildSizeToGridZ) || gameObject.IsHittable && gameObject.MoveMask != 0);

    private static bool IsFloorBlocker(in GameObject gameObject, float z) => gameObject.IsSolid || z < HeadHeight && gameObject.IsHittable && gameObject.MoveMask != 0;

    private ReadOnlySpan<Box> GetWalkerBoxes(KnownObject id, in GameObject gameObject, Vector2 point, Angle direction)
    {
        int frame = direction.GetDirectionIndex(Math.Max(1, gameObject.Directions));
        ReadOnlySpan<Box> raised = Footprints.TryGetValue(id, out var frames) && frame >= 0 && frame < frames.Length ? frames[frame] : [];
        if (_walkerBoxes.Length < raised.Length + 1)
        {
            _walkerBoxes = new Box[raised.Length + 1];
        }

        var boxes = _walkerBoxes.AsSpan(0, raised.Length + 1);
        boxes[0] = new Box(point, gameObject.Size.AsVector2() * 0.5f + WalkerMargin);
        for (int index = 0; index < raised.Length; index++)
        {
            boxes[index + 1] = new Box(point + raised[index].Center, raised[index].Half + WalkerMargin);
        }

        return boxes;
    }

    private Dictionary<Point, int> MeasureDistances(Point start, IReadOnlySet<Point> blocked, IReadOnlySet<GridEdge> closedEdges)
    {
        var steps = new Dictionary<Point, int> { [start] = 0 };
        var queue = new Queue<Point>([start]);
        while (queue.TryDequeue(out var cell))
        {
            foreach (var step in Steps)
            {
                var next = cell + step;
                var edge = GridEdge.Between(cell, next);
                if (_structure.Cells.ContainsKey(next) && !steps.ContainsKey(next) && !IsBlocking(edge) && !closedEdges.Contains(edge) && !blocked.Contains(next))
                {
                    steps[next] = steps[cell] + 1;
                    queue.Enqueue(next);
                }
            }
        }

        return steps;
    }

    private bool IsInKeptSpace(in GameObject gameObject, Vector2 point)
    {
        foreach (var site in _sites)
        {
            if (point.Y > site.Y && Vector2.Distance(site, point) < SiteFrontClearance)
            {
                return true;
            }
        }

        var box = Box.Create(gameObject.Size, point, ExtentShare);
        foreach (var spot in _keepClear)
        {
            if (box.GetDistance(spot.Center) < spot.Reach)
            {
                return true;
            }
        }

        return false;
    }

    private HashSet<Point> GetCells(in GameObject gameObject, Vector2 point, ReadOnlySpan<Box> walkerBoxes)
    {
        _cells.Clear();
        AddCells(in gameObject, point, _cells);
        foreach (var box in walkerBoxes[1..])
        {
            var half = box.Half - WalkerMargin;
            for (int x = -1; x <= 1; x++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    _cells.Add(Grid.GetCell(box.Center + new Vector2(x * half.X, y * half.Y)));
                }
            }
        }

        return _cells;
    }

    private void AddCells(in GameObject gameObject, Vector2 point, HashSet<Point> cells)
    {
        var half = gameObject.Size.AsVector2() * ExtentShare;
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                cells.Add(Grid.GetCell(point + new Vector2(x * half.X, y * half.Y)));
            }
        }
    }

    private bool CanReachPoints(List<Vector2> points, ReadOnlySpan<Box> walkerBoxes)
    {
        foreach (var point in points)
        {
            foreach (var box in walkerBoxes)
            {
                if (box.GetDistance(point) < PickupSpotReach && !_raster.HasSpotNear(point, PickupSpotReach, walkerBoxes))
                {
                    return false;
                }
            }
        }

        return true;
    }

}
