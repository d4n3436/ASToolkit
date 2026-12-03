using ASToolkit.Formats;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents the key of a door clearance in an <see cref="ObjectRelationTable"/>.
/// </summary>
/// <param name="WallSet">The wall set of the levels.</param>
/// <param name="Blocking">The blocking class of the furniture.</param>
public readonly record struct DoorClearanceKey(WallSet WallSet, BlockingClass Blocking);
