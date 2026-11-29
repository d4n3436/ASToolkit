using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Rooms;
using ASToolkit.Analysis.Survey;

namespace ASToolkit.Generation.Buildings;

internal sealed class RoomShaper
{
    private const float PodShapeShare = 0.25f;
    private const float PodInterlockShare = 0.5f;
    private const float WingShapeShare = 0.85f;
    private const float SmallShapeShare = 0.29f;
    private const int MinNotchSide = 2;
    private const int OutlineDraws = 48;

    private static readonly NotchBand[] NotchBands =
    [
        new(30, [(NotchPattern.One, 1)]),
        new(48, [(NotchPattern.One, 7), (NotchPattern.SameSide, 1)]),
        new(64, [(NotchPattern.One, 2), (NotchPattern.SameSide, 4), (NotchPattern.Three, 1)]),
        new(int.MaxValue, [(NotchPattern.One, 6), (NotchPattern.SameSide, 4), (NotchPattern.Opposite, 1), (NotchPattern.Three, 1), (NotchPattern.Four, 1)])
    ];

    private static readonly float[] NotchShares =
    [
        0.10f, 0.10f, 0.11f, 0.14f, 0.14f, 0.17f, 0.17f, 0.17f, 0.17f, 0.20f, 0.20f, 0.20f, 0.20f, 0.20f, 0.20f, 0.20f, 0.22f, 0.22f, 0.22f, 0.22f, 0.25f, 0.25f,
        0.25f, 0.25f, 0.25f, 0.25f, 0.27f, 0.27f, 0.29f, 0.29f, 0.29f, 0.29f, 0.29f, 0.29f, 0.29f, 0.30f, 0.30f, 0.30f, 0.30f, 0.30f, 0.30f, 0.31f, 0.33f, 0.33f,
        0.33f, 0.33f, 0.33f, 0.33f, 0.33f, 0.33f, 0.33f, 0.33f, 0.33f, 0.36f, 0.36f, 0.36f, 0.36f, 0.38f, 0.40f, 0.40f, 0.40f, 0.40f, 0.40f, 0.42f, 0.43f, 0.43f,
        0.43f, 0.44f, 0.45f, 0.46f, 0.46f, 0.50f, 0.50f, 0.50f, 0.50f, 0.50f, 0.50f, 0.50f, 0.50f, 0.50f, 0.50f, 0.50f, 0.50f, 0.50f, 0.55f, 0.56f, 0.56f, 0.57f,
        0.57f, 0.57f, 0.63f, 0.64f
    ];

    private readonly BuildingDraft _draft;

    public RoomShaper(BuildingDraft draft) => _draft = draft;

    public void ShapeRooms()
    {
        var groupSizes = _draft.Grid.Rooms
            .Where(room => room.Kind == GridKind.Room)
            .GroupBy(room => room.Group)
            .ToDictionary(group => group.Key, group => group.Count());

        float unitPixels = WallSetSettings.For(_draft.Request.Building.FloorSet).UnitPixels;
        _draft.KeepsOutline.UnionWith(_draft.Grid.Rooms
            .Where(room => room.Kind == GridKind.Room && room.Rect.Area * unitPixels < LevelPlace.MidAreaPixels && _draft.Random.Next() >= SmallShapeShare)
            .Select(room => room.Id));

        var rooms = _draft.Grid.Rooms.Where(room => room is { Kind: GridKind.Room, IsJoint: false } && !_draft.KeepsOutline.Contains(room.Id)).ToArray();
        var mates = rooms
            .Where(room => room.Type != RoomType.Passage && !_draft.WingPieces.Contains(room.Id))
            .GroupBy(room => room.Group)
            .ToDictionary(group => group.Key, group => group.ToArray());

        foreach (var pod in mates.Values)
        {
            InterlockPod(pod, PodInterlockShare);
        }

        var across = rooms
            .Where(room => room.Type != RoomType.Passage && !_draft.WingPieces.Contains(room.Id))
            .ToArray();

        var acrossPairs = across
            .SelectMany(first => across.Where(second => second.Id > first.Id && second.Group != first.Group && second.Phase == first.Phase
                && second.Rect.SharesWall(first.Rect)).Select(second => (First: first, Second: second)))
            .ToArray();

        foreach (var (first, second) in _draft.Random.Shuffled(acrossPairs))
        {
            if (!_draft.Shaped.Contains(first.Id) && !_draft.Shaped.Contains(second.Id) && _draft.Random.Next() < PodInterlockShare)
            {
                TryInterlock(first, second);
            }
        }

        foreach (var room in rooms)
        {
            bool isPodRoom = groupSizes[room.Group] <= 5 && room.Type is not (RoomType.Depot or RoomType.ComputerRoom or RoomType.Passage);
            bool isPacked = mates.TryGetValue(room.Group, out var pod) && pod.Length >= 3 && SharesPodWall(room);
            if (_draft.Shaped.Contains(room.Id) || isPacked || (isPodRoom && SharesPodWall(room)))
            {
                continue;
            }

            if (_draft.WingPieces.Contains(room.Id))
            {
                if (!TryShape(room))
                {
                    TryNotch(room);
                }
            }
            else if (_draft.Random.Next() < (isPodRoom ? PodShapeShare : WingShapeShare))
            {
                TryShape(room);
            }
        }

        // Keep a pod of four or more rooms from being all boxes by interlocking its rooms, else outlining a lone room, else notching one
        foreach (var pod in rooms.GroupBy(room => room.Group).Where(group => group.Count() >= 4))
        {
            if (pod.Any(room => _draft.Shaped.Contains(room.Id)) || !mates.TryGetValue(pod.Key, out var regular) || InterlockPod(regular, 1.0f))
            {
                continue;
            }

            var apart = _draft.Random.Shuffled(regular.Where(room => !SharesPodWall(room)).ToArray());
            _ = apart.Any(room => TryShape(room) || TryNotch(room)) || _draft.Random.Shuffled(regular).Any(TryNotch);
        }

        return;

        bool SharesPodWall(GridRoom room) => mates.TryGetValue(room.Group, out var pod) && pod.Any(other => other.Id != room.Id && other.Rect.SharesWall(room.Rect));
    }

