using System.Drawing;
using System.Numerics;
using ASToolkit.Formats;
using ASToolkit.Generation.Doors;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Output;
using ASToolkit.Generation.Style;

namespace ASToolkit.Generation.Structure;

internal sealed partial class StructureBuilder
{
    private const int BasementRoofZ = 90;
    private const int ConcreteRoofZ = 95;
    private const int FloorReach = 2;
    private const float RoofMargin = 300;

    private readonly Level _level;
    private readonly Random _rng;
    private readonly MapWriter _map;
    private readonly Dictionary<GridEdge, EdgeKind> _edges = [];
    private readonly Dictionary<GridEdge, bool> _fakeDoors = [];
    private readonly HashSet<Point> _closets = [];
    private readonly HashSet<Point> _floor = [];
    private Dictionary<GridEdge, EdgeKind> _shown = [];
    private Dictionary<Point, int> _cells = [];
    private GridEdge[] _visible = [];
    private GridEdge[] _hidden = [];
    private Grid _grid;
    private Finish _finish = Finish.Lab;
    private float _z;
    private bool _isLocked;
    private bool _isPrepared;
    private HashSet<GridEdge> _holes = [];

    public StructureBuilder(Level level, Random rng, ArmyTable armies)
    {
        _level = level;
        _rng = rng;
        _map = new MapWriter(armies);
    }

    public Dictionary<GridEdge, int> SpawnWalls { get; } = [];

    public WallClearanceTable? DropClearance { get; set; }

    public Level Level => _level;

    public IReadOnlyDictionary<GridEdge, bool> FakeDoors => _fakeDoors;

    public MapWriter Writer => _map;

    public Grid Grid => _grid;

    public IReadOnlyDictionary<Point, int> Cells => _cells;

    public IReadOnlySet<Point> Floor => _floor;

    public IReadOnlyDictionary<GridEdge, EdgeKind> Edges => _edges;

    public Point PlayerCell { get; private set; }

    public static IEnumerable<Point> GetHoleAlcove(GridEdge hole, int margin = 0)
    {
        var outside = hole.IsSlash ? hole.First : hole.Second;
        var (along, away) = hole.IsSlash ? (new Size(1, 0), new Size(0, -1)) : (new Size(0, 1), new Size(1, 0));
        return Enumerable.Range(-1 - margin, 3 + 2 * margin).SelectMany(offset => Enumerable.Range(0, 2 + margin).Select(depth => outside + new Size(along.Width * offset + away.Width * depth, along.Height * offset + away.Height * depth)));
    }

    public MapResourceBuilder ToMap(Vector2 scroll, Gamma ambient) => _map.ToMap(scroll, ambient);

    public Vector2 BuildStructure(IReadOnlyCollection<GridEdge> holes)
    {
        PrepareStructure();
        _holes = holes.ToHashSet();
        AddAlcoves();
        if (_grid.IsBasement)
        {
            BuildBasement();
        }
        else
        {
            BuildConcrete();
        }

        BuildFences();
        BuildRoof();
        var position = _grid.GetCenter(PlayerCell);
        _map.Add(KnownObject.PlayerLegs, position, 0, 96);
        return new Vector2(Math.Max(0, position.X - 400), Math.Max(0, position.Y - 300));
    }

    public void PrepareStructure()
    {
        if (_isPrepared)
        {
            return;
        }

        _isPrepared = true;
        _cells = _level.ExpandCells();
        _grid = _level.Grid = _level.Grid.PlaceOrigin(_cells.Keys);
        _isLocked = !_level.TryFindRoom(RoomRole.Trigger, out _) && _level.Doors.Any(door => door.Style == DoorStyle.Lock);
        foreach ((var cell, int room) in _cells)
        {
            (_level[room].Role.HasFlag(RoomRole.Closet) ? _closets : _floor).Add(cell);
        }

        ClassifyEdges();
        AddFakeDoors();
        ChoosePlayerCell();
    }

    private static int CompareEdges(GridEdge x, GridEdge y) => x.Axis != y.Axis ? x.Axis.CompareTo(y.Axis) : x.At.X != y.At.X ? x.At.X.CompareTo(y.At.X) : x.At.Y.CompareTo(y.At.Y);

