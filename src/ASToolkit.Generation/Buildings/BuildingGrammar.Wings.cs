using ASToolkit.Analysis.Rooms;

namespace ASToolkit.Generation.Buildings;

internal abstract partial class BuildingGrammar
{
    private readonly record struct WingExtent(float Min, float Max, int Add = 0, int MinLength = 0, int MaxLength = int.MaxValue, bool IsUnits = false, WingCount? Times = null);

    private enum WingShapeKind
    {
        Box,
        Cross,
        Notched,
        BigRoom
    }

    private readonly record struct WingShape(WingShapeKind Kind, WingExtent Width, WingExtent Length);

    private sealed record WingCount(float Share = 0, int Offset = 0, int Min = 0, int Max = int.MaxValue, bool IsRest = false, float Chance = 1,
        int MinRooms = 0);

    private enum WingVia
    {
        Door,
        Neck,
        Passage,
        NeckOrDoor,
        PassageOrNeck
    }

    private enum WingSides
    {
        Any,
        Far,
        Near,
        Down,
        Across,
        HostEnds,
        RoomEnds
    }

    // Hosts and sides cycle by instance, and the last entry of the via list repeats
    private sealed record WingNode(RoomType Type, IReadOnlyList<IReadOnlyList<WingShape>> Variants)
    {
        public bool ShouldDrawBackType { get; init; }

        public IReadOnlyList<(RoomType Type, float Weight)> Types { get; init; } = [];

        public bool IsPiece { get; init; }

        public bool IsHall { get; init; }

        public WingCount? Count { get; init; }

        public int CountShift { get; init; }

        public int InSolve { get; init; } = int.MaxValue;

        public IReadOnlyList<HostPick<WingNode>> Hosts { get; init; } = [];

        public IReadOnlyList<WingVia> Via { get; init; } = [WingVia.Door];

        public JoinMark Mark { get; init; } = JoinMark.Junction;

        public IReadOnlyList<WingSides> Sides { get; init; } = [WingSides.Any];

        public IReadOnlyList<WingNode> Beside { get; init; } = [];
    }

    private readonly record struct WingJoin(HostPick<WingNode> From, HostPick<WingNode> To, WingVia Via, JoinMark Mark = JoinMark.Junction);

    private readonly record struct WingHall(WingExtent Length, bool IsBeyond = false, int Width = 0);

    [Flags]
    private enum WingStep
    {
        None = 0,
        LinePods = 1,
        LineBigRooms = 2
    }

    private sealed record WingTemplate(LabWing Kind, int MinRooms, int MaxRooms, WingHall? Hall, IReadOnlyList<WingNode> Nodes)
    {
        public IReadOnlyList<WingCount> Counts { get; init; } = [];

        public IReadOnlyList<WingJoin> Joins { get; init; } = [];

        public IReadOnlyList<(HostPick<WingNode> A, HostPick<WingNode> B)> Contacts { get; init; } = [];

        public int Draws { get; init; } = 1;

        public required HostPick<WingNode> End { get; init; }

        public WingStep Steps { get; init; }
    }

    private static WingShape Box(float min, float max, float minLength, float maxLength, int least) =>
        new(WingShapeKind.Box, new WingExtent(min, max, MinLength: least), new WingExtent(minLength, maxLength, MinLength: least));

    private static WingShape UnitBox(int width, int length) =>
        new(WingShapeKind.Box, new WingExtent(width, width, IsUnits: true), new WingExtent(length, length, IsUnits: true));

    private static readonly IReadOnlyList<WingShape> SmallPassage = [UnitBox(3, 4), UnitBox(3, 5), UnitBox(4, 3), UnitBox(5, 3)];

    private static readonly IReadOnlyList<WingShape> AirlockLeg =
    [
        new(WingShapeKind.Box, new WingExtent(3, 3, IsUnits: true), new WingExtent(1.6f, 2.2f)),
        new(WingShapeKind.Box, new WingExtent(1.6f, 2.2f), new WingExtent(3, 3, IsUnits: true)),
        new(WingShapeKind.Box, new WingExtent(3, 3, IsUnits: true), new WingExtent(2.0f, 2.6f)),
        new(WingShapeKind.Box, new WingExtent(2.0f, 2.6f), new WingExtent(3, 3, IsUnits: true))
    ];

