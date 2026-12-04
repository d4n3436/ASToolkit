using System.Collections.Frozen;
using System.Drawing;
using ASToolkit.Generation.Model;
using static ASToolkit.Generation.Grammar.Axis;
using static ASToolkit.Generation.Model.RoomType;

namespace ASToolkit.Generation.Grammar;

internal sealed partial class GrammarBuilder
{
    public const int LargeLab = 24;

    public static readonly Rule[] Hub =
    [
        new(Operation.Frame, Phase: 0), MakeEdge(X, 0, 0), MakeEdge(X, 12, 14), MakeEdge(X, 12, 14), MakeEdge(X, 12, 14),
        MakeEdge(Y, 0, 0), MakeEdge(Y, 2, 2), MakeEdge(Y, 3, 4), MakeRepeat(Y, 2), MakeEdge(Y, 2, 2),
        MakeBox(Label.Hub, Hall, 0, 1, 3, 3) with { Kind = RoomKind.Hall, Role = RoomRole.PodWing },
        MakeBox(Label.Hub, Hall, 1, 0, 2, 1) with { Kind = RoomKind.Hall, Role = RoomRole.PodWing },
        MakeBox(Label.Hub, Hall, 1, 3, 2, 4) with { Kind = RoomKind.Hall, Role = RoomRole.PodWing }
    ];

    public static readonly Rule[] HubPillars =
    [
        new(Operation.Pillar, Label.Hub, Min: new(3, 1), Max: new(3, 1), Count: 3, Clear: 3, Odds: 10)
    ];

    public static readonly Rule[] PlainStart =
    [
        new(Operation.Frame, Label.Hub, Min: new(6, 0), Sides: Sides.West, Phase: 0), MakeEdge(X, 0, 0), MakeEdge(X, 4, 5), MakeEdge(Y, 0, 0), MakeEdge(Y, 5, 6),
        MakeBox(Label.Start, Bare, 0, 0, 1, 1) with { Role = RoomRole.Start }, MakeDoor(Label.Start, Label.Hub)
    ];

    public static readonly Rule[] NeckStart =
    [
        new(Operation.Frame, Label.Hub, Min: new(6, 0), Sides: Sides.West, Phase: 0), MakeEdge(X, 0, 0), MakeEdge(X, 3, 3), MakeEdge(X, 4, 5), MakeEdge(Y, 0, 0), MakeEdge(Y, 1, 1),
        MakeEdge(Y, 3, 3), MakeEdge(Y, 1, 2), MakeBox(Label.Neck, Passage, 0, 1, 1, 2), MakeBox(Label.Start, Bare, 1, 0, 2, 3) with { Role = RoomRole.Start },
        MakeDoor(Label.Neck, Label.Hub), MakeDoor(Label.Neck, Label.Start)
    ];

    public static readonly Rule[] Arms =
    [
        new(Operation.Frame, Phase: 0), new(Operation.Attach, Label.Arm, Passages, Min: new(3, 2), Max: new(3, 3), Times: new(1, 2), Clear: 2, Odds: 80, IsGrown: true)
    ];

    public static readonly Rule[] SideRooms =
    [
        new(Operation.Frame, Phase: 0),
        new(Operation.Notch, Label.Hub, Chance: 100, Count: 1, Max: new(12, 12)),
        new(Operation.Attach, Label.Secret, Plain, Min: new(4, 4), Max: new(6, 5), Type: Storage, Mark: JoinMark.SecretRoom, Role: RoomRole.Secret, Phase: -2, Clear: 2, Odds: 25)
    ];

