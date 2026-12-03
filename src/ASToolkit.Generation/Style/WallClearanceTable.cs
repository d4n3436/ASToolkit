using ASToolkit.Formats;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents a table of the distances, in cells, between decor objects and walls.
/// </summary>
public sealed class WallClearanceTable
{
    private readonly Dictionary<KnownObject, (float Minimum, float Low)> _byId;
    private readonly Dictionary<KnownObject, (float Drop, float Side)> _dropById;

    /// <summary>
    /// Initializes a new instance of the <see cref="WallClearanceTable"/> class.
    /// </summary>
    /// <param name="byId">The least and the low distance from a wall of each object.</param>
    /// <param name="dropById">The distance from a drop and from its side of each object.</param>
    public WallClearanceTable(Dictionary<KnownObject, (float, float)> byId, Dictionary<KnownObject, (float, float)> dropById)
    {
        _byId = byId;
        _dropById = dropById;
    }

    /// <summary>
    /// Attempts to get the drop needed below an object and the side sampled for it.
    /// </summary>
    /// <param name="id">The object ID.</param>
    /// <param name="drop">The map distance down the screen that must stay open.</param>
    /// <param name="side">The map distance to either side that is sampled too.</param>
    /// <returns><see langword="true"/> if the object has a rule; otherwise, <see langword="false"/>.</returns>
    public bool TryGetDrop(KnownObject id, out float drop, out float side)
    {
        bool found = _dropById.TryGetValue(id, out var rule);
        (drop, side) = rule;
        return found;
    }

    /// <summary>
    /// Attempts to get the closest distance from an object to a wall, and the distance that 95% of its placements reach.
    /// </summary>
    /// <param name="id">The object ID.</param>
    /// <param name="minimum">The closest distance to a wall in cells, or 0 if the object isn't in the table.</param>
    /// <param name="low">The distance in cells that 95% of its placements have, or 0 if the object isn't in the table.</param>
    /// <returns><see langword="true"/> if the table contains the object; otherwise, <see langword="false"/>.</returns>
    public bool TryGetClearance(KnownObject id, out float minimum, out float low)
    {
        bool found = _byId.TryGetValue(id, out var c);
        (minimum, low) = c;
        return found;
    }
}
