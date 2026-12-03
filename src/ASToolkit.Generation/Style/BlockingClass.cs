namespace ASToolkit.Generation.Style;

/// <summary>
/// Specifies how an object blocks the player.
/// </summary>
public enum BlockingClass
{
    /// <summary>
    /// An object the player can walk through.
    /// </summary>
    WalkThrough,

    /// <summary>
    /// An object that blocks the player until it is shot apart.
    /// </summary>
    Hittable,

    /// <summary>
    /// An object that always blocks the player.
    /// </summary>
    Solid
}
