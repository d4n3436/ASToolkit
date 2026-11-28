using ASToolkit.Core;

namespace ASToolkit.Generation.Buildings;

internal sealed record WarehouseNode(WarehouseArea Area)
{
    public WarehouseSize Size { get; init; }

    public HostPick<WarehouseNode>? Host { get; init; }

    public IReadOnlyList<Flank> Flanks { get; init; } = [];

    public int? Phase { get; init; }

    public WarehousePool Pool { get; init; }

    public ValueRange<int>? Count { get; init; }

    public bool IsRest { get; init; }

    public bool IsChain { get; init; }

    public bool Repeats { get; init; }

    public WarehouseArea? First { get; init; }

    public WarehouseArea? Last { get; init; }

    public bool DrawsType { get; init; }

    public float Chance { get; init; } = 1;

    public WarehouseNode? Else { get; init; }

    public bool NeedsCannons { get; init; }

    public float Reserve { get; init; }

    public float BayChance { get; init; }

    public WarehouseArea? Link { get; init; }
}
