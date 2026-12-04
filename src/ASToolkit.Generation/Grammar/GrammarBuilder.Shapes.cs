using System.Drawing;
using System.Runtime.InteropServices;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Grammar;

internal sealed partial class GrammarBuilder
{
    private ReadOnlySpan<Rectangle> CutSpan => CollectionsMarshal.AsSpan(_cut);

    private static List<Rectangle> SubtractRectangles(Rectangle rect, ReadOnlySpan<Rectangle> bites)
    {
        var result = new List<Rectangle>();
        AddDifference(rect, bites, result);
        return result;
    }

    private static void AddDifference(Rectangle rect, ReadOnlySpan<Rectangle> bites, List<Rectangle> result)
    {
        int cutCount = bites.Length * 2 + 2;
        var cuts = cutCount <= MaxStackRects ? stackalloc int[cutCount] : new int[cutCount];
        var order = bites.Length <= MaxStackRects ? stackalloc int[bites.Length] : new int[bites.Length];
        int count = 0;
        foreach (var bite in bites)
        {
            cuts[count++] = bite.Top;
            cuts[count++] = bite.Bottom;
        }

        cuts[count++] = rect.Top;
        cuts[count++] = rect.Bottom;
        cuts.Sort();
        int unique = 0;
        for (int i = 0; i < count; i++)
        {
            if (unique == 0 || cuts[unique - 1] != cuts[i])
            {
                cuts[unique++] = cuts[i];
            }
        }

        for (int i = 0; i + 1 < unique; i++)
        {
            int crossing = 0;
            for (int biteIndex = 0; biteIndex < bites.Length; biteIndex++)
            {
                if (bites[biteIndex].Top > cuts[i] || bites[biteIndex].Bottom < cuts[i + 1])
                {
                    continue;
                }

                int at = crossing++;
                while (at > 0 && bites[order[at - 1]].Left > bites[biteIndex].Left)
                {
                    order[at] = order[at - 1];
                    at--;
                }

                order[at] = biteIndex;
            }

            int x = rect.Left;
            foreach (int biteIndex in order[..crossing])
            {
                if (bites[biteIndex].Left > x)
                {
                    result.Add(Rectangle.FromLTRB(x, cuts[i], bites[biteIndex].Left, cuts[i + 1]));
                }

                x = Math.Max(x, bites[biteIndex].Right);
            }

            if (x < rect.Right)
            {
                result.Add(Rectangle.FromLTRB(x, cuts[i], rect.Right, cuts[i + 1]));
            }
        }
    }

    private static int GetArea(ReadOnlySpan<Rectangle> rects)
    {
        int area = 0;
        foreach (var rect in rects)
        {
            area += rect.Width * rect.Height;
        }

        return area;
    }

    private static Rectangle GetBounds(ReadOnlySpan<Rectangle> rects)
    {
        var box = rects[0];
        for (int i = 1; i < rects.Length; i++)
        {
            box = Rectangle.Union(box, rects[i]);
        }

        return box;
    }

