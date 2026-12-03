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

    public static bool Build(Level level, bool isLarge, float floorUnits, bool hasCannons, Random random)
    {
        var layout = new WarehouseLayout(random);
        for (int draw = 0; draw < Draws; draw++)
        {
            layout._rules.Clear();
            layout._rooms.Clear();
            layout._pillars.Clear();
            if (isLarge)
            {
                layout.DrawLarge(floorUnits * BaseAreaShare);
            }
            else
            {
                layout.DrawCompact(floorUnits * BaseAreaShare, hasCannons);
            }

            layout.AddShaping();
            if (GrammarBuilder.Build(layout._rules.ToArray(), level, random))
            {
                layout.FinishLevel(level);
                return true;
            }
        }

        return false;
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

    private int AddArea(int host, Size size, RoomType type, int phase, RoomKind kind = RoomKind.Room, Sides sides = Sides.Any, RoomRole role = RoomRole.None, float share = 0, int clear = 0)
    {
        var label = kind == RoomKind.Hall ? Label.Hall : Label.Room;
        var pick = Pick.At(label, _rooms.Count(room => room.Pick.Label == label));
        _rules.Add(new Rule(Operation.Frame, Phase: phase, Clear: clear, IsSealed: true));
        if (host < 0)
        {
            _rules.Add(new Rule(Operation.Edge, Axis: Axis.X));
            _rules.Add(new Rule(Operation.Edge, Axis: Axis.X, Min: new(size.Width, 0), Max: new(size.Width, 0)));
            _rules.Add(new Rule(Operation.Edge, Axis: Axis.Y));
            _rules.Add(new Rule(Operation.Edge, Axis: Axis.Y, Min: new(size.Height, 0), Max: new(size.Height, 0)));
            _rules.Add(new Rule(Operation.Box, label, Area: new Rectangle(0, 0, 1, 1), Type: type, Kind: kind, Role: role, Phase: phase));
        }
        else
        {
            _rules.Add(new Rule(Operation.Attach, label, _rooms[host].Pick, Min: size, Max: size, Type: type, Kind: kind, Role: role, Sides: sides, Phase: phase));
        }

        _rooms.Add(new WarehouseRoom(pick, size.Width * size.Height, type, kind, share, phase));
        return _rooms.Count - 1;
    }

    private int AddSmall(int host, Size widths, Size lengths, RoomType type, int phase, Sides sides = Sides.Any, RoomRole role = RoomRole.None, float share = 0)
    {
        var size = new Size(PickIntBetween(widths.Width, widths.Height), PickIntBetween(lengths.Width, lengths.Height));
        bool isFlipped = sides == Sides.Any && _random.Next(2) == 0;
        return AddArea(host, isFlipped ? new Size(size.Height, size.Width) : size, type, phase, sides: sides, role: role, share: share);
    }

    private int AddDepot(int host, Size size, int arms, int pillars, int phase, Sides sides, RoomRole role, float share, int clear)
    {
        int room = AddArea(host, size, RoomType.Depot, phase, sides: sides, role: role, share: share, clear: clear);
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

    private int AddChain(int host, int length, Sides flank, int phase, RoomType lastType, RoomRole role, Vector2 shares, bool hasFight, bool isEntryBare)
    {
        for (int i = 0; i < length; i++)
        {
            bool isLast = i == length - 1;
            bool isKey = isLast && lastType == RoomType.MachineRoom;
            var type = isLast && lastType != RoomType.Depot ? lastType : DrawStockType();
            type = i == 0 && isEntryBare ? RoomType.Bare : type;
            var widths = isKey ? new Size(3, 5) : new Size(4, 6);
            host = AddSmall(host, widths, new Size(3, 4), type, phase, i == 0 ? flank : Sides.Any, isLast && hasFight ? role : RoomRole.None, isLast && hasFight ? PickFloatBetween(shares.X, shares.Y) : 0);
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
        if (_random.NextSingle() < BayShare)
        {
            var bay = new Size(PickIntBetween(4, Math.Min(7, length - 4)), PickIntBetween(2, 3));
            _rules.Add(new Rule(Operation.Attach, Label.Hall, _rooms[0].Pick, Min: bay, Max: bay, Sides: _random.Next(2) == 0 ? Sides.North : Sides.South, Phase: 0, IsGrown: true));
        }

        int rooms = Math.Max(7, (int)MathF.Round((floorUnits - (length * width) - 75 - (hasCannons ? 85 : 0)) / CompactRoomUnits));
        int wing = Math.Clamp((int)MathF.Round(rooms * PickFloatBetween(0.3f, 0.6f)), 2, rooms - 4);
        Sides[] flanks = _random.NextSingle() < 0.5f ? [Sides.South, Sides.North] : [Sides.North, Sides.South];
        var nook = new Size(3, 4);
        AddSmall(0, nook, nook, RoomType.Bare, 0, Sides.West, RoomRole.Start);
        AddDepot(0, new Size(PickIntBetween(7, 11), PickIntBetween(6, 8)), 0, 0, 0, flanks[0], RoomRole.None, PickFloatBetween(0.11f, 0.48f), 0);
        AddChain(0, Math.Min(rooms - wing, PickIntBetween(2, 3)), flanks[1], 0, RoomType.MachineRoom, RoomRole.Key, new Vector2(0, 0.23f), true, false);
        for (int i = 0, count = Math.Min(rooms - wing - (_rooms.Count - 3), PickIntBetween(1, 2)); i < count; i++)
        {
            AddSmall(0, nook, nook, RoomType.Depot, 0, flanks[i % 2]);
        }

        for (int chain = 0, front = rooms - wing - (_rooms.Count - 3); front > 0; chain++, front = rooms - wing - (_rooms.Count - 3))
        {
            AddChain(0, Math.Min(front, PickIntBetween(1, 3)), flanks[chain % 2], 0, RoomType.Depot, RoomRole.None, new Vector2(0.13f, 0.33f), chain == 0, false);
        }

        int wayFirst = _rooms.Count;
        int wayLast = AddChain(0, Math.Min(wing, PickIntBetween(2, 4)), flanks[1], 1, RoomType.Office, hasCannons ? RoomRole.None : RoomRole.End, new Vector2(0.03f, 0.06f), true, true);
        int way = _rooms.Count - wayFirst;
        if (hasCannons)
        {
            AddArea(wayLast, new Size(PickIntBetween(14, 17), PickIntBetween(5, 6)), RoomType.Hall, 1, RoomKind.Hall, role: RoomRole.Arena | RoomRole.End, share: PickFloatBetween(0.03f, 0.06f));
        }

        for (int i = 0; i < wing - way; i++)
        {
            AddSmall(wayFirst + (i % way), new Size(4, 6), nook, DrawStockType(), 1);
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
                last = AddArea(last, new Size(PickIntBetween(9, 11), 3), RoomType.Hall, phase, RoomKind.Hall, Sides.East, clear: LargeClear);
                side = Sides.East;
            }

            float units = (depotUnits - PocketUnits) / count * PickFloatBetween(0.75f, 1.25f) * (isArena ? 1.2f : 1);
            int width = Math.Clamp((int)MathF.Round(MathF.Sqrt(units * PickFloatBetween(1, 1.8f))), 8, 28);
            int depth = Math.Clamp((int)MathF.Round(units / width), 7, 18);
            last = AddDepot(last, new Size(width, depth), i == gate - 1 ? 0 : PickIntBetween(0, 1), isArena ? PickIntBetween(1, 2) : PickIntBetween(0, 1), phase, side, isArena ? RoomRole.Arena : RoomRole.None, 0, LargeClear);
            depots.Add(last);
            side = DepotSides[_random.Next(DepotSides.Length)];
        }

        AddSmall(depots[gate - 1], new Size(3, 6), new Size(3, 6), RoomType.MachineRoom, 0, role: RoomRole.Key);
        if (_random.NextSingle() < 0.6f)
        {
            int host = PickIntBetween(0, depots.Count - 2);
            AddSmall(depots[host], new Size(4, 8), new Size(3, 5), RoomType.Storage, host >= gate ? 1 : 0);
        }

        if (_random.NextSingle() < 0.5f)
        {
            AddArea(depots[^1], new Size(PickIntBetween(6, 9), 3), RoomType.Hall, 1, RoomKind.Hall, Sides.East, RoomRole.End);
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
                _rules.Add(new Rule(Operation.Attach, Label.Room, room.Pick, Min: new(1, 1), Max: new(4, 3), Clear: 2, IsGrown: true, Odds: ExtraArmOdds, HasJogs: true));
            }

            if (isDepot)
            {
                _rules.Add(new Rule(Operation.Attach, Label.Room, room.Pick, Min: new(2, 2), Max: new(3, 3), Clear: 2, Odds: OfficeOdds, Phase: room.Phase));
            }

            _rules.Add(new Rule(Operation.Notch, room.Pick, To: Pick.Of(Label.Room), Times: new(3, 3), Chance: 17, HasJogs: true));
            _rules.Add(new Rule(Operation.Notch, room.Pick, Max: new(12, 12), Chance: room.Cells >= BigRoomCells ? 85 : isDepot ? 25 : 7, HasJogs: true));
        }
    }

    private void FinishLevel(Level level)
    {
        level.SetGate(1, DoorStyle.Fence);
        for (int i = 0; i < _rooms.Count; i++)
        {
            level[i].FightShare = _rooms[i].Share;
        }

        foreach ((int room, int count) in _pillars)
        {
            CarvePillars(level, room, count);
        }
    }

    private void CarvePillars(Level level, int room, int count)
    {
        var bounds = level[room].Bounds;
        for (int pillar = 0; pillar < count; pillar++)
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                var hole = new Point(bounds.Left + PickIntBetween(3, Math.Max(3, bounds.Width - 5)), bounds.Top + PickIntBetween(3, Math.Max(3, bounds.Height - 5)));
                if (ContainsArea(level[room].Cells, new Rectangle(hole.X - 2, hole.Y - 2, 6, 6)))
                {
                    level.RemoveCells(room, [hole]);
                    break;
                }
            }
        }
    }
}
