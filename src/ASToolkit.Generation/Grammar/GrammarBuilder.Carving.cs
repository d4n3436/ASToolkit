using System.Drawing;
using System.Runtime.InteropServices;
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
            part.Rects = part.Rects.Select(rect => rect with { X = rect.Left + dx, Y = rect.Top }).ToList();
        }
    }

    private static Rectangle GetHoleStrip(Rectangle front) => front.Width == Level.HoleWallRun
        ? new Rectangle(front.X, front.Y - Level.HoleAlcoveDepth, Level.HoleWallRun, Level.HoleAlcoveDepth)
        : new Rectangle(front.Right, front.Y, Level.HoleAlcoveDepth, Level.HoleWallRun);

    private static bool HasDoorway(List<Rectangle> a, List<Rectangle> b) => FindRuns(a, b).Exists(run => Enumerable.Range(run.Span.X + 2, Math.Max(0, run.Span.Y - run.Span.X - 4)).Any(at =>
    {
        return Holds(a, Math.Min(run.Line, run.Line - run.Shift)) && Holds(b, Math.Min(run.Line + run.Shift, run.Line + (2 * run.Shift)));

        bool Holds(List<Rectangle> room, int x)
        {
            var front = new Rectangle(x, at - 1, 2, 3);
            return IsCovered(CollectionsMarshal.AsSpan(room), run.IsFlipped ? FlipRectangle(front) : front);
        }
    }));

    private static List<WallRun> FindRuns(List<Rectangle> a, List<Rectangle> b)
    {
        var runs = new List<WallRun>();
        foreach (bool flip in new[] { false, true })
        {
            var contacts = from x in a.Select(rect => flip ? FlipRectangle(rect) : rect) from y in b.Select(rect => flip ? FlipRectangle(rect) : rect) where x.Right == y.Left || x.Left == y.Right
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

    private void SlitWalls(Rule rule)
    {
        int[] group = GetGroup(rule.Name).Where(room => _parts[room].Rule.Type != RoomType.Passage).ToArray();
        var pairs = group
            .SelectMany(a => group.Where(b => b > a && !_joins.Contains(new RoomJoin(a, b, JoinMark.Jammed))).Select(b => new RoomPair(a, b)))
            .ToList();

        var throats = pairs
            .Where(pair => IsJoined(pair) && CountJoins(pair.A) > 1 && CountJoins(pair.B) > 1)
            .OrderBy(_ => _random.Next())
            .ToArray();

        int necks = 0;
        foreach (var pair in throats.TakeWhile(_ => necks < rule.Min.Width))
        {
            if (SlitPair(pair.A, pair.B, true, true))
            {
                necks++;
                pairs.Remove(pair);
            }
        }

        foreach (var pair in pairs.Where(pair => _random.Next(100) < (IsJoined(pair) ? rule.Count : rule.Chance)))
        {
            SlitPair(pair.A, pair.B, IsJoined(pair), false);
        }
    }

    private bool IsJoined(RoomPair pair) => _joins.Exists(join => (join.A == pair.A && join.B == pair.B) || (join.A == pair.B && join.B == pair.A));

    private int CountJoins(int room) => _joins.Count(join => join.A == room || join.B == room);

    private void JamWalls(Rule rule)
    {
        int[] group = GetGroup(rule.Name);
        var jams = group
            .SelectMany(a => group.Where(b => b > a && !_joins.Exists(join => join.A == a && join.B == b)).Select(b => new RoomPair(a, b)))
            .Where(pair => HasDoorway(_parts[pair.A].Rects, _parts[pair.B].Rects))
            .OrderBy(_ => _random.Next())
            .Take(rule.Count)
            .ToArray();

        foreach (var jam in jams)
        {
            AddJoin(jam.A, jam.B, JoinMark.Jammed);
        }
    }

    private bool SlitPair(int a, int b, bool isJoined, bool requireThroat)
    {
        bool isCut = false;
        var courts = _parts
            .Where(part => part.Id == Label.Court)
            .SelectMany(part => part.Rects)
            .ToArray();

        var runs = FindRuns(_parts[a].Rects, _parts[b].Rects);
        foreach (var run in runs.Where(run => runs.TrueForAll(other => other.IsFlipped == run.IsFlipped && other.Line == run.Line && other.Shift == run.Shift)
            && !courts.Any(court => (run.IsFlipped ? FlipRectangle(court) : court).IntersectsWith(new Rectangle(Math.Min(run.Line, run.Line + run.Shift), run.Span.X - 1, 2, run.Span.Y - run.Span.X + 2)))).ToArray())
        {
            if (!requireThroat)
            {
                int width = _random.Next(100) < SlitWide ? 2 : 1;
                int stub = isJoined ? NeckWidths[_random.Next(NeckWidths.Length)] : 0;
                int room = run.Span.Y - run.Span.X - stub - (2 * MinWall);
                int at = stub == 0 ? run.Span.Y : _random.Next(100) < NeckMiddle && room >= 0 ? run.Span.X + MinWall + _random.Next(room + 1) : _random.Next(2) == 0 ? run.Span.X : run.Span.Y - stub;
                isCut |= CutSlit(a, b, run, width, stub, at, false);
                continue;
            }

            int neck = NeckWidths[_random.Next(NeckWidths.Length)];
            int[] spots = Enumerable.Range(run.Span.X, Math.Max(0, run.Span.Y - run.Span.X - neck + 1))
                .Where(at => at == run.Span.X || at == run.Span.Y - neck || (at >= run.Span.X + MinWall && at <= run.Span.Y - neck - MinWall))
                .OrderBy(_ => _random.Next())
                .ToArray();

            foreach (int width in _random.Next(100) < SlitWide ? new[] { 2, 1 } : [1, 2])
            {
                if (spots.Any(at => CutSlit(a, b, run, width, neck, at, true)))
                {
                    return true;
                }
            }
        }

        return isCut;
    }

    private bool CutSlit(int a, int b, WallRun run, int width, int stub, int at, bool requireThroat)
    {
        foreach (int source in _random.Next(2) == 0 ? new[] { a, b } : new[] { b, a })
        {
            int toward = source == a ? run.Shift : -run.Shift;
            int x = (source == a ? run.Line : run.Line + run.Shift) - ((source == a) == (run.Shift == 1) ? width - 1 : 0);
            int depth = 5 + width;
            var pieces = new[] { run.Span with { Y = at }, run.Span with { X = at + stub } }
                .Where(piece => piece.Y - piece.X >= MinWall)
                .ToArray();

            var before = _parts[source].Rects;
            int other = source == a ? b : a;
            if (pieces.Length == 0 || !pieces.All(piece => IsCovered(_parts[other].RectSpan, Orient(new Rectangle(x + (toward * width), piece.X, width, piece.Y - piece.X))) && IsCovered(_parts[source].RectSpan, Orient(new Rectangle(toward > 0 ? x + width - depth : x, piece.X, depth, piece.Y - piece.X)))))
            {
                continue;
            }

            var holes = pieces
                .Select(piece => Orient(new Rectangle(x, piece.X, width, piece.Y - piece.X)))
                .ToArray();

            var cut = before.SelectMany(rect => SubtractRectangles(rect, holes.Where(rect.IntersectsWith).Select(hole => Rectangle.Intersect(rect, hole)).ToArray())).ToList();
            var beyond = Orient(new Rectangle(x, at == run.Span.X ? run.Span.X - 1 : run.Span.Y, 1, 1));
            bool isThroat = holes.Length == 2 || !before.Exists(rect => rect.Contains(beyond));
            if ((isThroat || !requireThroat) && !HasShortJoin(source, cut, -1, []) && !HasShortNeck(source, CollectionsMarshal.AsSpan(cut)) && KeepsHoleFront(source, CollectionsMarshal.AsSpan(cut)))
            {
                _parts[source].Rects = cut;
                return true;
            }
        }

        return false;

        Rectangle Orient(Rectangle rect) => run.IsFlipped ? FlipRectangle(rect) : rect;
    }

    private void CarveIsland(Rule rule)
    {
        int index = GetGroup(rule.Name)
            .Where(i => _parts[i].Rule.Type != RoomType.Passage)
            .OrderByDescending(i => _parts[i].Rects.Sum(rect => rect.Width * rect.Height))
            .FirstOrDefault(i => _parts[i].Rects.Exists(IsEligible), -1);

        if (index < 0)
        {
            return;
        }

        var host = _parts[index].Rects.Where(IsEligible).MaxBy(rect => rect.Width * rect.Height);
        int length = Math.Max(host.Width, host.Height);
        int across = Math.Min(host.Width, host.Height);
        int count = Math.Min(rule.Count, length / 10);
        var holes = Enumerable.Range(0, count)
            .Select(k => (length * ((2 * k) + 1) / (2 * count)) - 2)
            .Select(at => host.Width >= host.Height
            ? new Rectangle(host.Left + at, host.Top + ((across - 4) / 2), 4, 4) : new Rectangle(host.Left + ((across - 4) / 2), host.Top + at, 4, 4))
            .ToArray();

        _parts[index].Rects = _parts[index].Rects
            .Where(rect => rect != host)
            .Concat(SubtractRectangles(host, holes))
            .ToList();

        for (int k = 0; k < holes.Length; k++)
        {
            AddJoin(index, AddPart(rule.To.Label, k, rule with { IsSealed = true }, rule.Phase < 0 ? _parts[index].Rule.Phase : rule.Phase, [holes[k]]), rule.Mark);
        }

        bool IsEligible(Rectangle rect) => Math.Min(rect.Width, rect.Height) >= 10 && Math.Max(rect.Width, rect.Height) >= 10;
    }

    private void CarvePillars(Rule rule)
    {
        int[] group = GetGroup(rule.Name);
        if (group.Length == 0)
        {
            return;
        }

        int index = group[0];
        var host = _parts[index].Rects.MaxBy(rect => rect.Width * rect.Height);
        int length = Math.Max(host.Width, host.Height);
        int across = Math.Min(host.Width, host.Height);
        int thickness = _random.Next(rule.Min.Height, rule.Max.Height + 1);
        int extent = _random.Next(rule.Min.Width, rule.Max.Width + 1);
        int step = length / (rule.Count + 1);
        if (across - thickness < 2 * rule.Clear || step - extent < rule.Clear)
        {
            return;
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
            .Concat(SubtractRectangles(host, CollectionsMarshal.AsSpan(holes)))
            .ToList();
    }

    private void TrimHub(Rule rule)
    {
        int[] hubs = GetGroup(rule.Name);
        if (hubs.Length == 0)
        {
            return;
        }

        int hub = hubs[0];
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
        _parts[hub].Rects[0] = Rectangle.FromLTRB(box.Left + cutWest, box.Top, box.Right - cutEast, box.Bottom);
    }

    private void ReserveHoleWalls(Rule rule)
    {
        int[] rooms = GetGroup(rule.Name)
            .Where(room => _parts[room].Rule.Type != RoomType.Passage && (_parts[room].Rule.Role & (RoomRole.Secret | RoomRole.Start | RoomRole.Key | RoomRole.Trigger)) == 0 && !_holeFronts.ContainsKey(room))
            .OrderBy(room => _parts[room].Rule.Role.HasFlag(RoomRole.LockedSite) ? 0 : 1)
            .ThenBy(_ => _random.Next())
            .ToArray();

        foreach (int room in rooms.Where(room => _parts[room].Rule.Role.HasFlag(RoomRole.LockedSite) || _holeFronts.Count < HoleRoomsPerSite * _sites))
        {
            ReserveHoleFront(room);
        }

        var store = new Rule(Operation.Attach, Label.Store, rule.Name, Min: new(SiteStoreSide, SiteStoreSide), Max: new(SiteStoreSide + 1, SiteStoreSide + 1), Type: RoomType.Storage, Sides: Sides.North | Sides.East, Clear: 3, Phase: -2);
        int count = -1;
        while (_holeFronts.Count < _sites && _parts.Count != count)
        {
            count = _parts.Count;
            AttachRoom(store);
            if (_parts.Count > count)
            {
                ReserveHoleFront(FindPartIndex(store.Name.Label, count));
            }
        }
    }

    private int FindPartIndex(Label label, int from) => _parts.FindIndex(from, part => part.Id == label);

    private void ReserveHoleFront(int room)
    {
        var fronts = FindHoleFronts(room);
        if (fronts.Count > 0)
        {
            var front = fronts[_random.Next(fronts.Count)];
            _parts.Add(new Part(Label.HoleSpace, room, new Rule(Operation.HoleWall, Kind: RoomKind.Joint)) { Rects = [GetHoleStrip(front)] });
            _holeFronts[room] = front;
        }
    }

    private bool KeepsHoleFront(int room, ReadOnlySpan<Rectangle> rects) => !_holeFronts.TryGetValue(room, out var front) || IsCovered(rects, front);

    private List<Rectangle> FindHoleFronts(int room)
    {
        var fronts = new List<Rectangle>();
        foreach (var rect in _parts[room].Rects)
        {
            for (int x = rect.Left; x + Level.HoleWallRun <= rect.Right; x++)
            {
                AddFront(new Rectangle(x, rect.Top, Level.HoleWallRun, Level.HoleFrontDepth));
            }

            for (int y = rect.Top; y + Level.HoleWallRun <= rect.Bottom; y++)
            {
                AddFront(new Rectangle(rect.Right - Level.HoleFrontDepth, y, Level.HoleFrontDepth, Level.HoleWallRun));
            }
        }

        return fronts;

        void AddFront(Rectangle front)
        {
            var strip = GetHoleStrip(front);
            if (IsCovered(_parts[room].RectSpan, front) && _parts.TrueForAll(part => !part.Rects.Exists(strip.IntersectsWith) && (part.Id != Label.HoleSpace || !Rectangle.Inflate(part.Rects[0], Level.HoleGap, Level.HoleGap).IntersectsWith(strip))))
            {
                fronts.Add(front);
            }
        }
    }
}
