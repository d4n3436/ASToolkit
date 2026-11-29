using ASToolkit.Analysis.Rooms;
using ASToolkit.Core;

namespace ASToolkit.Generation.Buildings;

internal sealed record WarehouseArea(WarehouseShape Shape, ValueRange<int> Width, ValueRange<int> Length)
{
    public int Phase { get; init; }

    public WarehouseRole Role { get; init; }

    public int? Host { get; init; }

    public DoorSides HostSide { get; init; }

    public Flank Flank { get; init; }

    public DoorSides In { get; init; }

    public DoorSides Ends { get; init; }

    public int[] DoorLengths { get; init; } = [2];

    public bool IsCorridor { get; init; }

    public RoomType Type { get; init; } = RoomType.Depot;

    public int Arms { get; init; }

    public int Pillars { get; init; }

    public bool HasBay { get; init; }

    public ValueRange<float> FightShare { get; init; }
}
