using ASToolkit.Formats;
using ASToolkit.Analysis.Levels;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents a table of the spacings objects keep from each other and from doorways, by wall set.
/// </summary>
public sealed class ObjectRelationTable
{
    /// <summary>
    /// The spacing of two objects whose boxes just touch, as a share of their summed sizes, which pairs without a spacing of their own keep.
    /// </summary>
    public const float TouchingShare = 0.5f;

    private readonly Dictionary<(WallSet WallSet, BlockingClass Blocking), float> _doorClearances;
    private readonly Dictionary<(WallSet WallSet, KnownObject Id, KnownObject Other, bool Raised), float> _spacings;

    /// <summary>
    /// Initializes a new instance of the <see cref="ObjectRelationTable"/> class.
    /// </summary>
    /// <param name="doorClearances">The least distance from a doorway of each blocking class on each wall set.</param>
    /// <param name="spacings">The least spacing of each pair of objects on each wall set, on the floor or raised.</param>
    public ObjectRelationTable(Dictionary<(WallSet, BlockingClass), float> doorClearances, Dictionary<(WallSet, KnownObject, KnownObject, bool), float> spacings)
    {
        _doorClearances = doorClearances;
        _spacings = spacings;
    }

    /// <summary>
    /// Returns the distance that all but 5% of the doorways in the levels of a wall set keep clear of the floor furniture of a blocking class.
    /// </summary>
    /// <param name="wallSet">The wall set.</param>
    /// <param name="blocking">The blocking class.</param>
    /// <returns>The distance, or null if the levels have too few doorways with pieces of the class.</returns>
    public float? GetDoorClearance(WallSet wallSet, BlockingClass blocking) =>
        _doorClearances.TryGetValue((wallSet, blocking), out float distance) ? distance : null;

    /// <summary>
    /// Returns how close the levels of a wall set stand two decor objects that block the player at the same height, as the share of their summed
    /// sizes that their centers keep apart along the nearer axis, at most one half.
    /// </summary>
    /// <param name="wallSet">The wall set.</param>
    /// <param name="id">The ID of the first object.</param>
    /// <param name="other">The ID of the second object.</param>
    /// <param name="raised">Whether the objects stand raised above the floor.</param>
    /// <returns>The share of the summed sizes.</returns>
    public float GetSpacing(WallSet wallSet, KnownObject id, KnownObject other, bool raised) =>
        _spacings.GetValueOrDefault((wallSet, (KnownObject)Math.Min((int)id, (int)other), (KnownObject)Math.Max((int)id, (int)other), raised), TouchingShare);
}