    private static readonly WingTemplate Gallery = CreateGallery();

    private static readonly WingTemplate Echelon = CreateEchelon();

    private static readonly WingTemplate Airlock = CreateAirlock();

    private static readonly WingTemplate Suite = CreateSuite();

    private static readonly WingShape BigRoom = new(WingShapeKind.BigRoom, default, default);

    private static readonly WingShape Cross = new(WingShapeKind.Cross, default, default);

    private static readonly WingTemplate BigRoomHalls = CreateBigRoomHalls();

    private static readonly WingTemplate[] SolvedWings = [Gallery, Echelon, Airlock, Suite, BigRoomHalls];

    private static WingTemplate CreateGallery()
    {
        var pocketCount = new WingCount(Offset: -1, Max: 1, Chance: 0.5f, MinRooms: 6);
        var cellCount = new WingCount(Offset: -1, IsRest: true, Min: 3, Max: 6);
        var service = new WingNode(RoomType.Passage, [[new WingShape(WingShapeKind.Box, new WingExtent(3, 3, IsUnits: true), new WingExtent(1, 1, Add: 1, Times: cellCount))]]);
        var passageA = new WingNode(RoomType.Passage, [SmallPassage]);
        var passageB = new WingNode(RoomType.Passage, [SmallPassage]);
        var control = new WingNode(RoomType.Lab, [[Box(1.3f, 1.6f, 1.0f, 1.25f, 6)]]) { IsPiece = true, Hosts = [new(HostKind.First, service)], Sides = [WingSides.Far] };
        var widest = new WingNode(RoomType.Storage, [[Box(1.2f, 1.45f, 0.85f, 1.0f, 5)]])
        {
            ShouldDrawBackType = true, IsPiece = true, Hosts = [new(HostKind.First, service)], Sides = [WingSides.Near]
        };

        var cell = new WingNode(RoomType.Storage, [[Box(0.85f, 1.0f, 0.85f, 1.0f, 5)]])
        {
            ShouldDrawBackType = true, Count = cellCount, CountShift = -1, InSolve = 0, Hosts = [new(HostKind.First, service)], Beside = [control]
        };

        var pocket = new WingNode(RoomType.Storage, [[Box(0.6f, 0.8f, 0.6f, 0.8f, 4)]]) { Count = pocketCount, InSolve = 0, Hosts = [new(HostKind.First, passageA)], Beside = [passageB] };
        return new(LabWing.Gallery, 7, 9, new WingHall(new WingExtent(1, 1, Add: 2, Times: cellCount)), [service, passageA, passageB, control, widest, cell, pocket])
        {
            Counts = [pocketCount, cellCount],
            Joins =
            [
                new(new(HostKind.Hall), new(HostKind.First, passageA), WingVia.Door, JoinMark.Contact), new(new(HostKind.First, passageA), new(HostKind.First, service), WingVia.Door, JoinMark.Contact),
                new(new(HostKind.Hall), new(HostKind.First, passageB), WingVia.Door, JoinMark.Contact), new(new(HostKind.First, passageB), new(HostKind.First, service), WingVia.Door, JoinMark.Contact)
            ],
            End = new(HostKind.Last, control),
            Steps = WingStep.LinePods
        };
    }

    private static WingTemplate CreateEchelon()
    {
        var labCount = new WingCount(Share: 0.7f, Min: 3, Max: 5);
        var nookCount = new WingCount(IsRest: true, Max: 4);
        var lab = new WingNode(RoomType.Lab, [[Box(1.0f, 1.2f, 0.9f, 1.05f, 6)], [Box(0.8f, 0.9f, 0.75f, 0.85f, 6)]])
        {
            IsPiece = true, Count = labCount, Hosts = [new(HostKind.Previous)], Via = [WingVia.Door, WingVia.PassageOrNeck], Sides = [WingSides.Down, WingSides.Across]
        };

        var nook = new WingNode(RoomType.Storage, [[Box(0.6f, 0.7f, 0.55f, 0.7f, 4)]]) { Count = nookCount, InSolve = 0, Hosts = [new(HostKind.Same, lab)] };
        return new(LabWing.Echelon, 6, 12, new WingHall(new WingExtent(2.0f, 3.0f)), [lab, nook])
        {
            Counts = [labCount, nookCount],
            End = new(HostKind.Last, lab),
            Steps = WingStep.LinePods
        };
    }

