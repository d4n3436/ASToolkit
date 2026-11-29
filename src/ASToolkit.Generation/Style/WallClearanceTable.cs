using ASToolkit.Formats;
using ASToolkit.Analysis.Levels;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents a table of the distances, in cells, decor objects keep from walls.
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
    /// Returns the least map distance straight down the screen from an object's center and from both its sides to the first wall that blocks walking.
    /// </summary>
    /// <param name="lattice">The lattice of the cells.</param>
    /// <param name="edges">The walls of the level.</param>
    /// <param name="side">The distance from the object's center to each of its sides.</param>
    /// <param name="x">The x coordinate of the object's center.</param>
    /// <param name="y">The y coordinate of the object's center.</param>
    /// <param name="reach">The distance returned if there isn't a nearer wall.</param>
    /// <returns>The distance.</returns>
    public static float MeasureDrop(Lattice lattice, IReadOnlyDictionary<EdgeKey, EdgeKind> edges, float side, float x, float y, float reach) =>
        MathF.Min(edges.MeasureDrop(lattice, x, y, reach), MathF.Min(edges.MeasureDrop(lattice, x - side, y, reach), edges.MeasureDrop(lattice, x + side, y, reach)));

    /// <summary>
    /// Determines whether an object at a map point stands as far above the wall below it on screen as its kind stands, at its middle and both sides.
    /// Any point passes for a kind the table doesn't hold.
    /// </summary>
    /// <param name="id">The object ID.</param>
    /// <param name="lattice">The lattice of the cells.</param>
    /// <param name="edges">The wall edges with their kinds.</param>
    /// <param name="x">The x coordinate of the object's position.</param>
    /// <param name="y">The y coordinate of the object's position.</param>
    /// <returns><see langword="true"/> if the object keeps the distance; otherwise, <see langword="false"/>.</returns>
    public bool KeepsDrop(KnownObject id, Lattice lattice, IReadOnlyDictionary<EdgeKey, EdgeKind> edges, float x, float y) =>
        !_dropById.TryGetValue(id, out var rule) || MeasureDrop(lattice, edges, rule.Side, x, y, rule.Drop) >= rule.Drop;

    /// <summary>
    /// Attempts to get the closest an object stands to a wall, and the distance 95% of its placements keep.
    /// </summary>
    /// <param name="id">The object ID.</param>
    /// <param name="minimum">The closest distance to a wall in cells, or 0 if the object isn't in the table.</param>
    /// <param name="low">The distance in cells that 95% of its placements keep, or 0 if the object isn't in the table.</param>
    /// <returns><see langword="true"/> if the table holds the object; otherwise, <see langword="false"/>.</returns>
    public bool TryGetClearance(KnownObject id, out float minimum, out float low)
    {
        bool found = _byId.TryGetValue(id, out var c);
        (minimum, low) = c;
        return found;
    }
}
