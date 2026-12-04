using System.Drawing;
using System.Numerics;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Grammar;

internal sealed partial class WarehouseLayout
{
    private readonly Random _random;
    private readonly List<Rule> _rules = [];
    private readonly List<WarehouseRoom> _rooms = [];
    private readonly Dictionary<int, int> _pillars = [];

    private WarehouseLayout(Random random) => _random = random;

    public static void Build(Level level, bool isLarge, float floorUnits, bool hasCannons, Random random)
    {
        var layout = new WarehouseLayout(random);
        if (isLarge)
        {
            layout.DrawLarge(floorUnits * BaseAreaShare);
        }
        else
        {
            layout.DrawCompact(floorUnits * BaseAreaShare, hasCannons);
        }

        layout.AddShaping();
        layout.FinishLevel(level, GrammarBuilder.Build(layout._rules.ToArray(), level, random));
    }

    private static bool ContainsArea(HashSet<Point> cells, Rectangle area)
    {
        for (int x = area.Left; x < area.Right; x++)
        {
            for (int y = area.Top; y < area.Bottom; y++)
            {
                if (!cells.Contains(new Point(x, y)))
                    return false;
            }
        }

        return true;
    }

    private int PickIntBetween(int low, int high) => high <= low ? low : _random.Next(low, high + 1);

    private float PickFloatBetween(float low, float high) => low + ((high - low) * _random.NextSingle());

    private RoomType DrawStockType()
    {
        float roll = _random.NextSingle();
        for (int i = 0; i < StockTypes.Length; i++)
        {
            roll -= StockWeights[i];
            if (roll < 0)
                return StockTypes[i];
        }

        return StockTypes[^1];
    }

    private int AddArea(int host, Size size, RoomType type, int phase, RoomKind kind = RoomKind.Room, Sides sides = Sides.Any, RoomRole role = RoomRole.None, float share = 0, int clear = 0, int offset = -1, Pick hosts = default, Size maxSize = default)
    {
        var label = kind == RoomKind.Hall ? Label.Hall : phase > 0 ? Label.Way : Label.Room;
        int number = _rooms.Count(room => room.Pick.Label == label);
        var pick = Pick.At(label, number);
        bool isPlaced = host < 0 || offset >= 0;
        _rules.Add(host < 0 || offset < 0 ? new Rule(Operation.Frame, Phase: phase, Clear: clear, IsSealed: true) : new Rule(Operation.Frame, _rooms[host].Pick, Min: new(0, offset), Max: new(0, offset), Sides: sides, Phase: phase, Clear: clear, IsSealed: true));
        if (isPlaced)
        {
            var extent = host < 0 ? size : new Size(size.Height, size.Width);
            _rules.Add(new Rule(Operation.Edge, Axis: Axis.X));
            _rules.Add(new Rule(Operation.Edge, Axis: Axis.X, Min: extent with { Height = 0 }, Max: extent with { Height = 0 }));
            _rules.Add(new Rule(Operation.Edge, Axis: Axis.Y));
            _rules.Add(new Rule(Operation.Edge, Axis: Axis.Y, Min: new(extent.Height, 0), Max: new(extent.Height, 0)));
            _rules.Add(new Rule(Operation.Box, label, Number: number, Area: new Rectangle(0, 0, 1, 1), Type: type, Kind: kind, Role: role, Phase: phase));
            if (host >= 0)
            {
                _rules.Add(new Rule(Operation.Join, pick, To: _rooms[host].Pick, Count: 1));
            }
        }
        else
        {
            _rules.Add(new Rule(Operation.Attach, label, hosts.IsEmpty ? _rooms[host].Pick : hosts, Min: size, Max: maxSize.IsEmpty ? size : maxSize, Type: type, Kind: kind, Role: role, Sides: sides, Phase: phase));
        }

        _rooms.Add(new WarehouseRoom(pick, size, type, kind, share, phase));
        return _rooms.Count - 1;
    }

    private Size DrawSize(Size widths, Size lengths) => new(PickIntBetween(widths.Width, widths.Height), PickIntBetween(lengths.Width, lengths.Height));

    private int AddSmall(int host, Size size, RoomType type, int phase, Sides sides = Sides.Any, RoomRole role = RoomRole.None, float share = 0, int offset = -1, Pick hosts = default)
    {
        bool isFlipped = sides == Sides.Any && _random.Next(2) == 0;
        return AddArea(host, isFlipped ? new Size(size.Height, size.Width) : size, type, phase, sides: sides, role: role, share: share, offset: offset, hosts: hosts);
    }