    private static WingTemplate CreateAirlock()
    {
        var podCount = new WingCount(IsRest: true, Min: 2, Max: 6);
        var core = new WingNode(RoomType.Lab, [[Box(1.45f, 1.7f, 1.3f, 1.55f, 8)]]) { IsPiece = true };
        var legA = new WingNode(RoomType.Passage, [AirlockLeg]);
        var legB = new WingNode(RoomType.Passage, [AirlockLeg]);
        var pod = new WingNode(RoomType.Lab, [[Box(0.75f, 0.95f, 0.65f, 0.85f, 5)]])
        {
            ShouldDrawBackType = true, Count = podCount, InSolve = 2, Hosts = [new(HostKind.First, legA), new(HostKind.First, legB)], Beside = [legA, legB, core]
        };

        return new(LabWing.Airlock, 8, 11, new WingHall(new WingExtent(2.2f, 3.0f)), [core, legA, legB, pod])
        {
            Counts = [podCount],
            Joins =
            [
                new(new(HostKind.Hall), new(HostKind.First, legA), WingVia.Door), new(new(HostKind.First, legA), new(HostKind.First, core), WingVia.Passage),
                new(new(HostKind.First, core), new(HostKind.First, legB), WingVia.Passage), new(new(HostKind.Hall), new(HostKind.First, legB), WingVia.Door)
            ],
            End = new(HostKind.Last, core),
            Steps = WingStep.LinePods
        };
    }

    private static WingTemplate CreateSuite()
    {
        var depotCount = new WingCount(Share: 1, Max: 1, MinRooms: 3);
        var sideCount = new WingCount(IsRest: true, Min: 1);
        var office = new WingNode(RoomType.Office, [[new WingShape(WingShapeKind.Notched, new WingExtent(1.8f, 2.3f, MinLength: 5), new WingExtent(1.6f, 2.0f, MinLength: 5))]])
        {
            Types = [(RoomType.Office, 0.6f), (RoomType.Lab, 0.4f)], IsPiece = true, Hosts = [new(HostKind.Hall)]
        };

        var side = new WingNode(RoomType.Storage, [[Box(1.0f, 1.15f, 0.85f, 1.4f, 5)]])
        {
            Types = [(RoomType.Storage, 0.45f), (RoomType.Office, 0.35f)], IsPiece = true, Count = sideCount, Hosts = [new(HostKind.First, office)], Via = [WingVia.NeckOrDoor]
        };

        var depot = new WingNode(RoomType.Depot, [[Box(0.7f, 0.85f, 0.6f, 1.05f, 5)], [new WingShape(WingShapeKind.Notched, new WingExtent(0.7f, 0.85f, MinLength: 5), new WingExtent(0.6f, 1.05f, MinLength: 5))]])
        {
            IsPiece = true, Count = depotCount, Hosts = [new(HostKind.Last, side)], Via = [WingVia.NeckOrDoor]
        };

        return new(LabWing.Suite, 3, 6, null, [office, side, depot])
        {
            Counts = [depotCount, sideCount],
            Contacts = [(new(HostKind.First, side), new(HostKind.Last, side))],
            Draws = 3,
            End = new(HostKind.Last, side)
        };
    }

