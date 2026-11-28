namespace ASToolkit.Analysis.Levels;

/// <summary>
/// Represents a rectangle of units on the layout grid.
/// </summary>
/// <param name="U">The first unit along u.</param>
/// <param name="V">The first unit along v.</param>
/// <param name="W">The width along u.</param>
/// <param name="H">The height along v.</param>
public readonly record struct UnitRect(int U, int V, int W, int H)
{
    /// <summary>
    /// Gets the number of units.
    /// </summary>
    public int Area => W * H;

    /// <summary>
    /// Gets the first unit past the rectangle along u.
    /// </summary>
    public int EndU => U + W;

    /// <summary>
    /// Gets the first unit past the rectangle along v.
    /// </summary>
    public int EndV => V + H;

    /// <summary>
    /// Creates a rectangle from its first units and the first units past it.
    /// </summary>
    /// <param name="u0">The first unit along u.</param>
    /// <param name="v0">The first unit along v.</param>
    /// <param name="u1">The first unit past the rectangle along u.</param>
    /// <param name="v1">The first unit past the rectangle along v.</param>
    /// <returns>The rectangle.</returns>
    public static UnitRect FromEdges(int u0, int v0, int u1, int v1) => new(u0, v0, u1 - u0, v1 - v0);

    /// <summary>
    /// Gets the units inside the rectangle.
    /// </summary>
    public IEnumerable<Cell> Units
    {
        get
        {
            for (int u = U; u < U + W; u++)
            {
                for (int v = V; v < V + H; v++)
                {
                    yield return new Cell(u, v);
                }
            }
        }
    }

    /// <summary>
    /// Determines whether a unit lies inside the rectangle.
    /// </summary>
    /// <param name="c">The unit.</param>
    /// <returns><see langword="true"/> if the unit lies inside the rectangle; otherwise, <see langword="false"/>.</returns>
    public bool Contains(Cell c) => c.U >= U && c.U < U + W && c.V >= V && c.V < V + H;

    /// <summary>
    /// Determines whether the rectangle shares at least one unit with another.
    /// </summary>
    /// <param name="other">The other rectangle.</param>
    /// <returns><see langword="true"/> if the rectangles share a unit; otherwise, <see langword="false"/>.</returns>
    public bool IntersectsWith(UnitRect other) => U < other.U + other.W && other.U < U + W && V < other.V + other.H && other.V < V + H;

    /// <summary>
    /// Returns the number of units between the rectangle and another along the axis that parts them most.
    /// </summary>
    /// <param name="other">The other rectangle.</param>
    /// <returns>The gap in units, 0 for rectangles that touch and negative for rectangles that overlap.</returns>
    public int GetGap(UnitRect other) => Math.Max(Math.Max(other.U - EndU, U - other.EndU), Math.Max(other.V - EndV, V - other.EndV));

    /// <summary>
    /// Returns the rectangle grown by a number of units on every side.
    /// </summary>
    /// <param name="by">The number of units to grow by.</param>
    /// <returns>The grown rectangle.</returns>
    public UnitRect Inflate(int by) => new(U - by, V - by, W + 2 * by, H + 2 * by);

    /// <summary>
    /// Returns the unit edges along the common boundary with an adjacent rectangle, empty if the two rectangles don't touch.
    /// </summary>
    /// <param name="other">The other rectangle.</param>
    /// <returns>The edges along the common boundary.</returns>
    public EdgeKey[] GetSharedEdges(UnitRect other)
    {
        var edges = new List<EdgeKey>();
        if (other.U == U + W || U == other.U + other.W)
        {
            int e = other.U == U + W ? other.U : U;
            for (int v = Math.Max(V, other.V); v < Math.Min(V + H, other.V + other.H); v++)
            {
                edges.Add(new EdgeKey('u', e, v));
            }
        }
        else if (other.V == V + H || V == other.V + other.H)
        {
            int e = other.V == V + H ? other.V : V;
            for (int u = Math.Max(U, other.U); u < Math.Min(U + W, other.U + other.W); u++)
            {
                edges.Add(new EdgeKey('v', u, e));
            }
        }

        return edges.ToArray();
    }
}