    private int AddDepot(int host, Size size, int arms, int pillars, int phase, Sides sides, RoomRole role, float share, int clear, int offset = -1)
    {
        int room = AddArea(host, size, RoomType.Depot, phase, sides: sides, role: role, share: share, clear: clear, offset: offset);
        int form = arms == 0 ? _random.Next(2) : _random.Next(1, 4);
        if (form == 2)
        {
            var arm = new Size(Math.Max(3, size.Width / 3), Math.Max(3, size.Height / 2));
            _rules.Add(new Rule(Operation.Attach, Label.Room, _rooms[room].Pick, Min: arm, Max: arm, Sides: Sides.North | Sides.South, Phase: phase, Clear: clear, IsGrown: true));
        }
        else if (form > 0)
        {
            _rules.Add(new Rule(Operation.Notch, _rooms[room].Pick, Max: new(12, 12), Chance: 100, Count: form == 1 ? 1 : 5));
        }

        _pillars[room] = pillars;
        return room;
    }

    private int AddChain(int host, Size first, int offset, Range rooms, int length, Sides flank, int phase, RoomType lastType, RoomRole role, Vector2 shares, bool hasFight, bool isEntryBare)
    {
        for (int i = rooms.Start.GetOffset(length); i < rooms.End.GetOffset(length); i++)
        {
            bool isLast = i == length - 1;
            bool isKey = isLast && lastType == RoomType.MachineRoom;
            var type = isLast && lastType != RoomType.Depot ? lastType : DrawStockType();
            type = i == 0 && isEntryBare ? RoomType.Bare : type;
            var size = i == 0 ? first : DrawSize(isKey ? new Size(3, 5) : new Size(4, 6), new Size(3, 4));
            bool isOnHall = i == 0 && offset >= 0;
            size = isOnHall ? size : size with { Width = _rooms[host].Size.Width };
            host = AddSmall(host, size, type, phase, flank, isLast && hasFight ? role : RoomRole.None, isLast && hasFight ? PickFloatBetween(shares.X, shares.Y) : 0, isOnHall ? offset : -1);
        }

        return host;
    }

