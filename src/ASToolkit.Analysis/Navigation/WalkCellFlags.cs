namespace ASToolkit.Analysis.Navigation;

[Flags]
internal enum WalkCellFlags : byte
{
    None = 0,
    Sampled = 1 << 0,
    Blocked = 1 << 1,
    Doors = 1 << 2,
    Fences = 1 << 3,
    BreakableWalls = 1 << 4,
    Destructibles = 1 << 5,
    Gates = Doors | Fences | BreakableWalls | Destructibles
}
