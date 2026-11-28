namespace ASToolkit.Generation.Buildings;

/// <summary>
/// Provides the warehouse, whose areas are drawn from the template of its kind and its planned floor and composed by the layout solver.
/// </summary>
internal sealed class WarehouseGrammar : BuildingGrammar
{
    public WarehouseGrammar(BuildingRequest request, Random rng) : base(request, rng)
    {
    }

    public override void Build() => BuildWarehouse();
}
