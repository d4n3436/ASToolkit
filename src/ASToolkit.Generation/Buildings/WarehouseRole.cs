namespace ASToolkit.Generation.Buildings;

[Flags]
internal enum WarehouseRole
{
    None = 0,
    Start = 1 << 0,
    Generator = 1 << 1,
    End = 1 << 2,
    Arena = 1 << 3,
    Fight = 1 << 4
}
