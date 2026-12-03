using ASToolkit.Formats;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents the key of a spacing between two objects in an <see cref="ObjectRelationTable"/>.
/// </summary>
/// <param name="WallSet">The wall set of the levels.</param>
/// <param name="Id">The ID of the first object.</param>
/// <param name="Other">The ID of the second object.</param>
/// <param name="Raised">Whether the objects are raised above the floor.</param>
public readonly record struct SpacingKey(WallSet WallSet, KnownObject Id, KnownObject Other, bool Raised);
