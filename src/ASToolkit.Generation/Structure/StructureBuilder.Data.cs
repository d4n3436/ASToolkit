using System.Numerics;
using ASToolkit.Core;
using ASToolkit.Formats;

namespace ASToolkit.Generation.Structure;

internal sealed partial class StructureBuilder
{
    private const int RaisedDoubleDoorZ = -70;
    private const int RaisedSmallDoorZ = -63;
    private const int SunkenWallZ = -7;
    private const int ConcreteEdgingSteps = 2;
    private const float StuckDoorChance = 0.44f;
    private const float FramedShare = 0.68f;
    private const float BigHoleShare = 0.67f;
    private const float HoleRubbleShare = 0.25f;
    private const float RubbleZ = 25;
    private const float RubbleSpread = 8;
    private const float ClosetShadowShare = 0.8f;
    private const float ClosetShadowDepth = 0.75f;
    private static readonly ValueRange<int> StuckDoorZ = (13, 35);
    private static readonly ValueRange<int> HoleRubble = (25, 40);
    private static readonly ValueRange<int> ClosetShadows = (7, 27);
    private static readonly Angle[] BasementWallDirs = [0, 0, 0, 0, 0, 0, 128, 128, 128, 64, 64, 32];
    private static readonly Angle[] ConcreteWallDirs = [0, 0, 0, 0, 0, 85, 85, 170];
    private static readonly Angle[] BeamDirs = [128, 128, 0];
    private static readonly Angle[] CornerDirs = [0, 0, 85];
    private static readonly Vector2 BasementRoofShift = new(0, 17);
    private static readonly Vector2[] ConcreteCellFill = [new(-5, 0), new(5, 0), new(0, -4), new(0, 4)];

    private static readonly Dictionary<KnownObject, float> BrokenKeypadShares = new() { [KnownObject.SmallDoorFrame] = 0.97f, [KnownObject.DoubleDoorFrame] = 0.85f };

    private static readonly Dictionary<KnownObject, WallSpot[]> Keypads = new()
    {
        [KnownObject.SmallDoor] = [new(new Vector2(0, 7), 6, 0), new(new Vector2(3, 1), 6, 128)],
        [KnownObject.DoubleDoor] = [new(new Vector2(-2, 5), 4, 0), new(new Vector2(0, 0), 4, 128)],
        [KnownObject.SmallDoorFrame] = [new(new Vector2(-1, 1), 4, 0), new(new Vector2(5, 4), 10, 128)],
        [KnownObject.DoubleDoorFrame] = [new(new Vector2(-2, 6), 5, 0), new(new Vector2(3, 2), 10, 128)]
    };

    private static readonly Dictionary<KnownObject, WallSpot[]> YardKeypads = new()
    {
        [KnownObject.SmallDoorFrame] = [new(new Vector2(-1, 1), 4, 0), new(new Vector2(7, 4), 10, 64)],
        [KnownObject.DoubleDoorFrame] = [new(new Vector2(1, -3), -5, 192), new(new Vector2(1, -3), -5, 192)]
    };

    private static readonly Dictionary<KnownObject, DoorFixture> DoorFixtures = new()
    {
        [KnownObject.SmallDoorWall] = new(KnownObject.ElectricPanel, 0.12f, new(new Vector2(-24, 27), 0, 128), new(new Vector2(-40, -19), 0, 0)),
        [KnownObject.DoubleDoorWall] = new(KnownObject.WallObjects, 0.1f, new(new Vector2(35, -11), 45, 128), new(new Vector2(21, 28), 55, 102))
    };
}