    public static readonly Rule[] Research =
    [
        new(Operation.Frame, Label.Joint, Role: RoomRole.SecondWing, Sides: Sides.East, Clear: 3, Count: 1, IsSealed: true),
        MakeEdge(X, 0, 0), MakeEdge(X, 3, 4), MakeEdge(X, 6, 7), MakeEdge(X, 4, 5), MakeEdge(X, 3, 4), MakeEdge(X, 6, 9), MakeEdge(X, 4, 6), MakeEdge(X, 7, 9), MakeEdge(X, 6, 7),
        MakeEdge(Y, 0, 0), MakeEdge(Y, 6, 8), MakeEdge(Y, 3, 4), MakeEdge(Y, 3, 4), MakeEdge(Y, 3, 3), MakeEdge(Y, 10, 10), MakeEdge(Y, 4, 6), MakeEdge(Y, 3, 4), MakeEdge(Y, 6, 8),
        MakeEdge(Y, 5, 6), MakeEdge(Y, 5, 6),
        MakeBox(Label.Hall, Hall, 0, 0, 1, 8) with { Kind = RoomKind.Hall }, MakeBox(Label.HallLab, Lab, 1, 0, 2, 1), MakeBox(Label.Storage, Storage, 2, 0, 4, 1), MakeBox(Label.Office, Office, 4, 0, 5, 1),
        MakeBox(Label.Depot, Depot, 5, 0, 7, 2), MakeBox(Label.Depot, Depot, 6, 2, 7, 3), MakeBox(Label.DepotLab, Lab, 7, 0, 8, 1) with { Odds = 60 },
        MakeBox(Label.UpperRung, Passage, 1, 1, 4, 2), MakeBox(Label.Ladder, Passage, 2, 2, 3, 6), MakeBox(Label.Ladder, Passage, 3, 3, 4, 4), MakeBox(Label.LowerRung, Passage, 1, 5, 2, 6),
        MakeBox(Label.Short, Passage, 5, 2, 6, 3), MakeBox(Label.Cross, Passage, 3, 5, 7, 6), MakeBox(Label.Cross, Passage, 5, 3, 6, 5), MakeBox(Label.FrontOffice, Office, 1, 6, 2, 7),
        MakeBox(Label.Lab, Lab, 4, 6, 7, 7), MakeBox(Label.BackOffice, Office, 2, 7, 4, 8), MakeBox(Label.EndStorage, Storage, 1, 7, 2, 8) with { Role = RoomRole.End },
        MakeBox(Label.LowerOffice, Office, 1, 8, 2, 9) with { Odds = 70 }, new(Operation.Split, Label.Lab, Min: new(2, 6), Max: new(3, 0)),
        MakeDoor(Label.Hall, Label.Joint), MakeDoor(Label.Hall, Label.UpperRung), MakeDoor(Label.Hall, Label.FrontOffice), MakeDoor(Label.Hall, Label.EndStorage), MakeDoor(Label.Hall, Label.LowerRung, mark: JoinMark.Jammed),
        MakeDoor(Label.Hall, Label.HallLab, mark: JoinMark.Jammed), MakeDoor(Label.UpperRung, Label.Ladder), MakeDoor(Label.LowerRung, Label.Ladder), MakeDoor(Label.LowerRung, Label.FrontOffice),
        MakeDoor(Label.EndStorage, Label.BackOffice), MakeDoor(Label.Storage, Label.HallLab), MakeDoor(Label.UpperRung, Label.Storage), MakeDoor(Label.Storage, Label.Office), MakeDoor(Label.Office, Label.Depot),
        MakeDoor(Label.Depot, Label.Short), MakeDoor(Label.Short, Label.Cross), MakeDoor(Label.Cross, Label.Ladder), MakeDoor(Label.Cross, Label.Lab), MakeDoor(Label.EndStorage, Label.LowerOffice), MakeDoor(Label.Depot, Label.DepotLab), HoleWalls,
        new(Operation.Notch, Label.Storage, default, Label.Office, Chance: 60), new(Operation.Notch, Label.BackOffice, default, Label.Lab, Chance: 50), new(Operation.Notch, Label.Lab, Chance: 40), new(Operation.Notch, Label.Office, Chance: 40)
    ];

