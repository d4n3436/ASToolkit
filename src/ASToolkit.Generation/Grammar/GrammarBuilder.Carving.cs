using System.Drawing;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Grammar;

internal sealed partial class GrammarBuilder
{
    private static Rectangle FlipRectangle(Rectangle rect) => new(rect.Y, rect.X, rect.Height, rect.Width);

    private static bool IsClear(Part[] moved, int dx, Rectangle[] fixedRects) => moved.SelectMany(part => part.Rects).All(rect => fixedRects.All(other =>
        Math.Max(Math.Max(other.Left - rect.Right - dx, rect.Left + dx - other.Right), Math.Max(other.Top - rect.Bottom, rect.Top - other.Bottom)) >= MinWall));

    private static void ShiftParts(Part[] parts, int dx)
    {
        foreach (var part in parts)
        {
            part.Rects = part.Rects.Select(rect => new Rectangle(rect.Left + dx, rect.Top, rect.Width, rect.Height)).ToList();
        }
    }

    private bool SlitWalls(Rule rule)
    {
        int[] group = GetGroup(rule.Name).Where(room => _parts[room].Rule.Type != RoomType.Passage).ToArray();
        int necks = 0;
        foreach ((int a, int b, bool isJoined) in group.SelectMany(a => group.Where(b => b > a && !_joins.Contains(new RoomJoin(a, b, JoinMark.Jammed))).Select(b => (a, b, _joins.Exists(join => (join.A == a && join.B == b) || (join.A == b && join.B == a))))).Where(pair => _random.Next(100) < (pair.Item3 ? rule.Count : rule.Chance)))
        {
            _isThroat = false;
            necks += SlitPair(a, b, isJoined) && isJoined && _isThroat && new[] { a, b }.All(room => _joins.Count(join => join.A == room || join.B == room) > 1) ? 1 : 0;
        }

        return necks >= MinNecks;
    }

    private bool JamWalls(Rule rule)
    {
        int[] group = GetGroup(rule.Name);
        var pairs = group.SelectMany(a => group.Where(b => b > a && !_joins.Exists(join => join.A == a && join.B == b)).Select(b => (a, b))).Where(pair => HasDoorway(pair.a, pair.b));
        var jams = pairs
            .OrderBy(_ => _random.Next())
            .Take(rule.Count)
            .ToArray();

        foreach ((int a, int b) in jams)
        {
            AddJoin(a, b, JoinMark.Jammed);
        }

        return jams.Length > 0;
    }

    private bool HasDoorway(int a, int b) => FindRuns(a, b).Exists(run => Enumerable.Range(run.Span.X + 2, Math.Max(0, run.Span.Y - run.Span.X - 4)).Any(at =>
    {
        return Holds(a, Math.Min(run.Line, run.Line - run.Shift)) && Holds(b, Math.Min(run.Line + run.Shift, run.Line + (2 * run.Shift)));

        bool Holds(int room, int x)
        {
            var front = new Rectangle(x, at - 1, 2, 3);
            return _parts[room].Rects.Exists(rect => rect.Contains(run.IsFlipped ? FlipRectangle(front) : front));
        }
    }));

    private bool SlitPair(int a, int b, bool isJoined)
    {
        bool isCut = false;
        var courts = _parts
            .Where(part => part.Id == Label.Court)
            .SelectMany(part => part.Rects)
            .ToArray();

        var runs = FindRuns(a, b);
        foreach (var run in runs.Where(run => runs.TrueForAll(other => other.IsFlipped == run.IsFlipped && other.Line == run.Line && other.Shift == run.Shift)
            && !courts.Any(court => (run.IsFlipped ? FlipRectangle(court) : court).IntersectsWith(new Rectangle(Math.Min(run.Line, run.Line + run.Shift), run.Span.X - 1, 2, run.Span.Y - run.Span.X + 2)))).ToArray())
        {
            isCut |= CutSlit(a, b, isJoined, run.IsFlipped, run.Line, run.Shift, run.Span);
        }

        return isCut;
    }