    private void DrawCompact(float floorUnits, bool hasCannons)
    {
        float units = floorUnits * PickFloatBetween(0.14f, 0.4f);
        float aspect = PickFloatBetween(2.7f, 3.4f);
        int width = Math.Clamp((int)MathF.Round(MathF.Sqrt(units / aspect)), 5, 7);
        int length = Math.Clamp((int)MathF.Round(units / width), (int)MathF.Round(2.7f * width), (int)MathF.Round(3.4f * width));
        AddArea(-1, new Size(length, width), RoomType.Hall, 0, RoomKind.Hall, share: PickFloatBetween(0.25f, 0.31f));
        int rooms = Math.Max(7, (int)MathF.Round((floorUnits - (length * width) - 75 - (hasCannons ? 85 : 0)) / CompactRoomUnits));
        int wing = Math.Clamp((int)MathF.Round(rooms * PickFloatBetween(0.3f, 0.6f)), 2, rooms - 4);
        Sides[] flanks = _random.NextSingle() < 0.5f ? [Sides.South, Sides.North] : [Sides.North, Sides.South];
        var nook = new Size(3, 4);
        var head = new Size(4, 6);
        var depot = new Size(PickIntBetween(7, 11), PickIntBetween(6, 8));
        var keyHead = DrawSize(head, new Size(3, 4));
        var wayHead = DrawSize(head, new Size(3, 4));
        int keyLength = Math.Min(rooms - wing, PickIntBetween(2, 3));
        int wayLength = Math.Min(wing, PickIntBetween(2, 4));
        int[] free = [length - depot.Width, length - keyHead.Width - wayHead.Width];
        var bay = _random.NextSingle() < BayShare ? new Size(PickIntBetween(4, Math.Min(7, length - 4)), PickIntBetween(2, 3)) : Size.Empty;
        int bayFlank = _random.Next(2);
        bayFlank = free[bayFlank] >= bay.Width ? bayFlank : 1 - bayFlank;
        bool hasBay = !bay.IsEmpty && free[bayFlank] >= bay.Width;
        free[bayFlank] -= hasBay ? bay.Width : 0;
        var nooks = new Size[Math.Min(rooms - wing - keyLength, PickIntBetween(1, 2))];
        
        for (int i = 0; i < nooks.Length; i++)
        {
            var size = DrawSize(nook, nook);
            nooks[i] = free[i % 2] >= size.Width ? size : Size.Empty;
            free[i % 2] -= nooks[i].Width;
        }

        var chains = new List<CompactHead>();
        for (int front = rooms - wing - keyLength - nooks.Count(size => !size.IsEmpty); front > 0;)
        {
            int chainLength = Math.Min(front, PickIntBetween(1, 3));
            var size = DrawSize(head, new Size(3, 4));
            bool isOnHall = free[chains.Count % 2] >= size.Width;
            free[chains.Count % 2] -= isOnHall ? size.Width : 0;
            chains.Add(new CompactHead(size, chainLength, isOnHall));
            front -= chainLength;
        }

        int[] cursor = [DrawStart(free[0]), DrawStart(free[1])];
        AddSmall(0, DrawSize(nook, nook), RoomType.Bare, 0, Sides.West, RoomRole.Start);
        int[] lastOnFlank = [AddDepot(0, depot, 0, 0, 0, flanks[0], RoomRole.None, PickFloatBetween(0.11f, 0.48f), 0, TakeFlank(0, depot.Width)), 0];
        var keyShares = new Vector2(0, 0.23f);
        var frontShares = new Vector2(0.13f, 0.33f);
        var wayShares = new Vector2(0.03f, 0.06f);
        int key = AddChain(0, keyHead, TakeFlank(1, keyHead.Width), ..1, keyLength, flanks[1], 0, RoomType.MachineRoom, RoomRole.Key, keyShares, true, false);
        lastOnFlank[1] = key;
        for (int i = 0; i < nooks.Length; i++)
        {
            if (!nooks[i].IsEmpty)
            {
                AddSmall(0, nooks[i], RoomType.Depot, 0, flanks[i % 2], offset: TakeFlank(i % 2, nooks[i].Width));
            }
        }

        int[] heads = chains.Select((chain, index) => chain.IsOnHall ? AddChain(0, chain.Size, TakeFlank(index % 2, chain.Size.Width), ..1, chain.Length, flanks[index % 2], 0, RoomType.Depot, RoomRole.None, frontShares, index == 0, false) : -1).ToArray();
        int wayFirst = _rooms.Count;
        AddChain(0, wayHead, length - wayHead.Width, ..1, wayLength, flanks[1], 1, RoomType.Office, hasCannons ? RoomRole.None : RoomRole.End, wayShares, true, true);
        if (hasBay)
        {
            _rules.Add(new Rule(Operation.Frame, Phase: 0, IsSealed: true));
            _rules.Add(new Rule(Operation.Attach, Label.Hall, _rooms[0].Pick, Min: bay, Max: bay, Sides: flanks[bayFlank], Phase: 0, IsGrown: true));
        }

        int wayLast = AddChain(wayFirst, wayHead, -1, 1.., wayLength, flanks[1], 1, RoomType.Office, hasCannons ? RoomRole.None : RoomRole.End, wayShares, true, true);
        lastOnFlank[1] = AddChain(key, keyHead, -1, 1.., keyLength, flanks[1], 0, RoomType.MachineRoom, RoomRole.Key, keyShares, true, false);
        for (int chain = 0; chain < chains.Count; chain++)
        {
            (var size, int chainLength, bool isOnHall) = chains[chain];
            int flank = chain % 2;
            lastOnFlank[flank] = isOnHall
                ? AddChain(heads[chain], size, -1, 1.., chainLength, flanks[flank], 0, RoomType.Depot, RoomRole.None, frontShares, chain == 0, false)
                : AddChain(lastOnFlank[flank], size, -1, .., chainLength, flanks[flank], 0, RoomType.Depot, RoomRole.None, frontShares, chain == 0, false);
        }

        if (hasCannons)
        {
            AddArea(wayLast, new Size(PickIntBetween(14, 17), PickIntBetween(5, 6)), RoomType.Hall, 1, RoomKind.Hall, role: RoomRole.Arena | RoomRole.End, share: PickFloatBetween(0.03f, 0.06f));
        }

        for (int i = 0; i < wing - wayLength; i++)
        {
            AddArea(wayFirst, nook with { Height = nook.Width }, DrawStockType(), 1, hosts: Label.Way, maxSize: head with { Width = head.Height });
        }

        int DrawStart(int spare)
        {
            int[] starts = Enumerable.Range(0, spare + 1)
                .Where(start => spare - start != 1)
                .ToArray();

            return starts[_random.Next(starts.Length)];
        }

        int TakeFlank(int flank, int extent)
        {
            int offset = cursor[flank];
            cursor[flank] += extent;
            return offset;
        }
    }

