using ASToolkit.Formats;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents the key of an object's directions against one side of a wall in a <see cref="DirectionTable"/>.
/// </summary>
/// <param name="Id">The object ID.</param>
/// <param name="Side">The side of the wall.</param>
public readonly record struct WallSideKey(KnownObject Id, WallSides Side);