    private List<WallRun> FindRuns(int a, int b)
    {
        var runs = new List<WallRun>();
        foreach (bool flip in new[] { false, true })
        {
            var contacts = from x in _parts[a].Rects.Select(rect => flip ? FlipRectangle(rect) : rect) from y in _parts[b].Rects.Select(rect => flip ? FlipRectangle(rect) : rect) where x.Right == y.Left || x.Left == y.Right
                           let overlap = new Point(Math.Max(x.Top, y.Top), Math.Min(x.Bottom, y.Bottom)) where overlap.Y > overlap.X
                           select (Line: x.Right == y.Left ? x.Right - 1 : x.Left, Shift: x.Right == y.Left ? 1 : -1, Span: overlap);
            foreach (var group in contacts.GroupBy(contact => (contact.Line, contact.Shift)))
            {
                var spans = group
                    .Select(contact => contact.Span)
                    .OrderBy(piece => piece.X)
                    .ToArray();

                for (int i = 0; i < spans.Length; i++)
                {
                    (int first, int end) = (spans[i].X, spans[i].Y);
                    for (; i + 1 < spans.Length && spans[i + 1].X <= end; i++)
                    {
                        end = Math.Max(end, spans[i + 1].Y);
                    }

                    runs.Add(new WallRun(flip, group.Key.Line, group.Key.Shift, new Point(first, end)));
                }
            }
        }

        return runs;
    }

    private bool CutSlit(int a, int b, bool isJoined, bool isFlipped, int line, int shift, Point span)
    {
        int width = _random.Next(100) < SlitWide ? 2 : 1;
        int stub = isJoined ? NeckWidths[_random.Next(NeckWidths.Length)] : 0;
        int room = span.Y - span.X - stub - (2 * MinWall);
        int at = stub == 0 ? span.Y : _random.Next(100) < NeckMiddle && room >= 0 ? span.X + MinWall + _random.Next(room + 1) : _random.Next(2) == 0 ? span.X : span.Y - stub;
        foreach (int source in _random.Next(2) == 0 ? new[] { a, b } : new[] { b, a })
        {
            int x = (source == a ? line : line + shift) - ((source == a) == (shift == 1) ? width - 1 : 0);
            var holes = new[] { new Point(span.X, at), new Point(at + stub, span.Y) }
                .Where(piece => piece.Y - piece.X >= MinWall)
                .Select(piece => new Rectangle(x, piece.X, width, piece.Y - piece.X))
                .Select(hole => isFlipped ? FlipRectangle(hole) : hole)
                .ToArray();

            var before = _parts[source].Rects;
            if (holes.Length == 0 || holes.Any(hole => !_parts[source == a ? b : a].Rects.Exists(rect => rect.Contains(Across(hole)))) || before.Where(rect => holes.Any(rect.IntersectsWith)).Any(rect => (isFlipped ? rect.Height : rect.Width) < 5 + width))
                continue;

            _parts[source].Rects = before.SelectMany(rect => SubtractRectangles(rect, holes.Where(rect.IntersectsWith).Select(hole => Rectangle.Intersect(rect, hole)).ToList())).ToList();
            if (_joins.TrueForAll(join => (join.A != source && join.B != source) || (GetWall(join.A, join.B) >= MinWall && (join.Mark != JoinMark.Jammed || HasDoorway(join.A, join.B)))) && _necks.All(neck => neck.Value != source || GetWall(neck.Key, source) >= MinWall))
            {
                var beyond = new Rectangle(x, at == span.X ? span.X - 1 : span.Y, 1, 1);
                _isThroat |= holes.Length == 2 || !before.Exists(rect => rect.Contains(isFlipped ? FlipRectangle(beyond) : beyond));
                return true;
            }

            _parts[source].Rects = before;
            continue;
            
            Rectangle Across(Rectangle hole) => hole with { X = hole.X + (isFlipped ? 0 : (source == a ? shift : -shift) * width), Y = hole.Y + (isFlipped ? (source == a ? shift : -shift) * width : 0) };
        }

        return false;
    }

