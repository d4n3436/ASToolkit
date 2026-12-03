using System.Drawing;
using System.Numerics;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Structure;
using ASToolkit.Generation.Style;

namespace ASToolkit.Generation.Placement;

internal sealed class Occupancy
{
    public const float PickupGap = 13;
    public const float UnitGap = 12;
    public const float SiteGap = 500;
    public const float DoorFrontDepth = 60;
    private const float FloorHeight = 5;
    private const float HeadHeight = 40;
    private const float OverlapShare = 0.3f;
    private const float ExtentShare = 0.33f;
    private const float SiteFrontClearance = 57;
    private const float WallBucket = 100;
    private const float SightStep = 6;
    private const float RoofHeight = 90;
    private const int DetourCells = 3;
    private const float WalkerReach = 12;
    private const float PassageSlack = 6;
    private const float PickupSpotReach = 32;
    private const float RouteStep = 4;
    private const float RouteMargin = 48;
    private static readonly Vector2 WalkerHalf = new(12, 9);
    private static readonly Size[] Steps = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];

    private readonly ObjectTable _objects;
    private readonly StructureBuilder _structure;
    private readonly ObjectRelationTable _relations;
    private readonly WallSet _wallSet;
    private readonly DoorClearance _doorClearance;
    private readonly WallClearanceTable _clearance;
    private readonly HashSet<Point> _open;
    private readonly List<Box> _closers = [];
    private readonly HashSet<Point> _closets = [];
    private readonly HashSet<Point> _reserved = [];
    private readonly List<KeptClearCircle> _keepClear = [];
    private readonly List<DoorwayLine> _doorways = [];
    private readonly List<Piece> _standing = [];
    private readonly List<Piece> _raised = [];
    private readonly List<Vector2> _units = [];
    private readonly List<Vector2> _pickups = [];
    private readonly List<Vector2> _sites = [];
    private readonly List<Box> _obstacles = [];
    private readonly List<Box> _blockers = [];
    private readonly Dictionary<Point, List<Box>> _walls = [];
    private bool[] _routeBlocked = [];
    private bool[] _routeBlockedAfter = [];
    private int[] _routeLabels = [];
    private int[] _routeLabelsAfter = [];
    private int[] _routeQueue = [];
    private int[] _routeJoined = [];

    public Occupancy(StructureBuilder structure, ObjectTable objects, Point start, ObjectRelationTable relations, WallSet wallSet, DoorClearance doorClearance, WallClearanceTable clearance)
    {
        _structure = structure;
        _objects = objects;
        _relations = relations;
        _wallSet = wallSet;
        _doorClearance = doorClearance;
        _clearance = clearance;
        Start = start;
        Walls = new Walls(structure.Grid, structure.Edges);
        Distance = MeasureDistances(start);
        _open = Distance.Keys.ToHashSet();
        RouteLength = Math.Max(1, Distance.Values.Max());
        foreach (var door in structure.Level.Doors.Where(door => door.Style is DoorStyle.Door or DoorStyle.Arch or DoorStyle.Lock or DoorStyle.Fence))
        {
            var edges = door.GetEdges();
            _doorways.Add(new DoorwayLine(structure.Grid.ToWorld(edges[0].At), structure.Grid.ToWorld(edges[^1].End)));
        }
    }

    public Point Start { get; }

    public Walls Walls { get; }

    public Dictionary<Point, int> Distance { get; }

    public int RouteLength { get; }

    public HashSet<Point> Taken { get; } = [];

    public Grid Grid => _structure.Grid;

    public IReadOnlySet<Point> Reserved => _reserved;

    public static bool IsInDoorFront(DoorwayLine doorway, Vector2 point, float half)
    {
        var along = doorway.To - doorway.From;
        float length = along.Length();
        float position = Vector2.Dot(point - doorway.From, along) / length;
        float across = MathF.Abs((point.X - doorway.From.X) * along.Y - (point.Y - doorway.From.Y) * along.X) / length;
        return across - half <= DoorFrontDepth && position + half > 0 && position - half < length;
    }

    public void IndexWalls()
    {
        _closets.Clear();
        _closets.UnionWith(_structure.Cells.Where(pair => pair.Value < 0 || (_structure.Level[pair.Value].Role & (RoomRole.Closet | RoomRole.Secret)) != 0).Select(pair => pair.Key));
        foreach (var sprite in _structure.Writer.Sprites.Where(sprite => KnownObject.BasementWalls.Contains(sprite.Id) || KnownObject.ConcreteWalls.Contains(sprite.Id) || sprite.Id == KnownObject.Fence))
        {
            if (_objects.TryFind(sprite.Id, out var gameObject))
            {
                var bucket = GetBucket(sprite.Position.AsVector2());
                (_walls.TryGetValue(bucket, out var list) ? list : _walls[bucket] = []).Add(new Box(sprite.Position.AsVector2(), gameObject.Size.AsVector2()));
            }
        }
    }

    public bool IsDropClear(KnownObject id, Vector2 point) => !_clearance.TryGetDrop(id, out float drop, out float side) || Walls.MeasureDrop(point, side, drop) >= drop;

    public bool IsInDoorFront(Vector2 point, float half) => _doorways.Exists(doorway => IsInDoorFront(doorway, point, half));

    public float GetProgress(Point cell) => Distance.GetValueOrDefault(cell) / (float)RouteLength;

    public bool IsBlocking(GridEdge edge) => Walls.IsBlocking(edge);

    public bool IsFree(Point cell) => !Taken.Contains(cell) && Distance.ContainsKey(cell);

    public bool IsClearAround(Point cell)
    {
        foreach (var step in Steps)
        {
            if (Taken.Contains(cell + step))
            {
                return false;
            }
        }

        return true;
    }

    public HashSet<Point> GetFootprint(KnownObject id, Vector2 point) => _objects.TryFind(id, out var gameObject) && gameObject.IsSolid ? GetCells(gameObject, point) : [];

    public IReadOnlyDictionary<Point, int> Cells => _structure.Cells;

    public bool IsFloor(Point cell) => _structure.Cells.ContainsKey(cell);

    public void ReserveCells(IEnumerable<Point> cells) => _reserved.UnionWith(cells);

    public void KeepClear(Vector2 center, float reach) => _keepClear.Add(new KeptClearCircle(center, reach));

    public float GetClearance(Vector2 point) => Walls.MeasureClearance(point);

    public float GetRestingHeight(KnownObject id) => _objects.TryFind(id, out var gameObject) && gameObject.Link != 0 && gameObject.LinkOffset.Z < 0 ? 1 - gameObject.LinkOffset.Z : 0;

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

    public bool IsUnit(KnownObject id) => !id.IsDecor && _objects.TryFind(id, out var gameObject) && gameObject.SpriteType.HasFlag(SpriteType.Unit);

    public bool CanPlace(KnownObject id, Vector2 point, float z, bool isInScene = false, Angle direction = default, bool isSetPiece = false)
    {
        _objects.TryFind(id, out var gameObject);
        if (IsUnit(id))
        {
            return !_units.Exists(other => MathF.Abs(other.X - point.X) < UnitGap && MathF.Abs(other.Y - point.Y) < UnitGap) && !_obstacles.Exists(obstacle => obstacle.Overlaps(Box.Create(gameObject.Size, point, 0.5f)));
        }

        if (!isSetPiece && (z < FloorHeight || id.PickupCategory is not null) && _clearance.TryGetDrop(id, out float drop, out float side) && Walls.MeasureDrop(point, side, drop) < drop)
        {
            return false;
        }

        if (id == KnownObject.DynamiteSite && _sites.Exists(site => Vector2.Distance(site, point) < SiteGap))
        {
            return false;
        }

        if (id is { IsDoor: false, IsAttached: false } && IsInDoorFront(point, 0.5f * MathF.Max(gameObject.Size.X, gameObject.Size.Y)))
        {
            return false;
        }

        if (id.PickupCategory is not null)
        {
            return !_pickups.Exists(other => Vector2.Distance(other, point) < PickupGap) && !_blockers.Exists(blocker => blocker.Contains(point)) && HasSpotNear(point, []);
        }

        bool isSolid = gameObject.IsSolid;
        bool isBlocking = isSolid || gameObject.IsHittable;
        if (!isInScene && z < FloorHeight && (id.Family is not null || isBlocking) && IsInKeptSpace(gameObject, point))
        {
            return false;
        }

        bool isOnFloor = z < FloorHeight && isBlocking;
        float? clearance = isOnFloor && isSolid ? _doorClearance.Solid : _doorClearance.Hittable;
        if ((isOnFloor || id.IsWallMounted) && clearance is not null && _doorways.Exists(doorway => MeasureDoorway(doorway, point) < clearance.Value))
        {
            return false;
        }

        if (!isBlocking)
        {
            return true;
        }

        bool isRaised = z >= FloorHeight;
        foreach (var other in isRaised ? _raised : _standing)
        {
            float share = _relations.GetSpacing(_wallSet, id, other.Id, isRaised);
            if (Math.Abs(other.Position.X - point.X) < share * (gameObject.Size.X + other.Size.X) && Math.Abs(other.Position.Y - point.Y) < share * (gameObject.Size.Y + other.Size.Y))
            {
                return false;
            }
        }

        var box = Box.Create(gameObject.Size, point, OverlapShare);
        if (id.IsWallMounted && _standing.Exists(standing => Box.Create(standing.Size, standing.Position, OverlapShare).Overlaps(box)))
        {
            return false;
        }

        var walkerBoxes = GetWalkerBoxes(id, gameObject, point, direction);
        var cells = GetCells(gameObject, point, walkerBoxes);
        return (isInScene || !cells.Overlaps(_reserved)) &&
            (!IsFloorBlocker(gameObject, z) || IsFloorJoinedWithout(cells) && (z >= HeadHeight || CanPassAround(walkerBoxes) && CanReachPickups(walkerBoxes)));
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

        if (!_objects.TryFind(id, out var gameObject))
        {
            return;
        }

        if (z < FloorHeight && IsBlockingUnit(id, gameObject))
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

        if (IsFloorBlocker(gameObject, z))
        {
            var walkerBoxes = GetWalkerBoxes(id, gameObject, point, direction);
            if (z < HeadHeight)
            {
                _closers.AddRange(walkerBoxes);
            }

            _open.ExceptWith(GetCells(gameObject, point, walkerBoxes));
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

    public Dictionary<Point, int> MeasureDistances(Point start) => MeasureDistances(start, new HashSet<Point>());

    public Dictionary<Point, int> MeasureDistances(Point start, IReadOnlySet<Point> blocked) => MeasureDistances(start, blocked, new HashSet<GridEdge>());

    public Dictionary<Point, int> MeasureDistances(Point start, IReadOnlySet<GridEdge> closedEdges) => MeasureDistances(start, new HashSet<Point>(), closedEdges);

    private static bool IsNearBucket(Point bucket, Point other) => Math.Abs(bucket.X - other.X) <= 1 && Math.Abs(bucket.Y - other.Y) <= 1;

    private static Point GetBucket(Vector2 point) => new((int)MathF.Floor(point.X / WallBucket), (int)MathF.Floor(point.Y / WallBucket));

    private static float MeasureDoorway(DoorwayLine doorway, Vector2 point)
    {
        var along = doorway.To - doorway.From;
        float t = Math.Clamp(Vector2.Dot(point - doorway.From, along) / along.LengthSquared(), 0, 1);
        return Vector2.Distance(point, doorway.From + along * t);
    }

    private static bool IsBlockingUnit(KnownObject id, GameObject gameObject) =>
        (id == KnownObject.Crate || !(gameObject.SpriteType.HasFlag(SpriteType.Unit) || gameObject.SpriteType.HasFlag(SpriteType.Avia) || gameObject.SpriteType.HasFlag(SpriteType.Cannon) || gameObject.SpriteClass == SpriteClass.Man))
        && (gameObject.IsSolid || gameObject.Properties.HasFlag(ObjectProperties.BuildSizeToGridZ) || gameObject.IsHittable && gameObject.MoveMask != 0);

    private static bool IsFloorBlocker(GameObject gameObject, float z) => gameObject.IsSolid || z < HeadHeight && gameObject.IsHittable && gameObject.MoveMask != 0;

    private static Box[] GetWalkerBoxes(KnownObject id, GameObject gameObject, Vector2 point, Angle direction)
    {
        var margin = WalkerHalf + new Vector2(PassageSlack);
        var raised = RaisedFootprints.Get(id, direction.GetDirectionIndex(Math.Max(1, gameObject.Directions)));
        var boxes = new Box[raised.Length + 1];
        boxes[0] = new Box(point, gameObject.Size.AsVector2() * 0.5f + margin);
        for (int index = 0; index < raised.Length; index++)
        {
            boxes[index + 1] = new Box(point + raised[index].Center, raised[index].Half + margin);
        }

        return boxes;
    }

    private static bool MarkBox(Span<bool> marks, int columns, int rows, Vector2 corner, Box box, float margin, bool isBucketed = false)
    {
        var boxBucket = GetBucket(box.Center);
        int firstColumn = Math.Max(0, (int)MathF.Floor((box.Center.X - box.Half.X - margin - corner.X) / RouteStep) - 1);
        int lastColumn = Math.Min(columns - 1, (int)MathF.Ceiling((box.Center.X + box.Half.X + margin - corner.X) / RouteStep) + 1);
        int firstRow = Math.Max(0, (int)MathF.Floor((box.Center.Y - box.Half.Y - margin - corner.Y) / RouteStep) - 1);
        int lastRow = Math.Min(rows - 1, (int)MathF.Ceiling((box.Center.Y + box.Half.Y + margin - corner.Y) / RouteStep) + 1);
        bool isMarked = false;
        for (int row = firstRow; row <= lastRow; row++)
        {
            for (int column = firstColumn; column <= lastColumn; column++)
            {
                var spot = corner + new Vector2(column, row) * RouteStep;
                if (box.Contains(spot, margin) && (!isBucketed || IsNearBucket(GetBucket(spot), boxBucket)))
                {
                    marks[row * columns + column] = true;
                    isMarked = true;
                }
            }
        }

        return isMarked;
    }

    private static int LabelRoute(ReadOnlySpan<bool> isBlocked, Span<int> labels, Span<int> queue, int columns, int rows)
    {
        labels.Clear();
        int label = 0;
        int head = 0;
        int tail = 0;
        for (int start = 0; start < labels.Length; start++)
        {
            if (labels[start] != 0 || isBlocked[start])
            {
                continue;
            }

            labels[start] = ++label;
            queue[tail++] = start;
            while (head < tail)
            {
                int index = queue[head++];
                (int row, int column) = Math.DivRem(index, columns);
                foreach (var step in Steps)
                {
                    int nextColumn = column + step.Width;
                    int nextRow = row + step.Height;
                    int next = nextRow * columns + nextColumn;
                    if (nextColumn >= 0 && nextColumn < columns && nextRow >= 0 && nextRow < rows && labels[next] == 0 && !isBlocked[next])
                    {
                        labels[next] = label;
                        queue[tail++] = next;
                    }
                }
            }
        }

        return label;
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

    private bool IsInKeptSpace(GameObject gameObject, Vector2 point)
    {
        if (_sites.Exists(site => point.Y > site.Y && Vector2.Distance(site, point) < SiteFrontClearance))
        {
            return true;
        }

        var box = Box.Create(gameObject.Size, point, ExtentShare);
        return _keepClear.Exists(spot => box.GetDistance(spot.Center) < spot.Reach);
    }

    private HashSet<Point> GetCells(GameObject gameObject, Vector2 point, ReadOnlySpan<Box> walkerBoxes)
    {
        var cells = GetCells(gameObject, point);
        var margin = WalkerHalf + new Vector2(PassageSlack);
        foreach (var box in walkerBoxes[1..])
        {
            var half = box.Half - margin;
            for (int x = -1; x <= 1; x++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    cells.Add(Grid.GetCell(box.Center + new Vector2(x * half.X, y * half.Y)));
                }
            }
        }

        return cells;
    }

    private HashSet<Point> GetCells(GameObject gameObject, Vector2 point)
    {
        var half = gameObject.Size.AsVector2() * ExtentShare;
        var cells = new HashSet<Point>();
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                cells.Add(Grid.GetCell(point + new Vector2(x * half.X, y * half.Y)));
            }
        }

        return cells;
    }

    private void EnsureRouteBuffers(int size)
    {
        if (_routeBlocked.Length >= size)
        {
            return;
        }

        _routeBlocked = new bool[size];
        _routeBlockedAfter = new bool[size];
        _routeLabels = new int[size];
        _routeLabelsAfter = new int[size];
        _routeQueue = new int[size];
        _routeJoined = new int[size + 1];
    }

    private bool MarkOutsideRooms(Span<bool> isBlocked, int columns, int rows, Vector2 corner)
    {
        bool isAnyBlocked = false;
        var cell = new Point(int.MinValue, 0);
        bool isInside = false;
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                var at = Grid.GetCell(corner + new Vector2(column, row) * RouteStep);
                if (at != cell)
                {
                    cell = at;
                    isInside = _structure.Cells.ContainsKey(at);
                }

                isBlocked[row * columns + column] = !isInside;
                isAnyBlocked |= !isInside;
            }
        }

        return isAnyBlocked;
    }

    private bool MarkWallsNear(Span<bool> isBlocked, int columns, int rows, Vector2 corner, Box window)
    {
        var low = GetBucket(window.Center - window.Half);
        var high = GetBucket(window.Center + window.Half);
        var reach = new Box(window.Center, window.Half + new Vector2(WalkerReach + PassageSlack + 1));
        bool isAnyBlocked = false;
        for (int x = low.X - 1; x <= high.X + 1; x++)
        {
            for (int y = low.Y - 1; y <= high.Y + 1; y++)
            {
                if (!_walls.TryGetValue(new Point(x, y), out var boxes))
                {
                    continue;
                }

                foreach (var wall in boxes)
                {
                    if (reach.Overlaps(wall))
                    {
                        isAnyBlocked |= MarkBox(isBlocked, columns, rows, corner, wall, WalkerReach + PassageSlack, true);
                    }
                }
            }
        }

        return isAnyBlocked;
    }

    private bool CanPassAround(Box[] walkerBoxes)
    {
        var low = walkerBoxes[0].Center - walkerBoxes[0].Half;
        var high = walkerBoxes[0].Center + walkerBoxes[0].Half;
        foreach (var box in walkerBoxes)
        {
            low = Vector2.Min(low, box.Center - box.Half);
            high = Vector2.Max(high, box.Center + box.Half);
        }

        var window = new Box((low + high) / 2, (high - low) / 2 + new Vector2(RouteMargin));
        int columns = (int)(window.Half.X * 2 / RouteStep) + 1;
        int rows = (int)(window.Half.Y * 2 / RouteStep) + 1;
        int size = columns * rows;
        EnsureRouteBuffers(size);
        var corner = window.Center - window.Half;
        var isBlocked = _routeBlocked.AsSpan(0, size);
        bool isAnyBlocked = MarkOutsideRooms(isBlocked, columns, rows, corner);
        isAnyBlocked |= MarkWallsNear(isBlocked, columns, rows, corner, window);
        foreach (var closer in _closers)
        {
            if (closer.Overlaps(window))
            {
                isAnyBlocked |= MarkBox(isBlocked, columns, rows, corner, closer, 0);
            }
        }

        if (!isAnyBlocked)
        {
            return true;
        }

        var isBlockedAfter = _routeBlockedAfter.AsSpan(0, size);
        isBlocked.CopyTo(isBlockedAfter);
        foreach (var box in walkerBoxes)
        {
            MarkBox(isBlockedAfter, columns, rows, corner, box, 0);
        }
        var before = _routeLabels.AsSpan(0, size);
        var after = _routeLabelsAfter.AsSpan(0, size);
        var queue = _routeQueue.AsSpan(0, size);
        int routes = LabelRoute(isBlocked, before, queue, columns, rows);
        LabelRoute(isBlockedAfter, after, queue, columns, rows);
        var joined = _routeJoined.AsSpan(0, routes + 1);
        joined.Fill(-1);
        for (int index = 0; index < size; index++)
        {
            (int row, int column) = Math.DivRem(index, columns);
            bool isBorder = row == 0 || column == 0 || row == rows - 1 || column == columns - 1;
            if (!isBorder || before[index] == 0)
            {
                continue;
            }

            if (joined[before[index]] < 0)
            {
                joined[before[index]] = after[index];
            }
            else if (joined[before[index]] != after[index])
            {
                return false;
            }
        }

        return true;
    }

    private bool CanReachPickups(Box[] walkerBoxes)
    {
        foreach (var pickup in _pickups)
        {
            foreach (var box in walkerBoxes)
            {
                if (box.GetDistance(pickup) < PickupSpotReach && !HasSpotNear(pickup, walkerBoxes))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private bool HasSpotNear(Vector2 point, Box[] walkerBoxes)
    {
        var window = new Box(point, new Vector2(PickupSpotReach));
        int columns = (int)(window.Half.X * 2 / RouteStep) + 1;
        int rows = (int)(window.Half.Y * 2 / RouteStep) + 1;
        int size = columns * rows;
        EnsureRouteBuffers(size);
        var corner = window.Center - window.Half;
        var isBlocked = _routeBlocked.AsSpan(0, size);
        isBlocked.Clear();
        if (_structure.Cells.Count != 0)
        {
            MarkOutsideRooms(isBlocked, columns, rows, corner);
        }

        MarkWallsNear(isBlocked, columns, rows, corner, window);
        foreach (var closer in _closers)
        {
            if (closer.Overlaps(window))
            {
                MarkBox(isBlocked, columns, rows, corner, closer, 0);
            }
        }

        foreach (var box in walkerBoxes)
        {
            MarkBox(isBlocked, columns, rows, corner, box, 0);
        }

        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                var spot = corner + new Vector2(column, row) * RouteStep;
                if (!isBlocked[row * columns + column] && Vector2.Distance(spot, point) <= PickupSpotReach)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool IsFloorJoinedWithout(HashSet<Point> cells)
    {
        var closing = new List<Point>(cells.Count);
        foreach (var cell in cells)
        {
            if (_open.Contains(cell))
            {
                closing.Add(cell);
            }
        }

        if (closing.Count == 0)
        {
            return true;
        }

        if (closing.Contains(Start))
        {
            return false;
        }

        _open.ExceptWith(closing);
        bool isJoined = IsJoinedAround(closing) || FloodOpen(Start, null).Count == _open.Count;
        _open.UnionWith(closing);
        return isJoined;
    }

    private bool IsJoinedAround(List<Point> closing)
    {
        var sides = new HashSet<Point>();
        int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
        foreach (var cell in closing)
        {
            minX = Math.Min(minX, cell.X);
            minY = Math.Min(minY, cell.Y);
            maxX = Math.Max(maxX, cell.X);
            maxY = Math.Max(maxY, cell.Y);
            foreach (var step in Steps)
            {
                var other = cell + step;
                if (_open.Contains(other) && !IsBlocking(GridEdge.Between(cell, other)))
                {
                    sides.Add(other);
                }
            }
        }

        if (sides.Count <= 1)
        {
            return true;
        }

        var reached = FloodOpen(sides.First(), new Rectangle(minX - DetourCells, minY - DetourCells, maxX - minX + 2 * DetourCells + 1, maxY - minY + 2 * DetourCells + 1));
        foreach (var side in sides)
        {
            if (!reached.Contains(side))
            {
                return false;
            }
        }

        return true;
    }

    private HashSet<Point> FloodOpen(Point from, Rectangle? window)
    {
        var reached = new HashSet<Point> { from };
        var queue = new Queue<Point>([from]);
        while (queue.TryDequeue(out var cell))
        {
            foreach (var step in Steps)
            {
                var next = cell + step;
                if (_open.Contains(next) && (window is null || window.Value.Contains(next)) && !IsBlocking(GridEdge.Between(cell, next)) && reached.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return reached;
    }
}