    private static WingTemplate CreateBigRoomHalls()
    {
        var second = new WingCount(Share: 1, Max: 1, MinRooms: 5);
        var third = new WingCount(Share: 1, Max: 1, MinRooms: 8);
        var perHall = new WingCount(Share: 1.0f / 3, Min: 2);
        var hallRun = new WingShape(WingShapeKind.Box, new WingExtent(8, 8, IsUnits: true), new WingExtent(8, 10, MinLength: 30, MaxLength: 60, IsUnits: true, Times: perHall));
        var crossA = new WingNode(RoomType.Passage, [[Cross]]) { Count = second, Hosts = [new(HostKind.Hall)], Via = [WingVia.Neck], Sides = [WingSides.HostEnds] };
        var roomA = new WingNode(RoomType.ComputerRoom, [[BigRoom]]) { IsPiece = true, Count = second, Hosts = [new(HostKind.First, crossA)], Sides = [WingSides.HostEnds] };
        var hallB = new WingNode(RoomType.Passage, [[hallRun]]) { IsHall = true, Count = second, Hosts = [new(HostKind.First, crossA)], Via = [WingVia.Neck], Sides = [WingSides.RoomEnds] };
        var crossB = new WingNode(RoomType.Passage, [[Cross]]) { Count = third, Hosts = [new(HostKind.First, hallB)], Via = [WingVia.Neck], Sides = [WingSides.HostEnds] };
        var roomB = new WingNode(RoomType.ComputerRoom, [[BigRoom]]) { IsPiece = true, Count = third, Hosts = [new(HostKind.First, crossB)], Sides = [WingSides.HostEnds] };
        var hallC = new WingNode(RoomType.Passage, [[hallRun]]) { IsHall = true, Count = third, Hosts = [new(HostKind.First, crossB)], Via = [WingVia.Neck], Sides = [WingSides.RoomEnds] };
        return new(LabWing.BigRoomHalls, 8, 10, new WingHall(hallRun.Length, Width: 8), [crossA, roomA, hallB, crossB, roomB, hallC])
        {
            Counts = [second, third, perHall],
            End = new(HostKind.Hall),
            Steps = WingStep.LineBigRooms
        };
    }

    private List<int> LayWing(WingTemplate template, int joint, int rooms, int phase)
    {
        for (int draw = 0; draw < template.Draws; draw++)
        {
            var built = TryLayWing(template, joint, rooms, phase);
            if (built.Count > 0)
            {
                return built;
            }
        }

        return [];
    }

    private List<int> TryLayWing(WingTemplate template, int joint, int rooms, int phase)
    {
        var counts = DrawCounts(template, rooms);
        var wing = new GraphWing(this, template.Hall?.IsBeyond ?? true);
        bool isRight = Random.Next() < 0.5f;
        int hall = template.Hall is null ? WingSolver.Anchor : AddTemplateHall(wing, template.Hall.Value, counts, phase);
        var ids = new TemplateRooms<WingNode>(hall);
        var later = new List<(WingNode Node, int Index)>();
        foreach (var node in template.Nodes)
        {
            ids.Open(node);
            int count = node.Count is null ? 1 : Math.Max(0, counts[node.Count] + node.CountShift);
            for (int i = 0; i < count; i++)
            {
                if (i >= node.InSolve)
                {
                    later.Add((node, i));
                    continue;
                }

                var variant = Random.Choice(node.Variants.ToArray());
                var templates = variant.Select(shape => DrawShape(shape, counts)).ToArray();
                var type = node.Types.Count > 0 ? DrawType(node.Types, node.Type) : node.ShouldDrawBackType ? DrawType(BackTypes, node.Type) : node.Type;
                int room = node.IsHall
                    ? wing.AddHall(phase, [WingSolver.Box(DrawHallLength(variant[0].Length, counts), DrawExtent(variant[0].Width, counts))])
                    : wing.AddRoom(type, phase, NewGroup(), templates, node.IsPiece);
                if (node.Hosts.Count > 0)
                {
                    int host = ids.Resolve(node.Hosts[i % node.Hosts.Count], node, i);
                    wing.Join(host, room, DrawVia(node.Via[Math.Min(i, node.Via.Count - 1)]), node.Mark);
                    SetWingSides(wing, host, room, node.Sides[i % node.Sides.Count], isRight);
                }

                ids.Add(node, room);
            }
        }

        foreach (var join in template.Joins)
        {
            (int from, int to) = (ids.Resolve(join.From, join.From.Node!, 0), ids.Resolve(join.To, join.To.Node!, 0));
            wing.Join(from, to, DrawVia(join.Via), join.Mark);
            SetWingSides(wing, from, to, WingSides.Any, isRight);
        }

        foreach ((var a, var b) in template.Contacts)
        {
            (int one, int two) = (ids.Resolve(a, a.Node!, 0), ids.Resolve(b, b.Node!, 0));
            if (one != two)
            {
                wing.Touch(one, two);
            }
        }

        var map = wing.Lay(joint, []);
        if (map.Count == 0)
        {
            Count(BuildingTally.WingUnsolved);
            return [];
        }

        var placed = ids.Map(id => id == WingSolver.Anchor ? joint : map[id]);
        var built = template.Nodes
            .Where(node => node.Type != RoomType.Passage && !node.IsHall)
            .SelectMany(node => placed[node])
            .ToList();

        foreach ((var node, int index) in later)
        {
            int[] hosts = (node.Hosts.Count > 0 ? new[] { node.Hosts[index % node.Hosts.Count] } : [])
                .Select(pick => placed.Resolve(pick, node, index))
                .Concat(node.Beside.SelectMany(beside => placed[beside]))
                .Distinct()
                .ToArray();

            var shape = Random.Choice(node.Variants.ToArray())[0];
            int count = built.Count;
            AddBeside(built, hosts, phase, node.ShouldDrawBackType ? DrawType(BackTypes, node.Type) : node.Type, DrawExtent(shape.Width, counts), DrawExtent(shape.Length, counts));
            if (built.Count > count)
            {
                placed.Add(node, built[^1]);
            }
        }

        End = template.End.Node is null ? placed.Hall : placed[template.End.Node].DefaultIfEmpty(placed.Hall).Last();
        if (template.Steps.HasFlag(WingStep.LineBigRooms))
        {
            LineHalls(template.Nodes.Where(node => node.IsHall).SelectMany(node => placed[node]).Prepend(placed.Hall).ToArray(), joint, rooms, built, phase);
        }

        int rest = rooms - built.Count;
        if (template.Steps.HasFlag(WingStep.LinePods) && rest > 0)
        {
            int lined = placed.Hall;
            var sides = Grid[lined].AlongU ? new[] { DoorSides.MinY, DoorSides.MaxY } : [DoorSides.MinX, DoorSides.MaxX];
            var plan = PlanOffices(rest, false, true, sides) with { JammedAt = -1 };
            built.AddRange(LayOffices(lined, plan, IsPacked, phase, phase).Rooms);
        }

        return built;
    }