    public static readonly Rule[] Sections =
    [
        new(Operation.Frame, Label.Hub, Role: RoomRole.SecondWing, Sides: Sides.East, Clear: 3, Count: 1, IsSealed: true),
        MakeEdge(X, 0, 0), MakeEdge(X, 9, 11), MakeEdge(X, 4, 4), MakeEdge(X, 4, 4), MakeEdge(X, 10, 12), MakeEdge(X, 16, 18),
        MakeEdge(Y, 0, 0), MakeEdge(Y, 4, 5), MakeEdge(Y, 8, 9), MakeEdge(Y, 4, 5) with { Count = 1 }, MakeEdge(Y, 4, 5), MakeEdge(Y, 5, 6), MakeEdge(Y, 14, 16), MakeEdge(Y, 6, 7),
        MakeBox(Label.Entry, Depot, 0, 1, 1, 2) with { Role = RoomRole.Trigger | RoomRole.Joint }, MakeBox(Label.A, Depot, 1, 0, 5, 3), MakeBox(Label.B, Depot, 4, 3, 5, 5), MakeBox(Label.B, Depot, 1, 5, 5, 6), MakeBox(Label.Breaker, MachineRoom, 1, 6, 3, 7) with { Role = RoomRole.Key },
        MakeSite(Label.Office, Office, 1, 3, 2, 4), MakeSite(Label.Link, Passage, 1, 4, 2, 5), MakeVoid(2, 3, 3, 4), MakeVoid(2, 4, 3, 5), MakeVoid(3, 3, 4, 5),
        MakeDoor(Label.Entry, Label.Hub), new(Operation.Split, Label.A, Min: new(4, 8), Max: new(4, 0), Chance: 20, Count: 2, Depth: 1), new(Operation.Split, Label.B, Min: new(3, 8), Max: new(3, 0), Chance: 10),
        new(Operation.Walk, Pick.Of(Label.A, Label.B), Label.Entry, Label.Breaker, Role: RoomRole.End), MakeDoor(Label.Breaker, Label.B, 1), MakeDoor(Label.Link, Label.B, 1), MakeDoor(Label.Link, Label.Office), MakeDoor(Label.Office, Label.A, 1),
        MakeNecks(Pick.Of(Label.A, Label.B)), new(Operation.Jam, Pick.Of(Label.Entry, Label.A, Label.B), Count: 3), MakeIsland(Pick.Of(Label.A, Label.B)), MakeSiteStore(Pick.Of(Label.A, Label.B)), HoleWalls, MakeCut(Pick.Of(Label.A, Label.B), new(3, 4), new(5, 6)), MakeBite(Pick.Of(Label.A, Label.B)),
        MakeStore(Pick.Last(Label.B), default, 100), MakeStore(Pick.Of(Label.A, Label.B), new(1, 2), 100), new(Operation.Slit, Pick.Of(Label.A, Label.B), Chance: 23, Count: 100)
    ];

