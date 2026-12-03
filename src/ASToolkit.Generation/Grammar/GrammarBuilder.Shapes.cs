using System.Drawing;
using System.Runtime.InteropServices;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Grammar;

internal sealed partial class GrammarBuilder
{
    private static List<Rectangle> SubtractRectangles(Rectangle rect, List<Rectangle> bites)
    {
        var result = new List<Rectangle>();
        AddDifference(rect, CollectionsMarshal.AsSpan(bites), result);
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

    private static bool IsAwkward(List<Rectangle> rects, bool hasJogs = false) => (!hasJogs && HasJog(rects)) || (GetArea(rects) <= 64 && HasZigzag(rects));

    private static int GetArea(List<Rectangle> rects)
    {
        int area = 0;
        foreach (var rect in rects)
        {
            area += rect.Width * rect.Height;
        }

        return area;
    }

    private static Rectangle GetBounds(List<Rectangle> rects)
    {
        var box = rects[0];
        for (int i = 1; i < rects.Count; i++)
        {
            box = Rectangle.Union(box, rects[i]);
        }

        return box;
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

    private static bool HasZigzag(List<Rectangle> rects)
    {
        var box = GetBounds(rects);
        var span = CollectionsMarshal.AsSpan(rects);
        return (!IsCovered(span, new Point(box.Left, box.Top)) && !IsCovered(span, new Point(box.Right - 1, box.Bottom - 1)))
            || (!IsCovered(span, new Point(box.Right - 1, box.Top)) && !IsCovered(span, new Point(box.Left, box.Bottom - 1)));
    }

    private static bool HasJog(List<Rectangle> rects)
    {
        var span = CollectionsMarshal.AsSpan(rects);
        foreach (var rect in span)
        {
            for (int y = rect.Top; y < rect.Bottom; y++)
            {
                for (int x = rect.Left; x < rect.Right; x++)
                {
                    var cell = new Point(x, y);
                    foreach (var step in JogSteps)
                    {
                        if (IsJog(span, cell, step, new Size(step.Height, step.Width)) || IsJog(span, cell, step, new Size(-step.Height, -step.Width)))
                        {
                            return true;
                        }
                    }
                }
            }
        }

        return false;
    }

    private static bool IsJog(ReadOnlySpan<Rectangle> rects, Point cell, Size step, Size across) =>
        !IsCovered(rects, cell + step) && IsCovered(rects, cell + across) && IsCovered(rects, cell + across + step) && !IsCovered(rects, cell + across + step + step);

    private static bool IsWhole(List<Rectangle> rects)
    {
        if (rects.Count == 0)
        {
            return false;
        }

        var reached = rects.Count <= MaxStackRects ? stackalloc bool[rects.Count] : new bool[rects.Count];
        var queue = rects.Count <= MaxStackRects ? stackalloc int[rects.Count] : new int[rects.Count];
        reached[0] = true;
        queue[0] = 0;
        int head = 0;
        int tail = 1;
        while (head < tail)
        {
            var current = rects[queue[head++]];
            for (int next = 0; next < rects.Count; next++)
            {
                if (!reached[next] && GetWall(current, rects[next]) > 0)
                {
                    reached[next] = true;
                    queue[tail++] = next;
                }
            }
        }

        return tail == rects.Count;
    }

    private static bool HasLine(List<Rectangle> rects, bool isHorizontal, int line)
    {
        foreach (var rect in rects)
        {
            if (isHorizontal ? rect.Top == line || rect.Bottom == line : rect.Left == line || rect.Right == line)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsOutside(Rectangle bite, Rectangle box, List<Rectangle> others)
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

    private static bool HasContainingRectangle(List<Rectangle> rects, Rectangle inner)
    {
        foreach (var rect in rects)
        {
            if (rect.Contains(inner))
            {
                return true;
            }
        }

        return false;
    }

    private List<Rectangle> GetOutline(int index)
    {
        _outline.Clear();
        _outline.AddRange(_parts[index].Rects);
        foreach (var neck in _necks)
        {
            if (neck.Value == index)
            {
                _outline.AddRange(_parts[neck.Key].Rects);
            }
        }

        return _outline;
    }

    private List<Rectangle> GetOutlineWith(int index, Rectangle extra)
    {
        var outline = GetOutline(index);
        outline.Add(extra);
        return outline;
    }

    private List<Rectangle> GetShapeWith(int index, Rectangle extra)
    {
        _shape.Clear();
        _shape.AddRange(_parts[index].Rects);
        _shape.Add(extra);
        return _shape;
    }

    private bool HasShortJoin(int index)
    {
        foreach (var join in _joins)
        {
            if ((join.A == index || join.B == index) && GetWall(join.A, join.B) < MinWall)
            {
                return true;
            }
        }

        return false;
    }

    private bool HasShortNeck(int index)
    {
        foreach (var neck in _necks)
        {
            if (neck.Value == index && GetWall(neck.Key, index) < MinWall)
            {
                return true;
            }
        }

        return false;
    }

    private bool SplitRoom(Rule rule)
    {
        int host = _parts.FindIndex(_scope, part => part.Id == rule.Name.Label && part.Number == 0);
        var regions = new List<Rectangle>(_parts[host].Rects);
        int count = PickIntBetween(rule.Min.Width, rule.Max.Width);
        while (regions.Count < count)
        {
            int at = regions.IndexOf(regions.MaxBy(candidate => candidate.Width * candidate.Height));
            var region = regions[at];
            bool isWide = (region.Width >= region.Height) != (_random.Next(5) == 0);
            bool isCut = false;
            foreach (bool isAcross in new[] { isWide, !isWide }.TakeWhile(_ => !isCut))
            {
                int length = isAcross ? region.Width : region.Height;
                int spread = rule.Chance > 0 ? rule.Chance : 5;
                int low = Math.Max(rule.Min.Height, length * (50 - spread) / 100);
                int high = Math.Min(length - rule.Min.Height, length * (50 + spread) / 100);
                if (high < low)
                {
                    continue;
                }

                int cut = _random.Next(low, high + 1);
                var step = isAcross ? new Size(1, 0) : new Size(0, 1);
                var across = isAcross ? new Size(0, region.Height) : new Size(region.Width, 0);
                regions[at] = new Rectangle(region.Location, step * cut + across);
                regions.Add(new Rectangle(region.Location + step * cut, step * (length - cut) + across));
                isCut = true;
            }

            if (!isCut && regions.Count >= rule.Min.Width)
            {
                break;
            }

            if (!isCut)
            {
                return false;
            }
        }

        regions.Sort((x, y) => x.X != y.X ? x.X.CompareTo(y.X) : x.Y.CompareTo(y.Y));
        var source = _parts[host].Rule;
        _parts[host] = new Part(rule.Name.Label, 0, source) { Rects = [regions[0]] };
        for (int i = 1; i < regions.Count; i++)
        {
            _parts.Add(new Part(rule.Name.Label, i, source with { Role = source.Role & (RoomRole.SecondWing | RoomRole.PodWing) }) { Rects = [regions[i]] });
        }

        return true;
    }

    private bool CutNotches(Rule rule)
    {
        int[] takers = GetGroup(rule.To);
        foreach (int index in GetGroup(rule.Name))
        {
            var part = _parts[index];
            int taker = takers.Length > 0 ? takers[_random.Next(takers.Length)] : -1;
            if (part.Rects.Count != 1 || taker == index || _random.Next(100) >= rule.Chance)
            {
                continue;
            }

            var rect = part.Rects[0];
            var bites = taker < 0 ? DrawCornerBites(rect, rule) : DrawTab(rect, taker, rule);
            part.Rects = SubtractRectangles(rect, bites);
            _parts[taker < 0 ? index : taker].Rects.AddRange(taker < 0 ? [] : bites);
            if (bites.Count == 0 || HasShortJoin(index) || HasShortNeck(index) || IsAwkward(GetOutline(index), rule.HasJogs) || (taker >= 0 && IsAwkward(GetOutline(taker), rule.HasJogs)))
            {
                _parts[taker < 0 ? index : taker].Rects.RemoveAll(bites.Contains);
                part.Rects = [rect];
            }
        }

        return true;
    }

    private bool CutBites(Rule rule)
    {
        foreach (int index in GetGroup(rule.Name))
        {
            if (_random.Next(100) >= rule.Chance)
            {
                continue;
            }

            var box = GetBounds(_parts[index].Rects);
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

                int w = PickBiteSize(rule, box.Width, _others, box.Left, corner % 2 == 0, isHorizontal: false);
                int h = PickBiteSize(rule, box.Height, _others, box.Top, corner < 2, isHorizontal: true);
                var bite = isCorner ? new Rectangle(corner % 2 == 0 ? box.Left : box.Right - w, corner < 2 ? box.Top : box.Bottom - h, w, h)
                    : side < 2 ? new Rectangle(side == 0 ? box.Right - w : box.Left, box.Top + ((box.Height - h) / 2), w, h) : new Rectangle(box.Left + ((box.Width - w) / 2), side == 2 ? box.Bottom - h : box.Top, w, h);
                bool isOutside = IsOutside(bite, box, _others);
                var before = _parts[index].Rects;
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

                _parts[index].Rects = _cut;
                bool isAligned = isCorner || (HasLine(_others, side < 2, side < 2 ? bite.Top : bite.Left) && HasLine(_others, side < 2, side < 2 ? bite.Bottom : bite.Right));
                bool isKept = isOutside && (isAligned || (!rule.To.IsEmpty && Math.Max(bite.Width, bite.Height) * 3 <= Math.Min(bite.Width, bite.Height) * 5 && bite.Width * bite.Height <= IslandArea && FindParts(rule.To, _scope).Length < 2 && HasContainingRectangle(before, bite))) && (isCorner || (side < 2 ? bite.Height <= box.Height - 6 && bite.Width <= box.Width - 4 : bite.Width <= box.Width - 6 && bite.Height <= box.Height - 4))
                    && IsWhole(_cut) && GetArea(_cut) * 100 >= box.Width * box.Height * MinFill && !IsAwkward(GetOutline(index)) && !HasShortJoin(index);
                _parts[index].Rects = isKept ? _cut.ToList() : before;
                if (isKept && !isAligned)
                {
                    AddJoin(index, AddPart(rule.To.Label, _parts.Count, rule with { IsSealed = true }, rule.Phase, [bite]), rule.Mark);
                }

                n -= isKept ? 1 : 0;
            }
        }

        return true;
    }

    private int PickBiteSize(Rule rule, int length, List<Rectangle> others, int origin, bool isNear, bool isHorizontal)
    {
        _snaps.Clear();
        foreach (var rect in others)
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
            bool isAcross = rect.Right == other.Left || other.Right == rect.Left;
            int low = isAcross ? Math.Max(rect.Top, other.Top) : Math.Max(rect.Left, other.Left);
            int room = (isAcross ? rect.Width : rect.Height) - 3;
            var ends = isAcross ? (rect.Top, rect.Bottom, other.Top, other.Bottom) : (rect.Left, rect.Right, other.Left, other.Right);
            int[] spots = Enumerable.Range(low, Math.Max(0, wall - span + 1))
                .Where(spot => new[] { spot - ends.Item1, ends.Item2 - spot - span, spot - ends.Item3, ends.Item4 - spot - span }.All(gap => gap != 1))
                .ToArray();

            if (wall < 2 * span || depth > room || spots.Length == 0)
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
