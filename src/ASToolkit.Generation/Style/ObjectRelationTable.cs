using ASToolkit.Formats;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents a table of the spacings between objects and from objects to doorways, by wall set.
/// </summary>
public sealed class ObjectRelationTable
{
    /// <summary>
    /// Represents the spacing of two objects whose boxes touch, as a share of their summed sizes, for pairs without a spacing of their own.
    /// </summary>
    public const float TouchingShare = 0.5f;

    private readonly Dictionary<DoorClearanceKey, float> _doorClearances;
    private readonly Dictionary<SpacingKey, float> _spacings;

    /// <summary>
    /// Initializes a new instance of the <see cref="ObjectRelationTable"/> class.
    /// </summary>
    /// <param name="doorClearances">The minimum distance from a doorway of each blocking class on each wall set.</param>
    /// <param name="spacings">The least spacing of each pair of objects on each wall set, on the floor or raised.</param>
    public ObjectRelationTable(Dictionary<DoorClearanceKey, float> doorClearances, Dictionary<SpacingKey, float> spacings)
    {
        _doorClearances = doorClearances;
        _spacings = spacings;
    }

    /// <summary>
    /// Returns the distance around a doorway that all but 5% of the doorways in the levels of a wall set leave clear of the floor furniture of a blocking class.
    /// </summary>
    /// <param name="wallSet">The wall set.</param>
    /// <param name="blocking">The blocking class.</param>
    /// <returns>The distance, or null if the levels have too few doorways with pieces of the class.</returns>
    public float? GetDoorClearance(WallSet wallSet, BlockingClass blocking) =>
        _doorClearances.TryGetValue(new DoorClearanceKey(wallSet, blocking), out float distance) ? distance : null;

    /// <summary>
    /// Returns the spacing of two decor objects that block the player at the same height, as the share of their summed sizes between their centers along the nearer axis, at most one half.
    /// </summary>
    /// <param name="wallSet">The wall set.</param>
    /// <param name="id">The ID of the first object.</param>
    /// <param name="other">The ID of the second object.</param>
    /// <param name="raised">Whether the objects are raised above the floor.</param>
    /// <returns>The share of the summed sizes.</returns>
    public float GetSpacing(WallSet wallSet, KnownObject id, KnownObject other, bool raised) =>
        _spacings.GetValueOrDefault(new SpacingKey(wallSet, (KnownObject)Math.Min((int)id, (int)other), (KnownObject)Math.Max((int)id, (int)other), raised), TouchingShare);
}