    public static readonly Rule[] Dock =
    [
        new(Operation.Frame, Label.Hub, Role: RoomRole.SecondWing, Sides: Sides.East, Clear: 3, Count: 1, IsSealed: true),
        MakeEdge(X, 0, 0), MakeEdge(X, 9, 11), MakeEdge(X, 9, 11), MakeEdge(X, 9, 11), MakeEdge(X, 9, 11), MakeEdge(X, 9, 11),
        MakeEdge(Y, 0, 0), MakeEdge(Y, 4, 4), MakeEdge(Y, 1, 1), MakeEdge(Y, 5, 5), MakeEdge(Y, 1, 1), MakeEdge(Y, 13, 14), MakeEdge(Y, 3, 4), MakeEdge(Y, 3, 3), MakeEdge(Y, 10, 10), MakeEdge(Y, 6, 7),
        MakeBox(Label.Entry, Depot, 0, 2, 1, 3) with { Role = RoomRole.Trigger | RoomRole.Joint }, MakeBox(Label.Dock, Depot, 1, 1, 4, 4), MakeBox(Label.Dock, Depot, 2, 0, 3, 1) with { Odds = 40 }, MakeBox(Label.Dock, Depot, 3, 0, 4, 1) with { Odds = 40 },
        MakeBox(Label.Depot, Depot, 1, 4, 2, 7) with { Number = 0 }, MakeBox(Label.Depot, Depot, 2, 4, 3, 5) with { Number = 1 }, MakeBox(Label.Depot, Depot, 3, 4, 4, 6) with { Number = 2 }, MakeBox(Label.Depot, Depot, 4, 1, 5, 7) with { Number = 3 }, MakeBox(Label.Depot, Depot, 1, 7, 4, 8) with { Number = 4 }, MakeBox(Label.Breaker, MachineRoom, 1, 8, 2, 9) with { Role = RoomRole.Key }, MakeVoid(3, 6, 4, 7),
        MakeSite(Label.Link, Passage, 2, 5, 3, 6), MakeSite(Label.Office, Office, 2, 6, 3, 7),
        MakeDoor(Label.Entry, Label.Hub), MakeDoor(Label.Entry, Label.Dock),
        new(Operation.Walk, Label.Depot, Label.Dock, Label.Breaker, Role: RoomRole.End), MakeDoor(Label.Breaker, Label.Depot, 1), MakeDoor(Label.Link, Pick.At(Label.Depot, 2)), MakeDoor(Label.Link, Label.Office), MakeDoor(Label.Office, Pick.At(Label.Depot, 0)),
        MakeNecks(Pick.Of(Label.Dock, Label.Depot)), new(Operation.Jam, Pick.Of(Label.Dock, Label.Depot), Count: 3), MakeIsland(Label.Depot), MakeSiteStore(Pick.Of(Label.Dock, Label.Depot)), HoleWalls, MakeCut(Label.Depot, new(4, 6), new(6, 10), 40), MakeCut(Pick.Of(Label.Dock, Label.Depot), new(3, 4), new(5, 6)), MakeBite(Pick.Of(Label.Dock, Label.Depot)),
        MakeStore(Pick.Last(Label.Depot), default, 100), MakeStore(Pick.Of(Label.Dock, Label.Depot), new(1, 2), 100), new(Operation.Slit, Pick.Of(Label.Dock, Label.Depot), Chance: 23, Count: 100)
    ];

    public static readonly Rule[] Gallery =
    [
        new(Operation.Frame, Label.Joint, Role: RoomRole.SecondWing, Sides: Sides.East, Clear: 3, Count: 1),
        MakeEdge(X, 0, 0), MakeEdge(X, 3, 3), MakeEdge(X, 4, 5), MakeEdge(X, 3, 3), MakeEdge(X, 6, 7), MakeEdge(Y, 0, 0), MakeEdge(Y, 3, 4), MakeEdge(Y, 14, 20),
        MakeEdge(Y, 3, 4), MakeEdge(Y, 6, 7), MakeBox(Label.Hall, Passage, 0, 0, 1, 3) with { Kind = RoomKind.Hall }, MakeBox(Label.PassA, Passage, 1, 0, 2, 1),
        MakeBox(Label.PassB, Passage, 1, 2, 2, 3), MakeBox(Label.Service, Passage, 2, 0, 3, 3), MakeBox(Label.Cells, Storage, 3, 0, 4, 3), MakeBox(Label.Control, Lab, 2, 3, 4, 4) with { Role = RoomRole.End },
        new(Operation.Split, Label.Cells, Min: new(2, 5), Max: new(4, 0)), MakeDoor(Label.Hall, Label.Joint), MakeDoor(Label.Hall, Label.PassA), MakeDoor(Label.PassA, Label.Service), MakeDoor(Label.Hall, Label.PassB),
        MakeDoor(Label.PassB, Label.Service), MakeDoor(Label.Service, Label.Cells), MakeDoor(Label.Service, Label.Control),
        new(Operation.Attach, Label.Side, Pick.Of(Label.Hall, Label.Service), Min: new(6, 6), Max: new(9, 8), Times: new(1, 3), Type: Lab, Clear: 2, Odds: 85, Via: new(60, 4)), HoleWalls,
        new(Operation.Attach, Label.Pocket, Pick.Of(Label.Cells, Label.Side), Min: new(4, 4), Max: new(7, 6), Times: new(1, 2), Type: Storage, Clear: 2, Odds: 70, Via: new(50, 3)),
        new(Operation.Notch, Label.Cells, Chance: 60), new(Operation.Notch, Label.Side, Chance: 85), new(Operation.Notch, Label.Control, Chance: 60)
    ];