    private void DrawLarge(float floorUnits)
    {
        bool isDepotStart = _random.NextSingle() < 0.5f;
        int start = isDepotStart
            ? AddDepot(-1, new Size(PickIntBetween(14, 20), PickIntBetween(8, 12)), 0, 0, 0, Sides.Any, RoomRole.Start, 0, 0)
            : AddArea(-1, new Size(PickIntBetween(14, 22), PickIntBetween(4, 5)), RoomType.Hall, 0, RoomKind.Hall, role: RoomRole.Start);

        float depotUnits = floorUnits - _rooms[start].Cells - (isDepotStart ? 170 : 105) - PocketUnits;
        int count = Math.Clamp((int)MathF.Round(depotUnits / LargeDepotUnits), 3, 5);
        int gate = PickIntBetween(count / 2, count - 1);
        var depots = new List<int>();
        var side = isDepotStart ? Sides.Any : Sides.East;
        int last = start;
        for (int i = 0; i < count; i++)
        {
            int phase = i >= gate ? 1 : 0;
            bool isArena = i == count - 1;
            if (i > 0 && _random.NextSingle() < 0.5f)
            {
                last = AddArea(last, new Size(PickIntBetween(9, 11), 3), RoomType.Hall, phase, RoomKind.Hall, DepotSides, clear: LargeClear);
                side = DepotSides;
            }

            float units = (depotUnits - PocketUnits) / count * PickFloatBetween(0.75f, 1.25f) * (isArena ? 1.2f : 1);
            int width = Math.Clamp((int)MathF.Round(MathF.Sqrt(units * PickFloatBetween(1, 1.8f))), 8, 28);
            int depth = Math.Clamp((int)MathF.Round(units / width), 7, 18);
            last = AddDepot(last, new Size(width, depth), i == gate - 1 ? 0 : PickIntBetween(0, 1), isArena ? PickIntBetween(1, 2) : PickIntBetween(0, 1), phase, side, isArena ? RoomRole.Arena : RoomRole.None, 0, LargeClear);
            depots.Add(last);
            side = DepotSides;
        }

        AddSmall(depots[gate - 1], DrawSize(new Size(3, 6), new Size(3, 6)), RoomType.MachineRoom, 0, role: RoomRole.Key);
        if (_random.NextSingle() < 0.6f)
        {
            int host = PickIntBetween(0, depots.Count - 2);
            AddSmall(depots[host], DrawSize(new Size(4, 8), new Size(3, 5)), RoomType.Storage, host >= gate ? 1 : 0, hosts: host >= gate ? Label.Way : Label.Room);
        }

        if (_random.NextSingle() < 0.5f)
        {
            AddArea(depots[^1], new Size(PickIntBetween(6, 9), 3), RoomType.Hall, 1, RoomKind.Hall, DepotSides, RoomRole.End);
        }
    }

    private void AddShaping()
    {
        _rules.Add(new Rule(Operation.Frame, Phase: 0, IsSealed: true));
        foreach (var room in _rooms)
        {
            if (room.Kind != RoomKind.Room)
                continue;

            bool isDepot = room.Type is RoomType.Depot or RoomType.ComputerRoom;
            for (int arm = 0; arm < ExtraArms; arm++)
            {
                _rules.Add(new Rule(Operation.Attach, Label.Room, room.Pick, Min: new(1, 1), Max: new(4, 3), Clear: 2, IsGrown: true, Odds: ExtraArmOdds));
            }

            if (isDepot)
            {
                _rules.Add(new Rule(Operation.Attach, Label.Room, room.Pick, Min: new(2, 2), Max: new(3, 3), Clear: 2, Odds: OfficeOdds, Phase: room.Phase));
            }

            _rules.Add(new Rule(Operation.Notch, room.Pick, To: Pick.Of(Label.Room, Label.Way), Times: new(3, 3), Chance: 17));
            _rules.Add(new Rule(Operation.Notch, room.Pick, Max: new(12, 12), Chance: room.Cells >= BigRoomCells ? 85 : isDepot ? 25 : 7));
        }
    }

    private void FinishLevel(Level level, Dictionary<PartName, int> rooms)
    {
        level.SetGate(1, DoorStyle.Fence);
        for (int i = 0; i < _rooms.Count; i++)
        {
            level[rooms[GetPartName(i)]].FightShare = _rooms[i].Share;
        }

        foreach ((int room, int count) in _pillars)
        {
            CarvePillars(level, rooms[GetPartName(room)], count);
        }
    }

    private PartName GetPartName(int room) => new(_rooms[room].Pick.Label, _rooms[room].Pick.Number.GetValueOrDefault());

    private void CarvePillars(Level level, int room, int count)
    {
        var cells = level[room].Cells;
        var bounds = level[room].Bounds;
        for (int pillar = 0; pillar < count; pillar++)
        {
            var holes = cells
                .Where(cell => cell.X >= bounds.Left + 3 && cell.Y >= bounds.Top + 3 && ContainsArea(cells, new Rectangle(cell - new Size(2, 2), new Size(6, 6))))
                .OrderBy(cell => cell.Y)
                .ThenBy(cell => cell.X)
                .ToArray();

            if (holes.Length > 0)
            {
                level.RemoveCells(room, [holes[_random.Next(holes.Length)]]);
            }
        }
    }
}
