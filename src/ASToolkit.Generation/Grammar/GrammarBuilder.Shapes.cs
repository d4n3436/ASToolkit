using System.Drawing;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Grammar;

internal sealed partial class GrammarBuilder
{
    private static List<Rectangle> SubtractRectangles(Rectangle rect, List<Rectangle> bites)
    {
        int[] cuts = bites
            .SelectMany(bite => new[] { bite.Top, bite.Bottom })
            .Append(rect.Top)
            .Append(rect.Bottom)
            .Distinct()
            .Order()
            .ToArray();

        var result = new List<Rectangle>();
        for (int i = 0; i + 1 < cuts.Length; i++)
        {
            int x = rect.Left;
            foreach (var bite in bites.Where(bite => bite.Top <= cuts[i] && bite.Bottom >= cuts[i + 1]).OrderBy(bite => bite.Left))
            {
                result.AddRange(bite.Left > x ? [Rectangle.FromLTRB(x, cuts[i], bite.Left, cuts[i + 1])] : []);
                x = Math.Max(x, bite.Right);
            }

            result.AddRange(x < rect.Right ? [Rectangle.FromLTRB(x, cuts[i], rect.Right, cuts[i + 1])] : []);
        }

        return result;
    }

    private static bool IsAwkward(List<Rectangle> rects, bool hasJogs = false) => (!hasJogs && HasJog(rects)) || (rects.Sum(rect => rect.Width * rect.Height) <= 64 && HasZigzag(rects));

    private static bool HasZigzag(List<Rectangle> rects)
    {
        var box = rects.Aggregate(Rectangle.Union);
        return (IsMissing(box.Left, box.Top) && IsMissing(box.Right - 1, box.Bottom - 1)) || (IsMissing(box.Right - 1, box.Top) && IsMissing(box.Left, box.Bottom - 1));
        
        bool IsMissing(int x, int y) => !rects.Exists(rect => rect.Contains(x, y));
    }

