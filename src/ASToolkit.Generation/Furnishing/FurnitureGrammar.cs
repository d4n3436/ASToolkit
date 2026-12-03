using System.Drawing;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Furnishing;

internal sealed partial record FurnitureGrammar(
    Dictionary<RoomType, RoomType> Aliases,
    Dictionary<RoomType, RoomProgram> Types,
    Dictionary<PieceFamily, FurnitureFamily> Families,
    Dictionary<KnownObject, Dictionary<Angle, Companion[]>> SharedModules,
    Dictionary<KnownObject, Dictionary<WallSides, Dictionary<Angle, float>>> Directions,
    Dictionary<KnownObject, AttachedPiece[]> Attached,
    Dictionary<KnownObject, Angle[]> DummyDirs,
    Dictionary<KnownObject, Arrangement> Scenes,
    HeapRule Heap,
    Dictionary<FamilyPair, PairSpacing> Spacing,
    Dictionary<KnownObject, Dictionary<Angle, float>> FrameSpacing,
    Dictionary<KnownObject, Dictionary<Angle, float>> EndClearance,
    HashSet<KnownObject> AddOnOnly,
    Dictionary<RoomType, VictimRule> Victims,
    Splatter Splatter,
    Fixture[] Fixtures,
    Rubble Rubble,
    Dictionary<KnownObject, CorpsePose> Poses)
{
    public const int BigRoomCells = 200;
    public const int BareWallCells = 6;
    public const float HeapReach = 3;
    public static readonly int[] DensityBands = [0, 200, 400, 800];
    public static readonly int[] WallBands = [0, 250, 500, 1000, 2000];

    public Dictionary<CompanionKey, CompanionSpot[]> Spots { get; init; } = [];

    public static Dictionary<KnownObject, Dictionary<Angle, Companion[]>> GroupModules(IEnumerable<Module> modules) => modules
        .GroupBy(module => module.Anchor)
        .ToDictionary(anchor => anchor.Key, anchor => anchor.ToDictionary(module => module.Direction, module => module.Pieces));

    private static Dictionary<FamilyPair, PointF[]> GroupOffsets(IEnumerable<HeapOffsets> rows) => rows.ToDictionary(
        row => new FamilyPair(row.From, row.To),
        row => row.From <= row.To ? row.Offsets : row.Offsets.Select(offset => new PointF(-offset.X, -offset.Y)).ToArray());

    private static Dictionary<KnownObject, Dictionary<WallSides, Dictionary<Angle, float>>> GroupDirections(IEnumerable<DirectionRow> rows) => rows
        .GroupBy(row => row.Id)
        .ToDictionary(id => id.Key, id => id.ToDictionary(row => row.Face, row => row.Weights));
}