    private static bool IsEven(int value) => (value & 1) == 0;

    private int GetOwner(Point cell) => _cells.GetValueOrDefault(cell, -1);

    private void ClassifyEdges()
    {
        var opened = _level.Doors
            .Where(door => door.Style == DoorStyle.Fence)
            .SelectMany(door => door.GetEdges())
            .ToHashSet();

        var kinds = new Dictionary<GridEdge, EdgeKind>();
        foreach (var door in _level.Doors.Where(door => door.Style != DoorStyle.Fence))
        {
            var edges = door.GetEdges();
            var kind = door.Style switch
            {
                DoorStyle.SecretWall => EdgeKind.SecretWall,
                DoorStyle.SpawnWall => EdgeKind.SpawnWall,
                DoorStyle.Jammed => EdgeKind.ShutDoor,
                DoorStyle.Door or DoorStyle.Lock when _grid.IsBasement && edges.Length != 2 => EdgeKind.Door,
                DoorStyle.Door or DoorStyle.Lock when _grid.IsBasement => EdgeKind.DoubleDoor,
                _ => EdgeKind.Doorway
            };

            foreach (var edge in edges)
            {
                kinds[edge] = kind;
            }

            if (kind == EdgeKind.DoubleDoor)
            {
                kinds[edges[0]] = EdgeKind.DoubleDoorEnd;
            }
        }

        foreach (var cell in _cells.Keys)
        {
            for (int side = 0; side < 4; side++)
            {
                var edge = GridEdge.Of(cell, side);
                if (GetOwner(edge.First) != GetOwner(edge.Second) && !opened.Contains(edge))
                {
                    _edges[edge] = kinds.GetValueOrDefault(edge, EdgeKind.Wall);
                }
            }
        }

        var sorted = _edges.Keys.Order(Comparer<GridEdge>.Create(CompareEdges)).ToArray();
        _visible = sorted.Where(IsShown).ToArray();
        _hidden = sorted.Where(edge => !IsShown(edge) && (_closets.Contains(edge.First) || _closets.Contains(edge.Second))).ToArray();
        _shown = _visible.ToDictionary(edge => edge, edge => _edges[edge]);
        return;
        
        bool IsShown(GridEdge edge) => _floor.Contains(edge.First) || _floor.Contains(edge.Second);
    }

    private bool HasMeetingWall(GridEdge edge) => new[] { edge.At, edge.End }.Any(vertex => edge.Axis == EdgeAxis.U
        ? _edges.ContainsKey(new GridEdge(EdgeAxis.V, vertex with { X = vertex.X - 1 })) || _edges.ContainsKey(new GridEdge(EdgeAxis.V, vertex))
        : _edges.ContainsKey(new GridEdge(EdgeAxis.U, vertex with { Y = vertex.Y - 1 })) || _edges.ContainsKey(new GridEdge(EdgeAxis.U, vertex)));

    private Point[] FindPosts() => _visible
        .SelectMany(edge => new[] { edge.At, edge.End })
        .Distinct()
        .Where(IsPost)
        .ToArray();

    private bool IsPost(Point vertex)
    {
        bool w1 = _shown.ContainsKey(new GridEdge(EdgeAxis.V, vertex with { X = vertex.X - 1 }));
        bool w2 = _shown.ContainsKey(new GridEdge(EdgeAxis.V, vertex));
        bool s1 = _shown.ContainsKey(new GridEdge(EdgeAxis.U, vertex with { Y = vertex.Y - 1 }));
        bool s2 = _shown.ContainsKey(new GridEdge(EdgeAxis.U, vertex));
        return !(w1 && w2 && !s1 && !s2) && !(s1 && s2 && !w1 && !w2);
    }