    public static readonly Rule[] Echelon =
    [
        new(Operation.Frame, Label.Joint, Role: RoomRole.SecondWing, Sides: Sides.East, Clear: 3, Count: 1),
        MakeEdge(X, 0, 0), MakeEdge(X, 3, 3), MakeEdge(Y, 0, 0), MakeEdge(Y, 10, 14), MakeBox(Label.Hall, Passage, 0, 0, 1, 1) with { Kind = RoomKind.Hall }, MakeDoor(Label.Hall, Label.Joint),
        MakeLab(Label.LabA, Label.Hall, 100), MakeLab(Label.LabB, Pick.Of(Label.LabA, Label.Hall), 100), MakeLab(Label.LabC, Labs, 100), MakeLab(Label.LabD, Labs, 85), MakeLab(Label.LabE, Labs, 45), HoleWalls,
        new(Operation.Attach, Label.Nook, Labs, Min: new(4, 4), Max: new(7, 6), Times: new(1, 3), Type: Storage, Clear: 2, Odds: 90, Via: new(50, 3)),
        new(Operation.Notch, Labs, default, Labs, Chance: 40), new(Operation.Notch, Labs, Chance: 85)
    ];

    public static readonly Rule[] Airlock =
    [
        new(Operation.Frame, Label.Joint, Role: RoomRole.SecondWing, Sides: Sides.East, Clear: 3, Count: 1),
        MakeEdge(X, 0, 0), MakeEdge(X, 2, 3), MakeEdge(X, 4, 5), MakeEdge(X, 8, 10), MakeEdge(Y, 0, 0), MakeEdge(Y, 3, 3), MakeEdge(Y, 3, 4), MakeEdge(Y, 3, 3), MakeEdge(Y, 10, 10),
        MakeBox(Label.Hall, Passage, 0, 0, 1, 3) with { Kind = RoomKind.Hall }, MakeBox(Label.LegA, Passage, 1, 0, 2, 1), MakeBox(Label.LegB, Passage, 1, 2, 2, 3),
        MakeBox(Label.Core, Lab, 2, 0, 3, 3) with { Role = RoomRole.End }, MakeDoor(Label.Hall, Label.Joint), MakeDoor(Label.Hall, Label.LegA), MakeDoor(Label.LegA, Label.Core),
        MakeDoor(Label.Core, Label.LegB), MakeDoor(Label.LegB, Label.Hall), new(Operation.Attach, Label.Pod, Pick.Of(Label.Core, Label.LegA, Label.LegB, Label.Pod), Min: new(6, 6), Max: new(8, 7), Times: new(2, 5), Type: Lab, Clear: 2, Via: new(50, 4), Depth: 2), HoleWalls,
        new(Operation.Notch, Label.Pod, default, Pick.Of(Label.Core, Label.Pod), Chance: 40), new(Operation.Notch, Label.Pod, Chance: 85), new(Operation.Notch, Label.Core, Chance: 60)
    ];

    public static readonly Rule[] Suite =
    [
        new(Operation.Frame, Label.Joint, Role: RoomRole.SecondWing, Sides: Sides.East, Clear: 3, Count: 1),
        MakeEdge(X, 0, 0), MakeEdge(X, 9, 11), MakeEdge(Y, 0, 0), MakeEdge(Y, 10, 10), MakeBox(Label.Office, Office, 0, 0, 1, 1), MakeDoor(Label.Office, Label.Joint),
        new(Operation.Notch, Label.Office, Chance: 100),
        new(Operation.Attach, Label.Side, Label.Office, Min: new(5, 5), Max: new(8, 7), Times: new(2, 3), Type: Storage, Clear: 2, Via: new(15, 4), Depth: 2),
        new(Operation.Attach, Label.Depot, Pick.Of(Label.Office, Label.Side), Min: new(6, 5), Max: new(9, 8), Times: new(1, 1), Type: Depot, Clear: 2, Via: new(25, 4)), HoleWalls,
        new(Operation.Notch, Label.Side, default, Pick.Of(Label.Office, Label.Depot), Chance: 50),
        new(Operation.Notch, Label.Side, Chance: 85), new(Operation.Notch, Label.Depot, Chance: 85)
    ];

