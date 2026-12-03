namespace ASToolkit.Generation.Model;

/// <summary>
/// Specifies the types rooms are furnished as.
/// </summary>
public enum RoomType
{
    /// <summary>
    /// A room with almost nothing in it that joins other rooms.
    /// </summary>
    Passage,

    /// <summary>
    /// A room with almost nothing in it.
    /// </summary>
    Bare,

    /// <summary>
    /// A hall or corridor with wall gear, crates and cylinders.
    /// </summary>
    Hall,

    /// <summary>
    /// Desks with chairs and computers.
    /// </summary>
    Office,

    /// <summary>
    /// Lab tables with tubes, flasks and equipment.
    /// </summary>
    Lab,

    /// <summary>
    /// Shelves, cabinets and stacks of crates and boxes.
    /// </summary>
    Storage,

    /// <summary>
    /// Containers, trucks and missiles.
    /// </summary>
    Depot,

    /// <summary>
    /// Transformers and electric panels.
    /// </summary>
    MachineRoom,

    /// <summary>
    /// Banks of big computers.
    /// </summary>
    ComputerRoom
}
