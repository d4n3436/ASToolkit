namespace ASToolkit.Generation.Placement;

[Flags]
internal enum PlacementOptions
{
    None = 0,
    Monster = 1 << 0,
    Turned = 1 << 1,
    TakeCell = 1 << 2,
    Clear = 1 << 3,
    Seen = 1 << 4,
    BySolid = 1 << 5
}
