namespace ASToolkit.Generation.Buildings;

internal sealed class WarehouseWalk
{
    private readonly WarehouseTemplate _template;

    public WarehouseWalk(WarehouseTemplate template, bool hasCannons)
    {
        _template = template;
        HasCannons = hasCannons;
    }

    public bool HasCannons { get; }

    public List<WarehouseArea> Areas { get; } = [];

    public TemplateRooms<WarehouseNode> Rooms { get; } = new(-1);

    public Dictionary<WarehouseNode, WarehouseNode?> Chosen { get; } = new(ReferenceEqualityComparer.Instance);

    public Dictionary<WarehousePool, int> Pools { get; } = [];

    public float TakenUnits { get; set; }

    public int Gate { get; set; }

    public float GetSpareUnits(float floorUnits) => floorUnits - TakenUnits - _template.Nodes.Sum(GetReserve);

    private float GetReserve(WarehouseNode node) =>
        Chosen.TryGetValue(node, out var drawn) ? drawn?.Reserve ?? 0 : node.NeedsCannons && !HasCannons ? 0 : node.Reserve;
}