    private Dictionary<WingCount, int> DrawCounts(WingTemplate template, int rooms)
    {
        var counts = new Dictionary<WingCount, int>(ReferenceEqualityComparer.Instance);
        int taken = template.Nodes.Count(node => node.Count is null && node.Type != RoomType.Passage);
        foreach (var rule in template.Counts)
        {
            int value = rule.IsRest ? rooms - taken - rule.Offset : GrammarRandom.Round(rooms * rule.Share) - rule.Offset;
            value = Math.Clamp(value, rule.Min, Math.Max(rule.Min, rule.Max));
            if (rooms < rule.MinRooms || (rule.Chance < 1 && Random.Next() >= rule.Chance))
            {
                value = 0;
            }

            counts[rule] = value;
            taken += value;
        }

        return counts;
    }

    private int DrawExtent(WingExtent extent, IReadOnlyDictionary<WingCount, int> counts)
    {
        int value = extent.IsUnits ? Random.Inclusive((int)extent.Min, (int)extent.Max) : GrammarRandom.Round(RoomSide * Random.Uniform(extent.Min, extent.Max));
        value = (Math.Max(extent.IsUnits ? 1 : 3, value) + extent.Add) * (extent.Times is null ? 1 : counts[extent.Times]);
        return Math.Clamp(value, extent.MinLength, extent.MaxLength);
    }

    // Lines each hall of a chain with its share of the rooms, deepest first, solves the remaining rooms one by one against the halls and ends the level in the room of the lined hall farthest from the joint nearest its entry
    private void LineHalls(int[] halls, int joint, int rooms, List<int> built, int phase)
    {
        int left = rooms - built.Count;
        var door = RectOf(joint);
        int[] deepest = Enumerable.Range(0, halls.Length)
            .OrderByDescending(i => RectOf(halls[i]).GetGap(door))
            .ToArray();

        var lined = new List<int>[halls.Length];
        for (int rank = 0; rank < deepest.Length; rank++)
        {
            int i = deepest[rank];
            var rect = RectOf(halls[i]);
            int capacity = Math.Max(2, (Math.Max(rect.W, rect.H) - 4) * 2 / 17);
            int share = Math.Min(capacity, Math.Max(1, left / (deepest.Length - rank)));
            lined[i] = left > 0 ? LineBigRooms(halls[i], share, i == 0, phase) : [];
            built.AddRange(lined[i]);
            Draft.WingPieces.UnionWith(lined[i]);
            left -= share;
        }

        for (int missing = rooms - built.Count; missing > 0; missing--)
        {
            int count = built.Count;
            AddBeside(built, halls.Reverse().ToArray(), phase, RoomType.ComputerRoom, Random.Inclusive(14, 17), Random.Inclusive(18, 20));
            if (built.Count == count)
            {
                break;
            }

            Draft.WingPieces.Add(built[^1]);
        }

        int last = deepest.Where(i => lined[i].Count > 0).DefaultIfEmpty(-1).First();
        if (last >= 0)
        {
            int rank = Array.IndexOf(deepest, last);
            var entry = RectOf(rank + 1 < deepest.Length ? halls[deepest[rank + 1]] : joint);
            bool alongU = Grid[halls[last]].AlongU;
            End = lined[last].MinBy(room => Math.Abs(Center(RectOf(room), alongU) - Center(entry, alongU)));
        }
    }

