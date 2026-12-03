using System.Drawing;
using System.Numerics;
using ASToolkit.Core;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Stages;

internal sealed class Flow
{
    private static readonly Dictionary<int, float> TriggerRadii = new() { [50] = 1, [100] = 5, [150] = 10, [200] = 3, [250] = 6, [300] = 4, [350] = 5, [400] = 4, [450] = 1, [500] = 2, [600] = 3 };

    public Flow(Level level, Grid grid, Dictionary<int, Point[]> cells, Random? rng = null, Vector2? player = null)
    {
        int start = level.TryFindRoom(RoomRole.Start, out int found) ? found : 0;
        var doors = level.Doors.Where(door => door.Style is not (DoorStyle.SecretWall or DoorStyle.SpawnWall)).ToArray();
        var hops = Level.MeasureHops([start], doors.Select(door => new RoomPair(door.A, door.B)));
        Start = start;
        Order = hops.ToDictionary(pair => pair.Key, pair => pair.Value);
        int end = level.TryFindRoom(RoomRole.End, out int last) ? last : FindFarthestRoom(level);
        End = end;
        Order = NumberRoute(level, doors.Select(door => new RoomPair(door.A, door.B)).ToArray(), hops);
        foreach (var door in level.Doors.Where(door => door.Style == DoorStyle.SpawnWall))
        {
            int host = Order.ContainsKey(door.A) ? door.A : door.B;
            Order[door.GetOther(host)] = Order.GetValueOrDefault(host);
        }

        var links = new List<Link>();
        foreach (var door in doors.Where(door => Order.ContainsKey(door.A) && Order.ContainsKey(door.B)))
        {
            bool forward = Order[door.A] <= Order[door.B];
            int to = forward ? door.B : door.A;
            var inside = door
                .GetEdges()
                .Select(edge => cells.GetValueOrDefault(to, []).Contains(edge.First) ? edge.First : edge.Second)
                .Select(grid.GetCenter)
                .ToArray();

            var point = new Vector2(inside.Average(p => p.X), inside.Average(p => p.Y));
            float reach = door
                .GetEdges()
                .SelectMany(edge => new[] { edge.First, edge.Second })
                .Max(cell => Vector2.Distance(grid.GetCenter(cell), point));

            int cover = (int)MathF.Ceiling(reach + grid.CellSide) + 1;
            int radius = rng is null ? cover : Math.Clamp(rng.NextWeighted(TriggerRadii), cover, Math.Max(cover, (int)Vector2.Distance(point, player ?? point)));
            links.Add(new Link(links.Count, forward ? door.A : door.B, to, door, false, point, radius, cover));
        }

        Links = links.ToArray();
        Links = Links.Select(link => link with { IsChoke = !MeasureSteps(start, link).ContainsKey(end) }).ToArray();
    }

    public int Start { get; }

    public int End { get; }

    public Dictionary<int, int> Order { get; }

    public Link[] Links { get; }

    public int GetEnteredOrder(Link link) => Order[link.To];

    public Dictionary<int, int> MeasureSteps(int start, Link? skipped)
    {
        var steps = new Dictionary<int, int> { [start] = 0 };
        var queue = new Queue<int>([start]);
        while (queue.TryDequeue(out int room))
        {
            foreach (var link in Links.Where(link => link != skipped && (link.From == room || link.To == room)))
            {
                int next = link.From == room ? link.To : link.From;
                if (steps.TryAdd(next, steps[room] + 1))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return steps;
    }

    public HashSet<int> GetAhead(Link link)
    {
        var through = MeasureSteps(Start, null);
        var around = MeasureSteps(Start, link);
        var beyond = MeasureSteps(link.To, null);
        return beyond.Keys.Where(room => through.ContainsKey(link.From) && (!around.TryGetValue(room, out int detour) || detour >= through[link.From] + 1 + beyond[room])).ToHashSet();
    }

    public bool IsLong(Room room)
    {
        var bounds = room.Bounds;
        return Math.Max(bounds.Width, bounds.Height) >= 2.5f * Math.Min(bounds.Width, bounds.Height);
    }

    private static List<int> FindWay(Dictionary<int, List<int>> neighbors, int from, int to)
    {
        var parent = new Dictionary<int, int> { [from] = from };
        var queue = new Queue<int>([from]);
        while (queue.TryDequeue(out int room) && !parent.ContainsKey(to))
        {
            foreach (int next in neighbors[room].Order())
            {
                if (parent.TryAdd(next, room))
                {
                    queue.Enqueue(next);
                }
            }
        }

        var way = new List<int>();
        if (!parent.ContainsKey(to))
        {
            return way;
        }

        for (int room = to; room != from; room = parent[room])
        {
            way.Add(room);
        }

        way.Reverse();
        return way;
    }

    private Dictionary<int, int> NumberRoute(Level level, RoomPair[] edges, Dictionary<int, int> hops)
    {
        var neighbors = hops.Keys.ToDictionary(room => room, _ => new List<int>());
        foreach (var edge in edges.Where(edge => hops.ContainsKey(edge.A) && hops.ContainsKey(edge.B)))
        {
            neighbors[edge.A].Add(edge.B);
            neighbors[edge.B].Add(edge.A);
        }

        int[] stops = level.Rooms
            .Where(room => hops.ContainsKey(room.Id) && room.Id != Start && room.Id != End && (room.Role & (RoomRole.Key | RoomRole.Trigger)) != 0)
            .OrderBy(room => room.Phase)
            .ThenBy(room => hops[room.Id])
            .ThenBy(room => room.Id)
            .Select(room => room.Id)
            .Append(End)
            .ToArray();

        var route = new List<int> { Start };
        int at = Start;
        foreach (int stop in stops)
        {
            foreach (int room in FindWay(neighbors, at, stop))
            {
                if (!route.Contains(room))
                {
                    route.Add(room);
                }
            }

            at = stop;
        }

        var rest = hops.Keys
            .Except(route)
            .OrderBy(room => level[room].Phase)
            .ThenBy(room => hops[room])
            .ThenBy(room => room);

        return route
            .Concat(rest)
            .Select((room, order) => KeyValuePair.Create(room, order))
            .ToDictionary();
    }

    private int FindFarthestRoom(Level level)
    {
        int lastPhase = Order.Keys.Max(room => level[room].Phase);
        int[] rooms = Order.Keys
            .Where(room => level[room].Phase == lastPhase && room != Start)
            .ToArray();

        int[] kept = rooms.Where(room => level[room].Kind == RoomKind.Room && level[room].Type != RoomType.Passage && (level[room].Role & (RoomRole.Closet | RoomRole.Secret)) == 0).ToArray();
        int[] pool = kept.Length > 0 ? kept : rooms;
        return pool.Length == 0 ? Start : pool.OrderByDescending(room => Order[room]).ThenBy(room => room).First();
    }
}