    public static readonly Rule[] BigRoomHalls =
    [
        new(Operation.Frame, Label.Joint, Role: RoomRole.SecondWing, Sides: Sides.East, Clear: 3, Count: 1),
        MakeEdge(X, 0, 0), MakeEdge(X, 24, 30), MakeEdge(Y, 0, 0), MakeEdge(Y, 5, 6), MakeBox(Label.H1, Passage, 0, 0, 1, 1) with { Kind = RoomKind.Hall }, MakeDoor(Label.H1, Label.Joint),
        new(Operation.Frame, Label.H1, Role: RoomRole.SecondWing, Sides: Sides.East, Clear: 3), MakeEdge(X, 0, 0), MakeEdge(X, 6, 6), MakeEdge(Y, 0, 0), MakeEdge(Y, 6, 6), MakeBox(Label.Cross, Passage, 0, 0, 1, 1), MakeDoor(Label.Cross, Label.H1),
        new(Operation.Frame, Label.Cross, Role: RoomRole.SecondWing, Sides: Sides.North | Sides.South), MakeEdge(X, 0, 0), MakeEdge(X, 56, 64), MakeEdge(Y, 0, 0), MakeEdge(Y, 7, 8),
        MakeBox(Label.H2, Passage, 0, 0, 1, 1) with { Kind = RoomKind.Hall }, MakeDoor(Label.H2, Label.Cross),
        new(Operation.Frame, Clear: 2, Phase: 0), new(Operation.Attach, Label.Big, Pick.Of(Label.H1, Label.H2), Min: new(10, 12), Max: new(14, 16), Times: new(6, 9), Type: ComputerRoom, Phase: -2, Clear: 2, Via: new(15, 3)), HoleWalls,
        new(Operation.Notch, Label.Big, Chance: 40)
    ];

    public static readonly Rule[] WingAnnexes =
    [
        new(Operation.Frame, Phase: 0),
        new(Operation.Grow, Label.Annex, Wing, Min: new(6, 5), Max: new(9, 8), Type: Lab, Sides: Sides.East | Sides.South | Sides.North, Clear: 2, Phase: -2, Via: new(50, 2))
    ];

    private const Sides AlongHub = Sides.South | Sides.North;
    private const int SlitWide = 63;
    private const int NeckMiddle = 61;
    private const int Necks = 2;
    private const int HoleRoomsPerSite = 2;
    private const int MinFill = 60;

    private static readonly FrozenDictionary<int, double> BumpWidthCells = new Dictionary<int, double>
    {
        [2] = 8, [3] = 37, [4] = 54, [5] = 31, [6] = 26
    }.ToFrozenDictionary();

    private static readonly FrozenDictionary<RoomType, int> SmallestRoomCells = new Dictionary<RoomType, int>
    {
        [Office] = 12, [Storage] = 15, [Depot] = 16, [Bare] = 16, [MachineRoom] = 16, [Lab] = 36, [Hall] = 54, [ComputerRoom] = 108
    }.ToFrozenDictionary();
    private static readonly int[] NeckWidths = [3, 3, 4, 4, 4];

    private static Pick Rooms => new(Match.Rooms, default);

    private static Pick Plain => new(Match.Plain, default);

    private static Pick Passages => new(Match.Passages, default);

    private static Pick Wing => new(Match.Wing, default);

    private static Rule HoleWalls => new(Operation.HoleWall, Wing);