    private RoomShape DrawShape(WingShape shape, IReadOnlyDictionary<WingCount, int> counts)
    {
        if (shape.Kind == WingShapeKind.Cross)
        {
            return CrossTemplate();
        }

        if (shape.Kind == WingShapeKind.BigRoom)
        {
            return BigRoomBox();
        }

        int width = DrawExtent(shape.Width, counts);
        int length = DrawExtent(shape.Length, counts);
        if (shape.Kind == WingShapeKind.Box)
        {
            return WingSolver.Box(width, length);
        }

        int a = Random.Range(2, 4);
        int b = Random.Range(2, 4);
        return width - a >= 5 && length - b >= 5
            ? new RoomShape(RoomShape.Polygon(new(0, 0), new(0, length), new(width - a, length), new(width - a, length - b), new(width, length - b), new(width, 0)),
                WingSolver.Doors, RoomShape.AllTurns)
            : WingSolver.Box(width, length);
    }

    private int DrawHallLength(WingExtent extent, IReadOnlyDictionary<WingCount, int> counts) =>
        Math.Clamp(DrawExtent(extent, counts), MinHall, extent.MaxLength == int.MaxValue ? GateHallMax : extent.MaxLength);

    private int AddTemplateHall(GraphWing wing, WingHall hall, IReadOnlyDictionary<WingCount, int> counts, int phase)
    {
        int length = DrawHallLength(hall.Length, counts);
        if (!hall.IsBeyond)
        {
            return AddWingHall(wing, phase, length, hall.Width > 0 ? hall.Width : HallWidth);
        }

        int id = wing.AddHall(phase, [new RoomShape(RoomShape.Rectangle(HallWidth, length), WingSolver.Doors, [ShapeTurn.Identity, ShapeTurn.MirrorX])]);
        wing.Join(WingSolver.Anchor, id, JoinVia.Door);
        return id;
    }

    private JoinVia DrawVia(WingVia via) => via switch
    {
        WingVia.Neck => JoinVia.Neck,
        WingVia.Passage => JoinVia.Passage,
        WingVia.NeckOrDoor => Random.Next() < NeckShare ? JoinVia.Neck : JoinVia.Door,
        WingVia.PassageOrNeck => Random.Next() < 0.5f ? JoinVia.Passage : JoinVia.Neck,
        _ => JoinVia.Door
    };

    private static void SetWingSides(GraphWing wing, int a, int b, WingSides sides, bool isRight)
    {
        switch (sides)
        {
            case WingSides.Far:
                wing.SetSides(a, b, DoorSides.MaxX, null);
                break;
            case WingSides.Near:
                wing.SetSides(a, b, DoorSides.MinX, null);
                break;
            case WingSides.Down:
                wing.SetSides(a, b, DoorSides.MinY, DoorSides.MaxY);
                break;
            case WingSides.Across:
                wing.SetSides(a, b, isRight ? DoorSides.MaxX : DoorSides.MinX, isRight ? DoorSides.MinX : DoorSides.MaxX);
                break;
            case WingSides.HostEnds:
                wing.SetSides(a, b, DoorSides.MinX | DoorSides.MaxX, null);
                break;
            case WingSides.RoomEnds:
                wing.SetSides(a, b, null, DoorSides.MinX | DoorSides.MaxX);
                break;
        }
    }

}