    private static bool IsCovered(ReadOnlySpan<Rectangle> rects, Rectangle area)
    {
        for (int y = area.Top; y < area.Bottom; y++)
        {
            for (int x = area.Left; x < area.Right; x++)
            {
                if (!IsCovered(rects, new Point(x, y)))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool IsCovered(ReadOnlySpan<Rectangle> rects, Point cell)
    {
        foreach (var rect in rects)
        {
            if (rect.Contains(cell))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasZigzag(ReadOnlySpan<Rectangle> rects)
    {
        var box = GetBounds(rects);
        return (!IsCovered(rects, new Point(box.Left, box.Top)) && !IsCovered(rects, new Point(box.Right - 1, box.Bottom - 1)))
            || (!IsCovered(rects, new Point(box.Right - 1, box.Top)) && !IsCovered(rects, new Point(box.Left, box.Bottom - 1)));
    }

    private static bool IsWhole(ReadOnlySpan<Rectangle> rects)
    {
        if (rects.Length == 0)
        {
            return false;
        }

        var reached = rects.Length <= MaxStackRects ? stackalloc bool[rects.Length] : new bool[rects.Length];
        var queue = rects.Length <= MaxStackRects ? stackalloc int[rects.Length] : new int[rects.Length];
        reached[0] = true;
        queue[0] = 0;
        int head = 0;
        int tail = 1;
        while (head < tail)
        {
            var current = rects[queue[head++]];
            for (int next = 0; next < rects.Length; next++)
            {
                if (!reached[next] && GetWall(current, rects[next]) > 0)
                {
                    reached[next] = true;
                    queue[tail++] = next;
                }
            }
        }

        return tail == rects.Length;
    }

    private static bool IsOutside(Rectangle bite, Rectangle box, ReadOnlySpan<Rectangle> others)
    {
        var grown = Rectangle.Inflate(bite, 2, 2);
        foreach (var other in others)
        {
            if (other.IntersectsWith(grown)
                || bite.Top == box.Top && other.IntersectsWith(new Rectangle(bite.Left, bite.Top - 1, bite.Width, 1))
                || bite.Bottom == box.Bottom && other.IntersectsWith(new Rectangle(bite.Left, bite.Bottom, bite.Width, 1))
                || bite.Left == box.Left && other.IntersectsWith(new Rectangle(bite.Left - 1, bite.Top, 1, bite.Height))
                || bite.Right == box.Right && other.IntersectsWith(new Rectangle(bite.Right, bite.Top, 1, bite.Height)))
            {
                return false;
            }
        }

        return true;
    }

    private static int GetCapacity(Rectangle rect, int minSide) => Math.Max(1, rect.Width / minSide) * Math.Max(1, rect.Height / minSide);

    private static bool IsSmallZigzag(ReadOnlySpan<Rectangle> rects) => GetArea(rects) <= 64 && HasZigzag(rects);

    private static bool IsLinedUp(int line, Rectangle other, int step) => IsSpaced(line, other.Left, step) && IsSpaced(line, other.Right, step);

    private static bool IsLinedUpAcross(int line, Rectangle other, int step) => IsSpaced(line, other.Top, step) && IsSpaced(line, other.Bottom, step);

    private static bool IsSpaced(int line, int edge, int step) => line == edge || Math.Abs(line - edge) >= step;

    private static (int Low, int High) GetFaceExtent(ReadOnlySpan<Rectangle> rects, Rectangle extra, int side, int line)
    {
        int low = int.MaxValue, high = int.MinValue;
        for (int i = 0; i <= rects.Length; i++)
        {
            var rect = i < rects.Length ? rects[i] : extra;
            if (!rect.IsEmpty && GetSideLine(rect, side) == line)
            {
                low = Math.Min(low, side < 2 ? rect.Top : rect.Left);
                high = Math.Max(high, side < 2 ? rect.Bottom : rect.Right);
            }
        }

        return (low, high);
    }

    private bool AreEdgesSpaced(Rectangle rect, int skip, int step)
    {
        var near = Rectangle.Inflate(rect, 1, 1);
        for (int i = 0; i < _parts.Count; i++)
        {
            if (i == skip || _parts[i].Rule.Kind == RoomKind.Joint)
            {
                continue;
            }

            foreach (var other in _parts[i].Rects)
            {
                if (other.IntersectsWith(near) && !(IsLinedUp(rect.Left, other, step) && IsLinedUp(rect.Right, other, step) && IsLinedUpAcross(rect.Top, other, step) && IsLinedUpAcross(rect.Bottom, other, step)))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private bool IsShapeKept(int index, List<Rectangle> rects, int taker, List<Rectangle> takerRects) =>
        !HasShortJoin(index, rects, taker, takerRects) && !HasShortNeck(index, CollectionsMarshal.AsSpan(rects)) && KeepsHoleFront(index, CollectionsMarshal.AsSpan(rects)) && !IsSmallZigzag(GetOutline(index, CollectionsMarshal.AsSpan(rects)))
        && GetArea(CollectionsMarshal.AsSpan(rects)) * _unitCells * _unitCells >= SmallestRoomCells.GetValueOrDefault(_parts[index].Rule.Type) && KeepsJointWalls(index, CollectionsMarshal.AsSpan(rects));

    private bool KeepsJointWalls(int index, ReadOnlySpan<Rectangle> rects, Rectangle extra = default)
    {
        var before = _parts[index].RectSpan;
        for (int other = 0; other < _parts.Count; other++)
        {
            if (other == index || !_parts[other].Rule.Role.HasFlag(RoomRole.Joint))
                continue;

            foreach (var joint in _parts[other].RectSpan)
            {
                foreach (var room in before)
                {
                    if (GetWall(room, joint) == 0)
                        continue;

                    int side = room.Right == joint.Left ? 0 : room.Left == joint.Right ? 1 : room.Bottom == joint.Top ? 2 : 3;
                    int line = GetSideLine(room, side);
                    if (GetFaceExtent(before, default, side, line) != GetFaceExtent(rects, extra, side, line))
                        return false;
                }
            }
        }

        return true;
    }

    private ReadOnlySpan<Rectangle> GetOutline(int index, ReadOnlySpan<Rectangle> rects, Rectangle extra = default)
    {
        _outline.Clear();
        _outline.AddRange(rects);
        foreach (var neck in _necks)
        {
            if (neck.Value == index)
            {
                _outline.AddRange(_parts[neck.Key].Rects);
            }
        }

        if (!extra.IsEmpty)
        {
            _outline.Add(extra);
        }

        return CollectionsMarshal.AsSpan(_outline);
    }

    private bool HasShortJoin(int index, List<Rectangle> rects, int taker, List<Rectangle> takerRects)
    {
        foreach (var join in _joins)
        {
            int other = join.A == index ? join.B : join.B == index ? join.A : -1;
            if (other < 0)
            {
                continue;
            }

            var otherRects = other == taker ? takerRects : _parts[other].Rects;
            if (GetWall(CollectionsMarshal.AsSpan(rects), CollectionsMarshal.AsSpan(otherRects)) < MinWall || (join.Mark == JoinMark.Jammed && !HasDoorway(join.A == index ? rects : otherRects, join.A == index ? otherRects : rects)))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasShortNeck(int index, ReadOnlySpan<Rectangle> rects)
    {
        foreach (var neck in _necks)
        {
            if (neck.Value == index && GetWall(rects, _parts[neck.Key].RectSpan) < MinWall)
            {
                return true;
            }
        }

        return false;
    }

    private void SplitRoom(Rule rule)
    {
        int host = _parts.FindIndex(_scope, part => part.Id == rule.Name.Label && part.Number == 0);
        if (host < 0)
        {
            return;
        }

        var rects = _parts[host].Rects;
        int minSide = rule.Min.Height;
        int spread = rule.Chance > 0 ? rule.Chance : 5;
        int count = PickIntBetween(rule.Min.Width, Math.Min(rule.Max.Width, rects.Sum(rect => GetCapacity(rect, minSide))));
        if (count < Math.Max(rule.Min.Width, rects.Count))
        {
            return;
        }

        int[] quotas = rects.Select(_ => 1).ToArray();
        for (int extra = count - rects.Count; extra > 0; extra--)
        {
            int roomiest = Enumerable.Range(0, rects.Count).MaxBy(i => GetCapacity(rects[i], minSide) - quotas[i]);
            quotas[roomiest]++;
        }

        var regions = new List<Rectangle>();
        int crosses = rule.Count;
        bool? firstAcross = null;
        for (int i = 0; i < rects.Count; i++)
        {
            if (!DivideRegion(rects[i], quotas[i], rule.Depth))
            {
                return;
            }
        }

        regions.Sort((x, y) => x.X != y.X ? x.X.CompareTo(y.X) : x.Y.CompareTo(y.Y));
        var source = _parts[host].Rule;
        _parts[host] = new Part(rule.Name.Label, 0, source) { Rects = [regions[0]] };
        for (int i = 1; i < regions.Count; i++)
        {
            _parts.Add(new Part(rule.Name.Label, i, source with { Role = source.Role & (RoomRole.SecondWing | RoomRole.PodWing) }) { Rects = [regions[i]] });
        }

        return;

        bool DivideRegion(Rectangle region, int pieces, int lead)
        {
            if (pieces == 1)
            {
                regions.Add(region);
                return true;
            }

            bool isWide = lead > 0 || (region.Width >= region.Height) != (_random.Next(5) == 0);
            isWide = pieces == 2 && crosses > 0 && firstAcross is not null ? !firstAcross.Value : isWide;
            foreach (bool isAcross in new[] { isWide, !isWide })
            {
                int length = isAcross ? region.Width : region.Height;
                int rows = Math.Max(1, (isAcross ? region.Height : region.Width) / minSide);
                int first = lead > 0 && lead < pieces ? lead : pieces / 2;
                int low = minSide * ((first + rows - 1) / rows);
                int high = length - (minSide * ((pieces - first + rows - 1) / rows));
                if (low > high)
                {
                    continue;
                }

                int center = length * first / pieces;
                int reach = length * spread / 100;
                int cut = Math.Clamp(_random.Next(center - reach, center + reach + 1), low, high);
                var step = isAcross ? new Size(1, 0) : new Size(0, 1);
                var across = isAcross ? new Size(0, region.Height) : new Size(region.Width, 0);
                crosses -= pieces == 2 && firstAcross is not null && isAcross != firstAcross ? 1 : 0;
                firstAcross ??= isAcross;
                return DivideRegion(new Rectangle(region.Location, step * cut + across), first, 0) && DivideRegion(new Rectangle(region.Location + step * cut, step * (length - cut) + across), pieces - first, 0);
            }

            return false;
        }
    }

    private void CutNotches(Rule rule)
    {
        int[] takers = GetGroup(rule.To);
        foreach (int index in GetGroup(rule.Name))
        {
            var part = _parts[index];
            int[] neighbors = takers.Where(other => other != index && GetWall(index, other) >= 2 * MinWall).ToArray();
            if (part.Rects.Count != 1 || (takers.Length > 0 && neighbors.Length == 0) || _random.Next(100) >= rule.Chance)
            {
                continue;
            }

            int taker = neighbors.Length > 0 ? neighbors[_random.Next(neighbors.Length)] : -1;

            var rect = part.Rects[0];
            var bites = taker < 0 ? DrawCornerBites(rect, rule) : DrawTab(rect, taker, rule);
            if (bites.Count == 0 || !bites.TrueForAll(bite => AreEdgesSpaced(bite, -1, MinStep)))
            {
                continue;
            }

            var cut = SubtractRectangles(rect, CollectionsMarshal.AsSpan(bites));
            var grown = taker < 0 ? [] : _parts[taker].Rects.Concat(bites).ToList();
            if (!IsShapeKept(index, cut, taker, grown) || (taker >= 0 && (!KeepsHoleFront(taker, CollectionsMarshal.AsSpan(grown)) || IsSmallZigzag(GetOutline(taker, CollectionsMarshal.AsSpan(grown))) || !KeepsJointWalls(taker, CollectionsMarshal.AsSpan(grown)))))
            {
                continue;
            }

            part.Rects = cut;
            if (taker >= 0)
            {
                _parts[taker].Rects = grown;
            }
        }
    }

    private void CutBites(Rule rule)
    {
        foreach (int index in GetGroup(rule.Name))
        {
            if (_random.Next(100) >= rule.Chance)
            {
                continue;
            }

            var box = GetBounds(_parts[index].RectSpan);
            for (int tries = 0, n = PickIntBetween(rule.Times.Width, rule.Times.Height + (box.Width * box.Height / 60)); tries < 12 && n > 0; tries++)
            {
                _others.Clear();
                for (int i = 0; i < _parts.Count; i++)
                {
                    if (i != index && _parts[i].Id != Label.Court)
                    {
                        _others.AddRange(_parts[i].Rects);
                    }
                }

                bool isCorner = _random.Next(3) > 0;
                int corner = _random.Next(4);
                int side = _random.Next(4);

                int w = PickBiteSize(rule, box.Width, box.Left, corner % 2 == 0, isHorizontal: false);
                int h = PickBiteSize(rule, box.Height, box.Top, corner < 2, isHorizontal: true);
                var bite = isCorner ? new Rectangle(corner % 2 == 0 ? box.Left : box.Right - w, corner < 2 ? box.Top : box.Bottom - h, w, h)
                    : side < 2 ? new Rectangle(side == 0 ? box.Right - w : box.Left, box.Top + ((box.Height - h) / 2), w, h) : new Rectangle(box.Left + ((box.Width - w) / 2), side == 2 ? box.Bottom - h : box.Top, w, h);
                bool isOutside = IsOutside(bite, box, CollectionsMarshal.AsSpan(_others));
                var before = _parts[index].Rects;
                bool isSpaced = AreEdgesSpaced(bite, -1, MinStep);
                _cut.Clear();
                foreach (var rect in before)
                {
                    if (rect.IntersectsWith(bite))
                    {
                        AddDifference(rect, [Rectangle.Intersect(bite, rect)], _cut);
                    }
                    else
                    {
                        _cut.Add(rect);
                    }
                }

                bool isAligned = isCorner || (HasLine(side < 2, side < 2 ? bite.Top : bite.Left) && HasLine(side < 2, side < 2 ? bite.Bottom : bite.Right));
                bool isKept = isOutside && (isAligned || (!rule.To.IsEmpty && Math.Max(bite.Width, bite.Height) * 3 <= Math.Min(bite.Width, bite.Height) * 5 && bite.Width * bite.Height <= IslandArea && FindParts(rule.To, _scope).Length < 2 && before.Exists(rect => rect.Contains(bite)))) && (isCorner || (side < 2 ? bite.Height <= box.Height - 6 && bite.Width <= box.Width - 4 : bite.Width <= box.Width - 6 && bite.Height <= box.Height - 4))
                    && IsWhole(CutSpan) && GetArea(CutSpan) * 100 >= box.Width * box.Height * MinFill && IsShapeKept(index, _cut, -1, []) && isSpaced;
                if (isKept)
                {
                    _parts[index].Rects = _cut.ToList();
                }
                if (isKept && !isAligned)
                {
                    AddJoin(index, AddPart(rule.To.Label, _parts.Count, rule with { IsSealed = true }, rule.Phase, [bite]), rule.Mark);
                }

                n -= isKept ? 1 : 0;
            }
        }

        bool HasLine(bool isHorizontal, int line) => _others.Exists(rect => isHorizontal ? rect.Top == line || rect.Bottom == line : rect.Left == line || rect.Right == line);
    }

    private int PickBiteSize(Rule rule, int length, int origin, bool isNear, bool isHorizontal)
    {
        _snaps.Clear();
        foreach (var rect in _others)
        {
            AddSnap(isHorizontal ? rect.Top : rect.Left);
            AddSnap(isHorizontal ? rect.Bottom : rect.Right);
        }

        return _snaps.Count > 0 ? _snaps[_random.Next(_snaps.Count)] : PickIntBetween(rule.Min.Width, Math.Max(rule.Min.Width, length * 50 / 100));

        void AddSnap(int line)
        {
            int size = isNear ? line - origin : origin + length - line;
            if (size >= rule.Min.Width && size <= length * 50 / 100)
            {
                _snaps.Add(size);
            }
        }
    }

    private List<Rectangle> DrawCornerBites(Rectangle rect, Rule rule)
    {
        int[][] bands = [[1], [1, 1, 1, 1, 1, 1, 1, 2], [1, 1, 2, 2, 2, 2, 3], [1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 5, 3, 4]];
        int area = rect.Width * rect.Height;
        int[] patterns = rule.Count > 0 ? [rule.Count] : bands[area <= 30 ? 0 : area <= 48 ? 1 : area <= 64 ? 2 : 3];
        int pattern = patterns[_random.Next(patterns.Length)];
        int first = _random.Next(4);
        int[] corners = pattern switch { 1 => [first], 2 => [first, first ^ 1], 5 => [first, 3 - first], 3 => Enumerable.Range(0, 4).Where(corner => corner != first).ToArray(), _ => [0, 1, 2, 3] };
        int cap = rule.Max.Width > 0 ? rule.Max.Width : int.MaxValue;
        int w = PickIntBetween(Math.Max(2, rect.Width / 10), Math.Min(Math.Min(rect.Width * 64 / 100, (rect.Width - 3) / (pattern == 1 ? 1 : 2)), cap));
        int h = PickIntBetween(Math.Max(2, rect.Height / 10), Math.Min(Math.Min(rect.Height * 64 / 100, (rect.Height - 3) / (pattern is 1 or 2 ? 1 : 2)), cap));
        bool isFit = rect is { Width: >= 6, Height: >= 6 } && w <= (rect.Width - 3) / (pattern == 1 ? 1 : 2) && h <= (rect.Height - 3) / (pattern is 1 or 2 ? 1 : 2);
        return isFit ? corners.Select(corner => new Rectangle(corner % 2 == 0 ? rect.Left : rect.Right - w, corner < 2 ? rect.Top : rect.Bottom - h, w, h)).ToList() : [];
    }

    private List<Rectangle> DrawTab(Rectangle rect, int taker, Rule rule)
    {
        int depth = rule.Min.Width > 0 ? PickIntBetween(rule.Min.Width, rule.Max.Width) : _random.Next(2, 4);
        int span = rule.Min.Height > 0 ? PickIntBetween(rule.Min.Height, rule.Max.Height) : _random.Next(3, 6);
        foreach (var other in _parts[taker].Rects.OrderBy(_ => _random.Next()))
        {
            int wall = GetWall(rect, other);
            span = Math.Min(span, wall / 2);
            bool isAcross = rect.Right == other.Left || other.Right == rect.Left;
            int low = isAcross ? Math.Max(rect.Top, other.Top) : Math.Max(rect.Left, other.Left);
            int room = (isAcross ? rect.Width : rect.Height) - 3;
            var ends = isAcross ? (rect.Top, rect.Bottom, other.Top, other.Bottom) : (rect.Left, rect.Right, other.Left, other.Right);
            int[] spots = Enumerable.Range(low, Math.Max(0, wall - span + 1))
                .Where(spot => new[] { spot - ends.Item1, ends.Item2 - spot - span, spot - ends.Item3, ends.Item4 - spot - span }.All(gap => gap != 1))
                .ToArray();

            if (span < MinWall || depth > room || spots.Length == 0)
            {
                continue;
            }

            int at = spots[_random.Next(spots.Length)];

            return [isAcross
                ? new Rectangle(rect.Right == other.Left ? rect.Right - depth : rect.Left, at, depth, span)
                : new Rectangle(at, rect.Bottom == other.Top ? rect.Bottom - depth : rect.Top, span, depth)];
        }

        return [];
    }
}
