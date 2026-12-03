using System.Drawing;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Grammar;

internal sealed partial class GrammarBuilder
{
    private const int MinWall = 3;
    private const int IslandArea = 25;
    private const int NeckDepth = 2;
    private const int MaxNeck = 8;
    private const int MaxStackRects = 128;
    private const RoomRole PathRoles = RoomRole.Start | RoomRole.Key | RoomRole.End | RoomRole.Trigger | RoomRole.GateRoom | RoomRole.Run;
    private static readonly Size[] JogSteps = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];

    private readonly Random _random;
    private readonly List<Part> _parts = [];
    private readonly List<int>[] _edges = [[], []];
    private readonly List<RoomJoin> _joins = [];
    private readonly Dictionary<Label, int[]> _walks = [];
    private readonly Dictionary<int, int> _necks = [];
    private readonly List<Rectangle> _outline = [];
    private readonly List<Rectangle> _shape = [];
    private readonly List<Rectangle> _others = [];
    private readonly List<Rectangle> _cut = [];
    private readonly List<int> _snaps = [];
    private bool _isThroat;
    private Rectangle _host;
    private int[] _hosts = [];
    private RoomRole _role;
    private int _side, _offset, _scope, _clear, _phase, _gap;
    private bool _isSealed, _isCentered;

    private GrammarBuilder(Random random) => _random = random;

    public static bool Build(ReadOnlySpan<Rule> rules, Level level, Random random)
    {
        var builder = new GrammarBuilder(random);
        if (!builder.RunRules(rules))
        {
            return false;
        }

        builder.CommitLevel(level);
        return true;
    }

    private static int GetWall(Rectangle a, Rectangle b) => a.Right == b.Left || b.Right == a.Left
        ? Math.Max(0, Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top))
        : a.Bottom == b.Top || b.Bottom == a.Top ? Math.Max(0, Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left)) : 0;

    private static bool Matches(Part part, Pick pick) => pick.Match switch
    {
        Match.Rooms => part.Rule.Kind != RoomKind.Joint && (part.Rule.Role & RoomRole.Closet) == 0,
        Match.Passages => part.Rule is { Kind: RoomKind.Room, Type: RoomType.Passage } && part.Id != Label.Neck,
        Match.Plain => part.Rule.Kind == RoomKind.Room && part.Rule.Type != RoomType.Passage && (part.Rule.Role & PathRoles) == 0,
        _ => !pick.IsEmpty && pick.Labels.Contains(part.Id) && (pick.Number is null || pick.Number == part.Number)
    };

    private static Rectangle GetRectangleBeside(Rectangle host, int side, int gap, int offset, Size size) => side switch
    {
        0 => new Rectangle(host.Right + gap, host.Top + offset, size.Width, size.Height),
        1 => new Rectangle(host.Left - size.Width - gap, host.Top + offset, size.Width, size.Height),
        2 => new Rectangle(host.Left + offset, host.Bottom + gap, size.Width, size.Height),
        _ => new Rectangle(host.Left + offset, host.Top - size.Height - gap, size.Width, size.Height)
    };

    private static Rectangle GetNeck(Rectangle host, Rectangle room)
    {
        int dx = Math.Max(room.Left - host.Right, host.Left - room.Right);
        int dy = Math.Max(room.Top - host.Bottom, host.Top - room.Bottom);
        bool isAcross = dx is >= 2 and <= MaxNeck && Math.Min(host.Bottom, room.Bottom) - Math.Max(host.Top, room.Top) >= MinWall && dy < 0;
        bool isAlong = dy is >= 2 and <= MaxNeck && Math.Min(host.Right, room.Right) - Math.Max(host.Left, room.Left) >= MinWall && dx < 0;
        if (!isAcross && !isAlong)
        {
            return default;
        }

        (int lo, int hi) = isAcross ? (Math.Max(host.Top, room.Top), Math.Min(host.Bottom, room.Bottom)) : (Math.Max(host.Left, room.Left), Math.Min(host.Right, room.Right));
        (int start, int end) = isAcross ? (room.Top, room.Bottom) : (room.Left, room.Right);
        int[] spots = Enumerable.Range(lo, hi - lo - MinWall + 1)
            .Where(at => at - start != 1 && end - at - MinWall != 1)
            .ToArray();

        if (spots.Length == 0)
        {
            return default;
        }

        int spot = spots.MinBy(at => Math.Abs((at * 2) + MinWall - lo - hi));
        return isAcross ? new Rectangle(Math.Min(host.Right, room.Right), spot, dx, MinWall) : new Rectangle(spot, Math.Min(host.Bottom, room.Bottom), MinWall, dy);
    }

    private bool RunRules(ReadOnlySpan<Rule> rules)
    {
        for (int i = 0; i < rules.Length;)
        {
            var frame = rules[i].Operation == Operation.Frame ? rules[i++] : new Rule(Operation.Frame, Phase: 0);
            int end = i;
            while (end < rules.Length && rules[end].Operation != Operation.Frame)
            {
                end++;
            }

            for (int n = RollTimes(frame); n > 0; n--)
            {
                if (!RunBlock(frame, rules[i..end]) && frame.Odds == 100)
                {
                    return false;
                }
            }

            i = end;
        }

        return true;
    }

    private bool RunBlock(Rule frame, ReadOnlySpan<Rule> rows)
    {
        for (int tries = 0; tries < (frame.Name.IsEmpty ? 1 : 1000); tries++)
        {
            int parts = _parts.Count;
            int joins = _joins.Count;
            var walks = new Dictionary<Label, int[]>(_walks);
            if (BeginBlock(frame) && RunRows(rows))
            {
                return true;
            }

            _walks.Clear();
            foreach ((var label, int[] walk) in walks)
            {
                _walks[label] = walk;
            }

            _parts.RemoveRange(parts, _parts.Count - parts);
            _joins.RemoveRange(joins, _joins.Count - joins);
            _necks.Keys
                .Where(key => key >= parts)
                .ToList()
                .ForEach(key => _necks.Remove(key));
        }

        return false;
    }

    private bool BeginBlock(Rule frame)
    {
        _scope = _parts.Count;
        _clear = frame.Clear;
        _phase = frame.Phase < 0 ? 1 : frame.Phase;
        _role = frame.Role;
        _gap = RollViaWidth(frame);
        _isSealed = frame.IsSealed;
        _isCentered = frame.Count > 0;
        _side = -1;
        _hosts = GetGroup(frame.Name);
        _edges[0].Clear();
        _edges[1].Clear();
        if (frame.Name.IsEmpty)
        {
            return true;
        }

        if (_hosts.Length == 0)
        {
            return false;
        }

        _host = _hosts.Select(index => _parts[index].Rects.Aggregate(Rectangle.Union)).Aggregate(Rectangle.Union);
        int[] sides = Enumerable.Range(0, 4)
            .Where(side => frame.Sides == Sides.Any || frame.Sides.HasFlag((Sides)(1 << side)))
            .ToArray();

        _side = sides[_random.Next(sides.Length)];
        _side = frame.Chance > 0 ? sides.MinBy(side => PackOffset(side, GetLength(side), frame.Min.Width)) : _side;
        int length = GetLength(_side);
        _offset = frame.Min.Width == 0 ? PickIntBetween(frame.Min.Height, frame.Max.Height) : frame.Chance > 0 ? PackOffset(_side, length, frame.Min.Width) : PickIntBetween(0, Math.Max(0, length - frame.Min.Width));
        return true;
        int GetLength(int side) => side < 2 ? _host.Height : _host.Width;
    }

    private int PackOffset(int side, int length, int extent)
    {
        int start = side < 2 ? _host.Top : _host.Left;
        int edge = side switch { 0 => _host.Right, 1 => _host.Left, 2 => _host.Bottom, _ => _host.Top };
        int reach = 1;
        for (int i = 0; i < _scope; i++)
        {
            if (_hosts.AsSpan().Contains(i))
            {
                continue;
            }

            foreach (var rect in _parts[i].Rects)
            {
                bool isBeside = side switch { 0 => rect.Right > edge, 1 => rect.Left < edge, 2 => rect.Bottom > edge, _ => rect.Top < edge };
                (int low, int high) = side < 2 ? (rect.Top, rect.Bottom) : (rect.Left, rect.Right);
                reach = isBeside && low < start + length && high > start ? Math.Max(reach, high - start) : reach;
            }
        }

        int offset = reach + PickIntBetween(3, 5);
        return offset + extent <= length ? offset : PickIntBetween(0, Math.Max(0, length - extent));
    }

    private bool RunRows(ReadOnlySpan<Rule> rows)
    {
        foreach (var rule in rows)
        {
            for (int n = RollTimes(rule); n > 0; n--)
            {
                bool isDone = rule.Operation switch
                {
                    Operation.Edge => AddEdge(rule),
                    Operation.Box => AddBox(rule),
                    Operation.Split => SplitRoom(rule),
                    Operation.Walk => WalkRooms(rule),
                    Operation.Join => JoinGroups(GetGroup(rule.Name), GetGroup(rule.To), rule.Count, rule.Mark),
                    Operation.Attach => AttachRoom(rule),
                    Operation.Slit => SlitWalls(rule),
                    Operation.Island => CarveIsland(rule),
                    Operation.Pillar => CarvePillars(rule),
                    Operation.Jam => JamWalls(rule),
                    Operation.Bite => CutBites(rule),
                    Operation.Trim => TrimHub(rule),
                    _ => CutNotches(rule)
                };

                if (!isDone && rule.Odds == 100)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private int RollViaWidth(Rule rule) => _random.Next(100) < rule.Via.Width ? PickIntBetween(2, Math.Max(2, rule.Via.Height)) : 0;

    private int RollTimes(Rule rule) => _random.Next(100) < rule.Odds ? Math.Max(1, PickIntBetween(rule.Times.Width, rule.Times.Height)) : 0;

    private int PickIntBetween(int low, int high) => high <= low ? low : _random.Next(low, high + 1);

    private int[] GetGroup(Pick pick)
    {
        if (pick.Match is Match.Last)
            return _walks.TryGetValue(pick.Label, out int[]? walk) ? [walk[^1]] : [];

        int[] local = FindParts(pick, _scope);
        return local.Length > 0 ? local : FindParts(pick, 0);
    }

    private int[] FindParts(Pick pick, int from) => Enumerable.Range(from, _parts.Count - from).Where(i => Matches(_parts[i], pick)).ToArray();

    private int GetWall(int a, int b)
    {
        int wall = 0;
        foreach (var x in _parts[a].Rects)
        {
            foreach (var y in _parts[b].Rects)
            {
                wall += GetWall(x, y);
            }
        }

        return wall;
    }

    private bool IsFree(Rectangle rect, int host, int clear)
    {
        for (int i = 0; i < _parts.Count; i++)
        {
            int limit = i >= _scope || i == host || _hosts.Contains(i) ? 0 : Math.Max(clear, _clear);
            foreach (var other in _parts[i].Rects)
            {
                int dx = Math.Max(other.Left - rect.Right, rect.Left - other.Right);
                int dy = Math.Max(other.Top - rect.Bottom, rect.Top - other.Bottom);
                int gap = Math.Max(dx, dy);
                if (gap < 0 || (gap == 1 && Math.Min(dx, dy) < 0) || gap < limit)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private int AddPart(Label id, int number, Rule rule, int phase, List<Rectangle> rects, int depth = 0)
    {
        _parts.Add(new Part(id, number, rule with { Role = rule.Role | _role, Phase = phase, IsSealed = rule.IsSealed || _isSealed }) { Rects = rects, Depth = depth });
        return _parts.Count - 1;
    }

    private void AddJoin(int a, int b, JoinMark mark)
    {
        (int low, int high) = (Math.Min(a, b), Math.Max(a, b));
        if (!_joins.Exists(join => join.A == low && join.B == high))
        {
            _joins.Add(new RoomJoin(low, high, mark));
        }
    }

    private bool AddEdge(Rule rule)
    {
        var edges = _edges[(int)rule.Axis];
        int length = rule.Count > 0 ? edges[rule.Count] - edges[rule.Count - 1] : PickIntBetween(rule.Min.Width, rule.Max.Width) + RollViaWidth(rule);
        edges.Add((edges.Count == 0 ? 0 : edges[^1]) + length);
        return true;
    }

    private bool AddBox(Rule rule)
    {
        int gap = _side < 0 ? 0 : _gap;
        (int x0, int y0, int x1, int y1) = (_edges[0][rule.Area.Left] + gap, _edges[1][rule.Area.Top], _edges[0][rule.Area.Right] + gap, _edges[1][rule.Area.Bottom]);
        if (_isCentered && _parts.Count == _scope)
        {
            _offset = (_side < 2 ? _host.Height : _host.Width) / 2 - ((y0 + y1) / 2);
        }

        var rect = _side < 0 ? Rectangle.FromLTRB(x0, y0, x1, y1) : GetRectangleBeside(_host, _side, x0, _offset + y0, _side < 2 ? new Size(x1 - x0, y1 - y0) : new Size(y1 - y0, x1 - x0));

        int index = _parts.FindIndex(_scope, part => part.Id == rule.Name.Label && part.Number == rule.Number);
        index = index < 0 ? AddPart(rule.Name.Label, rule.Number, rule, rule.Phase < 0 ? _phase : rule.Phase, []) : index;
        if (!IsFree(rect, index, 0))
        {
            return false;
        }

        _parts[index].Rects.Add(rect);
        return true;
    }

    private bool WalkRooms(Rule rule)
    {
        int[] group = GetGroup(rule.Name);
        int[] from = GetGroup(rule.Host);
        int[] to = GetGroup(rule.To);
        var path = new List<int>();
        int[] starts = group.Where(room => IsEndpoint(room, from)).ToArray();
        _random.Shuffle(starts);
        if (!starts.Any(ExtendPath))
        {
            return false;
        }

        foreach ((int a, int b) in path.Zip(path.Skip(1)))
        {
            AddJoin(a, b, rule.Mark);
        }

        _parts[path[^1]] = _parts[path[^1]] with { Rule = _parts[path[^1]].Rule with { Role = _parts[path[^1]].Rule.Role | rule.Role } };
        _walks[rule.Name.Label] = path.ToArray();
        return (from.Length == 0 || JoinGroups(from, [path[0]], 1, rule.Mark)) && (to.Length == 0 || JoinGroups([path[^1]], to, 1, rule.Mark));

        bool IsEndpoint(int room, int[] others) => _parts[room].Rule.Type != RoomType.Passage && (others.Length == 0 || others.Any(other => GetWall(room, other) >= MinWall));

        bool ExtendPath(int room)
        {
            path.Add(room);
            int[] next = group.Where(other => !path.Contains(other) && GetWall(room, other) >= MinWall).ToArray();
            _random.Shuffle(next);
            if (path.Count == group.Length ? IsEndpoint(room, to) : next.Any(ExtendPath))
            {
                return true;
            }

            path.RemoveAt(path.Count - 1);
            return false;
        }
    }

    private bool JoinGroups(int[] a, int[] b, int count, JoinMark mark)
    {
        var pairs = a
            .SelectMany(x => b.Select(y => (A: x, B: y, Wall: x == y ? 0 : GetWall(x, y))))
            .Where(pair => pair.Wall >= MinWall)
            .OrderByDescending(pair => pair.Wall)
            .ToArray();

        foreach (var pair in pairs.Take(count == 0 ? pairs.Length : count))
        {
            AddJoin(pair.A, pair.B, mark);
        }

        return pairs.Length > 0 || a.Length == 0 || b.Length == 0 || (a.SelectMany(x => b.Select(y => (x, y))).OrderBy(_ => _random.Next()).Any(pair => TryJoinByNeck(pair.x, pair.y, mark)));
    }

    private bool TryJoinByNeck(int a, int b, JoinMark mark)
    {
        foreach ((int host, int room) in new[] { (a, b), (b, a) }.Where(pair => pair.Item2 >= _scope && pair.Item1 != pair.Item2).OrderBy(_ => _random.Next()))
        {
            foreach (var x in _parts[host].Rects)
            {
                foreach (var y in _parts[room].Rects)
                {
                    var neck = GetNeck(x, y);
                    if (!neck.IsEmpty && IsFree(neck, host, 0) && !HasZigzag(GetOutlineWith(room, neck)))
                    {
                        AddLinked(host, room, neck, mark);
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private void AddLinked(int a, int b, Rectangle neck, JoinMark mark)
    {
        if (neck.IsEmpty)
        {
            AddJoin(a, b, mark);
            return;
        }

        var role = _parts[b].Rule.Role & (RoomRole.SecondWing | RoomRole.PodWing);
        bool isMerged = Math.Min(neck.Width, neck.Height) <= NeckDepth;
        int index = AddPart(isMerged ? Label.Stub : Label.Pass, FindParts(Pick.Of(isMerged ? [Label.Neck, Label.Stub] : [Label.Pass]), 0).Length, new Rule(Operation.Box, Type: RoomType.Passage, Role: role, IsSealed: _parts[b].Rule.IsSealed), _parts[b].Rule.Phase, [neck]);
        if (isMerged)
        {
            _necks[index] = b;
            AddJoin(a, index, mark);
            return;
        }

        AddJoin(a, index, JoinMark.None);
        AddJoin(index, b, mark);
    }

    private bool AttachRoom(Rule rule)
    {
        int[] hosts = (rule.IsLast && _walks.TryGetValue(rule.Host.Label, out int[]? walk) ? [walk[^1]] : GetGroup(rule.Host)).Where(candidate => rule.Depth == 0 || _parts[candidate].Depth < rule.Depth).ToArray();
        var found = new List<AttachSpot>();
        for (int attempt = 0; attempt < 200 && hosts.Length > 0 && found.Count < 10; attempt++)
        {
            int index = hosts[_random.Next(hosts.Length)];
            var at = _parts[index].Rects[_random.Next(_parts[index].Rects.Count)];
            int side = _side >= 0 && _random.Next(100) < rule.Count ? _side : _random.Next(4);
            int gap = RollViaWidth(rule);
            var size = new Size(PickIntBetween(rule.Min.Width, rule.Max.Width), PickIntBetween(rule.Min.Height, rule.Max.Height));
            int length = side < 2 ? at.Height : at.Width;
            int extent = side < 2 ? size.Height : size.Width;
            int slack = length - extent;
            if (rule.Sides != Sides.Any && !rule.Sides.HasFlag((Sides)(1 << side)))
            {
                continue;
            }

            int offset = gap > 0 || slack < 0 ? slack / 2 : _random.Next(3) switch { 0 => 0, 1 => slack, _ => slack / 2 };
            if (Math.Min(offset + extent, length) - Math.Max(offset, 0) < MinWall)
            {
                continue;
            }

            var rect = GetRectangleBeside(at, side, gap, offset, size);
            var neck = gap > 0 ? GetNeck(at, rect) : Rectangle.Empty;
            if (!IsFree(rect, index, rule.Clear) || (rule is { IsGrown: true, HasJogs: false } && HasJog(GetShapeWith(index, rect))) || (gap > 0 && (neck.IsEmpty || !IsFree(neck, index, 0))))
            {
                continue;
            }

            found.Add(new AttachSpot(index, rect, neck, rule.Depth == 0 ? 0 : Enumerable.Range(_scope, _parts.Count - _scope).Count(other => other != index && _parts[other].Rects.Exists(otherRect => GetWall(otherRect, rect) > 0))));
        }

        if (found.Count == 0)
        {
            return false;
        }

        (int host, var placed, var link, _) = found
            .OrderByDescending(item => item.Touching)
            .ThenBy(_ => _random.Next())
            .First();

        if (rule.IsGrown)
        {
            _parts[host].Rects.Add(placed);
            return true;
        }

        var hostRule = _parts[host].Rule;
        int phase = rule.Phase == -2 ? hostRule.Phase : rule.Phase < 0 ? _phase : rule.Phase;
        var inherited = rule.Phase == -2 ? hostRule.Role & (RoomRole.SecondWing | RoomRole.PodWing) : RoomRole.None;
        int room = AddPart(rule.Name.Label, GetGroup(rule.Name).Length, rule with { Role = rule.Role | inherited }, phase, [placed], _parts[host].Depth + 1);
        AddLinked(host, room, link, rule.Mark);
        return true;
    }

    private void CommitLevel(Level level)
    {
        int first = level.Rooms.Count;
        var origin = new Point(_parts.Min(part => part.Rects.Min(rect => rect.Left)), _parts.Min(part => part.Rects.Min(rect => rect.Top)));
        int[] kept = Enumerable.Range(0, _parts.Count)
            .Where(i => !_necks.ContainsKey(i) && _parts[i].Id != Label.Court)
            .ToArray();

        int[] map = Enumerable.Range(0, _parts.Count)
            .Select(i => first + kept.IndexOf(_necks.GetValueOrDefault(i, i)))
            .ToArray();

        foreach (int i in kept)
        {
            var rects = _parts[i].Rects.Concat(_necks.Where(neck => neck.Value == i).SelectMany(neck => _parts[neck.Key].Rects));
            var cells = rects.SelectMany(rect => Enumerable.Range(0, rect.Width * rect.Height).Select(n => new Point(rect.Left + (n % rect.Width) - origin.X, rect.Top + (n / rect.Width) - origin.Y)));
            level.AddRoom(cells, _parts[i].Rule.Kind, _parts[i].Rule.Type, _parts[i].Rule.Phase, _parts[i].Rule.Role);
        }

        int[] sealedRooms = Enumerable.Range(0, _parts.Count)
            .Where(i => _parts[i].Rule.IsSealed)
            .ToArray();

        level.CloseWalls(sealedRooms.Select(i => map[i]).Distinct().ToArray(), sealedRooms.Where(i => _parts[i].Rule.Role.HasFlag(RoomRole.PodWing)).Select(i => map[i]).ToHashSet());
        foreach (var join in _joins)
        {
            (int a, int b) = (map[join.A], map[join.B]);
            if (a != b)
            {
                level.AddJoin(a, b, join.Mark == JoinMark.None ? level.GetDefaultMark(a, b) : join.Mark);
            }
        }
    }
}