    // Pulls a hall's free edges in by a unit between its door bands
    public void ShapeHalls()
    {
        // Keep an office hub straight between its pods
        foreach (var hall in _draft.Grid.Rooms.Where(room => room.Kind == GridKind.Hall && !_draft.OfficeWing.Contains(room.Id)).ToArray())
        {
            var rect = hall.Rect;
            bool alongU = hall.AlongU;
            int width = alongU ? rect.H : rect.W;
            if (width < 5)
            {
                continue;
            }

            (int low, int high) = alongU ? (rect.U, rect.U + rect.W) : (rect.V, rect.V + rect.H);
            var pulls = new List<(Side Side, int Low, int High)>();
            foreach (var side in alongU ? (Side[])[Side.North, Side.South] : [Side.West, Side.East])
            {
                int run = 0;
                for (int at = low; at <= high; at++)
                {
                    bool isFree = at < high;
                    for (int outward = 1; isFree && outward <= 2; outward++)
                    {
                        var beyond = side switch
                        {
                            Side.North => new Cell(at, rect.V - outward),
                            Side.South => new Cell(at, rect.V + rect.H - 1 + outward),
                            Side.West => new Cell(rect.U - outward, at),
                            _ => new Cell(rect.U + rect.W - 1 + outward, at)
                        };

                        isFree = _draft.Grid.GetOwner(beyond) is null;
                    }

                    if (isFree)
                    {
                        run++;
                        continue;
                    }

                    if (run >= 8)
                    {
                        pulls.Add((side, at - run + 2, at - 2));
                    }

                    run = 0;
                }
            }

            if (pulls.Count == 0)
            {
                continue;
            }

            bool isPullingNear = pulls.Any(pull => pull.Side is Side.North or Side.West);
            bool isPullingFar = pulls.Any(pull => pull.Side is Side.South or Side.East);
            var core = alongU
                ? new UnitRect(rect.U, rect.V + (isPullingNear ? 1 : 0), rect.W, rect.H - (isPullingNear ? 1 : 0) - (isPullingFar ? 1 : 0))
                : new UnitRect(rect.U + (isPullingNear ? 1 : 0), rect.V, rect.W - (isPullingNear ? 1 : 0) - (isPullingFar ? 1 : 0), rect.H);

            _draft.Grid.Shrink(hall.Id, core);
            _draft.Shapes[hall.Id] = [core];
            foreach (var side in alongU ? (Side[])[Side.North, Side.South] : [Side.West, Side.East])
            {
                if (side is Side.North or Side.West ? !isPullingNear : !isPullingFar)
                {
                    continue;
                }

                var cuts = pulls.Where(pull => pull.Side == side).OrderBy(pull => pull.Low).ToArray();
                int cursor = low;
                foreach ((_, int cutLow, int cutHigh) in cuts.Append((side, high, high)))
                {
                    if (cutLow > cursor)
                    {
                        var band = rect.Inside(side, cutLow - cursor, 1, cursor);

                        _draft.AddArm(hall.Id, band, alongU);
                    }

                    cursor = Math.Max(cursor, cutHigh);
                }
            }
        }
    }