    private bool CarveIsland(Rule rule)
    {
        int index = GetGroup(rule.Name)
            .Where(i => _parts[i].Rule.Type != RoomType.Passage)
            .OrderByDescending(i => _parts[i].Rects.Sum(rect => rect.Width * rect.Height))
            .FirstOrDefault(i => _parts[i].Rects.Exists(IsEligible), -1);

        if (index < 0)
        {
            return false;
        }

        var host = _parts[index].Rects.Where(IsEligible).MaxBy(rect => rect.Width * rect.Height);
        int length = Math.Max(host.Width, host.Height);
        int across = Math.Min(host.Width, host.Height);
        int count = Math.Min(rule.Count, length / 10);
        var holes = Enumerable.Range(0, count)
            .Select(k => (length * ((2 * k) + 1) / (2 * count)) - 2)
            .Select(at => host.Width >= host.Height
            ? new Rectangle(host.Left + at, host.Top + ((across - 4) / 2), 4, 4) : new Rectangle(host.Left + ((across - 4) / 2), host.Top + at, 4, 4))
            .ToList();

        _parts[index].Rects = _parts[index].Rects
            .Where(rect => rect != host)
            .Concat(SubtractRectangles(host, holes))
            .ToList();

        for (int k = 0; k < holes.Count; k++)
        {
            AddJoin(index, AddPart(rule.To.Label, k, rule with { IsSealed = true }, rule.Phase < 0 ? _parts[index].Rule.Phase : rule.Phase, [holes[k]]), rule.Mark);
        }

        return true;
        bool IsEligible(Rectangle rect) => Math.Min(rect.Width, rect.Height) >= 10 && Math.Max(rect.Width, rect.Height) >= 10;
    }

    private bool CarvePillars(Rule rule)
    {
        int index = GetGroup(rule.Name)[0];
        var host = _parts[index].Rects.MaxBy(rect => rect.Width * rect.Height);
        int length = Math.Max(host.Width, host.Height);
        int across = Math.Min(host.Width, host.Height);
        int thickness = _random.Next(rule.Min.Height, rule.Max.Height + 1);
        int extent = _random.Next(rule.Min.Width, rule.Max.Width + 1);
        int step = length / (rule.Count + 1);
        if (across - thickness < 2 * rule.Clear || step - extent < rule.Clear)
        {
            return false;
        }

        var holes = new List<Rectangle>();
        for (int k = 0; k < rule.Count; k++)
        {
            int at = ((length - extent) / 2) + ((2 * k) - rule.Count + 1) * step / 2;
            int side = (across - thickness) / 2;
            holes.Add(host.Width >= host.Height ? new Rectangle(host.Left + at, host.Top + side, extent, thickness) : new Rectangle(host.Left + side, host.Top + at, thickness, extent));
        }

        _parts[index].Rects = _parts[index].Rects
            .Where(rect => rect != host)
            .Concat(SubtractRectangles(host, holes))
            .ToList();

        return true;
    }

    private bool TrimHub(Rule rule)
    {
        int hub = GetGroup(rule.Name)[0];
        var box = _parts[hub].Rects[0];
        var west = _parts.Where(part => part.Id is Label.Start or Label.Neck).ToArray();
        var east = _parts.Where(part => part.Rule.Role.HasFlag(RoomRole.SecondWing) || part.Rule.Kind == RoomKind.Joint).ToArray();
        var others = _parts
            .Where((part, i) => i != hub && !west.Contains(part) && !east.Contains(part))
            .SelectMany(part => part.Rects)
            .ToArray();

        var pods = others.Where(rect => rect.Right > box.Left && rect.Left < box.Right).ToArray();
        int cutWest = pods.Length == 0 ? 0 : Math.Max(0, pods.Min(rect => rect.Left) - MinWall - box.Left);
        int cutEast = pods.Length == 0 ? 0 : Math.Max(0, box.Right - pods.Max(rect => rect.Right) - MinWall);
        cutEast = Enumerable.Range(0, cutEast + 1)
            .Reverse()
            .First(cut => cut == 0 || IsClear(east, -cut, others));

        cutWest = Enumerable.Range(0, cutWest + 1)
            .Reverse()
            .First(cut => cut == 0 || IsClear(west, cut, others));

        ShiftParts(west, cutWest);
        ShiftParts(east, -cutEast);
        _parts[hub].Rects = [Rectangle.FromLTRB(box.Left + cutWest, box.Top, box.Right - cutEast, box.Bottom)];
        return true;
    }
}