    private static Pick Labs => Pick.Of(Label.LabA, Label.LabB, Label.LabC, Label.LabD, Label.LabE);

    public static Rule[] MakeJoint(int phase, RoomRole role) =>
    [
        new(Operation.Frame, Label.Hub, Min: new(4, 0), Sides: Sides.East, Phase: phase, Count: 1), MakeEdge(X, 0, 0), MakeEdge(X, 6, 7), MakeEdge(Y, 0, 0), MakeEdge(Y, 4, 4),
        MakeBox(Label.Joint, Passage, 0, 0, 1, 1) with { Kind = RoomKind.Joint, Role = role | RoomRole.Joint }, MakeDoor(Label.Joint, Label.Hub)
    ];

    public static Rule[] MakeRing(int phase, bool isJammed, int neck) =>
    [
        new(Operation.Frame, Label.Hub, Min: new(24, 0), Sides: AlongHub, Clear: 3, Phase: phase, Role: RoomRole.PodWing, Via: new(neck, 2), IsSealed: true, Chance: 100), MakeEdge(X, 0, 0), MakeEdge(X, 5, 5), MakeEdge(X, 3, 4),
        MakeEdge(Y, 0, 0), MakeEdge(Y, 6, 8), MakeGap(Y), MakeEdge(Y, 3, 4), MakeGap(Y), MakeEdge(Y, 6, 8), MakeBox(Label.RingOffice, Office, 0, 0, 2, 1) with { Number = 1 }, MakeBox(Label.Bridge, Office, 0, 2, 1, 3), MakeBox(Label.RingOffice, Office, 0, 4, 2, 5) with { Number = 2 },
        MakeDoor(Pick.At(Label.RingOffice, 1), Label.Hub), MakeDoor(Pick.At(Label.RingOffice, 2), Label.Hub, mark: isJammed ? JoinMark.Jammed : JoinMark.None), MakeDoor(Pick.At(Label.RingOffice, 1), Label.Bridge), MakeDoor(Label.Bridge, Pick.At(Label.RingOffice, 2)),
        new(Operation.Notch, Label.RingOffice, default, Label.Bridge, Chance: 50), new(Operation.Notch, Label.RingOffice, Chance: 25)
    ];

    public static Rule[] MakeClump(int phase, int odds, bool isKey, int most, int neck, int kids) =>
    [
        new(Operation.Frame, Label.Hub, Min: new(isKey ? 20 : 16, 0), Sides: AlongHub, Clear: 3, Phase: phase, Role: RoomRole.PodWing, Odds: odds, Times: new(1, most), Via: new(neck, 2), IsSealed: true, Chance: 100), MakeEdge(X, 0, 0), MakeEdge(X, 2, 2), MakeEdge(X, 5, 7),
        MakeEdge(Y, 0, 0), MakeEdge(Y, 6, 8), MakeEdge(Y, 4, 6), MakeEdge(Y, 4, 6), MakeBox(Label.Front, Office, 0, 0, 2, 1), MakeDoor(Label.Front, Label.Hub),
        MakeBox(Label.Child, Office, 1, 1, 2, 2) with { Odds = isKey ? 100 : 0 }, MakeDoor(Label.Child, Label.Front),
        MakeBox(Label.Key, MachineRoom, 1, 2, 2, 3) with { Role = RoomRole.Key, Odds = isKey ? 100 : 0 }, MakeDoor(Label.Key, Label.Child),
        new(Operation.Attach, Label.Child, Pick.Of(Label.Front, Label.Child), Min: new(5, 4), Max: new(8, 7), Times: isKey ? new(kids, kids + 1) : new(kids, kids + 2), Type: Office, Via: new(45, 2), Count: 20, Depth: 2),
        new(Operation.Notch, Label.Front, default, Label.Child, Chance: 50), new(Operation.Notch, Label.Child, default, Pick.Of(Label.Front, Label.Child), Chance: 40), new(Operation.Notch, Label.Child, Chance: 25), new(Operation.Notch, Label.Front, Chance: 25)
    ];