    private static bool HasOneUnitFeature(bool[,] mask)
    {
        int width = mask.GetLength(0);
        int height = mask.GetLength(1);
        for (int axis = 0; axis < 2; axis++)
        {
            int lines = axis == 0 ? height : width;
            int length = axis == 0 ? width : height;
            for (int line = 0; line < lines; line++)
            {
                int run = 0;
                bool? value = null;
                for (int i = 0; i <= length; i++)
                {
                    bool? cell = i < length ? axis == 0 ? mask[i, line] : mask[line, i] : null;
                    if (cell == value)
                    {
                        run++;
                        continue;
                    }

                    if (value is not null && run == 1)
                    {
                        return true;
                    }

                    value = cell;
                    run = 1;
                }
            }
        }

        return false;
    }

    private static List<UnitRect> Decompose(bool[,] mask, UnitRect at)
    {
        var rects = new List<UnitRect>();
        var open = new Dictionary<(int From, int To), int>();
        for (int y = 0; y <= mask.GetLength(1); y++)
        {
            var runs = new HashSet<(int From, int To)>();
            for (int x = 0; y < mask.GetLength(1) && x < mask.GetLength(0); x++)
            {
                if (!mask[x, y])
                {
                    continue;
                }

                int from = x;
                while (x + 1 < mask.GetLength(0) && mask[x + 1, y])
                {
                    x++;
                }

                runs.Add((from, x + 1));
            }

            foreach (var run in open.Keys.Where(run => !runs.Contains(run)).ToArray())
            {
                rects.Add(new UnitRect(at.U + run.From, at.V + open[run], run.To - run.From, y - open[run]));
                open.Remove(run);
            }

            foreach (var run in runs.Where(run => !open.ContainsKey(run)))
            {
                open[run] = y;
            }
        }

        return rects;
    }

    private static bool[,] MaskOf(IReadOnlyCollection<Cell> cells, out UnitRect box)
    {
        int minU = cells.Min(cell => cell.U);
        int minV = cells.Min(cell => cell.V);
        box = new UnitRect(minU, minV, cells.Max(cell => cell.U) - minU + 1, cells.Max(cell => cell.V) - minV + 1);
        bool[,] mask = new bool[box.W, box.H];
        foreach (var cell in cells)
        {
            mask[cell.U - minU, cell.V - minV] = true;
        }

        return mask;
    }

    private bool InterlockPod(GridRoom[] pod, float share)
    {
        var pairs = pod
            .SelectMany(first => pod.Where(second => second.Id > first.Id && second.Rect.SharesWall(first.Rect)).Select(second => (First: first, Second: second)))
            .ToArray();

        bool any = false;
        foreach (var (first, second) in _draft.Random.Shuffled(pairs))
        {
            if (_draft.Shaped.Contains(first.Id) || _draft.Shaped.Contains(second.Id) || _draft.Random.Next() >= share)
            {
                continue;
            }

            bool isFirstPushing = _draft.Random.Next() < 0.5f;
            any |= isFirstPushing ? TryInterlock(first, second) || TryInterlock(second, first) : TryInterlock(second, first) || TryInterlock(first, second);
        }

        return any;
    }

