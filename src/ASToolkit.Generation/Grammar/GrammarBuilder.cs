using System.Drawing;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Grammar;

internal sealed partial class GrammarBuilder
{
    private const int MinWall = 3;
    private const int MinTabSpan = 3;
    private const int MinStep = 2;
    private const int MinGapCells = 2;
    private const int IslandArea = 25;
    private const int SiteStoreSide = 6;
    private const int NeckDepth = 2;
    private const int MaxNeck = 8;
    private const int MaxStackRects = 128;
    private const RoomRole PathRoles = RoomRole.Start | RoomRole.Key | RoomRole.End | RoomRole.Trigger | RoomRole.GateRoom | RoomRole.Run;

    private readonly Random _random;
    private readonly int _sites;
    private readonly WingHitPointBudget? _wingBudget;
    private readonly int _unitCells;
    private readonly bool _hasBreaker;
    private readonly List<Part> _parts = [];
    private readonly List<int>[] _edges = [[], []];
    private readonly List<RoomJoin> _joins = [];
    private readonly Dictionary<Label, int[]> _walks = [];
    private readonly Dictionary<int, int> _necks = [];
    private readonly Dictionary<int, Rectangle> _holeFronts = [];
    private readonly List<Rectangle> _outline = [];
    private readonly List<Rectangle> _others = [];
    private readonly List<Rectangle> _cut = [];
    private readonly List<int> _snaps = [];
    private Rectangle _host;
    private int[] _hosts = [];
    private RoomRole _role;
    private int _side, _offset, _scope, _clear, _phase, _gap;
    private bool _isSealed, _isCentered;

    private GrammarBuilder(Random random, int sites, WingHitPointBudget? wingBudget, int unitCells, bool hasBreaker)
    {
        _hasBreaker = hasBreaker;
        _random = random;
        _sites = sites;
        _wingBudget = wingBudget;
        _unitCells = unitCells;
    }

    public static Dictionary<PartName, int> Build(ReadOnlySpan<Rule> rules, Level level, Random random, int sites = 0, WingHitPointBudget? wingBudget = null, bool hasBreaker = false)
    {
        var builder = new GrammarBuilder(random, sites, wingBudget, level.Grid.UnitCells, hasBreaker);
        builder.RunRules(rules);
        return builder.CommitLevel(level);
    }