    public static Rule[] MakeArms(int count) =>
    [
        new(Operation.Frame, Phase: 0),
        new(Operation.Attach, Label.Bump, Plain, Min: new(2, 2), Max: new(2, 2), Times: new(count, count), Clear: 2, IsGrown: true, Odds: 90)
    ];

    public static Rule[] MakeClosets(int secrets, int spawns) =>
    [
        new(Operation.Frame, Phase: 0),
        new(Operation.Attach, Label.SecretCloset, Rooms, Min: new(2, 2), Max: new(3, 3), Times: new(secrets, secrets), Type: Office, Mark: JoinMark.SecretCloset, Role: RoomRole.Secret | RoomRole.Closet, Phase: -2, Clear: 2, Odds: secrets > 0 ? 100 : 0),
        new(Operation.Attach, Label.SpawnCloset, Rooms, Min: new(2, 2), Max: new(3, 3), Times: new(spawns, spawns), Type: Office, Mark: JoinMark.SpawnCloset, Role: RoomRole.Closet, Phase: -2, Clear: 2, Odds: spawns > 0 ? 100 : 0)
    ];

    private static Rule MakeLab(Label name, Pick host, int odds) =>
        new(Operation.Attach, name, host, Min: new(6, 5), Max: new(9, 8), Type: Lab, Sides: Sides.East | Sides.South | Sides.North, Clear: 2, Odds: odds, Via: new(50, 6), Depth: 4);

    private static Rule MakeRepeat(Axis axis, int interval) => new(Operation.Edge, Axis: axis, Count: interval);

    private static Rule MakeGap(Axis axis) => new(Operation.Edge, Axis: axis, Via: new(60, 2));

    private static Rule MakeEdge(Axis axis, int min, int max) => new(Operation.Edge, Axis: axis, Min: new(min, 0), Max: new(max, 0));

    private static Rule MakeBox(Label name, RoomType type, int left, int top, int right, int bottom) => new(Operation.Box, name, Area: Rectangle.FromLTRB(left, top, right, bottom), Type: type);

    private static Rule MakeDoor(Pick a, Pick b, int count = 0, JoinMark mark = JoinMark.None) => new(Operation.Join, a, To: b, Count: count, Mark: mark);

    private static Rule MakeSite(Label name, RoomType type, int left, int top, int right, int bottom) =>
        MakeBox(name, type, left, top, right, bottom) with { Role = RoomRole.LockedSite, Phase = 2, IsSealed = true };

    private static Rule MakeVoid(int left, int top, int right, int bottom) => MakeBox(Label.Court, Depot, left, top, right, bottom) with { Kind = RoomKind.Joint };

    private static Rule MakeStore(Pick host, Size times, int odds) =>
        new(Operation.Attach, Label.Store, host, Min: new(5, 5), Max: new(6, 6), Times: times, Type: Storage, Role: RoomRole.LockedSite, Phase: 2, Clear: 3, Odds: odds, IsSealed: true, Via: new(85, 2));

    private static Rule MakeSiteStore(Pick host) =>
        MakeStore(host, default, 100) with { Min = new(6, 6), Max = new(7, 7), Sides = Sides.North | Sides.East };

    private static Rule MakeNecks(Pick host) => new(Operation.Slit, host, Min: new(Necks, 0));

    private static Rule MakeIsland(Pick host) => new(Operation.Island, host, To: Label.Island, Count: 2, Type: Storage, Role: RoomRole.LockedSite, Phase: 2);

    private static Rule MakeCut(Pick host, Size depth, Size span, int chance = 90) => new(Operation.Notch, host, To: host, Chance: chance, Min: depth with { Height = span.Width }, Max: span with { Width = depth.Height });

    private static Rule MakeBite(Pick host) => new(Operation.Bite, host, To: Label.Recess, Chance: 95, Times: new(1, 2), Min: new(4, 0), Type: Storage, Role: RoomRole.LockedSite, Phase: 2);
}