    // Pushes a tab two or three units deep from one room into a neighbor, keeping every shared wall a door wide and the tab clear of any third room and never leaving an outline that steps by one unit
    private bool TryInterlock(GridRoom pusher, GridRoom yielder)
    {
        var a = pusher.Rect;
        var b = yielder.Rect;
        var side = b.V == a.V + a.H ? Side.North : b.V + b.H == a.V ? Side.South : b.U == a.U + a.W ? Side.West : Side.East;
        (int low, int high) = (Math.Max(a.GetSpan(side).Low, b.GetSpan(side).Low), Math.Min(a.GetSpan(side).High, b.GetSpan(side).High));
        int across = side.IsAlongU ? b.H : b.W;
        var tabs = Enumerable.Range(3, Math.Max(0, Math.Min(6, high - low) - 2))
            .SelectMany(length => Enumerable.Range(2, 2).Where(depth => across - depth >= 3).Select(depth => (Length: length, Depth: depth)))
            .SelectMany(size => Enumerable.Range(low, high - size.Length - low + 1).Select(at => (size.Length, size.Depth, At: at)))
            .ToArray();

        foreach ((int length, int depth, int at) in _draft.Random.Shuffled(tabs))
        {
            var tab = b.Inside(side, length, depth, at);

            bool[,] mask = new bool[b.W, b.H];
            for (int x = 0; x < b.W; x++)
            {
                for (int y = 0; y < b.H; y++)
                {
                    mask[x, y] = !tab.Contains(new Cell(b.U + x, b.V + y));
                }
            }

            bool isTouchingOther = tab.Units
                .SelectMany(near => near.GetAdjacent())
                .Where(near => !tab.Contains(near))
                .Select(near => _draft.Grid.GetOwner(near))
                .Any(owner => owner is not null && (_draft.Grid[owner.Value].Owner ?? owner.Value) != pusher.Id && (_draft.Grid[owner.Value].Owner ?? owner.Value) != yielder.Id);

            var grown = a.Units
                .Concat(tab.Units)
                .ToArray();

            if (isTouchingOther || HasOneUnitFeature(mask) || HasOneUnitFeature(MaskOf(grown, out _)) || !KeepsWalls(yielder, mask, pusher.Id))
            {
                continue;
            }

            Apply(yielder, mask);
            _draft.AddArm(pusher.Id, tab, tab.W >= tab.H);
            _draft.Shaped.Add(pusher.Id);
            return true;
        }

        return false;
    }

    private bool TryNotch(GridRoom room)
    {
        var rect = room.Rect;
        if (rect.W < 4 || rect.H < 4)
        {
            return false;
        }

        int w = Math.Max(2, rect.W / 3);
        int h = Math.Max(2, rect.H / 3);
        (bool IsLeft, bool IsTop)[] corners = [(true, true), (true, false), (false, true), (false, false)];
        foreach ((bool isLeft, bool isTop) in _draft.Random.Shuffled(corners))
        {
            bool[,] mask = new bool[rect.W, rect.H];
            for (int x = 0; x < rect.W; x++)
            {
                for (int y = 0; y < rect.H; y++)
                {
                    mask[x, y] = !((isLeft ? x < w : x >= rect.W - w) && (isTop ? y < h : y >= rect.H - h));
                }
            }

            if (KeepsWalls(room, mask))
            {
                Apply(room, mask);
                return true;
            }
        }

        return false;
    }

    private bool TryShape(GridRoom room)
    {
        var rect = room.Rect;
        if (rect.W < 4 || rect.H < 4)
        {
            return false;
        }

        bool[,]? mask = DrawNotchedOutline(rect.W, rect.H, mask => KeepsWalls(room, mask));
        if (mask is null)
        {
            return false;
        }

        Apply(room, mask);
        return true;
    }

    // Returns whether a mask keeps a door-wide stretch of every wall the room shares, except with one room
    private bool KeepsWalls(GridRoom room, bool[,] mask, int? except = null)
    {
        var rect = room.Rect;
        var shared = new List<(Side Side, int Owner, List<int> Along)>();
        foreach (var side in Enum.GetValues<Side>())
        {
            (int low, int high) = rect.GetSpan(side);
            var byOwner = new Dictionary<int, List<int>>();
            for (int along = low; along < high; along++)
            {
                var outside = rect.Beside(side, 1, 1, along);
                int? owner = _draft.Grid.GetOwner(new Cell(outside.U, outside.V));
                if (owner is not null && _draft.Grid[owner.Value].Kind != GridKind.Court && (_draft.Grid[owner.Value].Owner ?? owner.Value) != except)
                {
                    byOwner.TryAdd(owner.Value, []);
                    byOwner[owner.Value].Add(along - low);
                }
            }

            shared.AddRange(byOwner.Select(pair => (side, pair.Key, pair.Value)));
        }

        foreach (var (side, _, along) in shared)
        {
            int kept = 0;
            int run = 0;
            foreach (int index in along)
            {
                bool isKept = side switch
                {
                    Side.North => mask[index, 0],
                    Side.South => mask[index, rect.H - 1],
                    Side.West => mask[0, index],
                    _ => mask[rect.W - 1, index]
                };

                run = isKept ? run + 1 : 0;
                kept = Math.Max(kept, run);
            }

            if (kept < Math.Min(3, along.Count))
            {
                return false;
            }
        }

        for (int x = 0; x < rect.W; x++)
        {
            for (int y = 0; y < rect.H; y++)
            {
                if (except is null && !mask[x, y] && ((IsSolid(x - 1, y) && IsSolid(x + 1, y) && (IsOther(x - 1, y) || IsOther(x + 1, y)))
                    || (IsSolid(x, y - 1) && IsSolid(x, y + 1) && (IsOther(x, y - 1) || IsOther(x, y + 1)))))
                {
                    return false;
                }
            }
        }

        var parts = Decompose(mask, rect);
        foreach (int neighbor in shared.Select(pair => _draft.Grid[pair.Owner].Owner ?? pair.Owner).Distinct())
        {
            var theirs = _draft.Grid[neighbor].Kind == GridKind.Room ? _draft.GetShapes(neighbor) : [_draft.RectOf(neighbor)];
            if (!parts.Any(part => theirs.Any(other => part.SharesWall(other))))
            {
                return false;
            }
        }

        return true;

        bool IsOther(int x, int y) => (x < 0 || y < 0 || x >= rect.W || y >= rect.H) && IsSolid(x, y);

        // Count a cell the outline gives up as solid where it would leave a one-unit slit beside another room, and give the cells an interlock gives up to the pushing room
        bool IsSolid(int x, int y)
        {
            if (x >= 0 && y >= 0 && x < rect.W && y < rect.H)
            {
                return mask[x, y];
            }

            int? owner = _draft.Grid.GetOwner(new Cell(rect.U + x, rect.V + y));
            return owner is not null && _draft.Grid[owner.Value].Kind != GridKind.Court && (_draft.Grid[owner.Value].Owner ?? owner.Value) != room.Id;
        }
    }

