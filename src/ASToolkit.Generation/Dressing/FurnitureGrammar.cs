using System.Drawing;
using ASToolkit.Formats;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Rooms;
using ASToolkit.Core;

namespace ASToolkit.Generation.Dressing;

internal sealed partial record FurnitureGrammar(
    Dictionary<RoomType, RoomType> Aliases,
    Dictionary<RoomType, RoomProgram> Types,
    Dictionary<PieceFamily, FurnitureFamily> Families,
    Dictionary<KnownObject, Dictionary<Angle, Companion[]>> SharedModules,
    Dictionary<KnownObject, Dictionary<int, Dictionary<Angle, float>>> Directions,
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
    // The far faces are the two the camera looks at
    public const int Open = 0;
    public const int PlusU = 1;
    public const int MinusV = 2;
    public const int MinusU = 4;
    public const int PlusV = 8;
    public const int FarFaces = PlusU | MinusV;

    // Band starts in half cells
    public static readonly int[] DensityBands = [0, 200, 400, 800];
    public static readonly int[] WallBands = [0, 250, 500, 1000, 2000];

    // Sizes in half cells, reach in cells
    public const int BigRoomCells = 200;
    public const int BareWallCells = 6;
    public const float HeapReach = 3;

    public Dictionary<CompanionKey, CompanionSpot[]> Spots { get; init; } = [];

    public HashSet<KnownObject> GetPieces() => Families.Values
        .SelectMany(family => family.Pieces)
        .Concat(Types.Values.SelectMany(program => program.Companions.Values).Concat(SharedModules.Values).SelectMany(modules => modules.Values).SelectMany(companions => companions).Select(companion => companion.Id))
        .ToHashSet();

    public static Dictionary<KnownObject, Dictionary<Angle, Companion[]>> GroupModules(IEnumerable<Module> modules) => modules
        .GroupBy(module => module.Anchor)
        .ToDictionary(anchor => anchor.Key, anchor => anchor.ToDictionary(module => module.Direction, module => module.Pieces));

    private static Dictionary<FamilyPair, PointF[]> GroupOffsets(IEnumerable<HeapOffsets> rows) => rows.ToDictionary(
        row => new FamilyPair(row.From, row.To),
        row => row.From <= row.To ? row.Offsets : row.Offsets.Select(offset => new PointF(-offset.X, -offset.Y)).ToArray());

    private static Dictionary<KnownObject, Dictionary<int, Dictionary<Angle, float>>> GroupDirections(IEnumerable<DirectionRow> rows) => rows
        .GroupBy(row => row.Id)
        .ToDictionary(id => id.Key, id => id.ToDictionary(row => row.Face, row => row.Weights));
}

internal sealed record RoomProgram(float[][] PiecesPerHundredCells, bool CoverFarWalls, float SignatureShare, Arrangement[] Arrangements,
    Dictionary<KnownObject, Dictionary<Angle, Companion[]>> Companions, bool ByWall = false, int CoverBelowCells = int.MaxValue,
    float[]? OpenSteps = null);

internal sealed record Arrangement(ArrangementKind Kind, PieceFamily? Family, float Share, float BigShare, float[] PerHundredCells, float MaxPerHundredCells,
    int[] Modules, Dictionary<PieceFamily, float> Members, float OpenShare = 0, float NearShare = 0, bool Signature = false, Lining? Lining = null, int MaxPerRoom = int.MaxValue);

internal sealed record Lining(KnownObject Id, float FarDistance, float NearDistance);

internal enum ArrangementKind
{
    Far,
    Near,
    Grid,
    Heap,
    Open,
    Lined
}

internal sealed record FurnitureFamily(KnownObject[] Pieces, Dictionary<KnownObject, float> MainIds, Dictionary<KnownObject, float> CampaignIds,
    float MixShare, float MinorityShare, float WallDistance, float Step, float GridStep, float GridAcross, float Extent, float[] WallShare, float FarWallMin,
    float NearWallMin, int MinCells, int CampaignMinCells, bool IsSymmetricGroup = false, Dictionary<int, RunSequence[]>? Sequences = null, float[]? RunWeights = null, float RunGap = 0);

internal sealed record Module(KnownObject Anchor, Angle Direction, Companion[] Pieces);

internal sealed record Companion(KnownObject Id, int Slot, float U, float V, float Z, Angle Direction, float Share);

internal sealed record DirectionRow(KnownObject Id, int Face, Dictionary<Angle, float> Weights);

internal sealed record AttachedPiece(KnownObject Id, float U, float V, float Share, WallSet? WallSet = null, RoomType? ExceptIn = null);

internal sealed record VictimRule(float PerHundredCells, float ScientistShare, PieceFamily[] Beside);

internal sealed record Splatter(float CorpseShare, float[] Reach, float Gap, float NearWallReach, float FrontReach, int[] CorpseBlood, float CorpseRadius, int[] Blood,
    float Radius, float GibReach, int GibBlood, int BloodPerGib);

internal sealed record Rubble(Dictionary<RoomType, float> PerHundredCells, float BigShare, int[] Small, float SmallRadius, int[] Big, float BigRadius, float Z);

internal sealed record CorpsePose(Dictionary<Angle, float> Pictures, Dictionary<Angle, Seat> Seats, float PieceShare, Dictionary<PieceFamily, SeatOffsets> Partners)
{
    public Angle DrawLying(Random rng)
    {
        var lying = Pictures.Where(picture => !Seats.ContainsKey(picture.Key)).ToArray();

        return lying[rng.NextWeighted(lying.Select(picture => picture.Value).ToArray())].Key;
    }
}

internal sealed record Seat(int Picture, int Face, Dictionary<WallSet, float> WallDistance);

internal sealed record SeatOffsets(int[] Pictures, PointF[] Same, PointF[] Turned);

internal sealed record Fixture(Dictionary<KnownObject, float> Ids, Dictionary<RoomType, float> Shares, float WallDistance, float Z, Dictionary<int, byte> Dirs);

internal sealed record HeapRule(Dictionary<PieceFamily, float> Core, Dictionary<PieceFamily, Dictionary<PieceFamily, float>> Mix, int[] Size,
    Dictionary<FamilyPair, PointF[]> Touch, Dictionary<FamilyPair, float> Pairs, Dictionary<PieceFamily, StackRule> Stacks, float ParkedShare, PointF[] ParkedOffsets);

internal readonly record struct FamilyPair
{
    public FamilyPair(PieceFamily first, PieceFamily second)
    {
        First = first <= second ? first : second;
        Second = first <= second ? second : first;
    }

    public PieceFamily First { get; }

    public PieceFamily Second { get; }

    public static FamilyPair? FromPieces(KnownObject first, KnownObject second)
    {
        PieceFamily? a = first.Family, b = second.Family;
        return a is null || b is null ? null : new FamilyPair(a.Value, b.Value);
    }
}

internal readonly record struct PairSpacing(float Same, float Turned);

// Offsets point from a piece of the From family to one of the To family
internal sealed record HeapOffsets(PieceFamily From, PieceFamily To, PointF[] Offsets);