using System.Drawing;

namespace ASToolkit.Generation.Model;

internal sealed class Level
{
    private static readonly Size[] Steps = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];

    private readonly Dictionary<Point, int> _owner = [];
    private readonly HashSet<RoomPair> _closed = [];

    public string? Failure { get; private set; }

    public Grid Grid { get; set; }

    public GridEdge? BreakerWall { get; set; }

    public List<Room> Rooms { get; } = [];

    public List<Join> Joins { get; } = [];

    public List<Door> Doors { get; } = [];

    public List<Phase> Phases { get; } = [];

    public Room this[int id] => Rooms[id];

    public void Fail(string reason) => Failure ??= reason;

    public static Dictionary<int, int> MeasureHops(IEnumerable<int> sources, IEnumerable<RoomPair> edges)
    {
        var neighbors = new Dictionary<int, List<int>>();
        foreach (var edge in edges)
        {
            neighbors.TryAdd(edge.A, []);
            neighbors.TryAdd(edge.B, []);
            neighbors[edge.A].Add(edge.B);
            neighbors[edge.B].Add(edge.A);
        }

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
            foreach (int next in neighbors.GetValueOrDefault(room) ?? [])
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
        Phases[phase] = Phases[phase] with { Gate = gate };
    }

    public void EnsurePhase(int phase)
    {
        while (Phases.Count <= phase)
        {
            Phases.Add(new Phase(Phases.Count, DoorStyle.Lock));
        }
    }

    public void AddCells(int id, IEnumerable<Point> cells)
    {
        foreach (var cell in cells)
        {
            if (!_owner.TryAdd(cell, id))
            {
                throw new InvalidOperationException($"The cell {cell} is already part of room {_owner[cell]}.");
            }

            Rooms[id].AddCell(cell);
        }
    }

    public void RemoveCells(int id, IReadOnlyCollection<Point> cells)
    {
        foreach (var cell in cells)
        {
            _owner.Remove(cell);
            Rooms[id].RemoveCell(cell);
        }
    }

    public int GetOwner(Point cell) => _owner.GetValueOrDefault(cell, -1);

    public bool IsBreakerCell(Point cell)
    {
        var wall = BreakerWall;
        float scale = Grid.UnitCells;
        return wall is not null && wall.Value.First == new Point((int)MathF.Floor(cell.X / scale), (int)MathF.Floor(cell.Y / scale));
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
        foreach (var room in Rooms)
        {
            if ((room.Role & role) != 0)
            {
                id = room.Id;
                return true;
            }
        }

        id = -1;
        return false;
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
        var neighbors = new HashSet<int>();
        foreach (var cell in Rooms[room].Cells)
        {
            foreach (var step in Steps)
            {
                if (_owner.TryGetValue(cell + step, out int owner) && owner != room)
                {
                    neighbors.Add(owner);
                }
            }
        }

        return neighbors;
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

    public Contact[] FindContacts()
    {
        var pairs = new SortedSet<RoomPair>(Comparer<RoomPair>.Create((x, y) => x.A != y.A ? x.A.CompareTo(y.A) : x.B.CompareTo(y.B)));
        foreach (var room in Rooms)
        {
            foreach (int other in GetNeighbors(room.Id).Where(other => other > room.Id))
            {
                pairs.Add(new RoomPair(room.Id, other));
            }
        }

        var designed = Joins
            .Where(join => join.Mark != JoinMark.Jammed)
            .Select(join => RoomPair.CreateOrdered(join.A, join.B))
            .ToHashSet();

        return pairs.Select(pair => new Contact(pair.A, pair.B, _closed.Contains(pair) && !designed.Contains(pair))).ToArray();
    }
}