    private void Apply(GridRoom room, bool[,] mask)
    {
        var parts = Decompose(mask, room.Rect);
        var main = parts.MaxBy(part => part.W * part.H);
        var extras = _draft.Shapes[room.Id].Skip(1).ToList();
        _draft.Grid.Shrink(room.Id, main);
        _draft.Shapes[room.Id] = extras.Prepend(main).ToList();
        foreach (var part in parts.Where(part => part != main))
        {
            _draft.AddArm(room.Id, part, part.W >= part.H);
        }

        _draft.Shaped.Add(room.Id);
    }

    private bool[,]? DrawNotchedOutline(int width, int height, Func<bool[,], bool> isAcceptable)
    {
        var band = NotchBands.First(band => width * height <= band.MaxArea);
        for (int attempt = 0; attempt < OutlineDraws; attempt++)
        {
            var notches = DrawCorners(_draft.Random.Weighted(band.Patterns))
                .Select(corner => (Corner: corner, Width: DrawNotchSide(width), Height: DrawNotchSide(height)))
                .ToArray();

            bool isCrowded = notches.Any(first => notches.Any(second =>
            {
                bool isWide = first.Width + second.Width > width - MinNotchSide;
                bool isTall = first.Height + second.Height > height - MinNotchSide;
                return first.Corner != second.Corner && (first.Corner.IsTop == second.Corner.IsTop ? isWide : first.Corner.IsLeft == second.Corner.IsLeft ? isTall : isWide && isTall);
            }));
            if (isCrowded || notches.Any(notch => notch.Width > width - MinNotchSide || notch.Height > height - MinNotchSide))
            {
                continue;
            }

            bool[,] mask = new bool[width, height];
            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    mask[x, y] = !notches.Any(notch => (notch.Corner.IsLeft ? x < notch.Width : x >= width - notch.Width)
                        && (notch.Corner.IsTop ? y < notch.Height : y >= height - notch.Height));
                }
            }

            if (!HasOneUnitFeature(mask) && isAcceptable(mask))
            {
                return mask;
            }
        }

        return null;
    }

    private (bool IsLeft, bool IsTop)[] DrawCorners(NotchPattern pattern)
    {
        (bool IsLeft, bool IsTop)[] corners = [(true, true), (false, true), (false, false), (true, false)];
        int first = _draft.Random.Range(0, corners.Length);
        return pattern switch
        {
            NotchPattern.One => [corners[first]],
            NotchPattern.SameSide => [corners[first], corners[(first + 1) % corners.Length]],
            NotchPattern.Opposite => [corners[first], corners[(first + 2) % corners.Length]],
            NotchPattern.Three => corners.Where((_, index) => index != first).ToArray(),
            _ => corners
        };
    }

    private int DrawNotchSide(int side) => Math.Max(MinNotchSide, GrammarRandom.Round(_draft.Random.Choice(NotchShares) * side));
}
