namespace ASToolkit.Analysis.Design;

/// <summary>
/// Specifies the part of a level's design a <see cref="DesignRow"/> measures.
/// </summary>
public enum DesignGroup
{
    /// <summary>
    /// The furniture, gore and wall dressing.
    /// </summary>
    Decor,

    /// <summary>
    /// The loose and crated pickups.
    /// </summary>
    Pickups,

    /// <summary>
    /// The shapes of the rooms and the building.
    /// </summary>
    Architecture,

    /// <summary>
    /// The sizes of the halls, rooms and closets, and the open floor.
    /// </summary>
    Areas,

    /// <summary>
    /// The order of keys, gates, objectives and sections along the tour.
    /// </summary>
    Progression,

    /// <summary>
    /// The size and order of the fights along the tour.
    /// </summary>
    Beats,

    /// <summary>
    /// When the fights start and how the monsters arrive.
    /// </summary>
    Pacing
}