    private static bool HasJog(List<Rectangle> rects)
    {
        var cells = rects.SelectMany(rect => Enumerable.Range(0, rect.Width * rect.Height).Select(i => new Point(rect.Left + (i % rect.Width), rect.Top + (i / rect.Width)))).ToHashSet();
        Size[] steps = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];
        return cells.Any(cell => steps.Any(d => new[] { new Size(d.Height, d.Width), new Size(-d.Height, -d.Width) }
            .Any(p => !cells.Contains(cell + d) && cells.Contains(cell + p) && cells.Contains(cell + p + d) && !cells.Contains(cell + p + d + d))));
    }

    private static bool IsWhole(List<Rectangle> rects)
    {
        var reached = new HashSet<int> { 0 };
        for (int i = 0; i < reached.Count; i++)
        {
            reached.UnionWith(Enumerable.Range(0, rects.Count).Where(next => GetWall(rects[reached.ElementAt(i)], rects[next]) > 0));
        }

        return reached.Count == rects.Count;
    }

    private List<Rectangle> GetOutline(int index) => _parts[index].Rects.Concat(_necks.Where(neck => neck.Value == index).SelectMany(neck => _parts[neck.Key].Rects)).ToList();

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
            if (bites.Count == 0 || !_joins.TrueForAll(join => (join.A != index && join.B != index) || GetWall(join.A, join.B) >= MinWall) || _necks.Any(neck => neck.Value == index && GetWall(neck.Key, index) < MinWall) || IsAwkward(GetOutline(index), rule.HasJogs) || (taker >= 0 && IsAwkward(GetOutline(taker), rule.HasJogs)))
            {
                _parts[taker < 0 ? index : taker].Rects.RemoveAll(bites.Contains);
                part.Rects = [rect];
            }
        }

        return true;
    }

    private bool CutBites(Rule rule)
    {
        foreach (int index in GetGroup(rule.Name).Where(_ => _random.Next(100) < rule.Chance))
        {
            var box = _parts[index].Rects.Aggregate(Rectangle.Union);
            for (int tries = 0, n = PickIntBetween(rule.Times.Width, rule.Times.Height + (box.Width * box.Height / 60)); tries < 12 && n > 0; tries++)
            {
                var others = _parts
                    .Where((part, i) => i != index && part.Id != Label.Court)
                    .SelectMany(part => part.Rects)
                    .ToArray();

                bool isCorner = _random.Next(3) > 0;
                int corner = _random.Next(4);
                int side = _random.Next(4);

                int w = Pick(box.Width, others.SelectMany(rect => new[] { rect.Left, rect.Right }).ToArray(), box.Left, corner % 2 == 0);
                int h = Pick(box.Height, others.SelectMany(rect => new[] { rect.Top, rect.Bottom }).ToArray(), box.Top, corner < 2);
                var bite = isCorner ? new Rectangle(corner % 2 == 0 ? box.Left : box.Right - w, corner < 2 ? box.Top : box.Bottom - h, w, h)
                    : side < 2 ? new Rectangle(side == 0 ? box.Right - w : box.Left, box.Top + ((box.Height - h) / 2), w, h) : new Rectangle(box.Left + ((box.Width - w) / 2), side == 2 ? box.Bottom - h : box.Top, w, h);
                Rectangle[] strips = [new(bite.Left, bite.Top - 1, bite.Width, 1), new(bite.Left, bite.Bottom, bite.Width, 1), new(bite.Left - 1, bite.Top, 1, bite.Height), new(bite.Right, bite.Top, 1, bite.Height)];
                bool isOutside = strips.Where((strip, i) => (i switch { 0 => bite.Top == box.Top, 1 => bite.Bottom == box.Bottom, 2 => bite.Left == box.Left, _ => bite.Right == box.Right })).All(strip => !others.Any(other => other.IntersectsWith(strip))) && !others.Any(other => other.IntersectsWith(Rectangle.Inflate(bite, 2, 2)));
                var before = _parts[index].Rects;
                _parts[index].Rects = before.SelectMany(rect => rect.IntersectsWith(bite) ? SubtractRectangles(rect, [Rectangle.Intersect(bite, rect)]) : [rect]).ToList();
                int[] lines = (side < 2 ? others.SelectMany(rect => new[] { rect.Top, rect.Bottom }) : others.SelectMany(rect => new[] { rect.Left, rect.Right })).ToArray();
                bool isAligned = isCorner || (lines.Contains(side < 2 ? bite.Top : bite.Left) && lines.Contains(side < 2 ? bite.Bottom : bite.Right));
                bool isKept = isOutside && (isAligned || (!rule.To.IsEmpty && Math.Max(bite.Width, bite.Height) * 3 <= Math.Min(bite.Width, bite.Height) * 5 && bite.Width * bite.Height <= IslandArea && FindParts(rule.To, _scope).Length < 2 && before.Exists(rect => rect.Contains(bite)))) && (isCorner || (side < 2 ? bite.Height <= box.Height - 6 && bite.Width <= box.Width - 4 : bite.Width <= box.Width - 6 && bite.Height <= box.Height - 4))
                    && IsWhole(_parts[index].Rects) && _parts[index].Rects.Sum(rect => rect.Width * rect.Height) * 100 >= box.Width * box.Height * MinFill && !IsAwkward(GetOutline(index)) && _joins.TrueForAll(join => (join.A != index && join.B != index) || GetWall(join.A, join.B) >= MinWall);
                _parts[index].Rects = isKept ? _parts[index].Rects : before;
                if (isKept && !isAligned)
                {
                    AddJoin(index, AddPart(rule.To.Label, _parts.Count, rule with { IsSealed = true }, rule.Phase, [bite]), rule.Mark);
                }

                n -= isKept ? 1 : 0;
                continue;

                int Pick(int length, int[] snapLines, int origin, bool isNear)
                {
                    int[] snaps = snapLines
                        .Select(line => isNear ? line - origin : origin + length - line)
                        .Where(size => size >= rule.Min.Width && size <= length * 50 / 100)
                        .ToArray();

                    return snaps.Length > 0 ? snaps[_random.Next(snaps.Length)] : PickIntBetween(rule.Min.Width, Math.Max(rule.Min.Width, length * 50 / 100));
                }
            }
        }

        return true;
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