    private void AddFakeDoors()
    {
        bool isConcrete = !_grid.IsBasement;
        var candidates = _edges
            .Where(pair => pair.Value == EdgeKind.Wall)
            .Select(pair => pair.Key)
            .Where(edge =>
            {
                var near = edge.IsSlash ? edge.Second : edge.First;
                int owner = GetOwner(near);
                return owner >= 0 && _level[owner].Kind == RoomKind.Hall && GetOwner(edge.GetOther(near)) < 0 && !IsPillarFace(owner, near, edge.GetOther(near))
                    && !_level.IsBreakerCell(near) && !_level.HoleSpaces.Values.Any(space => Rectangle.Inflate(space, Level.HoleGap, Level.HoleGap).Contains(edge.GetOther(near)))
                    && (!isConcrete || IsEven(edge.Along));
            })
            .ToArray();

        Array.Sort(candidates, CompareEdges);
        _rng.Shuffle(candidates);
        var candidateSet = candidates.ToHashSet();
        int count = _rng.Next(2, 6);
        var centers = _edges
            .Where(pair => pair.Value is EdgeKind.Door or EdgeKind.DoubleDoor or EdgeKind.DoubleDoorEnd or EdgeKind.Doorway)
            .Select(pair => _grid.GetEdgeCenter(pair.Key))
            .ToList();

        foreach (var candidate in candidates.Where(edge => !HasMeetingWall(edge)))
        {
            var center = _grid.GetEdgeCenter(candidate);
            if (count == 0)
            {
                break;
            }

            if (centers.Any(other => Vector2.Distance(other, center) < DoorStage.MinDoorGap))
            {
                continue;
            }

            count--;
            centers.Add(center);
            var previous = candidate.MoveAlong(-1);
            if (!isConcrete && candidateSet.Contains(previous) && !HasMeetingWall(previous) && !_fakeDoors.ContainsKey(previous) && _rng.NextSingle() < 0.5f)
            {
                _fakeDoors[candidate] = true;
            }
            else if (!_fakeDoors.ContainsKey(previous))
            {
                _fakeDoors[candidate] = false;
            }
        }
    }

    private bool IsPillarCell(Point cell)
    {
        if (GetOwner(cell) >= 0)
            return false;

        int room = -1;
        for (int side = 0; side < 4; side++)
        {
            var step = Around[side];
            int found = -1;
            var next = cell;
            for (int depth = 0; depth < DoorStage.PillarDepth && found < 0; depth++)
            {
                next += step;
                found = GetOwner(next);
            }

            if (found < 0 || (room >= 0 && found != room))
                return false;

            room = found;
        }

        return true;
    }

    private bool IsPillarFace(int room, Point near, Point beyond)
    {
        var step = new Size(beyond.X - near.X, beyond.Y - near.Y);
        var cell = beyond;
        for (int depth = 0; depth < DoorStage.PillarDepth; depth++)
        {
            cell += step;
            if (GetOwner(cell) == room)
                return true;
        }

        return false;
    }

    private void ChoosePlayerCell()
    {
        int start = _level.Rooms.First(other => other.Role.HasFlag(RoomRole.Start)).Id;
        var room = _cells
            .Where(pair => pair.Value == start)
            .Select(pair => pair.Key)
            .OrderBy(cell => cell.X)
            .ThenBy(cell => cell.Y)
            .ToArray();

        var middle = room[room.Length / 2];
        PlayerCell = room.OrderBy(cell => Math.Abs(cell.X - middle.X) + Math.Abs(cell.Y - middle.Y))
            .FirstOrDefault(cell => Enumerable.Range(0, 4).All(side => !_edges.ContainsKey(GridEdge.Of(cell, side))), middle);
    }

    private void AddAlcoves()
    {
        int owner = -2;
        var added = new List<GridEdge>();
        foreach (var hole in _holes.Order(Comparer<GridEdge>.Create(CompareEdges)))
        {
            var alcove = GetHoleAlcove(hole).ToArray();
            foreach (var cell in alcove)
            {
                _cells[cell] = owner;
                _closets.Add(cell);
            }

            owner--;
            foreach (var cell in alcove)
            {
                for (int side = 0; side < 4; side++)
                {
                    var edge = GridEdge.Of(cell, side);
                    if (GetOwner(edge.First) != GetOwner(edge.Second) && _edges.TryAdd(edge, EdgeKind.Wall) && !_floor.Contains(edge.First) && !_floor.Contains(edge.Second))
                    {
                        added.Add(edge);
                    }
                }
            }
        }

        _hidden = _hidden.Concat(added).ToArray();
    }
}
