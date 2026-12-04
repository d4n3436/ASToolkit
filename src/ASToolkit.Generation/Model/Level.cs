using System.Drawing;

namespace ASToolkit.Generation.Model;

internal sealed class Level
{
    public const int HoleWallRun = 6;
    public const int HoleFrontDepth = 5;
    public const int HoleAlcoveDepth = 3;
    public const int HoleGap = 3;
    public const int BreakerWallRun = 4;
    public const int BreakerFront = 3;
    private static readonly Size[] Steps = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];

    private readonly Dictionary<Point, int> _owner = [];
    private readonly HashSet<RoomPair> _closed = [];

    public Grid Grid { get; set; }

    public GridEdge? BreakerWall { get; set; }

    public Rectangle BreakerSpace { get; set; }

    public Dictionary<int, Rectangle> HoleSpaces { get; } = [];

    public List<Room> Rooms { get; } = [];

    public List<Join> Joins { get; } = [];

    public List<Door> Doors { get; } = [];

    public List<DoorStyle> Phases { get; } = [];

    public Room this[int id] => Rooms[id];

    public static Dictionary<int, int> MeasureHops(IEnumerable<int> sources, IEnumerable<RoomPair> edges)
    {
        var neighbors = edges
            .SelectMany(edge => new[] { KeyValuePair.Create(edge.A, edge.B), KeyValuePair.Create(edge.B, edge.A) })
            .ToLookup(pair => pair.Key, pair => pair.Value);

        var hops = new Dictionary<int, int>();
        var queue = new Queue<int>();
        foreach (int source in sources)
        {
            if (hops.TryAdd(source, 0))
            {
                queue.Enqueue(source);
            }
        }

        while (queue.Count > 0)
        {
            int room = queue.Dequeue();
            foreach (int next in neighbors[room])
            {
                if (hops.TryAdd(next, hops[room] + 1))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return hops;
    }

    public int AddRoom(IEnumerable<Point> cells, RoomKind kind, RoomType type, int phase, RoomRole role)
    {
        EnsurePhase(phase);
        var room = new Room(Rooms.Count, kind, type, phase) { Role = role };
        Rooms.Add(room);
        AddCells(room.Id, cells);
        return room.Id;
    }

    public void SetGate(int phase, DoorStyle gate)
    {
        EnsurePhase(phase);
        Phases[phase] = gate;
    }

    public void EnsurePhase(int phase)
    {
        while (Phases.Count <= phase)
        {
            Phases.Add(DoorStyle.Lock);
        }
    }

    public void AddCells(int id, IEnumerable<Point> cells)
    {
        foreach (var cell in cells)
        {
            _owner[cell] = id;
            Rooms[id].Cells.Add(cell);
        }
    }

    public void RemoveCells(int id, IReadOnlyCollection<Point> cells)
    {
        foreach (var cell in cells)
        {
            _owner.Remove(cell);
            Rooms[id].Cells.Remove(cell);
        }
    }

    public int GetOwner(Point cell) => _owner.GetValueOrDefault(cell, -1);

    public bool IsBreakerCell(Point cell)
    {
        float scale = Grid.UnitCells;
        return BreakerWall?.First == new Point((int)MathF.Floor(cell.X / scale), (int)MathF.Floor(cell.Y / scale));
    }

    public Dictionary<Point, int> ExpandCells()
    {
        int scale = Grid.UnitCells;
        var cells = new Dictionary<Point, int>();
        foreach (var room in Rooms)
        {
            foreach (var cell in room.Cells)
            {
                for (int x = 0; x < scale; x++)
                {
                    for (int y = 0; y < scale; y++)
                    {
                        cells[new Point(scale * cell.X + x, scale * cell.Y + y)] = room.Id;
                    }
                }
            }
        }

        return cells;
    }

    public bool TryFindRoom(RoomRole role, out int id)
    {
        var found = Rooms.FirstOrDefault(room => (room.Role & role) != 0);
        id = found?.Id ?? -1;
        return found is not null;
    }

    public JoinMark GetDefaultMark(int a, int b) => Rooms[a].Phase != Rooms[b].Phase ? JoinMark.Lock : JoinMark.Junction;

    public void AddJoin(int a, int b, JoinMark mark)
    {
        if (mark != JoinMark.None)
        {
            Joins.Add(mark == JoinMark.Lock && Rooms[a].Phase > Rooms[b].Phase ? new Join(b, a, mark) : new Join(a, b, mark));
        }
    }

    public HashSet<int> GetNeighbors(int room)
    {
        return Rooms[room].Cells
            .SelectMany(cell => Steps.Select(step => _owner.GetValueOrDefault(cell + step, -1)))
            .Where(owner => owner >= 0 && owner != room)
            .ToHashSet();
    }

    public void CloseWalls(IReadOnlyCollection<int> rooms, IReadOnlySet<int> kept)
    {
        foreach (int room in rooms)
        {
            foreach (int other in GetNeighbors(room))
            {
                bool isKept = kept.Contains(room) && kept.Contains(other) && Rooms[other].Kind == RoomKind.Room;
                if ((!rooms.Contains(other) || other > room) && !isKept)
                {
                    _closed.Add(RoomPair.CreateOrdered(room, other));
                }
            }
        }
    }

    public RoomPair[] FindOpenContacts()
    {
        var designed = Joins
            .Where(join => join.Mark != JoinMark.Jammed)
            .Select(join => RoomPair.CreateOrdered(join.A, join.B))
            .ToHashSet();

        return Rooms
            .SelectMany(room => GetNeighbors(room.Id).Where(other => other > room.Id).Order().Select(other => new RoomPair(room.Id, other)))
            .Where(pair => !_closed.Contains(pair) || designed.Contains(pair))
            .ToArray();
    }
}
