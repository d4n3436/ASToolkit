using System.Drawing;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Geometry;

namespace ASToolkit.Generation.Outdoor;

internal sealed record OutdoorTemplate
{
    public required SizeF Size { get; init; }

    public required SizeF MaxSize { get; init; }

    public required Gamma Ambient { get; init; }

    public required ValueRange<int> BuildingCount { get; init; }

    public required ValueRange<int> LongSide { get; init; }

    public required ValueRange<int> ShortSide { get; init; }

    public required ValueRange<int> NotchSide { get; init; }

    public required float[] NotchCountShares { get; init; }

    public required OutdoorCorner[] NotchCorners { get; init; }

    public required ValueRange<int> Gap { get; init; }

    public required float TightGap { get; init; }

    public required int Pocket { get; init; }

    public required ValueRange<int> ApproachDistance { get; init; }

    public required ValueRange<int> ApproachSideways { get; init; }

    public required ValueRange<int> RoadBend { get; init; }

    public required WallFinish[] Finishes { get; init; }

    public required float[] FinishShares { get; init; }

    public required float TallShare { get; init; }

    public required int BigStoreys { get; init; }

    public required float BigRoofZ { get; init; }

    public required float SmallRoofZ { get; init; }

    public required float SecondDoorShare { get; init; }

    public required Angle StartDirection { get; init; }

    public required int ExitRadius { get; init; }

    public required ValueRange<int> ScenesPerBuilding { get; init; }

    public required KnownObject[] CrateContents { get; init; }

    public required float BandShare { get; init; }

    public required ValueRange<int> BuildingBand { get; init; }

    public required ValueRange<int> FenceBand { get; init; }

    public ValueRange<int> RowCount { get; init; } = (1, 1);

    public ScenePiece[] KeyScene { get; init; } = [];

    public int KeyReach { get; init; }

    public ValueRange<int> PackCount { get; init; }

    public ValueRange<int> PackSize { get; init; }

    public ValueRange<int> PackYellow { get; init; }

    public float PackSpread { get; init; }

    public int PackStartReach { get; init; }

    public int PackSpacing { get; init; }

    public ValueRange<int> SpawnerCount { get; init; }

    public ValueRange<int> SpawnerMonsters { get; init; }

    public KnownObject[] SpawnerMix { get; init; } = [];

    public float[] SpawnerShares { get; init; } = [];

    public KnownObject PackMonster { get; init; } = KnownObject.Monster1;

    public float PackZ { get; init; }

    public int SpawnerTriggerRadius { get; init; }

    public required ScenePiece[] BreachScene { get; init; }

    public required ScenePiece[] PocketScene { get; init; }

    public required OutdoorScene CashRow { get; init; }

    public required OutdoorScene[] Scenes { get; init; }

    public ValueRange<int> BlockSide { get; init; }

    public ValueRange<int> StreetWidth { get; init; }

    public ValueRange<int> BuildingGap { get; init; }

    public ValueRange<int> PlotsPerBlock { get; init; }

    public float CurbShare { get; init; }

    public ValueRange<int> AvenueWidth { get; init; }

    public ValueRange<int> AvenueCount { get; init; }

    public ValueRange<int> Setback { get; init; }

    public ValueRange<int> BuildingDepth { get; init; }

    public float[] YardShares { get; init; } = [];

    public ValueRange<int> DoorsPerBuilding { get; init; }

    public float StashShare { get; init; }

    public ValueRange<int> StashCash { get; init; }

    public float SpawnerStartShare { get; init; }

    public KnownObject[] Pickups { get; init; } = [];
}
