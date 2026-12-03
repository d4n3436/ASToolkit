namespace ASToolkit.Analysis.Navigation;

/// <summary>
/// Specifies the kinds of gate that block a walker while they are closed.
/// </summary>
[Flags]
public enum ClosedGates
{
    /// <summary>
    /// No gate is closed.
    /// </summary>
    None = 0,

    /// <summary>
    /// The locked doors.
    /// </summary>
    Doors = 1 << 0,

    /// <summary>
    /// The raised electric fences.
    /// </summary>
    Fences = 1 << 1,

    /// <summary>
    /// The breakable walls.
    /// </summary>
    BreakableWalls = 1 << 2,

    /// <summary>
    /// The crates, barrels and other solid objects the player can destroy.
    /// </summary>
    Destructibles = 1 << 3
}