    private static int GetWall(Rectangle a, Rectangle b) => a.Right == b.Left || b.Right == a.Left
        ? Math.Max(0, Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top))
        : a.Bottom == b.Top || b.Bottom == a.Top ? Math.Max(0, Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left)) : 0;

    private static bool Matches(Part part, Pick pick) => pick.Match switch
    {
        Match.Rooms => part.Rule.Kind != RoomKind.Joint && (part.Rule.Role & RoomRole.Closet) == 0,
        Match.Passages => part.Rule is { Kind: RoomKind.Room, Type: RoomType.Passage } && part.Id != Label.Neck,
        Match.Plain => part.Rule.Kind == RoomKind.Room && part.Rule.Type != RoomType.Passage && (part.Rule.Role & PathRoles) == 0,
        Match.Wing => part.Rule.Kind == RoomKind.Room && part.Rule.Role.HasFlag(RoomRole.SecondWing),
        _ => pick.Labels.Span.Contains(part.Id) && (pick.Number is null || pick.Number == part.Number)
    };

    private static int GetSideLine(Rectangle rect, int side) => side switch { 0 => rect.Right, 1 => rect.Left, 2 => rect.Bottom, _ => rect.Top };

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

    private static int GetWall(ReadOnlySpan<Rectangle> a, ReadOnlySpan<Rectangle> b)
    {
        int wall = 0;
        foreach (var x in a)
        {
            foreach (var y in b)
            {
                wall += GetWall(x, y);
            }
        }

        return wall;
    }

    private void RunRules(ReadOnlySpan<Rule> rules)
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
                if (BeginBlock(frame))
                {
                    RunRows(rules[i..end]);
                }
            }

            i = end;
        }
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

        if (frame.Chance > 0)
        {
            int packed = -1;
            foreach (int side in sides)
            {
                int offset = PackOffset(side, GetLength(side), frame.Min.Width);
                if (offset >= 0 && (packed < 0 || offset < _offset))
                {
                    packed = side;
                    _offset = offset;
                }
            }

            _side = packed;
            FitHostToBlock(frame.Min.Width);
            return packed >= 0;
        }

        _side = sides[_random.Next(sides.Length)];
        _offset = frame.Min.Width == 0 ? PickIntBetween(frame.Min.Height, frame.Max.Height) : PickIntBetween(0, Math.Max(0, GetLength(_side) - frame.Min.Width));
        FitHostToBlock(frame.Min.Width);
        return true;
        int GetLength(int side) => side < 2 ? _host.Height : _host.Width;
    }

    private void FitHostToBlock(int extent)
    {
        if (_side < 0 || extent == 0)
        {
            return;
        }

        int low = (_side < 2 ? _host.Top : _host.Left) + _offset;
        int high = low + extent;
        var beside = _hosts
            .SelectMany(index => _parts[index].Rects)
            .Where(rect => _side < 2 ? rect.Top < high && rect.Bottom > low : rect.Left < high && rect.Right > low)
            .ToArray();

        if (beside.Length == 0)
        {
            return;
        }

        var fitted = beside.Aggregate(Rectangle.Union);
        _host = _side switch
        {
            0 => Rectangle.FromLTRB(_host.Left, _host.Top, fitted.Right, _host.Bottom),
            1 => Rectangle.FromLTRB(fitted.Left, _host.Top, _host.Right, _host.Bottom),
            2 => Rectangle.FromLTRB(_host.Left, _host.Top, _host.Right, fitted.Bottom),
            _ => Rectangle.FromLTRB(_host.Left, fitted.Top, _host.Right, _host.Bottom)
        };
    }

    private int PackOffset(int side, int length, int extent)
    {
        int start = side < 2 ? _host.Top : _host.Left;
        int edge = GetSideLine(_host, side);
        var taken = new List<Point>();
        for (int i = 0; i < _scope; i++)
        {
            if (_hosts.AsSpan().Contains(i))
            {
                continue;
            }

            foreach (var rect in _parts[i].Rects)
            {
                bool isBeside = side switch { 0 => rect.Right > edge, 1 => rect.Left < edge, 2 => rect.Bottom > edge, _ => rect.Top < edge };
                var span = side < 2 ? new Point(rect.Top - start, rect.Bottom - start) : new Point(rect.Left - start, rect.Right - start);
                if (isBeside && span.X < length && span.Y > 0)
                {
                    taken.Add(span);
                }
            }
        }

        int gap = PickIntBetween(3, 5);
        int free = 1;
        foreach (var span in taken.OrderBy(span => span.X))
        {
            if (free + gap + extent + gap <= span.X)
            {
                return free + gap;
            }

            free = Math.Max(free, span.Y);
        }

        return free + gap + extent <= length ? free + gap : -1;
    }

    private void RunRows(ReadOnlySpan<Rule> rows)
    {
        foreach (var rule in rows)
        {
            for (int n = RollTimes(rule); n > 0; n--)
            {
                RunRule(rule);
            }
        }
    }

    private void RunRule(Rule rule)
    {
        switch (rule.Operation)
        {
            case Operation.Edge:
                AddEdge(rule);
                break;
            case Operation.Box:
                AddBox(rule);
                break;
            case Operation.Split:
                SplitRoom(rule);
                break;
            case Operation.Walk:
                WalkRooms(rule);
                break;
            case Operation.Join:
                JoinRooms(rule);
                break;
            case Operation.Attach:
                AttachRoom(rule);
                break;
            case Operation.Slit:
                SlitWalls(rule);
                break;
            case Operation.Island:
                CarveIsland(rule);
                break;
            case Operation.Pillar:
                CarvePillars(rule);
                break;
            case Operation.Jam:
                JamWalls(rule);
                break;
            case Operation.Bite:
                CutBites(rule);
                break;
            case Operation.Trim:
                TrimHub(rule);
                break;
            case Operation.Grow:
                GrowWing(rule);
                break;
            case Operation.HoleWall:
                ReserveHoleWalls(rule);
                break;
            default:
                CutNotches(rule);
                break;
        }
    }

    private IEnumerable<Size> ListAttachSizes(Rule rule, int side)
    {
        if (rule.Name.Label == Label.Bump)
        {
            foreach (int cells in BumpWidthCells.Keys.Where(cells => cells % _unitCells == 0))
            {
                int along = cells / _unitCells;
                for (int depth = rule.Min.Height; depth <= Math.Max(rule.Min.Height, rule.Max.Height); depth++)
                {
                    yield return side < 2 ? new Size(depth, along) : new Size(along, depth);
                }
            }

            yield break;
        }

        for (int width = rule.Min.Width; width <= Math.Max(rule.Min.Width, rule.Max.Width); width++)
        {
            for (int height = rule.Min.Height; height <= Math.Max(rule.Min.Height, rule.Max.Height); height++)
            {
                yield return new Size(width, height);
            }
        }
    }

    private bool IsBreakerRoom(Rule rule) => _hasBreaker && rule.Role.HasFlag(RoomRole.Key);

    private void ReserveBreakerSpace(int room, Rectangle rect)
    {
        int run = (Level.BreakerWallRun + _unitCells - 1) / _unitCells;
        var space = new Rectangle(rect.Right, rect.Top + ((rect.Height - run) / 2), 1, run);
        _parts.Add(new Part(Label.BreakerSpace, room, new Rule(Operation.Attach, Kind: RoomKind.Joint)) { Rects = [space] });
    }

    private void GrowWing(Rule rule)
    {
        if (_wingBudget is null)
        {
            return;
        }

        int count = -1;
        while (!CanWingHoldBudget(_wingBudget.Value) && _parts.Count != count)
        {
            count = _parts.Count;
            AttachRoom(rule);
        }
    }

    private bool CanWingHoldBudget(WingHitPointBudget wingBudget)
    {
        float held = 0;
        float share = 0;
        foreach (var part in _parts)
        {
            int area = part.Rects.Sum(rect => rect.Width * rect.Height);
            share += wingBudget.HitPointsPerUnit * area;
            if (part.Rule.Kind == RoomKind.Room && (part.Rule.Role & RoomRole.SecondWing) != 0 && (part.Rule.Role & (RoomRole.Closet | RoomRole.Secret)) == 0)
            {
                held += wingBudget.MeasureRoomHitPoints(GetBounds(part.RectSpan), area);
            }
        }

        return held >= share;
    }

    private void JoinRooms(Rule rule) => JoinGroups(GetGroup(rule.Name), GetGroup(rule.To), rule.Count, rule.Mark);

    private int RollViaWidth(Rule rule) => _random.Next(100) < rule.Via.Width ? PickIntBetween(2, Math.Max(2, rule.Via.Height)) : 0;

    private int RollTimes(Rule rule) => _random.Next(100) < rule.Odds ? Math.Max(1, PickIntBetween(rule.Times.Width, rule.Times.Height)) : 0;

    private int PickIntBetween(int low, int high) => high <= low ? low : _random.Next(low, high + 1);

    private int[] GetGroup(Pick pick)
    {
        if (pick.Match is Match.Last)
            return _walks.TryGetValue(pick.Label, out int[]? walk) ? [walk[^1]] : [];

        if (pick.Match is Match.Wing)
            return FindParts(pick, 0);

        int[] local = FindParts(pick, _scope);
        return local.Length > 0 ? local : FindParts(pick, 0);
    }

    private int[] FindParts(Pick pick, int from) => Enumerable.Range(from, _parts.Count - from).Where(i => Matches(_parts[i], pick)).ToArray();

    private int GetWall(int a, int b) => GetWall(_parts[a].RectSpan, _parts[b].RectSpan);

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

    private void AddEdge(Rule rule)
    {
        var edges = _edges[(int)rule.Axis];
        int length = rule.Count > 0 ? edges[rule.Count] - edges[rule.Count - 1] : PickIntBetween(rule.Min.Width, rule.Max.Width) + RollViaWidth(rule);
        edges.Add((edges.Count == 0 ? 0 : edges[^1]) + length);
    }

    private void AddBox(Rule rule)
    {
        int gap = _side < 0 ? 0 : _gap;
        (int x0, int y0, int x1, int y1) = (_edges[0][rule.Area.Left] + gap, _edges[1][rule.Area.Top], _edges[0][rule.Area.Right] + gap, _edges[1][rule.Area.Bottom]);
        if (_isCentered && _parts.Count == _scope)
        {
            _offset = (_side < 2 ? _host.Height : _host.Width) / 2 - ((y0 + y1) / 2);
        }

        var rect = _side < 0 ? Rectangle.FromLTRB(x0, y0, x1, y1) : GetRectangleBeside(_host, _side, x0, _offset + y0, _side < 2 ? new Size(x1 - x0, y1 - y0) : new Size(y1 - y0, x1 - x0));

        int index = _parts.FindIndex(_scope, part => part.Id == rule.Name.Label && part.Number == rule.Number);
        if (!IsFree(rect, index, 0))
        {
            return;
        }

        index = index < 0 ? AddPart(rule.Name.Label, rule.Number, rule, rule.Phase < 0 ? _phase : rule.Phase, []) : index;
        _parts[index].Rects.Add(rect);
        if (IsBreakerRoom(rule))
        {
            ReserveBreakerSpace(index, rect);
        }
    }

    private void WalkRooms(Rule rule)
    {
        var labels = rule.Name.Labels.ToArray();
        int[][] stages = labels.Select(label => GetGroup(Pick.Of(label))).ToArray();
        int[] from = GetGroup(rule.Host);
        int[] ends = GetGroup(rule.To);
        int total = stages.Sum(stage => stage.Length);
        var path = new List<int>();
        int[] starts = stages[0].Where(room => _parts[room].Rule.Type != RoomType.Passage && (from.Length == 0 || from.Any(other => GetWall(room, other) >= MinWall))).ToArray();
        _random.Shuffle(starts);
        if (!starts.Any(ExtendPath))
        {
            return;
        }

        foreach ((int a, int b) in path.Zip(path.Skip(1)))
        {
            AddJoin(a, b, rule.Mark);
        }

        _parts[path[^1]].Rule = _parts[path[^1]].Rule with { Role = _parts[path[^1]].Rule.Role | rule.Role };
        for (int i = 0; i < stages.Length; i++)
        {
            _walks[labels[i]] = path.Where(stages[i].Contains).ToArray();
        }

        if (from.Length > 0)
        {
            JoinGroups(from, [path[0]], 1, rule.Mark);
        }

        bool ExtendPath(int room)
        {
            path.Add(room);
            int[] stage = stages.FirstOrDefault(rooms => rooms.Any(other => !path.Contains(other))) ?? [];
            int[] next = stage.Where(other => !path.Contains(other) && GetWall(room, other) >= MinWall).ToArray();
            _random.Shuffle(next);
            if ((path.Count == total && (ends.Length == 0 || ends.Any(end => GetWall(room, end) >= MinWall))) || next.Any(ExtendPath))
            {
                return true;
            }

            path.RemoveAt(path.Count - 1);
            return false;
        }
    }

    private void JoinGroups(int[] a, int[] b, int count, JoinMark mark)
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

        if (pairs.Length > 0)
        {
            return;
        }

        foreach (var pair in a.SelectMany(x => b.Select(y => new RoomPair(x, y))).OrderBy(_ => _random.Next()))
        {
            if (TryJoinByNeck(pair.A, pair.B, mark))
            {
                return;
            }
        }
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
                    if (!neck.IsEmpty && IsFree(neck, host, 0) && !HasZigzag(GetOutline(room, _parts[room].RectSpan, neck)))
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

    private void AttachRoom(Rule rule)
    {
        int[] hosts = (rule.IsLast && _walks.TryGetValue(rule.Host.Label, out int[]? walk) ? [walk[^1]] : GetGroup(rule.Host)).Where(candidate => rule.Depth == 0 || _parts[candidate].Depth < rule.Depth).ToArray();
        var found = new List<AttachSpot>();
        foreach (bool isAligned in new[] { true, false })
        {
            var choices = ListAttachChoices(rule, hosts, isAligned);
            choices.Sort((x, y) => x.Key.CompareTo(y.Key));
            foreach ((_, int index, var at, int side, var size, int gap, int offset) in choices)
            {
                var rect = GetRectangleBeside(at, side, gap, offset, size);
                var neck = gap > 0 ? GetNeck(at, rect) : Rectangle.Empty;
                if (!IsFree(rect, index, rule.Clear) || !AreEdgesSpaced(rect, -1, rule.IsGrown ? MinStep : (MinGapCells + _unitCells - 1) / _unitCells) || (gap > 0 && (neck.IsEmpty || !IsFree(neck, index, 0)))
                    || (rule.IsGrown && !KeepsJointWalls(index, _parts[index].RectSpan, rect)))
                {
                    continue;
                }

                found.Add(new AttachSpot(index, rect, neck, rule.Depth == 0 ? 0 : Enumerable.Range(_scope, _parts.Count - _scope).Count(other => other != index && _parts[other].Rects.Exists(otherRect => GetWall(otherRect, rect) > 0))));
                if (found.Count == 10)
                {
                    break;
                }
            }

            if (found.Count > 0)
            {
                break;
            }
        }

        if (found.Count == 0)
        {
            return;
        }

        (int host, var placed, var link, _) = found
            .OrderByDescending(item => item.Touching)
            .ThenBy(_ => _random.Next())
            .First();

        if (rule.IsGrown)
        {
            _parts[host].Rects.Add(placed);
            return;
        }

        var hostRule = _parts[host].Rule;
        int phase = rule.Phase == -2 ? hostRule.Phase : rule.Phase < 0 ? _phase : rule.Phase;
        var inherited = rule.Phase == -2 ? hostRule.Role & (RoomRole.SecondWing | RoomRole.PodWing) : RoomRole.None;
        int room = AddPart(rule.Name.Label, GetGroup(rule.Name).Length, rule with { Role = rule.Role | inherited }, phase, [placed], _parts[host].Depth + 1);
        AddLinked(host, room, link, rule.Mark);
    }

    private List<AttachChoice> ListAttachChoices(Rule rule, int[] hosts, bool isAligned)
    {
        var choices = new List<AttachChoice>();
        int[] gaps = rule.Via.Width == 0 ? [0] : Enumerable.Range(2, Math.Max(1, rule.Via.Height - 1)).Prepend(0).ToArray();
        foreach (int index in hosts)
        {
            foreach (var at in _parts[index].Rects)
            {
                for (int side = 0; side < 4; side++)
                {
                    if (rule.Sides != Sides.Any && !rule.Sides.HasFlag((Sides)(1 << side)))
                    {
                        continue;
                    }

                    double sideWeight = _side < 0 ? 1 : side == _side ? rule.Count + ((100 - rule.Count) / 4.0) : (100 - rule.Count) / 4.0;
                    int length = side < 2 ? at.Height : at.Width;
                    if (length < MinWall)
                    {
                        continue;
                    }

                    foreach (int gap in gaps)
                    {
                        double weight = sideWeight * (gap == 0 ? 100 - rule.Via.Width : rule.Via.Width / (gaps.Length - 1.0)) / (hosts.Length * _parts[index].Rects.Count);
                        foreach (var size in ListAttachSizes(rule, side))
                        {
                            int extent = side < 2 ? size.Height : size.Width;
                            double sizeWeight = rule.Name.Label == Label.Bump ? BumpWidthCells[extent * _unitCells] : 1;
                            if (!rule.IsGrown && extent < MinWall && rule.Mark is not (JoinMark.SecretCloset or JoinMark.SpawnCloset))
                            {
                                continue;
                            }

                            int slack = length - extent;
                            int[] aligned = gap > 0 || slack < 0 ? [slack / 2] : [0, slack, slack / 2];
                            var offsets = isAligned ? aligned : Enumerable.Range(MinWall - extent, Math.Max(0, length + extent - (2 * MinWall) + 1)).Except(aligned);
                            foreach (int offset in offsets)
                            {
                                choices.Add(new AttachChoice(-Math.Log(1 - _random.NextDouble()) / (weight * sizeWeight), index, at, side, size, gap, offset));
                            }
                        }
                    }
                }
            }
        }

        return choices;
    }

    private Dictionary<PartName, int> CommitLevel(Level level)
    {
        int first = level.Rooms.Count;
        var origin = new Point(_parts.Min(part => part.Rects.Min(rect => rect.Left)), _parts.Min(part => part.Rects.Min(rect => rect.Top)));
        int[] kept = Enumerable.Range(0, _parts.Count)
            .Where(i => !_necks.ContainsKey(i) && IsRoomPart(i))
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
            .Where(i => _parts[i].Rule.IsSealed && IsRoomPart(i))
            .ToArray();

        foreach (var part in _parts.Where(part => part.Id == Label.HoleSpace))
        {
            var strip = part.Rects[0];
            level.HoleSpaces[map[part.Number]] = strip with { Location = strip.Location - new Size(origin) };
        }

        foreach (var part in _parts.Where(part => part.Id == Label.BreakerSpace))
        {
            var space = part.Rects[0];
            level.BreakerSpace = space with { Location = space.Location - new Size(origin) };
        }

        level.CloseWalls(sealedRooms.Select(i => map[i]).Distinct().ToArray(), sealedRooms.Where(i => _parts[i].Rule.Role.HasFlag(RoomRole.PodWing)).Select(i => map[i]).ToHashSet());
        foreach (var join in _joins)
        {
            (int a, int b) = (map[join.A], map[join.B]);
            if (a != b)
            {
                level.AddJoin(a, b, join.Mark == JoinMark.None ? level.GetDefaultMark(a, b) : join.Mark);
            }
        }

        var names = new Dictionary<PartName, int>();
        foreach (int i in kept)
        {
            names.TryAdd(new PartName(_parts[i].Id, _parts[i].Number), map[i]);
        }

        return names;
    }

    private bool IsRoomPart(int index) => _parts[index].Id is not (Label.Court or Label.HoleSpace or Label.BreakerSpace);
}
