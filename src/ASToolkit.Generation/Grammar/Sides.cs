namespace ASToolkit.Generation.Grammar;

[Flags]
internal enum Sides
{
    Any = 0,
    East = 1 << 0,
    West = 1 << 1,
    South = 1 << 2,
    North = 1 << 3
}
